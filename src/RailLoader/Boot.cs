using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RailLoader
{
    // The way in. .NET creates this AppDomainManager in underrail.exe's own process before the game's Main runs.
    // This class may only use mscorlib/System types: nothing in lib\ can be resolved before Isolate() has run, and
    // binding the game's assembly inside InitializeNewDomain makes the start fail (FileLoadException E_UNEXPECTED).
    public class Boot : AppDomainManager
    {
        internal static string GameDir, Home, Lib;
        private static bool started;

        public override void InitializeNewDomain(AppDomainSetup info)
        {
            base.InitializeNewDomain(info);
            try
            {
                GameDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                Home = Path.Combine(GameDir, "RailLoader");
                Lib = Path.Combine(Home, "lib");
                // Other launchers (UnderrailCheats.exe) start the manager named in underrail.exe.config in their own process,
                // where their Harmony is already in use. Two Harmony versions on the same methods don't work.
                if (started || !AppDomain.CurrentDomain.IsDefaultAppDomain() ||
                    !Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName).Equals("underrail.exe", StringComparison.OrdinalIgnoreCase)) return;
                started = true;
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            }
            catch (Exception e) { Crash(e); }
        }

        // The CLR loads the game's assembly right before running its Main.
        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs e)
        {
            if (e.LoadedAssembly.GetName().Name != "underrail") return;
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            try
            {
                Isolate();
                Start();
            }
            catch (Exception ex) { Crash(ex); }
        }

        // Not inlined: its types may only be resolved after Isolate().
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Start() => Loader.Start();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
        // Warning sign, in front of other windows. The game waits until it is closed.
        internal static void Tell(string text) => MessageBoxW(IntPtr.Zero, text, "RailLoader", 0x30 | 0x10000 | 0x40000);

        // Without RailLoader the game still runs, so the player is told, the reason goes to a file and the start goes on.
        private static void Crash(Exception e)
        {
            try { File.AppendAllText(Path.Combine(Home, "RailLoader.log"), "ERROR RailLoader did not start: " + e + Environment.NewLine); } catch { }
            if (started) try { Tell("RailLoader could not start, so the game runs without mods.\n\n" + e.Message + "\n\nThe details are in RailLoader\\RailLoader.log. After a game update, look for a newer RailLoader."); } catch { }
        }

        // The game folder may hold another mod's 0Harmony.dll, and .NET looks there first; the file is unsigned, so any
        // version is accepted. Loading ours first settles it for the whole process: later requests for "0Harmony" of any
        // version get the loaded one. For that moment the probing is switched to RailLoader\lib only.
        private static void Isolate()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            object context = typeof(AppDomain).GetMethod("GetFusionContext", Any).Invoke(AppDomain.CurrentDomain, null);
            MethodInfo update = typeof(AppDomainSetup).GetMethod("UpdateContextProperty", Any);
            void Set(string key, string value) => update.Invoke(null, new[] { context, key, value });

            string[] names = Directory.GetFiles(Lib, "*.dll").Select(Path.GetFileNameWithoutExtension).ToArray();
            Set("PRIVATE_BINPATH", "RailLoader\\lib");
            Set("BINPATH_PROBE_ONLY", "");
            try { foreach (string name in names) Assembly.Load(name); }
            finally { Set("BINPATH_PROBE_ONLY", null); }

            // HarmonyX asks for the signed Mono.Cecil 0.10.4 while BepInEx ships a newer one: match by name.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                return names.Contains(name, StringComparer.OrdinalIgnoreCase)
                    ? AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name.Equals(name, StringComparison.OrdinalIgnoreCase)) : null;
            };
        }
    }
}
