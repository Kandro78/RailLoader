# RailLoader

A mod loader and C# SDK for Underrail 1.3.1.2 (Steam). Start the game with Steam's Play button as always; it stays in its own process with its full 4 GB of memory. `underrail.exe` and the files in `data\` are never changed.

- C# mods in `Mods\<name>\`, with dependencies, settings and a log
- JSON patches for items, characters and feats, plus new items that merchants can sell, no code needed
- BepInEx 6 plugins (.NET Framework) in `BepInEx\plugins\`
- A Mods window in the main menu and on F7: what is loaded, a switch for each mod, its settings, and what went wrong
- After a game update, RailLoader adapts itself and the mods to the new version (see below)
- Errors in mods are caught and the game goes on: a RailLoader mod is switched off for the session, a BepInEx plugin is named in the Mods window

## Install

Extract the archive into the Underrail folder, so that `underrail.exe.config` lies next to `underrail.exe`. To remove RailLoader, delete `underrail.exe.config` and the `RailLoader` folder. Delete both: with only the config file left, the game does not start.

VaultVox works together with RailLoader: keep RailLoader's `underrail.exe.config` whichever you install first, and RailLoader starts VaultVox. With any other mod that brings its own `underrail.exe.config`, only one of the two can be used. Mods with their own launcher (such as the .exe version of Underrail Cheat Menu) run without RailLoader; use their BepInEx version instead.

## Game updates

Underrail's program is obfuscated: its classes have names like `dvp`, and a big update can shuffle all of them. RailLoader keeps a copy of the game program it was made for (`RailLoader\original`). When it meets another version, it compares the two, finds the classes, methods and fields again by what they contain, and writes corrected copies of itself and of each mod. Your files stay as they are.

- It only works if RailLoader was started at least once before the update.
- What has no match stays off instead of guessing. Window code that doesn't fit switches mod windows off; a mod with such a window isn't loaded.
- A mod that was made for another game version than this RailLoader isn't loaded, and the log says why.
- A mod's own extra DLLs, and names it looks up with plain reflection (`Type.GetMethod("abc")`), are not corrected. Harmony's `AccessTools` lookups are.
- Tested between 1.3.1.2 and 1.2.0.20, where every name differs: the loader, the sample mod and its patches work, mod windows don't. Between 1.3.1.2 and 1.3.1.1, a small update, everything fits.

Writing mods: see [AUTHORING.md](AUTHORING.md) and [Examples/SampleMod](Examples/SampleMod).

## Build from a clean clone

You need Windows, Underrail 1.3.1.2 (it brings the XNA Framework 4.0 the build refers to) and the .NET SDK 8 or newer.

1. Download the `NET.Framework` x86 archive of [BepInEx 6.0.0-pre.2](https://github.com/BepInEx/BepInEx/releases/tag/v6.0.0-pre.2) and extract it into `deps\`, so that `deps\BepInEx\core\0Harmony.dll` exists.
2. If the game is not in `C:\Program Files (x86)\Steam\steamapps\common\Underrail`, create `Local.props` next to this file:

   ```xml
   <Project>
     <PropertyGroup>
       <GameDir>D:\Games\Underrail</GameDir>
     </PropertyGroup>
   </Project>
   ```
3. Run in PowerShell:

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\build.ps1
   ```

`bin\dist` then holds everything that goes into the game folder. The game's own files are only referenced from your installation, never copied into this repository or a release.

## Tests

`tools\build.ps1 -Test` also builds the test mods. After that:

- `tools\boottest.ps1` starts the loader without the game (a few seconds).
- `tools\selftest.ps1` plays through the checks in the real game. It uses your last save, backs up your saves and settings first, and restores and compares them afterwards. With `-Steam` it starts the packaged archives through Steam and checks the start only. With `-Mods <folder>` it tests your own mods instead; derive the test from `test\SelfTestMod\TestMod.cs`.
- `tools\package.ps1` builds the release archives into `release\` and checks what is in them.

## License

RailLoader is under the [MIT License](LICENSE). The release archive also contains unchanged files of these projects, each under its own license (see [licenses](licenses)): [BepInEx](https://github.com/BepInEx/BepInEx) (LGPL-2.1), [HarmonyX](https://github.com/BepInEx/HarmonyX), [MonoMod](https://github.com/MonoMod/MonoMod), [Mono.Cecil](https://github.com/jbevain/cecil) and [SemanticVersioning](https://github.com/adamreeve/semver.net) (MIT).

Not affiliated with Stygian Software. Underrail and its files belong to them.
