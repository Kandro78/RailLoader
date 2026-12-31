using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RailLoader.SDK;

namespace RailLoader
{
    // Mods\<ModId>\patches\*.json: new items, and changes to item, character and feat records in memory while the game loads them.
    // Later mods in load order win for the same value. The game's files are only ever read.
    internal static class JsonPatches
    {
        public sealed class Patch
        {
            public Mod Mod;
            public string File, Kind, Target;
            public string Base; // of a new item
            public Dictionary<string, object> Merchants; // of a new item: store -> how many
            public Dictionary<string, object> Values;
            public readonly List<string> Errors = new List<string>();
            public bool Verified, Created;
            public bool Active => Mod.State == ModState.Loaded;
            public string Status => Errors.Count > 0 ? Errors[0] : Verified ? string.Join(", ", (Base == null ? Values.Keys : new[] { "made from " + Base }.Concat(Values.Keys)).ToArray()) : "waiting for the game";
        }

        public static readonly List<Patch> All = new List<Patch>();
        private static ILookup<string, Patch> items, characters;
        private static readonly Dictionary<string, Patch> newItems = new Dictionary<string, Patch>();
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
            harmony.Patch(AccessTools.Method(typeof(ez2), "b", new[] { typeof(string), typeof(bool) }), new HarmonyMethod(typeof(JsonPatches), nameof(ItemLoading)), new HarmonyMethod(typeof(JsonPatches), nameof(ItemLoaded)));
            harmony.Patch(AccessTools.Method(typeof(hu), "a", new[] { typeof(string) }), postfix: new HarmonyMethod(typeof(JsonPatches), nameof(CharacterLoaded)));
            foreach (Patch p in All.Where(p => p.Kind == "newItems"))
                if (newItems.TryGetValue(Key(p.Target), out Patch other)) p.Errors.Add("the item already comes from " + other.Mod.Info.Name);
                else newItems[Key(p.Target)] = p;
            Item.Added = newItems.Values.Where(p => p.Active && p.Created).Select(p => p.Target);
            if (newItems.Values.Any(p => p.Merchants != null))
                harmony.Patch(AccessTools.Method(typeof(p9), "a", new[] { typeof(eg) }), postfix: new HarmonyMethod(typeof(JsonPatches), nameof(Delivered)));
            LogFile.Info(All.Count + " JSON patches read");
        }

        private static void Read(Mod mod, string file)
        {
            foreach (var kind in Json.Read(file))
            {
                if (kind.Key.StartsWith("$") || kind.Key.StartsWith("//")) continue; // "$schema", comments
                if (kind.Key != "items" && kind.Key != "newItems" && kind.Key != "characters" && kind.Key != "feats")
                    throw new FormatException("unknown section \"" + kind.Key + "\" (items, newItems, characters, feats)");
                var targets = kind.Value as Dictionary<string, object> ?? throw new FormatException("\"" + kind.Key + "\" must be an object { ... }");
                foreach (var target in targets)
                {
                    var p = new Patch
                    {
                        Mod = mod, File = Path.GetFileName(file), Kind = kind.Key, Target = target.Key,
                        Values = target.Value as Dictionary<string, object> ?? throw new FormatException("\"" + target.Key + "\" must be an object { ... }")
                    };
                    if (p.Kind == "newItems") ReadNew(p);
                    All.Add(p);
                }
            }
        }

