@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Setup.ps1" %*
if errorlevel 1 (
  echo Setup did not finish. See the error above.
  pause
  exit /b 1
)
echo Open the GreatBattle folder.
pause
