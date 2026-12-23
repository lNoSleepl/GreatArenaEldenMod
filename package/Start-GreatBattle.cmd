@echo off
setlocal
cd /d "%~dp0"
if not exist "mod\event\m11_10_00_00.emevd.dcx" goto fail
if not exist "mod\regulation.bin" goto fail
if not exist "loader\bin\me3.exe" goto fail
if not exist "GreatBattle.me3" goto fail
findstr /x /c:"start_online = false" GreatBattle.me3 >nul || goto fail
findstr /c:"GB0001.sl2" GreatBattle.me3 >nul || goto fail
"BattleGuard.exe" solo || goto fail
echo Great Battle 0.33 - offline only - GB0001.sl2
echo Please start a NEW character. Do not load a campaign character.
start "" "%~dp0WaveHud.exe"
"loader\bin\me3.exe" launch -p "GreatBattle.me3"
if errorlevel 1 pause
exit /b
:fail
echo Missing files or invalid offline profile. Launch cancelled.
pause
exit /b 1
