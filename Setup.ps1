[CmdletBinding()]
param([string]$Game, [switch]$VerifyOnly, [switch]$Diagnose)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
function Get-BattleDigest([string]$path, [string]$algorithm = 'SHA256') {
    $hash = if ($algorithm -eq 'SHA512') { [Security.Cryptography.SHA512]::Create() } else { [Security.Cryptography.SHA256]::Create() }
    $stream = [IO.File]::OpenRead($path)
    try { return [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $hash.Dispose() }
}
$root = $PSScriptRoot
$work = Join-Path $root 'work'
$outDir = Join-Path $root 'GreatBattle'
$env:DOTNET_CLI_HOME = $work
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = 'true'
[void][IO.Directory]::CreateDirectory($work)
Add-Type -AssemblyName System.IO.Compression.FileSystem
. (Join-Path $root 'Install-Profiles.ps1')

function Install-BattleNativeModules([string]$source,[string]$destination) {
    $expected = @{
        'WaveDX.dll' = '9F9B2D21F1E8C44EBE6A760531A11FC5F8505C2FD036ABF607913BBFB952EDEF'
        'TitleBridge.dll' = '890E883903716BEFF7EF25BBFD885313202EDEB5893CEBDE71A52F08302A41D1'
        'CoopLog.dll' = '65C13D0F78A35A25F6D2C53BA301D067FAB13A5705076578784AD9B474817C9D'
    }
    foreach ($name in $expected.Keys) {
        $path = Join-Path $source $name
        if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-BattleDigest $path) -ne $expected[$name]) {
            throw "Missing or modified native module $name. Extract the full Great Battle archive including its native folder."
        }
    }
    if (!$destination) { return }
    Write-Host 'Installing verified Great Battle modules. No Zig download required.'
    foreach ($name in $expected.Keys) {
        $target = Join-Path $destination $name
        Copy-Item -LiteralPath (Join-Path $source $name) -Destination $target -Force
        if ((Get-BattleDigest $target) -ne $expected[$name]) {throw "Copy verification failed for $name"}
    }
}
$nativeDir = Join-Path $root 'native'
Install-BattleNativeModules $nativeDir $null
function Find-BattleGame {
    $steam = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
    if (-not $steam) {return}
    $locations = @($steam)
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
        foreach ($line in (Get-Content -LiteralPath $vdf)) {
            if ($line -match '"path"\s+"([^"]+)"') { $locations += $Matches[1].Replace('\\','\') }
        }
    }
    foreach ($library in $locations) {
        $path = Join-Path $library 'steamapps\common\ELDEN RING\Game'
        if (Test-Path -LiteralPath (Join-Path $path 'eldenring.exe')) {return $path}
    }
}
function Save-BattleArchive($name,$url,$digest,$zip,$algorithm) {
    $curl = Join-Path $env:SystemRoot 'System32\curl.exe'
    $part = "$zip.$([Guid]::NewGuid().ToString('N')).part"
    $previous = [Net.ServicePointManager]::SecurityProtocol
    try {
        if ($previous -ne 0) {
            [Net.ServicePointManager]::SecurityProtocol = $previous -bor [Net.SecurityProtocolType]::Tls12
        }
        Write-Host "Downloading $name from $url"
        for ($attempt = 1; $attempt -le 3; $attempt++) {
            try {
                if ($attempt -eq 2 -and (Test-Path -LiteralPath $curl -PathType Leaf)) {
                    & $curl --disable --fail --location --proto '=https' --proto-redir '=https' --connect-timeout 25 --max-time 1800 --silent --show-error --output $part $url
                    if ($LASTEXITCODE -ne 0) { throw "curl.exe exit code $LASTEXITCODE" }
                } else {
                    Invoke-WebRequest -Uri $url -OutFile $part -UseBasicParsing -TimeoutSec 1800 -ErrorAction Stop
                }
                if ((Get-BattleDigest $part $algorithm) -ne $digest) {
                    throw "Checksum mismatch for $name. The downloaded file was rejected."
                }
                if ([IO.File]::Exists($zip)) {
                    [IO.File]::Replace($part,$zip,"$zip.$([Guid]::NewGuid().ToString('N')).invalid")
                } else {
                    [IO.File]::Move($part,$zip)
                }
                return
            } catch {
                Write-Warning "$name (attempt $attempt/3): $($_.Exception.Message)"
                if ($attempt -lt 3) { Start-Sleep -Seconds ($attempt * 2) }
            } finally {
                if ([IO.File]::Exists($part)) { [IO.File]::Delete($part) }
            }
        }
        throw "Could not download $name. Open this URL in a browser or use another connection:`n$url`nSave the ZIP without extracting it as:`n$zip`nThen run Setup.cmd again."
    } finally {
        [Net.ServicePointManager]::SecurityProtocol = $previous
    }
}

function Get-BattleTool($name,$url,$digest,$file) {
    $zip = Join-Path $work "$name.zip"
    $folder = Join-Path $work $name
    $algorithm = if ($digest.Length -eq 128) {'SHA512'} else {'SHA256'}
    if (-not [IO.File]::Exists($zip) -or (Get-BattleDigest $zip $algorithm) -ne $digest) {
        if ([IO.File]::Exists($zip)) { Write-Warning "Invalid or incomplete cache: $zip. Downloading a verified replacement." }
        Save-BattleArchive $name $url $digest $zip $algorithm
    }
    if (-not (Test-Path -LiteralPath (Join-Path $folder '.complete'))) {
        if (Test-Path -LiteralPath $folder) { throw "Incomplete extraction. Move $folder aside and retry." }
        Write-Host "Extracting $name"
        [IO.Compression.ZipFile]::ExtractToDirectory($zip,$folder)
        [IO.File]::WriteAllText((Join-Path $folder '.complete'),$digest)
    }
    if (-not (Test-Path -LiteralPath (Join-Path $folder $file))) {throw "Missing $file"}
    # Revalidate extracted dependencies against the pinned archive on reuse.
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($entry in $archive.Entries) {
            if (!$entry.Name) {continue}
            $path = Join-Path $folder $entry.FullName
            $stream = $entry.Open()
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $expectedFile = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
            finally { $stream.Dispose(); $sha.Dispose() }
            if ((Get-BattleDigest $path) -ne $expectedFile) {throw "Cached file mismatch in $name. Extract the mod in a clean directory."}
        }
    } finally { $archive.Dispose() }
    return $folder
}

