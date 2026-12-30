using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using RailLoader.SDK;

namespace RailLoader
{
    // The Mods window: what is loaded, each mod's settings, the JSON patches and everything that went wrong.
    internal sealed class ModsWindow : ModWindow
    {
        public ModsWindow() : base("RailLoader " + Loader.Version) { }

        protected override void Build()
        {
            Title = "RailLoader " + Loader.Version;
            Tab("Mods");
            Header("RailLoader mods");
            if (Loader.Mods.Count == 0) Note("None. Mods go into the Mods folder next to underrail.exe.");
            foreach (Mod m in Loader.Mods)
            {
                Mod mod = m;
                Value(mod.Info.Name, () => (mod.State == ModState.Loaded ? "On" : mod.State == ModState.Disabled ? "Disabled" : "Not loaded")
                    + (mod.Info.Version.Length > 0 ? ", version " + mod.Info.Version : ""), mod.State != ModState.Loaded);
                Tip(() => string.Join("\n", new[] { mod.Info.Description, mod.Info.Author.Length > 0 ? "By " + mod.Info.Author : "",
                    mod.Error, "Folder: Mods\\" + System.IO.Path.GetFileName(mod.Info.Folder) }.Where(s => !string.IsNullOrEmpty(s))));
            }
            if (BepInExBridge.Plugins.Count > 0)
            {
                Header("BepInEx plugins");
                foreach (BepInExBridge.Plugin p in BepInExBridge.Plugins)
                {
                    Value(p.Name, () => (!p.Loaded ? "Not loaded" : p.Error == null ? "On" : "Has errors") + ", version " + p.Version, p.Error != null);
                    Tip((p.Error == null ? "" : p.Error + "\n") + p.Id + "\nFile: " + System.IO.Path.GetFileName(p.File));
                }
            }

            Tab("Settings");
            Settings("RailLoader", Loader.Config);
            foreach (Mod m in Loader.Mods.Where(m => m.State == ModState.Loaded && m.Config.Settings.Count > 0)) Settings(m.Info.Name, m.Config);

            if (JsonPatches.All.Count > 0)
            {
                Tab("Game data");
                foreach (var byMod in JsonPatches.All.GroupBy(p => p.Mod))
                {
                    Header(byMod.Key.Info.Name);
                    foreach (JsonPatches.Patch p in byMod)
                    {
                        Value(p.Target.Substring(p.Target.LastIndexOfAny(new[] { '\\', '/' }) + 1), () => p.Errors.Count > 0 ? "Error: " + p.Errors[0] : "Changed: " + p.Status, p.Errors.Count > 0);
                        Tip(() => p.Kind + ": " + p.Target + "\nFile: " + p.File + "\n" + (p.Errors.Count > 0 ? string.Join("\n", p.Errors) : string.Join("\n", p.Values.Select(v => v.Key + ": " + Show(v.Value)))));
                    }
                }
            }

            List<string> problems = Loader.Mods.Where(m => m.State != ModState.Loaded).Select(m => m.Info.Name + ": " + m.Error)
                .Concat(BepInExBridge.Plugins.Where(p => p.Error != null).Select(p => p.Name + ": " + p.Error))
                .Concat(JsonPatches.All.SelectMany(p => p.Errors.Select(e => p.Mod.Info.Name + ", " + p.File + ": " + e)))
                .Concat(Loader.Problems).ToList();
            if (problems.Count == 0) return;
            Tab("Problems (" + problems.Count + ")");
            Note("Details are in RailLoader\\RailLoader.log.");
            foreach (string p in problems) Paragraph(p);
        }

        private static string Show(object v) => v is Dictionary<string, object> d ? string.Join(", ", d.Select(x => x.Key + " " + x.Value)) : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        private void Settings(string name, ModConfig config)
        {
            Header(name);
            foreach (Setting s in config.Settings)
            {
                if (s is Setting<bool> b) Toggle(s.Label, () => b.Value, v => b.Value = v);
                else if (s is Setting<int> i) Slider(s.Label, s.Min, s.Max, s.Step, () => i.Value, v => i.Value = v, s.Format);
                else if (s is Setting<string> c && s.Options != null) Dropdown(s.Label, s.Options, o => o, () => c.Value, v => c.Value = v);
                else if (s is Setting<string> t) TextInput(s.Label, 200, () => t.Value, "Set", v => t.Value = v);
                if (!string.IsNullOrEmpty(s.Tip)) Tip(s.Tip);
            }
            Button(" ", "Defaults", () => { foreach (Setting s in config.Settings) s.Reset(); });
            Tip("Sets these options back to the author's values.");
        }
    }

    // "Mods" above "Exit" in the main menu.
    internal static class MainMenuButton
    {
        private static ModWindow window;

        public static void Install(Harmony harmony, ModWindow opens)
        {
            window = opens;
            harmony.Patch(AccessTools.Constructor(typeof(a8k), new[] { typeof(azl) }), postfix: new HarmonyMethod(typeof(MainMenuButton), nameof(Add)));
        }

        // The menu's entries are zt buttons in one panel, evenly spaced: Exit moves down one step, Mods takes its place.
        private static void Add(a8k __instance)
        {
            try
            {
                zt exit = R.Get<zt>(typeof(a8k), __instance, "h"), above = R.Get<zt>(typeof(a8k), __instance, "g");
                euz panel = exit.Parent;
                int step = exit.Location.Y - above.Location.Y;
                var mods = new zt { Text = "Mods", Size = exit.Size, Location = exit.Location, HorizontalAlignment = exit.HorizontalAlignment, VerticalAlignment = exit.VerticalAlignment };
                mods.b = exit.b;
                mods.c = exit.c;
                mods.h = exit.h;
                AccessTools.Method(typeof(a8k), "a", new[] { typeof(zt) }).Invoke(__instance, new object[] { mods });
                e4z.j(mods);
                mods.p((EventHandler<b25>)((s, e) => window.Open()));
                exit.Location = new Point(exit.Location.X, exit.Location.Y + step);
                panel.Location = new Point(panel.Location.X, panel.Location.Y - step);
                panel.Size = new esj(R.W(panel.Size), R.H(panel.Size) + step);
                panel.aox(mods);
            }
            catch (Exception e) { LogFile.Error("Mods entry in the main menu: " + e); }
        }
    }
}
