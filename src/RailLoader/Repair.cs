using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using RailLoader.SDK;

namespace RailLoader
{
    // After a game update that reshuffled the obfuscated names: matches the build RailLoader was made for with the installed
    // one and writes corrected copies of RailLoader's own DLLs and of the mods'. A name without a certain match becomes
    // "unmatched", so the code that needs it fails instead of calling something else.
    // shortcut: a mod's further DLLs and its Type.GetMethod("name") calls stay as they are, add them when a mod needs it.
    internal static class Repair
    {
        public const string Unmatched = "unmatched";
        private static readonly Dictionary<int, string> types = new Dictionary<int, string>(), members = new Dictionary<int, string>();
        private static ModuleDefinition original;
        private static Resolver resolver;

        private sealed class Resolver : DefaultAssemblyResolver
        {
            public override AssemblyDefinition Resolve(AssemblyNameReference name) => name.Name == "underrail" ? original.Assembly : base.Resolve(name);
        }

        // The names in such a DLL mean other things than the map says.
        private sealed class OtherBuild : Exception { public OtherBuild(string name) : base("it is not made for Underrail " + Loader.GameVersion + ", which has no " + name + ". It may need a newer RailLoader") { } }

        public static string MapFile => Path.Combine(Boot.Repaired, "map.txt");

        // Lines of the map: T, old token, new token, old name, new name; or M/F, old token, class's new token, old name, new token, new name.
        public static void WriteMap()
        {
            using (ModuleDefinition a = ModuleDefinition.ReadModule(Boot.Original), b = ModuleDefinition.ReadModule(Boot.Game))
            {
                var m = new Matcher(a, b);
                m.Run();
                if (m.Types.Count < a.GetTypes().Count() / 2) throw new Exception("this game version is too different from " + Loader.GameVersion);
                var lines = new List<string>();
                foreach (TypeDefinition t in a.GetTypes())
                {
                    // A nested class is found through its outer one.
                    bool found = m.Types.TryGetValue(t, out TypeDefinition n) && (t.DeclaringType == null ? n.DeclaringType == null : m.Types.TryGetValue(t.DeclaringType, out TypeDefinition o) && o == n.DeclaringType);
                    lines.Add(string.Join("\t", "T", t.MetadataToken.ToInt32(), found ? n.MetadataToken.ToInt32() : 0, t.FullName, found ? n.FullName : ""));
                    if (!found) continue;
                    foreach (IMemberDefinition x in t.Methods.Cast<IMemberDefinition>().Concat(t.Fields))
                    {
                        bool has = m.Members.TryGetValue(x, out IMemberDefinition y) && y.DeclaringType == n && Fits(x, y, m.Types);
                        lines.Add(string.Join("\t", x is MethodDefinition ? "M" : "F", x.MetadataToken.ToInt32(), n.MetadataToken.ToInt32(), x.Name, has ? y.MetadataToken.ToInt32() : 0, has ? y.Name : ""));
                    }
                }
                File.WriteAllLines(MapFile + ".tmp", lines);
                File.Delete(MapFile);
                File.Move(MapFile + ".tmp", MapFile);
            }
        }

        // The same function with other parameters is no match: calls to it would fail.
        private static bool Fits(IMemberDefinition x, IMemberDefinition y, Dictionary<TypeDefinition, TypeDefinition> map)
        {
            bool Same(TypeReference a, TypeReference b)
            {
                if (a is GenericInstanceType g && b is GenericInstanceType h && (g.GenericArguments.Count != h.GenericArguments.Count || !g.GenericArguments.Zip(h.GenericArguments, Same).All(s => s))) return false;
                if (a is TypeSpecification p) return b is TypeSpecification q && a.GetType() == b.GetType() && Same(p.ElementType, q.ElementType);
                return a is TypeDefinition d ? map.TryGetValue(d, out TypeDefinition e) && e == b : a.FullName == b.FullName || a is GenericParameter && b is GenericParameter;
            }
            if (x is FieldDefinition f) return y is FieldDefinition k && f.IsStatic == k.IsStatic && Same(f.FieldType, k.FieldType);
            return x is MethodDefinition m && y is MethodDefinition n && m.IsStatic == n.IsStatic && m.Parameters.Count == n.Parameters.Count && Same(m.ReturnType, n.ReturnType)
                && m.Parameters.Zip(n.Parameters, (i, j) => Same(i.ParameterType, j.ParameterType)).All(s => s);
        }

