using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RailLoader.SDK;

namespace RailLoader
{
    // In a repaired session: names given as text (AccessTools.Method(type, "c"), [HarmonyPatch]) are names of the build the
    // mod was made for. The installed build has other members under the same names, so these lookups go through the map.
    internal static class Renames
    {
        private static readonly Dictionary<string, int> types = new Dictionary<string, int>();
        private static ILookup<string, int> members; // "class's token, M or F, old name" to new tokens; 0 = no certain match
        private static Module game;

        public static void Install(Harmony harmony, Assembly gameAssembly)
        {
            game = gameAssembly.ManifestModule;
            var all = new List<KeyValuePair<string, int>>();
            foreach (string line in File.ReadLines(Repair.MapFile))
            {
                string[] c = line.Split('\t');
                if (c[0] == "T") types[c[3].Replace('/', '+')] = int.Parse(c[2]);
                else all.Add(new KeyValuePair<string, int>(c[2] + c[0] + c[3], int.Parse(c[4])));
            }
            members = all.ToLookup(x => x.Key, x => x.Value);
            GameTypes.ClassByName = name => ByName(name, out Type t) ? t : null;
            var text = new[] { typeof(Type), typeof(string) };
            var full = new[] { typeof(Type), typeof(string), typeof(Type[]), typeof(Type[]) };
            void Patch(string name, Type[] args, string prefix) => harmony.Patch(typeof(AccessTools).GetMethod(name, args) ?? throw new MissingMethodException("AccessTools", name), new HarmonyMethod(typeof(Renames), prefix));
            Patch("Field", text, nameof(Field));
            Patch("DeclaredField", text, nameof(DeclaredField));
            Patch("Method", full, nameof(Method));
            Patch("DeclaredMethod", full, nameof(DeclaredMethod));
            Patch("TypeByName", new[] { typeof(string) }, nameof(TypeByName));
        }

        private static bool ByName(string name, out Type type)
        {
            type = null;
            if (name == null || !types.TryGetValue(name, out int token)) return false;
            if (token != 0) type = game.ResolveType(token);
            return true;
        }

        private static bool TypeByName(string __0, ref Type __result) { if (!ByName(__0, out Type t)) return true; __result = t; return false; }
        private static bool Field(Type __0, string __1, ref FieldInfo __result) => Find(__0, __1, "F", null, false, ref __result);
        private static bool DeclaredField(Type __0, string __1, ref FieldInfo __result) => Find(__0, __1, "F", null, true, ref __result);
        private static bool Method(Type __0, string __1, Type[] __2, Type[] __3, ref MethodInfo __result) => Generic(Find(__0, __1, "M", __2, false, ref __result), __3, ref __result);
        private static bool DeclaredMethod(Type __0, string __1, Type[] __2, Type[] __3, ref MethodInfo __result) => Generic(Find(__0, __1, "M", __2, true, ref __result), __3, ref __result);
        private static bool Generic(bool original, Type[] arguments, ref MethodInfo result) { if (!original && result != null && arguments != null) result = result.MakeGenericMethod(arguments); return original; }

        // True: no game class, the normal lookup does it.
        private static bool Find<T>(Type type, string name, string kind, Type[] parameters, bool declared, ref T result) where T : MemberInfo
        {
            if (type == null || name == null) return true;
            bool any = false;
            for (Type t = type; t != null; t = declared ? null : t.BaseType)
            {
                if (t.Module != game)
                {
                    if (!any && !Chain(t).Any(x => x.Module == game)) return true;
                    const BindingFlags Own = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                    MemberInfo own = kind == "F" ? (MemberInfo)t.GetField(name, Own) : parameters == null ? t.GetMethod(name, Own) : t.GetMethod(name, Own, null, parameters, null);
                    if (own == null) continue;
                    result = (T)own;
                    return false;
                }
                any = true;
                List<int> tokens = members[(t.IsGenericType ? t.GetGenericTypeDefinition() : t).MetadataToken + kind + name].ToList();
                if (tokens.Count == 0) continue;
                List<MemberInfo> found = tokens.Where(x => x != 0).Select(x => Resolve(t, x, kind)).ToList();
                if (parameters != null) found = found.Where(x => ((MethodBase)x).GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters)).ToList();
                else if (tokens.Contains(0)) found.Clear(); // it may have been the one without a match
                if (found.Count != 1 && (parameters == null || tokens.Contains(0))) { result = null; return false; }
                if (found.Count == 0) continue;
                result = found[0] as T;
                return false;
            }
            result = null;
            return false;
        }

        private static IEnumerable<Type> Chain(Type t) { for (; t != null; t = t.BaseType) yield return t; }

        private static MemberInfo Resolve(Type t, int token, string kind)
        {
            if (kind == "F") { FieldInfo f = game.ResolveField(token); return t.IsGenericType ? FieldInfo.GetFieldFromHandle(f.FieldHandle, t.TypeHandle) : f; }
            MethodBase m = game.ResolveMethod(token);
            return t.IsGenericType ? MethodBase.GetMethodFromHandle(m.MethodHandle, t.TypeHandle) : m;
        }
    }
}
