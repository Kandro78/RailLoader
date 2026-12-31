# Writing mods for RailLoader

This guide targets RailLoader 1.1.0 and Underrail 1.3.1.2 on Steam. Install RailLoader first. Paths below start in the Underrail folder unless stated otherwise.

The optional RailLoader Sample download includes a working mod in `Mods\SampleMod`. Its source is also in `Examples\SampleMod` in the repository. It changes hit chance and patches two items. The tutorial below builds a separate mod called `MyMod`.

## Start with a manifest

Create `Mods\MyMod\mod.json`. For a JSON-only mod, omit the `assembly` line. For the full tutorial, build and copy the DLL before starting Underrail.

```json
{
  "id": "yourname.mymod",
  "name": "My Mod",
  "version": "1.0.0",
  "author": "You",
  "description": "One or two sentences for the Mods window.",
  "assembly": "MyMod.dll",
  "dependencies": { "railloader": "1.1.0" }
}
```

For your own release, replace the example names and choose a unique, stable `id`. Other mods use it to declare dependencies. If you omit it, RailLoader uses the folder name. The version in each dependency is the minimum accepted version. Use the SDK version you built against for `railloader`.

If your mod also needs another installed mod, add its real id and minimum version to `dependencies`. RailLoader loads dependencies first. A missing, disabled or outdated dependency prevents your mod from loading.

Create `Mods\MyMod\patches` for JSON files. RailLoader writes `Mods\MyMod\config.json` when you change a setting. Leave that file out of your release so you preserve each player's choices.

## JSON patches

Save this as `Mods\MyMod\patches\data.json`. It changes the Glock, edits the boar and sets Evasive Maneuvers to require Agility 4. Setting `Evasion` to zero removes its Evasion 50 requirement. `Dodge` is a different skill.

```json
{
  "items": { "weapons\\glock17": { "weight": 1.2, "value": 300, "magazine": 20 } },
  "characters": { "boar": { "name": "Old Boar", "level": 9, "Strength": 12, "Dodge": 40 } },
  "feats": { "Evasive Maneuvers": { "requirements": { "Agility": 4, "Evasion": 0 } } }
}
```

- Items and characters are named by their file below `data\rules\items` and `data\rules\characters`, without the ending.
- Item values: `name`, `description`, `weight`, `value`, `stackLimit`, `level`, `indestructible`, `maxBattery`; weapons also `actionPoints`, `range`, `optimalRange`, `critChance`, `critDamage`, `precision`, `magazine`, `strengthRequired`, `energyPerShot`, `burstShots`; armor `armorPenalty`. Inspect `ItemDefinition.Get("weapons\\glock17").Fields()` for the keys on that record. Use `strengthRequired` for the Glock. Its raw key `WI:MS` also works, but the SDK lists the friendly name. Field names and accepted value types depend on the record.
- Character values: `name`, `level`, the base abilities and the skills.
- Feat values: `purchasable`, `enabled`, `visible`, `veteran`, `availableToMutant`, and `requirements` (`Level`, `AnyPsi`, base abilities, skills). A requirement you name is replaced or added, 0 removes it, the others stay.
- Patches change records as the game loads them, so they also reach items in existing saves. Crafted items are the exception: a save stores their values with them.
- At the main menu, check Mods > Game data for applied patches and Mods > Problems for unknown fields or missing records. A valid key for the wrong skill can pass validation.

### New items

Save this as `Mods\MyMod\patches\new.json`. Old Faithful inherits the patched Glock magazine of 20 rounds and overrides its value.

```json
{
  "newItems": {
    "yourname.mymod\\oldfaithful": {
      "base": "weapons\\glock17",
      "name": "Old Faithful",
      "description": "It has seen better days, and so have you.",
      "value": 900,
      "merchants": { "harold": 1 }
    }
  }
}
```

- A new item starts as a copy of `base`, an item of the game, with its patches. Use the same fields as for `items`. To reuse another item's icon, copy the value of its `icon` field.
- Prefix the item path with your unique mod id to avoid collisions. Never change it later: saves know the item by it.
- `merchants` names stores (files below `data\rules\stores`, without the ending) and how many each gets. The game delivers stock when the store opens and replenishes it on restock.
- To hand items out in other ways, use `Item.Create("yourname.mymod\\oldfaithful")` in C#. Other mods can patch your item under `items`.
- The game stacks items by their `code`, and quests and recipes look for it too. A new item gets a code of its own; set `code` to the base's only if it should count as the base everywhere.
- Without your mod, such items turn into useless "Unknown" ones; the save still loads. Tell your players to sell or drop them before they remove the mod.

