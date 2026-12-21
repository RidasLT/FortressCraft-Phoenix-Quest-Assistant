# FortressCraft Phoenix · Quest Assistant

A native, client-side mod that shows the ingredients for a supported objective in the bottom-right corner of the gameplay HUD. Each row compares what you carry with the inputs needed for the remaining supported objective, or one craft when the remaining quantity is unknown. Quest Assistant reads the game state; it does not change progression, inventory or saves.

![Quest Assistant v0.1.2 promotional cover](docs/screenshots/FortressCraft%20Phoenix%20Quest%20Assistant.png)

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3860583670) · [Build from source](#build-and-stage) · [Run regression checks](#regression-checks)

## In-game screenshot

![In-game v0.1.2: Basic Conveyor Belt 9/5 in green, Tin Plate 2/5 and Copper Wire 1/5 in red](docs/screenshots/quest-assistant-v0.1.2.png)

*Actual in-game capture · v0.1.2 · Chapter 2, Conveyor Crafter · cropped from 3840 × 2160 gameplay. The rows and quantities are unchanged in v0.1.3; since v0.1.3 the panel sits in the bottom-right corner rather than below the tracker.*

## Reading the HUD

- **Held / required:** green with a checkmark means enough for the quantity in the heading. Red means a shortage. A question mark means the count could not be resolved.
- **Machine inputs:** the pictured objective needs one Basic Conveyor Belt, one Tin Plate and one Copper Wire **per belt**. In v0.1.2, 0/5 requires five of each and 2/5 requires three of each. This is the gross input cost of remaining production, not a count of materials in shared hoppers or already in flight.
- **Crafting and placement:** “quest: N to make” accounts for output per batch. Finished stock is credited for supported inventory and placement goals, not production counters. “per craft” is a single recipe, not a quest total.
- **Native presentation:** the panel uses the game's item icons. Its outer bottom border is aligned with the visible bottom border of the native hotbar frame, and it keeps the tracker's right margin. More ingredients grow the panel upward. Inventory counts refresh four times per second while the HUD is active.
- **Follows the hotbar:** since v0.1.3, the panel is shown only while the game shows its gameplay hotbar. It hides with the Material Scanner and other tools that hide the hotbar, during pause, screenshot mode and the block picker, and when the HUD is off. It returns with refreshed counts. No keys are read.

## Compatibility and verification

| Component | Verified environment |
| --- | --- |
| Game | FortressCraft Phoenix 1.00d Early Access, Windows |
| Runtime | Unity 6000.2.7f2, Mono, UI Toolkit |
| Plugin | .NET Standard 2.1 · C# 9 · native mod loader |
| Display | 3840 × 2160, native mission panel and hotbar scaling |

HUD rendering and the three pictured item icons are **confirmed in-game**. In v0.1.3, the owner tested the bottom-right position, border alignment with the hotbar, and the Material Scanner hide/restore cycle at 3840 × 2160 before release. Other resolutions are covered by the offline layout checks only. End-to-end quest progression and repeated world → MainMenu → world transitions still need final verification. Other builds, locales and display configurations have not been certified.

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

Do not install into LocalLow, the Steam game directory or Workshop content. The numeric directory **1** matches the manifest version; **v0.1.3** is the source release tag.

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

Expect 22 PASS lines. The script compiles the actual quantity resolver against simulated inventory and machine interfaces. It reads the installed English mission and recipe XML without starting Unity. Cases cover progress, inventory changes, completion, batch rounding and missing or invalid quantities. These checks do not exercise rendering or scene changes.

HUD placement and visibility rules have a second script that needs no game files:

```powershell
pwsh -NoProfile -File ./tests/HudLayout.ps1
```

Expect 18 PASS lines. It compiles the shipped HudLayout.cs and covers border alignment at several resolutions, the frame inset under UI scaling, cross-panel conversion, rejection of a half-rebuilt hotbar layout, hotbar overlap, upward growth and downward shrinking with a fixed bottom edge, clamping, repeated scanner cycles, HUD/pause/screenshot states and world transitions. It simulates the game's HUD flags; it does not render the panel.

## Known limitations

This mod is in early development and may contain bugs. Unsupported objectives can show per-craft costs or no panel.

- Recognition uses English mission text, not a universal quest ID. Unrecognized tasks can yield no panel; overlapping names can select the wrong recipe.
- Quantity rules cover Chapter 2 belts and copper coils, Chapter 4 extractor motors and vein analysers, Chapter 6 lift controller blocks and Chapter 9 strike controller components. Unrecognized supply tasks do not imply crafting the machine.
- At 2560 × 1440, 4:3 and 5:4, the scaled hotbar reaches under the panel. The panel then rests just above the hotbar instead of on its bottom border. The panel is also hidden whenever the game hides its hotbar, including during pause.
- A previous build logged an NGUI exception on returning to MainMenu. Its trigger remains unconfirmed; a clean application exit does not verify this transition.

## Version history

| Version | Changes |
| --- | --- |
| **v0.1.3** | Bottom-right panel whose outer border aligns with the native hotbar frame, in UI-scaled units. Extra rows grow it upward. Visibility follows the native gameplay hotbar: Material Scanner, HUD off, pause. A half-rebuilt hotbar layout is ignored. Position, alignment and scanner behavior confirmed in-game at 3840 × 2160. |
| **v0.1.2** | Remaining quest requirements, automatic recalculation and whole-batch yields. Chapter 2 belt quantities and colors confirmed in-game. |
| **v0.1.1** | Compact industrial panel, native atlas icons, live color-coded quantities, checkmarks and adaptive ingredient rows. |
| **v0.1.0** | Working UI Toolkit overlay, quest and recipe matching, inventory counts and Chapter 2 input handling. Local backup retained separately. |

For the loader contract, API notes, past defects and verification checklist, see [Native mod development notes](docs/native-modding.md).
