# Native loader, C# and Workshop

[Evidence key and baseline](README.md) · [Community guide](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/fortresscraft-phoenix-modding.md) · [Brain Maker study](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/brain-maker-example.md)

## Discovery and C# registration

**VERIFIED IN-GAME** — Our dotted ID and numbered directory loaded locally. The subscribed package also registered from Workshop. A menu entry alone did not establish that plugin code ran. The working [project](../../QuestAssistant/QuestAssistant.csproj) uses .NET Standard 2.1 and C# 9 with game-managed references and no external loader. This is a working target, not an official support matrix.

**VERIFIED STATIC** — `ModManager.GetModPath` and `ModManagementPanelScript` distinguish the local Mods path from LocalLow logs. The working layout is:

```text
%LOCALAPPDATA%/ProjectorGames/FortressCraftPhoenix/Mods/
  MyAuthorIds.txt                         native publishing allowlist, not payload
  Author.Mod/
    WorkshopFileId.config                 assigned numeric ID for updates
    SteamPreview.png                      native upload preview
    1/
      mod.config                          ModConfiguration XML, Version = 1
      plugin_Author.Mod.dll               if behavior needs code
      Xml/                                optional data
      BlockPreview/                       optional named PNGs
```

**VERIFIED STATIC** — `LoadPlugins` checks top-level `plugin_*.dll`, applies client plugin confirmation, then attaches FortressCraftMod-derived types. Keep source, backup and staging directories outside the discovery tree. Use [Register](../../QuestAssistant/src/QuestAssistant.cs) for idempotent setup. Do not depend on world objects during Awake or take ownership of the shared plugin host.

**VERIFIED STATIC** — `ModRegistrationData` exposes string and standard-enum entity handlers, entity windows, mob handlers, item-action and suit-upgrade delegates. `RegisterServerComms` pairs server write with client read; `RegisterClientComms` reverses that direction. These are not a free replication layer. **UNVERIFIED** — message ordering, version negotiation and conflict behavior across multiple plugins. Test with matching peers before promising multiplayer support.

**VERIFIED STATIC** — The local menu scan detects top-level XML files in the mod's Xml directory and clears IsLocalMod when it was set. Do not copy a client HUD manifest unchanged into a shared terrain or crafting mod. **COMMUNITY REPORTED** — Brain Maker illustrates recipe packaging, not entity creation or proof that all fields are mandatory.

## Workshop

**VERIFIED STATIC** — `PerformDefaultWorkshopAction` gates the local publisher on the portion of the ID before the first dot. It compares complete lines of MyAuthorIds.txt case-insensitively; do not add whitespace. This does not establish Steam ownership. The [community guide](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/fortresscraft-phoenix-modding.md#steam-workshop-submission) reports world selection as the intended entry point. **UNVERIFIED** — exact menu sequence on this build.

**VERIFIED STATIC** — `BeginSubmission` / `OnWorkshopItemCreated` / `UploadMod` distinguish create from update via the parent ID file. The content folder is the numeric version directory itself. Subscribers need the manifest at item root, not under another version directory. A preview inside that directory ships to subscribers but does not satisfy the parent's preview lookup. A README is not a demonstrated loader dependency.

**VERIFIED STATIC** — Native fields are `ChangeNode` and `Visability`. Private and Friends select restricted visibility; other values fall through to **public**. The native tag cleaner splits on commas, filters characters and rejects tokens shorter than five characters: use Interface rather than UI. Never assume an update preserves visibility merely because the ID is unchanged.

### Release checklist from our previous publication

1. Query the existing owner, app, item, current visibility and gallery. Missing local marker does not prove a new item is needed. Stop on ambiguity. [Quest Assistant](https://steamcommunity.com/sharedfiles/filedetails/?id=3860583670) is **3860583670**; never reuse that ID for another mod.
2. Stage separately. Allowlist only the verified plugin, manifest, deliberate preview and genuine runtime dependencies. Do not ship reference assemblies or publishing tools. Review the plugin prompt and any Steam agreement as the owner.
3. For an update, target the existing ID using [SteamUGC](https://partner.steamgames.com/doc/api/ISteamUGC#StartItemUpdate). Set the main preview separately; identify gallery slots before replacing them. Requery after a timeout or failure, never retry creation blindly.
4. Check result, legal-action flag, owner, visibility, text, content size and downloaded image hashes. A matching byte count is not a content hash. A subscriber load test is separate.

**VERIFIED STATIC** — Our retained v0.1.2 submission receipt records success for that ID. During publication the service rejected a gallery PNG over 1 MB and reverted content. A smaller main PNG, full-resolution compressed gallery cover and original gameplay PNG succeeded. Keep each preview below 1 MB for this workflow. This was a SteamUGC publication, not a test of the in-game submit dialog. See [Valve's upload flow](https://partner.steamgames.com/doc/features/workshop/implementation).
