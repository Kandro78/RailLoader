# RailLoader

RailLoader is a mod loader and C# SDK for Underrail 1.3.1.2 on Steam. Start the game with Steam's Play button as usual. The game runs in its own process with its full 4 GB of address space. RailLoader leaves `underrail.exe` and the files in `data\` unchanged.

## Features

- Load C# mods with dependencies, settings and logging.
- Use JSON to patch items, characters and feats or add new items that merchants can sell.
- Run BepInEx 6 plugins for .NET Framework.
- Press F7 or choose Mods in the main menu to see installed mods and plugins, inspect JSON changes and check reported problems. Switches take effect the next time you start the game. The Settings tab shows settings that mods expose through RailLoader's SDK.
- After a [game update](#game-updates), RailLoader can compare game versions and adapt itself and your mods where possible.

RailLoader catches many common errors during mod startup and in hooks. Depending on the error, it disables the affected feature or mod for the session, or names the affected BepInEx plugin in the Mods window. Some errors can still crash the game.

To write a mod with the C# SDK, see [AUTHORING.md](AUTHORING.md) and the [sample mod](Examples/SampleMod).

## Installation

Extract the [RailLoader archive from Nexus Mods](https://www.nexusmods.com/underrailexpedition/mods/51) into the Underrail folder so that `underrail.exe.config` sits next to `underrail.exe`. Put each RailLoader mod in its own folder under `Mods\` and BepInEx plugins in `BepInEx\plugins\`.

## Uninstallation

Sell or drop items added by mods before removing those mods or RailLoader. Without their definitions, the items become unusable "Unknown" items.

Delete both `underrail.exe.config` and the `RailLoader` folder. If you leave the config file behind, the game won't start.

## Compatibility

RailLoader starts VaultVox automatically. Keep RailLoader's `underrail.exe.config` whichever you install first. Other mods that require their own `underrail.exe.config` can't run alongside RailLoader.

Mods with their own launcher run without RailLoader. For Underrail Cheat Menu, use its BepInEx version.

## Game updates

Start RailLoader at least once before the game updates so it can keep a copy of the supported game executable in `RailLoader\original`. The first start after an update may take longer than usual.

Compatibility with future game versions is not guaranteed. A larger update can break SDK functions, individual mods or the Mods window itself. Keep a backup of your saves and check for a newer RailLoader version if you encounter problems.

Underrail's code is obfuscated. An update can change class names such as `dvp`. RailLoader compares the old and new executables and tries to match classes, methods and fields by their contents. It writes adapted copies of the loader and mod assemblies, leaving the originals unchanged.

- Unmatched references can leave a feature unavailable. If the window code is incompatible, RailLoader disables mod windows and skips mods that require incompatible controls.
- RailLoader can reject mods built for a different game version. Check `RailLoader\RailLoader.log` for the reason.
- RailLoader adapts Harmony's `AccessTools` lookups. It leaves extra DLLs bundled with a mod and names used in plain reflection calls such as `Type.GetMethod("abc")` unchanged.

The source build passed the method compilation checks on Steam 1.3.1.1 and 1.2.0.20. With the saved 1.3.1.2 executable in `RailLoader\original`, the 1.2.0.20 game test opened and closed the Mods window, drew a narrow frame and awarded XP through `Player.GiveExperience`. The sample and its JSON patches also loaded. Plugins that draw their own windows using newer game APIs can still fail.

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
- For a compatibility test, pass `-OldGame` with the older executable path to `tools\boottest.ps1`. For the live Steam 1.2.0.20 test, run `tools\selftest.ps1 -OldGame "D:\Games\Underrail-1.2.0.20" -Compatibility120` with the path to the complete older game folder. This test creates a temporary player and uses the configured 1.3.1.2 installation for the comparison.
- `tools\package.ps1` builds the release archives into `release\` and checks what is in them.

## License

RailLoader is under the [MIT License](LICENSE). The release archive also contains unchanged files of these projects, each under its own license (see [licenses](licenses)): [BepInEx](https://github.com/BepInEx/BepInEx) (LGPL-2.1), [HarmonyX](https://github.com/BepInEx/HarmonyX), [MonoMod](https://github.com/MonoMod/MonoMod), [Mono.Cecil](https://github.com/jbevain/cecil) and [SemanticVersioning](https://github.com/adamreeve/semver.net) (MIT).

Not affiliated with Stygian Software. Underrail and its files belong to them.
