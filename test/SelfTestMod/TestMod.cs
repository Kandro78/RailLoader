using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using RailLoader.SDK;
using TimelapseVertigo.Common.Settings;

// Drives a real game session: timed steps, the mouse, screenshots, window checks. Writes "SELFTEST PASS/FAIL" lines for
// tools\selftest.ps1. Never shipped. Also for the tests of other mods: link this file and derive from it.
public abstract class TestMod : RailMod
{
    private readonly string shots = Environment.GetEnvironmentVariable("RAILLOADER_SHOTS");
    private readonly Queue<KeyValuePair<int, Action>> steps = new Queue<KeyValuePair<int, Action>>();
    private double wait;
    private int passed, failed;
    private bool ready;
    protected bool initialized => ready;
    protected int saveLoads, areaLoads;

    public override void Load()
    {
        Hooks.Before(AccessTools.Method(typeof(tb), "k6"), Hooks.Method(typeof(TestMod), nameof(NoFullscreen)));
        Hooks.After(AccessTools.Method(typeof(tb), "Initialize"), Hooks.Method(typeof(TestMod), nameof(AlwaysActive)));

        Hooks.After(AccessTools.Method(typeof(Mouse), "GetState"), Hooks.Method(typeof(TestMod), nameof(TestMouse)));

        if (!string.IsNullOrEmpty(shots))
        {
            Hooks.After(AccessTools.GetDeclaredConstructors(typeof(tb)).First(c => !c.IsStatic), Hooks.Method(typeof(TestMod), nameof(HiDef)));
            Hooks.After(AccessTools.Method(typeof(tb), "Draw"), Hooks.Method(typeof(TestMod), nameof(AfterDraw)));
        }
        GameEvents.OnGameInitialized += () => { ready = true; Plan(); };
        GameEvents.OnSaveLoaded += e => { saveLoads++; Log.Info("save loaded: " + (e.SaveName ?? "new game")); };
        GameEvents.OnAreaLoaded += e => { areaLoads++; Log.Info("area loaded: " + e.LocaleId); };
        GameEvents.OnTick += Tick;
        Watch(System.Threading.Thread.CurrentThread);
    }

    protected abstract void Plan();
    protected void Done() => Then(200, () => Log.Info("SELFTEST done " + passed + "/" + (passed + failed)));

    // No frame for a minute: log where the game's thread stands.
    private volatile int ticks;
    protected void Watch(System.Threading.Thread game) => new System.Threading.Thread(() =>
    {
        for (int last = -1; ;)
        {
            System.Threading.Thread.Sleep(60000);
            if (ticks != last) { last = ticks; continue; }
            string stack = "none";
            game.Suspend();
            try { stack = new System.Diagnostics.StackTrace(game, false).ToString(); } catch (Exception e) { stack = e.Message; } finally { game.Resume(); }
            Log.Info("SELFTEST FAIL stuck: " + game.GetApartmentState() + ", " + ticks + " frames, main thread at\n" + stack);
            return;
        }
    }) { IsBackground = true }.Start();

    protected static void NoFullscreen(ref Ouroboros.Common.OuroborosDisplayMode __0)
    {
        if (__0 == Ouroboros.Common.OuroborosDisplayMode.Fullscreen) __0 = Ouroboros.Common.OuroborosDisplayMode.BorderlessWindowed;
    }
    protected static void AlwaysActive(tb __instance) => __instance.a(true);

    // ---- steps: each runs after a pause in ms ----

    protected void Then(int ms, Action a) => steps.Enqueue(new KeyValuePair<int, Action>(ms, a));

    protected Func<bool> until;
    protected void Tick(double ms)
    {
        ticks++;
        if (steps.Count == 0) return;
        wait += ms;
        if (until != null)
        {
            if (!until()) { if (wait < 90000) return; Result(false, "waiting", "timed out"); }
            until = null;
            wait = 0;
            return;
        }
        if (wait < steps.Peek().Key) return;
        wait = 0;
        Action step = steps.Dequeue().Value;
        try { step(); } catch (Exception e) { Result(false, step.Method.Name, "threw " + e); }
    }

    protected void Result(bool ok, string name, string detail)
    {
        if (ok) passed++; else failed++;
        Log.Info("SELFTEST " + (ok ? "PASS " : "FAIL ") + name + ": " + detail);
    }

    protected void Check(string name, Func<string> test)
    {
        try { Result(true, name, test()); }
        catch (Exception e) { Result(false, name, (e as TargetInvocationException)?.InnerException?.ToString() ?? e.ToString()); }
    }

    protected static string Equal<T>(T want, T got, string what = "") => Equals(want, got) ? what + got : throw new Exception(what + "expected " + want + ", got " + got);
    protected static void Need(bool ok, string what) { if (!ok) throw new Exception(what); }

