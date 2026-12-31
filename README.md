# RailLoader

A mod loader and C# SDK for Underrail 1.3.1.2 (Steam). Start the game with Steam's Play button as always; it stays in its own process with its full 4 GB of memory. `underrail.exe` and the files in `data\` are never changed.

- C# mods in `Mods\<name>\`, with dependencies, settings and a log
- JSON patches for items, characters and feats, no code needed
- BepInEx 6 plugins (.NET Framework) in `BepInEx\plugins\`
- A Mods window in the main menu and on F7: what is loaded, a switch for each mod, its settings, and what went wrong
- Errors in mods are caught and the game goes on: a RailLoader mod is switched off for the session, a BepInEx plugin is named in the Mods window

## Install

Extract the archive into the Underrail folder, so that `underrail.exe.config` lies next to `underrail.exe`. To remove RailLoader, delete `underrail.exe.config` and the `RailLoader` folder. Delete both: with only the config file left, the game does not start.

VaultVox works together with RailLoader: keep RailLoader's `underrail.exe.config` whichever you install first, and RailLoader starts VaultVox. With any other mod that brings its own `underrail.exe.config`, only one of the two can be used. Mods with their own launcher (such as the .exe version of Underrail Cheat Menu) run without RailLoader; use their BepInEx version instead.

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
