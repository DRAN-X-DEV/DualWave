@echo off
setlocal
where pwsh.exe >nul 2>&1
if errorlevel 1 (
    echo PowerShell 7 is required to build DualWave from source.
    pause
    exit /b 1
)
pwsh.exe -NoLogo -NoProfile -File "%~dp0build\local-release.ps1" %*
set "result=%ERRORLEVEL%"
if not "%result%"=="0" (
    echo Packaging failed. Review the error above. Existing downloads were not intentionally replaced.
    pause
)
exit /b %result%