## Build the C# example

Use Windows with the .NET SDK and .NET Framework 4.8 targeting pack. Create a separate `MyMod` project folder outside the game. Copy only `Mods\SampleMod\src\SampleMod.csproj` into it as `MyMod.csproj`. In a repository checkout, the original is under `Examples\SampleMod\src`.

Change `<AssemblyName>SampleMod</AssemblyName>` to `<AssemblyName>MyMod</AssemblyName>`. Renaming the file alone leaves the old assembly name. Keep the target framework at `net48` and the platform at `x86`. Leave `Private` set to `false` on the SDK reference. The installed `RailLoader\lib` contains both `RailLoader.SDK.dll` and its XML documentation.

Save the entire block as `MyMod.cs` next to the project file. The Half weight setting controls a hook on the item's weight getter. The window can also give the player an item after a save loads.

```csharp
using RailLoader.SDK;

public class MyMod : RailMod
{
    public static Setting<bool> HalfWeight { get; private set; }

    public override void Load()
    {
        HalfWeight = Config.Toggle("halfWeight", "Half weight", true, "Halve item weights.");
        Window = new MyWindow();
        GameEvents.OnSaveLoaded += e => Log.Info("Hello, " + Player.Current.Name);
        Hooks.After(GameTypes.Get("Item").GetProperty("Weight").GetGetMethod(),
            Hooks.Method(typeof(MyMod), nameof(Lighter)));
    }

    private static void Lighter(ref double __result)
    {
        if (HalfWeight.Value) __result *= 0.5;
    }
}

public class MyWindow : ModWindow
{
    public MyWindow() : base("My Mod") { }

    protected override void Build()
    {
        Tab("Items");
        Header("Give");
        List("Item", () => Item.AllPaths(), p => p, ("Give", p =>
        {
            var player = Player.Current;
            if (player != null) player.Give(Item.Create(p, 1));
        }));
        Tip("Load a save before giving items.");
        NextColumn();
        Show(MyMod.HalfWeight);
        Count(() => MyMod.HalfWeight.Value);
        FooterButton("Reset", () => MyMod.HalfWeight.Reset());
    }
}
```

