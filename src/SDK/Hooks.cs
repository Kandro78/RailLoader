using System;
using System.Reflection;
using HarmonyLib;

namespace RailLoader.SDK
{
    /// <summary>Hooks into game methods (Harmony underneath). A hook that throws is caught, logged and gets its mod
    /// disabled; the game goes on with its own code.</summary>
    public sealed class Hooks
    {
        internal const string OwnerPrefix = "railloader.mod.";
        /// Set by the loader once its fix for x86 double/long returns is in place.
        internal static bool WideReturnsFixed;

        /// <summary>The mod's own Harmony instance, for everything not covered here.</summary>
        public Harmony Harmony { get; }

        internal Hooks(string modId) { Harmony = new Harmony(OwnerPrefix + modId); }

        /// <summary>Runs <paramref name="hook"/> before the game's method. A hook that returns bool can skip the
        /// original by returning false. Parameters as in Harmony: __instance, __result, __0, __1...</summary>
        public void Before(MethodBase target, MethodInfo hook) { Check(target, hook); Harmony.Patch(target, prefix: new HarmonyMethod(hook)); }

        /// <summary>Runs <paramref name="hook"/> after the game's method; "ref T __result" changes what it returned.</summary>
        public void After(MethodBase target, MethodInfo hook) { Check(target, hook); Harmony.Patch(target, postfix: new HarmonyMethod(hook)); }

        /// <summary>Applies every [HarmonyPatch] class of the given mod assembly.</summary>
        public void PatchAll(Assembly assembly) => Harmony.PatchAll(assembly);

        /// <summary>A static method of a mod class by name, for <see cref="Before"/> and <see cref="After"/>.</summary>
        public static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ??
            throw new MissingMethodException(type.FullName, name);

        /// <summary>Why this method can't be hooked, or null if it can.</summary>
        public static string Problem(MethodBase target)
        {
            if (target == null) return "the target method was not found (wrong name or parameter types, or a game update)";
            string name = target.DeclaringType?.Name + "." + target.Name;
            if (target.IsAbstract) return name + " is abstract: hook the class that implements it";
            if (target.ContainsGenericParameters) return name + " is generic: hook a closed version (MakeGenericMethod)";
            if (target.GetMethodBody() == null) return name + " has no .NET code (native or runtime method)";
            if (!WideReturnsFixed && IsWideReturn(target))
                return name + " is an instance method returning " + ((MethodInfo)target).ReturnType.Name +
                    ". Hooking it crashes 32-bit games with this Harmony version: hook the method that calls it, or a static method, and change the value there";
            return null;
        }

        /// double and 64-bit integers come back in registers, but MonoMod treats every return type over 4 bytes as a struct
        /// returned through a hidden pointer.
        internal static bool IsWideReturn(MethodBase m)
        {
            if (m.IsStatic || !(m is MethodInfo mi)) return false;
            Type t = mi.ReturnType.IsEnum ? Enum.GetUnderlyingType(mi.ReturnType) : mi.ReturnType;
            return t == typeof(double) || t == typeof(long) || t == typeof(ulong);
        }

        private static void Check(MethodBase target, MethodInfo hook)
        {
            string problem = Problem(target);
            if (problem != null) throw new ArgumentException("Can't hook: " + problem);
            if (hook == null) throw new ArgumentNullException(nameof(hook));
            if (!hook.IsStatic) throw new ArgumentException("Can't hook: " + hook.DeclaringType?.Name + "." + hook.Name + " must be static");
        }
    }
}
