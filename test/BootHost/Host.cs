using System;
using System.IO;
using System.Linq;
using System.Reflection;

// Stand-in for the game: lets RailLoader start in a plain console process, without the game lock or a window.
// tools\boottest.ps1 names this underrail.exe and puts the real game assembly beside it as underrail.dll.
internal static class Host
{
    private static int Main()
    {
        Assembly.Load("underrail");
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
