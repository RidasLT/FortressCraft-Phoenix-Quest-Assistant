# FortressCraft Phoenix modding knowledge

**Baseline: Windows · Phoenix 1.00d Early Access · App 1038080 · Unity Mono 6000.2.7f2 · reviewed 2026-12-21.** Applies to all pages in this directory. This is not the Evolved mod API. Start with the smallest extension that can implement the intended behavior.

| Goal | Start here |
| --- | --- |
| Package a plugin, register callbacks, publish or update | [Native loader, C# and Workshop](native.md) |
| Change manufacturing, add a block or generate ore | [Data, recipes and terrain](data.md) |
| Implement a machine, inventory adapter or window | [Entities, storage and scheduling](machines.md) |
| Display objectives, inventory or icons | [UI Toolkit, atlases and progression](hud.md) |
| Load a model, diagnose shaders or plan validation | [AssetBundles, graphics and testing](validation.md) |
| Reproduce our original investigation | [Quest Assistant field notes](../native-modding.md) · [project instructions](../../README.md) |

## Evidence conventions

Labels apply to the claims in their paragraph or row. Suggestions are design advice, not additional test results.

- **VERIFIED IN-GAME** — direct local gameplay evidence, owner observation or a runtime log for the specific behavior.
- **VERIFIED STATIC** — inspected installed code, data, or named project artifacts. Not proof of gameplay. For publication, this label marks inspection of saved artifacts; actual previous service responses are described separately, not as gameplay.
- **COMMUNITY REPORTED** — an external example, author observation or test we did not reproduce.
- **UNVERIFIED** — open question or proposed test.

## Source and compatibility ledger

**VERIFIED STATIC** — Local `PhoenixGameVersion.txt`: 1.00d. SHA-256 of `FortressCraftPhoenix_Data/Managed/Assembly-CSharp.dll`: `8BFB8D05EEDBAC32748D5A920D041D3823595D2B34FCB74EE8523983924A976E`. Paths under `Default/Data` and `Default/Lang` refer to that installation. Class and method names below are lookup points, not imported game code. Project evidence: [Quest Assistant v0.1.2](https://github.com/RidasLT/FortressCraft-Phoenix-Quest-Assistant/tree/a2b06630c36e17ed6404e91a97a0079d67ea8e42).

**COMMUNITY REPORTED** — Credit: MaddoScientisto, [fortresscraft-modding](https://github.com/MaddoScientisto/fortresscraft-modding/tree/7d80054d14fb6d38269fc2074b7c3af9b16d7714), master revision `7d80054d14fb6d38269fc2074b7c3af9b16d7714`, 2026-12-21. All external example links pin that revision. The [main guide](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/fortresscraft-phoenix-modding.md) identifies 1.00 EA (hash prefix `37f5110c`), and its XML section uses another binary (`d88e33bc`). The [model investigation](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/madoka-player-model/MODLOG.md) instead records our exact assembly hash. Do not assign one version to the entire repository.

**VERIFIED STATIC** — No repository-wide license file found at the reviewed revision; the [crate README](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/storage-crates/1/README.md) explicitly leaves licensing undecided. Treat this as reference material, not permission to redistribute. These pages summarize observations independently. Do not import third-party code, models, textures or game binaries without appropriate rights.

## Differences that affect implementation

| External starting point | Local result |
| --- | --- |
| Guide excludes mod-defined recipe sets | **VERIFIED STATIC** — 1.00d merges new set IDs; linking a set does not create a consumer. [Details](data.md#recipes-and-manufacturing) |
| Custom UI image support uncertain | **VERIFIED STATIC** — there is a specific BlockPreview lookup before the stock atlas, not a general asset importer. [Details](hud.md#icons) |
| Vulkan observed on Windows | **VERIFIED IN-GAME** — our recorded session used D3D12 and HDRP. Do not assume either backend globally. |
| Preview included in payload | **VERIFIED STATIC** — native publisher looks one level higher for its main preview. [Layout](native.md#workshop) |
| Crate UI reported working | **VERIFIED STATIC** — exact window-type checks and hard-coded adjacency IDs explain why a generic subclass is insufficient. Persistence and automation remain **UNVERIFIED** locally. |

On a game update, fingerprint the new assembly, compare just the named methods and XML keys, then retest the affected path. Keep old results tied to their original build.
