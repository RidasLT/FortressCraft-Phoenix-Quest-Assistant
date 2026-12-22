using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace InferSSD
{
    internal class QuestEngine
    {
        internal static bool IsFeed(string text) =>
            text.IndexOf("Feed ", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.IndexOf("Supply ", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static bool Matches(string text, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            int i = text.IndexOf(name, StringComparison.OrdinalIgnoreCase);
            if (i < 0 || (i > 0 && char.IsLetterOrDigit(text[i-1]))) return false;
            int end = i + name.Length;
            if (end < text.Length && text[end] == 's') end++;
            return end == text.Length || !char.IsLetterOrDigit(text[end]);
        }

        internal sealed class Recipe
        {
            internal readonly string Title;
            internal readonly List<Ingredient> Rows = new List<Ingredient>();
            // Production chain sections; Machine is null for a plain crafting objective (v0.1.3 layout).
            internal Stage Machine, Destination;
            internal Product Output;
            internal string Scope;
            internal Recipe(string title) => Title = title;
        }

        // A machine or destination: a native name and icon, no quantity.
        internal sealed class Stage
        {
            internal readonly string Name;
            internal readonly IconRef Icon;
            internal Stage(string name, IconRef icon)
            {
                Name = name;
                Icon = icon;
            }
        }

        // The chain's product. Target < 0: the game gives no reliable quantity, so none is shown.
        // FromCounter: progress comes from the mission's own counter (produced items), not the inventory.
        internal sealed class Product
        {
            internal readonly string Name;
            internal readonly IconRef Icon;
            internal readonly long Target;
            internal readonly bool FromCounter;
            private readonly CraftData source;
            private readonly int done;

            internal Product(CraftData source, long target, bool fromCounter, int done)
            {
                this.source = source;
                Name = source.CraftedName ?? source.CraftedKey;
                Icon = IconRef.Of(source);
                Target = target;
                FromCounter = fromCounter;
                this.done = done;
            }

            internal int Count => Target < 0 ? -1 : FromCounter ? done : Held(source);
            internal bool Enough(int count) => Target >= 0 && count >= 0 && count >= Target;
        }

        internal sealed class Ingredient
        {
            internal readonly CraftCost Cost;
            internal readonly string Name;
            internal readonly long Required;
            internal Ingredient(CraftCost cost, string name, long required)
            {
                Cost = cost;
                Name = name;
                Required = required;
            }

            internal IconRef Icon => IconRef.Of(Cost);
            internal int Count => Cost == null ? -1 : GetPlayerItemCount(Cost);
            internal bool Enough(int count) => count >= 0 && count >= Required;
        }

        // An objective can count production, placement or inventory. Only the latter
        // two can credit finished items still held by the player.
        private sealed class Objective
        {
            internal readonly CraftData Source;
            internal readonly string Name;
            internal readonly int? Remaining;
            internal readonly bool CreditInventory;
            internal ProductionChain Chain;
            // Mission counter (done / total) when the objective has one, e.g. "Belts: 2/5".
            internal int? Done, Total;

            internal Objective(CraftData source, string name, int? remaining = null, bool creditInventory = false)
            {
                Source = source;
                Name = name;
                Remaining = remaining;
                CreditInventory = creditInventory;
            }

            internal int? ToMake()
            {
                if (!Remaining.HasValue || Source.CraftedAmount <= 0) return null;
                if (!CreditInventory) return Remaining;
                int held = Held(Source);
                return held < 0 ? null : Math.Max(0, Remaining.Value - held);
            }
        }

        // One entry per mission text, negative results included, so a tick never re-resolves a text it has
        // already seen (v0.1.3 re-scanned every recipe for each unsupported row on every refresh).
        private sealed class Entry
        {
            internal Objective Objective;
            internal Recipe Cached;
            internal int? LastToMake;
        }

        private const int MaxEntries = 32;
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        // Number of mission texts resolved against native data since construction (diagnostics and tests).
        internal int Resolutions { get; private set; }

        internal void Clear() => entries.Clear();

        internal Recipe Describe(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || CraftData.mRecipesForSet == null) return null;
            if (!entries.TryGetValue(text, out var entry))
            {
                if (entries.Count >= MaxEntries) entries.Clear();
                Resolutions++;
                var resolved = Resolve(text);
                if (resolved?.Source?.Costs == null || resolved.Source.Costs.Count == 0) resolved = null;
                entries[text] = entry = new Entry { Objective = resolved };
            }
            var objective = entry.Objective;
            if (objective == null) return null;

            int? toMake = objective.ToMake();
            if (toMake == 0) return null;
            if (entry.Cached != null && entry.LastToMake == toMake) return entry.Cached;

            // Round up whole crafts once, not each ingredient. Use 64-bit arithmetic
            // for multi-output recipes and large uint cost amounts.
            var source = objective.Source;
            long crafts = toMake.HasValue ? 1L + (toMake.Value - 1L) / source.CraftedAmount : 1L;
            string scope = toMake.HasValue ? $"quest: {toMake.Value} to make" : "per craft";
            var result = new Recipe($"{objective.Name} ({scope}):");
            foreach (var cost in source.Costs)
            {
                if (cost == null || cost.Amount == 0) return null;
                result.Rows.Add(new Ingredient(cost, cost.Name ?? cost.Key, cost.Amount * crafts));
            }
            var chain = objective.Chain;
            if (chain != null)
            {
                result.Scope = toMake.HasValue ? $"{toMake.Value} to make" : "per craft";
                result.Machine = new Stage(chain.Machine.Name, chain.Machine.Icon);
                result.Output = objective.Total.HasValue
                    ? new Product(source, objective.Total.Value, true, objective.Done ?? 0)
                    : new Product(source, objective.Remaining.HasValue && objective.CreditInventory ? objective.Remaining.Value : -1, false, 0);
                if (chain.HasDestination) result.Destination = new Stage(chain.DestinationName, chain.DestinationIcon);
            }
            entry.LastToMake = toMake;
            return entry.Cached = result;
        }

        // Only interpret the counter attached to a verified mission phrase. Never
        // multiply by chapter numbers, dimensions, ingredient counts or unrelated ratios.
        private static int? Progress(string text, string marker, bool parenthesized) =>
            Progress(text, marker, parenthesized, out int done, out int total) ? total - done : (int?)null;

        private static bool Progress(string text, string marker, bool parenthesized, out int done, out int total)
        {
            done = total = 0;
            int i = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return false;
            string tail = text.Substring(i + marker.Length);
            var match = Regex.Match(tail, parenthesized
                ? @"^\s*\(\s*([0-9]+)\s*/\s*([0-9]+)\s*\)\.?\s*$"
                : @"^\s*([0-9]+)\s*/\s*([0-9]+)\.?\s*$");
            return match.Success && int.TryParse(match.Groups[1].Value, out done) &&
                int.TryParse(match.Groups[2].Value, out total) && total > 0 && done <= total;
        }

        private static CraftData ByKey(string key, string set = "Manufacturer")
        {
            if (!CraftData.mRecipesForSet.TryGetValue(set, out var recipes) || recipes == null) return null;
            return recipes.Find(r => r?.Key == key);
        }

        private static Objective Resolve(string text)
        {
            const string feed = "Feed Basic Conveyor Belts, Tin Plates and Copper Wire into the Conveyor Crafter";
            const string extractors = "Build and place Phoenix-Class Extractors";
            const string analysers = "Build and place Vein Analysers";
            if (text.Contains(feed, StringComparison.OrdinalIgnoreCase))
            {
                // RecordStarterBelts credits produced output across machines. No
                // unique hopper or in-flight payment is identified by this mission.
                if (!GenericAutoCrafterNew.mMachinesByKey.TryGetValue("ConveyorCrafter", out var machine) ||
                    machine?.Recipe?.CraftedKey != "RegularConveyorBelt" || machine.OptionalIngredients)
                    return null;
                var belts = new Objective(machine.Recipe, "Conveyor Crafter inputs", Progress(text, feed + ". Belts:", false));
                if (Progress(text, feed + ". Belts:", false, out int done, out int total))
                {
                    belts.Done = done;
                    belts.Total = total;
                }
                // The generic resolver must reach the same native recipe; otherwise keep the v0.1.3 rows only.
                var chain = ProductionChain.Resolve(text);
                if (chain?.Recipe == machine.Recipe) belts.Chain = chain;
                return belts;
            }

            // Chapter 4 actually counts placed Extractor_Motor and WaypointMachine
            // value 1. The first label is NOT the OreExtractor_Key recipe.
            if (text.Contains(extractors, StringComparison.OrdinalIgnoreCase))
                return new Objective(ByKey("BasicExtractorMotor_Recipe"), "Basic Extractor Motor",
                    Progress(text, extractors, true), true);
            if (text.Contains(analysers, StringComparison.OrdinalIgnoreCase))
                return new Objective(ByKey("VeinAnalyser"), "Vein Analyser",
                    Progress(text, analysers, true), true);
            if (text.Contains("Craft 9 Cargo Lift Controller blocks.", StringComparison.OrdinalIgnoreCase))
                return new Objective(ByKey("CargoLiftControllerPlacement"), "Cargo Lift Controller", 9, true);
            if (text.Contains("Make enough transmitter components for an Orbital Strike Controller", StringComparison.OrdinalIgnoreCase))
            {
                var cost = ByKey("Orbital Strike Controller")?.Costs?.Find(c => c?.Key == "OrbitalEnergyTransmitterPlacement");
                int? target = null;
                if (cost != null && cost.Amount > 0 && cost.Amount <= int.MaxValue &&
                    text.EndsWith("(" + cost.Amount.ToString("N0", CultureInfo.CurrentCulture) + " needed).", StringComparison.Ordinal))
                    target = (int)cost.Amount;
                return new Objective(ByKey("Orbital Energy Transmitter Component"), "Transmitter components", target, true);
            }

            // Machine production objectives, e.g. "Feed Copper Wire into a Coiler Plant. Collect 20 Copper Coils
            // for a Servomotor Maker." Everything shown comes from native data. A target exists only when the
            // quest number equals the destination recipe's native cost, and is then counted in the inventory
            // (MissionManager.StarterServoText tests GetItemCount(CopperCoil) < 20 for this example).
            var production = ProductionChain.Resolve(text);
            if (production != null)
            {
                var r = production.Recipe;
                return new Objective(r, r.CraftedName ?? r.CraftedKey, production.Target, production.Target.HasValue)
                    { Chain = production };
            }
            if (IsFeed(text)) return null;

            CraftData best = null;
            int length = 0;
            foreach (var set in CraftData.mRecipesForSet.Values)
            {
                if (set == null) continue;
                foreach (var recipe in set)
                {
                    if (recipe?.Costs == null) continue;
                    var name = recipe.CraftedName;
                    if (Matches(text, name) && name.Length > length)
                    {
                        best = recipe;
                        length = name.Length;
                    }
                    else if (best == null && Matches(text, recipe.CraftedKey)) best = recipe;
                }
            }
            return best == null ? null : new Objective(best, best.CraftedName ?? best.CraftedKey);
        }

        // Inventory count of a recipe's output; -1 when the output is neither an item nor a block.
        private static int Held(CraftData source)
        {
            var inventory = WorldScript.mLocalPlayer.mInventory;
            return source.CraftableItemType >= 0
                ? inventory.GetItemCount(source.CraftableItemType, false, false)
                : source.CraftableCubeType != 0
                    ? inventory.GetCubeTypeCountValue(source.CraftableCubeType, source.CraftableCubeValue)
                    : -1;
        }

        private static int GetPlayerItemCount(CraftCost cost)
        {
            var inventory = WorldScript.mLocalPlayer.mInventory;
            if (cost.ItemType >= 0) return inventory.GetItemCount(cost.ItemType, false, false);
            if (cost.CubeType != 0) return inventory.GetCubeTypeCountValue(cost.CubeType, cost.CubeValue);
            return -1;
        }
    }
}
