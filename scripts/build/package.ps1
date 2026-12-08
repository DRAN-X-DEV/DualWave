param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Dotnet = "",
    [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
if ($Runtime -ne 'win-x64') { throw 'Only win-x64 is qualified by this packaging script.' }
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$output = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { Join-Path $root "artifacts" } else { [IO.Path]::GetFullPath($OutputDirectory) }
$publish = Join-Path $output "publish"
$zip = Join-Path $output "DualWave-Portable-x64.zip"
$setup = Join-Path $output "DualWave-Setup-x64.exe"
$iss = Join-Path $root "scripts\installer\dualwave.iss"

if ((Test-Path $publish) -or (Test-Path $zip) -or (Test-Path $setup)) {
    throw "Package output already exists under '$output'. Choose a fresh -OutputDirectory so existing artifacts are preserved."
}

if ([string]::IsNullOrWhiteSpace($Dotnet)) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dotnetCommand) { $Dotnet = $dotnetCommand.Source }
    if ([string]::IsNullOrWhiteSpace($Dotnet)) {
        throw "The .NET 10 SDK was not found. Install it or pass -Dotnet <path>."
    }
}

New-Item -ItemType Directory -Force -Path $output | Out-Null
New-Item -ItemType Directory -Force -Path $publish | Out-Null

Write-Host "Publishing DualWave ($Configuration, $Runtime)..."
& $Dotnet publish (Join-Path $root "src\DualWave.App\DualWave.App.csproj") `
    -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=false -p:PublishReadyToRun=false `
    -p:DebugType=None -p:DebugSymbols=false -p:PublishReferencesSymbols=false `
    -o $publish --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Join-Path $publish "DualWave.exe"
if (-not (Test-Path $exe)) { throw "Publish did not produce DualWave.exe." }
Write-Host ("Application executable: {0:N1} MB" -f ((Get-Item $exe).Length / 1MB))

$assetsPath = Join-Path $root 'src/DualWave.App/obj/project.assets.json'
$assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
$dependencyPath = Join-Path $publish 'DualWave.deps.json'
$dependencies = Get-Content -LiteralPath $dependencyPath -Raw | ConvertFrom-Json -AsHashtable
$projection = @($dependencies.libraries.Keys | Where-Object {
    $_ -like 'Microsoft.Windows.SDK.NET.Ref/*' -or $_ -like 'runtimepack.Microsoft.Windows.SDK.NET.Ref/*'
})
if ($projection.Count -ne 1) { throw 'Expected exactly one Windows SDK projection package.' }
$packagePath = ($projection[0] -replace '^runtimepack\.', '').ToLowerInvariant()
$package = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $packagePath } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
if (!$package) { throw "Cannot find restored package $($projection[0])." }
foreach ($name in 'Microsoft.Windows.SDK.NET.dll', 'WinRT.Runtime.dll') {
    $original = Join-Path $package "lib/net8.0/$name"
    $published = Join-Path $publish $name
    if ((Get-FileHash -LiteralPath $original).Hash -ne (Get-FileHash -LiteralPath $published).Hash) {
        throw "Published $name differs from the redistributable package file."
    }
}
Write-Host "Verified unmodified projection DLLs from $($projection[0])."
$runtimeConfig = Get-Content -LiteralPath (Join-Path $publish 'DualWave.runtimeconfig.json') -Raw |
    ConvertFrom-Json
foreach ($framework in 'Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App') {
    if (!($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object {
        $_.name -eq $framework -and $_.version -eq '10.0.15'
    })) {
        throw "The self-contained runtime configuration is missing $framework 10.0.15."
    }
}
foreach ($path in Get-ChildItem -LiteralPath $publish -Recurse -File) {
    if ($path.Extension -in '.pdb', '.winmd', '.lib', '.nupkg', '.sys') {
        throw "Unexpected file in the runtime payload: $($path.Name)"
    }
}

& (Join-Path $PSScriptRoot 'write-release-inventory.ps1') -PublishDirectory $publish `
    -DependencyFile $dependencyPath `
    -AssetsFile $assetsPath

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
    if (!(Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Installer compilation did not produce the expected executable.' }
    Write-Host "Installer: $setup"
}
else {
    Write-Warning "Inno Setup 6 was not found. The portable zip and scripts\installer\dualwave.iss were produced."
    Write-Warning "Install Inno Setup 6 from https://jrsoftware.org/isinfo.php, then run this script again to build the DualWave installer."
}

$supportFiles = foreach ($name in 'DualWave.cdx.json', 'LICENSE.txt', 'THIRD_PARTY_NOTICES.md') {
    $destination = Join-Path $output $name
    Copy-Item -LiteralPath (Join-Path $publish $name) -Destination $destination
    $destination
}
$checksums = foreach ($file in @($zip, $setup) + $supportFiles | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf }) {
    "{0}  {1}" -f (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $file -Leaf)
}
$checksums | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Packaging complete."
