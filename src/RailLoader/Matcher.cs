using System; using System.Collections.Generic; using System.Linq; using System.Text; using Mono.Cecil; using Mono.Cecil.Cil;

namespace RailLoader {
// Finds the classes and members of one build of the game in another build whose names were reshuffled: by content (texts,
// signatures, calls), by who uses whom, and by order, which the obfuscator keeps. What is not certain stays unmatched.
// Graded on 1.2.0.20 against 1.3.1.2 with the save codes as answer key: 3352 classes right, 0 wrong, 124 unmatched.
internal sealed class Matcher {
  public readonly ModuleDefinition A, B; public readonly Dictionary<TypeDefinition, TypeDefinition> Types = new Dictionary<TypeDefinition, TypeDefinition>(); public readonly Dictionary<IMemberDefinition, IMemberDefinition> Members = new Dictionary<IMemberDefinition, IMemberDefinition>();
  readonly Dictionary<TypeDefinition, TypeDefinition> back = new Dictionary<TypeDefinition, TypeDefinition>(); readonly Dictionary<TypeDefinition, int> id = new Dictionary<TypeDefinition, int>();
  readonly List<TypeDefinition> ta, tb; readonly Dictionary<MethodDefinition, string[]> code = new Dictionary<MethodDefinition, string[]>();
  public Action<string> Log = s => { };
  public Matcher(ModuleDefinition a, ModuleDefinition b) { A = a; B = b; ta = a.GetTypes().ToList(); tb = b.GetTypes().ToList(); }

  static TypeDefinition Def(TypeReference t) { while (t is TypeSpecification s && !(t is GenericInstanceType)) t = s.ElementType; if (t is GenericInstanceType g) t = g.ElementType; return t as TypeDefinition; }
  static IMemberDefinition Def(MemberReference m) { if (m is GenericInstanceMethod g) m = g.ElementMethod; if (m is IMemberDefinition d) return d; if (m.DeclaringType == null || Def(m.DeclaringType) == null) return null; try { return m is MethodReference r ? (IMemberDefinition)r.Resolve() : ((FieldReference)m).Resolve(); } catch { return null; } }
  // A type as text: outside types by name, matched game types by number, others as "#".
  string T(TypeReference t) {
    if (t == null) return "-"; if (t is GenericParameter g) return "!" + g.Position;
    if (t is GenericInstanceType i) return T(i.ElementType) + "<" + string.Join(",", i.GenericArguments.Select(T)) + ">";
    if (t is ArrayType a) return T(a.ElementType) + "[]"; if (t is ByReferenceType b) return T(b.ElementType) + "&"; if (t is TypeSpecification s) return T(s.ElementType) + "*";
    return t is TypeDefinition d ? (id.TryGetValue(d, out int n) ? "#" + n : "#") : t.FullName; }
  static string Readable(string n) => n.Length > 4 ? n : "";
  string Key(IMemberDefinition m) => m is MethodDefinition d ? d.Attributes + T(d.ReturnType) + "(" + string.Join(",", d.Parameters.Select(p => T(p.ParameterType))) + ")" + d.GenericParameters.Count : ((FieldDefinition)m).Attributes + T(((FieldDefinition)m).FieldType);
  static readonly string[] none = new string[0];
  string[] Code(MethodDefinition m) {
    if (code.TryGetValue(m, out var c)) return c; if (!m.HasBody) return code[m] = none;
    return code[m] = m.Body.Instructions.Select(i => { object o = i.Operand; string x = o is string s ? s : o is MemberReference r && !(r is TypeReference) ? (Def(r) == null ? r.FullName.Contains("!") || r.DeclaringType is GenericInstanceType ? r.Name : r.DeclaringType.FullName + "::" + r.Name : "#") : o is TypeReference t ? (Def(t) == null ? (t is GenericParameter ? "!" : t.Name) : "#") : o is ValueType ? o.ToString() : ""; return (int)i.OpCode.Code + " " + x; }).ToArray(); }
  string Local(TypeDefinition t) => t.Attributes + "|" + t.GenericParameters.Count + T(t.BaseType) + string.Join(",", t.Interfaces.Select(i => T(i.InterfaceType))) + "|" + string.Join(";", t.Fields.Select(f => Key(f) + f.Constant)) + "|" + string.Join(";", t.Methods.Select(m => Key(m) + string.Join(",", Code(m))));

  void Pair(TypeDefinition a, TypeDefinition b) { Types[a] = b; back[b] = a; int n = id.Count; id[a] = n; id[b] = n; }
  static Dictionary<K, V> Unique<K, V>(IEnumerable<V> all, Func<V, K> key) => all.GroupBy(key).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());

