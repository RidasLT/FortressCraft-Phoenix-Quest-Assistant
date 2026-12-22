# FortressCraft Phoenix · Quest Assistant

A native, client-side mod that shows the ingredients for a supported objective in the bottom-right corner of the gameplay HUD. Since v0.1.4, supported machine production objectives also show the machine, the product and, where the quest names one, the destination, all with the game's own icons. Each row compares what you carry with the inputs needed for the remaining supported objective, or one craft when the remaining quantity is unknown. Quest Assistant reads the game state; it does not change progression, inventory or saves.

![Quest Assistant v0.1.2 promotional cover](docs/screenshots/FortressCraft%20Phoenix%20Quest%20Assistant.png)

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3860583670) · [Build from source](#build-and-stage) · [Run regression checks](#regression-checks)

## In-game screenshot

![In-game v0.1.2: Basic Conveyor Belt 9/5 in green, Tin Plate 2/5 and Copper Wire 1/5 in red](docs/screenshots/quest-assistant-v0.1.2.png)

*Actual in-game capture · v0.1.2 · Chapter 2, Conveyor Crafter · cropped from 3840 × 2160 gameplay. The rows and quantities are unchanged in later versions; since v0.1.3 the panel sits in the bottom-right corner rather than below the tracker, and since v0.1.4 this objective adds Insert into and Produce sections.*

## Reading the HUD

- **Held / required:** green with a checkmark means enough for the quantity in the heading. Red means a shortage. A question mark means the count could not be resolved.
- **Machine inputs:** the pictured objective needs one Basic Conveyor Belt, one Tin Plate and one Copper Wire **per belt**. In v0.1.2, 0/5 requires five of each and 2/5 requires three of each. This is the gross input cost of remaining production, not a count of materials in shared hoppers or already in flight.
- **Crafting and placement:** “quest: N to make” accounts for output per batch. Finished stock is credited for supported inventory and placement goals, not production counters. “per craft” is a single recipe, not a quest total.
- **Native presentation:** the panel uses the game's item icons. Its outer bottom border is aligned with the visible bottom border of the native hotbar frame, and it keeps the tracker's right margin. More ingredients grow the panel upward. Inventory counts refresh four times per second while the HUD is active.
- **Production chains (v0.1.4):** for a supported machine objective the panel shows four compact sections: **Required materials**, **Insert into** (the machine), **Collect** or **Produce** (the product) and **Destination**. Sections without data are omitted. *Collect N* counts the product in your inventory, as the mission itself checks it. *Produce N* uses the mission's own production counter (Chapter 2 belts). Without a reliable quantity the product row has no number and materials show one craft. Example: Copper Wire 3 / 20 → Coiler Plant → Copper Coil 0 / 20 → ServoMotor Maker.
- **Follows the hotbar:** since v0.1.3, the panel is shown only while the game shows its gameplay hotbar. It hides with the Material Scanner and other tools that hide the hotbar, during pause, screenshot mode and the block picker, and when the HUD is off. It returns with refreshed counts. No keys are read.

## Compatibility and verification

| Component | Verified environment |
| --- | --- |
| Game | FortressCraft Phoenix 1.00d Early Access, Windows |
| Runtime | Unity 6000.2.7f2, Mono, UI Toolkit |
| Plugin | .NET Standard 2.1 · C# 9 · native mod loader |
| Display | 3840 × 2160, native mission panel and hotbar scaling |

HUD rendering and the three pictured item icons are **confirmed in-game**. The owner tested v0.1.4 production chains in-game before release. In v0.1.3, the owner tested the bottom-right position, border alignment with the hotbar, and the Material Scanner hide/restore cycle at 3840 × 2160 before release. Other resolutions are covered by the offline layout checks only. End-to-end quest progression and repeated world → MainMenu → world transitions still need final verification. Other builds, locales and display configurations have not been certified.

## Installation

For Steam, subscribe to the Workshop item and enable Quest Assistant in Mods. Do not enable a local copy alongside the subscription. For manual installation, follow the steps below.

This is a source repository. [Build the plugin](#build-and-stage) first, or use an already built Quest Assistant DLL. The [package template](package/InferSSD.QuestAssistant/1/) contains the manifest only until you stage the DLL.

1. Close the game. For an upgrade, back up the existing mod folder **outside** the Mods directory.
2. Open `%LOCALAPPDATA%\ProjectorGames\FortressCraftPhoenix\Mods` in Explorer. Create the directory if needed.
3. Copy the staged `InferSSD.QuestAssistant` folder from `package` into that directory. The final layout must be:

```text
%LOCALAPPDATA%\ProjectorGames\FortressCraftPhoenix\Mods\
└── InferSSD.QuestAssistant\
    └── 1\
        ├── mod.config
        └── plugin_InferSSD.QuestAssistant.dll
```

4. Check that **Quest Assistant** is enabled in the Mods menu. Enter a world with a supported objective. The panel is hidden when no displayed objective resolves to ingredients.

Do not install into LocalLow, the Steam game directory or Workshop content. The numeric directory **1** matches the manifest version; **v0.1.4** is the source release tag.

## Build and stage

Use a .NET SDK with C# 9 and .NET Standard 2.1 support (verified with SDK 10.0.405) and your own installation of the game. Run PowerShell from the repository root. Set the game path to the directory containing `FortressCraftPhoenix_Data`; preserve any spaces in the actual folder name.

```powershell
$game = 'X:\Steam\steamapps\common\FortressCraft  Phoenix'
$stage = '.\package\InferSSD.QuestAssistant\1'
dotnet build .\QuestAssistant\QuestAssistant.csproj -c Release "-p:GamePath=$game"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Copy-Item .\QuestAssistant\mod.config "$stage\mod.config" -Force
Copy-Item .\build\QuestAssistant.dll "$stage\plugin_InferSSD.QuestAssistant.dll" -Force
```

This creates a two-file package without touching your installed mod. Only the plugin and manifest belong in it. Game assemblies and icon textures are read locally, not distributed.

### Deploy with PowerShell

As an alternative to copying the staged folder manually, close the game, back up any existing installation, then run in the same shell:

```powershell
$ErrorActionPreference = 'Stop'
if (Get-Process FortressCraftPhoenix -ErrorAction SilentlyContinue) { throw 'Close the game first' }
$dest = Join-Path $env:LOCALAPPDATA 'ProjectorGames\FortressCraftPhoenix\Mods\InferSSD.QuestAssistant\1'
New-Item -ItemType Directory -Force -Path $dest | Out-Null
foreach ($file in 'mod.config', 'plugin_InferSSD.QuestAssistant.dll') {
    Copy-Item -LiteralPath "$stage\$file" -Destination "$dest\$file" -Force
    if ((Get-FileHash "$stage\$file").Hash -ne (Get-FileHash "$dest\$file").Hash) {
        throw "Deployment mismatch: $file"
    }
}
```

### Removal and rollback

Close the game. Move only `InferSSD.QuestAssistant` out of the local Mods directory. To roll back, restore the previous mod folder in its place. No game files, worlds or other mods need to be changed.

## Regression checks

Run from the repository root in a fresh PowerShell 7.4+ process, with the game installed. Adjust the path to your installation:

```powershell
pwsh -NoProfile -File ./tests/QuestQuantities.ps1 -GamePath 'X:\Steam\steamapps\common\FortressCraft  Phoenix'
```

Expect `83 quest checks passed` (22 v0.1.3 cases + 61 v0.1.4 cases). The script compiles the shipped QuestEngine.cs and ProductionChain.cs with [NativeFixture.cs](tests/NativeFixture.cs), which links the installed items, terrain, recipe sets, auto-crafters and English mission text the way the game does, with a simulated inventory. Cases cover progress, inventory changes, completion, batch rounding, invalid quantities, production machine / product / destination resolution, target validation, multiple ingredients, unsupported and ambiguous objectives, quest transitions and resolution caching. These checks do not exercise rendering or scene changes.

Two optional inputs make the checks stricter. `-AtlasKeys` makes the icon checks require each key in the game's ResearchIconAtlas instead of only a native key. `-Baseline` adds one check (84 in total):

```powershell
# Native icon availability: list the ResearchIconAtlas keys once (pip install UnityPy), outside the repository.
python -I tests/AtlasKeys.py "$game\FortressCraftPhoenix_Data\data.unity3d" "$env:TEMP\atlas_keys.txt"
pwsh -NoProfile -File ./tests/QuestQuantities.ps1 -GamePath $game -AtlasKeys "$env:TEMP\atlas_keys.txt" `
    -Baseline .\path	o0.1.3\QuestEngine.cs   # e.g. from: git show v0.1.3:QuestAssistant/src/QuestEngine.cs
```

With `-Baseline`, every mission text that is not a production chain must give exactly the v0.1.3 rows and quantities.

HUD placement and visibility rules have a second script that needs no game files:

```powershell
pwsh -NoProfile -File ./tests/HudLayout.ps1
```

Expect 23 PASS lines. It compiles the shipped HudLayout.cs and covers border alignment at several resolutions, the frame inset under UI scaling, cross-panel conversion, rejection of a half-rebuilt hotbar layout, hotbar overlap, upward growth and downward shrinking with a fixed bottom edge, clamping, production-chain sections growing the panel upward, repeated scanner cycles, HUD/pause/screenshot states and world transitions. It simulates the game's HUD flags; it does not render the panel.

## Known limitations

This mod is in early development and may contain bugs. Unsupported objectives can show per-craft costs or no panel.

- Recognition reads the displayed mission text, not a quest ID. Only the English game data has been tested; other languages are not supported claims. Unrecognized tasks can yield no panel; overlapping names can select the wrong recipe.
- Quantity rules cover Chapter 2 belts and copper coils, Chapter 4 extractor motors and vein analysers, Chapter 6 lift controller blocks and Chapter 9 strike controller components. Unrecognized supply tasks do not imply crafting the machine.
- Production chains are recognized for 10 missions of the 1.00d language file: Chapter 2 copper coils, belts and tin stamping, iron pipes, crystal clocks, steel alloy bars, enriched coal, resin-infused coal, advanced machine blocks and high energy composite fuel. A chain needs the machine and its product or a fed ingredient named in the text; ambiguous texts keep the v0.1.3 display.
- Not recognized as chains: copper extrusion ("for wire" does not name the product), ore smelting ("a smelter" is not the native "Ore Smelter"), placing the Servomotor Maker and fuelling generators. The Manufacturing Plant is treated as a crafting station, not a chain machine.
- Only copper coils have a validated target (20, equal to the Servomotor Maker recipe cost) and only belts use a production counter. Other chains show one craft, even where the game checks a hidden amount (e.g. 32 Low Grade Steel Bars). Only the destination named in the text is shown; fuel burned in a Jet Turbine is not a recipe destination. Piped fluids and hopper contents are not counted; quantities are the player's inventory.
- At 2560 × 1440, 4:3 and 5:4, the scaled hotbar reaches under the panel. The panel then rests just above the hotbar instead of on its bottom border. The panel is also hidden whenever the game hides its hotbar, including during pause.
- A previous build logged an NGUI exception on returning to MainMenu. Its trigger remains unconfirmed; a clean application exit does not verify this transition.

## Version history

| Version | Changes |
| --- | --- |
| **v0.1.4** | Visual production chains: Required materials, Insert into, Collect/Produce and Destination with native icons, resolved from recipe sets, auto-crafters and terrain data. Validated targets only; inventory and production counters are distinguished. Mission analysis cached per text. Confirmed in-game by the owner. See [CHANGELOG](CHANGELOG.md). |
| **v0.1.3** | Bottom-right panel whose outer border aligns with the native hotbar frame, in UI-scaled units. Extra rows grow it upward. Visibility follows the native gameplay hotbar: Material Scanner, HUD off, pause. A half-rebuilt hotbar layout is ignored. Position, alignment and scanner behavior confirmed in-game at 3840 × 2160. |
| **v0.1.2** | Remaining quest requirements, automatic recalculation and whole-batch yields. Chapter 2 belt quantities and colors confirmed in-game. |
| **v0.1.1** | Compact industrial panel, native atlas icons, live color-coded quantities, checkmarks and adaptive ingredient rows. |
| **v0.1.0** | Working UI Toolkit overlay, quest and recipe matching, inventory counts and Chapter 2 input handling. Local backup retained separately. |

For the loader contract, API notes, past defects and verification checklist, see [Native mod development notes](docs/native-modding.md). Workshop updates follow [docs/workshop-publishing.md](docs/workshop-publishing.md).