        private static void Open()
        {
            if (original != null) return;
            foreach (string line in File.ReadLines(MapFile))
            {
                string[] c = line.Split('\t');
                if (c[0] == "T") { if (c[2] != "0") types[int.Parse(c[1])] = c[4]; }
                else if (c[4] != "0") members[int.Parse(c[1])] = c[5];
            }
            resolver = new Resolver();
            resolver.AddSearchDirectory(Boot.Lib);
            resolver.AddSearchDirectory(Boot.GameDir);
            original = ModuleDefinition.ReadModule(Boot.Original, new ReaderParameters { AssemblyResolver = resolver });
        }

        private static string Digest(string file)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
            using (var input = File.OpenRead(file))
                return Convert.ToBase64String(hash.ComputeHash(input));
        }

        // The corrected copy of a mod's DLL, beside it: some mods look for files next to their DLL.
        public static string ModFile(string file, string id)
        {
            if (Boot.Repaired == null) return file;
            string copy = file + "." + Path.GetFileName(Boot.Repaired);
            string stamp = copy + ".sha256", source = Digest(file);
            if (File.Exists(copy) && File.Exists(stamp) && File.ReadAllText(stamp) == source + ":" + Digest(copy)) return copy;
            List<string> missing = Write(file, copy, null);
            File.WriteAllText(stamp, source + ":" + Digest(copy));
            if (missing.Count > 0) LogFile.Write("WARN ", id, "Repaired for this game version, without " + string.Join(", ", missing));
            return copy;
        }

        // Drop the modern calls before matching. Writing the module once removes their now unused
        // references to the renderer types that did not exist in 1.2.0.20.
        private static byte[] AdaptSdk120(byte[] bytes)
        {
            using (var sdk = ModuleDefinition.ReadModule(new MemoryStream(bytes), new ReaderParameters { AssemblyResolver = resolver }))
            using (var output = new MemoryStream())
            {
                TypeDefinition modern = sdk.GetType("RailLoader.SDK.GameCalls");
                TypeDefinition legacy = sdk.GetType("RailLoader.SDK.GameCalls120");
                foreach (TypeDefinition type in sdk.GetTypes())
                    foreach (MethodDefinition method in type.Methods.Where(x => x.HasBody))
                        foreach (var instruction in method.Body.Instructions)
                            if (instruction.Operand is MethodDefinition call && call.DeclaringType == modern)
                                instruction.Operand = legacy.Methods.Single(x => x.Name == call.Name);
                sdk.Types.Remove(modern);
                sdk.Write(output);
                return output.ToArray();
            }
        }

