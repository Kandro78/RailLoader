using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace RailLoader.SDK
{
    /// <summary>Finds the game's obfuscated classes by readable names ("Character", "Merchant", "Area"...).
    /// Most classes carry a stable type code that the save format depends on, so they are found by that code even
    /// if a game update renames them; the others are looked up by their class name in game 1.3.1.2.</summary>
    public static class GameTypes
    {
        internal sealed class Entry { public string Name, Code, Class; }

        private static Dictionary<string, Entry> table;
        private static Dictionary<string, Type> byCode;

        /// <summary>The game's assembly.</summary>
        public static Assembly Assembly => typeof(tb).Assembly;

        /// Replaced after a game update that changed the names.
        internal static Func<string, Type> ClassByName = name => Assembly.GetType(name, false);

        /// <summary>All readable names.</summary>
        public static IEnumerable<string> Names { get { Load(); return table.Keys; } }

        /// <summary>The game class with this readable name, or null.</summary>
        public static Type Find(string name)
        {
            Load();
            if (!table.TryGetValue(name, out Entry e)) return null;
            if (e.Code.Length > 0) return byCode.TryGetValue(e.Code, out Type t) ? t : null;
            return ClassByName(e.Class);
        }

        /// <summary>Like <see cref="Find"/>, but throws a message that names the missing class.</summary>
        public static Type Get(string name) => Find(name) ??
            throw new TypeLoadException("RailLoader knows no game class \"" + name + "\" in this version of Underrail (see GameTypes.Names)");

        /// Names whose class is not the one the SDK was compiled against: empty on the supported game version.
        internal static List<string> Mismatches()
        {
            Load();
            return table.Values.Where(e => e.Code.Length > 0 && Find(e.Name)?.FullName != e.Class).Select(e => e.Name).ToList();
        }

        private static void Load()
        {
            if (table != null) return;
            var t = new Dictionary<string, Entry>(StringComparer.Ordinal);
            using (var r = new StreamReader(typeof(GameTypes).Assembly.GetManifestResourceStream("GameTypes.txt")))
                for (string line; (line = r.ReadLine()) != null;)
                {
                    string[] c = line.Split('\t');
                    if (c.Length == 3 && line[0] != '#') t[c[0]] = new Entry { Name = c[0], Code = c[1], Class = c[2] };
                }
            Type[] types;
            try { types = Assembly.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
            byCode = new Dictionary<string, Type>();
            foreach (Type type in types)
                // Not CustomAttributeData: it reads all attributes, and the obfuscator left some broken ones.
                if (Attribute.IsDefined(type, typeof(eiz), false)) byCode[((eiz)type.GetCustomAttributes(typeof(eiz), false)[0]).a()] = type;
            table = t;
        }
    }
}
