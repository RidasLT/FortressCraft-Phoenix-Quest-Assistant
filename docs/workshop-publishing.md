# Publishing a Workshop update

Quest Assistant has one Steam Workshop item: **3860583670** for app **1038080** (FortressCraft Phoenix). Every release updates that item. Never create a new one. Publishing needs the owner's explicit approval after an in-game test of the exact DLL.

The tool in [tools/WorkshopUpdate](../tools/WorkshopUpdate/) talks to the running, logged-in Steam client through the game's own Steamworks.NET and `steam_api64.dll`. It uses no credentials, tokens or passwords and stores none. It updates only the **content** and **description**, with a **change note**. It never calls CreateItem, SetItemTitle, SetItemVisibility, SetItemTags, SetItemPreview or any gallery API, so title, visibility, tags, cover and gallery stay as they are. Do not use the game's in-game uploader (`ModManager.UploadMod`). It rewrites visibility, tags and preview from the manifest.

## Inputs kept in the repository

| File | Purpose |
| --- | --- |
| [workshop/mod.config](../workshop/mod.config) | Workshop manifest. `Description` (BBCode, ≤ 8000 characters) becomes the item description and `ChangeNode` the change note. `Version` stays 1. `Visability` and `Tags` document the current item settings; the tool does not send them. |
| [workshop/SteamPreview.png](../workshop/SteamPreview.png) | Preview shipped inside the content folder, kept below 1 MB. The item's main cover on Steam is separate and is not changed. |
| [QuestAssistant/mod.config](../QuestAssistant/mod.config) | Local manifest for manual installs. Not uploaded. |

## Procedure

Run in PowerShell from the repository root. Steam must be running and logged in as the item owner. The game does not need to run.

```powershell
$game = 'X:\Steam\steamapps\common\FortressCraft  Phoenix'   # folder containing FortressCraftPhoenix_Data
$v = '0.1.4'

# 1. Tests and a clean Release build; the DLL must match the owner-tested one.
pwsh -NoProfile -File ./tests/QuestQuantities.ps1 -GamePath $game
pwsh -NoProfile -File ./tests/HudLayout.ps1
Remove-Item -Recurse -Force .\QuestAssistant\obj, .\build -ErrorAction SilentlyContinue
dotnet build .\QuestAssistant\QuestAssistant.csproj -c Release "-p:GamePath=$game" --no-incremental -warnaserror
(Get-FileHash .\build\QuestAssistant.dll).Hash          # compare with the tested install

# 2. Stage the content folder: exactly these three files.
$content = ".\dist\Workshop-v$v\InferSSD.QuestAssistant\1"
New-Item -ItemType Directory -Force $content | Out-Null
Copy-Item .\workshop\mod.config "$content\mod.config"
Copy-Item .\workshop\SteamPreview.png "$content\SteamPreview.png"
Copy-Item .\build\QuestAssistant.dll "$content\plugin_InferSSD.QuestAssistant.dll"

# 3. Build the updater (references the game's Steamworks.NET) and query the item read-only.
dotnet build .\tools\WorkshopUpdate\WorkshopUpdate.csproj -c Release "-p:GamePath=$game"
Push-Location .\tools\WorkshopUpdate\bin\Release\net8.0
.\WorkshopUpdate.exe check                                # owner, visibility, size, gallery count

# 4. Submit after reviewing the check output.
.\WorkshopUpdate.exe submit (Resolve-Path "..\..\..\..\..\dist\Workshop-v$v\InferSSD.QuestAssistant\1")
Pop-Location
```

**DLL identity.** The .NET SDK writes the current git commit into `AssemblyInformationalVersion` (`0.1.4+<commit>`), so the DLL hash changes whenever HEAD changes, even with identical code. Build the owner's test DLL and the Workshop DLL from the same HEAD, or publish the exact tested file, and commit afterwards. For v0.1.4 the tested and published DLL (`59DE17C9…ED54`) was built on base commit 08de85c with the release changes uncommitted. A rebuild at tag v0.1.4 gives `A33C14DE…F9FD`, which differs only in that attribute (checked by decompiling both).

`submit` exits 0 only if all of these hold:

- Steam returned `k_EResultOK`.
- A fresh, uncached query shows the same visibility, title and gallery image count as before.
- The remote file size equals the staged bytes.
- The description matches exactly.

Record the output line in `dist/Workshop-v<version>/SubmitResult.txt`. That folder is local and not committed.

## Failure handling

- **`SteamAPI.Init failed`:** Steam is not running or not logged in.
- **`not the owner`:** another account is logged in. Stop.
- **Timeout or non-OK result:** run `check` again before anything else. Never retry by creating an item.
- **Legal-agreement flag set:** the owner must accept the Workshop agreement on Steam.
- **Verification mismatch (exit 12):** compare the `before` and `after` lines. Fix the item through the Steam page by hand only with the owner.

## Verification boundaries

A matching size is not a content hash. To confirm the bytes, a subscriber copy must be downloaded and hashed, and a subscriber load test is separate again. The v0.1.4 publication was verified by result code, size, description, visibility, title, cover URL and gallery count.
