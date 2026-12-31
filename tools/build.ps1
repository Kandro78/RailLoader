# Builds RailLoader into bin\dist (laid out like the game folder). -Test also builds the test mods into bin\test.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$paths = & dotnet msbuild "$root\src\SDK\RailLoader.SDK.csproj" -getProperty:GameDir -getProperty:BepInExDir -getProperty:CheatMenuProject | ConvertFrom-Json
$bep = $paths.Properties.BepInExDir
foreach ($needed in "$($paths.Properties.GameDir)\underrail.exe", "$bep\BepInEx.NET.Common.dll") { if (-not (Test-Path $needed)) { throw "$needed is missing, see README.md" } }
$dist = "$root\bin\dist"
function Build($project, $out) {
    $text = & dotnet build $project -c Release -o $out -v q -nologo @args
    if ($LASTEXITCODE) { $text | Where-Object { $_ -match 'error' } | Sort-Object -Unique; throw "$project failed" }
}
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$lib = (New-Item "$dist\RailLoader\lib" -ItemType Directory -Force).FullName
Build "$root\src\RailLoader\RailLoader.csproj" "$root\bin\loader"
Copy-Item "$root\src\underrail.exe.config" $dist
Copy-Item "$root\bin\loader\RailLoader.dll" "$dist\RailLoader"
Copy-Item "$root\bin\loader\RailLoader.SDK.dll", "$root\bin\loader\RailLoader.SDK.xml" $lib
# HarmonyX, MonoMod, Cecil and BepInEx, unchanged from BepInEx 6.0.0-pre.2 (NET.Framework, x86)
Copy-Item "$bep\*.dll" $lib
Get-ChildItem $lib | ForEach-Object { $_.IsReadOnly = $false }   # some unzip tools mark them read-only
Build "$root\Examples\SampleMod\src\SampleMod.csproj" "$root\bin\sample" "-p:SdkDir=$lib"

if ($Test) {
    $mods = "$root\bin\test\Mods"
    if (Test-Path "$root\bin\test") { Remove-Item "$root\bin\test" -Recurse -Force }
    New-Item $mods, "$root\bin\test\plugins" -ItemType Directory -Force | Out-Null
    Copy-Item "$root\test\mods\*" $mods -Recurse
    foreach ($where in 'ThrowInLoad', 'ThrowInEvent', 'ThrowInHook', 'ThrowInHookTwin') {
        Build "$root\test\ThrowingMod\ThrowingMod.csproj" "$root\bin\obj\$where" "-p:Where=$where"
        Copy-Item "$root\bin\obj\$where\$where.dll" "$mods\$where"
    }
    Copy-Item "$mods\ThrowInHook\ThrowInHook.dll" "$mods\zz.samedll"
    Build "$root\test\SelfTestMod\SelfTestMod.csproj" "$root\bin\obj\selftest"
    Copy-Item "$root\bin\obj\selftest\RailLoaderSelfTest.dll" "$mods\RailLoaderSelfTest"
    Copy-Item "$root\Examples\SampleMod" $mods -Recurse
    Remove-Item "$mods\SampleMod\src" -Recurse
    Copy-Item "$root\bin\sample\SampleMod.dll" "$mods\SampleMod"
    Build "$root\test\Compatibility120\Compatibility120.csproj" "$root\bin\obj\compatibility120"
    Copy-Item "$root\bin\obj\compatibility120\Compatibility120.dll" "$root\bin\test"
    Build "$root\test\HiddenBoot\HiddenBoot.csproj" "$root\bin\obj\hiddenboot"
    Copy-Item "$root\bin\obj\hiddenboot\HiddenBoot.dll" "$root\bin\test"
    Build "$root\test\BepInExPlugin\BepInExPlugin.csproj" "$root\bin\obj\bepinex"
    Copy-Item "$root\bin\obj\bepinex\RailLoaderTest.BepInEx.dll" "$root\bin\test\plugins"
    # Coexistence with a large real plugin; left out when its source is not there.
    if ($paths.Properties.CheatMenuProject) {
        Build $paths.Properties.CheatMenuProject "$root\bin\obj\cheatmenu"
        Copy-Item "$root\bin\obj\cheatmenu\UnderrailCheats.BepInEx.dll" "$root\bin\test\plugins"
    }
}
Get-ChildItem $dist -Recurse -File | ForEach-Object { $_.FullName.Substring($dist.Length + 1) }