        private static void ReadNew(Patch p)
        {
            string name = "\"" + p.Target + "\"";
            if (Key(p.Target) == "" || p.Target.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new FormatException(name + " can't be the name of an item");
            p.Values.TryGetValue("base", out object from);
            p.Base = from as string ?? throw new FormatException(name + " needs a \"base\", the item it is made from");
            if (p.Base.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new FormatException(name + ": there is no item \"" + p.Base + "\"");
            p.Values.Remove("base");
            if (p.Values.TryGetValue("merchants", out object m))
            {
                p.Merchants = new Dictionary<string, object>(m as Dictionary<string, object> ?? throw new FormatException(name + ": \"merchants\" must be an object { ... }"), StringComparer.OrdinalIgnoreCase);
                foreach (var store in p.Merchants)
                    if (store.Key.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new FormatException(name + ": there is no store \"" + store.Key + "\"");
                    else Number(store.Key, store.Value, 1);
                p.Values.Remove("merchants");
            }
            // The game stacks items with the same code, whatever else differs.
            if (!p.Values.ContainsKey("code") && !p.Values.ContainsKey("I:C")) p.Values["code"] = Key(p.Target);
        }

        // Once the main menu is up: load every patched record once, so a typo shows in the Mods window right away.
        public static void Verify()
        {
            foreach (Patch p in All.Where(p => p.Active))
            {
                try
                {
                    if (p.Kind == "items" && ez2.b(p.Target, false) == null) p.Errors.Add("there is no item \"" + p.Target + "\"");
                    else if (p.Kind == "newItems")
                    {
                        if (p.Errors.Count == 0) ez2.b(p.Target, false);
                        if (p.Merchants != null) p.Errors.AddRange(p.Merchants.Keys.Where(s => !File.Exists(d5x.f(s) + ".store")).Select(s => "there is no store \"" + s + "\""));
                    }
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
                if (p.Errors.Count == 0) LogFile.Write("INFO ", p.Mod.Info.Id, (p.Base == null ? "Patched " : "Added ") + p.Kind + " \"" + p.Target + "\": " + p.Status);
            }
        }

        private static void Apply(Patch p, Action<ICollection<string>> change)
        {
            if (!p.Active) return;
            var errors = new List<string>();
            try { change(errors); }
            catch (Exception e) { errors.Add((e is TargetInvocationException && e.InnerException != null ? e.InnerException : e).Message); }
            foreach (string error in errors.Where(x => !p.Errors.Contains(x)))
            {
                p.Errors.Add(error);
                if (p.Verified) LogFile.Write("ERROR", p.Mod.Info.Id, p.File + ", \"" + p.Target + "\": " + error);
            }
        }

        private static bool ItemLoading(string __0, ref bk3 __result)
        {
            if (__0 == null || !newItems.TryGetValue(Key(__0), out Patch p) || !p.Active) return true;
            bk3 item = null;
            Apply(p, errors =>
            {
                if (File.Exists(d5x.a() + "\\" + p.Target + ".item")) throw new Exception("the game already has an item with this name");
                if (newItems.TryGetValue(Key(p.Base), out Patch parent) && parent.Active && !File.Exists(d5x.a() + "\\" + p.Base + ".item")) throw new Exception("\"base\" must be an item of the game");
                bk3 from = ez2.b(p.Base, false) ?? throw new Exception("there is no item \"" + p.Base + "\"");
                item = (bk3)SavedValues.Change(from, p.Values, errors);
            });
            p.Created = item != null;
            __result = item;
            return item == null && File.Exists(d5x.a() + "\\" + p.Target + ".item"); // the game's own one stays
        }

        // What a merchant gets when their window opens. The game remembers each delivery by name until the next restock.
        private static void Delivered(eg __0, iv __result)
        {
            if (__result == null || !(__0 is dvp merchant) || merchant.g() == null) return;
            foreach (Patch p in newItems.Values)
            {
                if (!p.Active || !p.Created || p.Merchants == null || !p.Merchants.TryGetValue(merchant.g(), out object count)) continue;
                string delivery = "railloader:" + Key(p.Target);
                bool known = __0.ap8().Contains(delivery);
                if (known && !__result.a && !__result.b) continue; // a: restock, b: another delivery clears the shelves
                Apply(p, errors =>
                {
                    bk3 kind = ez2.b(p.Target);
                    if (kind == null) return; // the reason is listed already
                    int left = (int)count;
                    // A restock leaves the best quality levels on the shelves (dvp.a), so those are only filled up.
                    if (kind.bc() >= cr1.e) left -= merchant.ap7().z2().Where(i => i?.Definition?.a5() == kind.a5()).Sum(i => i.Stacks);
                    while (left > 0) // the game would put two pistols into one slot
                    {
                        coh item = ez2.a(p.Target);
                        item.Stacks = Math.Min(left, Math.Max(1, item.Definition.be()));
                        left -= item.Stacks;
                        __result.c.Add(item);
                    }
                    if (!known || __result.a) __result.d.Add(delivery);
                });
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
                    if (p.Errors.Count != 0) continue;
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
            foreach (Patch p in list.Where(p => p.Active))
                foreach (var v in p.Values)
                    if (featFlags.TryGetValue(v.Key, out string x) && x == property) __result = (bool)v.Value;
        }

        private static bool IsRequirement(string key) => key.Equals("Level", StringComparison.OrdinalIgnoreCase) || key.Equals("AnyPsi", StringComparison.OrdinalIgnoreCase)
            || AbilityTypes.Keys.Any(a => a.ToString().Equals(key, StringComparison.OrdinalIgnoreCase))
            || SkillTypes.Keys.Any(s => s.ToString().Equals(key, StringComparison.OrdinalIgnoreCase));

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
            foreach (Patch p in list.Where(p => p.Active))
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
