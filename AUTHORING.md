# Writing mods for RailLoader

A mod is a folder in `Mods\` with a `mod.json`. It can hold C# code, JSON patches or both. `Examples\SampleMod` has all three basics: an event, a patch and a setting.

```
Mods\MyMod\
  mod.json
  MyMod.dll          optional
  patches\*.json     optional
  config.json        written by RailLoader when a setting changes
```

## mod.json

```json
{
  "id": "yourname.mymod",
  "name": "My Mod",
  "version": "1.0.0",
  "author": "You",
  "description": "One or two sentences for the Mods window.",
  "assembly": "MyMod.dll",
  "dependencies": { "other.mod": "1.2.0" }
}
```

Only `id` matters to other mods; it defaults to the folder's name. A dependency's version is the oldest one that will do. Dependencies load first. `"railloader": "1.1.0"` among them asks for that RailLoader or a newer one; name the version you built against if you use its SDK.

## JSON patches

```json
{
  "items": { "weapons\\glock17": { "weight": 1.2, "value": 300, "magazine": 20 } },
  "characters": { "boar": { "name": "Old Boar", "level": 9, "Strength": 12, "Dodge": 40 } },
  "feats": { "Evasive Maneuvers": { "requirements": { "Agility": 4, "Dodge": 0 } } }
}
```

- Items and characters are named by their file below `data\rules\items` and `data\rules\characters`, without the ending.
- Item values: `name`, `description`, `weight`, `value`, `stackLimit`, `level`, `indestructible`, `maxBattery`; weapons also `actionPoints`, `range`, `optimalRange`, `critChance`, `critDamage`, `precision`, `magazine`, `strengthRequired`, `energyPerShot`, `burstShots`; armor `armorPenalty`. Any other saved value works by the key that `ItemDefinition.Fields()` lists, for example `"WI:MS"`.
- Character values: `name`, `level`, the base abilities and the skills.
- Feat values: `purchasable`, `enabled`, `visible`, `veteran`, `availableToMutant`, and `requirements` (`Level`, `AnyPsi`, base abilities, skills). A requirement you name is replaced or added, 0 removes it, the others stay.
- Patches change records as the game loads them, so they also reach items in existing saves. Crafted items are the exception: a save stores their values with them.
- Typing errors show up in the Mods window under Problems once the main menu is there.

### New items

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

- A new item starts as a copy of `base`, an item of the game, with its patches. Every other value works as for `items`; `icon` takes the icon of another item (its `icon` in `ItemDefinition.Fields()`).
- Start the name with your mod's id, so that it can't clash with another mod. Never change it later: saves know the item by it.
- `merchants` names stores (files below `data\rules\stores`, without the ending) and how many each gets. They have them at your next visit, and each restock fills them up again.
- To hand items out in other ways, use `Item.Create("yourname.mymod\\oldfaithful")` in C#. Other mods can patch your item under `items`.
- The game stacks items by their `code`, and quests and recipes look for it too. A new item gets a code of its own; set `code` to the base's only if it should count as the base everywhere.
- Without your mod, such items turn into useless "Unknown" ones; the save still loads. Tell your players to sell or drop them before they remove the mod.

## C# mods

Create a .NET Framework 4.8 library for x86 that references `RailLoader\lib\RailLoader.SDK.dll` (`Private` = false; `RailLoader.SDK.xml` next to it gives you the help texts). `Examples\SampleMod\src\SampleMod.csproj` is ready to copy.

```csharp
using RailLoader.SDK;

