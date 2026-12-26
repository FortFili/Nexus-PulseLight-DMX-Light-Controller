@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0COMPILA-E-INSTALLA-UNIFICATO.ps1"
set "rc=%errorlevel%"
pause
exit /b %rc%
