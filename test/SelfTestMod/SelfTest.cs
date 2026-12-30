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

// Drives a real game session and writes "SELFTEST PASS/FAIL" lines. Started by tools\selftest.ps1 with a copy of the
// saves backed up; never shipped. It changes the loaded game, so nothing here may run on a player's setup.
public class SelfTest : RailMod
{
    [DllImport("kernel32.dll")] private static extern IntPtr VirtualAlloc(IntPtr at, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")] private static extern bool VirtualFree(IntPtr at, UIntPtr size, uint type);

    private readonly string shots = Environment.GetEnvironmentVariable("RAILLOADER_SHOTS");
    private readonly Queue<KeyValuePair<int, Action>> steps = new Queue<KeyValuePair<int, Action>>();
    private double wait;
    private int passed, failed, saveLoads, areaLoads, beforeSaves, hits, barters;
    private bool initialized, refuseBarter, forceMiss;

    public override void Load()
    {
        Hooks.Before(AccessTools.Method(typeof(tb), "k6"), Hooks.Method(typeof(SelfTest), nameof(NoFullscreen)));
        Hooks.After(AccessTools.Method(typeof(tb), "Initialize"), Hooks.Method(typeof(SelfTest), nameof(AlwaysActive)));

        Hooks.After(AccessTools.Method(typeof(Mouse), "GetState"), Hooks.Method(typeof(SelfTest), nameof(TestMouse)));

        if (!string.IsNullOrEmpty(shots))
        {
            Hooks.After(AccessTools.GetDeclaredConstructors(typeof(tb)).First(c => !c.IsStatic), Hooks.Method(typeof(SelfTest), nameof(HiDef)));
            Hooks.After(AccessTools.Method(typeof(tb), "Draw"), Hooks.Method(typeof(SelfTest), nameof(AfterDraw)));
        }
        GameEvents.OnGameInitialized += () => { initialized = true; Plan(); };
        GameEvents.OnSaveLoaded += e => { saveLoads++; Log.Info("save loaded: " + (e.SaveName ?? "new game")); };
        GameEvents.OnAreaLoaded += e => { areaLoads++; Log.Info("area loaded: " + e.LocaleId); };
        GameEvents.OnBeforeSave += e => beforeSaves++;
        GameEvents.OnHitCalculation += e => { hits++; if (forceMiss) e.Chance = 0; };
        GameEvents.OnBarterValidate += e => { barters++; if (refuseBarter) e.Allowed = false; };
        GameEvents.OnTick += Tick;
        Watch(System.Threading.Thread.CurrentThread);
    }

    // No frame for a minute: log where the game's thread stands.
    private volatile int ticks;
    private void Watch(System.Threading.Thread game) => new System.Threading.Thread(() =>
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

    private static void NoFullscreen(ref Ouroboros.Common.OuroborosDisplayMode __0)
    {
        if (__0 == Ouroboros.Common.OuroborosDisplayMode.Fullscreen) __0 = Ouroboros.Common.OuroborosDisplayMode.BorderlessWindowed;
    }
    private static void AlwaysActive(tb __instance) => __instance.a(true);

    // ---- steps: each runs after a pause in ms ----

    private void Then(int ms, Action a) => steps.Enqueue(new KeyValuePair<int, Action>(ms, a));

    private Func<bool> until;
    private void Tick(double ms)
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

    private void Result(bool ok, string name, string detail)
    {
        if (ok) passed++; else failed++;
        Log.Info("SELFTEST " + (ok ? "PASS " : "FAIL ") + name + ": " + detail);
    }

    private void Check(string name, Func<string> test)
    {
        try { Result(true, name, test()); }
        catch (Exception e) { Result(false, name, (e as TargetInvocationException)?.InnerException?.ToString() ?? e.ToString()); }
    }

    private static string Equal<T>(T want, T got, string what = "") => Equals(want, got) ? what + got : throw new Exception(what + "expected " + want + ", got " + got);
    private static void Need(bool ok, string what) { if (!ok) throw new Exception(what); }

    private static Type T(string assembly, string type) => AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == assembly).GetType(type, true);
    private static object Static(Type t, string field) => AccessTools.Field(t, field).GetValue(null);

    private void Plan()
    {
        Then(1500, Menu);
        foreach (var size in new[] { new[] { 1024, 768 }, new[] { 1280, 1024 }, new[] { 1920, 1080 }, new[] { 2560, 1440 } })
        {
            Then(500, () => { Resolution(size[0], size[1]); UiSizeTo(AutoSize(size[0], size[1])); });
            Then(1000, () => new ep0().a()); // the game lays its main menu out only when it is built
            Then(2500, () => { MenuFits(); Shot("menu-" + size[1]); });
            Windows(size[1] + "-");
        }
        ByMouse();
        Then(500, () => { UiSizeTo(UiSize.Classic); });
        Then(2500, () => { });
        Windows("classic-");
        Then(500, () => { UiSizeTo(startSize.Value); });
        Then(1500, Resume);
        Then(4000, InGame);
        Then(300, Barter);
        Then(1500, () => Shot("barter"));
        Then(200, () => { bpo.GetService<ps>()?.ang(A_0: true); });
        Then(500, OpenMods);
        Then(1200, () => Shot("ingame-mods"));
        Then(200, CloseMods);
        Then(500, CheatMenuOpens);
        Then(1200, () => Shot("ingame-cheatmenu"));
        Then(200, () => { AccessTools.Method(T("UnderrailCheats.BepInEx", "UnderrailCheats.CheatWindow"), "Toggle").Invoke(null, null); });
        Then(500, Save);
        Then(1500, LoadSaved);
        Then(4000, AfterReload);
        Then(200, () => Log.Info("SELFTEST done " + passed + "/" + (passed + failed)));
    }

    // ---- the player's way: mouse only ----

    private static MouseState mouse;
    private static void TestMouse(ref MouseState __result) => __result = mouse;
    private static void Point(euz at, bool down = false) => mouse = new MouseState(at.at().X + W(at.Size) / 2, at.at().Y + H(at.Size) / 2, 0,
        down ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private void Click(Func<euz> target)
    {
        Then(200, () => Point(target()));
        Then(200, () => Point(target(), true));
        Then(150, () => mouse = new MouseState(mouse.X, mouse.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
    }

    private static IEnumerable<euz> All(euz root) => root.Controls.SelectMany(c => new[] { c }.Concat(All(c)));
    private static euz MenuEntry(string text) => All(bpo.GetServiceOrThrow<bcm>().aau()).OfType<zt>().First(z => z.Text == text);
    private static euz Core => (euz)AccessTools.Field(typeof(ModWindow), "core").GetValue(Mods);
    private static T Shown<T>(string text) where T : euz => All(Core).OfType<T>().First(c => c.Text != null && c.Text.StartsWith(text) && ShownNow(c));
    private static bool ShownNow(euz c) { for (; c != null; c = c.Parent) if (!c.Visible) return false; return true; }
    private static aw9 KeyList => All(Core).OfType<aw9>().First(ShownNow);

    private void MenuFits() => Check("main menu fits the screen", () =>
    {
        euz mods = MenuEntry("Mods"), panel = mods.Parent;
        var entries = panel.Controls.OfType<zt>().OrderBy(z => z.at().Y).ToList();
        Need(entries[entries.Count - 2] == mods, "Mods is not above Exit");
        Need(panel.at().Y >= 0 && Box(panel).Bottom <= H(bpo.GetServiceOrThrow<bef>().k0()), "panel " + Box(panel));
        for (int i = 1; i < entries.Count; i++) Need(!Box(entries[i]).Intersects(Box(entries[i - 1])), "overlap at " + entries[i].Text);
        return entries.Count + " entries, panel " + Box(panel);
    });

    private void ByMouse()
    {
        Click(() => MenuEntry("Mods"));
        Then(500, () => Check("click on Mods in the main menu", () => Equal(true, Mods.IsOpen)));
        Then(300, () => ShowTab("mouse-", "Mods"));
        Then(200, () => Point(Shown<avo>("Sample Mod")));
        Then(1500, () => Shot("mouse-tooltip"));
        Then(300, () => ShowTab("mouse-", "Settings"));
        Click(() => KeyList);
        Then(800, () => { Check("drop-down opens", () => { Equal(9, KeyList.Controls.OfType<zt>().Count(), "entries: "); return "9 entries"; }); Shot("mouse-dropdown"); });
        Click(() => KeyList.Controls.OfType<zt>().First(z => z.Text == "F10"));
        Then(500, () => Check("drop-down sets the hotkey", () => Equal("F10", ((Setting<string>)Static(T("RailLoader", "RailLoader.Loader"), "Hotkey")).Value)));
        Click(() => Shown<dak>("Defaults"));
        Then(500, () => Check("Defaults sets it back", () => Equal("F7", ((Setting<string>)Static(T("RailLoader", "RailLoader.Loader"), "Hotkey")).Value)));
        Click(() => Shown<dak>("Close"));
        Then(500, () => { Check("click on Close", () => Equal(false, Mods.IsOpen)); mouse = new MouseState(); });
    }

    // ---- the Mods window, tab by tab ----

    private static ModWindow Mods => (ModWindow)Static(T("RailLoader", "RailLoader.Loader"), "window");
    private void OpenMods() => Check("Mods window opens", () => { Need(Mods.Open(), "no screen to open on"); return "open"; });
    private void CloseMods() { Mods.Close(); Check("Mods window closes", () => Equal(false, Mods.IsOpen)); }

    private void Windows(string prefix)
    {
        Then(200, OpenMods);
        foreach (string tab in new[] { "Mods", "Settings", "Game data", "Problems" })
        {
            Then(300, () => ShowTab(prefix, tab));
            Then(700, () => Shot(prefix + tab.Replace(" ", "").ToLowerInvariant()));
        }
        Then(200, CloseMods);
    }

    private void ShowTab(string prefix, string tab) => Check(prefix + "tab " + tab, () =>
    {
        euz core = (euz)AccessTools.Field(typeof(ModWindow), "core").GetValue(Mods);
        var tabs = (dpg)AccessTools.Field(core.GetType(), "tabs").GetValue(core);
        List<cvh> pages = tabs.n().OfType<cvh>().ToList();
        cvh page = pages.First(p => p.Text.StartsWith(tab));
        tabs.e(page);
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

    private static string Text(euz c) => c.GetType().Name + " '" + c.Text + "'";
    private static readonly FieldInfo width = AccessTools.Field(typeof(esj), "c"), height = AccessTools.Field(typeof(esj), "d");
    private static int W(esj s) => (int)width.GetValue(s);
    private static int H(esj s) => (int)height.GetValue(s);
    private static Microsoft.Xna.Framework.Rectangle Box(euz c) => new Microsoft.Xna.Framework.Rectangle(c.at().X, c.at().Y, W(c.Size), H(c.Size));

    private void Resolution(int w, int h) => Check("resolution " + w + "x" + h, () =>
    {
        bef screen = bpo.GetServiceOrThrow<bef>();
        screen.k3(w, h);
        screen.k8();
        return Equal(w + "x" + h, W(screen.k0()) + "x" + H(screen.k0()));
    });

    // What "Auto" gives at this height (efw.cs); Options offers nothing bigger than fits.
    private static UiSize AutoSize(int width, int height) => height > 1200 ? UiSize.Huge : height <= 800 || width < 1200 ? UiSize.Small : UiSize.Large;

    private UiSize? startSize;
    private void UiSizeTo(UiSize size)
    {
        cnk session = bpo.GetServiceOrThrow<cnk>();
        var settings = session.aq1().f();
        startSize = startSize ?? settings.b().m();
        settings.b().b(size);
        session.arc(settings);
    }

    private void Shot(string name)
    {
        if (!string.IsNullOrEmpty(shots)) shot = Path.Combine(shots, name + ".png");
    }

    // The game runs in XNA's Reach profile, which can't read the screen back; taken at the end of Draw, before it is shown.
    private static string shot;
    private static void HiDef(tb __instance) =>
        ((Microsoft.Xna.Framework.GraphicsDeviceManager)AccessTools.GetDeclaredFields(typeof(tb)).First(f => f.FieldType == typeof(Microsoft.Xna.Framework.GraphicsDeviceManager)).GetValue(__instance))
            .GraphicsProfile = Microsoft.Xna.Framework.Graphics.GraphicsProfile.HiDef;
    private static void AfterDraw(tb __instance)
    {
        if (shot == null) return;
        string file = shot;
        shot = null;
        using (var picture = __instance.lb())
        using (var f = File.Create(file)) picture.SaveAsPng(f, picture.Width, picture.Height);
    }

    // ---- main menu ----

    private void Menu()
    {
        Check("game initialized event", () => Equal(true, initialized));
        Check("runs in underrail.exe", () => Equal("underrail", System.Diagnostics.Process.GetCurrentProcess().ProcessName));
        Check("addresses above 2 GB", () =>
        {
            var size = new UIntPtr(16u << 20);
            var got = new List<IntPtr>();
            for (IntPtr p; (p = VirtualAlloc(IntPtr.Zero, size, 0x2000, 1)) != IntPtr.Zero;) got.Add(p); // MEM_RESERVE
            long high = got.Count(p => (uint)p.ToInt32() >= 0x80000000), mb = got.Count * 16L;
            foreach (IntPtr p in got) VirtualFree(p, UIntPtr.Zero, 0x8000);
            Need(high > 0, "none, " + mb + " MB free below"); // how much is left depends on the mods; without the 4 GB flag there is none
            return mb + " MB free to reserve, " + high * 16 + " MB of it above the 2 GB line";
        });
        Check("one Harmony, ours", () =>
        {
            var all = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "0Harmony").ToList();
            Equal(1, all.Count, "copies: ");
            Need(all[0].Location.IndexOf(@"RailLoader\lib", StringComparison.OrdinalIgnoreCase) > 0, all[0].Location);
            return all[0].GetName().Version + " from " + all[0].Location;
        });
        Check("types by stable code", () =>
        {
            Equal(typeof(efk), GameTypes.Get("Character"));
            Equal(typeof(dvp), GameTypes.Get("Merchant"));
            Equal(typeof(aud), GameTypes.Get("Area"));
            var missing = GameTypes.Names.Where(n => GameTypes.Find(n) == null).ToList();
            Equal(0, missing.Count, "missing (" + string.Join(",", missing) + "): ");
            return GameTypes.Names.Count() + " names, all found";
        });
        Check("mod in the main menu", () =>
        {
            var menu = (a8k)bpo.GetService<bcm>().aau();
            var exit = (zt)AccessTools.Field(typeof(a8k), "h").GetValue(menu);
            return Equal(1, exit.Parent.Controls.OfType<zt>().Count(b => b.Text == "Mods"), "Mods entries: ");
        });
        Check("mod states", () =>
        {
            var states = new Dictionary<string, string>();
            foreach (object mod in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.Loader"), "Mods"))
            {
                object info = AccessTools.Field(mod.GetType(), "Info").GetValue(mod);
                states[((ModInfo)info).Id] = AccessTools.Field(mod.GetType(), "State").GetValue(mod).ToString();
            }
            Equal("Loaded", states["sample.mod"], "sample: ");
            Equal("Disabled", states["ThrowInLoad"], "ThrowInLoad: ");
            Equal("Disabled", states["ThrowInEvent"], "ThrowInEvent: ");
            Equal("Loaded", states["ThrowInHook"], "ThrowInHook before its hook ran: ");
            Equal("Failed", states["test.needsmissing"], "missing dependency: ");
            Equal("Failed", states["BrokenJson"], "broken mod.json: ");
            Equal("Loaded", states["test.zfirst"], "dependency: ");
            Equal("Loaded", states["test.adependent"], "dependent: ");
            Need(states.Keys.ToList().IndexOf("test.zfirst") < states.Keys.ToList().IndexOf("test.adependent"), "dependency not loaded first");
            return string.Join(", ", states.Select(s => s.Key + "=" + s.Value));
        });
        Check("a throwing event handler is gone", () => Equal(1, (int)Static(T("ThrowInEvent", "ThrowingMod"), "Calls"), "calls: "));
        Check("a mod failing in Load leaves no handler", () => Equal(0, (int)Static(T("ThrowInLoad", "ThrowingMod"), "Calls"), "calls: "));
        Check("a throwing hook is caught", () =>
        {
            Type t = T("ThrowInHook", "ThrowingMod");
            AccessTools.Method(t, "Target").Invoke(null, new object[] { 1 });
            return Equal(1, (int)Static(t, "Calls"), "calls: ");
        });
        Then(0, () => { });
        Check("BepInEx plugin, hook on a double method", () =>
        {
            Type wide = T("RailLoaderTest.BepInEx", "Wide");
            double d = (double)AccessTools.Method(wide, "Half").Invoke(Activator.CreateInstance(wide), new object[] { 5 });
            return Equal(102.5, d) + ", hits " + Static(T("RailLoaderTest.BepInEx", "GoodPlugin"), "Hits");
        });
        Check("a BepInEx plugin's throwing hook is caught and named", () =>
        {
            Type wide = T("RailLoaderTest.BepInEx", "Wide");
            Equal(1010, (int)AccessTools.Method(wide, "Twice").Invoke(Activator.CreateInstance(wide), new object[] { 5 }));
            foreach (object p in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.BepInExBridge"), "Plugins"))
                if ((string)AccessTools.Field(p.GetType(), "Id").GetValue(p) == "railloader.test.good")
                {
                    var error = (string)AccessTools.Field(p.GetType(), "Error").GetValue(p);
                    Need(error != null && error.Contains("Throws") && (bool)AccessTools.Field(p.GetType(), "Loaded").GetValue(p), "error: " + error);
                    return error;
                }
            throw new Exception("plugin not listed");
        });
        Check("BepInEx plugins", () =>
        {
            var list = new List<string>();
            foreach (object p in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.BepInExBridge"), "Plugins"))
                list.Add(AccessTools.Field(p.GetType(), "Id").GetValue(p) + "=" + AccessTools.Field(p.GetType(), "Loaded").GetValue(p));
            foreach (string want in new[] { "railloader.test.good=True", "railloader.test.bad=False", "kandro78.underrail.cheatmenu=True" }) Need(list.Contains(want), want + " missing in " + string.Join(", ", list));
            return string.Join(", ", list);
        });
        Check("JSON patches on items", () =>
        {
            ItemDefinition coin = ItemDefinition.Get("currency\\StygianCoin"), scrap = ItemDefinition.Get("components\\scraps\\metalscraps");
            Equal(0.0, coin.Weight, "coin weight ");
            Equal(0.5, scrap.Weight, "scrap weight ");
            Equal<double?>(5, scrap.BaseValue, "scrap value ");
            var pistol = ItemDefinition.Get(TestItem).Fields();
            Equal("Self-test item", (string)pistol["name"]);
            Equal(77, (int)pistol["magazine"], "magazine ");
            return "coin " + coin.Weight + ", scrap " + scrap.Weight + "/" + scrap.BaseValue + ", " + pistol["name"] + " magazine " + pistol["magazine"];
        });
        Check("JSON patch on a character", () =>
        {
            esl def = hu.a("boar");
            efk c = def.d().aa();
            Equal("Self-test boar", c.Name);
            Equal(9, c.Level, "level ");
            return c.Name + ", level " + c.Level;
        });
        Check("JSON patch on a feat", () =>
        {
            ai8 feat = ck.b().First(f => f.Name == "Evasive Maneuvers");
            string req = string.Join(", ", feat.j0().Select(r => r.ToString()));
            Need(!feat.Purchasable, "still purchasable");
            Need(ck.b().First(f => f.Name == "Sprint").Purchasable, "another feat changed as well");
            Need(req.Contains("3") && !req.Contains("6") && !req.Contains("50"), req);
            return req;
        });
        Check("JSON patch errors are listed", () =>
        {
            var errors = new List<string>();
            foreach (object p in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.JsonPatches"), "All")) errors.AddRange((List<string>)AccessTools.Field(p.GetType(), "Errors").GetValue(p));
            Need(errors.Any(e => e.Contains("no\\such")) && errors.Any(e => e.Contains("wieght")), string.Join("; ", errors));
            return Equal(3, errors.Count, string.Join("; ", errors) + ": ");
        });
        Check("hook problems are explained", () =>
        {
            Need(Hooks.Problem(null) != null && Hooks.Problem(AccessTools.Method(typeof(ce8), "c7")).Contains("abstract"), "no message");
            Equal(null, Hooks.Problem(AccessTools.PropertyGetter(typeof(coh), "Weight")));
            return "ok";
        });
        Check("hook on the game's double methods", () =>
        {
            MethodInfo weight = AccessTools.PropertyGetter(typeof(coh), "Weight");
            Item coin = Item.Create("components\\scraps\\metalscraps", 4);
            double plain = coin.Weight;
            Hooks.After(weight, Hooks.Method(typeof(SelfTest), nameof(Heavier)));
            double hooked = coin.Weight;
            Hooks.Harmony.Unpatch(weight, HarmonyPatchType.Postfix, Hooks.Harmony.Id);
            Equal(plain + 1000, hooked);
            return plain + " -> " + hooked + " -> " + Equal(plain, coin.Weight);
        });
    }

    public const string TestItem = "weapons\\glock17";
    private static void Heavier(ref double __result) => __result += 1000;

    private void Resume()
    {
        Check("throwing hook's mod is disabled", () => Equal(2, (int)AccessTools.Method(T("ThrowInHook", "ThrowingMod"), "Target").Invoke(null, new object[] { 1 }), "Target(1) = "));
        var menu = bpo.GetService<bcm>().aau() as a8k;
        AccessTools.Method(typeof(a8k), "d", new[] { typeof(object), typeof(b25) }).Invoke(menu, new object[] { null, null });
        until = () => saveLoads == 1;
    }

    // ---- in the loaded game ----

    private void InGame()
    {
        Player p = Player.Current;
        Check("events after loading", () => Equal("1/1", saveLoads + "/" + areaLoads, "save/area loads "));
        Check("player", () => { Need(!string.IsNullOrEmpty(p.Name) && p.Level > 0 && p.MaxHealth > 0, "empty"); return p.Name + ", level " + p.Level + ", health " + p.Health + "/" + p.MaxHealth + ", psi " + p.Psi + "/" + p.MaxPsi + ", xp " + p.Experience + ", feats " + p.Feats.Count + ", items " + p.Items.Count + "+" + p.Equipment.Count; });
        Check("attributes and skills", () =>
        {
            foreach (BaseAbility a in Enum.GetValues(typeof(BaseAbility))) { int v = p.Get(a); Need(v > 0, a + " = 0"); p.Set(a, v + 1); Equal(v + 1, p.Get(a), a + " "); p.Set(a, v); }
            foreach (Skill s in Enum.GetValues(typeof(Skill))) { int v = p.Get(s); p.Set(s, v + 2); int now = p.Get(s); Need(now == v + 2 || now == 0, s + " " + v + " -> " + now); p.Set(s, v); }
            return "Strength " + p.Get(BaseAbility.Strength) + ", Guns " + p.Get(Skill.Guns) + " (" + p.Get(Skill.Guns, true) + ")";
        });
        Check("health", () => { float h = p.Health; p.Health = h - 1; Equal(h - 1, p.Health); p.Health = 1e9f; Equal(p.MaxHealth, p.Health); p.Health = h; return "ok"; });
        Check("points and experience", () => { int s = p.SkillPoints, x = p.Experience; p.SkillPoints = s + 3; Equal(s + 3, p.SkillPoints); p.SkillPoints = s; p.GiveExperience(0); return "skill points " + s + ", xp " + x; });
        Check("feats", () =>
        {
            string feat = Feats.Names.First(f => !p.HasFeat(f) && ck.b().Any(x => x.Name == f && x.Purchasable && x.Enabled));
            Need(p.AddFeat(feat) && p.HasFeat(feat), "not added"); Need(p.RemoveFeat(feat) && !p.HasFeat(feat), "not removed");
            return feat + ", " + Feats.Names.Count + " feats";
        });
        Check("cooldowns", () => { int n = p.Cooldowns.Count; p.ClearCooldowns(); return n + " -> " + Equal(0, p.Cooldowns.Count); });
        Check("items", () =>
        {
            int before = p.Items.Sum(i => i.Count);
            Item kit = Item.Create("components\\scraps\\metalscraps", 3);
            p.Give(kit);
            Equal(before + 3, p.Items.Sum(i => i.Count), "count ");
            Item mine = p.Items.Last(i => i.Name == kit.Name);
            Need(p.Take(mine), "not taken");
            return kit.Name + ", " + Item.AllPaths().Count + " item files";
        });
        Check("world", () =>
        {
            TimeSpan t = World.Time;
            World.AdvanceTime(TimeSpan.FromMinutes(5));
            Need(World.Time - t >= TimeSpan.FromMinutes(5), "clock did not move");
            Need(World.Locales.ContainsKey(World.LocaleId) && World.HasVisited(World.LocaleId), "locale " + World.LocaleId);
            return World.LocaleId + " (" + World.Locales[World.LocaleId] + "), " + World.Time + ", " + World.Locales.Count + " locales, " + World.Characters.Count + " characters, combat " + World.InCombat;
        });
        Check("console", () =>
        {
            Need(DevConsole.Commands.Contains("godmode"), string.Join(",", DevConsole.Commands.Take(20)));
            bool god = (((efk)p.Raw).AttributesBase & d8o.v) != 0;
            DevConsole.Run("godmode " + !god); Need(god != ((((efk)p.Raw).AttributesBase & d8o.v) != 0), "no effect"); DevConsole.Run("godmode " + god);
            return DevConsole.Commands.Count + " commands";
        });
        Check("hit chance event and sample hook", () =>
        {
            efk me = (efk)p.Raw, npc = (efk)World.Characters.First(c => !c.IsPlayer && !c.IsDead).Raw;
            MethodInfo calc = AccessTools.GetDeclaredMethods(typeof(euf)).First(m => m.ReturnType == typeof(bg3) && m.GetParameters().Length == 9);
            double Chance(efk from, efk to) => (double)AccessTools.Field(typeof(bg3), "a").GetValue(calc.Invoke(null, new object[] { from, to, 20.0, 1.0, false, false, 1.0, default(c3u), 0.0 }));
            object sample = null;
            foreach (object mod in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.Loader"), "Mods"))
                if (((ModInfo)AccessTools.Field(mod.GetType(), "Info").GetValue(mod)).Id == "sample.mod") sample = AccessTools.Field(mod.GetType(), "Config").GetValue(mod);
            var settings = (List<Setting>)AccessTools.Field(typeof(ModConfig), "Settings").GetValue(sample);
            var on = (Setting<bool>)settings.First(s => s.Key == "steadyAim");
            on.Value = false; double off = Chance(me, npc);
            on.Value = true; double with = Chance(me, npc);
            Need(Math.Abs(with - Math.Min(1, off + 0.1)) < 1e-9, off + " -> " + with);
            forceMiss = true; double miss = Chance(me, npc); forceMiss = false;
            Equal(0.0, miss, "forced miss ");
            return off + ", with the sample mod " + with + ", events " + hits;
        });
    }

    private void Barter() => Check("merchant and barter event", () =>
    {
        Merchant m = Merchant.All.FirstOrDefault() ?? throw new Exception("no merchant on this map");
        m.Restock();
        int stock = m.Stock.Count, money = m.Money;
        m.AddStock(Item.Create("components\\scraps\\metalscraps", 2));
        Need(stock > 0, "no stock after Restock");
        Need(m.OpenBarter(), "barter window did not open");
        var window = Find<b6o>(bpo.GetService<bcm>().aau()) ?? throw new Exception("no barter window");
        MethodInfo refused = AccessTools.Method(typeof(b6o), "c", Type.EmptyTypes);
        bool normal = (bool)refused.Invoke(window, null);
        refuseBarter = true; bool now = (bool)refused.Invoke(window, null); refuseBarter = false;
        Need(!normal && now && barters >= 2, "refused " + normal + "/" + now + ", events " + barters);
        return m.Name + ", store " + m.StoreId + ", " + stock + " stacks, money " + money + ", takes " + string.Join(",", m.Currencies);
    });

    private static TC Find<TC>(euz root) where TC : euz
    {
        if (root is TC hit) return hit;
        foreach (euz c in root.Controls.ToList()) if (Find<TC>(c) is TC found) return found;
        return null;
    }

    private void CheatMenuOpens() => Check("cheat menu opens beside RailLoader", () =>
    {
        Type w = T("UnderrailCheats.BepInEx", "UnderrailCheats.CheatWindow");
        AccessTools.Method(w, "Toggle").Invoke(null, null);
        Need(Static(w, "Current") != null, "no window");
        return "open";
    });

    private string stateBefore;
    private static string State(Player p) => p.Name + "|" + p.Level + "|" + p.Experience + "|" + p.Items.Count + "|" + p.Items.Sum(i => i.Count) + "|" + p.Equipment.Count + "|" + string.Join(",", p.Feats.OrderBy(f => f)) + "|" + p.Get(BaseAbility.Strength) + "|" + p.Get(Skill.Guns);

    private void Save() => Check("save", () =>
    {
        stateBefore = State(Player.Current);
        bpo.GetServiceOrThrow<cnk>().arg("RailLoaderTest");
        Equal(1, beforeSaves, "OnBeforeSave calls ");
        string dir = d5x.d("RailLoaderTest");
        var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
        Need(files.Length > 0, "no files");
        return files.Length + " files in " + dir;
    });

    private void LoadSaved()
    {
        cnk session = bpo.GetServiceOrThrow<cnk>();
        var saves = (a3r)session.arj();
        Check("newest save is the test save", () => { Need(saves != null, "none"); return saves.ToString(); });
        bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.LoadGameFromLocale, saves));
        until = () => saveLoads == 2;
    }

    private void AfterReload() => Check("save round trip", () => { Equal(stateBefore, State(Player.Current)); return stateBefore.Substring(0, Math.Min(80, stateBefore.Length)); });
}
