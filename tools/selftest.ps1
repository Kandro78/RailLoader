# The self-test in the real game: installs bin\dist and bin\test, starts underrail.exe, lets the self-test mod play
# through its checks, then puts everything back and compares hashes. Run tools\build.ps1 -Test first.
# Needs a save of yours ("Resume Last Saved" is used), Steam running. Screenshots go to bin\shots.
# With TestTools set in Local.props it waits for the shared game lock and runs on a hidden desktop.
# -Steam: installs the two archives of tools\package.ps1 instead, starts the game through Steam on the visible screen and
# checks that RailLoader and the sample mod run in underrail.exe itself, with 4 GB of memory and no errors in the log.
# -VaultVox <folder>: also installs an extracted VaultVox (Nexus: underrailexpedition/mods/39) and checks that both work.
# -Mods <folder>: tests other mods: installs the mods in that folder instead of RailLoader's test mods. One of them has to
# drive the game (derive it from test\SelfTestMod\TestMod.cs). Any warning or error in the log is a failure then.
# -Compatibility120 with -OldGame: exercise the Mods window and award XP to a new 1.2.0.20 player.
# -OldGame <folder>: starts another version of the game from that folder instead, as after an update: RailLoader has to repair
# itself. Goes as far as the main menu. That version uses the same saves folder, which is backed up and restored as always.
param([switch]$Compatibility120, [switch]$Steam, [string]$OldGame, [string]$VaultVox, [string]$Mods, [int]$Timeout = 300, [int]$WaitLock = 120)
$ErrorActionPreference = 'Stop'
if ($Compatibility120 -and (!$OldGame -or $Steam -or $Mods)) { throw 'Use -Compatibility120 with -OldGame only' }
$root = Split-Path $PSScriptRoot
$props = (& dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:GameDir -getProperty:TestTools | ConvertFrom-Json).Properties
$g = if ($OldGame) { $OldGame } else { $props.GameDir }
$docs = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'My Games\Underrail'
$bak = "$root\bin\selftest-backup"
$shots = "$root\bin\shots"
$locked = [bool]$props.TestTools
$hidden = $locked -and -not $Steam
if ($locked) { . "$($props.TestTools)\selftest-common.ps1"; . "$($props.TestTools)\start-hidden-desktop.ps1" }

function Hashes($dir) { Get-ChildItem $dir -Recurse -File | ForEach-Object { $_.FullName.Substring($dir.Length) + ' ' + (Get-FileHash $_.FullName -Algorithm SHA256).Hash } }
function Mirror($from, $to) { robocopy $from $to /MIR /NJH /NJS /NFL /NDL /NP | Out-Null; if ($LASTEXITCODE -ge 8) { throw "copying $from to $to failed" } }
# Everything in the game folder except the 5 GB of game data
function GameFiles { Get-ChildItem $g -Exclude 'data' | ForEach-Object { if ($_.PSIsContainer) { Get-ChildItem $_.FullName -Recurse -File } else { $_ } } | ForEach-Object { "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)" } }
function DataState { Get-ChildItem "$g\data" -Recurse -File | ForEach-Object { "$($_.FullName) $($_.Length) $($_.LastWriteTimeUtc.Ticks)" } }

