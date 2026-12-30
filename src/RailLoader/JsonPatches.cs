using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RailLoader.SDK;

namespace RailLoader
{
    // Mods\<ModId>\patches\*.json: changes to item, character and feat records in memory while the game loads them.
    // Later mods in load order win for the same value. The game's files are only ever read.
    internal static class JsonPatches
    {
        public sealed class Patch
        {
            public Mod Mod;
            public string File, Kind, Target;
            public Dictionary<string, object> Values;
            public readonly List<string> Errors = new List<string>();
            public bool Verified;
            public string Status => Errors.Count > 0 ? Errors[0] : Verified ? string.Join(", ", Values.Keys) : "waiting for the game";
        }

        public static readonly List<Patch> All = new List<Patch>();
        private static ILookup<string, Patch> items, characters;
        private static Dictionary<Type, List<Patch>> feats = new Dictionary<Type, List<Patch>>();

        private static string Key(string path) => path.Replace('/', '\\').Trim('\\').ToLowerInvariant();

        public static void Install(Harmony harmony, List<Mod> mods)
        {
            foreach (Mod mod in mods.Where(m => m.State == ModState.Loaded))
            {
                string dir = Path.Combine(mod.Info.Folder, "patches");
                if (!Directory.Exists(dir)) continue;
                foreach (string file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try { Read(mod, file); }
                    catch (Exception e) { Loader.Problem(mod.Info.Name + ", " + Path.GetFileName(file) + ": " + e.Message); }
                }
            }
            if (All.Count == 0) return;
            items = All.Where(p => p.Kind == "items").ToLookup(p => Key(p.Target));
            characters = All.Where(p => p.Kind == "characters").ToLookup(p => Key(p.Target));
            // The game's only loaders for .item and .char files.
            harmony.Patch(AccessTools.Method(typeof(ez2), "b", new[] { typeof(string), typeof(bool) }), postfix: new HarmonyMethod(typeof(JsonPatches), nameof(ItemLoaded)));
            harmony.Patch(AccessTools.Method(typeof(hu), "a", new[] { typeof(string) }), postfix: new HarmonyMethod(typeof(JsonPatches), nameof(CharacterLoaded)));
            LogFile.Info(All.Count + " JSON patches read");
        }

        private static void Read(Mod mod, string file)
        {
            foreach (var kind in Json.Read(file))
            {
                if (kind.Key.StartsWith("$") || kind.Key.StartsWith("//")) continue; // "$schema", comments
                if (kind.Key != "items" && kind.Key != "characters" && kind.Key != "feats")
                    throw new FormatException("unknown section \"" + kind.Key + "\" (items, characters, feats)");
                var targets = kind.Value as Dictionary<string, object> ?? throw new FormatException("\"" + kind.Key + "\" must be an object { ... }");
                foreach (var target in targets)
                    All.Add(new Patch
                    {
                        Mod = mod, File = Path.GetFileName(file), Kind = kind.Key, Target = target.Key,
                        Values = target.Value as Dictionary<string, object> ?? throw new FormatException("\"" + target.Key + "\" must be an object { ... }")
                    });
            }
        }

        // Once the main menu is up: load every patched record once, so a typo shows in the Mods window right away.
        public static void Verify()
        {
            foreach (Patch p in All)
            {
                try
                {
                    if (p.Kind == "items" && ez2.b(p.Target, false) == null) p.Errors.Add("there is no item \"" + p.Target + "\"");
                    else if (p.Kind == "characters")
                    {
                        if (!File.Exists(d5x.b(p.Target) + ".char")) p.Errors.Add("there is no character \"" + p.Target + "\"");
                        else hu.a(p.Target);
                    }
                    else if (p.Kind == "feats") PatchFeat(p);
                }
                catch (Exception e) { p.Errors.Add(e.Message); }
                p.Verified = true;
                foreach (string error in p.Errors) LogFile.Write("ERROR", p.Mod.Info.Id, p.File + ", " + p.Kind + " \"" + p.Target + "\": " + error);
                if (p.Errors.Count == 0) LogFile.Write("INFO ", p.Mod.Info.Id, "Patched " + p.Kind + " \"" + p.Target + "\": " + p.Status);
            }
        }

