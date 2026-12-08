[CmdletBinding()]
param([switch]$Apply)

$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$projects = @(git -C $root ls-files -- ':(glob)src/**/*.csproj' ':(glob)tests/**/*.csproj' ':(glob)scripts/tools/**/*.csproj')
if ($LASTEXITCODE -ne 0) { throw 'Unable to inventory tracked projects.' }
if (!$projects.Count) { throw 'No tracked project files found; nothing will be removed.' }

# Only ignored, reproducible build outputs of tracked projects qualify.
$paths = @($projects | ForEach-Object {
    $dir = ($_ -replace '/[^/]+$', '')
    ":(literal)$dir/bin"
    ":(literal)$dir/obj"
} | Sort-Object -Unique)

Write-Host 'Only ignored bin and obj paths for tracked projects are eligible.'
Write-Host 'Close Visual Studio and running builds first. Keep artifacts, dist, audit evidence, backups and settings intact.'
$mode = if ($Apply) { '-fdX' } else { '-ndX' }
& git -C $root clean $mode -- @paths
if ($LASTEXITCODE -ne 0) { throw 'Git clean failed.' }
if (!$Apply) { Write-Host 'Preview only. Re-run with -Apply after reviewing the paths.' }
