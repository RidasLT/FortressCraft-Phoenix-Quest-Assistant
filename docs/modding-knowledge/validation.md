# Models, graphics and validation

[Evidence key and build](README.md) · MaddoScientisto's [model log](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/madoka-player-model/MODLOG.md), [runtime plugin](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/madoka-player-model-plugin/MagiaExedraLocalPlayerModelPlugin.cs), [editor builder](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/mods/madoka-player-model-unity/Assets/Editor/BuildExedraLocalAvatar.cs) and [Vulkan investigation](https://github.com/MaddoScientisto/fortresscraft-modding/blob/7d80054d14fb6d38269fc2074b7c3af9b16d7714/docs/vulkan-crash-analysis.md)

## AssetBundles and custom 3D models

**COMMUNITY REPORTED** — The model experiment loads a local bundle with `AssetBundle.LoadFromFile` and uses reflection around LocalPlayerScript, NetworkPlayerScript and ShoulderAvatarMotion. The model log records the same game assembly fingerprint as our baseline. That improves comparability, not API stability. A local visual substitution does not add a networked entity or a shared character format.

**COMMUNITY REPORTED** — The editor workflow separates bundle building from the managed plugin. Installing the HDRP package alone is not equivalent to selecting an active HDRP asset. Inspect the active pipeline, shader variants and material texture bindings such as `_BaseColorMap`. The builder configures graphics APIs with `PlayerSettings.SetGraphicsAPIs` for Vulkan and restores prior settings. A texture being present in a bundle does not prove its shader pass survived stripping.

**VERIFIED IN-GAME** — Our existing Windows session reported D3D12 and Phoenix HDRP Asset. **COMMUNITY REPORTED** — The other investigation observed Vulkan and an access violation in nvoglv64.dll on an RTX 4080, and reports success after a restart. **UNVERIFIED** — whether a driver, shader, mod or another component caused the crash. Neither backend is a universal Windows default inferred from these sessions.

**UNVERIFIED** — For a future test, use an original licensed mesh, matching Unity editor and target platform, and a disposable build project. Compare a plain primitive, bundle mesh, material and animation separately. Log the actual graphics API, pipeline, shader support and missing bindings. Test first/third person, respawn, world switch and asset cleanup. Headless or -nographics startup cannot validate material rendering. Do not redistribute game models, shader dumps or third-party example assets.

## Diagnostics and performance

**VERIFIED STATIC** — The [earlier investigation](../native-modding.md#defects-worth-remembering) found inverted Canvas heights (−60 in the installed binary, −65 in source) and a five-refresh diagnostic cap. Silence after five messages did not prove the callback stopped. **VERIFIED IN-GAME** — the retained Toolkit implementation rendered. **UNVERIFIED** — whether geometry alone caused the old failure. Avoid repeated teardown that previously coincided with layout rebuild exceptions.

**VERIFIED IN-GAME** — Earlier logs recorded ThreadWatchDog.Update → UIManager.SetInfoText → UILabel.ProcessText → UIRect → Component.get_transform during exit. **UNVERIFIED** — root cause. The absence of an assistant frame neither identifies a base-game defect nor rules out interaction. Do not suppress it or patch stock labels.

### Future validation sequence (not run in this review)

1. Record build, assembly hash, plugin version, enabled mods and graphics backend. Read Player.log and Player-prev.log under `%USERPROFILE%/AppData/LocalLow/ProjectorGames/FortressCraftPhoenix` locally. Keep raw logs private.
2. Separate discovery, plugin confirmation, Register, world readiness, document binding, nonzero bounds and visible pixels. Log transitions and first failures rather than every frame. Compare idle vs active allocations, document scans and row rebuilds; retained controls are not proof of zero cost.
3. Use [22 offline checks](../../README.md#regression-checks) for arithmetic and XML assumptions. [The harness](../../tests/QuestQuantities.ps1) simulates state; it cannot establish callback timing, rendering, network authority or save safety.
4. In a separately authorized session, compare a clean baseline, the mod alone and the original combination on disposable worlds. Repeat load → progress → MainMenu → second world. Check for duplicate callbacks, stale quantities, leaked panels and the first exception before the watchdog. Change one factor at a time and record negative results.
5. Promote only the specific tested case to VERIFIED IN-GAME. Recheck private field names, XML keys, window types and graphics backend after game updates.
