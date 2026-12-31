using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailLoader.SDK
{
    /// <summary>An item (stack) in someone's bag, a store or on its own.</summary>
    public sealed class Item
    {
        internal readonly coh I;
        private Item(coh i) { I = i; }
        internal static Item Of(coh i) => i == null ? null : new Item(i);
        internal static List<Item> List(dbi container) => container == null ? new List<Item>() : container.z2().Where(i => i != null).Select(Of).ToList();

        /// <summary>The game's own object (class "Item" in <see cref="GameTypes"/>).</summary>
        public object Raw => I;
        public override bool Equals(object o) => o is Item x && ReferenceEquals(x.I, I);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(I);

        /// <summary>Makes an item from the game's library, e.g. "currency\\StygianCoin" (a file under data\rules\items
        /// without its extension). <paramref name="quality"/> only counts for crafting components that have one.</summary>
        public static Item Create(string path, int count = 1, int quality = 0)
        {
            coh i = ez2.a(path) ?? throw new ArgumentException("there is no item \"" + path + "\" (a file under data\\rules\\items, without .item)");
            if (count > 1) i.Stacks = count;
            if (quality > 0 && i is fv part && part.TypedDefinition != null && part.TypedDefinition.h() > 0) part.QualityLevel = quality;
            return new Item(i);
        }

        /// New items from JSON files.
        internal static IEnumerable<string> Added = Enumerable.Empty<string>();

        /// <summary>The paths of all library items, new ones from JSON files included.</summary>
        public static IReadOnlyList<string> AllPaths()
        {
            string root = Path.GetFullPath(Path.Combine(bpo.GetServiceOrThrow<d67>().lf(), d5x.ai));
            return Directory.GetFiles(root, "*.item", SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1, f.Length - root.Length - 1 - ".item".Length)).Concat(Added).ToList();
        }

        public ItemDefinition Definition => I.Definition == null ? null : new ItemDefinition(I.Definition);
        public string Name => I.Definition?.az();
        public int Count { get => I.Stacks; set => I.Stacks = Math.Max(1, value); }
        /// <summary>Weight of the whole stack.</summary>
        public double Weight => I.Weight;
        /// <summary>Base value of the whole stack.</summary>
        public int Value => I.ItemValue;
        public double Durability => I.Durability;
        public int MaxDurability => I.MaxDurability;
    }

    /// <summary>What all items of one kind share. Library definitions are shared by every item made from them and only
    /// live in memory: saves store the item's path, so changes are gone without the mod.</summary>
    public sealed class ItemDefinition
    {
        private readonly bk3 d;
        internal ItemDefinition(bk3 d) { this.d = d; }

        /// <summary>The shared library definition of an item path, or null.</summary>
        public static ItemDefinition Get(string path) { bk3 d = ez2.b(path); return d == null ? null : new ItemDefinition(d); }

        /// <summary>The game's own object (class "ItemDefinition" in <see cref="GameTypes"/>).</summary>
        public object Raw => d;
        public string Name { get => d.az(); set => d.g(value); }
        public string Description { get => d.a0(); set => d.i(value); }
        /// <summary>The code quests and stores know the item by, e.g. "currency.sc".</summary>
        public string Code => d.a5();
        public double Weight { get => d.a4(); set => d.h(Math.Max(0, value)); }
        public double? BaseValue { get => d.bf(); set => d.b(value); }
        public int StackLimit { get => d.be(); set => d.f(Math.Max(1, value)); }
        public int Level => d.a8();
        /// <summary>Every saved value, by the keys JSON patches use ("weight", "WI:AP"...).</summary>
        public IReadOnlyDictionary<string, object> Fields() => SavedValues.All(d);
    }
}
