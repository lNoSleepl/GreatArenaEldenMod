function Install-BattleProfiles([string]$OutDir, [string]$LoaderDir, [string]$SeamlessDir) {
    $ErrorActionPreference = 'Stop'
    $settings = Join-Path $OutDir 'SeamlessCoop\ersc_settings.ini'
    $password = [Guid]::NewGuid().ToString('N').Substring(0,20)
    if (Test-Path -LiteralPath $settings) {
        $existing = Get-Content -LiteralPath $settings -Raw
        if ($existing -match '(?m)^cooppassword\s*=\s*([a-zA-Z0-9]+)\s*$') { $password = $Matches[1] }
        else { throw 'Could not read existing session password. Use letters and digits only.' }
    }
    $loader = Join-Path $OutDir 'loader'
    $coop = Join-Path $OutDir 'SeamlessCoop'
    [void][IO.Directory]::CreateDirectory($loader)
    [void][IO.Directory]::CreateDirectory($coop)
    foreach ($name in 'bin','LICENSE-MIT','LICENSE-APACHE') {
        Copy-Item -LiteralPath (Join-Path $LoaderDir $name) -Destination $loader -Recurse -Force
    }
    foreach ($name in 'ersc.dll','crashpad','locale') {
        Copy-Item -LiteralPath (Join-Path $SeamlessDir $name) -Destination $coop -Recurse -Force
    }
    $ini = Get-Content -LiteralPath (Join-Path $SeamlessDir 'ersc_settings.ini') -Raw
    $options = @{cooppassword=$password;save_file_extension='gba';allow_invaders=0;always_spectate_on_death=1;death_debuffs=0;enemy_health_scaling=0;boss_health_scaling=0}
    foreach ($key in $options.Keys) {
        $pattern = '(?m)^' + $key + ' *= *[^\r\n]*'
        if ([regex]::Matches($ini,$pattern).Count -ne 1) {throw "Unexpected Seamless setting: $key"}
        $ini = $ini -replace $pattern, ($key+' = '+$options[$key])
    }
    [IO.File]::WriteAllText($settings,$ini,[Text.Encoding]::ASCII)
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'package') -File | ForEach-Object {
        $content = [IO.File]::ReadAllText($_.FullName) -replace '\r?\n', [Environment]::NewLine
        [IO.File]::WriteAllText((Join-Path $OutDir $_.Name),$content,[Text.Encoding]::ASCII)
    }
    $me3 = Join-Path $loader 'bin\me3.exe'
    foreach ($file in 'GreatBattle.me3','GreatBattle-Coop.me3') {
        & $me3 profile show -f (Join-Path $OutDir $file)
        if ($LASTEXITCODE -ne 0) {throw "Invalid profile: $file"}
    }
}
