using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RailLoader.SDK;

namespace RailLoader
{
    internal enum ModState { Loaded, Disabled, Failed, Off }

    // One folder under Mods\.
    internal sealed class Mod
    {
        public ModInfo Info;
        public string[] AssemblyFiles = new string[0];
        public readonly List<RailMod> Instances = new List<RailMod>();
        private readonly List<Mod> dependencies = new List<Mod>();
        public ModConfig Config;
        public Hooks Hooks;
        public ModState State = ModState.Loaded;
        public string Error;
        public ModWindow Window => Instances.Select(m => m.Window).FirstOrDefault(w => w != null);
        public IEnumerable<Hooks> OffFeatures => Hooks == null ? Enumerable.Empty<Hooks>() : Hooks.Features.Where(f => f.Error != null);

        // Also true for further DLLs the mod's own one uses: they lie in the same folder.
        public bool Owns(Assembly a) => !a.IsDynamic && a.Location.StartsWith(Info.Folder + "\\", StringComparison.OrdinalIgnoreCase);

        public static Mod Read(string folder)
        {
            string id = Path.GetFileName(folder);
            var mod = new Mod { Info = new ModInfo { Id = id, Name = id, Version = "", Author = "", Description = "", Folder = folder, Dependencies = new Dictionary<string, string>() } };
            try
            {
                Dictionary<string, object> json = Json.Read(Path.Combine(folder, "mod.json"));
                ModInfo i = mod.Info;
                i.Id = Json.Text(json, "id", id).Trim();
                if (i.Id.Length == 0) throw new FormatException("\"id\" is empty");
                i.Name = Json.Text(json, "name", i.Id);
                i.Version = Json.Text(json, "version");
                i.Author = Json.Text(json, "author");
                i.Description = Json.Text(json, "description");
                i.Dependencies = Json.Object(json, "dependencies").ToDictionary(d => d.Key, d => Convert.ToString(d.Value), StringComparer.OrdinalIgnoreCase);
                string dll = Json.Text(json, "assembly");
                if (dll.Length > 0)
                {
                    string file = Path.GetFullPath(Path.Combine(folder, dll));
                    if (!file.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) throw new FormatException("\"assembly\" must be inside the mod's folder");
                    if (!File.Exists(file)) throw new FileNotFoundException("the file named in \"assembly\" is missing: " + dll);
                    mod.AssemblyFiles = new[] { file };
                }
            }
            catch (Exception e) { if (!Loader.IsOff(mod.Info.Id)) mod.Fail("mod.json: " + e.Message); }
            if (Loader.IsOff(mod.Info.Id)) mod.State = ModState.Off;
            return mod;
        }

        public void Fail(string error)
        {
            State = ModState.Failed;
            Error = error;
            LogFile.Write("ERROR", Info.Id, "Not loaded: " + error);
        }

        public const string LoaderId = "railloader"; // as a dependency: the oldest RailLoader that will do

        // Dependencies first, otherwise by id. A missing, too old, failed, switched off or circular dependency fails the mod.
        public static List<Mod> Order(List<Mod> mods)
        {
            var byId = new Dictionary<string, Mod>(StringComparer.OrdinalIgnoreCase);
            foreach (Mod m in mods.OrderBy(m => m.Info.Id, StringComparer.OrdinalIgnoreCase))
                if (m.Info.Id.Equals(LoaderId, StringComparison.OrdinalIgnoreCase)) m.Fail("the id \"" + LoaderId + "\" belongs to RailLoader itself");
                else if (byId.TryGetValue(m.Info.Id, out Mod first)) m.Fail("the id \"" + m.Info.Id + "\" is already used by the folder " + Path.GetFileName(first.Info.Folder));
                else byId[m.Info.Id] = m;
            var ordered = new List<Mod>();
            var open = new HashSet<Mod>();
            void Visit(Mod m)
            {
                if (ordered.Contains(m)) return;
                open.Add(m);
                m.dependencies.Clear();
                foreach (var d in m.Info.Dependencies)
                {
                    Version minimum = Version(d.Value);
                    if (minimum == null)
                    {
                        if (m.State == ModState.Loaded) m.Fail("invalid minimum version \"" + d.Value + "\" for \"" + d.Key + "\"");
                        continue;
                    }
                    if (d.Key.Equals(LoaderId, StringComparison.OrdinalIgnoreCase))
                    {
                        if (m.State == ModState.Loaded && Version(Loader.Version) < minimum) m.Fail("needs RailLoader " + d.Value + " or newer, installed is " + Loader.Version);
                        continue;
                    }
                    if (!byId.TryGetValue(d.Key, out Mod other)) { if (m.State == ModState.Loaded) m.Fail("needs the mod \"" + d.Key + "\", which is not installed"); continue; }
                    if (open.Contains(other)) { if (m.State == ModState.Loaded) m.Fail("circular dependency with \"" + d.Key + "\""); continue; }
                    Visit(other);
                    m.dependencies.Add(other);
                    if (m.State != ModState.Loaded) continue;
                    if (other.State == ModState.Off) m.Fail("needs the mod \"" + d.Key + "\", which is switched off");
                    else if (other.State == ModState.Failed) m.Fail("needs the mod \"" + d.Key + "\", which did not load");
                    else if ((Version(other.Info.Version) ?? new Version(0, 0, 0, 0)) < minimum) m.Fail("needs \"" + d.Key + "\" " + d.Value + " or newer, installed is " + other.Info.Version);
                }
                open.Remove(m);
                ordered.Add(m);
            }
            foreach (Mod m in mods.OrderBy(m => m.Info.Id, StringComparer.OrdinalIgnoreCase)) Visit(m);
            return ordered;
        }

