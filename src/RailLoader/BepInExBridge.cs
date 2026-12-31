using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using BepInEx.NET.Common;
using HarmonyLib;
using RailLoader.SDK;

namespace RailLoader
{
    // Runs BepInEx\plugins\*.dll through BepInEx's own chainloader (6.0.0-pre.2, .NET Framework), in this process and
    // with the one HarmonyX RailLoader has loaded.
    internal static class BepInExBridge
    {
        public sealed class Plugin { public string Id, Name, Version, File, Error, TypeName; public bool Loaded, Off; }
        public static readonly List<Plugin> Plugins = new List<Plugin>();

        // For Loader.IsOff: a plugin may have the id of a mod.
        public static string PluginKey(string id) => "BepInEx/" + id;

        private static readonly ConditionalWeakTable<Delegate, Plugin> owners = new ConditionalWeakTable<Delegate, Plugin>();

        // A DLL can contain several plugins. Prefer the actual registration, then the declaring plugin type.
        public static void Fault(MethodBase method, string where, Exception e, Delegate handler = null)
        {
            Assembly assembly = method.Module.Assembly;
            Plugin p = null;
            if (handler != null) owners.TryGetValue(handler, out p);
            if (p == null && !assembly.IsDynamic)
            {
                var candidates = Plugins.Where(x => x.Loaded && x.File.Equals(assembly.Location, StringComparison.OrdinalIgnoreCase)).ToList();
                if (candidates.Count == 1) p = candidates[0];
                for (Type t = method.DeclaringType; t != null && p == null; t = t.DeclaringType)
                    p = candidates.FirstOrDefault(x => x.TypeName == t.FullName);
            }
            if (p != null) p.Error = p.Error ?? where + ": " + e.Message;
            else Loader.Problem(assembly.GetName().Name + ": " + where + ": " + e.Message);
            LogFile.Write("ERROR", p?.Id ?? assembly.GetName().Name, where + ": " + e);
        }

        public static void Load()
        {
            string dir = Path.Combine(Boot.GameDir, "BepInEx", "plugins");
            if (!Directory.Exists(dir) || Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories).Length == 0) return;
            Paths.SetExecutablePath(Path.Combine(Boot.GameDir, "underrail.exe"));
            // Where the plugin scan finds the game and XNA.
            TypeLoader.SearchDirectories.Add(Boot.GameDir);
            foreach (Type t in new[] { typeof(Microsoft.Xna.Framework.Vector2), typeof(Microsoft.Xna.Framework.Game), typeof(Microsoft.Xna.Framework.Graphics.Texture2D) })
                TypeLoader.SearchDirectories.Add(Path.GetDirectoryName(t.Assembly.Location));
            Logger.Listeners.Add(new ErrorListener());
            var chain = new Chain();
            chain.Initialize();
            chain.Execute();
            foreach (string error in chain.DependencyErrors) Loader.Problem("BepInEx: " + error);
        }

        // Notes what the scan found and what each plugin's Load did, for the Mods window.
        private sealed class Chain : NetChainloader
        {
            // BepInEx's own version would open a console window next to the game (on by default); the log file is enough.
            protected override void InitializeLoggers()
            {
                Logger.Listeners.Add(new DiskLogListener("LogOutput.log", LogLevel.Fatal | LogLevel.Error | LogLevel.Warning | LogLevel.Message | LogLevel.Info));
                Logger.Sources.Add(new HarmonyLogSource());
            }

            protected override IList<PluginInfo> DiscoverPlugins()
            {
                IList<PluginInfo> found = base.DiscoverPlugins();
                var use = new List<PluginInfo>();
                foreach (PluginInfo p in found)
                {
                    bool off = Loader.IsOff(PluginKey(p.Metadata.GUID));
                    string error = off ? null : "not started (see BepInEx\\LogOutput.log)";
                    try
                    {
                        if (!off && Boot.Repaired != null) AccessTools.PropertySetter(typeof(PluginInfo), nameof(PluginInfo.Location)).Invoke(p, new object[] { Repair.ModFile(p.Location, p.Metadata.GUID) });
                        if (!off) use.Add(p);
                    }
                    catch (Exception e) { error = e.Message; LogFile.Write("ERROR", p.Metadata.GUID, "Not loaded: " + error); }
                    BepInExBridge.Plugins.Add(new Plugin { Off = off, TypeName = p.TypeName, Id = p.Metadata.GUID, Name = p.Metadata.Name, Version = p.Metadata.Version.ToString(), File = p.Location, Error = error });
                }
                return use;
            }

            public override BasePlugin LoadPlugin(PluginInfo info, System.Reflection.Assembly assembly)
            {
                Plugin p = BepInExBridge.Plugins.First(x => x.Id == info.Metadata.GUID && x.File == info.Location);
                var before = GameEvents.Handlers().ToArray();
                bool Added(Delegate h) => !before.Any(old => ReferenceEquals(old, h));
                try
                {
                    try { Loader.CheckControls(assembly); } catch (Exception e) { throw new Exception("made for another game version: " + e.Message, e); }
                    BasePlugin plugin = base.LoadPlugin(info, assembly);
                    foreach (Delegate h in GameEvents.Handlers().Where(Added)) owners.GetValue(h, _ => p);
                    p.Loaded = true;
                    p.Error = null;
                    LogFile.Write("INFO ", p.Id, "Loaded BepInEx plugin " + p.Name + " " + p.Version);
                    return plugin;
                }
                catch (Exception e)
                {
                    GameEvents.RemoveHandlers(Added);
                    Exception cause = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                    p.Error = "starting: " + cause.Message;
                    LogFile.Write("ERROR", p.Id, "BepInEx plugin failed: " + cause);
                    new Harmony("BepInEx.Plugin." + p.Id).UnpatchSelf(); // hooks it had already set
                    throw;
                }
            }
        }

        // BepInEx errors also go to RailLoader.log.
        private sealed class ErrorListener : ILogListener
        {
            public LogLevel LogLevelFilter => LogLevel.Fatal | LogLevel.Error;
            public void LogEvent(object sender, LogEventArgs e) => LogFile.Write("ERROR", "BepInEx: " + e.Source.SourceName, Convert.ToString(e.Data));
            public void Dispose() { }
        }
    }
}