        private static void Apply(Patch p, Action<ICollection<string>> change)
        {
            var errors = new List<string>();
            try { change(errors); }
            catch (Exception e) { errors.Add((e is TargetInvocationException && e.InnerException != null ? e.InnerException : e).Message); }
            foreach (string error in errors.Where(x => !p.Errors.Contains(x)))
            {
                p.Errors.Add(error);
                if (p.Verified) LogFile.Write("ERROR", p.Mod.Info.Id, p.File + ", \"" + p.Target + "\": " + error);
            }
        }

        private static void ItemLoaded(string __0, ref bk3 __result)
        {
            if (__result == null || __0 == null) return;
            bk3 item = __result;
            foreach (Patch p in items[Key(__0)]) Apply(p, errors => item = (bk3)SavedValues.Change(item, p.Values, errors));
            __result = item;
        }

        private static void CharacterLoaded(string __0, esl __result)
        {
            if (__result == null || __0 == null) return;
            foreach (Patch p in characters[Key(__0)]) Apply(p, errors => PatchCharacter(__result.d().aa(), p.Values, errors));
        }

        private static int Number(string key, object v, int min)
        {
            if (!(v is int n)) throw new FormatException("\"" + key + "\" needs a whole number");
            return n >= min ? n : throw new FormatException("\"" + key + "\" must be at least " + min);
        }

        private static void PatchCharacter(efk c, Dictionary<string, object> values, ICollection<string> errors)
        {
            foreach (var v in values)
            {
                if (v.Key == "name") c.Name = v.Value as string ?? throw new FormatException("\"name\" needs a text");
                else if (v.Key == "level") c.Level = Number("level", v.Value, 1);
                else if (Enum.TryParse(v.Key, true, out BaseAbility a)) ((TimelapseVertigo.Rules.Characters.Stat<int>)c.BaseAbilities.a(e5j.a(a.ToString()))).a(Number(v.Key, v.Value, 1));
                else if (Enum.TryParse(v.Key, true, out Skill s)) ((TimelapseVertigo.Rules.Characters.Stat<int>)(object)c.Skills.a(e5j.a(s.ToString()))).a(Number(v.Key, v.Value, 0));
                else errors.Add("\"" + v.Key + "\" is no value of a character (name, level, an attribute or a skill)");
            }
            c.bl();
        }

        // ---- feats: classes without a file; their properties and requirements are answered by code ----

        private static readonly Dictionary<string, string> featFlags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        { { "purchasable", "Purchasable" }, { "enabled", "Enabled" }, { "visible", "Visible" }, { "veteran", "Veteran" }, { "availableToMutant", "IsAvailableToMutant" } };

        private static void PatchFeat(Patch p)
        {
            ai8 feat = Feats.Get(p.Target);
            var harmony = new Harmony("railloader");
            foreach (var v in p.Values)
            {
                if (featFlags.TryGetValue(v.Key, out string property))
                {
                    if (!(v.Value is bool)) { p.Errors.Add("\"" + v.Key + "\" needs true or false"); continue; }
                    MethodInfo getter = AccessTools.DeclaredPropertyGetter(Declaring(feat.GetType(), t => AccessTools.DeclaredPropertyGetter(t, property) != null), property);
                    getters[getter] = property;
                    PatchOnce(harmony, getter, nameof(FeatFlag));
                }
                else if (v.Key.Equals("requirements", StringComparison.OrdinalIgnoreCase))
                {
                    var wanted = v.Value as Dictionary<string, object> ?? throw new FormatException("\"requirements\" must be an object { ... }");
                    foreach (var r in wanted) { Number(r.Key, r.Value, 0); if (!IsRequirement(r.Key)) p.Errors.Add("\"" + r.Key + "\" is no requirement (Level, AnyPsi, an attribute or a skill)"); }
                    PatchOnce(harmony, AccessTools.DeclaredMethod(Declaring(feat.GetType(), t => AccessTools.DeclaredMethod(t, "j0") != null), "j0"), nameof(FeatRequirements));
                }
                else p.Errors.Add("\"" + v.Key + "\" is no value of a feat (" + string.Join(", ", featFlags.Keys) + ", requirements)");
            }
            if (p.Errors.Count > 0) return;
            if (!feats.TryGetValue(feat.GetType(), out List<Patch> list)) feats[feat.GetType()] = list = new List<Patch>();
            list.Add(p);
        }

