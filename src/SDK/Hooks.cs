using System;
using System.Collections.Generic;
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

        private readonly string modId;
        internal readonly List<Hooks> Features = new List<Hooks>();
        /// Every feature by its Harmony id.
        internal static readonly Dictionary<string, Hooks> FeatureById = new Dictionary<string, Hooks>();

        /// <summary>The feature's name, null for the mod's own hooks.</summary>
        public string Name { get; }
        /// <summary>Why this feature is off, or null while it works.</summary>
        public string Error { get; private set; }

        internal Hooks(string modId, string feature = null)
        {
            this.modId = modId;
            Name = feature;
            Harmony = new Harmony(OwnerPrefix + modId + (feature == null ? "" : "/" + feature));
        }

        /// <summary>Hooks that belong together and may fail alone: if <paramref name="install"/> throws, or these hooks
        /// throw ten times, only this feature is switched off for the session and the rest of the mod goes on.</summary>
        public Hooks Feature(string name, Action<Hooks> install)
        {
            var f = new Hooks(modId, name);
            if (FeatureById.ContainsKey(f.Harmony.Id)) throw new ArgumentException("the feature \"" + name + "\" is defined twice");
            FeatureById[f.Harmony.Id] = f;
            Features.Add(f);
            try { install(f); }
            catch (Exception e) { f.Off(e); f.Harmony.UnpatchSelf(); }
            return f;
        }

        private int errors;

        /// One error may be a passing state such as a map still loading. True when this one switched the feature off.
        internal bool HookFailed(string hook, Exception e)
        {
            if (Error != null) return false;
            if (++errors == 1) LogFile.Write("ERROR", modId, "\"" + Name + "\", hook " + hook + " (goes off after 10 errors): " + e);
            if (errors < 10) return false;
            Off(e);
            return true;
        }

        private void Off(Exception e)
        {
            Error = e.Message;
            LogFile.Write("ERROR", modId, "\"" + Name + "\" is off for this session: " + e);
        }

        internal void Remove()
        {
            Harmony.UnpatchSelf();
            foreach (Hooks f in Features) f.Harmony.UnpatchSelf();
        }

        /// <summary>Runs <paramref name="hook"/> before the game's method. A hook that returns bool can skip the
        /// original by returning false. Parameters as in Harmony: __instance, __result, __0, __1...</summary>
        public void Before(MethodBase target, MethodInfo hook) { Check(target, hook); Harmony.Patch(target, prefix: new HarmonyMethod(hook)); }

        /// <summary>Runs <paramref name="hook"/> after the game's method; "ref T __result" changes what it returned.</summary>
        public void After(MethodBase target, MethodInfo hook) { Check(target, hook); Harmony.Patch(target, postfix: new HarmonyMethod(hook)); }

        /// <summary>Runs <paramref name="hook"/> after the game's method even if that threw: for putting back what
        /// <see cref="Before"/> changed. Return the "Exception __exception" it gets, or null to swallow it.</summary>
        public void Finally(MethodBase target, MethodInfo hook) { Check(target, hook); Harmony.Patch(target, finalizer: new HarmonyMethod(hook)); }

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
