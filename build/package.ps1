param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Dotnet = "",
    [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$output = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { Join-Path $root "artifacts" } else { [IO.Path]::GetFullPath($OutputDirectory) }
$publish = Join-Path $output "publish"
$zip = Join-Path $output "DualWave-portable.zip"
$setup = Join-Path $output "DualWave-Setup.exe"
$iss = Join-Path $root "installer\dualwave.iss"

if ((Test-Path $publish) -or (Test-Path $zip) -or (Test-Path $setup)) {
    throw "Package output already exists under '$output'. Choose a fresh -OutputDirectory so existing artifacts are preserved."
}

if ([string]::IsNullOrWhiteSpace($Dotnet)) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dotnetCommand) { $Dotnet = $dotnetCommand.Source }
    if ([string]::IsNullOrWhiteSpace($Dotnet)) {
        throw "The .NET 8 SDK was not found. Install it or pass -Dotnet <path>."
    }
}

New-Item -ItemType Directory -Force -Path $output | Out-Null
New-Item -ItemType Directory -Force -Path $publish | Out-Null

Write-Host "Publishing DualWave ($Configuration, $Runtime)..."
& $Dotnet publish (Join-Path $root "src\DualWave.App\DualWave.App.csproj") `
    -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None -p:DebugSymbols=false -p:PublishReferencesSymbols=false `
    -o $publish --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Join-Path $publish "DualWave.exe"
if (-not (Test-Path $exe)) { throw "Publish did not produce DualWave.exe." }
Write-Host ("Single-file executable: {0:N1} MB" -f ((Get-Item $exe).Length / 1MB))

& (Join-Path $PSScriptRoot 'write-release-inventory.ps1') -PublishDirectory $publish `
    -DependencyFile (Join-Path $root "src/DualWave.App/bin/$Configuration/net8.0-windows10.0.19041.0/$Runtime/DualWave.deps.json") `
    -AssetsFile (Join-Path $root 'src/DualWave.App/obj/project.assets.json')

Write-Host "Creating portable zip..."
Compress-Archive -Path (Join-Path $publish "*") -DestinationPath $zip -CompressionLevel Optimal -Force
Write-Host ("Portable zip: {0:N1} MB" -f ((Get-Item $zip).Length / 1MB))

$isccCommand = Get-Command ISCC.exe -ErrorAction SilentlyContinue
$iscc = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
    $(if ($isccCommand) { $isccCommand.Source } else { $null })
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

if ($iscc) {
    Write-Host "Compiling installer with $iscc ..."
    $publishDefine = "/DPublishDir=$($publish.Replace('\', '/'))"
    $outputDefine = "/DArtifactOutputDir=$($output.Replace('\', '/'))"
    & $iscc $publishDefine $outputDefine $iss
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if (Test-Path $setup) { Write-Host ("Installer: {0}" -f $setup) }
}
else {
    Write-Warning "Inno Setup 6 was not found. The portable zip and installer\dualwave.iss were produced."
    Write-Warning "Install Inno Setup 6 from https://jrsoftware.org/isinfo.php, then run this script again to build the DualWave installer."
}

$checksums = foreach ($file in @($zip, $setup) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf }) {
    "{0}  {1}" -f (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
}
$checksums | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Packaging complete."
