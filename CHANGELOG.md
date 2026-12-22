# Changelog

## v0.1.4 — Visual Production Chains (2026-12-22)

- Added visual production chains for supported manufacturing quests: **Required materials**, **Insert into** (machine), **Collect / Produce** (product) and **Destination**, each with the original game icon. Sections without data are omitted.
- Machines, products, destinations, amounts and icons come from native data: recipe sets (`RecipeSet.MachineKey`), generic auto-crafters, terrain and item entries.
- A quest number becomes a target only when it equals a native recipe cost. Copper Coils: 20 = the Servomotor Maker recipe cost, counted in the inventory as the mission does. Chapter 2 belts use the mission's production counter. Other chains show one craft.
- *Collect* (inventory target) is distinguished from *Produce* (production counter or no reliable quantity).
- 10 production missions of the 1.00d English language file are recognized automatically. The other 246 mission texts behave exactly as in v0.1.3, and unsupported or ambiguous quests keep the previous display.
- Native icon check: a key must exist in the ResearchIconAtlas or a mod BlockPreview, then `RecipeSet.Icon` is tried; otherwise the slot stays empty instead of showing NoIcon.
- Each mission text is analysed once and cached. v0.1.3 re-analysed unsupported tracker rows on every refresh.
- Unchanged: bottom-right position aligned with the hotbar, upward expansion, HUD visibility synchronization, design and quantity colors.
- Tests: 107 offline checks (40 from v0.1.3 + 67 new) on the real installed catalog. Owner-tested in-game.
- Owner-tested and published DLL SHA-256 `59DE17C9EF719F94AAB57E2D7595BBBCD1E416DA38E259B60DCF0C6CA046ED54`; Workshop item 3860583670 updated. A rebuild at tag v0.1.4 differs only in the embedded commit id (`AssemblyInformationalVersion`); see [workshop-publishing.md](docs/workshop-publishing.md#procedure).

## v0.1.3 — HUD Improvements

Bottom-right panel aligned with the native hotbar frame. It grows upward and follows the native gameplay HUD visibility. See the [README version history](README.md#version-history).

## v0.1.2 and earlier

See the [README version history](README.md#version-history).
