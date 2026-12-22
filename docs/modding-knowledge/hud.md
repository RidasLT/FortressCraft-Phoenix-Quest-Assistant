# UI Toolkit, icons and quest progression

[Evidence key and build](README.md) · [Our detailed field notes](../native-modding.md) · [Community pinned recipes](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/pinned-recipes.md) and [implementation](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/pinned-recipes-plugin/PinnedRecipesPlugin.cs)

## Choose the surface and own its lifetime

**COMMUNITY REPORTED** — The pinned-recipes plugin polls for UIDocuments at half-second intervals, locates mission-stack and attaches its panel to the existing root. It also inserts controls into Handbook article-content and removes its additions from the hierarchy. This shows useful discovery points, not a guarantee of stable element names.

**VERIFIED IN-GAME** — Our [v0.1.2 screenshot](../screenshots/quest-assistant-v0.1.2.png) shows a separate panel below the tracker with original icons and colored quantities. In a recorded 3840 × 2160 session, panel reference size was 1920 × 1080 and tracker bounds were (1472, 192, 420, 61.5). These are observations, not positioning constants.

**VERIFIED STATIC** — [UIOverlay](../../QuestAssistant/src/UIOverlay.cs) uses one main-thread Update throttled to 0.25 seconds unscaled. Require MissionManager.instance, local player, inventory and a live Mission Status (Toolkit) document. Follow mission-status → mission-stack → visible, measured message labels. `maMissions` can include departing or hidden entries. Resolve the first supported visible objective, but anchor below the lowest visible row. Use worldBound directly with matching panel settings; do not double the coordinates at 4K.

**VERIFIED STATIC** — Clone PanelSettings, increment sortingOrder, assign before activating the owned document and ignore picking. [HudView](../../QuestAssistant/src/HudView.cs) retains rows and uses Painter2D for decoration. Hide unused rows; avoid rebuilding the tree per tick. On disable, manager replacement, invalid world or document loss, release only owned resources and clear references and cached costs. Rebind on the next valid world. Never destroy the game's document, settings or textures.

**VERIFIED STATIC** — The native gameplay hotbar's visibility is `UIManager.HotBarShown && UIManager.HudShown && !CamDetail.mbPrepareForScreenshot && !BlockSelectPanel.activeInHierarchy`. HotbarPanelScript applies it to the shortcut-screen root of "Hotbar (Toolkit)". HotBarShown comes from UI rules: tools such as the Material Scanner set `HideHotBar` through the "Weapon" rule. The HotBar object is deactivated while hidden, and its Toolkit document is disposed and rebuilt, so rebind it rather than caching it. The hotbar and tracker panels scale differently; convert through normalized panel coordinates. The visible border is inset from the hotbar box by the 9-slice frame art, at slice × slice-scale × hotbar scale. See [v0.1.3 HUD anchor and visibility](../native-modding.md#v013-hud-anchor-and-visibility). **VERIFIED IN-GAME** — owner test at 3840 × 2160: bottom-right position, border alignment and Material Scanner hide/restore. **UNVERIFIED** — other resolutions in-game, and repeated MainMenu round trips.

## Icons

**VERIFIED STATIC** — Use `ItemManager.GetItemIcon` for item IDs and `TerrainData.GetIconNameForValue` for cube/value pairs. For recipes inspect `CraftData.GetIconName` and `GetIconColor`. Resolve through `ResearchIconAtlas.Resolve` as in InventoryToolkitSurface. Set both the texture and UV rectangle on the Toolkit Image and invalidate its display. A NoIcon fallback is not a successful match.

**VERIFIED STATIC** — A narrower alternative to importing a new atlas exists. `ModManager.LoadBlockPreviewIconData` indexes `BlockPreview/*.png` under the loaded mod directory by case-insensitive basename. A collision can replace an entry. `ConvertBlockPreviewIconsToTextures` decodes the images with LoadImage. Resolution checks these before atlas entries and uses the full UV rectangle (0,0,1,1). Namespace keys, not just filenames in different folders.

**VERIFIED STATIC** — `ResearchIconAtlas.Resolve` substitutes the NoIcon rectangle for an unknown key, so a resolved texture is not proof of a match. Test membership in `atlas.Entries` (public) or `ModManager.mBlockPreviewTexturesByKey` first. Machine blocks of the Ore Smelter, Refinery and Blast Furnace sets have no IconName of their own and default to the block name; `RecipeSet.Icon` is the native alternative the Handbook uses. Quest Assistant v0.1.4 tries the item/block key, then RecipeSet.Icon, then leaves the slot empty. The atlas entry list can be read from data.unity3d with [tests/AtlasKeys.py](../../tests/AtlasKeys.py).

**UNVERIFIED** — Test a unique key, missing key and reload in each target window. This lookup does not prove arbitrary sprites, terrain faces or every menu accepts custom images.

## Progress, recipes and inventory

**VERIFIED STATIC** — [QuestEngine](../../QuestAssistant/src/QuestEngine.cs) distinguishes supplying a machine from crafting its first named input. For Chapter 2 use `GenericAutoCrafterNew.mMachinesByKey["ConveyorCrafter"].Recipe` and compare with `Default/Data/GenericAutoCrafter/ConveyorCrafter.xml`. `MissionManager.StarterFactoryText` formats progress; `ChapterManager.RecordStarterBelts` credits production. `ResolveRecipeInputs` permits external sources. No unique feeder is identified, so do not subtract arbitrary hopper contents.

**VERIFIED STATIC** — For inventory objectives deduct owned outputs; for placement distinguish already placed progress from stock still available. Chapter 4 uses Extractor_Motor and WaypointMachine value 1 despite the display wording. A construction footprint is not a progress counter. For known positive yield multiply each cost by `ceil(remaining outputs / CraftedAmount)`; hide at zero. With uncertain progress or yield label a single craft, or omit an unknown recipe.

**VERIFIED STATIC** — Read `WorldScript.mLocalPlayer.mInventory`. For nonnegative ItemType use `GetItemCount(id, false, false)`; for nonzero CubeType use `GetCubeTypeCountValue(type, value)`. Cache linked costs per world, not inventory numbers. Unknown is not zero.

**VERIFIED STATIC** — Missions have no data definition: MissionManager composes `MISSION_*` strings in code and tests progress there. For machine objectives, derive machine, product, destination and target from RecipeSet.MachineKey, GenericAutoCrafter entries and recipe costs, and trust a quest number only when it equals a native cost. See [v0.1.4 production chains](../native-modding.md#v014-production-chains).

**VERIFIED IN-GAME** — At 0/5 the owner saw Basic Conveyor Belt 9/5 green, Tin Plate 2/5 and Copper Wire 1/5 red. The older 9/1 was a correct single cycle but wrong quest denominator. **UNVERIFIED** — all other progression branches, localization variants and attribution of in-flight materials.
