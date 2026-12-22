@echo off
setlocal
cd /d "%~dp0"
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File "%~dp0scripts\Build.ps1"
if errorlevel 1 (
    echo Build failed. The previous program was kept.
    if not "%~1"=="--quiet" pause
    exit /b 1
)
echo PhoneToDesk.exe is ready.
if not "%~1"=="--quiet" pause