  public void Run() {
    var ua = Unique(ta, Local); var ub = Unique(tb, Local);
    var anchors = ua.Where(p => ub.ContainsKey(p.Key)).Select(p => (a: p.Value, b: ub[p.Key])).ToList();
    var seenA = new HashSet<TypeDefinition>(anchors.Select(p => p.a)); var seenB = new HashSet<TypeDefinition>(anchors.Select(p => p.b));
    foreach (var t in ta.Where(t => t.FullName.Contains(".") && !seenA.Contains(t))) { var o = B.GetType(t.FullName); if (o != null && seenB.Add(o)) anchors.Add((t, o)); }
    foreach (var p in anchors) Pair(p.a, p.b); Log("anchors " + anchors.Count);
    for (int round = 0, last = 0; round < 12; round++) {
      votesT.Clear(); votesM.Clear(); Members.Clear();
      foreach (var p in Types.ToList()) Align(p.Key, p.Value);
      foreach (var p in Members.ToList()) Compare(p.Key, p.Value);
      // Everything but the anchors is decided anew, so an early mistake can be outvoted.
      Types.Clear(); back.Clear(); id.Clear(); foreach (var p in anchors) Pair(p.a, p.b);
      foreach (var p in Mutual(votesT)) if (!Types.ContainsKey(p.a) && !back.ContainsKey(p.b)) Pair(p.a, p.b);
      Gaps(); Log("round " + round + ": types " + Types.Count + ", members " + Members.Count);
      if (Types.Count == last) break; last = Types.Count; }
    votesT.Clear(); votesM.Clear(); Members.Clear(); foreach (var p in Types) Align(p.Key, p.Value); foreach (var p in Members.ToList()) Compare(p.Key, p.Value);
    // Members: how they are used outweighs how their class lines up.
    var m = Mutual(votesM).ToList(); var back2 = new HashSet<IMemberDefinition>(m.Select(p => p.b)); foreach (var p in Members.ToList()) if (back2.Contains(p.Value)) Members.Remove(p.Key); foreach (var p in m) Members[p.a] = p.b; }

  readonly Dictionary<TypeDefinition, Dictionary<TypeDefinition, int>> votesT = new Dictionary<TypeDefinition, Dictionary<TypeDefinition, int>>(); readonly Dictionary<IMemberDefinition, Dictionary<IMemberDefinition, int>> votesM = new Dictionary<IMemberDefinition, Dictionary<IMemberDefinition, int>>();
  static void Vote<K>(Dictionary<K, Dictionary<K, int>> v, K a, K b, int n = 1) { if (!v.TryGetValue(a, out var d)) v[a] = d = new Dictionary<K, int>(); d.TryGetValue(b, out int x); d[b] = x + n; }
  void VoteType(TypeReference a, TypeReference b) { if (a == null || b == null) return; var x = Def(a); var y = Def(b); if (x != null && y != null && x.GenericParameters.Count == y.GenericParameters.Count && x.IsInterface == y.IsInterface && x.IsEnum == y.IsEnum) Vote(votesT, x, y);
    if (a is GenericInstanceType g && b is GenericInstanceType h && g.GenericArguments.Count == h.GenericArguments.Count) for (int i = 0; i < g.GenericArguments.Count; i++) VoteType(g.GenericArguments[i], h.GenericArguments[i]); }
  // Pairs that are each other's best candidate, with a clear lead.
  static IEnumerable<(K a, K b)> Mutual<K>(Dictionary<K, Dictionary<K, int>> v) { var r = new Dictionary<K, (K a, int n)>(); foreach (var p in v) foreach (var q in p.Value) if (!r.TryGetValue(q.Key, out var x) || q.Value > x.n) r[q.Key] = (p.Key, q.Value);
    foreach (var p in v) { var o = p.Value.OrderByDescending(x => x.Value).Take(2).ToList(); if ((o.Count == 1 || o[0].Value >= 2 * o[1].Value) && r[o[0].Key].a.Equals(p.Key)) yield return (p.Key, o[0].Key); } }

