using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;
using RailLoader.SDK;

namespace RailLoader
{
    internal static class Loader
    {
        public const string GameVersion = "1.3.1.2";
        public static readonly string Version = typeof(Loader).Assembly.GetName().Version.ToString(3);
        public static List<Mod> Mods = new List<Mod>();
        public static ModConfig Config;
        public static Setting<string> Hotkey;
        /// Problems that belong to no mod.
        public static readonly List<string> Problems = new List<string>();
        public static readonly System.Collections.Concurrent.ConcurrentQueue<Action> NextTick = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        private static readonly ModsWindow window = new ModsWindow();
        private static bool keyWasDown;

        // Runs after the game's assembly is loaded and before its Main.
        public static void Start()
        {
            LogFile.Init(Path.Combine(Boot.Home, "RailLoader.log"));
            LogFile.Info("RailLoader " + Version + ", game " + InstalledGame() + ", Harmony " + typeof(Harmony).Assembly.GetName().Version + " from " + typeof(Harmony).Assembly.Location);
            Guard.Fault = OnFault;
            Config = new ModConfig(Path.Combine(Boot.Home, "config.json"), "RailLoader");
            Hotkey = Config.Choice("hotkey", "Open this window", "F7", new[] { "Off", "F4", "F6", "F7", "F10", "F11", "F12", "Insert", "Home" },
                "Works in the main menu and in the game. The main menu also has a Mods entry.");
            var harmony = new Harmony("railloader");
            HarmonyFixes.Apply(harmony);
            if (Boot.Repaired != null)
            {
                string[] missing = File.ReadAllLines(Path.Combine(Boot.Repaired, "missing.txt"));
                LogFile.Info("Repaired for this game version" + (missing.Length > 0 ? ", without " + string.Join(", ", missing) : ""));
                Renames.Install(harmony, GameTypes.Assembly);
                try { CheckControls(typeof(ModWindow).Assembly); }
                catch (Exception e) { ModWindow.Unavailable = true; Problem("Mod windows are not available in this game version: " + e.Message); }
            }
            if (Boot.Repaired == null) Step("Checking the game version", CheckGame);
            string warning = Boot.Repaired == null ? VersionWarning(InstalledGame()) : null;
            if (warning != null) Boot.Tell(warning);
            GameEvents.LoaderTick = Tick;
            GameEvents.LoaderInitialized = () =>
            {
                LogFile.Info("Main menu after " + (int)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalSeconds + " s");
                JsonPatches.Verify();
            };
            GameEvents.Install(harmony);
            if (!ModWindow.Unavailable) Step("The Mods entry in the main menu", () => MainMenuButton.Install(harmony, window));
            Step("Reading Mods", ReadMods);
            foreach (Mod m in Mods.Where(m => m.State == ModState.Loaded)) m.Load();
            Step("JSON patches", () => JsonPatches.Install(harmony, Mods));
            Step("BepInEx plugins", BepInExBridge.Load);
            Step("VaultVox", StartVaultVox);
            LogFile.Info(Mods.Count(m => m.State == ModState.Loaded) + " of " + Mods.Count + " mods, " + BepInExBridge.Plugins.Count(p => p.Loaded) + " of " + BepInExBridge.Plugins.Count + " BepInEx plugins loaded");
        }

        private static void Step(string what, Action step)
        {
            try { step(); }
            catch (Exception e) { Problem(what + ": " + e.Message); LogFile.Error(e.ToString()); }
        }

        public static void Problem(string text) { Problems.Add(text); LogFile.Error(text); }

        // The version the main menu shows (the file's own version is always 0.1.0). Not inlined: an update may rename the class.
        private static string InstalledGame() { try { return ReadGameVersion(); } catch (Exception) { return "unknown"; } }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ReadGameVersion() => dm9.d.ToString();

        private static void CheckGame()
        {
            List<string> moved = GameTypes.Mismatches();
            if (moved.Count > 0)
                Problem("The game version is " + InstalledGame() + ", this RailLoader is made for " + GameVersion + ": " + moved.Count + " game classes moved (" + string.Join(", ", moved.Take(5)) + "...). Update RailLoader; mods may fail until then.");
        }

        // After a repair. The game calls a window's methods every frame, outside of any try: one that doesn't fit this version would crash it.
        public static void CheckControls(Assembly a)
        {
            if (Boot.Repaired == null) return;
            foreach (Type t in a.GetTypes().Where(t => t.BaseType?.Assembly == GameTypes.Assembly && !t.ContainsGenericParameters))
                foreach (MethodBase m in t.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Cast<MethodBase>().Concat(t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters))
                    try { RuntimeHelpers.PrepareMethod(m.MethodHandle); }
                    catch (Exception e) { throw new Exception(t.Name + "." + m.Name + " does not fit it (" + e.Message + ")", e); }
        }

        // Once per game version: the Mods window may be among the things that no longer work.
        private static string VersionWarning(string installed)
        {
            if (installed == GameVersion || Config.Get("warnedGameVersion", "") == installed) return null;
            Config.Set("warnedGameVersion", installed);
            return "This RailLoader is made for Underrail " + GameVersion + ", the installed version is " + installed + ".\n\nThe game starts as always, but RailLoader and mods may not work. Look for a newer RailLoader.\n\nThis message comes once per game version.";
        }

        // Switches in the Mods window; read at the next start.
        public static bool IsOff(string id) => Config.Get(Config.SwitchKey(id), false);
        public static void SetOff(string id, bool off) => Config.Set(Config.SwitchKey(id), off);

        // VaultVox (speech mod) also starts through underrail.exe.config, and there is only one: with ours in place we start it.
        private static void StartVaultVox()
        {
            if (!File.Exists(Path.Combine(Boot.GameDir, "UnderrailVaultVox.dll"))) return;
            const string Manager = "UnderrailVaultVox.VaultVoxDomainManager";
            var manager = Assembly.Load("UnderrailVaultVox").CreateInstance(Manager) as AppDomainManager;
            if (manager == null) throw new TypeLoadException("this VaultVox version has no " + Manager);
            manager.InitializeNewDomain(AppDomain.CurrentDomain.SetupInformation);
            LogFile.Info("Started VaultVox; its own log is UnderrailVaultVox_latest.log");
        }

        private static void ReadMods()
        {
            string dir = Path.Combine(Boot.GameDir, "Mods");
            Directory.CreateDirectory(dir);
            Mods = Mod.Order(Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).Where(d => File.Exists(Path.Combine(d, "mod.json"))).Select(Mod.Read).ToList());
        }

        private static void Tick(bool active)
        {
            while (NextTick.TryDequeue(out Action a))
                try { a(); } catch (Exception e) { LogFile.Error("Next tick: " + e); }
            bool down = Enum.TryParse(Hotkey.Value, out Keys key) && active && Keyboard.GetState().IsKeyDown(key);
            if (down && !keyWasDown) window.Toggle();
            keyWasDown = down;
        }

        // Mod code threw: find the mod by its assembly and disable it.
        private static void OnFault(Delegate handler, string where, Exception e)
        {
            Assembly assembly = handler.Method.Module.Assembly;
            Mod mod = Mods.FirstOrDefault(m => m.Owns(assembly));
            if (mod != null) mod.Disable(where + ": " + e.Message, e);
            else
            {
                GameEvents.RemoveHandlers(h => ReferenceEquals(h, handler));
                BepInExBridge.Fault(handler.Method, where, e, handler);
            }
        }
    }
}
