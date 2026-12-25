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
    # Avoid a blocking locale warning over the fullscreen game for English-only Seamless builds.
    $normalIni = $ini
    $locales = @(Get-ChildItem -LiteralPath (Join-Path $coop 'locale') -File -Filter '*.json')
    if ($locales.Count -eq 1 -and $locales[0].Name -eq 'english.json') {
        $normalIni = $ini -replace '(?m)^mod_language_override[ \t]*=[ \t]*(?=\r?$)', 'mod_language_override = english'
    }
    [IO.File]::WriteAllText($settings,$normalIni,[Text.Encoding]::ASCII)
    foreach ($name in 'GreatBattle.me3','Hardcore.me3') {
        $source = Join-Path $PSScriptRoot "package\$name"
        $content = [IO.File]::ReadAllText($source) -replace '\r?\n', [Environment]::NewLine
        [IO.File]::WriteAllText((Join-Path $OutDir $name),$content,[Text.Encoding]::ASCII)
    }
    $hardCoop = Join-Path $OutDir 'HardcoreSeamless'
    [void][IO.Directory]::CreateDirectory($hardCoop)
    foreach ($name in 'ersc.dll','crashpad','locale') {
        Copy-Item -LiteralPath (Join-Path $coop $name) -Destination $hardCoop -Recurse -Force
    }
    $hardIni = $ini.Replace('save_file_extension = gba','save_file_extension = gbh').Replace("cooppassword = $password","cooppassword = HC$password")
    [IO.File]::WriteAllText((Join-Path $hardCoop 'ersc_settings.ini'),$hardIni,[Text.Encoding]::ASCII)
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $launcher = Join-Path $PSScriptRoot 'HardcoreLauncher.cs'
    $timings = Join-Path $PSScriptRoot 'src\Launcher\LoadTimings.cs'
    $stamp = Join-Path $PSScriptRoot 'src\DeathCode.cs'
    $guard = Join-Path $PSScriptRoot 'BattleGuard.cs'
    $manifest = Join-Path $PSScriptRoot 'work\battle.files'
    $hud = Join-Path $OutDir 'WaveHud.exe'
    & $csc /nologo /optimize+ /platform:x64 /target:winexe "/out:$hud" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll (Join-Path $PSScriptRoot 'src\Hud\WaveHud.cs')
    if ($LASTEXITCODE -ne 0) {throw 'Wave HUD compilation failed'}
    $files = @('WaveHud.exe','WaveDX.dll','CoopLog.dll','TitleBridge.dll','loader\bin\me3.exe','loader\bin\me3-launcher.exe','loader\bin\me3_mod_host.dll',
        'GreatBattle.me3','Hardcore.me3')
    foreach ($folder in 'SeamlessCoop','HardcoreSeamless') {
        $files += "$folder\ersc.dll","$folder\crashpad\crashpad_handler.exe"
    }
    foreach ($folder in 'hardcore-coop') {
        $files += Get-ChildItem -LiteralPath (Join-Path $OutDir "$folder\event") -File -Filter '*.emevd.dcx' |
            ForEach-Object { "$folder\event\$($_.Name)" }
    }
    $rows = foreach ($relative in $files) {
        (Get-BattleDigest (Join-Path $OutDir $relative))+' '+$relative
    }
    [IO.File]::WriteAllLines($manifest,[string[]]$rows,[Text.Encoding]::ASCII)
    foreach ($mode in 'Seamless','Test') {
        $output = Join-Path $OutDir 'Hardcore.exe'
        $kind = 'winexe'
        if ($mode -eq 'Test') {
            $kind = 'exe'
            $output = Join-Path $PSScriptRoot 'work\Hardcore-Test.exe'
        }
        & $csc /nologo /optimize+ /codepage:65001 "/define:$($mode.ToUpperInvariant())" "/target:$kind" "/out:$output" /reference:System.Windows.Forms.dll "/resource:$manifest,battle.files" $launcher $stamp $guard $timings (Join-Path $PSScriptRoot 'TitleWatch.cs')
        if ($LASTEXITCODE -ne 0) {throw "Hardcore launcher compilation failed: $mode"}
    }
    & $output
    if ($LASTEXITCODE -ne 0) {throw 'Hardcore synthetic save tests failed'}
    $normal = Join-Path $OutDir 'GreatBattle.exe'
    & $csc /nologo /optimize+ /codepage:65001 /target:winexe "/out:$normal" /reference:System.Windows.Forms.dll "/resource:$manifest,battle.files" (Join-Path $PSScriptRoot 'src\Launcher\NormalLauncher.cs') $guard $timings
    if ($LASTEXITCODE -ne 0) {throw 'Normal launcher compilation failed'}
    $probe = Start-Process -FilePath $normal -ArgumentList 'check' -WindowStyle Hidden -Wait -PassThru
    if ($probe.ExitCode -ne 0) {throw 'Normal launcher verification failed'}
    $checker = Join-Path $OutDir 'BattleGuard.exe'
    & $csc /nologo /optimize+ /codepage:65001 /define:GUARD /target:exe "/out:$checker" "/resource:$manifest,battle.files" $guard
    if ($LASTEXITCODE -ne 0) {throw 'Integrity checker compilation failed'}
    & $checker check
    if ($LASTEXITCODE -ne 0) {throw 'Post-install integrity verification failed'}
    $me3 = Join-Path $loader 'bin\me3.exe'
    foreach ($file in 'GreatBattle.me3','Hardcore.me3') {
        & $me3 profile show -f (Join-Path $OutDir $file)
        if ($LASTEXITCODE -ne 0) {throw "Invalid profile: $file"}
    }
    # Retire only obsolete launch files, keeping backups outside the game folder.
    $archive = Join-Path $PSScriptRoot ("work\old-launchers-" + [Guid]::NewGuid().ToString("N"))
    foreach ($name in 'Start-GreatBattle.cmd','Start-Coop.cmd','Hardcore-Solo.exe','Hardcore-Party.exe','Hardcore-Solo.me3','Hardcore-Party.me3','GreatBattle-Coop.me3') {
        $old = Join-Path $OutDir $name
        if (Test-Path -LiteralPath $old -PathType Leaf) {
            [void][IO.Directory]::CreateDirectory($archive)
            Move-Item -LiteralPath $old -Destination (Join-Path $archive ($name+'.bak'))
        }
    }
}
