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
            internal Recipe(string title) => Title = title;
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
                var inventory = WorldScript.mLocalPlayer.mInventory;
                int held = Source.CraftableItemType >= 0
                    ? inventory.GetItemCount(Source.CraftableItemType, false, false)
                    : Source.CraftableCubeType != 0
                        ? inventory.GetCubeTypeCountValue(Source.CraftableCubeType, Source.CraftableCubeValue)
                        : -1;
                return held < 0 ? null : Math.Max(0, Remaining.Value - held);
            }
        }

        private string lastText;
        private Objective objective;
        private Recipe cached;
        private int? lastToMake;

        internal void Clear()
        {
            lastText = null;
            objective = null;
            cached = null;
            lastToMake = null;
        }

        internal Recipe Describe(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || CraftData.mRecipesForSet == null) return null;
            if (text != lastText || objective == null)
            {
                Clear();
                objective = Resolve(text);
                if (objective?.Source?.Costs == null || objective.Source.Costs.Count == 0)
                {
                    objective = null;
                    return null;
                }
                lastText = text;
            }

            int? toMake = objective.ToMake();
            if (toMake == 0) return null;
            if (cached != null && lastToMake == toMake) return cached;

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
            lastToMake = toMake;
            return cached = result;
        }

        // Only interpret the counter attached to a verified mission phrase. Never
        // multiply by chapter numbers, dimensions, ingredient counts or unrelated ratios.
        private static int? Progress(string text, string marker, bool parenthesized)
        {
            int i = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            string tail = text.Substring(i + marker.Length);
            var match = Regex.Match(tail, parenthesized
                ? @"^\s*\(\s*([0-9]+)\s*/\s*([0-9]+)\s*\)\.?\s*$"
                : @"^\s*([0-9]+)\s*/\s*([0-9]+)\.?\s*$");
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int done) ||
                !int.TryParse(match.Groups[2].Value, out int total) || total <= 0 || done > total)
                return null;
            return total - done;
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
                return new Objective(machine.Recipe, "Conveyor Crafter inputs",
                    Progress(text, feed + ". Belts:", false));
            }
            if (text.Contains("Feed Copper Wire into a Coiler Plant. Collect 20 Copper Coils for a Servomotor Maker.", StringComparison.OrdinalIgnoreCase))
                return new Objective(ByKey("copper coil", "Coiler"), "Copper Coils", 20, true);
            if (IsFeed(text)) return null;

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

        private static int GetPlayerItemCount(CraftCost cost)
        {
            var inventory = WorldScript.mLocalPlayer.mInventory;
            if (cost.ItemType >= 0) return inventory.GetItemCount(cost.ItemType, false, false);
            if (cost.CubeType != 0) return inventory.GetCubeTypeCountValue(cost.CubeType, cost.CubeValue);
            return -1;
        }
    }
}
