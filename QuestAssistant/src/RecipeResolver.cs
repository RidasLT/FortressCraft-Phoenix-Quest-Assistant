using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using UnityEngine;

namespace InferSSD
{
    public class RecipeResolver : MonoBehaviour
    {
        private Dictionary<string, List<RecipeIngredient>> _recipeCache;
        private bool _isInitialized;
        private string _gamePath;
        private const string RECIPE_DIR = "Default/Data";

        public void Awake()
        {
            Debug.Log("[RecipeResolver] Awake() called");
            Initialize();
        }

        private void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }
            Debug.Log("[RecipeResolver] Initializing...");

            _gamePath = FindGamePath();
            Debug.LogFormat("[RecipeResolver] Game path: {0}", _gamePath ?? "<not found>");

            _recipeCache = new Dictionary<string, List<RecipeIngredient>>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(_gamePath))
            {
                LoadRecipes();
                Debug.LogFormat("[RecipeResolver] XML recipes loaded: {0} entries", _recipeCache.Count);
            }
            else
            {
                Debug.LogWarning("[RecipeResolver] Game path not found, using runtime CraftData only");
            }

            _isInitialized = true;
        }

        private string FindGamePath()
        {
            var assemblyLocation = GetType().Assembly.Location;
            var dir = Path.GetDirectoryName(assemblyLocation);

            Debug.LogFormat("[RecipeResolver] Assembly location: {0}", assemblyLocation);

            if (dir != null)
            {
                var possiblePaths = new[] { dir, Path.Combine(dir, ".."), Path.Combine(dir, "..\\..") };

                foreach (var path in possiblePaths)
                {
                    var dataPath = Path.Combine(path, "FortressCraftPhoenix_Data");
                    var exists = Directory.Exists(dataPath);
                    Debug.LogFormat("[RecipeResolver] Checking: {0} -> DataExists={1}", path, exists);
                    if (exists)
                    {
                        return path;
                    }
                }
            }

            return null;
        }

        private void LoadRecipes()
        {
            if (string.IsNullOrEmpty(_gamePath))
            {
                return;
            }

            var recipeFiles = new[]
            {
                "ManufacturerRecipes.xml",
                "SmelterRecipes.xml",
                "BlastFurnaceRecipes.xml",
                "RefineryRecipes.xml",
                "StamperRecipes.xml",
                "ExtruderRecipes.xml",
                "PipeExtruderRecipes.xml",
                "CoilerRecipes.xml",
                "PCBAssemblerRecipes.xml",
                "ResearchAssemblerRecipes.xml"
            };

            foreach (var recipeFile in recipeFiles)
            {
                var filePath = Path.Combine(_gamePath, RECIPE_DIR, recipeFile);
                if (File.Exists(filePath))
                {
                    ParseRecipeFile(filePath);
                }
            }
        }

        private void ParseRecipeFile(string filePath)
        {
            try
            {
                var doc = XDocument.Load(filePath);
                var craftDataElements = doc.Descendants("CraftData");

                foreach (var craftData in craftDataElements)
                {
                    var craftedKey = craftData.Element("CraftedKey")?.Value;
                    var costs = craftData.Descendants("CraftCost").ToList();

                    if (!string.IsNullOrEmpty(craftedKey) && costs.Count > 0)
                    {
                        var ingredients = new List<RecipeIngredient>();

                        foreach (var cost in costs)
                        {
                            var key = cost.Element("Key")?.Value;
                            var amount = cost.Element("Amount")?.Value;

                            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(amount))
                            {
                                if (int.TryParse(amount, out var amountValue))
                                {
                                    ingredients.Add(new RecipeIngredient
                                    {
                                        ItemKey = key,
                                        Amount = amountValue
                                    });
                                }
                            }
                        }

                        if (ingredients.Count > 0)
                        {
                            _recipeCache[craftedKey] = ingredients;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RecipeResolver] Failed to parse {filePath}: {ex.Message}");
            }
        }

        public List<RecipeIngredient> ResolveRecipe(string itemKey)
        {
            Initialize();

            // Try cache first
            if (_recipeCache.TryGetValue(itemKey, out var cachedIngredients))
            {
                return cachedIngredients;
            }

            // Fallback: try runtime CraftData
            return ResolveFromRuntime(itemKey);
        }

        private List<RecipeIngredient> ResolveFromRuntime(string itemKey)
        {
            try
            {
                var craftDataType = typeof(CraftData);
                var maCraftDataField = craftDataType.GetField("maCraftData", BindingFlags.Public | BindingFlags.Static);
                var allRecipes = maCraftDataField?.GetValue(null) as System.Collections.IList;

                if (allRecipes != null)
                {
                    foreach (var obj in allRecipes)
                    {
                        var recipe = obj as CraftData;
                        if (recipe != null && string.Equals(recipe.CraftedKey, itemKey, StringComparison.OrdinalIgnoreCase))
                        {
                            var ingredients = new List<RecipeIngredient>();

                            if (recipe.Costs != null)
                            {
                                foreach (var cost in recipe.Costs)
                                {
                                    if (cost != null && !string.IsNullOrEmpty(cost.Key))
                                    {
                                        ingredients.Add(new RecipeIngredient
                                        {
                                            ItemKey = cost.Key,
                                            Amount = (int)cost.Amount
                                        });
                                    }
                                }
                            }

                            if (ingredients.Count > 0)
                            {
                                _recipeCache[itemKey] = ingredients;
                                return ingredients;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RecipeResolver] Runtime lookup failed for {itemKey}: {ex.Message}");
            }

            return new List<RecipeIngredient>();
        }
    }

    public class RecipeIngredient
    {
        public string ItemKey { get; set; }
        public int Amount { get; set; }
    }
}
