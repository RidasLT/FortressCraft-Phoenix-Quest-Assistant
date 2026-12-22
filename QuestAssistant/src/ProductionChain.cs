using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace InferSSD
{
    // A native icon source. HudView tries the item sprite or block icon first, then Key (e.g. RecipeSet.Icon),
    // and keeps an empty slot when neither exists in the game's atlas. No Unity types, so tests compile it.
    internal struct IconRef
    {
        public int ItemType;
        public ushort CubeType, CubeValue;
        public string Key;

        internal static readonly IconRef None = new IconRef { ItemType = -1 };

        internal static IconRef Of(CraftCost cost) => cost == null ? None :
            new IconRef { ItemType = cost.ItemType, CubeType = cost.CubeType, CubeValue = cost.CubeValue };

        internal static IconRef Of(CraftData output) => output == null ? None :
            new IconRef { ItemType = output.CraftableItemType, CubeType = output.CraftableCubeType, CubeValue = output.CraftableCubeValue };

        internal static IconRef Block(TerrainDataEntry entry, TerrainDataValueEntry value, string key) =>
            entry == null ? new IconRef { ItemType = -1, Key = key } :
            new IconRef { ItemType = -1, CubeType = entry.CubeType, CubeValue = value?.Value ?? entry.DefaultValue, Key = key };

        internal bool SameEntity(IconRef other) =>
            ItemType >= 0 ? ItemType == other.ItemType :
            other.ItemType < 0 && CubeType != 0 && CubeType == other.CubeType && CubeValue == other.CubeValue;
    }

    // An automation machine with its native recipe list: a recipe set's MachineKey block, or a
    // GenericAutoCrafter, which has exactly one recipe.
    internal sealed class ProductionMachine
    {
        internal string Key, Name;
        internal string[] Aliases;
        internal IconRef Icon;
        internal List<CraftData> Recipes;
        internal bool SingleRecipe;
    }

    // "Feed X into machine M, make/collect product P [N of them for destination D]", built from native data.
    // The mission text only selects among native entities; every name, icon, amount and target comes from
    // CraftData, RecipeSet, GenericAutoCrafter and TerrainData. Any ambiguity returns null.
    internal sealed class ProductionChain
    {
        // The Manufacturing Plant is a crafting station, already covered by the v0.1.3 crafting path.
        internal const string CraftingStation = "Manufacturer";

        internal ProductionMachine Machine;
        internal CraftData Recipe;
        internal bool HasDestination;
        internal string DestinationName;
        internal IconRef DestinationIcon;
        // Set only when a number in the text equals the destination recipe's native cost for the product.
        internal int? Target;

        internal static ProductionChain Resolve(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || CraftData.mRecipesForSet == null) return null;
            var machines = Machines();
            if (machines.Count == 0) return null;

            var names = new List<string>();
            foreach (var m in machines)
            {
                names.AddRange(m.Aliases);
                foreach (var r in m.Recipes) AddNames(names, r);
            }
            foreach (var set in CraftData.mRecipesForSet.Values)
                if (set != null) foreach (var r in set) AddNames(names, r);
            var said = new Mentions(text, names);

            ProductionMachine machine = null;
            CraftData recipe = null;
            bool tie = false;
            int bestOutput = -1, bestInputs = -1;
            foreach (var m in machines)
            {
                bool named = false;
                foreach (var a in m.Aliases) named |= said.Has(a);
                if (!named) continue;
                foreach (var r in m.Recipes)
                {
                    if (!Valid(r)) continue;
                    int inputs = 0, feedOnly = 0;
                    foreach (var c in r.Costs)
                    {
                        if (!said.Has(c.Name)) continue;
                        inputs++;
                        if (!BuiltFrom(m, c)) feedOnly++;
                    }
                    int output = said.Has(r.CraftedName) ? 1 : 0;
                    // A recipe set needs its product and a fed ingredient named. A single-recipe machine is
                    // identified by the machine itself, so its product or an ingredient is enough, but an
                    // ingredient alone must not also be a build cost of the machine: "Build a Servomotor Maker
                    // with 20 Copper Coils" asks to craft the machine, not to feed it.
                    if (m.SingleRecipe ? output == 0 && feedOnly == 0 : output == 0 || inputs == 0) continue;
                    // Named product first, then more named ingredients. Equal candidates are ambiguous.
                    int cmp = output != bestOutput ? output.CompareTo(bestOutput) : inputs.CompareTo(bestInputs);
                    if (cmp > 0)
                    {
                        machine = m; recipe = r; tie = false;
                        bestOutput = output; bestInputs = inputs;
                    }
                    else if (cmp == 0 && r != recipe) tie = true;
                }
            }
            if (recipe == null || tie) return null;

            var chain = new ProductionChain { Machine = machine, Recipe = recipe };
            FindDestination(chain, said, machines, text);
            return chain;
        }

        private static void AddNames(List<string> names, CraftData r)
        {
            if (r == null) return;
            names.Add(r.CraftedName);
            if (r.Costs != null) foreach (var c in r.Costs) if (c != null) names.Add(c.Name);
        }

        internal static bool Valid(CraftData r)
        {
            if (r?.Costs == null || r.Costs.Count == 0 || string.IsNullOrWhiteSpace(r.CraftedName)) return false;
            foreach (var c in r.Costs) if (c == null || c.Amount == 0 || string.IsNullOrWhiteSpace(c.Name)) return false;
            return r.CraftableItemType >= 0 || r.CraftableCubeType != 0;
        }

        // A destination must be named in the text, be a different entity, and natively consume the product:
        // as a cost of the recipe that crafts it, or as an input of its own (single) recipe.
        private static void FindDestination(ProductionChain chain, Mentions said, List<ProductionMachine> machines, string text)
        {
            var product = IconRef.Of(chain.Recipe);
            var found = new Dictionary<string, Destination>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in CraftData.mRecipesForSet)
            {
                if (pair.Value == null) continue;
                foreach (var r in pair.Value)
                {
                    if (r == chain.Recipe || !Valid(r) || !said.Has(r.CraftedName) || IsMachine(chain.Machine, r)) continue;
                    var cost = Consumes(r, product);
                    if (cost == null || IconRef.Of(r).SameEntity(product)) continue;
                    var d = Get(found, r.CraftedKey, r.CraftedName, IconRef.Of(r));
                    d.CraftCost = Math.Max(d.CraftCost, cost.Amount);
                }
            }
            foreach (var m in machines)
            {
                if (m == chain.Machine || !m.SingleRecipe || m.Recipes.Count != 1) continue;
                bool named = false;
                foreach (var a in m.Aliases) named |= said.Has(a);
                if (named && Consumes(m.Recipes[0], product) != null) Get(found, m.Key, m.Name, m.Icon);
            }
            if (found.Count == 0) return;

            // A target is trusted only when the number written before the product equals a native cost.
            var numbers = new List<long>();
            foreach (int start in said.Starts(chain.Recipe.CraftedName))
            {
                var match = Regex.Match(text.Substring(0, start), @"(?<![\d.,])(\d{1,9})\s*$");
                if (match.Success) numbers.Add(long.Parse(match.Groups[1].Value));
            }
            Destination pick = null;
            int matches = 0;
            foreach (var d in found.Values)
                if (d.CraftCost > 0 && numbers.Contains(d.CraftCost)) { pick = d; matches++; }
            if (matches > 1) return;
            if (matches == 1 && pick.CraftCost <= int.MaxValue) chain.Target = (int)pick.CraftCost;
            else if (found.Count == 1) foreach (var d in found.Values) pick = d;
            else return;

            chain.HasDestination = true;
            chain.DestinationName = pick.Name;
            chain.DestinationIcon = pick.Icon;
        }

        private sealed class Destination
        {
            internal string Name;
            internal IconRef Icon;
            internal long CraftCost;
        }

        private static Destination Get(Dictionary<string, Destination> found, string key, string name, IconRef icon)
        {
            key = key ?? name;
            if (!found.TryGetValue(key, out var d))
            {
                d = new Destination { Name = name, Icon = icon };
                found[key] = d;
            }
            else if (icon.Key != null && d.Icon.Key == null) d.Icon.Key = icon.Key;
            return d;
        }

        private static bool IsMachine(ProductionMachine m, CraftData r) =>
            string.Equals(r.CraftedKey, m.Key, StringComparison.OrdinalIgnoreCase) ||
            (m.Icon.CubeType != 0 && IconRef.Of(r).SameEntity(m.Icon));

        // True when a recipe that builds the machine itself takes this cost.
        private static bool BuiltFrom(ProductionMachine m, CraftCost cost)
        {
            var ingredient = IconRef.Of(cost);
            foreach (var set in CraftData.mRecipesForSet.Values)
            {
                if (set == null) continue;
                foreach (var r in set)
                    if (r != null && IsMachine(m, r) && Consumes(r, ingredient) != null) return true;
            }
            return false;
        }

        private static CraftCost Consumes(CraftData r, IconRef product)
        {
            if (r?.Costs == null) return null;
            foreach (var c in r.Costs) if (c != null && c.Amount > 0 && IconRef.Of(c).SameEntity(product)) return c;
            return null;
        }

        internal static List<ProductionMachine> Machines()
        {
            var list = new List<ProductionMachine>();
            if (CraftData.mRecipeSets != null)
            {
                foreach (var set in CraftData.mRecipeSets)
                {
                    if (set == null || string.IsNullOrEmpty(set.Id) || string.IsNullOrEmpty(set.MachineKey) ||
                        string.Equals(set.Id, CraftingStation, StringComparison.OrdinalIgnoreCase) ||
                        !CraftData.mRecipesForSet.TryGetValue(set.Id, out var recipes) || recipes == null || recipes.Count == 0)
                        continue;
                    TerrainData.GetCubeByKey(set.MachineKey, out var entry, out var value);
                    string name = value?.Name ?? entry?.Name ?? set.Name;
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    list.Add(new ProductionMachine
                    {
                        Key = set.MachineKey,
                        Name = name,
                        Aliases = Aliases(name, set.Name),
                        Icon = IconRef.Block(entry, value, set.Icon),
                        Recipes = recipes,
                    });
                }
            }
            var crafters = GenericAutoCrafterNew.mMachinesByKey;
            if (crafters != null)
            {
                foreach (var pair in crafters)
                {
                    var d = pair.Value;
                    // Optional-ingredient machines accept any one of their costs: not a list of requirements.
                    if (d?.Recipe == null || d.OptionalIngredients || string.IsNullOrEmpty(d.Value)) continue;
                    TerrainData.GetCubeByKey(d.Value, out var entry, out var value);
                    if (entry == null) continue;
                    string name = value?.Name ?? entry.Name ?? d.FriendlyName;
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    list.Add(new ProductionMachine
                    {
                        Key = d.Value,
                        Name = name,
                        Aliases = Aliases(name, d.FriendlyName),
                        Icon = IconRef.Block(entry, value, null),
                        Recipes = new List<CraftData> { d.Recipe },
                        SingleRecipe = true,
                    });
                }
            }
            return list;
        }

        private static string[] Aliases(string name, string other) =>
            string.IsNullOrWhiteSpace(other) || string.Equals(name, other, StringComparison.OrdinalIgnoreCase)
                ? new[] { name } : new[] { name, other };
    }

    // Whole-word, case-insensitive occurrences of native names in a mission text (an optional plural 's').
    // An occurrence inside a longer named occurrence does not count: "Advanced Machine Block" inside
    // "Advanced Machine Block Assembler", "Extrusion Plant" inside "Pipe Extrusion Plant".
    internal sealed class Mentions
    {
        private readonly Dictionary<string, List<int>> starts = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<int> NoStarts = new List<int>();

        internal Mentions(string text, IEnumerable<string> names)
        {
            var raw = new List<(int Start, int End, string Name)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                if (string.IsNullOrWhiteSpace(name) || !seen.Add(name)) continue;
                for (int i = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); i >= 0;
                     i = text.IndexOf(name, i + 1, StringComparison.OrdinalIgnoreCase))
                {
                    if (i > 0 && char.IsLetterOrDigit(text[i - 1])) continue;
                    int end = i + name.Length;
                    if (end < text.Length && text[end] == 's') end++;
                    if (end < text.Length && char.IsLetterOrDigit(text[end])) continue;
                    raw.Add((i, end, name));
                }
            }
            foreach (var r in raw)
            {
                bool inside = false;
                foreach (var o in raw)
                    if (o.Start <= r.Start && o.End >= r.End && o.End - o.Start > r.End - r.Start) { inside = true; break; }
                if (inside) continue;
                if (!starts.TryGetValue(r.Name, out var list)) starts[r.Name] = list = new List<int>();
                list.Add(r.Start);
            }
        }

        internal bool Has(string name) => !string.IsNullOrWhiteSpace(name) && starts.ContainsKey(name);
        internal List<int> Starts(string name) =>
            !string.IsNullOrWhiteSpace(name) && starts.TryGetValue(name, out var list) ? list : NoStarts;
    }
}
