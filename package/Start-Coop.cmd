@echo off
setlocal
cd /d "%~dp0"
if not exist "coop\event\m11_10_00_00.emevd.dcx" goto fail
if not exist "coop\regulation.bin" goto fail
if not exist "loader\bin\me3.exe" goto fail
if not exist "GreatBattle-Coop.me3" goto fail
if not exist "SeamlessCoop\ersc.dll" goto fail
if not exist "SeamlessCoop\ersc_settings.ini" goto fail
findstr /x /c:"start_online = false" GreatBattle-Coop.me3 >nul || goto fail
findstr /c:"SeamlessCoop/ersc.dll" GreatBattle-Coop.me3 >nul || goto fail
findstr /x /c:"save_file_extension = gba" SeamlessCoop\ersc_settings.ini >nul || goto fail
findstr /r /b /c:"cooppassword = [a-zA-Z0-9]" SeamlessCoop\ersc_settings.ini >nul || goto fail
findstr /x /c:"enemy_health_scaling = 0" SeamlessCoop\ersc_settings.ini >nul || goto fail
findstr /x /c:"boss_health_scaling = 0" SeamlessCoop\ersc_settings.ini >nul || goto fail
findstr /x /c:"allow_invaders = 0" SeamlessCoop\ersc_settings.ini >nul || goto fail
"BattleGuard.exe" coop || goto fail
echo Great Battle 0.33 - Seamless Co-op - ER0000.gba
echo Both players need the same version and session password.
start "" "%~dp0WaveHud.exe"
"loader\bin\me3.exe" launch -p "GreatBattle-Coop.me3"
if errorlevel 1 pause
exit /b
:fail
echo Missing game files, incorrect HP scaling, save extension or missing password.
echo Check SeamlessCoop\ersc_settings.ini or run Setup.cmd again.
pause
exit /b 1