  void Align(TypeDefinition a, TypeDefinition b) {
    VoteType(a.BaseType, b.BaseType); if (a.DeclaringType != null && b.DeclaringType != null) Vote(votesT, a.DeclaringType, b.DeclaringType);
    if (a.Interfaces.Count == b.Interfaces.Count) for (int i = 0; i < a.Interfaces.Count; i++) VoteType(a.Interfaces[i].InterfaceType, b.Interfaces[i].InterfaceType);
    if (a.NestedTypes.Count == b.NestedTypes.Count) for (int i = 0; i < a.NestedTypes.Count; i++) VoteType(a.NestedTypes[i], b.NestedTypes[i]);
    Line(a.Methods.ToList(), b.Methods.ToList(), m => Key(m), m => Key(m) + Readable(m.Name) + string.Join(",", Code(m)));
    Line(a.Fields.ToList(), b.Fields.ToList(), f => Key(f), f => Key(f) + Readable(f.Name) + f.Constant); }
  // Same content, then same signature; between equals the order decides.
  void Line<M>(List<M> a, List<M> b, Func<M, string> loose, Func<M, string> strict) where M : IMemberDefinition {
    if (a.Count == b.Count && a.Select(strict).SequenceEqual(b.Select(strict))) { for (int i = 0; i < a.Count; i++) Members[a[i]] = b[i]; return; }
    foreach (var key in new[] { strict, loose }) { var g = b.Where(x => !taken.Contains(x)).GroupBy(key).ToDictionary(x => x.Key, x => x.ToList());
      foreach (var x in a.Where(x => !Members.ContainsKey(x)).GroupBy(key).ToList()) if (g.TryGetValue(x.Key, out var y) && y.Count == x.Count()) { int i = 0; foreach (var m in x) { Members[m] = y[i]; taken.Add(y[i++]); } } }
    taken.Clear(); }
  readonly HashSet<IMemberDefinition> taken = new HashSet<IMemberDefinition>();

  void Compare(IMemberDefinition x, IMemberDefinition y) {
    if (x is FieldDefinition f) { VoteType(f.FieldType, ((FieldDefinition)y).FieldType); return; }
    var a = (MethodDefinition)x; var b = (MethodDefinition)y; VoteType(a.ReturnType, b.ReturnType); if (a.Parameters.Count == b.Parameters.Count) for (int i = 0; i < a.Parameters.Count; i++) VoteType(a.Parameters[i].ParameterType, b.Parameters[i].ParameterType);
    if (!a.HasBody || !b.HasBody) return; string[] p = Code(a), q = Code(b); int s = 0, e = 0; while (s < p.Length && s < q.Length && p[s] == q[s]) Same(a, b, s, s++); while (e < p.Length - s && e < q.Length - s && p[p.Length - 1 - e] == q[q.Length - 1 - e]) { e++; Same(a, b, p.Length - e, q.Length - e); }
    int n = p.Length - s - e, m = q.Length - s - e; if (n == 0 || m == 0 || (long)n * m > 400000) return;
    var l = new int[n + 1, m + 1]; for (int i = n - 1; i >= 0; i--) for (int j = m - 1; j >= 0; j--) l[i, j] = p[s + i] == q[s + j] ? l[i + 1, j + 1] + 1 : Math.Max(l[i + 1, j], l[i, j + 1]);
    for (int i = 0, j = 0; i < n && j < m;) if (p[s + i] == q[s + j]) Same(a, b, s + i++, s + j++); else if (l[i + 1, j] >= l[i, j + 1]) i++; else j++; }
  void Same(MethodDefinition a, MethodDefinition b, int i, int j) { object x = a.Body.Instructions[i].Operand, y = b.Body.Instructions[j].Operand;
    if (x is TypeReference t && y is TypeReference u) VoteType(t, u); else if (x is MemberReference m && y is MemberReference k && !(x is TypeReference) && !(y is TypeReference)) { VoteType(m.DeclaringType, k.DeclaringType); var d = Def(m); var c = Def(k); if (d != null && c != null) Vote(votesM, d, c); } }
  // Unmatched classes between two matched neighbours, as many on both sides: the order decides.
  void Gaps() { var pos = new Dictionary<TypeDefinition, int>(); for (int i = 0; i < tb.Count; i++) pos[tb[i]] = i; int la = -1, lb = -1;
    for (int i = 0; i <= ta.Count; i++) { int j; if (i == ta.Count) j = tb.Count; else if (!Types.TryGetValue(ta[i], out var o)) continue; else j = pos[o];
      if (j > lb && i - la == j - lb) for (int k = 1; k < i - la; k++) { var a = ta[la + k]; var b = tb[lb + k]; if (!Types.ContainsKey(a) && !back.ContainsKey(b) && a.Attributes == b.Attributes && a.GenericParameters.Count == b.GenericParameters.Count) Pair(a, b); }
      if (j > lb) { la = i; lb = j; } } }
}
}
