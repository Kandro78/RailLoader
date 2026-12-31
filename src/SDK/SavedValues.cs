using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

namespace RailLoader.SDK
{
    // Reads and changes any value of a game record through its own save format: GetObjectData lists every value under a
    // fixed key ("I:W"), the (SerializationInfo, StreamingContext) constructor builds the record from such a list. The
    // keys never change between game versions. Nested records: "KEY/KEY", list entries are flattened as "KEY:n".
    internal static class SavedValues
    {
        private static readonly StreamingContext Context = new StreamingContext(StreamingContextStates.All);

        /// Readable names for the common keys.
        public static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "name", "I:N" }, { "description", "I:D" }, { "code", "I:C" }, { "icon", "I:VM" }, { "weight", "I:W" }, { "value", "I:CV" }, { "stackLimit", "I:MS" },
            { "level", "I:L" }, { "indestructible", "I:I" }, { "maxBattery", "I:MB" },
            { "actionPoints", "WI:AP" }, { "range", "WI:MR" }, { "optimalRange", "WI:OR" }, { "critChance", "WI:CSC" }, { "critDamage", "WI:CDB" },
            { "precision", "WI:PB" }, { "magazine", "WI:M" }, { "strengthRequired", "WI:MS" }, { "energyPerShot", "WI:AU" }, { "burstShots", "WI:EB" },
            { "armorPenalty", "AI1:E" },
        };

        private static string Friendly(string key) => Names.FirstOrDefault(n => n.Value == key).Key ?? key;

        private static List<SerializationEntry> Entries(object o)
        {
            var info = new SerializationInfo(o.GetType(), new FormatterConverter());
            ((ISerializable)o).GetObjectData(info, Context);
            var list = new List<SerializationEntry>();
            foreach (SerializationEntry e in info) list.Add(e);
            return list;
        }

        private static ConstructorInfo LoadConstructor(Type t) => t.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(SerializationInfo), typeof(StreamingContext) }, null);

        private static readonly ConstructorInfo dataVersion = AccessTools.Constructor(typeof(ca0), new[] { typeof(long) });

        private static object Build(object original, IDictionary<string, object> changes)
        {
            var info = new SerializationInfo(original.GetType(), new FormatterConverter());
            foreach (SerializationEntry e in Entries(original))
                if (changes.TryGetValue(e.Name, out object v)) info.AddValue(e.Name, v, v?.GetType() ?? e.ObjectType);
                else info.AddValue(e.Name, e.Value, e.ObjectType);
            // The constructors read the key format of the data version in this thread-static; without it, the oldest one.
            ca0 saved = ca0.a;
            ca0.a = (ca0)dataVersion.Invoke(new object[] { eh9.c });
            try { return LoadConstructor(original.GetType()).Invoke(new object[] { info, Context }); }
            finally { ca0.a = saved; }
        }

        private static bool IsPlain(object v) => v == null || v is string || v.GetType().IsPrimitive || v.GetType().IsEnum;

        public static Dictionary<string, object> All(object o)
        {
            var result = new Dictionary<string, object>();
            Collect(result, o, "", 0);
            return result;
        }

        private static void Collect(Dictionary<string, object> result, object o, string path, int depth)
        {
            foreach (SerializationEntry e in Entries(o))
            {
                if (IsPlain(e.Value)) result[path + (depth == 0 ? Friendly(e.Name) : e.Name)] = e.Value;
                else if (depth < 2 && e.Value is ISerializable && !(e.Value is bk3) && !(e.Value is coh) && LoadConstructor(e.Value.GetType()) != null)
                    Collect(result, e.Value, path + e.Name + "/", depth + 1);
            }
        }

        /// A new record with the given values changed; errors names every key that could not be used.
        public static object Change(object o, IDictionary<string, object> values, ICollection<string> errors)
        {
            List<SerializationEntry> entries = Entries(o);
            var changes = new Dictionary<string, object>();
            foreach (var group in values.GroupBy(v => v.Key.Split('/')[0]))
            {
                string key = Names.TryGetValue(group.Key, out string k) ? k : group.Key;
                int at = entries.FindIndex(e => e.Name == key);
                if (at < 0) { errors.Add("\"" + group.Key + "\" is no value of this kind of record (" + o.GetType().Name + ")"); continue; }
                var nested = group.Where(v => v.Key.Contains("/")).ToDictionary(v => v.Key.Substring(v.Key.IndexOf('/') + 1), v => v.Value);
                if (nested.Count > 0)
                {
                    if (entries[at].Value is ISerializable inner && LoadConstructor(inner.GetType()) != null) changes[key] = Change(inner, nested, errors);
                    else errors.Add("\"" + group.Key + "\" holds no further values");
                    continue;
                }
                try { changes[key] = Convert(group.First().Value, entries[at]); }
                catch (Exception e) { errors.Add("\"" + group.Key + "\": " + e.Message); }
            }
            return changes.Count == 0 ? o : Build(o, changes);
        }

        // A JSON value in the type the record stores.
        private static object Convert(object json, SerializationEntry entry)
        {
            object now = entry.Value;
            if (now != null && !IsPlain(now)) throw new FormatException("holds further values, use \"" + entry.Name + "/...\"");
            Type t = now?.GetType() ?? Nullable.GetUnderlyingType(entry.ObjectType) ?? entry.ObjectType;
            if (t == typeof(string)) return json as string ?? throw new FormatException("needs a text");
            if (t == typeof(bool)) return json is bool ? json : throw new FormatException("needs true or false");
            if (t.IsEnum)
            {
                if (json is string s && Enum.GetNames(t).FirstOrDefault(n => n.Equals(s, StringComparison.OrdinalIgnoreCase)) is string name) return Enum.Parse(t, name);
                throw new FormatException("needs one of " + string.Join(", ", Enum.GetNames(t)));
            }
            if (json is string || json is bool || !(json is IConvertible)) throw new FormatException("needs a number");
            double d = System.Convert.ToDouble(json, CultureInfo.InvariantCulture);
            if (entry.Name == "I:W" && d < 0 || (entry.Name == "I:MS" || entry.Name == "WI:M") && d < 1) throw new FormatException(d + " is too low");
            if (t == typeof(object)) return d; // an empty optional number
            object v = System.Convert.ChangeType(d, t, CultureInfo.InvariantCulture);
            if (t != typeof(float) && System.Convert.ToDouble(v) != d) throw new FormatException("needs a whole number");
            return v;
        }
    }
}
