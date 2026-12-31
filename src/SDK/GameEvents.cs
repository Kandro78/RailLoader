using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace RailLoader.SDK
{
    /// <summary>What happens in the game. Handlers run on the game's thread; one that throws gets its mod disabled.</summary>
    public static class GameEvents
    {
        /// <summary>The main menu is up for the first time: every game service exists, no save is loaded yet.</summary>
        public static event Action OnGameInitialized;
        /// <summary>A save was loaded or a new game started; the player and the area are ready.</summary>
        public static event Action<SaveLoadedArgs> OnSaveLoaded;
        /// <summary>The game is about to write a save (also autosaves on area changes).</summary>
        public static event Action<BeforeSaveArgs> OnBeforeSave;
        /// <summary>The player entered another locale (map), also right after <see cref="OnSaveLoaded"/>.</summary>
        public static event Action<AreaLoadedArgs> OnAreaLoaded;
        /// <summary>Every frame, with the milliseconds since the last one. Also in menus: check <see cref="Player.Current"/>.</summary>
        public static event Action<double> OnTick;
        /// <summary>The game worked out a hit chance. Called for real attacks and for the chance shown on the cursor.</summary>
        public static event Action<HitCalculationArgs> OnHitCalculation;
        /// <summary>The barter window checks whether the offer on the table may be traded.</summary>
        public static event Action<BarterValidateArgs> OnBarterValidate;

        private static void Raise(Action handlers)
        {
            if (handlers == null) return;
            foreach (Action h in handlers.GetInvocationList()) Guard.Run(h, h);
        }

        private static void Raise<T>(Action<T> handlers, T args)
        {
            if (handlers == null) return;
            foreach (Action<T> h in handlers.GetInvocationList()) Guard.Run(h, () => h(args));
        }

        internal static IEnumerable<Delegate> Handlers() =>
            new Delegate[] { OnGameInitialized, OnSaveLoaded, OnBeforeSave, OnAreaLoaded, OnTick, OnHitCalculation, OnBarterValidate }
                .Where(h => h != null).SelectMany(h => h.GetInvocationList());

        private static T Without<T>(T handlers, Predicate<Delegate> mod) where T : class
        {
            Delegate all = handlers as Delegate;
            if (all == null) return null;
            foreach (Delegate h in all.GetInvocationList())
                if (mod(h)) all = Delegate.Remove(all, h);
            return all as T;
        }

        internal static void RemoveHandlers(Predicate<Delegate> mod)
        {
            OnGameInitialized = Without(OnGameInitialized, mod);
            OnSaveLoaded = Without(OnSaveLoaded, mod);
            OnBeforeSave = Without(OnBeforeSave, mod);
            OnAreaLoaded = Without(OnAreaLoaded, mod);
            OnTick = Without(OnTick, mod);
            OnHitCalculation = Without(OnHitCalculation, mod);
            OnBarterValidate = Without(OnBarterValidate, mod);
        }

        // ---- where the events come from ----

        /// The loader's own per-frame work (hotkey, deferred disabling); runs before the mods' OnTick.
        /// <summary>Whether the game's window is the one in front. Check it before reading keys or the mouse in <see cref="OnTick"/>.</summary>
        public static bool IsInFront { get; private set; }
        internal static Action<bool> LoaderTick; // whether the game window is in front
        internal static Action LoaderInitialized;

        internal static void Install(Harmony harmony)
        {
            Type session = AccessTools.TypeByName("d6f"); // the game session service (cnk) is internal
            Patch(harmony, AccessTools.Method(typeof(tb), "Update", new[] { typeof(GameTime) }), null, nameof(AfterUpdate));
            Patch(harmony, AccessTools.Method(session, "arg", new[] { typeof(string), typeof(bool), typeof(bool) }), nameof(BeforeSave), null);
            Patch(harmony, AccessTools.Method(session, "ari", new[] { typeof(string), typeof(bool) }), nameof(BeforeLoad), null);
            Patch(harmony, AccessTools.Method(session, "arf", Type.EmptyTypes), nameof(BeforeNewGame), null);
            // The three hit chance calculations (melee, ranged, thrown/psi). Static, and they return an object.
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(euf)).Where(m => m.IsStatic && m.ReturnType == typeof(bg3)))
                Patch(harmony, m, null, nameof(AfterHitChance));
            // Barter: private b6o.c() is true when the offer holds something the merchant refuses.
            Patch(harmony, AccessTools.Method(typeof(b6o), "c", Type.EmptyTypes), null, nameof(AfterBarterCheck));
            if (ModWindow.Unavailable) return;
            try { harmony.Patch(AccessTools.Method(typeof(c4o), "b"), new HarmonyMethod(typeof(WindowCore), nameof(WindowCore.BeforeFrame))); }
            catch (Exception e) { LogFile.Error("Narrow buttons will miss their left edge: " + e.Message); }
        }

        private static void Patch(Harmony harmony, MethodBase target, string before, string after)
        {
            try
            {
                string problem = Hooks.Problem(target);
                if (problem != null) throw new Exception(problem);
                harmony.Patch(target, before == null ? null : new HarmonyMethod(typeof(GameEvents), before),
                    after == null ? null : new HarmonyMethod(typeof(GameEvents), after));
            }
            catch (Exception e) { LogFile.Error("Game event " + (before ?? after) + " is not available: " + e.Message); }
        }

        private static bool initialized;
        private static object lastGame, lastLocale;
        private static string loading;

        private static void AfterUpdate(tb __instance, GameTime __0)
        {
            try
            {
                cnk session = bpo.GetService<cnk>();
                if (!initialized)
                {
                    if (!(bpo.GetService<bcm>()?.aau() is a8k)) return;
                    initialized = true;
                    LoaderInitialized?.Invoke();
                    Raise(OnGameInitialized);
                }
                IsInFront = __instance.IsActive;
                try { LoaderTick?.Invoke(IsInFront); } catch (Exception e) { LogOnce("LoaderTick", e); }
                cyt game = session?.aqu();
                c1a locale = session?.aqw();
                if (game == null || game.v() == null) { lastGame = null; lastLocale = null; }
                else if (locale != null)
                {
                    bool newGame = !ReferenceEquals(game, lastGame), newLocale = !ReferenceEquals(locale, lastLocale);
                    lastGame = game;
                    lastLocale = locale;
                    if (newGame)
                    {
                        Raise(OnSaveLoaded, new SaveLoadedArgs { SaveName = loading, IsNewGame = loading == null });
                        loading = null;
                    }
                    if (newGame || newLocale) Raise(OnAreaLoaded, new AreaLoadedArgs { LocaleId = World.LocaleId });
                }
                Raise(OnTick, __0.ElapsedGameTime.TotalMilliseconds);
            }
            catch (Exception e) { LogOnce("AfterUpdate", e); }
        }

        private static void BeforeLoad(string __0) => loading = __0;
        private static void BeforeNewGame() => loading = null;
        private static void BeforeSave(string __0, bool __1) => Raise(OnBeforeSave, new BeforeSaveArgs { SaveName = __0, IsAreaTransition = __1 });

        private static void AfterHitChance(efk __0, efk __1, bg3 __result)
        {
            if (OnHitCalculation == null || __result == null) return;
            var args = new HitCalculationArgs { Attacker = Character.Of(__0), Defender = Character.Of(__1), Chance = __result.a };
            Raise(OnHitCalculation, args);
            if (args.Chance != __result.a) __result.a = Math.Max(0, Math.Min(1, args.Chance));
        }

        private static void AfterBarterCheck(b6o __instance, ref bool __result)
        {
            if (OnBarterValidate == null) return;
            BarterValidateArgs args;
            try
            {
                args = new BarterValidateArgs
                {
                    Merchant = Merchant.Of(R.Get<object>(typeof(b6o), __instance, "c") as dvp),
                    PlayerOffer = Item.List(R.Get<b3w>(typeof(b6o), __instance, "g").l()),
                    MerchantOffer = Item.List(R.Get<b3w>(typeof(b6o), __instance, "f").l()),
                    Allowed = !__result
                };
            }
            catch (Exception e) { LogOnce("AfterBarterCheck", e); return; }
            Raise(OnBarterValidate, args);
            __result = !args.Allowed;
        }

        private static readonly HashSet<string> logged = new HashSet<string>();
        private static void LogOnce(string where, Exception e) { if (logged.Add(where)) LogFile.Error(where + ": " + e); }
    }

    public sealed class SaveLoadedArgs
    {
        /// <summary>The save's name, null for a new game.</summary>
        public string SaveName { get; internal set; }
        public bool IsNewGame { get; internal set; }
    }

    public sealed class BeforeSaveArgs
    {
        public string SaveName { get; internal set; }
        /// <summary>True for the autosave the game writes when the player changes maps.</summary>
        public bool IsAreaTransition { get; internal set; }
    }

    public sealed class AreaLoadedArgs
    {
        public string LocaleId { get; internal set; }
    }

    public sealed class HitCalculationArgs
    {
        public Character Attacker { get; internal set; }
        /// <summary>Null when the attack has no character as its target.</summary>
        public Character Defender { get; internal set; }
        /// <summary>0 to 1. Changing it changes the chance shown and rolled.</summary>
        public double Chance { get; set; }
    }

    public sealed class BarterValidateArgs
    {
        public Merchant Merchant { get; internal set; }
        public IReadOnlyList<Item> PlayerOffer { get; internal set; }
        public IReadOnlyList<Item> MerchantOffer { get; internal set; }
        /// <summary>Whether the merchant accepts what the player offers. The values on both sides must match as well.</summary>
        public bool Allowed { get; set; }
    }
}