In PowerShell, open the project folder. Set `$game` to your Underrail installation and close the game before replacing the DLL.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Underrail'
dotnet build .\MyMod.csproj -c Release "-p:GameDir=$game"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Copy-Item .\bin\Release\net48\MyMod.dll "$game\Mods\MyMod\MyMod.dll" -Force
```

Ship the manifest, DLL and patch files together. Do not include your own `0Harmony.dll` or a copy of the SDK.

### Check the example

1. Start Underrail and open Mods with F7 or from the main menu. Look for My Mod on the Mods tab. Switch changes take effect after a restart.
2. Under Settings, choose Open for My Mod. Half weight starts on. Turn it off and use Reset to restore it. The Items tab counts one when the switch is on. Give does nothing at the main menu.
3. Load a test save. Check `RailLoader\RailLoader.log` for the greeting. Open the window again, select an item and click Give. Check your inventory before saving. For the patched Glock, the hook changes the weight of a single pistol from 1.2 to 0.6.
4. Keep a backup of your save. Remove test items before removing the mod.

## SDK reference

| You want to | Use |
|---|---|
| React to the game | `GameEvents`: `OnGameInitialized`, `OnSaveLoaded`, `OnBeforeSave`, `OnAreaLoaded`, `OnTick`, `OnHitCalculation`, `OnBarterValidate` |
| Read or change the player and others | `Player.Current`, `World.Characters`: abilities, skills, health, psi, feats, cooldowns, items |
| Create items, read definitions | `Item.Create(path, count, quality)`, `ItemDefinition.Get(path)` |
| Merchants | `Merchant.All`: `Restock`, `AddStock`, `Money`, `OpenBarter` |
| Time, places, console | `World`, `DevConsole.Run("...")` |
| Settings | `Config.Toggle`, `Slider`, `Choice`, `Text`: saved in `config.json` and shown automatically unless the mod supplies its own window |
| Your own window in the game's style | Derive from `ModWindow`, see below |
| Find an obfuscated class | `GameTypes.Get("Character")`; `GameTypes.Names` lists all |
| Hook a method | `Hooks.Before`, `Hooks.After`, `Hooks.Finally`, `Hooks.PatchAll` |
| Hooks that may fail on their own | `Hooks.Feature` |

`Player.Current` is null in the main menu. Keep game-state changes on the game thread. `OnTick` runs in menus too.

Read a setting with `HalfWeight.Value` or its implicit conversion (`if (HalfWeight)`). Assigning a different value saves it immediately. `Reset()` restores the default.

## Your own window

Assigning `Window = new MyWindow();` in `Load` replaces your automatic settings controls with an Open button. Use `Show(setting)` in `Build` for each setting you want to display. Check `Player.Current` inside callbacks that need a player. A window can open before a save has loaded.

- RailLoader calls `Build` each time the window opens and refreshes row values after clicks. Cache long lists if their contents never change.
- Available rows include `Toggle`, `Slider`, `Dropdown`, `TextInput`, `Numbers`, `Button`, `Buttons`, `List`, `Text`, `Value`, `Note`, `Paragraph` and `Show`. Call `Tip` after the row it describes.

The counter labels, automatic refresh fixes and stack checks below apply to builds from this source. The Nexus 1.1.0 download uses "switched on" for every counter, can leave controls stale and only applies the general store filter in `Buys`.

- `Show(setting, count: true)` counts settings that differ from their defaults. A default-on switch counts when turned off. The footer says "changed" for these settings and "Total" when mixed with custom counters. To count enabled switches, use `Show(setting)` followed by `Count(() => setting.Value)` for a boolean setting, as in the example. Choose one counting method per row.
- Use `protected override int TabRows => 2;` for two rows of tabs. Call `WideLabels(pixels)` to give labels more room.
- Override `OnError(Exception e)` and return true for row errors you handled. Unhandled callback exceptions can disable your mod.
- Checkbox and slider changes refresh the open tab. `Refresh()` rereads text inputs unless the player has an unsubmitted edit. Submitting reads back the accepted value. `Rebuild()` discards pending edits.
- After opening or restocking a store, `Merchant.Buys(item)` checks whether the merchant accepts that stack on its own. Several stacks may compete for the same remaining demand. Use `OnBarterValidate` to inspect the full offer.
- `World.InCombat` reports turn-based mode. `Character.IsInCombat` reports that character's combat timer. Entering turn-based mode manually can leave the timer off.
- Before reading keys in `OnTick`, check `GameEvents.IsInFront`. Check `ModWindow.AnyOpen` as well if your hotkey should pause while a mod window is open.

## Hooks

The example registers its postfix in `Load`. The static `Lighter` method belongs to the `MyMod` class. Its `ref double __result` changes the value the getter returns.

RailLoader uses [HarmonyX](https://github.com/BepInEx/HarmonyX/wiki) and applies a startup fix for 32-bit instance methods returning `double`, `long` or `ulong`. Check `Hooks.Problem(method)` before patching. It returns null when the target passes the SDK checks. If the fix is unavailable, `Hooks.Before`, `Hooks.After` and `Hooks.Finally` reject affected targets. `Hooks.PatchAll` delegates directly to Harmony and skips these SDK checks.

### Isolate an optional feature

To isolate Half weight, replace the entire `Hooks.After(...);` statement inside `Load` with this block. Keep the existing `Lighter` method. Registering both hooks would apply the change twice.

```csharp
Hooks.Feature("Half weight", h =>
{
    var target = GameTypes.Get("Item").GetProperty("Weight").GetGetMethod();
    h.After(target, Hooks.Method(typeof(MyMod), nameof(Lighter)));
});
```

Use a unique feature name within the mod. Resolve the target inside the callback so lookup errors also stay inside the feature. If installation throws, or the feature's hooks throw ten times in total, RailLoader disables that feature for the session. The Mods window shows "Partly on" and lists the feature under Problems.

## When a mod fails

An unhandled exception in `Load`, an SDK event handler or a guarded hook outside a feature disables the RailLoader mod for the session. RailLoader removes its event handlers and queues hook removal for the next tick. Earlier changes to game state remain. Check Mods > Problems and `RailLoader\RailLoader.log` for details.

BepInEx plugins have two different failure paths.

- If plugin startup throws, the Mods window shows "Not loaded". RailLoader removes patches registered under `BepInEx.Plugin.` followed by the plugin id. Plugins using other Harmony owner ids must handle their own cleanup.
- If a guarded patch throws after the plugin loads, its patches remain active. RailLoader logs the first error from each failing patch and shows "Has errors" for the identified plugin.

These protections cannot prevent every crash.
