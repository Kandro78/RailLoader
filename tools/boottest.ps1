# Starts RailLoader without the game: Boot, Harmony isolation, mods, JSON reading and the BepInEx bridge, in a few seconds.
# Run tools\build.ps1 -Test first. Needs no game lock.
# -OldGame <underrail.exe of another version>: starts against that build instead, so RailLoader has to repair itself.
# Needs TestTools in Local.props.
param([string]$OldGame)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$g = & dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:GameDir
$t = "$root\bin\boottest$(if ($OldGame) { '-old' })"
if (Test-Path $t) { Remove-Item $t -Recurse -Force }
New-Item "$t\BepInEx" -ItemType Directory -Force | Out-Null
Copy-Item "$root\bin\dist\*" $t -Recurse
Copy-Item "$root\bin\test\Mods" $t -Recurse
Remove-Item "$t\Mods\RailLoaderSelfTest\RailLoaderSelfTest.dll", "$t\Mods\RailLoaderSelfTest\mod.json"
Copy-Item "$root\bin\test\plugins" "$t\BepInEx" -Recurse
Copy-Item "$g\underrail.exe" "$t\underrail.dll"
Copy-Item "$g\*.dll" $t   # also an older 0Harmony.dll of another mod, if there is one: it must not be picked up
& C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe -nologo -platform:x86 "-out:$t\host.exe" "-r:$t\RailLoader\lib\0Harmony.dll" "$root\test\BootHost\Host.cs" "$root\test\BootHost\ReturnTypes.cs"
Move-Item "$t\host.exe" "$t\underrail.exe"   # renamed afterwards: the assembly itself must not be called "underrail"
[IO.File]::WriteAllText("$t\RailLoader\config.json", '{ "off:TEST.OFF": true, "off:BepInEx/railloader.test.off": true }')
# Players get the DLLs from a browser download, and Windows marks those.
Get-ChildItem "$t\RailLoader", "$t\Mods", "$t\BepInEx" -Recurse -Filter *.dll | ForEach-Object { Set-Content -LiteralPath $_.FullName -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3" }
if ($OldGame) {
    . "$(& dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:TestTools)\start-hidden-desktop.ps1"
    $build = [regex]::Match([IO.File]::ReadAllText("$root\src\RailLoader\Boot.cs"), 'GameBuild = "(.+?)"').Groups[1].Value
    New-Item "$t\RailLoader\original" -ItemType Directory | Out-Null
    Move-Item "$t\underrail.dll" "$t\RailLoader\original\$build.exe"
    Copy-Item $OldGame "$t\underrail.dll"
    # Reuse the loader cache, but replace a mod without changing its timestamp.
    $probe = New-Item "$t\Mods\CacheProbe" -ItemType Directory
    '{"id":"test.cache","assembly":"Probe.dll"}' | Set-Content "$probe\mod.json" -Encoding ASCII
    foreach ($run in 1, 2) {
        ('using RailLoader.SDK; public class Probe:RailMod {public override void Load(){Log.Info("CACHE BUILD ' + $run + '");}}') | Set-Content "$t\Probe.cs" -Encoding ASCII
        & C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe -nologo -platform:x86 -target:library "-out:$probe\Probe.dll" "-r:$t\RailLoader\lib\RailLoader.SDK.dll" "$t\Probe.cs"
        if ($LASTEXITCODE) { throw 'Failed to compile the cache probe' }
        (Get-Item "$probe\Probe.dll").LastWriteTimeUtc = [datetime]'2026-02-01T10:00:00Z'
        $clock = [Diagnostics.Stopwatch]::StartNew(); $told = 0
        $h = Start-HiddenProcess "$env:SystemRoot\System32\cmd.exe" -ArgumentList '/c', ".\underrail.exe repaired > out$run.txt 2>&1" -WorkingDirectory $t -NoClipGuard
        try {
            while (-not $h.Process.HasExited -and $clock.Elapsed.TotalSeconds -lt 120) {
                Start-Sleep -Milliseconds 200
                $box = Get-HiddenWindows $h | Where-Object Title -eq 'RailLoader' | Select-Object -First 1
                if ($box) { $told++; "message: $((Get-HiddenWindowChildren $box.Handle | ForEach-Object Title) -join ' ')"; [void][HiddenDesktop]::PostMessage($box.Handle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep 1 }
            }
            if (-not $h.Process.HasExited) { 'TIMEOUT'; $bad = $true } elseif ($h.Process.ExitCode) { "exit code $($h.Process.ExitCode)"; $bad = $true }
        }
        finally { Close-HiddenDesktop $h }
        "start $run took $([int]$clock.Elapsed.TotalSeconds) s"
        if ($told -ne 2 - $run) { "$told messages at start $run"; $bad = $true }
        Get-Content "$t\out$run.txt"
        if (-not (Select-String -Path "$t\RailLoader\RailLoader.log" -SimpleMatch "[test.cache] CACHE BUILD $run" -Quiet)) {
            "WRONG CACHED MOD on start $run"
            $bad = $true
        }
    }
    $log = @(Get-Content "$t\RailLoader\RailLoader.log" -Encoding UTF8); $log
    if (-not ($log -match 'Repaired for this game version')) { 'NOT REPAIRED'; $bad = $true }
    if ($log -match 'did not start|is not available|Problem') { 'PARTS DO NOT WORK'; $bad = $true }
    if ($bad) { 'REPAIR TEST FAILED'; exit 1 } else { 'REPAIR TEST PASSED'; exit 0 }
}
$p = Start-Process "$t\underrail.exe" -WorkingDirectory $t -NoNewWindow -PassThru -RedirectStandardOutput "$t\out.txt" -RedirectStandardError "$t\err.txt"
$null = $p.Handle
if (-not $p.WaitForExit(40000)) { $p.Kill(); 'TIMEOUT' }
"exit code $($p.ExitCode)"
Get-Content "$t\out.txt", "$t\err.txt"
Get-Content "$t\RailLoader\RailLoader.log"
$log = Get-Content "$t\RailLoader\RailLoader.log" -Raw
foreach ($want in '[test.needsbroken] Not loaded: needs the mod "ThrowInLoad"', '[zz.samedll] Disabled for this session. starting: the assembly name "ThrowInHook" is already used',
    '[ThrowInHook] Disabled for this session. Hook ', '[ThrowInHookTwin] Loaded', '[railloader.test.good] Hook static void GoodPlugin::Throws()', 'game 1.3.1.2,', '[test.needsmissing] Not loaded', '[BrokenJson] Not loaded', '[sample.mod] Loaded', '[test.adependent] Loaded',
    '[test.needsoff] Not loaded: needs the mod "test.off", which is switched off', '[test.needsnewer] Not loaded: needs RailLoader 99.0 or newer, installed is ', '[test.needsloader] Loaded', '[test.invalid] Not loaded: invalid minimum version', '[TEST.ZFIRST] Not loaded: the id', '[railloader] Not loaded: the id') {
    if (-not $log.Contains($want)) { "MISSING IN LOG: $want"; $bad = $true }
}
if ($log.Contains('[ThrowInHookTwin] Disabled')) { 'WRONG MOD DISABLED: the twin of ThrowInHook'; $bad = $true }
if ($log -match '\[(test\.off|railloader\.test\.off)\]') { 'SWITCHED OFF, BUT IN THE LOG'; $bad = $true }

# A broken installation: the player is told and the game starts. On a hidden desktop, so only with TestTools in Local.props.
$tools = & dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:TestTools
if ($tools) {
    . "$tools\start-hidden-desktop.ps1"
    Remove-Item "$t\RailLoader\lib\RailLoader.SDK.dll"
    $h = Start-HiddenProcess "$t\underrail.exe" -NoClipGuard
    try {
        $end = (Get-Date).AddSeconds(20); $box = $null
        while (-not $box -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 200; $box = Get-HiddenWindows $h | Where-Object Title -eq 'RailLoader' | Select-Object -First 1 }
        if ($box) { "message: $((Get-HiddenWindowChildren $box.Handle | ForEach-Object Title) -join ' ')"; [void][HiddenDesktop]::PostMessage($box.Handle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
        else { 'NO MESSAGE from a broken installation'; $bad = $true }
        if (-not $h.Process.WaitForExit(10000)) { 'the start did not go on after the message'; $bad = $true }
    }
    finally { Close-HiddenDesktop $h }
}
if ($p.ExitCode -or $bad) { 'BOOT TEST FAILED'; exit 1 } else { 'BOOT TEST PASSED' }
