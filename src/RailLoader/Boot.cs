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
        // The game build this RailLoader is made for (the module version id of underrail.exe). Goes with Loader.GameVersion.
        private const string GameBuild = "36eb253f-6e79-4887-af36-33cd9f957ba4";
        // Game: the running underrail.exe. Original: our copy of the build above. Repaired: folder of the corrected DLLs, or null.
        internal static string GameDir, Home, Lib, Game, Original, Repaired;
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
                Game = e.LoadedAssembly.Location;
                Original = Path.Combine(Home, "original", GameBuild + ".exe");
                string build = e.LoadedAssembly.ManifestModule.ModuleVersionId.ToString();
                bool repair = build != GameBuild && File.Exists(Original);
                Isolate(repair ? "RailLoader.SDK" : null);
                if (repair) { StartRepaired(Path.Combine(Home, "repaired", build.Substring(0, 8) + "-" + typeof(Boot).Module.ModuleVersionId.ToString().Substring(0, 8)), build); return; }
                if (build == GameBuild) try { KeepOriginal(); } catch (Exception ex) { File.AppendAllText(Path.Combine(Home, "original.log"), ex + Environment.NewLine); }
                Start();
            }
            catch (Exception ex) { Crash(ex); }
        }

        // Not inlined: its types may only be resolved after Isolate().
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Start() => Loader.Start();

        // For the day an update changes the names: the comparison needs the build that still fits.
        private static void KeepOriginal()
        {
            if (File.Exists(Original)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Original));
            File.Copy(Game, Original + ".tmp", true);
            File.Move(Original + ".tmp", Original);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartRepaired(string folder, string build)
        {
            Repaired = folder;
            string sdk = Path.Combine(folder, "RailLoader.SDK.dll"), loader = Path.Combine(folder, "RailLoader.Repaired.dll"), done = Path.Combine(folder, "missing.txt"); // written last
            if (!File.Exists(done))
            {
                Tell("Underrail was updated. RailLoader now adapts itself and your mods to the new version. That takes up to a minute, once; the game starts by itself afterwards.\n\nIf something does not work, look for a newer RailLoader. Keep a copy of your saves until then.");
                Directory.CreateDirectory(folder);
                if (!File.Exists(Repair.MapFile)) Repair.WriteMap();
                System.Collections.Generic.List<string> missing = Repair.Write(Path.Combine(Lib, "RailLoader.SDK.dll"), sdk, null, build);
                missing.AddRange(Repair.Write(typeof(Boot).Assembly.Location, loader, "RailLoader.Repaired"));
                File.WriteAllLines(done, missing);
            }
            Probing("PRIVATE_BINPATH", folder.Substring(GameDir.Length + 1)); // or .NET would find the SDK in lib as well
            Assembly.Load("RailLoader.SDK");
            Assembly.Load("RailLoader.Repaired").GetType("RailLoader.Boot").GetMethod("Continue", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { new[] { GameDir, Home, Lib, Game, Original, Repaired } });
        }

        // In the corrected copy of this DLL.
        private static void Continue(string[] paths)
        {
            GameDir = paths[0]; Home = paths[1]; Lib = paths[2]; Game = paths[3]; Original = paths[4]; Repaired = paths[5];
            Start();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
        // Warning sign, in front of other windows. The game waits until it is closed.
        internal static void Tell(string text) => MessageBoxW(IntPtr.Zero, text, "RailLoader", 0x30 | 0x10000 | 0x40000);

        // Without RailLoader the game still runs, so the player is told, the reason goes to a file and the start goes on.
        private static void Crash(Exception e)
        {
            try { File.AppendAllText(Path.Combine(Home, "RailLoader.log"), "ERROR RailLoader did not start: " + e + Environment.NewLine); } catch { }
            if (started) try { Tell("RailLoader could not start, so the game runs without mods.\n\n" + e.Message + "\n\nThe details are in RailLoader\\RailLoader.log. After a game update, look for a newer RailLoader."); } catch { }
        }

        private static void Probing(string key, string value)
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            object context = typeof(AppDomain).GetMethod("GetFusionContext", Any).Invoke(AppDomain.CurrentDomain, null);
            typeof(AppDomainSetup).GetMethod("UpdateContextProperty", Any).Invoke(null, new[] { context, key, value });
        }

        // The game folder may hold another mod's 0Harmony.dll, and .NET looks there first; the file is unsigned, so any
        // version is accepted. Loading ours first settles it for the whole process: later requests for "0Harmony" of any
        // version get the loaded one. For that moment the probing is switched to RailLoader\lib only.
        private static void Isolate(string except)
        {
            string[] names = Directory.GetFiles(Lib, "*.dll").Select(Path.GetFileNameWithoutExtension).ToArray();
            Probing("PRIVATE_BINPATH", "RailLoader\\lib");
            Probing("BINPATH_PROBE_ONLY", "");
            try { foreach (string name in names) if (name != except) Assembly.Load(name); }
            finally { Probing("BINPATH_PROBE_ONLY", null); }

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
