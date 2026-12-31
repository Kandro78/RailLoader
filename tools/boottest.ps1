# Starts RailLoader without the game: Boot, Harmony isolation, mods, JSON reading and the BepInEx bridge, in a few seconds.
# Run tools\build.ps1 -Test first. Needs no game lock.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$g = & dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:GameDir
$t = "$root\bin\boottest"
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
[IO.File]::WriteAllText("$t\RailLoader\config.json", '{ "off:test.off": true, "off:BepInEx/railloader.test.off": true }')
# Players get the DLLs from a browser download, and Windows marks those.
Get-ChildItem "$t\RailLoader", "$t\Mods", "$t\BepInEx" -Recurse -Filter *.dll | ForEach-Object { Set-Content -LiteralPath $_.FullName -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3" }
$p = Start-Process "$t\underrail.exe" -WorkingDirectory $t -NoNewWindow -PassThru -RedirectStandardOutput "$t\out.txt" -RedirectStandardError "$t\err.txt"
$null = $p.Handle
if (-not $p.WaitForExit(40000)) { $p.Kill(); 'TIMEOUT' }
"exit code $($p.ExitCode)"
Get-Content "$t\out.txt", "$t\err.txt"
Get-Content "$t\RailLoader\RailLoader.log"
$log = Get-Content "$t\RailLoader\RailLoader.log" -Raw
foreach ($want in '[test.needsbroken] Not loaded: needs the mod "ThrowInLoad"', '[zz.samedll] Disabled for this session. starting: the assembly name "ThrowInHook" is already used',
    '[ThrowInHook] Disabled for this session. Hook ', '[ThrowInHookTwin] Loaded', '[railloader.test.good] Hook static void GoodPlugin::Throws()', 'game 1.3.1.2,', '[test.needsmissing] Not loaded', '[BrokenJson] Not loaded', '[sample.mod] Loaded', '[test.adependent] Loaded',
    '[test.needsoff] Not loaded: needs the mod "test.off", which is switched off', '[test.needsnewer] Not loaded: needs RailLoader 99.0 or newer, installed is ', '[test.needsloader] Loaded') {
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
