using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HarmonyLib.Public.Patching;
using MonoMod.RuntimeDetour;
using RailLoader.SDK;

namespace RailLoader
{
    // Two repairs to the bundled HarmonyX 2.10.2 / MonoMod, for every mod in the process.
    internal static class HarmonyFixes
    {
        public static void Apply(Harmony harmony)
        {
            // 1. Hooks on instance methods returning double/long crash a 32-bit process: MonoMod gives every return type over
            // 4 bytes the hidden struct pointer, but these come back in registers. test\BootHost\ReturnTypes.cs covers all return kinds.
            MethodInfo glue = AccessTools.Method("MonoMod.RuntimeDetour.Platforms.DetourRuntimeILPlatform:GetDetourTarget");
            harmony.Patch(glue, prefix: new HarmonyMethod(typeof(HarmonyFixes), nameof(NoGlueForRegisters)));
            MethodInfo from = AccessTools.Method(typeof(Probe), nameof(Probe.Wide)), to = AccessTools.Method(typeof(HarmonyFixes), nameof(ProbeTarget));
            Hooks.WideReturnsFixed = ReferenceEquals(DetourHelper.Runtime.GetDetourTarget(from, to), to);
            if (!Hooks.WideReturnsFixed) LogFile.Error("The fix for hooks on double/long methods is not active; such hooks are refused");

            // 2. Every hook runs in Harmony's own try/catch, and what it catches comes to us with the hook's name: a RailLoader
            // mod gets disabled, a BepInEx plugin (which doesn't expect that) keeps running and is named in the Mods window. Add, not AddPostfixes and so on: .NET inlines those.
            harmony.Patch(AccessTools.Method(typeof(PatchInfo), "Add"), prefix: new HarmonyMethod(typeof(HarmonyFixes), nameof(WrapHooks)));
            harmony.Patch(AccessTools.Method(typeof(HarmonyManipulator), "LogPatchException"), prefix: new HarmonyMethod(typeof(HarmonyFixes), nameof(HookThrew)));
        }

        private sealed class Probe { public double Wide() => 0; }
        private static double ProbeTarget(Probe p) => 0;

        private static bool NoGlueForRegisters(MethodBase __0, MethodBase __1, ref MethodBase __result)
        {
            if (!Hooks.IsWideReturn(__0)) return true;
            __result = __1;
            return false;
        }

        private static readonly Dictionary<string, Assembly> hooks = new Dictionary<string, Assembly>();
        private static readonly Dictionary<string, Hooks> features = new Dictionary<string, Hooks>();
        private static readonly HashSet<string> failed = new HashSet<string>();

        private static void WrapHooks(string __0, HarmonyMethod[] __1)
        {
            foreach (HarmonyMethod m in __1)
                if (m?.method != null)
                {
                    m.wrapTryCatch = true;
                    lock (hooks)
                    {
                        hooks[m.method.FullDescription()] = m.method.Module.Assembly;
                        if (Hooks.FeatureById.TryGetValue(__0, out Hooks feature)) features[m.method.FullDescription()] = feature;
                    }
                }
        }

        private static bool HookThrew(object __0, string __1)
        {
            Assembly mod;
            Hooks feature;
            lock (hooks) { if (!hooks.TryGetValue(__1, out mod)) return true; features.TryGetValue(__1, out feature); }
            Exception e = __0 as Exception ?? new Exception(Convert.ToString(__0));
            if (feature != null)
            {
                if (feature.HookFailed(__1, e)) Loader.NextTick.Enqueue(() => feature.Harmony.UnpatchSelf()); // not now: this runs inside one of them
                return false;
            }
            if (Loader.Mods.Any(m => m.Owns(mod))) { Guard.Fault(mod, "Hook " + __1, e); return false; }
            // These hooks stay on and may fail every frame: only the first error of each is written down.
            lock (hooks) if (!failed.Add(__1)) return false;
            if (mod == typeof(HarmonyFixes).Assembly || mod == typeof(Hooks).Assembly) LogFile.Error("RailLoader's own hook " + __1 + ": " + e);
            else BepInExBridge.Fault(mod, "Hook " + __1, e);
            return false;
        }
    }
}
