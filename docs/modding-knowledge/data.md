# Recipes, blocks and ore

[Evidence key and build](README.md) · [MaddoScientisto's XML guide](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/fortresscraft-phoenix-modding.md)

## Recipes and manufacturing

**VERIFIED STATIC** — Follow `CraftData.LoadEntries`, then `LinkEntries`. The installed `Default/Data/RecipeSets.xml` lists 11 sets, including Manufacturer, Coiler, Smelter and Stamper. Unlike the guide's restriction to stock sets, this loader also reads each mod's `Xml/RecipeSets.xml` as a list of RecipeSet records. It adds previously unseen IDs, not replacements for existing IDs. Inspect `Id`, `Name`, `FileName`, `Icon` and `MachineKey`. For each set it loads the stock file if present and looks for `Xml/<FileName>` in mods.

**UNVERIFIED** — A new ID passing this merge does not show that a window or machine enumerates it. Trace a consumer of `mRecipesForSet` before designing a new station. For an existing station, target its existing filename instead.

**VERIFIED STATIC** — Recipe files use `ArrayOfCraftData/CraftData` (OverrideCraftData). Use a unique dotted `Key` outside the reserved Example namespace for a new recipe. `CraftedKey` identifies the output, not the record. Inputs live under `Costs/CraftCost` with Key and Amount. After linking, distinguish ItemType from CubeType plus CubeValue. Searching only `maCraftData` (Manufacturer) by output missed real recipes in Quest Assistant.

**VERIFIED STATIC** — For a patch, match the original record key and use `IsOverride`. The existing-record path applies `ApplyOverrides` or removes the record if `Delete` is set. A missing override target does not create a recipe. Check the final linked entry, not just XML deserialization.

**COMMUNITY REPORTED** — The [five-second plant investigation](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/company-manufacturing-plant-5s-analysis.md) and [recipe patch](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/company-plant-5s/1/Xml/ManufacturerRecipes.xml) use a solar recipe time of 0.5.

**VERIFIED STATIC** — In TerrainData the company plant is value 2. `ManufacturingPlant.CraftWorkRate` scales that variant by 0.1, others by 1, before the speed multiplier. At unit multiplier, 0.5 work / 0.1 rate gives 5 seconds; specifying 5 gives 50. A shared recipe change also affects other consumers. **UNVERIFIED** — elapsed time with power interruptions, upgrades or different modules.

## Blocks and terrain

**VERIFIED STATIC** — `TerrainData.LoadEntries` reads `Xml/TerrainData.xml` as OverrideTerrainDataEntry records under `ArrayOfTerrainDataEntry/TerrainDataEntry`; variants use `Values/ValueEntry`. Use namespaced keys and let `AddNewCubeType` / `AddNewCubeValue` allocate IDs. An ordinary duplicate is not an override. Review `IsOverride` and `removeTags` before changing a stock entry. Keep terrain sheets (`Textures/terrain-diffuse.png` and `terrain-normal.png`) distinct from [UI icons](hud.md#icons).

**COMMUNITY REPORTED** — The [crate definition](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/storage-crates/1/Xml/TerrainData.xml) is a useful example of variant data. Crafting and placing a block did not make it interactive. Treat `hasEntity` as a declaration, not an implementation; see [handlers](machines.md).

## Ore generation

**VERIFIED STATIC** — `ModManager.LoadModXmlOres` reads `Xml/Ores.xml` as an array of `ModCustomOreGenerationParams`. CubeKey, if supplied, takes precedence over CubeNum via `mModMappings.CubesByKey`; a missing key skips the entry. Supply both depth bounds, nonzero Zoom and, when IsStretched, nonzero ZoomH. Field defaults include OreRange 250, OreDensity 1280, ProbabilityScalar 300 and OreMin −1200. These are not recommended ranges or percentages.

**VERIFIED STATIC** — The code path `ModRegistrationData.RegisterOreGeneration` calls `BiomeLayer.AddNewOre` directly. The latter reads the nullable MinDepth, MaxDepth and CubeNum values. Resolve the numeric ID and validate them first; do not assume XML key resolution runs here. Choose one registration path.

**UNVERIFIED** — Confirm the serializer root (candidate: `ArrayOfModCustomOreGenerationParams`), depth convention and distribution with a minimal fixture in a disposable new world. Compare identical seeds with and without the mod; sample several depths. Do not promise retroactive generation or safe removal from existing saves.
