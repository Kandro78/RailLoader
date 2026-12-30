# Builds the release archives into release\ and refuses to if anything in them does not belong there.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
& "$PSScriptRoot\build.ps1" | Out-Null
$version = [Reflection.AssemblyName]::GetAssemblyName("$root\bin\dist\RailLoader\RailLoader.dll").Version.ToString(3)
$stage = "$root\bin\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

# RailLoader-x.zip: extracted into the game folder
New-Item "$stage\main", "$stage\sdk" -ItemType Directory -Force | Out-Null
Copy-Item "$root\bin\dist\*" "$stage\main" -Recurse
Copy-Item "$root\LICENSE" "$stage\main\RailLoader\LICENSE.txt"
Copy-Item "$root\licenses" "$stage\main\RailLoader" -Recurse
# RailLoader-Sample-x.zip: for authors
Copy-Item "$root\AUTHORING.md" "$stage\sdk"
Copy-Item "$root\LICENSE" "$stage\sdk\LICENSE.txt"
New-Item "$stage\sdk\Mods\SampleMod\patches", "$stage\sdk\Mods\SampleMod\src" -ItemType Directory -Force | Out-Null
Copy-Item "$root\Examples\SampleMod\mod.json", "$root\bin\sample\SampleMod.dll" "$stage\sdk\Mods\SampleMod"
Copy-Item "$root\Examples\SampleMod\patches\*.json" "$stage\sdk\Mods\SampleMod\patches"
Copy-Item "$root\Examples\SampleMod\src\*.cs", "$root\Examples\SampleMod\src\*.csproj" "$stage\sdk\Mods\SampleMod\src"

$allowed = '^(underrail\.exe\.config|RailLoader\\(LICENSE\.txt|RailLoader\.dll|licenses\\[\w.-]+\.txt|lib\\(0Harmony|BepInEx\.(Core|NET\.Common|Preloader\.Core)|Mono\.Cecil(\.(Mdb|Pdb|Rocks))?|MonoMod\.(RuntimeDetour|Utils)|SemanticVersioning|RailLoader\.SDK)\.(dll|xml))|AUTHORING\.md|LICENSE\.txt|Mods\\SampleMod\\(mod\.json|SampleMod\.dll|patches\\items\.json|src\\SampleMod\.cs(proj)?))$'
$private = @($env:USERNAME, $env:USERPROFILE, $root, (Split-Path $root)) | ForEach-Object { [regex]::Escape($_) }
foreach ($f in Get-ChildItem $stage -Recurse -File) {
    $name = $f.FullName.Substring($stage.Length + 1) -replace '^(main|sdk)\\', ''
    if ($name -notmatch $allowed) { throw "$name does not belong in a release" }
    if ($f.Name -match '^(RailLoader|SampleMod)|\.config$') {
        $bytes = [IO.File]::ReadAllBytes($f.FullName)
        $text = [Text.Encoding]::ASCII.GetString($bytes) + [Text.Encoding]::Unicode.GetString($bytes)
        foreach ($p in $private) { if ($text -match $p) { throw "$name contains a path of this PC" } }
        if ($f.Extension -eq '.dll' -and $text -match 'SELFTEST') { throw "$name contains test code" }
    }
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
New-Item "$root\release" -ItemType Directory -Force | Out-Null
foreach ($z in @('main', "RailLoader-$version.zip"), @('sdk', "RailLoader-Sample-$version.zip")) {
    $zip = "$root\release\$($z[1])"
    if (Test-Path $zip) { Remove-Item $zip }
    # Not Compress-Archive: in Windows PowerShell it writes backslashes, which other systems (Steam Deck) take as part of the name.
    $from = "$stage\$($z[0])"
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try { foreach ($f in Get-ChildItem $from -Recurse -File) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $f.FullName.Substring($from.Length + 1).Replace('\', '/')) } }
    finally { $archive.Dispose() }
    "$zip  $([int]((Get-Item $zip).Length / 1KB)) KB"
}