    protected static Type T(string assembly, string type) => AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == assembly).GetType(type, true);
    protected static object Static(Type t, string field) => AccessTools.Field(t, field).GetValue(null);

    // ---- the player's way: mouse only ----

    protected static MouseState mouse;
    protected static void TestMouse(ref MouseState __result) => __result = mouse;
    protected static void Point(euz at, bool down = false) => mouse = new MouseState(at.at().X + W(at.Size) / 2, at.at().Y + H(at.Size) / 2, 0,
        down ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    protected void Click(Func<euz> target)
    {
        Then(200, () => Point(target()));
        Then(200, () => Point(target(), true));
        Then(150, () => mouse = new MouseState(mouse.X, mouse.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
    }

    protected static IEnumerable<euz> All(euz root) => root.Controls.SelectMany(c => new[] { c }.Concat(All(c)));
    protected static ModWindow looking;
    protected static euz Core => (euz)AccessTools.Field(typeof(ModWindow), "core").GetValue(looking);
    protected static T Shown<T>(string text) where T : euz => All(Core).OfType<T>().First(c => c.Text != null && c.Text.StartsWith(text) && ShownNow(c));
    protected static bool ShownNow(euz c) { for (; c != null; c = c.Parent) if (!c.Visible) return false; return true; }

    protected void ShowTab(string prefix, string tab) => Check(prefix + "tab " + tab, () =>
    {
        euz core = Core;
        var tabs = (dpg)AccessTools.Field(core.GetType(), "tabs").GetValue(core);
        List<cvh> pages = tabs.n().OfType<cvh>().ToList();
        cvh page = pages.First(p => p.Text.StartsWith(tab));
        tabs.e(page);
        looking.Refresh(); // done by the next frame otherwise
        // Every label inside the page and above Close, no two controls on top of each other.
        euz close = (euz)AccessTools.Field(core.GetType(), "closeButton").GetValue(core);
        var bad = new List<string>();
        esj screen = bpo.GetServiceOrThrow<bef>().k0();
        if (!new Microsoft.Xna.Framework.Rectangle(0, 0, W(screen), H(screen)).Contains(Box(tabs))) bad.Add("window " + Box(tabs) + " is larger than the screen");
        var rows = page.Controls.Where(c => c.Visible && !(c is avo a && string.IsNullOrWhiteSpace(a.Text))).ToList();
        foreach (euz c in rows)
        {
            var r = Box(c);
            if (r.Right > tabs.at().X + W(tabs.Size) || r.Left < tabs.at().X || c is avo && r.Bottom > close.at().Y) bad.Add("outside: " + Text(c));
            if (c is avo && Text(c).Contains("'  ") && !rows.Any(d => d.at().X == c.at().X && d.at().Y < c.at().Y)) bad.Add("split over two columns: " + Text(c));
            foreach (euz d in rows)
                if (rows.IndexOf(d) > rows.IndexOf(c) && Box(d).Intersects(r) && Microsoft.Xna.Framework.Rectangle.Intersect(Box(d), r).Height > 4) bad.Add("overlap: " + Text(c) + " / " + Text(d));
        }
        Need(bad.Count == 0, string.Join("; ", bad.Take(6)));
        return rows.Count + " controls, tabs: " + string.Join(" | ", pages.Select(p => p.Text));
    });

    protected static string Text(euz c) => c.GetType().Name + " '" + c.Text + "'";
    protected static readonly FieldInfo width = AccessTools.Field(typeof(esj), "c"), height = AccessTools.Field(typeof(esj), "d");
    protected static int W(esj s) => (int)width.GetValue(s);
    protected static int H(esj s) => (int)height.GetValue(s);
    protected static Microsoft.Xna.Framework.Rectangle Box(euz c) => new Microsoft.Xna.Framework.Rectangle(c.at().X, c.at().Y, W(c.Size), H(c.Size));

    protected void Resolution(int w, int h) => Check("resolution " + w + "x" + h, () =>
    {
        bef screen = bpo.GetServiceOrThrow<bef>();
        screen.k3(w, h);
        screen.k8();
        return Equal(w + "x" + h, W(screen.k0()) + "x" + H(screen.k0()));
    });

    // What "Auto" gives at this height (efw.cs); Options offers nothing bigger than fits.
    protected static UiSize AutoSize(int width, int height) => height > 1200 ? UiSize.Huge : height <= 800 || width < 1200 ? UiSize.Small : UiSize.Large;

    protected UiSize? startSize;
    protected void UiSizeTo(UiSize size)
    {
        cnk session = bpo.GetServiceOrThrow<cnk>();
        var settings = session.aq1().f();
        startSize = startSize ?? settings.b().m();
        settings.b().b(size);
        session.arc(settings);
    }

    protected void Shot(string name)
    {
        if (!string.IsNullOrEmpty(shots)) shot = Path.Combine(shots, name + ".png");
    }

    // The game runs in XNA's Reach profile, which can't read the screen back; taken at the end of Draw, before it is shown.
    protected static string shot;
    protected static void HiDef(tb __instance) =>
        ((Microsoft.Xna.Framework.GraphicsDeviceManager)AccessTools.GetDeclaredFields(typeof(tb)).First(f => f.FieldType == typeof(Microsoft.Xna.Framework.GraphicsDeviceManager)).GetValue(__instance))
            .GraphicsProfile = Microsoft.Xna.Framework.Graphics.GraphicsProfile.HiDef;
    protected static void AfterDraw(tb __instance)
    {
        if (shot == null) return;
        string file = shot;
        shot = null;
        using (var picture = __instance.lb())
        using (var f = File.Create(file)) picture.SaveAsPng(f, picture.Width, picture.Height);
    }

    // Main menu: "Resume Last Saved", then waits until the save is loaded.
    protected void ResumeLastSaved()
    {
        var menu = bpo.GetService<bcm>().aau() as a8k;
        AccessTools.Method(typeof(a8k), "d", new[] { typeof(object), typeof(b25) }).Invoke(menu, new object[] { null, null });
        until = () => saveLoads == 1;
    }
}
