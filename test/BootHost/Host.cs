using System;
using System.IO;
using System.Linq;
using System.Reflection;

// Stand-in for the game: lets RailLoader start in a plain console process, without the game lock or a window.
// tools\boottest.ps1 names this underrail.exe and puts the real game assembly beside it as underrail.dll.
internal static class Host
{
    // After a game update: every method of the repaired DLLs must compile against the installed build.
    private static int Repaired()
    {
        int all = 0, bad = 0;
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies().Where(a => new[] { "RailLoader.Repaired", "RailLoader.SDK", "SampleMod" }.Contains(a.GetName().Name)))
        {
            Console.WriteLine("checking " + a.Location);
            Type[] types;
            try { types = a.GetTypes(); } catch (ReflectionTypeLoadException e) { foreach (Exception x in e.LoaderExceptions.Take(5)) Console.WriteLine("TYPE " + x.Message); bad++; types = e.Types.Where(t => t != null).ToArray(); }
            foreach (Type t in types.Where(t => !t.ContainsGenericParameters))
                foreach (MethodBase m in t.GetMethods((BindingFlags)62).Cast<MethodBase>().Concat(t.GetConstructors((BindingFlags)62)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters))
                {
                    all++;
                    try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); }
                    catch (Exception e) { bad++; Console.WriteLine("DOES NOT COMPILE " + t + "." + m.Name + ": " + e.Message); }
                }
        }
        // What every JSON item patch goes through. A private member of the game shows only when the code runs.
        Type values = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "RailLoader.SDK").GetType("RailLoader.SDK.SavedValues");
        try
        {
            object changed = values.GetMethod("Change").Invoke(null, new object[] { new Exception("old"), new System.Collections.Generic.Dictionary<string, object> { { "Message", "new" } }, new System.Collections.Generic.List<string>() });
            Console.WriteLine("changed record: " + ((Exception)changed).Message + " (new expected)");
            if (((Exception)changed).Message != "new") return 1;
        }
        catch (TargetInvocationException e) { Console.WriteLine("CHANGING A RECORD FAILS: " + e.InnerException.Message); return 1; }
        Type names = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "RailLoader.SDK").GetType("RailLoader.SDK.GameTypes");
        string[] missing = ((System.Collections.Generic.IEnumerable<string>)names.GetProperty("Names").GetValue(null, null)).Where(n => names.GetMethod("Find").Invoke(null, new object[] { n }) == null).ToArray();
        Console.WriteLine("repaired: " + all + " methods, " + bad + " bad, game class names not found: " + missing.Length + " " + string.Join(" ", missing));
        return all > 500 && bad <= 10 && missing.Length == 0 ? 0 : 1; // the few that have no match may fail
    }

    private static int Main(string[] args)
    {
        Assembly.Load("underrail");
        if (args.Length > 0) return Repaired();
        foreach (string dll in new[] { "0Harmony", "BepInEx.Core", "RailLoader.SDK" })
            Console.WriteLine(dll + ": " + string.Join(" + ", AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == dll).Select(a => a.GetName().Version + " " + a.Location)));
        Assembly plugin = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "RailLoaderTest.BepInEx");
        if (plugin == null) { Console.WriteLine("test plugin not loaded"); return 1; }
        Type wide = plugin.GetType("Wide");
        Console.WriteLine("hooked double method: " + wide.GetMethod("Half").Invoke(Activator.CreateInstance(wide), new object[] { 5 }) + " (102.5 expected)");
        // The hook before it throws: the method and the plugin's other hook must still run, every time.
        for (int i = 0; i < 2; i++)
        {
            object twice = wide.GetMethod("Twice").Invoke(Activator.CreateInstance(wide), new object[] { 5 });
            Console.WriteLine("method with a throwing plugin hook: " + twice + " (1010 expected)");
            if (!twice.Equals(1010)) return 1;
        }
        // Must neither throw nor stop the caller.
        Assembly throwing = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "ThrowInHook");
        throwing.GetType("ThrowingMod").GetMethod("Target").Invoke(null, new object[] { 1 });
        MethodInfo warning = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "RailLoader").GetType("RailLoader.Loader").GetMethod("VersionWarning", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, bool> warns = v => warning.Invoke(null, new object[] { v }) != null;
        if (warns("1.3.1.2") || !warns("9.9") || warns("9.9")) { Console.WriteLine("version warning: wrong"); return 1; }
        return ReturnTypes.Test() ? 0 : 1;
    }
}