public class MyMod : RailMod
{
    public override void Load()
    {
        var on = Config.Toggle("doubleXp", "Double XP", true, "Shown as the tooltip.");
        GameEvents.OnSaveLoaded += e => Log.Info("Hello, " + Player.Current.Name);
    }
}
```

| You want to | Use |
|---|---|
| React to the game | `GameEvents`: `OnGameInitialized`, `OnSaveLoaded`, `OnBeforeSave`, `OnAreaLoaded`, `OnTick`, `OnHitCalculation`, `OnBarterValidate` |
| Read or change the player and others | `Player.Current`, `World.Characters`: abilities, skills, health, psi, feats, cooldowns, items |
| Create items, read definitions | `Item.Create(path, count, quality)`, `ItemDefinition.Get(path)` |
| Merchants | `Merchant.All`: `Restock`, `AddStock`, `Money`, `OpenBarter` |
| Time, places, console | `World`, `DevConsole.Run("...")` |
| Settings | `Config.Toggle`, `Slider`, `Choice`, `Text`: saved in `config.json` and shown in the Mods window |
| Your own window in the game's style | Derive from `ModWindow`, see below |
| Find an obfuscated class | `GameTypes.Get("Character")`; `GameTypes.Names` lists all |
| Hook a method | `Hooks.Before`, `Hooks.After`, `Hooks.Finally`, `Hooks.PatchAll` |
| Hooks that may fail on their own | `Hooks.Feature` |

`Player.Current` is null in the main menu. All events run on the game's main thread; do your work there too.

A setting reads like its value (`if (on) ...`), and writing `on.Value` saves it at once.

## Your own window

```csharp
public class MyWindow : ModWindow
{
    public MyWindow() : base("My Mod") { }
    protected override void Build()
    {
        Tab("Items");
        Header("Give");
        List("Item", () => Item.AllPaths(), p => p, ("Give", p => Player.Current.Give(Item.Create(p, 1))));
        Tip("Hover text of the row above.");
        NextColumn();
        Show(MyMod.DoubleXp, count: true);
        FooterButton("Reset", () => MyMod.DoubleXp.Reset());
    }
}
```

- `Build` runs each time the window opens. The rows read their values again after every click, so a list is always up to date.
- Rows: `Toggle`, `Slider`, `Dropdown`, `TextInput`, `Numbers`, `Button`, `Buttons`, `List`, `Text`, `Value`, `Note`, `Paragraph`, and `Show(setting)` for a setting of yours. `Tip` belongs to the row before it.
- `count: true` (or `Count(() => ...)` after a row) shows in the tab's name how many of its switches are on.
- `TabRows => 2` gives the tabs a second row; `WideLabels` leaves more room for the labels.
- Set `Window = new MyWindow();` in `Load`: the Mods window then shows an Open button for it. It can be opened in the main menu too, where `Player.Current` is null.
- `OnError` decides what an exception in a row does. Return true if you dealt with it; otherwise it switches the mod off.
- Reading keys in `OnTick`: check `GameEvents.IsInFront` first, and `ModWindow.AnyOpen` if the key should rest while a window is open.

## Hooks

```csharp
Hooks.After(GameTypes.Get("Item").GetProperty("Weight").GetGetMethod(), Hooks.Method(typeof(MyMod), nameof(Lighter)));
private static void Lighter(ref double __result) => __result *= 0.5;
```

Hooks are [HarmonyX](https://github.com/BepInEx/HarmonyX/wiki) patches, with one difference: in a 32-bit process, plain HarmonyX crashes on instance methods that return `double` or `long`. RailLoader repairs that at start for all mods and BepInEx plugins. Should the repair ever fail, `Hooks` refuses such a method with a message; hook the method that calls it, or a static one, instead. `Hooks.Problem(method)` tells you beforehand.

A mod with many independent hooks can group them, so that one broken by a game update doesn't take the others with it:

```csharp
Hooks.Feature("Cheaper prices", h => h.After(target, Hooks.Method(typeof(MyMod), nameof(Cheaper))));
```

If its hooks can't be installed, or they throw ten times, only this feature goes off; the Mods window shows the mod as "Partly on" and names the feature under Problems.

Don't ship your own `0Harmony.dll`.

## When a mod fails

An exception in `Load`, in an event handler or in a hook (outside a `Feature`) switches the mod off until the next start: its handlers and hooks are removed, the error is in the Mods window and in `RailLoader\RailLoader.log`. What it changed before that stays changed. Errors in a BepInEx plugin's `Load` and in its Harmony patches are caught as well, but the plugin's patches stay on; the first error of each patch is in the log, and the Mods window shows the plugin as "Has errors".
