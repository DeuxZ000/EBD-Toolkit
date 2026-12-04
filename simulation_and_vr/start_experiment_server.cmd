@echo off
cd /d "%~dp0"
echo Starting experiment server (2-person test: 1 doctor + 1 nurse)...
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0start_experiment_server.ps1" -Roles "1,1,0"
echo.
echo Link is also saved to C:\EBD-Server\last_link.txt
pause
