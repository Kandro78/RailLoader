using System;
using System.Collections.Generic;
using System.Linq;
using TimelapseVertigo.Rules.Characters;

namespace RailLoader.SDK
{
    public enum BaseAbility { Strength, Dexterity, Agility, Constitution, Perception, Will, Intelligence }

    public enum Skill
    {
        Guns, Throwing, Crossbows, Melee, HeavyGuns, Dodge, Evasion, Stealth, Hacking, Lockpicking, Pickpocketing, Traps,
        Mechanics, Electronics, Chemistry, Biology, Tailoring, ThoughtControl, Psychokinesis, Metathermics,
        TemporalManipulation, Persuasion, Intimidation, Mercantile
    }

    /// <summary>Any character: the player, NPCs, creatures.</summary>
    public class Character
    {
        internal readonly efk C;
        internal Character(efk c) { C = c; }
        internal static Character Of(efk c) => c == null ? null : c is e3q p ? new Player(p) : new Character(c);

        /// <summary>The game's own object (class "Character" in <see cref="GameTypes"/>).</summary>
        public object Raw => C;

        public override bool Equals(object o) => o is Character x && ReferenceEquals(x.C, C);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(C);

        public string Name => C.Name;
        public int Level => C.Level;
        public bool IsPlayer => C is e3q;
        public bool IsDead => C.Dead;
        /// <summary>Whether this character's combat timer is running. For turn mode use World.InCombat.</summary>
        public bool IsInCombat => C.IsInCombat;
        public string FactionId => C.FactionId;

        public float Health { get => C.Defense.q().zo(); set => C.Defense.q().zp(Clamp(value, C.Defense.q().zm())); }
        public float MaxHealth => C.Defense.q().zm();
        /// <summary>0 for characters without psi.</summary>
        public float Psi { get => C.Offense.aa()?.zo() ?? 0; set => C.Offense.aa()?.zp(Clamp(value, C.Offense.aa().zm())); }
        public float MaxPsi => C.Offense.aa()?.zm() ?? 0;
        private static float Clamp(float v, float max) => Math.Max(0, Math.Min(max, v));

        // The game's attribute and skill classes are found by their names, which SDK and game share.
        private Stat<int> Stat(BaseAbility a) => (Stat<int>)C.BaseAbilities.a(e5j.a(a.ToString()));
        private Stat<int> Stat(Skill s) => (Stat<int>)(object)C.Skills.a(e5j.a(s.ToString()));

        /// <summary>An attribute: the base value, or with <paramref name="modified"/> including gear and effects.</summary>
        public int Get(BaseAbility a, bool modified = false) { var s = Stat(a); return s == null ? 0 : modified ? s.g() : s.f(); }
        /// <summary>A skill (0 if the character lacks it, e.g. a DLC skill): the base value, or including gear and effects.</summary>
        public int Get(Skill k, bool modified = false) { var s = Stat(k); return s == null ? 0 : modified ? s.g() : s.f(); }
        /// <summary>Sets the base value of an attribute.</summary>
        public void Set(BaseAbility a, int value) { Stat(a)?.a(Math.Max(1, value)); Recalculate(); }
        /// <summary>Sets the base value of a skill.</summary>
        public void Set(Skill k, int value) { Stat(k)?.a(Math.Max(0, value)); Recalculate(); }

        /// <summary>Works out health, resistances and the other derived values again. The setters here already do it.</summary>
        public void Recalculate() => C.bl();

        // ---- feats ----

        /// <summary>Names of the feats the character has.</summary>
        public IReadOnlyList<string> Feats => C.Feats.Select(f => f.Name).ToList();
        public bool HasFeat(string name) => C.Feats.a(SDK.Feats.Get(name));
        /// <summary>Gives a feat without asking for its requirements. False if the character already has it.</summary>
        public bool AddFeat(string name) { bool ok = C.Feats.d(SDK.Feats.Get(name).GetType()); if (ok) Recalculate(); return ok; }
        public bool RemoveFeat(string name) { bool ok = C.Feats.b(SDK.Feats.Get(name).GetType()); if (ok) Recalculate(); return ok; }

        // ---- cooldowns ----

        /// <summary>Running cooldowns: the game's ability name and what is left, in the game's own time units.</summary>
        public IReadOnlyDictionary<string, double> Cooldowns => C.Cooldowns.b().ToDictionary(x => x.Key, x => R.Get<double>(x.Value, "a"));
        public void ClearCooldowns() => C.Cooldowns.b().Clear();
        public bool ClearCooldown(string name) => C.Cooldowns.a(name);

        // ---- inventory ----

        /// <summary>What the character carries, without worn items.</summary>
        public IReadOnlyList<Item> Items => Item.List(C.Bag);
        /// <summary>What the character wears and holds.</summary>
        public IReadOnlyList<Item> Equipment => C.Gear.i().Where(i => i != null).Select(Item.Of).ToList();
        public void Give(Item item) => C.Bag.z3(item.I);
        /// <summary>Takes a carried item away (the whole stack). False if the character doesn't carry it.</summary>
        public bool Take(Item item) => C.Bag.z5(item.I);
    }

    /// <summary>The player character.</summary>
    public sealed class Player : Character
    {
        private readonly e3q p;
        internal Player(e3q p) : base(p) { this.p = p; }

        /// <summary>The player, or null while no game is loaded.</summary>
        public static Player Current
        {
            get { au2 p = World.Game?.v(); return p == null ? null : new Player(p); }
        }

        public int Experience => p.i();
        /// <summary>Grants experience the way quests do, with the game's level-up message.</summary>
        public void GiveExperience(int amount) => GameCalls.Award(amount);

        public int AttributePoints { get => p.g(); set => p.b(Math.Max(0, value)); }
        public int SkillPoints { get => p.h(); set => p.d(Math.Max(0, value)); }
        public int FeatPoints { get => p.j(); set => p.f(Math.Max(0, value)); }
        public int SpecializationPoints { get => p.f(); set => p.a(Math.Max(0, value)); }
    }

    /// <summary>The game's feats.</summary>
    public static class Feats
    {
        /// <summary>Names of all feats, as used by <see cref="Character.AddFeat"/> and in JSON patches.</summary>
        public static IReadOnlyList<string> Names => ck.b().Where(f => f != null).Select(f => f.Name).OrderBy(n => n).ToList();

        public static bool Exists(string name) => Find(name) != null;

        internal static ai8 Find(string name) => ck.b().FirstOrDefault(f => f != null && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
        internal static ai8 Get(string name) => Find(name) ?? throw new ArgumentException("there is no feat \"" + name + "\" (see Feats.Names)");
    }
}
