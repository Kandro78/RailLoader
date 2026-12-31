using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RailLoader.SDK;

// Steam 1.2.0.20 only. Run in the isolated test install, never load a newer save.
public class Compatibility120 : RailMod
{
    private static readonly Type core = typeof(ModWindow).Assembly.GetType("RailLoader.SDK.WindowCore");
    private static int frames;
    private static bool narrow;
    private ModWindow window;
    private double elapsed;
    private int step;

    public override void Load()
    {
        if (typeof(tb).Module.ModuleVersionId.ToString() != "9735cf8c-2703-404d-89be-66ab15884361")
            throw new Exception("Unexpected game build");
        Hooks.After(typeof(ModWindow).Assembly.GetType("RailLoader.SDK.GameCalls120").GetMethod("DrawTips", BindingFlags.Static | BindingFlags.NonPublic),
            Hooks.Method(typeof(Compatibility120), nameof(Drawn)));
        Hooks.Before(AccessTools.Method(typeof(c4o), "b"), Hooks.Method(typeof(Compatibility120), nameof(Frame)));
        GameEvents.OnTick += Tick;
    }

    private static void Drawn() => frames++;

    // Exercise both halves of a narrow frame while the game's sprite batch is active.
    private static void Frame(cp9 __0, Texture2D __1, esj __2, Point __3, Rectangle __4, Color __5, Point? __7)
    {
        if (narrow || !(bool)AccessTools.Field(core, "drawing").GetValue(null)) return;
        var rect = new Rectangle(__4.X, __4.Y, 2, 128);
        narrow = !(bool)AccessTools.Method(core, "BeforeFrame").Invoke(null, new object[] { __0, __1, __2, __3, rect, Color.Transparent, __7 });
    }

    private void Tick(double ms)
    {
        elapsed += ms;
        if (elapsed < 1000) return;
        elapsed = 0;
        switch (step++)
        {
            case 0:
                Type loader = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "RailLoader.Repaired").GetType("RailLoader.Loader");
                window = (ModWindow)AccessTools.Field(loader, "window").GetValue(null);
                if (!window.Open()) throw new Exception("Mods did not open");
                Log.Info("Opened Mods");
                break;
            case 1:
                if (!window.IsOpen || frames < 2 || !narrow) throw new Exception("Frames " + frames + ", narrow " + narrow);
                Log.Info("PASS Mods and tooltip rendering, frames " + frames + ", narrow frame drawn");
                window.Close();
                break;
            case 2:
                if (window.IsOpen) throw new Exception("Mods did not close");
                // Follow the game's new player and first map steps (a2h and ey2).
                object session = bpo.GetServiceOrThrow<cnk>();
                session.GetType().GetMethod("aqq").Invoke(session, null);
                typeof(tb).Assembly.GetType("kl").GetMethod("a", Type.EmptyTypes).Invoke(null, null);
                session.GetType().GetMethod("aq0").Invoke(session, new object[] { true, false });
                session.GetType().GetMethod("aq3").Invoke(session, null);
                Log.Info("Player entered " + World.LocaleId);
                break;
            case 3:
                Player p = Player.Current ?? throw new Exception("No player");
                int before = p.Experience;
                p.GiveExperience(1);
                Log.Info("Experience " + before + " -> " + p.Experience);
                if (p.Experience != before + 1) throw new Exception("XP award failed");
                Log.Info("PASS compatibility 1.2.0.20");
                GameEvents.OnTick -= Tick;
                break;
        }
    }
}
