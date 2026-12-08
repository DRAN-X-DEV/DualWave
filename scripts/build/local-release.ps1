[CmdletBinding()]
param(
    [switch]$NoOpen,
    [string]$DownloadDirectory,
    [string]$ArchiveDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$dist = if ($DownloadDirectory) { [IO.Path]::GetFullPath($DownloadDirectory) } else { Join-Path $root 'dist' }
$runId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$archive = if ($ArchiveDirectory) { [IO.Path]::GetFullPath($ArchiveDirectory) } else { Join-Path (Split-Path $root -Parent) 'DualWave-Archive' }
if ([IO.Path]::GetPathRoot($dist) -ne [IO.Path]::GetPathRoot($archive)) {
    throw 'The download and archive folders must be on the same drive for a safe replacement.'
}
$stage = Join-Path $archive "local-builds/$runId"
$ready = Join-Path $stage 'ready'
$previous = Join-Path $stage 'previous-dist'
$names = @('DualWave-Setup-x64.exe', 'DualWave-Portable-x64.zip')

Push-Location $root
try {
    # Preserve the existing packaging workflow, including dependency and runtime validation.
    & (Join-Path $PSScriptRoot 'package.ps1') -OutputDirectory $stage
    if ($LASTEXITCODE -ne 0) { throw "Packaging exited with code $LASTEXITCODE." }

    # Do not expose a partial package or replace the previous installer on failure.
    $checksums = Get-Content -LiteralPath (Join-Path $stage 'SHA256SUMS.txt')
    foreach ($name in $names) {
        $file = Join-Path $stage $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
            throw "Missing $name. Install Inno Setup 6 and retry if the installer compiler was missing."
        }
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        if ("$hash  $name" -notin $checksums) { throw "Checksum verification failed: $name" }
    }

    New-Item -ItemType Directory -Path $ready | Out-Null
    foreach ($name in ($names + 'SHA256SUMS.txt')) {
        Move-Item -LiteralPath (Join-Path $stage $name) -Destination $ready
    }
    foreach ($name in 'DualWave.cdx.json', 'THIRD_PARTY_NOTICES.md', 'LICENSE.txt') {
        Copy-Item -LiteralPath (Join-Path $stage "publish/$name") -Destination $ready
    }

    if (Test-Path -LiteralPath $dist) {
        $item = Get-Item -LiteralPath $dist -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'dist exists but is not a normal directory. Move it manually before retrying.'
        }
        [IO.Directory]::Move($dist, $previous)
    }
    try {
        [IO.Directory]::Move($ready, $dist)
    }
    catch {
        if ((Test-Path -LiteralPath $previous) -and !(Test-Path -LiteralPath $dist)) {
            [IO.Directory]::Move($previous, $dist)
        }
        throw
    }

    Write-Host "Local candidate installer: $(Join-Path $dist $names[0])"
    Write-Host "Local candidate portable ZIP: $(Join-Path $dist $names[1])"
    Write-Host "Build evidence and any previous dist folder: $stage"
    Write-Host 'These are local candidates, not approved public releases.'
    if (!$NoOpen) {
        try { Start-Process explorer.exe -ArgumentList ('"{0}"' -f $dist) }
        catch { Write-Warning "Could not open Explorer. Open '$dist' manually." }
    }
}
finally {
    Pop-Location
}
