# FortressCraft Phoenix · Quest Assistant

A native, client-side mod that shows the ingredients for a supported objective directly below the game's quest tracker. Each row compares what you carry with what one craft or machine cycle needs. Quest Assistant reads the game state; it does not change progression, inventory or saves.

![In-game Quest Assistant v0.1.1 showing nine Basic Conveyor Belts, no Tin Plates and no Copper Wire](docs/screenshots/FortressCraft%20Phoenix%20Quest%20Assistant.png)

*Actual in-game capture · v0.1.1 · Chapter 2, Conveyor Crafter · cropped from 3840 × 2160 gameplay.*

## Reading the HUD

- **Held / required:** green with a checkmark means enough for one cycle. Red means a shortage. A question mark means the count could not be resolved.
- **Machine inputs:** the pictured objective needs one Basic Conveyor Belt, one Tin Plate and one Copper Wire **per belt**. The game's own counter tracks mission progress. The HUD does not count items already supplied to the machine.
- **Crafting and placement:** when the objective matches a recipe, the panel shows its costs, not the cost of all remaining quest steps.
- **Native presentation:** the panel uses the game's item icons, follows the tracker and adjusts to the number of ingredients. Inventory counts refresh four times per second while the HUD is active.

## Compatibility and verification

| Component | Verified environment |
| --- | --- |
| Game | FortressCraft Phoenix 1.00d Early Access, Windows |
| Runtime | Unity 6000.2.7f2, Mono, UI Toolkit |
| Plugin | .NET Standard 2.1 · C# 9 · native mod loader |
| Display | 3840 × 2160, native mission panel scaling |

HUD rendering and the three pictured item icons are **confirmed in-game**. End-to-end quest progression and repeated world → MainMenu → world transitions still need final verification. Other builds, locales and display configurations have not been certified.

## Installation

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

Do not install into LocalLow, the Steam game directory or Workshop content. The numeric directory **1** matches the manifest version; **v0.1.1** is the source release tag.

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

## Known limitations

- Recognition uses English mission text, not a universal quest ID. Unrecognized tasks can yield no panel; overlapping names can select the wrong recipe.
- Machine supply has a specific Chapter 2 Conveyor Crafter rule. Other supply tasks are not treated as requests to craft the machine.
- A previous build logged an NGUI exception on returning to MainMenu. Its trigger remains unconfirmed; a clean application exit does not verify this transition.

## Version history

| Version | Changes |
| --- | --- |
| **v0.1.1** | Compact industrial panel, native atlas icons, live color-coded quantities, checkmarks and adaptive ingredient rows. |
| **v0.1.0** | Working UI Toolkit overlay, quest and recipe matching, inventory counts and Chapter 2 input handling. Local backup retained separately. |

For the loader contract, API notes, past defects and verification checklist, see [Native mod development notes](docs/native-modding.md).
