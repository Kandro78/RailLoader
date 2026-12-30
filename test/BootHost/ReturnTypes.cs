using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

// Hooks one instance method per kind of return value: without RailLoader's repair, double, long, ulong and enums based
// on long crash a 32-bit process.
internal static class ReturnTypes
{
    public struct Floats2 { public float X, Y; }
    public struct Floats3 { public float X, Y, Z; }
    public struct OneLong { public long A; }
    public struct OneDouble { public double A; }
    public struct OneFloat { public float A; }
    public struct Bytes3 { public byte A, B, C; }
    public enum LongEnum : long { A = 5000000000 }

    public class Methods
    {
        private const MethodImplOptions N = MethodImplOptions.NoInlining;
        public float k = 1.5f;
        [MethodImpl(N)] public float Float(int a) { return a * k; }
        [MethodImpl(N)] public double Double(int a) { return a * (double)k; }
        [MethodImpl(N)] public long Long(int a) { return 5000000000L + a; }
        [MethodImpl(N)] public ulong ULong(int a) { return 5000000000UL + (ulong)a; }
        [MethodImpl(N)] public LongEnum Enum(int a) { return LongEnum.A; }
        [MethodImpl(N)] public int Int(int a) { return a + 1; }
        [MethodImpl(N)] public string Text(int a) { return "t" + a; }
        [MethodImpl(N)] public TimeSpan Span(int a) { return new TimeSpan(5000000000L + a); }
        [MethodImpl(N)] public DateTime Date(int a) { return new DateTime(5000000000L + a); }
        [MethodImpl(N)] public Floats2 F2(int a) { return new Floats2 { X = a, Y = k }; }
        [MethodImpl(N)] public Floats3 F3(int a) { return new Floats3 { X = a, Y = k, Z = 9 }; }
        [MethodImpl(N)] public OneLong L1(int a) { return new OneLong { A = 5000000000L + a }; }
        [MethodImpl(N)] public OneDouble D1(int a) { return new OneDouble { A = k }; }
        [MethodImpl(N)] public OneFloat F1(int a) { return new OneFloat { A = k }; }
        [MethodImpl(N)] public Bytes3 B3(int a) { return new Bytes3 { A = 1, B = 2, C = (byte)a }; }
        [MethodImpl(N)] public double? MaybeDouble(int a) { return k; }
        [MethodImpl(N)] public int? MaybeInt(int a) { return a; }
        [MethodImpl(N)] public decimal Decimal(int a) { return a; }
        [MethodImpl(N)] public Guid Guid(int a) { return new Guid(a, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10); }
    }

    private static int hits;
    private static void Hook() { hits++; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Test()
    {
        var harmony = new Harmony("test.returntypes");
        var target = new Methods();
        MethodInfo[] all = typeof(Methods).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        int good = 0;
        foreach (MethodInfo m in all)
        {
            object before = m.Invoke(target, new object[] { 2 }), after = null;
            hits = 0;
            harmony.Patch(m, postfix: new HarmonyMethod(typeof(ReturnTypes), "Hook"));
            for (int i = 0; i < 500; i++) after = m.Invoke(target, new object[] { 2 });
            if (Equals(before, after) && hits == 500) good++;
            else Console.WriteLine("WRONG: " + m.Name + " " + before + " -> " + after + ", hits " + hits);
        }
        Console.WriteLine("hooks by return type: " + good + " of " + all.Length + " right");
        return good == all.Length;
    }
}
