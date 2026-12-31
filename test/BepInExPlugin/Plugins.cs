using System;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;
using RailLoader.SDK;

// An ordinary BepInEx plugin that knows nothing of RailLoader. It hooks an instance method returning double, which
// crashes a 32-bit process with stock HarmonyX.
[BepInPlugin("railloader.test.good", "BepInEx Test Plugin", "1.2.3")]
public class GoodPlugin : BasePlugin
{
    public static int Hits;
    public override void Load()
    {
        HarmonyInstance.Patch(AccessTools.Method(typeof(Wide), nameof(Wide.Half)), postfix: new HarmonyMethod(typeof(GoodPlugin), nameof(After)));
        HarmonyInstance.Patch(AccessTools.Method(typeof(Wide), nameof(Wide.Twice)), prefix: new HarmonyMethod(typeof(GoodPlugin), nameof(Throws)), postfix: new HarmonyMethod(typeof(GoodPlugin), nameof(AfterTwice)));
        Config.Bind("General", "Value", 5, "A BepInEx setting");
        Log.LogInfo("hello from the BepInEx test plugin");
    }
    private static void After(ref double __result) { Hits++; __result += 100; }
    private static void Throws() => throw new InvalidOperationException("thrown on purpose in a plugin hook");
    private static void AfterTwice(ref int __result) => __result += 1000;
}

public class Wide { [MethodImpl(MethodImplOptions.NoInlining)] public double Half(int x) => x / 2.0; [MethodImpl(MethodImplOptions.NoInlining)] public int Twice(int x) => x * 2; }

[BepInPlugin("railloader.test.off", "BepInEx Switched Off", "0.1.0")]
public class OffPlugin : BasePlugin
{
    public override void Load() => throw new InvalidOperationException("must not start: it is switched off");
}

[BepInPlugin("railloader.test.bad", "BepInEx Broken Plugin", "0.1.0")]
public class BadPlugin : BasePlugin
{
    public static int Ticks;
    public override void Load()
    {
        GameEvents.OnTick += ms => Ticks++;
        throw new InvalidOperationException("thrown on purpose in a BepInEx plugin");
    }
}

[BepInPlugin("railloader.test.healthy", "Healthy sibling", "1.0.0")]
public class HealthyPlugin : BasePlugin
{
    public static int Ticks;
    public override void Load() => GameEvents.OnTick += ms => Ticks++;
}

[BepInPlugin("railloader.test.tick", "Failing sibling", "1.0.0")]
public class TickPlugin : BasePlugin
{
    public static int Ticks;
    public override void Load() => GameEvents.OnTick += ms =>
    {
        Ticks++;
        throw new InvalidOperationException("tick failure");
    };
}
