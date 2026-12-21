# Entities, storage and scheduling

[Evidence key and build](README.md) · [Crate study](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/storage_crates.md) · [Registration example](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/storage-crates-plugin/StorageCratesPlugin.cs) · [Crate adapter](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/storage-crates-plugin/ModStorageCrate.cs)

## From block to machine

**COMMUNITY REPORTED** — MaddoScientisto's data-only crate could be placed but did not function as storage. The plugin example uses a generic mod entity, resolved IDs and a stock StorageCrateWindow. The study reports opening the window and connecting crates. This is not a local save/load or automation test.

**VERIFIED STATIC** — In Register, use `RegisterEntityHandler(key)` for the terrain key and `RegisterEntityUI(key, window)` for interaction. `ModManager.HandleEntityRegistrations` maps the handler to cube/value. The two-argument `CreateSegmentEntity` dispatch writes `results.Entity`; the base implementation can forward to the older single-argument overload. Do not implement both as independent factories.

**VERIFIED STATIC** — `mCachedEntityParameters` and `mCachedEntityResults` are reused; Segment and Entity references are cleared. Copy required inputs during dispatch, not the containers. Respect `LoadFromDisk` and `FromNetwork`: rehydrating an entity is not a fresh placement.

**VERIFIED STATIC** — `StorageCrate` derives from MachineEntity but neighbor logic tests stock cube 526 and `eSegmentEntity.StorageCrate`. A new ID does not inherit those identities. Audit center selection (`GetCenter`), adjacency, removal, `ShouldSave`, `Write/Read` and `ShouldNetworkUpdate` plus `WriteNetworkUpdate/ReadNetworkUpdate` separately. Do not hard-code the stock number for a mod block.

## Storage and UI

**VERIFIED STATIC** — `StorageMachineInterface` extends `StorageInventoryIterationInterface`. Use `IterateContents(callback, state)` to inspect contents when supported. TotalCapacity, UsedCapacity and RemainingCapacity describe space, not counts of one ingredient. Check `GetPermissions` and `InventoryExtractionPermitted` before transfers. `TryInsert`, `TryPartialInsert` and `TryExtractItemsOrCubes` are mutating operations, not queries. Do not assume every crate implements this contract or sum the same linked center twice.

**VERIFIED STATIC** — `MachineReadoutSource.Supports` uses exact window types including StorageCrateWindow and StorageHopperWindowNew. A subclass can fail even when assignment is legal. Inspect `mWindowContents` and action dispatch separately: adding a button does not implement its handler. `MachineToolkitSurface` uses MachineRuntime, ResearchIconAtlas, MainMenuInformationTheme and PhoenixPanelSettings with a 1920 × 1080 reference. This is a machine surface, not the mission tracker.

## Scheduling and test boundaries

**VERIFIED STATIC** — `Segment.UnityUpdate` filters deleted, suspended and non-requesting entities (`mbNeedsUnityUpdate`). Low-frequency work has its own `mbNeedsLowFrequencyUpdate` and segment scheduling flags; check playing state. Do not assume one callback implies the other or use simulation callbacks for UI.

**COMMUNITY REPORTED** — The adapter manages idle update flags. If adopting this optimization, trace how both the entity and the segment become eligible again after insertion or reconnection.

**UNVERIFIED** — Test isolated, connected, split and unloaded crates; remove the center, reload, reconnect a client and compare counts. Exercise full destinations, denied extraction and partial insertion. Verify conservation across source, destination and remainder before enabling automation.