        private static Type Declaring(Type t, Func<Type, bool> has) { while (!has(t)) t = t.BaseType; return t; }

        private static readonly HashSet<MethodBase> patched = new HashSet<MethodBase>();
        private static void PatchOnce(Harmony harmony, MethodBase target, string postfix)
        {
            if (patched.Add(target)) harmony.Patch(target, postfix: new HarmonyMethod(typeof(JsonPatches), postfix));
        }

        // The getters' own names are obfuscated.
        private static readonly Dictionary<MethodBase, string> getters = new Dictionary<MethodBase, string>();

        private static void FeatFlag(ai8 __instance, MethodBase __originalMethod, ref bool __result)
        {
            if (!feats.TryGetValue(__instance.GetType(), out List<Patch> list)) return;
            string property = getters[__originalMethod];
            foreach (Patch p in list)
                foreach (var v in p.Values)
                    if (featFlags.TryGetValue(v.Key, out string x) && x == property) __result = (bool)v.Value;
        }

        private static bool IsRequirement(string key) => key.Equals("Level", StringComparison.OrdinalIgnoreCase) || key.Equals("AnyPsi", StringComparison.OrdinalIgnoreCase)
            || Enum.TryParse(key, true, out BaseAbility _) || Enum.TryParse(key, true, out Skill _);

        private static readonly Dictionary<BaseAbility, Type> AbilityTypes = new Dictionary<BaseAbility, Type>
        {
            { BaseAbility.Strength, typeof(d3m) }, { BaseAbility.Dexterity, typeof(cwu) }, { BaseAbility.Agility, typeof(dqg) }, { BaseAbility.Constitution, typeof(axa) },
            { BaseAbility.Perception, typeof(eav) }, { BaseAbility.Will, typeof(axr) }, { BaseAbility.Intelligence, typeof(av8) }
        };

        // Each skill class names itself in an a1 attribute ("Heavy Guns"; e5j.a puts the spaces in).
        private static readonly Dictionary<Skill, Type> SkillTypes = Enum.GetValues(typeof(Skill)).Cast<Skill>().ToDictionary(s => s, s =>
            typeof(csn).Assembly.GetTypes().First(t => t.GetCustomAttributes(typeof(a1), false).OfType<a1>().Any(x => x.Name == e5j.a(s.ToString()))));

        // A named requirement is replaced, or added if the feat doesn't have it; 0 removes it. The others stay.
        private static void FeatRequirements(ai8 __instance, ref List<brl> __result)
        {
            if (!feats.TryGetValue(__instance.GetType(), out List<Patch> list)) return;
            var result = new List<brl>(__result ?? new List<brl>());
            foreach (Patch p in list)
            {
                object o = p.Values.FirstOrDefault(v => v.Key.Equals("requirements", StringComparison.OrdinalIgnoreCase)).Value;
                if (!(o is Dictionary<string, object> wanted)) continue;
                foreach (var r in wanted)
                {
                    int n = (int)r.Value;
                    Predicate<brl> same;
                    brl replacement;
                    if (r.Key.Equals("Level", StringComparison.OrdinalIgnoreCase)) { same = x => x is azy; replacement = new azy(n); }
                    else if (r.Key.Equals("AnyPsi", StringComparison.OrdinalIgnoreCase)) { same = x => x is db7; replacement = new db7(n); }
                    else if (Enum.TryParse(r.Key, true, out BaseAbility a)) { Type t = AbilityTypes[a]; same = x => x is awr q && q.b() == t; replacement = new awr(t, n); }
                    else { Enum.TryParse(r.Key, true, out Skill s); Type t = SkillTypes[s]; same = x => x is bap q && q.a().Contains(t); replacement = new bap(n, t); }
                    int at = result.FindIndex(same);
                    result.RemoveAll(same);
                    if (n > 0) result.Insert(at < 0 ? result.Count : at, replacement);
                }
            }
            __result = result;
        }
    }
}