$ours = 'underrail.exe.config', 'RailLoader', 'Mods', 'BepInEx', 'UnderrailCheats.ini', 'UnderrailCheats.log'
# As its README says for a folder that has them already: without its 0Harmony.dll, and with our underrail.exe.config
$vox = @(); if ($VaultVox) { $vox = @(Get-ChildItem $VaultVox -File | Where-Object Name -notin '0Harmony.dll', 'underrail.exe.config'); if ($vox.Name -notcontains 'UnderrailVaultVox.dll') { throw "no VaultVox in $VaultVox" } }
$ours += @($vox.Name) + 'UnderrailVaultVox_latest.log', 'VaultDocVox.log', 'VaultDocVox_VoiceCache.txt' | Where-Object { $_ }
$game = $null; $ok = $false
$build = "$root\bin"
if ($hidden) { $build = Save-Build "$root\bin\dist", "$root\bin\test"; if ($Mods) { $Mods = Join-Path (Save-Build $Mods) (Split-Path $Mods -Leaf) }; Enter-GameLock 'Underrail' $WaitLock -Weight Light }
elseif ($locked) { Enter-GameLock 'Underrail' $WaitLock -Visible }
try {
    if (Get-Process underrail, UnderrailCheats -ErrorAction SilentlyContinue) { throw 'Close the game first.' }
    # A backup that is still there comes from a run that did not finish; it may be the only good copy of the saves.
    if (Test-Path $bak) { throw "$bak is left from a run that was cut off. Compare it with $docs, then delete it." }
    New-Item "$bak\docs", "$bak\game" -ItemType Directory -Force | Out-Null
    Mirror $docs "$bak\docs"
    $saves = Hashes $docs; $files = GameFiles; $data = DataState
    foreach ($i in $ours) { if (Test-Path "$g\$i") { Move-Item "$g\$i" "$bak\game" } }
    $moved = $true

    if ($Steam) {
        Expand-Archive (Get-ChildItem "$root\release" -Filter 'RailLoader-*.zip' | Where-Object Name -match '^RailLoader-\d').FullName $g
        Expand-Archive (Get-ChildItem "$root\release" -Filter 'RailLoader-Sample-*.zip').FullName "$bak\sample"
        Copy-Item "$bak\sample\Mods" $g -Recurse
        Start-Process 'steam://rungameid/250520'
        $end = (Get-Date).AddSeconds(90)
        while (-not $game -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 500; $game = Get-Process underrail -ErrorAction SilentlyContinue | Select-Object -First 1 }
        if (-not $game) { throw 'Steam did not start the game' }
        $log = "$g\RailLoader\RailLoader.log"
        while (-not $game.HasExited -and (Get-Date) -lt $end -and -not ((Test-Path $log) -and (Select-String $log -Pattern 'Main menu after' -Quiet))) { Start-Sleep -Milliseconds 500 }
        Start-Sleep 5 # a few ticks for the mods
        Add-Type -Namespace RailLoaderTest -Name Memory -MemberDefinition '[DllImport("kernel32.dll")] public static extern IntPtr VirtualQueryEx(IntPtr process, IntPtr address, byte[] info, IntPtr size);'
        $lines = @(Get-Content $log -Encoding UTF8); $lines
        $checks = [ordered]@{
            'the game is running' = -not $game.HasExited
            'started from underrail.exe' = $game.Path -eq "$g\underrail.exe"
            'addresses above 2 GB' = [RailLoaderTest.Memory]::VirtualQueryEx($game.Handle, [IntPtr]3GB, (New-Object byte[] 48), [IntPtr]48) -ne [IntPtr]::Zero
            'main menu reached' = [bool]($lines -match 'Main menu after')
            'sample mod loaded' = [bool]($lines -match 'Loaded Sample Mod')
            'no errors or warnings in the log' = -not ($lines -match ' (ERROR|WARN) ')
        }
        $checks.GetEnumerator() | ForEach-Object { "$(if ($_.Value) { 'PASS' } else { 'FAIL' }) $($_.Key)" }
        $ok = $checks.Values -notcontains $false
        return
    }
    Copy-Item "$build\dist\*" $g -Recurse
    if ($OldGame) {
        New-Item "$g\Mods", "$g\RailLoader\original" -ItemType Directory | Out-Null
        Copy-Item "$build\test\Mods\SampleMod" "$g\Mods" -Recurse
        if ($Compatibility120) {
            $probe = New-Item "$g\Mods\Compatibility120" -ItemType Directory
            Copy-Item "$build\test\Compatibility120.dll" $probe.FullName
            '{"id":"test.compatibility","assembly":"Compatibility120.dll"}' | Set-Content "$probe\mod.json" -Encoding ASCII
        }
        $id = [regex]::Match([IO.File]::ReadAllText("$root\src\RailLoader\Boot.cs"), 'GameBuild = "(.+?)"').Groups[1].Value
        Copy-Item "$($props.GameDir)\underrail.exe" "$g\RailLoader\original\$id.exe"
    }
    elseif ($Mods) { New-Item "$g\Mods" -ItemType Directory | Out-Null; Copy-Item "$Mods\*" "$g\Mods" -Recurse }
    else {
        Copy-Item "$build\test\Mods" $g -Recurse
        [IO.File]::WriteAllText("$g\RailLoader\config.json", '{ "off:TEST.OFF": true, "off:BepInEx/railloader.test.off": true }')
        New-Item "$g\BepInEx" -ItemType Directory | Out-Null
        Copy-Item "$build\test\plugins" "$g\BepInEx" -Recurse
    }
    foreach ($f in $vox) { Copy-Item $f.FullName $g }
    if ($hidden) {
        Copy-Item "$build\test\HiddenBoot.dll" "$g\RailLoader"
        $config = [IO.File]::ReadAllText("$g\underrail.exe.config")
        [IO.File]::WriteAllText("$g\underrail.exe.config", $config.Replace('"RailLoader, Version', '"HiddenBoot, Version').Replace('"RailLoader.Boot"', '"HiddenBoot"'))
    }
    if (Test-Path $shots) { Remove-Item $shots -Recurse -Force }
    New-Item $shots -ItemType Directory | Out-Null
    $env:RAILLOADER_SHOTS = $shots

    if ($hidden) { $game = Start-HiddenSteamGame "$g\underrail.exe" '250520' -Dxvk 'x32' }
    else { $game = Start-Process "$g\underrail.exe" -WorkingDirectory $g -PassThru }
    $log = "$g\RailLoader\RailLoader.log"
    if ($OldGame) {
        $end = (Get-Date).AddSeconds(150); $told = 0
        while ((Get-Date) -lt $end -and -not ((Test-Path $log) -and (Select-String $log -Pattern 'Main menu after' -Quiet)) -and (Get-HiddenJobPids $game)) {
            Start-Sleep -Milliseconds 500
            $box = Get-HiddenWindows $game | Where-Object Title -eq 'RailLoader' | Select-Object -First 1
            if ($box) { $told++; "message: $((Get-HiddenWindowChildren $box.Handle | ForEach-Object Title) -join ' ')"; [void][HiddenDesktop]::PostMessage($box.Handle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep 1 }
        }
        if ($Compatibility120) {
            $end = (Get-Date).AddSeconds(90)
            while ((Get-Date) -lt $end -and (Get-HiddenJobPids $game) -and (Test-Path $log) -and
                !(Select-String $log -Pattern 'PASS compatibility 1.2.0.20| ERROR ' -Quiet)) { Start-Sleep -Milliseconds 500 }
        } else { Start-Sleep 10 } # frames for the mods
        $lines = @(Get-Content $log -Encoding UTF8 -ErrorAction SilentlyContinue); $lines
        $checks = [ordered]@{
            'told the player once' = $told -eq 1
            'repaired' = [bool]($lines -match 'Repaired for this game version')
            'main menu reached' = [bool]($lines -match 'Main menu after')
            'sample mod loaded' = [bool]($lines -match 'Loaded Sample Mod')
            'still running' = [bool](Get-HiddenJobPids $game)
            'no errors' = -not ($lines -match ' ERROR ')
        }
        if ($Compatibility120) {
            $checks['rendered window and narrow frame'] = [bool]($lines -match 'PASS Mods and tooltip rendering')
            $checks['awarded experience'] = [bool]($lines -match 'PASS compatibility 1.2.0.20')
        }
        $checks.GetEnumerator() | ForEach-Object { "$(if ($_.Value) { 'PASS' } else { 'FAIL' }) $($_.Key)" }
        Get-ChildItem $g -Filter 'CrashLog*' | Where-Object { $files -notmatch [regex]::Escape($_.FullName) } | ForEach-Object { "CRASH LOG $($_.Name)"; Get-Content $_.FullName; Remove-Item $_.FullName; $checks['crash'] = $false }
        $ok = $checks.Values -notcontains $false
        return
    }
    $end = (Get-Date).AddSeconds($Timeout); $done = $false; $seen = 0
    while ((Get-Date) -lt $end -and -not $done) {
        Start-Sleep -Milliseconds 500
        if (-not (Test-Path $log)) { continue }
        $lines = @(Get-Content $log -Encoding UTF8)
        if ($hidden) { foreach ($l in $lines[$seen..$lines.Count]) { if ($l -match 'SELFTEST PASS (resolution|save|player)') { Add-Mark $Matches[1] } } }
        $seen = $lines.Count
        $done = [bool]($lines -match 'SELFTEST done')
        if ($lines -match 'SELFTEST FAIL stuck') {
            if ($hidden) { foreach ($w in Get-HiddenWindows $game) { "window [$($w.ClassName)] '$($w.Title)': " + (@(Get-HiddenWindowChildren $w.Handle | ForEach-Object Title) -join ' | ') } }
            break
        }
        if (-not (Get-Process underrail -ErrorAction SilentlyContinue)) { 'The game is no longer running'; break }
    }
    if (Test-Path $log) { Copy-Item $log "$root\bin\selftest.log" -Force; $lines = @(Get-Content $log -Encoding UTF8); $lines }
    if (Test-Path "$g\BepInEx\LogOutput.log") { Copy-Item "$g\BepInEx\LogOutput.log" "$root\bin\selftest-bepinex.log" -Force }
    $crash = @(Get-ChildItem $g -Filter 'CrashLog*')
    foreach ($c in $crash) { if ($files -notmatch [regex]::Escape($c.FullName)) { "CRASH LOG $($c.Name)"; Get-Content $c.FullName; Remove-Item $c.FullName } }
    $fails = @($lines -match 'SELFTEST FAIL').Count
    $ok = $done -and $fails -eq 0
    if ($Mods -and $lines -match ' (ERROR|WARN) ') { $ok = $false; 'FAIL errors or warnings in the log' }
    if ($VaultVox) {
        $voxLog = @(Get-Content "$g\UnderrailVaultVox_latest.log" -Encoding UTF8 -ErrorAction SilentlyContinue)
        $voxLog | Set-Content "$root\bin\selftest-vaultvox.log" -Encoding UTF8
        $checks = [ordered]@{
            'RailLoader started VaultVox' = [bool]($lines -match 'Started VaultVox')
            'VaultVox set its hooks' = [bool]($voxLog -match 'Patches installed')
            'VaultVox spoke' = [bool]($voxLog -match 'Hello dispatched')
            'no errors from VaultVox' = -not ($voxLog -match 'ERROR') -and -not ($lines -match '\[UnderrailVaultVox\]')
        }
        $checks.GetEnumerator() | ForEach-Object { "$(if ($_.Value) { 'PASS' } else { 'FAIL' }) $($_.Key)" }
        if ($checks.Values -contains $false) { $ok = $false }
    }
    if (-not $done) { "NO 'SELFTEST done' (limit $Timeout s)" }
}
finally {
    try {
        $env:RAILLOADER_SHOTS = $null
        if ($hidden -and $game) { Close-HiddenGame $game 'underrail' -GraceSec 0 | Out-Null }
        elseif ($game -and -not $game.HasExited) { Stop-Process -Id $game.Id -Force; $game.WaitForExit() }
        if ($moved) {
            foreach ($i in $ours) { if (Test-Path "$g\$i") { Remove-Item "$g\$i" -Recurse -Force } }
            Get-ChildItem "$bak\game" | Move-Item -Destination $g
            Mirror "$bak\docs" $docs
            $diffs = @(Compare-Object $saves @(Hashes $docs)) + @(Compare-Object $files @(GameFiles)) + @(Compare-Object $data @(DataState))
            if ($diffs) { $ok = $false; "NOT RESTORED:"; $diffs | ForEach-Object InputObject; "backup kept in $bak" }
            else { Remove-Item $bak -Recurse -Force; "Saves, config.dat, game folder and data restored: $($saves.Count) save files hash-equal, $($files.Count + $data.Count) game files unchanged" }
        }
    }
    finally { if ($locked) { Exit-GameLock } }
    if ($Steam -or $OldGame) { if ($ok) { 'RESULT: all checks passed' } else { 'RESULT: FAILED'; exit 1 } }
}
if ($ok) { 'RESULT: all checks passed' } else { 'RESULT: FAILED'; exit 1 }
