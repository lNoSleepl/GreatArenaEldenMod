$ErrorActionPreference='Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$files=@('Setup.ps1','Install-Profiles.ps1','BattleGuard.cs','HardcoreLauncher.cs','TitleWatch.cs','TitleBridge.c') + @(Get-ChildItem -File src,package,Content,GameData,Localization,Registry -Force -Recurse | Where-Object {$_.FullName.Substring($pwd.Path.Length+1) -notmatch '^src\\(bin|obj)\\'} | ForEach-Object {$_.FullName.Substring($pwd.Path.Length+1)} | Sort-Object)
$rows=foreach($n in $files){
$bytes=[Text.Encoding]::UTF8.GetBytes([IO.File]::ReadAllText((Join-Path $pwd $n)).Replace("`r",""))
[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-','')+' '+$n
}
[IO.File]::WriteAllText((Join-Path $pwd 'Setup.sha256'),($rows -join "`n")+"`n",[Text.Encoding]::ASCII)
$pin=(Get-FileHash Setup.sha256).Hash

$p=Join-Path $pwd 'Setup.cmd'
$cmd=[IO.File]::ReadAllText($p)
if([regex]::Matches($cmd,'[A-F0-9]{64}').Count -ne 1){throw 'Expected one installer digest'}
[IO.File]::WriteAllText($p,($cmd -replace '[A-F0-9]{64}',$pin),[Text.Encoding]::ASCII)