if (-not $Game) { $Game = Find-BattleGame }
if (-not $Game) { $Game = (Read-Host 'Enter the Elden Ring Game directory').Trim('"') }
$Game = (Resolve-Path -LiteralPath $Game).Path
if (-not (Test-Path -LiteralPath (Join-Path $Game 'eldenring.exe'))) {throw 'Choose the folder containing eldenring.exe.'}
if ($root.StartsWith($Game,[StringComparison]::OrdinalIgnoreCase)) {throw 'Extract this project outside Game.'}
$compatibility = Get-Content -LiteralPath (Join-Path $root 'GameData\11730034\Compatibility.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$issues = @()
if ((Get-BattleDigest (Join-Path $Game 'regulation.bin')) -ne $compatibility.regulationSHA256) {
    $issues += "Unsupported regulation.bin. Expected unmodified $($compatibility.version)."
}
if ((Get-BattleDigest (Join-Path $Game 'eldenring.exe')) -ne $compatibility.executableSHA256) {
    $issues += "Unsupported eldenring.exe. Native modules require the verified $($compatibility.executableVersion) build."
}
if ($issues.Count) {
    $issues | Set-Content -LiteralPath (Join-Path $work 'GreatBattle-Compatibility.log') -Encoding UTF8
    throw (($issues -join ' ') + ' No changes made to Game.')
}
$env:GREAT_BATTLE_GAME = $Game
$env:GREAT_BATTLE_OUTPUT = $outDir
$localDocs = Join-Path $root 'docs'
$env:GREAT_BATTLE_REPORTS = if (Test-Path -LiteralPath $localDocs -PathType Container) { $localDocs } else { $null }
$smith = Get-BattleTool 'Smithbox' 'https://github.com/vawser/Smithbox/releases/download/3.0.0/Smithbox-3.0.0.zip' 'f7a7f4f5439ec317161efc87a0b6412f764ea64d0b167c8233c0e73d1e52e024' 'Libs\Andre.SoulsFormats.dll'
$me3 = Get-BattleTool 'me3-0.13.0' 'https://github.com/garyttierney/me3/releases/download/v0.13.0/me3-windows-amd64.zip' 'a8b693c574106f20532ab1e8b58b2452f37370679b938a884fe75f87f9b68c2b' 'bin\me3.exe'
$ersc = Get-BattleTool 'Seamless-2.0.3' 'https://github.com/yuiamoroll/EldenRingSeamlessCoopRelease/releases/download/v2.0.3/_ersc_release_2_0_3.zip' 'dd784f4fd1ccfb387e6bc4adf85c6192b4becca47b85414f7275f3a489e773fa' 'SeamlessCoop\ersc.dll'
$dotnet = (Get-Command dotnet.exe -ErrorAction SilentlyContinue).Source
if (-not $dotnet -or -not ((& $dotnet --list-sdks) -match '^11\.')) {
    $sdk = Get-BattleTool 'sdk-11.0.101' 'https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.101/dotnet-sdk-11.0.101-win-x64.zip' '990af75124d50732a6a9455cef83ed6bdccb47e46a0aec558cddebcc7767efb7e2d84e1464dbf14f9343d00fbbee24ab43d3a82be0752e0736103a6be73d788f' 'dotnet.exe'
    $dotnet = Join-Path $sdk 'dotnet.exe'
}
$build = Join-Path $work 'build'
Push-Location $work
try {
    & $dotnet build (Join-Path $root 'src\battle.csproj') -c Release -o $build --nologo
    if ($LASTEXITCODE -ne 0) {throw 'Compilation failed.'}
    Copy-Item -LiteralPath (Join-Path $Game 'oo2core_6_win64.dll') -Destination $build -Force
    Copy-Item -LiteralPath (Join-Path $smith 'Libs\libzstd.dll') -Destination $build -Force
    if ($Diagnose) {
        & $dotnet (Join-Path $build 'battle.dll') diagnose
        if ($LASTEXITCODE -ne 0) {throw 'Compatibility check failed. See work\GreatBattle-Compatibility.log'}
        Write-Host 'Compatibility checks passed. See work\GreatBattle-Compatibility.log'
    } elseif ($VerifyOnly) {
        & $dotnet (Join-Path $build 'battle.dll') verify
        if ($LASTEXITCODE -ne 0) {throw 'Verification failed.'}
    } else {
        & $dotnet (Join-Path $build 'battle.dll')
        if ($LASTEXITCODE -ne 0) {throw 'Generation failed.'}
        Install-BattleNativeModules $nativeDir $outDir
        Install-BattleProfiles $outDir $me3 (Join-Path $ersc 'SeamlessCoop')
        Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $outDir -Force
        if ($env:GREAT_BATTLE_REPORTS) {
            Copy-Item -LiteralPath $localDocs -Destination $outDir -Recurse -Force
        }
        Write-Host "Ready: $outDir\Start-Coop.cmd, Start-GreatBattle.cmd, Hardcore-Solo.exe, Hardcore-Party.exe"
    }
} finally { Pop-Location }