        private static Version Version(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new Version(0, 0, 0, 0);
            string value = text.Trim();
            if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase)) value = value.Substring(1).TrimStart();
            string digits = value.Split('-', '+')[0];
            if (!digits.Contains(".")) digits += ".0";
            if (!System.Version.TryParse(digits, out Version v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); // 1.2 equals 1.2.0
        }

        // Every other mod's dependencies stay as they are: only this mod's code stops running.
        public void Load()
        {
            Mod broken = dependencies.FirstOrDefault(m => m.State != ModState.Loaded);
            if (broken != null) { Fail("needs the mod \"" + broken.Info.Id + "\", which did not load"); return; }
            Config = new ModConfig(Path.Combine(Info.Folder, "config.json"), Info.Id);
            Hooks = new Hooks(Info.Id);
            try
            {
                foreach (string file in AssemblyFiles)
                {
                    Assembly a = Assembly.LoadFrom(Repair.ModFile(file, Info.Id));
                    // .NET hands out the DLL it already has when another one has the same assembly name.
                    if (!Owns(a)) throw new Exception("the assembly name \"" + a.GetName().Name + "\" is already used by " + a.Location);
                    Type[] types;
                    try { types = a.GetTypes(); }
                    catch (ReflectionTypeLoadException e) { throw new Exception(e.LoaderExceptions.FirstOrDefault()?.Message ?? e.Message, e); }
                    try { Loader.CheckControls(a); } catch (Exception e) { throw new Exception("made for another game version: " + e.Message, e); }
                    List<Type> found = types.Where(t => !t.IsAbstract && typeof(RailMod).IsAssignableFrom(t)).ToList();
                    if (found.Count == 0) throw new Exception(Path.GetFileName(file) + " has no class derived from RailMod");
                    foreach (Type t in found)
                    {
                        var mod = (RailMod)Activator.CreateInstance(t, true);
                        mod.Info = Info;
                        mod.Log = new ModLog(Info.Id);
                        mod.Config = Config;
                        mod.Hooks = Hooks;
                        Instances.Add(mod);
                    }
                }
                foreach (RailMod m in Instances)
                {
                    m.Load();
                    if (State != ModState.Loaded) return; // a handler it raised itself threw
                }
                LogFile.Write("INFO ", Info.Id, "Loaded " + Info.Name + " " + Info.Version);
            }
            catch (Exception e)
            {
                if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                Disable("starting: " + e.Message, e);
            }
        }

        // Stops the mod's code for the rest of the session. Its hooks go at the next frame: this may run inside one of them.
        public void Disable(string reason, Exception e)
        {
            if (State != ModState.Loaded) return;
            State = ModState.Disabled;
            Error = reason;
            LogFile.Write("ERROR", Info.Id, "Disabled for this session. " + reason + (e == null ? "" : Environment.NewLine + e));
            GameEvents.RemoveHandlers(h => Owns(h.Method.Module.Assembly));
            Loader.NextTick.Enqueue(Hooks.Remove);
        }
    }
}
