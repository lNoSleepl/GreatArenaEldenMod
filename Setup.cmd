@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%PS%" -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; if((Get-FileHash -LiteralPath '.\Setup.sha256').Hash -ne '6B413451E6A2D1C40D598AFC410468B4F24FD4D50C77B3B535A2801FED9A3B73'){throw 'Manifest mismatch'}; $rows=Get-Content -LiteralPath '.\Setup.sha256'; if(@(Get-ChildItem -File src,package,Content,GameData,Localization,Registry -Force -Recurse | Where-Object {$_.FullName.Substring($pwd.Path.Length+1) -notin 'package\Start-GreatBattle.cmd','package\Start-Coop.cmd','package\Hardcore-Solo.me3','package\Hardcore-Party.me3','package\GreatBattle-Coop.me3','src\Hud\WaveDX.cpp','src\Hud\WaveDXTest.cpp' -and $_.FullName.Substring($pwd.Path.Length+1) -notmatch '^src\\(bin|obj)\\'}).Count+6 -ne $rows.Count){throw 'Unexpected source or package file'}; foreach($row in $rows){$file=Join-Path $pwd $row.Substring(65); $bytes=[Text.Encoding]::UTF8.GetBytes([IO.File]::ReadAllText($file).Replace([string][char]13,'')); if([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-','') -ne $row.Substring(0,64)){throw 'Modified installer source. Download a fresh copy.'}}; Unblock-File -LiteralPath '.\Setup.ps1','.\Install-Profiles.ps1'"
if errorlevel 1 goto fail
"%PS%" -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Setup.ps1" %*
if errorlevel 1 goto fail
echo Done.
pause
exit /b 0
:fail
echo Setup did not finish. See the error above.
pause
exit /b 1
