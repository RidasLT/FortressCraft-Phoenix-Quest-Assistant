# Native mod development notes · FortressCraft Phoenix 1.00d

For other mods, see the [modding knowledge index](modding-knowledge/README.md) for build-specific evidence, community examples and open questions.

These notes distinguish the behavior observed on Windows with Unity 6000.2.7f2 from assumptions that need retesting on a new game build. They describe the shipped source, not a replacement SDK. No game assemblies, extracted textures, decompiled code, player logs or save data are required in Git.

## Discovery and registration

- Use `%LOCALAPPDATA%\ProjectorGames\FortressCraftPhoenix\Mods\<AuthorId>.<ModName>\<integer version>\`. The dot in the ID matters. The verified example is [InferSSD.QuestAssistant/1](../package/InferSSD.QuestAssistant/1/). Do not substitute the older FortressCraft directory or the Unity log path.
- Place the XML `mod.config` and `plugin_InferSSD.QuestAssistant.dll` side by side. The folder ID, manifest Id and numeric Version must agree. Preserve the working manifest's field spelling. Version 1 is independent of the assembly version. The [source manifest](../QuestAssistant/mod.config) is authoritative; the package copy should be byte-identical.
- The native ModManager loads plugin assemblies, finds FortressCraftMod subclasses, adds them as components to its own object, and calls Register. A menu entry is not proof of registration, and registration is not proof of a visible HUD.
- [QuestAssistant.cs](../QuestAssistant/src/QuestAssistant.cs) returns ModRegistrationData and attaches one UIOverlay on non-batch clients. Do not make the shared loader object persistent or destroy it. Forward enable/disable to the owned component. Awake can run as soon as a component is attached, before world data exists.
- To diagnose locally, look in `%USERPROFILE%\AppData\LocalLow\ProjectorGames\FortressCraftPhoenix\Player.log` and `Player-prev.log`. Check for the versioned registration line, then a tracker/row-count line. A temporary wait for the mission document is normal. Keep logs private.

## UI and world ownership

[UIOverlay.cs](../QuestAssistant/src/UIOverlay.cs) uses one main-thread Update with a 0.25-second unscaled refresh interval. The loader also exposes LowFrequencyUpdate, but this implementation never uses it to touch Unity UI. Do not add a second refresh loop.

1. Require an active MissionManager.instance and WorldScript.mLocalPlayer. Wait for the inventory and the live UIDocument on **Mission Status (Toolkit)**. MissionManager creates this surface at runtime and can dispose of it on disable.
2. Read the mission-status → mission-stack hierarchy. MissionStatusView binds the displayed text to the message Label in each row. Skip hidden, collapsed and unmeasured rows. MissionManager.maMissions is useful for diagnostics but may include hidden or departing entries. Follow the displayed tracker rather than assuming that the highest priority entry is visible.
3. Use the first recognized visible recipe. Place the assistant below the lowest visible row using worldBound in **panel coordinates**. The observed 3840 × 2160 session used a 1920 × 1080 reference, height matching, and a tracker at x=1472, y=192, width=420, height=61.5. Do not multiply these coordinates by the display scale a second time.
4. Clone the tracker's PanelSettings, increment sortingOrder by one, and assign the clone to a separate UIDocument before activating its host. Set pickingMode to Ignore. Never add children to or modify the original tracker. [HudView.cs](../QuestAssistant/src/HudView.cs) retains rows, hides unused ones and draws only decorative geometry with Painter2D.
5. Hide the panel if there is no usable mission. On manager replacement, invalid world/player, loss of a bound document or disable, release the owned HUD and settings, forget tracker references and clear cached costs. Reacquire on the next valid world. Never destroy the game atlas, its textures, the original panel settings or the mission document.

## Recipe, inventory and icon paths

[QuestEngine.cs](../QuestAssistant/src/QuestEngine.cs) is the active resolver. The older [RecipeResolver.cs](../QuestAssistant/src/RecipeResolver.cs) remains in the preserved source but is not attached by Register. Do not rely on its filesystem search.

| Need | Verified approach |
| --- | --- |
| Craft or place | Search CraftData.mRecipesForSet values. Prefer the longest matching CraftedName, with CraftedKey as fallback. Read CraftCost entries from Costs. Amount is the amount per recipe, not a quest total. |
| Supply | Classify Feed/Supply before item matching. For the specific Chapter 2 objective, the local Default/Data/GenericAutoCrafter/ConveyorCrafter.xml defines one BasicConveyorBelt, one TinPlate and one CopperWire per RegularConveyorBelt. Since v0.1.2 the plugin uses the linked recipe from GenericAutoCrafterNew.mMachinesByKey["ConveyorCrafter"].Recipe. The Coiler recipe set supplies the separate Copper Coil objective. |
| Inventory | Read WorldScript.mLocalPlayer.mInventory. For ItemType ≥ 0 use GetItemCount(ItemType, false, false); otherwise for a nonzero CubeType use GetCubeTypeCountValue(CubeType, CubeValue). Cache resolved costs per world, never counts. Unknown counts display as ?, not zero. |
| Icon key | Use ItemManager.GetItemIcon(ItemType) for items, TerrainData.GetIconNameForValue(CubeType, CubeValue) for blocks. Check array bounds. A recipe key is not necessarily a sprite name. |
| Texture and UV | Load ResearchIconAtlas from the ResearchIconAtlas resource, as InventoryToolkitSurface does. Resolve the key, assign both texture and UV rectangle to a UI Toolkit Image and mark it dirty. The game can return a fallback for missing keys; verify actual icons visually. |

## Defects worth remembering

| Symptom | Evidence and resolution |
| --- | --- |
| Mod missing from menu | A bare QuestAssistant folder lacked the author separator. The dotted ID, numeric subfolder and plugin filename above are the working layout. |
| Data logged but HUD invisible | The old Canvas had inverted vertical offsets (−60 height in the installed binary, −65 in source). Logging also stopped after five refreshes by design. Switching to the game's native Toolkit surface resolved visibility; the geometry was not isolated as the sole cause. |
| Layout churn | Repeated creation/destruction and overlapping refresh callbacks risked layout rebuild failures. Keep a single retained view and update only changed counts. |
| Recipe lookup errors | A crafted output key need not be the recipe record key. Searching only maCraftData with the output key produced repeated misses. Search recipe sets by output instead. |
| Wrong supply recipe | Matching the first item in the instruction selected the belt's manufacturing costs. v0.1.1 showed one cycle. v0.1.2 scales the linked recipe by the remaining production counter. |
| MainMenu exception | Older logs showed ThreadWatchDog.Update → UIManager.SetInfoText → UILabel.ProcessText → UIRect → Component.get_transform. No Quest Assistant frame was present in that chain. This does not establish the underlying cause or exclude mod interaction. Do not suppress it or patch the game's labels. |

## v0.1.2 quantity rules

- MissionManager.StarterFactoryText formats the starter progress and target into the belt counter. ChapterManager.RecordStarterBelts credits produced stacks, not player inventory. The objective does not identify a specific crafter. GenericAutoCrafterNew.ResolveRecipeInputs can draw from belts, connected hoppers or storage ports. Never subtract an arbitrary nearby inventory or assume an in-flight payment belongs to this objective.
- Count only the remaining outputs. For inventory goals, deduct held outputs; for placement, deduct both placed progress and unplaced stock. Chapter 4 tracks Extractor_Motor and WaypointMachine value 1, despite the Phoenix-Class Extractors wording. The transmitter construction footprint is not a remaining counter.
- Multiply each cost by ceiling(outputs still needed / CraftedAmount). No remaining outputs hides the recipe. Unknown progress or yield shows one explicitly labelled craft. Regression checks in [QuestQuantities.ps1](../tests/QuestQuantities.ps1) use installed recipe/language XML and a simulated inventory, not Unity. Run with PowerShell 7 and -GamePath pointing to the game installation.

## v0.1.2 verification and distribution

The owner confirmed the [in-game result](screenshots/quest-assistant-v0.1.2.png): at 0/5, Basic Conveyor Belt 9/5 is sufficient, while Tin Plate 2/5 and Copper Wire 1/5 are short. Only this example has owner confirmation for the new calculation. The [22 offline checks](../README.md#regression-checks) exercise other cases with simulated state.

Update existing Workshop item 3860583670 for app 1038080, never create another entry for this mod. Keep WorkshopFileId.config in the parent of the numbered directory. Unlike a local installation, the Workshop content root is the contents of that directory: the manifest, renamed DLL and SteamPreview.png. Use the release name, not a test label. Keep visibility unchanged. The main preview and gallery are separate: replace existing gallery slots rather than appending stale duplicates. Keep each uploaded preview below 1 MB. Use only the mod DLL; its referenced assemblies ship with the game.

## Build, deploy and verify

Follow the [build and deployment steps](../README.md#build-and-stage). GamePath is the installation root, not its Managed directory. The project uses local references with Private=false. Stage only the renamed DLL and manifest. Compare hashes after copying: earlier working files differed from the installed binary.

The v0.1.1 session logged registration and three rows at 3840 × 2160. The [actual screenshot](screenshots/quest-assistant-v0.1.1.png) confirms the panel, icons and 9/1, 0/1, 0/1 states. An application quit was observed, not a complete MainMenu round trip.

For a future owner test: change a count across the requirement in both directions, complete the feed objective, check the next objective, then return to MainMenu, wait and re-enter a world. Check for duplicate or stale rows and compare exception stacks. If the earlier exception recurs, compare with only Quest Assistant disabled while keeping the other conditions fixed before assigning causality.
