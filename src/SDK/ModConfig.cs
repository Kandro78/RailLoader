using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RailLoader.SDK
{
    /// <summary>A mod's settings: stored in Mods\&lt;ModId&gt;\config.json, shown as controls in the Mods window.</summary>
    public sealed class ModConfig
    {
        private readonly string file;
        private readonly string modId;
        private readonly Dictionary<string, object> values = new Dictionary<string, object>();
        internal readonly List<Setting> Settings = new List<Setting>();

        internal ModConfig(string file, string modId)
        {
            this.file = file;
            this.modId = modId;
            if (!File.Exists(file)) return;
            try { values = Json.Read(file); }
            catch (Exception e)
            {
                // Keep the broken file for its owner: the next save would overwrite it.
                try { File.Copy(file, file + ".broken", true); } catch { }
                LogFile.Write("ERROR", modId, "config.json can't be read, using defaults (copy kept as config.json.broken): " + e.Message);
            }
        }

        /// <summary>A checkbox.</summary>
        public Setting<bool> Toggle(string key, string label, bool def, string tip = null) => Add(new Setting<bool>(this, key, label, def, tip));

        /// <summary>A slider over whole numbers. <paramref name="format"/> gives the text beside it, e.g. v => v + " %".</summary>
        public Setting<int> Slider(string key, string label, int def, int min, int max, int step = 1, string tip = null, Func<int, string> format = null)
        {
            if (min >= max || step < 1) throw new ArgumentException("slider \"" + key + "\": min must be below max and step at least 1");
            var s = new Setting<int>(this, key, label, def, tip) { Min = min, Max = max, Step = step, Format = format ?? (v => v.ToString()) };
            s.Fix = v => Math.Max(min, Math.Min(max, v));
            return Add(s);
        }

        /// <summary>A drop-down.</summary>
        public Setting<string> Choice(string key, string label, string def, string[] options, string tip = null)
        {
            if (!options.Contains(def)) throw new ArgumentException("choice \"" + key + "\": the default is not one of the options");
            var s = new Setting<string>(this, key, label, def, tip) { Options = options };
            s.Fix = v => options.Contains(v) ? v : def;
            return Add(s);
        }

        /// <summary>A text field.</summary>
        public Setting<string> Text(string key, string label, string def, string tip = null) =>
            Add(new Setting<string>(this, key, label, def, tip) { Fix = v => v ?? "" });

        private Setting<T> Add<T>(Setting<T> s)
        {
            if (Settings.Any(x => x.Key == s.Key)) throw new ArgumentException("setting \"" + s.Key + "\" is defined twice");
            Settings.Add(s);
            return s;
        }

        internal string SwitchKey(string id)
        {
            string key = "off:" + id;
            return values.Keys.FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase)) ?? key;
        }

        internal T Get<T>(string key, T def)
        {
            if (!values.TryGetValue(key, out object v) || v == null) return def;
            try { return (T)Convert.ChangeType(v, typeof(T), CultureInfo.InvariantCulture); }
            catch (Exception) { return def; } // a hand-edited value of the wrong kind
        }

        internal void Set(string key, object value)
        {
            values[key] = value;
            try { Json.Write(file, values); }
            catch (Exception e) { LogFile.Write("ERROR", modId, "Saving config.json failed: " + e.Message); }
        }
    }

    /// <summary>One setting of a mod.</summary>
    public abstract class Setting
    {
        public string Key { get; internal set; }
        public string Label { get; internal set; }
        public string Tip { get; internal set; }
        internal int Min, Max, Step;
        internal string[] Options;
        internal Func<int, string> Format;
        /// <summary>Whether the setting has the mod's default value.</summary>
        public abstract bool IsDefault { get; }
        /// <summary>Back to the mod's default value.</summary>
        public abstract void Reset();
    }

    /// <summary>One setting of a mod. Setting <see cref="Value"/> saves it at once.</summary>
    public sealed class Setting<T> : Setting
    {
        private readonly ModConfig config;
        internal Func<T, T> Fix = v => v;

        internal Setting(ModConfig config, string key, string label, T def, string tip)
        {
            this.config = config;
            Key = key; Label = label; Default = def; Tip = tip;
        }

        public T Default { get; }

        public T Value
        {
            get => Fix(config.Get(Key, Default));
            set
            {
                value = Fix(value);
                if (Equals(value, Value)) return;
                config.Set(Key, value);
                if (Changed != null)
                    foreach (Action<T> h in Changed.GetInvocationList()) Guard.Run(h, () => h(value));
            }
        }

        /// <summary>A setting reads like its value: if (NoCrime) ...</summary>
        public static implicit operator T(Setting<T> setting) => setting.Value;

        /// <summary>Raised after the value changed, e.g. in the Mods window.</summary>
        public event Action<T> Changed;

        public override bool IsDefault => Equals(Value, Default);
        public override void Reset() => Value = Default;
    }
}
