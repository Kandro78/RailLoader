using System;
using System.Collections.Generic;
using System.Linq;

namespace RailLoader.SDK
{
    /// <summary>The loaded game's world: clock, maps, characters.</summary>
    public static class World
    {
        internal static cyt Game => bpo.GetService<cnk>()?.aqu();
        private static cyt NeedGame => Game ?? throw new InvalidOperationException("no game is loaded");
        internal static c1a Zone => bpo.GetService<cnk>()?.aqw();

        /// <summary>The game clock, counted from the start of the story. Zero without a loaded game.</summary>
        public static TimeSpan Time => Game?.p() ?? TimeSpan.Zero;
        /// <summary>Time spent playing this character.</summary>
        public static TimeSpan PlayTime => Game?.o() ?? TimeSpan.Zero;
        /// <summary>Moves the game clock forward.</summary>
        public static void AdvanceTime(TimeSpan by)
        {
            if (by < TimeSpan.Zero) throw new ArgumentException("the clock only goes forward");
            NeedGame.a(NeedGame.p() + by);
        }

        /// <summary>True during turn-based combat.</summary>
        public static bool InCombat => dz6.e();

        /// <summary>Id of the map the player is on, or null.</summary>
        public static string LocaleId => Game?.c()?.b();

        /// <summary>Every map of the game: id and display name.</summary>
        public static IReadOnlyDictionary<string, string> Locales =>
            bpo.GetServiceOrThrow<cnk>().aq0().a().Where(l => l != null).GroupBy(l => l.Id).ToDictionary(g => g.Key, g => string.IsNullOrEmpty(g.First().Name) ? g.Key : g.First().Name);

        /// <summary>Whether the player has been on a map.</summary>
        public static bool HasVisited(string localeId) => NeedGame.z().TryGetValue(localeId, out alg info) && info != null && info.a;

        /// <summary>Sends the player to a map's default entrance, with the usual autosave.</summary>
        public static void Teleport(string localeId)
        {
            if (!Locales.ContainsKey(localeId)) throw new ArgumentException("there is no locale \"" + localeId + "\" (see World.Locales)");
            _ = NeedGame;
            bpo.GetService<ps>()?.ang(A_0: true);
            a0l.a(new c2w(localeId, null));
        }

        internal static IEnumerable<c5x> Entities()
        {
            c1a zone = Zone;
            if (zone == null) yield break;
            foreach (aud area in zone.Areas)
                foreach (b0b e in area.Entities.ToList())
                    if (e is c5x c) yield return c;
        }

        internal static efk CharacterOf(c5x e)
        {
            object holder = R.Get<object>(typeof(c5x), e, "h");
            return holder == null ? null : R.Get<amc>(holder.GetType(), holder, "b")?.aa();
        }

        /// <summary>All characters on the loaded map.</summary>
        public static IReadOnlyList<Character> Characters =>
            Entities().Select(CharacterOf).Where(c => c != null).Select(Character.Of).ToList();
    }

    /// <summary>The game's hidden developer console.</summary>
    public static class DevConsole
    {
        /// <summary>Names of all commands.</summary>
        public static IReadOnlyList<string> Commands { get { bdg.c(); return bdg.e().SelectMany(c => c.Commands).ToList(); } }

        /// <summary>Runs a console command, e.g. "godmode true". Throws if the first word is no command.</summary>
        public static void Run(string command)
        {
            bdg.c(); // builds the command list on first use
            string name = (command ?? "").Trim().Split(' ')[0];
            if (!Commands.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("there is no console command \"" + name + "\" (see DevConsole.Commands)");
            bdg.c(command);
        }
    }

    /// <summary>A trader on the loaded map.</summary>
    public sealed class Merchant
    {
        private readonly dvp m;
        private Merchant(dvp m) { this.m = m; }
        internal static Merchant Of(dvp m) => m == null ? null : new Merchant(m);

        /// <summary>The living traders on the loaded map.</summary>
        public static IReadOnlyList<Merchant> All =>
            World.Entities().Where(e => World.CharacterOf(e) is efk c && !c.Dead).Select(e => Of(e.GetAspect<dvp>())).Where(x => x != null).ToList();

        /// <summary>The game's own object (class "Merchant" in <see cref="GameTypes"/>).</summary>
        public object Raw => m;
        public Character Character => Character.Of(m.ap9());
        public string Name => m.ap9()?.Name;
        /// <summary>Id of the store file that decides the stock.</summary>
        public string StoreId => m.g();
        /// <summary>What is for sale. Empty until the store was opened or restocked once.</summary>
        public IReadOnlyList<Item> Stock => Item.List(m.ap7());
        /// <summary>Fresh stock and money, as after the restock time.</summary>
        public void Restock() => m.aqc(A_0: true);
        /// <summary>Whether the merchant currently accepts this whole stack on its own. Check after opening
        /// the store or restocking. Other offered stacks can use up the same demand. Barter hooks may override it.</summary>
        public bool Buys(Item item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            var stack = item.I;
            if (stack.ItemValue <= 0 || !m.aqe(stack)) return false;
            // Match the barter window's category and quantity checks without consuming demand.
            var definition = stack.Definition;
            var category = definition.bi();
            if (category == a0.b || m.aqa()?.Contains(definition.a5()) == true) return true;
            var demand = m.aqb();
            return demand != null && demand.TryGetValue(category, out int limit)
                && (limit == -1 || stack.Stacks <= limit);
        }
        /// <summary>Codes of what the merchant takes as money, e.g. "currency.sc".</summary>
        public IReadOnlyList<string> Currencies => m.aqa() ?? new List<string>();
        /// <summary>Coins the merchant has.</summary>
        public int Money => Stock.Where(i => i.Definition != null && Currencies.Contains(i.Definition.Code)).Sum(i => i.Count);
        /// <summary>Puts an item into the store, coins included.</summary>
        public void AddStock(Item item) => (m.ap7() ?? throw new InvalidOperationException("the store is empty: call Restock first")).z3(item.I);

        /// <summary>Opens the barter window with this merchant, wherever they stand.</summary>
        public bool OpenBarter()
        {
            b0b self = World.Game?.v()?.b();
            return self != null && bpo.GetServiceOrThrow<ps>().amw(self, m.a8());
        }
    }
}
