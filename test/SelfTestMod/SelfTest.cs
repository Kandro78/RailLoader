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
public class SelfTest : TestMod
{
    [DllImport("kernel32.dll")] private static extern IntPtr VirtualAlloc(IntPtr at, UIntPtr size, uint type, uint protect);
    [DllImport("kernel32.dll")] private static extern bool VirtualFree(IntPtr at, UIntPtr size, uint type);

    private int beforeSaves, hits, barters;
    private bool refuseBarter, forceMiss;

    public override void Load()
    {
        base.Load();
        GameEvents.OnBeforeSave += e => beforeSaves++;
        GameEvents.OnHitCalculation += e => { hits++; if (forceMiss) e.Chance = 0; };
        GameEvents.OnBarterValidate += e => { barters++; if (refuseBarter) e.Allowed = false; };
    }


    protected override void Plan()
    {
        looking = Mods;
        Then(1500, Menu);
        Features();
        foreach (var size in new[] { new[] { 1024, 768 }, new[] { 1280, 1024 }, new[] { 1920, 1080 }, new[] { 2560, 1440 } })
        {
            Then(500, () => { Resolution(size[0], size[1]); UiSizeTo(AutoSize(size[0], size[1])); });
            Then(1000, () => new ep0().a()); // the game lays its main menu out only when it is built
            Then(2500, () => { MenuFits(); Shot("menu-" + size[1]); });
            Windows(size[1] + "-");
            RowsWindow(size[1] + "-");
        }
        ByMouse();
        FaultyWindow();
        Then(500, () => { UiSizeTo(UiSize.Classic); });
        Then(2500, () => { });
        Windows("classic-");
        RowsWindow("classic-");
        Then(500, () => { UiSizeTo(startSize.Value); });
        Then(1500, Resume);
        Then(4000, InGame);
        Then(300, NewItems);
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
        Then(500, WithoutTheMod);
        Then(4000, () => Check("a save with new items loads without their mod", () =>
        {
            Equal(0, Count("New test pistol") + Count("New test scrap"), "new items ");
            return Equal(stateBefore.Split('|')[3], Player.Current.Items.Count.ToString(), "stacks ") + ", now: " + string.Join(", ", Player.Current.Items.Where(i => i.Name == "Unknown").Select(i => i.Name + " x" + i.Count));
        }));
        Then(300, () => Check("bag with such items opens", () => { Need(Merchant.All.First().OpenBarter(), "barter window did not open"); return "ok"; }));
        Then(1500, () => { Check("bag with such items is drawn", () => { Need(Find<b6o>(bpo.GetService<bcm>().aau()) != null, "window is gone"); return "ok"; }); Shot("unknown-items"); });
        Done();
    }

    // ---- the player's way: mouse only ----

