@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%PS%" -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; if((Get-FileHash -LiteralPath '.\Setup.sha256').Hash -ne '7AE650A6059C1EE0226E53AF4A79FD0E3BE5E95CB503CA0C8D7ECB1E728F9A89'){throw 'Manifest mismatch'}; $rows=Get-Content -LiteralPath '.\Setup.sha256'; if(@(Get-ChildItem -File src,package -Force).Count+4 -ne $rows.Count){throw 'Unexpected source or package file'}; foreach($row in $rows){$file=Join-Path $pwd $row.Substring(65); $bytes=[Text.Encoding]::UTF8.GetBytes([IO.File]::ReadAllText($file).Replace([string][char]13,'')); if([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-','') -ne $row.Substring(0,64)){throw 'Modified installer source. Download a fresh copy.'}}; Unblock-File -LiteralPath '.\Setup.ps1','.\Install-Profiles.ps1'"
if errorlevel 1 goto fail
"%PS%" -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Setup.ps1" %*
if errorlevel 1 goto fail
echo Open the GreatBattle folder.
pause
exit /b 0
:fail
echo Setup did not finish. See the error above.
pause
exit /b 1