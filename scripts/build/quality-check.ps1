[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$RunBenchmarks,
    [string]$ReportPath
)

$ErrorActionPreference = 'Continue'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$runDirectory = Join-Path $root "artifacts\quality\$timestamp"
$testResults = Join-Path $runDirectory 'TestResults'
$null = New-Item -ItemType Directory -Force -Path $testResults
if ([string]::IsNullOrWhiteSpace($ReportPath)) {
    $ReportPath = Join-Path $runDirectory 'quality-report.md'
}

$checks = [System.Collections.Generic.List[object]]::new()

function Invoke-QualityCheck {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$Arguments
    )

    Write-Host "== $Name =="
    Push-Location $root
    try {
        $output = & $FilePath @Arguments 2>&1 | Out-String
        $exitCode = $LASTEXITCODE
    }
    catch {
        $output = $_ | Out-String
        $exitCode = 1
    }
    finally {
        Pop-Location
    }

    $status = if ($exitCode -eq 0) { 'PASS' } else { 'FAIL' }
    $checks.Add([pscustomobject]@{
        Name = $Name
        Status = $status
        ExitCode = $exitCode
        Output = $output.Trim()
    })
    Write-Host $output
    Write-Host "$status (exit $exitCode)"
    return ($exitCode -eq 0)
}

$null = Invoke-QualityCheck 'Restore pinned local development tools' 'dotnet' @('tool','restore')
$restoreOk = Invoke-QualityCheck 'Restore solution dependencies' 'dotnet' @('restore','DualWave.sln','--nologo')
$formatOk = if ($restoreOk) {
    Invoke-QualityCheck 'Formatting and built-in analyzer verification' 'dotnet' @('format','DualWave.sln','--verify-no-changes','--no-restore','--verbosity','minimal')
} else { $false }
$buildOk = if ($restoreOk) {
    Invoke-QualityCheck 'Release build (includes Roslyn/.NET analyzer diagnostics)' 'dotnet' @('build','DualWave.sln','-c','Release','--no-restore','--nologo')
} else { $false }

if (-not $restoreOk) {
    $checks.Add([pscustomobject]@{ Name = 'Format verification'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Dependency restore failed.' })
    $checks.Add([pscustomobject]@{ Name = 'Release build'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Dependency restore failed.' })
} elseif (-not $formatOk) {
    # Continue through build and tests so one formatting failure does not hide other results.
}

if (-not $SkipTests -and $buildOk) {
    $null = Invoke-QualityCheck 'Unit/integration tests with Coverlet coverage' 'dotnet' @('test','DualWave.sln','-c','Release','--no-build','--no-restore','--nologo','--collect:XPlat Code Coverage','--results-directory',$testResults)
} elseif ($SkipTests) {
    $checks.Add([pscustomobject]@{ Name = 'Unit/integration tests'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Skipped by request.' })
} else {
    $checks.Add([pscustomobject]@{ Name = 'Unit/integration tests'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Release build did not pass.' })
}

if ($restoreOk) {
    $null = Invoke-QualityCheck 'NuGet vulnerability audit (direct and transitive)' 'dotnet' @('list','DualWave.sln','package','--vulnerable','--include-transitive')
} else {
    $checks.Add([pscustomobject]@{ Name = 'NuGet vulnerability audit'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Dependency restore failed.' })
}

if ($RunBenchmarks -and $restoreOk) {
    $benchmarkRestoreOk = Invoke-QualityCheck 'Restore benchmark project dependencies' 'dotnet' @('restore','scripts/tools/DualWave.Benchmarks/DualWave.Benchmarks.csproj','--nologo')
    if ($benchmarkRestoreOk) {
        $null = Invoke-QualityCheck 'Release DSP microbenchmarks' 'dotnet' @('run','--project','scripts/tools/DualWave.Benchmarks/DualWave.Benchmarks.csproj','-c','Release','--no-restore','--','--filter','*AudioDspBenchmarks*')
    } else {
        $checks.Add([pscustomobject]@{ Name = 'Release DSP microbenchmarks'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Benchmark dependency restore failed.' })
    }
} elseif ($RunBenchmarks) {
    $checks.Add([pscustomobject]@{ Name = 'Release DSP microbenchmarks'; Status = 'NOT RUN'; ExitCode = $null; Output = 'Dependency restore failed.' })
}

$summary = @(
    '# DualWave quality check',
    '',
    "- Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
    "- Repository: ``$root``",
    "- Configuration: Release",
    "- Test results directory: ``$testResults``",
    '',
    '| Check | Status | Exit code |',
    '|---|---:|---:|'
)
foreach ($check in $checks) {
    $exit = if ($null -eq $check.ExitCode) { '—' } else { [string]$check.ExitCode }
    $summary += "| $($check.Name) | $($check.Status) | $exit |"
}
foreach ($check in $checks) {
    $summary += @('', "## $($check.Name)", '', '```text', $check.Output, '```')
}

$null = New-Item -ItemType Directory -Force -Path (Split-Path $ReportPath -Parent)
Set-Content -LiteralPath $ReportPath -Value ($summary -join [Environment]::NewLine) -Encoding utf8
Write-Host "Report: $ReportPath"

if ($checks.Where({ $_.Status -eq 'FAIL' }).Count -gt 0) { exit 1 }
exit 0