        // Returns what could not be matched. References are looked up before any name changes, or the lookup would miss.
        public static List<string> Write(string from, string to, string newName, string sdkBuild = null)
        {
            Open();
            byte[] bytes = File.ReadAllBytes(from);
            if (sdkBuild == "9735cf8c-2703-404d-89be-66ab15884361") bytes = AdaptSdk120(bytes);
            using (ModuleDefinition m = ModuleDefinition.ReadModule(new MemoryStream(bytes), new ReaderParameters(ReadingMode.Immediate) { AssemblyResolver = resolver }))
            {
                var changes = new Dictionary<MemberReference, Action>();
                var missing = new HashSet<string>();
                void Type(TypeReference t)
                {
                    if (t == null || changes.ContainsKey(t)) return;
                    if (t is TypeSpecification s) { Type(s.ElementType); if (s is GenericInstanceType g) foreach (TypeReference x in g.GenericArguments) Type(x); return; }
                    if (t is GenericParameter || t.Scope?.Name != "underrail") return;
                    Type(t.DeclaringType);
                    TypeDefinition d = t.Resolve();
                    if (d == null) throw new OtherBuild(t.FullName);
                    if (!types.TryGetValue(d.MetadataToken.ToInt32(), out string name)) { missing.Add(t.FullName); changes[t] = () => t.Name = Unmatched; return; }
                    int cut = name.LastIndexOfAny(new[] { '.', '/' });
                    changes[t] = () => { t.Name = name.Substring(cut + 1); if (t.DeclaringType == null) t.Namespace = cut < 0 ? "" : name.Substring(0, cut); };
                }
                void Member(MemberReference r)
                {
                    if (r is MethodSpecification s) r = s.ElementMethod;
                    if (r == null || r is IMemberDefinition || r.DeclaringType is ArrayType || changes.ContainsKey(r) || r.DeclaringType?.GetElementType().Scope?.Name != "underrail") return;
                    IMemberDefinition d = r is MethodReference q ? (IMemberDefinition)q.Resolve() : ((FieldReference)r).Resolve();
                    if (d == null) throw new OtherBuild(r.FullName);
                    if (d.DeclaringType.Module != original) return; // inherited from .NET or XNA
                    if (!members.TryGetValue(d.MetadataToken.ToInt32(), out string name)) { missing.Add(r.FullName); name = Unmatched; }
                    changes[r] = () => r.Name = name;
                }
                void Attributes(ICustomAttributeProvider p)
                {
                    if (!p.HasCustomAttributes) return;
                    void Value(object v)
                    {
                        if (v is TypeReference t) Type(t);
                        else if (v is CustomAttributeArgument a) Value(a.Value);
                        else if (v is CustomAttributeArgument[] all) foreach (CustomAttributeArgument x in all) Value(x);
                    }
                    foreach (CustomAttribute a in p.CustomAttributes) foreach (CustomAttributeArgument x in a.ConstructorArguments) Value(x);
                }

                foreach (MemberReference r in m.GetMemberReferences()) Member(r);
                Attributes(m.Assembly);
                foreach (TypeDefinition t in m.GetTypes())
                {
                    Attributes(t);
                    foreach (MethodDefinition d in t.Methods)
                    {
                        Attributes(d);
                        if (d.HasBody) foreach (var i in d.Body.Instructions) if (i.Operand is MemberReference r && !(r is TypeReference)) Member(r);
                        // An override has to carry the new name of what it overrides.
                        if (!d.IsVirtual || d.HasOverrides) continue;
                        MethodDefinition over = Overridden(t, d);
                        if (over == null) continue;
                        if (!members.TryGetValue(over.MetadataToken.ToInt32(), out string name)) { missing.Add("override " + over.FullName); name = Unmatched; }
                        changes[d] = () => d.Name = name;
                    }
                }
                foreach (TypeReference t in m.GetTypeReferences()) Type(t);
                foreach (Action change in changes.Values) change();
                IgnoreAccess(m);
                if (newName != null) { m.Assembly.Name.Name = newName; m.Name = newName + ".dll"; }
                m.Write(to + ".tmp");
                File.Delete(to);
                File.Move(to + ".tmp", to);
                return missing.ToList();
            }
        }

        // The obfuscator makes some private fields public in one build and not in another. .NET lets an assembly with this
        // attribute use them anyway; it goes by the attribute's name, so each copy gets its own.
        private static void IgnoreAccess(ModuleDefinition m)
        {
            var type = new TypeDefinition("System.Runtime.CompilerServices", "IgnoresAccessChecksToAttribute", TypeAttributes.NotPublic | TypeAttributes.Sealed, m.ImportReference(typeof(Attribute)));
            var constructor = new MethodDefinition(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, m.TypeSystem.Void);
            constructor.Parameters.Add(new ParameterDefinition(m.TypeSystem.String));
            var il = constructor.Body.GetILProcessor();
            il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg_0);
            il.Emit(Mono.Cecil.Cil.OpCodes.Call, m.ImportReference(typeof(Attribute).GetConstructor(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)));
            il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
            type.Methods.Add(constructor);
            m.Types.Add(type);
            var attribute = new CustomAttribute(constructor);
            attribute.ConstructorArguments.Add(new CustomAttributeArgument(m.TypeSystem.String, "underrail"));
            m.Assembly.CustomAttributes.Add(attribute);
        }

        private static MethodDefinition Overridden(TypeDefinition type, MethodDefinition d)
        {
            bool Same(MethodDefinition x) => x.IsVirtual && x.Name == d.Name && x.Module == original && x.Parameters.Count == d.Parameters.Count;
            var interfaces = new List<TypeReference>();
            for (TypeDefinition t = type; t != null; t = t.BaseType?.Resolve())
            {
                interfaces.AddRange(t.Interfaces.Select(i => i.InterfaceType));
                List<MethodDefinition> found = t.Methods.Where(Same).ToList();
                // Generic base classes spell their parameters differently, so types only decide between several.
                if (found.Count > 1) found = found.Where(x => x.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(d.Parameters.Select(p => p.ParameterType.FullName))).ToList();
                if (found.Count > 0) return found[0];
            }
            return interfaces.Select(i => i.Resolve()).Where(i => i != null).SelectMany(i => i.Methods).FirstOrDefault(Same);
        }
    }
}
