using System;
using RailLoader.SDK;

// Fault isolation: each build of this mod throws somewhere else. The twin's hook has the same full name as the throwing
// one and works: it must stay on.
public class ThrowingMod : RailMod
{
    // The self-test calls Target() to run the hook, and reads the counts.
    public static int Calls;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static int Target(int x) => x + 1;

    public override void Load()
    {
        Config.Toggle("unused", "Unused option", true);
#if ThrowInLoad
        GameEvents.OnTick += ms => Calls++; // must be gone as well
        throw new InvalidOperationException("thrown on purpose in Load");
#elif ThrowInEvent
        GameEvents.OnTick += ms => { Calls++; throw new InvalidOperationException("thrown on purpose in OnTick"); };
#else
        Hooks.After(Hooks.Method(typeof(ThrowingMod), nameof(Target)), Hooks.Method(typeof(ThrowingMod), nameof(Bad)));
#endif
    }

#if ThrowInHookTwin
    private static void Bad(ref int __result) => __result = 7;
#else
    private static void Bad(ref int __result) { Calls++; __result = 99; throw new InvalidOperationException("thrown on purpose in a hook"); }
#endif
}