    private static euz MenuEntry(string text) => All(bpo.GetServiceOrThrow<bcm>().aau()).OfType<zt>().First(z => z.Text == text);
    // The checkbox in the row of this label.
    private static euz SwitchOf(string mod) { euz label = Shown<avo>(mod); return All(Core).OfType<cao>().Where(ShownNow).Where(c => c.at().X > label.at().X).OrderBy(c => Math.Abs(Box(c).Center.Y - Box(label).Center.Y)).ThenBy(c => c.at().X).First(); }
    private static bool Off(string id) => (bool)AccessTools.Method(T("RailLoader", "RailLoader.Loader"), "IsOff").Invoke(null, new object[] { id });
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
        Click(() => SwitchOf("Sample Mod"));
        Then(800, () => { Check("the text beside the switch is not covered", () => ((System.Collections.IDictionary)AccessTools.Field(Core.GetType(), "tips").GetValue(Core)).Contains(SwitchOf("Sample Mod")) ? throw new Exception("tooltip on the checkbox") : "no tooltip"); Check("switch a mod off", () => Shown<avo>("Off after a restart").Text + ", " + Equal(true, Off("sample.mod"), "stored ")); Shot("mouse-switch"); });
        Click(() => SwitchOf("Sample Mod"));
        Then(400, () => Check("switch it on again", () => Shown<avo>("On, version 1.1.1").Text + ", " + Equal(false, Off("sample.mod"), "stored ")));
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
            if (tab == "Settings") Then(0, () => Check("settings rows", () => { Need(All(Core).OfType<aw9>().Any(ShownNow), "none"); return "there"; }));
            Then(700, () => Shot(prefix + tab.Replace(" ", "").ToLowerInvariant()));
        }
        Then(200, CloseMods);
    }

    // ---- the row kinds the Mods window doesn't use ----

    private sealed class Rows : ModWindow
    {
        public int Count = 30, Clicked = -1, Number = 7;
        public int[] Typed;
        public ListRow<int> Picked;
        public Setting<bool> On;
        public Setting<int> Speed;
        public string Entry = "initial";
        public Rows() : base("Rows") { }
        protected override int TabRows => 2;
        protected override void Build()
        {
            FooterButton("Other", () => Clicked = 99, "tip");
            Tab("Lists");
            Header("A long list");
            Picked = List("Numbers", () => Enumerable.Range(1, Count), n => "Entry " + n, ("Take", n => Clicked = n), ("Fewer", n => Count = 3), ("More", n => Count = 30), ("Fourth", n => { }));
            Tip(() => "Entry " + Picked.Selected);
            List("Nothing", () => new string[0], x => x, ("Never", x => Clicked = -5));
            Text(() => "Picked " + Picked.Selected);
            NextColumn();
            Header("Numbers");
            Buttons(() => "Value: " + Number, ("-1", () => Number--), ("+1", () => Number++));
            Buttons("One", ("A longer caption", () => { }));
            Numbers("Time", new[] { 1, 30 }, new[] { "h", "min" }, "Skip", v => Typed = v);
            Tab("Settings");
            WideLabels(40);
            Header("Counted");
            Show(On, count: true);
            Show(Speed, count: true);
            Text(() => "State " + On.Value + " / " + Speed.Value);
            TextInput("Entry", 20, () => Entry, "Submit", value => Entry = value.ToUpperInvariant());
            for (int i = 3; i <= 12; i++) { Tab("Tab " + i); Header("Section " + i); Note("Page " + i); }
        }
    }

    private Rows rows;
    private void RowsWindow(string prefix)
    {
        Then(200, () =>
        {
            if (rows == null) rows = new Rows { On = Config.Toggle("rowsOn", "A switch", true, "Its tip"), Speed = Config.Slider("rowsSpeed", "A speed", 100, 50, 300, 25, null, v => v + "%") };
            rows.On.Reset(); rows.Speed.Reset(); rows.LastTab = "Lists"; rows.Count = 30;
            Need(rows.Open(), "no screen");
            looking = rows;
        });
        foreach (string tab in new[] { "Lists", "Settings", "Tab 12" })
        {
            Then(300, () => ShowTab(prefix + "rows ", tab));
            Then(500, () => Shot(prefix + "rows-" + tab.Replace(" ", "").ToLowerInvariant()));
        }
        if (prefix == "1080-") RowsByMouse();
        Then(200, () => { rows.Close(); looking = Mods; });
    }

    private void RowsByMouse()
    {
        Then(200, () => ShowTab("mouse-", "Lists"));
        Click(() => Shown<dak>(">"));
        Click(() => Shown<dak>("Take"));
        Then(400, () => Check("list: next page and its first entry", () => Equal(15, rows.Clicked) + ", shown: " + Shown<avo>("Picked 15").Text));
        Click(() => Shown<dak>("Fewer"));
        Then(400, () => Check("list: shorter after a click", () => { Equal(1, rows.Picked.Selected, "picked "); return Equal(false, Shown<dak>(">").Enabled, "arrows "); }));
        Click(() => Shown<dak>("+1"));
        Click(() => Shown<dak>("Skip"));
        Click(() => Shown<dak>("Other"));
        Then(400, () => Check("button row, number row and bottom button", () =>
        {
            Shown<avo>("Value: 8");
            Equal("1,30", string.Join(",", rows.Typed));
            return Equal(99, rows.Clicked, "bottom button ");
        }));
        Then(200, () => ShowTab("mouse-", "Settings"));
        Click(() => All(Core).OfType<cao>().Where(ShownNow)
            .OrderBy(c => Math.Abs(Box(c).Center.Y - Box(Shown<avo>("A switch")).Center.Y)).First());
        Then(400, () => Check("checkbox refresh", () => Shown<avo>("State False / 100").Text));
        Then(200, () => All(Core).OfType<oz>().Single(ShownNow).e(150));
        Then(200, () => Check("slider refresh", () => Shown<avo>("State False / 150").Text));
        c68 Entry() => All(Core).OfType<c68>().Single(ShownNow);
        Then(200, () => Check("text refresh preserves edits", () =>
        {
            rows.Entry = "updated";
            rows.Refresh();
            Equal("updated", Entry().Text);
            Entry().Text = "draft";
            rows.Entry = "external";
            rows.Refresh();
            return Equal("draft", Entry().Text);
        }));
        Click(() => Shown<dak>("Submit"));
        Then(200, () => Check("text refresh after submit", () => Equal("DRAFT", Entry().Text)));
        Then(400, () =>
        {
            Check("counts changed settings", () =>
            {
                var header = Shown<dak>("Settings (2)");
                Equal("Settings (2)", ((cvh)header.Tag).Text);
                return header.Text + ", " + Shown<avo>("2 changed").Text;
            });
            Shot("mouse-rows-counted");
        });
    }

    // Every callback of this window throws: the game draws on, and each error reaches OnError once.
    private sealed class Faulty : ModWindow
    {
        public readonly List<string> Errors = new List<string>();
        public Faulty() : base("Faulty") { }
        protected override bool OnError(Exception e) { Errors.Add(e.Message); return true; }
        private static T Throw<T>(string what) => throw new InvalidOperationException(what);
        protected override void Build()
        {
            Tab("Faulty");
            Toggle("Counted", () => false, v => { });
            Count(() => Throw<bool>("count"));
            Slider("Slider", 0, 10, 1, () => 5, v => { }, v => Throw<string>("format"));
            Dropdown("Drop-down", new[] { 1, 2 }, v => Throw<string>("dropdown"), () => 1, v => { });
            List("List", () => new[] { 1, 2 }, v => Throw<string>("list"), ("Act", v => Throw<int>("action")));
        }
    }

    private readonly Faulty faulty = new Faulty();
    private void FaultyWindow()
    {
        Then(200, () => { Need(faulty.Open(), "no screen"); looking = faulty; });
        Click(() => Shown<dak>("Act"));
        Then(500, () => Check("a window whose callbacks throw", () =>
        {
            Need(faulty.IsOpen, "closed");
            return Equal("action,count,dropdown,format,list", string.Join(",", faulty.Errors.OrderBy(e => e, StringComparer.Ordinal)));
        }));
        Then(200, () => { faulty.Close(); looking = Mods; });
    }

    private static int featureCalls;
    private static void FeatureThrows() { featureCalls++; throw new InvalidOperationException("meant to fail"); }
    private static void FeatureWorks(ref int __result) => __result += 100;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] private static int FeatureTarget() => 1;

    private void Features()
    {
        Hooks bad = null, good = null;
        Check("a feature that can't be installed", () =>
        {
            Hooks broken = Hooks.Feature("no target", h => h.Before(null, Hooks.Method(typeof(SelfTest), nameof(FeatureThrows))));
            Need(broken.Error != null, "no error");
            return broken.Error;
        });
        Check("a feature's throwing hook", () =>
        {
            MethodInfo target = AccessTools.Method(typeof(SelfTest), nameof(FeatureTarget));
            bad = Hooks.Feature("throws", h => h.Before(target, Hooks.Method(typeof(SelfTest), nameof(FeatureThrows))));
            good = Hooks.Feature("works", h => h.After(target, Hooks.Method(typeof(SelfTest), nameof(FeatureWorks))));
            for (int i = 0; i < 9; i++) Equal(101, FeatureTarget());
            Equal(null, bad.Error, "after 9 errors ");
            FeatureTarget();
            return "after 10 errors: " + bad.Error;
        });
        Then(300, () => Check("only that feature is off", () =>
        {
            Equal(101, FeatureTarget());
            Equal(10, featureCalls, "calls of the broken hook ");
            Need(bad.Error == "meant to fail" && good.Error == null, bad.Error + " / " + good.Error);
            return "the mod and its other feature go on";
        }));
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
            Equal("Failed", states["TEST.ZFIRST"]);
            Equal("Failed", states["railloader"]);
            Equal("Loaded", states["test.needsloader"]);
            Equal("Failed", states["test.invalid"]);
            Equal("Failed", states["test.needsbroken"]);
            Equal("Off", states["test.off"]);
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
        Check("plugin startup cleanup and shared DLL tick isolation", () =>
        {
            int Ticks(string type) => (int)Static(T("RailLoaderTest.BepInEx", type), "Ticks");
            Equal(0, Ticks("BadPlugin"));
            Equal(1, Ticks("TickPlugin"));
            Need(Ticks("HealthyPlugin") > 1, "healthy sibling lost its callback");
            var errors = new Dictionary<string, string>();
            foreach (object p in (System.Collections.IEnumerable)Static(T("RailLoader", "RailLoader.BepInExBridge"), "Plugins"))
                errors[(string)AccessTools.Field(p.GetType(), "Id").GetValue(p)] = (string)AccessTools.Field(p.GetType(), "Error").GetValue(p);
            Need(errors["railloader.test.healthy"] == null && errors["railloader.test.good"] == null, "wrong plugin blamed");
            Need(errors["railloader.test.tick"]?.Contains("tick failure") == true, "missing tick failure");
            return Ticks("HealthyPlugin") + " healthy ticks";
        });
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
            Need(coin.Name != "From broken mod", "failed mod changed coin");
            Equal(0.0, coin.Weight, "coin weight ");
            Equal(0.5, scrap.Weight, "scrap weight ");
            Equal<double?>(5, scrap.BaseValue, "scrap value ");
            var pistol = ItemDefinition.Get(TestItem).Fields();
            Equal("Self-test item", (string)pistol["name"]);
            Equal(77, (int)pistol["magazine"], "magazine ");
            return "coin " + coin.Weight + ", scrap " + scrap.Weight + "/" + scrap.BaseValue + ", " + pistol["name"] + " magazine " + pistol["magazine"];
        });
        Check("new items through JSON", () =>
        {
            Item pistol = Item.Create(NewPistol), old = Item.Create(TestItem);
            Equal("New test pistol", pistol.Name); Equal<double?>(1234, pistol.Definition.BaseValue, "value ");
            Equal(77, (int)pistol.Definition.Fields()["magazine"], "magazine from the patched base ");
            Equal("Self-test item", old.Name, "the base stays: ");
            Need(pistol.Raw.GetType() == old.Raw.GetType(), "kind " + pistol.Raw.GetType().Name);
            var paths = Item.AllPaths();
            Equal(1, paths.Count(path => path.Equals(@"weapons\ak", StringComparison.OrdinalIgnoreCase)));
            Equal(1, paths.Count(path => path == NewPistol));
            Need(!paths.Contains(@"railloader.test\nobase") && !paths.Contains(@"railloader.test\chain"), "invalid new item listed");
            Need(paths.Contains(NewScrap) && paths.Contains("weapons\\glock17"), "not in AllPaths");
            Equal("AK", ItemDefinition.Get("weapons\\ak").Name.Substring(0, 2), "the game's own item stays: ");
            return pistol.Name + ", code " + pistol.Definition.Code;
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
            foreach (string want in new[] { "no\\such\\base", "must be an item of the game", "already has an item", "nosuchstore" }) Need(errors.Any(e => e.Contains(want)), want + " missing in " + string.Join("; ", errors));
            Need(errors.Any(e => e.Contains("99") && e.Contains("no requirement")), "numeric requirement accepted");
            return Equal(8, errors.Count, string.Join("; ", errors) + ": ");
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

    public const string TestItem = "weapons\\glock17", NewPistol = "railloader.test\\pistol", NewScrap = "railloader.test\\scrap";
    private static void Heavier(ref double __result) => __result += 1000;

    private void Resume()
    {
        Check("throwing hook's mod is disabled", () => Equal(2, (int)AccessTools.Method(T("ThrowInHook", "ThrowingMod"), "Target").Invoke(null, new object[] { 1 }), "Target(1) = "));
        ResumeLastSaved();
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

    private static int Count(string name) => Player.Current.Items.Where(i => i.Name == name).Sum(i => i.Count);

    private void NewItems()
    {
        Check("new items stack only with themselves", () =>
        {
            Player.Current.Give(Item.Create("components\\scraps\\metalscraps", 2));
            int old = Player.Current.Items.Where(i => i.Definition?.Code == "metalScraps").Sum(i => i.Count);
            Player.Current.Give(Item.Create(NewScrap, 2)); Player.Current.Give(Item.Create(NewScrap, 3)); Player.Current.Give(Item.Create(NewPistol));
            Equal(5, Count("New test scrap"), "scrap "); Equal(1, Count("New test pistol"), "pistol ");
            Equal(old, Player.Current.Items.Where(i => i.Definition?.Code == "metalScraps").Sum(i => i.Count), "old scrap ");
            return "5 new, " + old + " old";
        });
        Check("merchants sell new items", () =>
        {
            Merchant m = Merchant.All.FirstOrDefault() ?? throw new Exception("no merchant on this map");
            foreach (var add in new Dictionary<string, int> { { NewScrap, 3 }, { NewPistol, 2 } })
            {
                var patch = ((System.Collections.IDictionary)Static(T("RailLoader", "RailLoader.JsonPatches"), "newItems"))[add.Key];
                ((Dictionary<string, object>)AccessTools.Field(patch.GetType(), "Merchants").GetValue(patch))[m.StoreId] = add.Value;
            }
            Func<int> stock = () => m.Stock.Where(i => i.Name == "New test scrap").Sum(i => i.Count);
            Equal(0, stock(), "before ");
            ((dvp)m.Raw).aqc(); Equal(3, stock(), "at the next visit ");
            ((dvp)m.Raw).aqc(); Equal(3, stock(), "at the visit after that ");
            m.Restock(); Equal(3, stock(), "after a restock ");
            Equal("1,1", string.Join(",", m.Stock.Where(i => i.Name == "New test pistol").Select(i => i.Count)), "pistols, one per slot ");
            return m.StoreId + " has 3 and 2 single ones";
        });
    }

    // As if the mod had been removed: its items unknown to the loader, the game's item cache empty, the save loaded again.
    private void WithoutTheMod()
    {
        Check("new items survive saving and loading", () => { Equal(5, Count("New test scrap"), "scrap "); Equal(1, Count("New test pistol"), "pistol "); return "5 and 1"; });
        ((System.Collections.IDictionary)Static(T("RailLoader", "RailLoader.JsonPatches"), "newItems")).Clear();
        ((System.Collections.IDictionary)AccessTools.Field(typeof(ez2), "a").GetValue(null)).Clear();
        bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.LoadGameFromLocale, (a3r)bpo.GetServiceOrThrow<cnk>().arj()));
        until = () => saveLoads == 3;
    }

    private void Barter() => Check("merchant and barter event", () =>
    {
        Merchant m = Merchant.All.FirstOrDefault() ?? throw new Exception("no merchant on this map");
        m.Restock();
        // Exercise demand independently of the random stock generated for this store.
        var store = (dvp)m.Raw;
        var stack = Item.Create("components\\scraps\\metalscraps", 2);
        var category = ((coh)stack.Raw).Definition.bi();
        var demand = store.aqb();
        bool hadLimit = demand.TryGetValue(category, out int limit);
        try
        {
            demand.Remove(category);
            Equal(false, m.Buys(stack));
            demand[category] = 1;
            Equal(false, m.Buys(stack));
            demand[category] = 2;
            Equal(true, m.Buys(stack));
            Equal(2, demand[category]);
            demand[category] = -1;
            Equal(true, m.Buys(stack));
        }
        finally
        {
            if (hadLimit) demand[category] = limit;
            else demand.Remove(category);
        }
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
