using System;
using System.Collections.Generic;

namespace InferSSD
{
    internal class QuestEngine
    {
        internal static bool IsFeed(string text) =>
            text.IndexOf("Feed ", StringComparison.OrdinalIgnoreCase) >= 0 ||
            text.IndexOf("Supply ", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static bool IsConveyorFeed(string text) => IsFeed(text) &&
            text.IndexOf("Basic Conveyor Belts, Tin Plates and Copper Wire into the Conveyor Crafter",
                StringComparison.OrdinalIgnoreCase) >= 0;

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
            internal readonly uint Required;
            internal Ingredient(CraftCost cost, string name, uint required)
            {
                Cost = cost;
                Name = name;
                Required = required;
            }

            internal int Count => Cost == null ? -1 : GetPlayerItemCount(Cost);
            internal bool Enough(int count) => count >= 0 && count >= Required;
        }

        // Only cache resolved costs for this world. Counts always come from the live bag.
        private string lastText;
        private Recipe cached;

        internal void Clear()
        {
            lastText = null;
            cached = null;
        }

        internal Recipe Describe(string text)
        {
            if (text == lastText && cached != null) return cached;
            var recipe = Resolve(text);
            if (recipe != null && !recipe.Rows.Exists(row => row.Cost == null))
            {
                lastText = text;
                cached = recipe;
            }
            return recipe;
        }

        private static Recipe Resolve(string text)
        {
            if (string.IsNullOrEmpty(text) || CraftData.mRecipesForSet == null) return null;
            if (IsFeed(text))
            {
                if (!IsConveyorFeed(text)) return null;
                // Default/Data/GenericAutoCrafter/ConveyorCrafter.xml: per output, not mission totals.
                var feed = new Recipe("Conveyor Crafter inputs (per belt):");
                feed.Rows.Add(Input("BasicConveyorBelt", "Basic Conveyor Belt"));
                feed.Rows.Add(Input("TinPlate", "Tin Plate"));
                feed.Rows.Add(Input("CopperWire", "Copper Wire"));
                return feed;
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
            if (best == null) return null;
            var result = new Recipe((best.CraftedName ?? best.CraftedKey) + " (per craft):");
            foreach (var cost in best.Costs)
                if (cost != null)
                    result.Rows.Add(new Ingredient(cost, cost.Name ?? cost.Key, cost.Amount));
            return result.Rows.Count == 0 ? null : result;
        }

        private static Ingredient Input(string key, string name)
        {
            foreach (var set in CraftData.mRecipesForSet.Values)
            {
                if (set == null) continue;
                foreach (var recipe in set)
                {
                    if (recipe?.Costs == null) continue;
                    foreach (var cost in recipe.Costs)
                        if (cost?.Key == key && (cost.ItemType >= 0 || cost.CubeType != 0))
                            return new Ingredient(cost, name, 1);
                }
            }
            return new Ingredient(null, name, 1);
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
