# Pepe runtime reference — fix checklist

## Scope

Resolve the runtime condition where Ganvest logs that the Pepe prefab was registered during plugin startup, but later refuses to summon Pepe because `GanvestPlugin.PepePrefab` is null.

Do not change Ganvest's intended behaviour, spawn limits, Pepe combat tuning, Unity prefab hierarchy, or AssetBundle naming unless evidence shows they are involved.

## Confirmed runtime evidence (2026-12-20)

The user's latest `LogOutput.log` shows this exact sequence:

1. BepInEx loads the active DLL from the expected Thunderstore profile path.
2. Ganvest successfully loads and registers the Pepe network prefab (plugin instance `-80`, prefab instance `10332`).
3. The same active plugin instance immediately logs `released its shared runtime references`.
4. Later, Ganvest attempts to summon and logs `Pepe prefab runtime reference is null at summon time`.

This proves the prefab lookup and network-prefab registration succeed. The runtime reference is cleared afterward by `GanvestPlugin.OnDestroy()`; the summon failure is downstream of that cleanup, not an AssetBundle, NavMesh, or missing-prefab failure.

The sequence matches a documented BepInEx failure mode: a game's early scene cleanup destroys the BepInEx Manager GameObject, which destroys loaded `BaseUnityPlugin` components. BepInEx's troubleshooting guide recommends enabling `HideManagerGameObject = true` in `BepInEx.cfg` for plugins that load but stop working afterward. See https://docs.bepinex.dev/v5.4.21/articles/user_guide/troubleshooting.html.

The log also contains `Skipping [Ganvest Company 0.3.0] because a newer version exists (Ganvest Company 0.3.0)`. BepInEx discovered more than one candidate with the same plugin GUID; it selected one candidate and skipped another. This is a separate installation-cleanup item and does not explain the active instance's `OnDestroy()` event by itself.

## Source findings

- [x] `GanvestPlugin.RegisterEnemyFromBundle()` loads the exact Pepe asset, validates its `NetworkObject`, registers it, and stores it in the static `PepePrefab` property.
- [x] `GanvestEnemyAI.BeginSummon()` reports the null runtime reference; the condition is specifically `GanvestPlugin.PepePrefab == null`.
- [x] The current active plugin instance is the owner of the static shared state when its `OnDestroy()` runs. The ownership guard prevents a different duplicate component from clearing that state, but it cannot prevent the active component itself from being destroyed by BepInEx/Unity.
- [x] The latest runtime log confirms successful prefab registration followed by cleanup from the active instance.
- [x] BepInEx documents `HideManagerGameObject = true` as the remedy when the manager GameObject is destroyed by the game.
- [x] BepInEx's duplicate-plugin warning means more than one candidate with the same GUID was found; the duplicate candidates should be identified and backup copies moved outside the plugin scan tree.
- [x] CI project validation, NuGet restore, and Release DLL compilation passed on this PR revision. NetcodePatcher remains a local-only Release step.

## Implementation checklist

- [x] Log the exact DLL path and Unity component instance for each plugin load.
- [x] Prevent a second `GanvestPlugin` component from initializing shared static state.
- [x] Clear shared static state in `OnDestroy()` only when the destroying component is the active instance.
- [x] Make summon-time diagnostics distinguish a lost runtime reference from an AssetBundle lookup failure.
- [x] Capture the validated prefab reference once for a spawn group.
- [x] Align and pin CI compile-time Unity/GameLibs packages to resolve NU1605.
- [x] Run the offline project validator in GitHub Actions and add a regression assertion for lifecycle ownership.
- [x] Keep NetcodePatcher enabled for local Release builds while skipping its unsupported CI invocation.
- [x] Obtain a green GitHub Actions build (project validation, NuGet restore, and Release DLL compilation passed; NetcodePatcher is intentionally a local-only step).

## Required local verification

The GitHub connector cannot edit the user's local Thunderstore profile or launch Lethal Company. Before the next in-game check:

- [ ] Open `<profile>\\BepInEx\\config\\BepInEx.cfg`; under `[Chainloader]`, set `HideManagerGameObject = true`. If the key is absent, add it under that section. Restart the game fully after saving.
- [ ] Search recursively under `<profile>\\BepInEx\\plugins` for `GanvestCompany.dll`. Keep only the intended active copy in `GanvestCompany\\GanvestCompany.dll`; move all backup/duplicate copies outside `BepInEx\\plugins` rather than leaving them in the plugin scan tree.
- [ ] Rebuild/deploy the Release DLL with the user's local game assemblies and NetcodePatcher only if the installed DLL is not the current PR build.
- [ ] Rebuild the Windows AssetBundle only if the local bundle does not contain the already successfully loaded Pepe prefab.
- [ ] Launch a solo game. The active instance must not log `released its shared runtime references` during startup or before summoning. Confirm the log reaches the summon phase and spawns Pepe without the null-reference warning. A cleanup log at final game shutdown is not itself a failure.
- [ ] Repeat with a second player and verify the network prefab spawns on both clients.

## BepInEx manager lifetime — per-plugin workaround (2026-12-20)

- [x] The user's in-game test proved that `HideManagerGameObject = true` prevents the game from destroying the BepInEx manager object, but changing it globally can affect plugins that expect the standard manager object.
- [x] Added `GanvestRuntimeHost` on its own root GameObject with `HideFlags.HideAndDontSave` and `DontDestroyOnLoad`. This flag is applied only to Ganvest's private host and does not mutate the shared BepInEx Manager GameObject.
- [x] Moved AssetBundle loading, network-prefab registration and WAV loading to the private host. `GanvestPlugin.OnDestroy()` now leaves the host-owned references intact.
- [ ] Test with `[Chainloader] HideManagerGameObject = false`. Confirm the plugin component may be destroyed but the persistent host remains, Pepe can still summon, and other installed mods behave normally.

## Ganvest health and voice bank (0.3.1)

- [x] Set `enemyHP = 3` in the prefab and again during `GanvestEnemyAI.Start()`.
- [x] Count exactly one health point per shovel contact, independent of hit force.
- [x] Added event-specific use of the four short voice lines and tongue-twister for the rare special summon.
- [x] Added PCM16 WAV parsing and automatic silence-based segmentation for `random_phrases.wav`.
- [ ] Place the six real WAV recordings in `Audio/`, run `python tools/validate_audio.py --strict`, and rebuild/deploy Release.
- [ ] Verify Ganvest survives two hits and dies on the third, all voice events play in solo, and the same selected random phrase is heard by every client.
- [ ] Verify the persistent runtime host, voice bank, and three-hit health in multiplayer.

## Pepe visibility finding (2026-12-20)

- [x] Runtime logs confirm Pepe NetworkObjects spawn and execute attack logic, while users cannot see the models.
- [x] The tracked Pepe prefab has active child MeshRenderers and material references, so this is not a missing-renderer or failed-network-spawn symptom in the checked-in prefab.
- [x] The Unity project is configured for HDRP (`GraphicsSettings.asset` identifies `HDRenderPipeline`), but the prefab generator selected the Built-in `Standard` shader before considering `HDRP/Lit`. The checked-in Pepe materials consequently reference the built-in shader. Lethal Company custom-asset guidance identifies HDRP shader compatibility as necessary for visible in-game assets.
- [x] Updated the prefab generator to require `HDRP/Lit` and upgrade existing material assets in place before writing colors.
- [ ] In Unity, run `Ganvest Company > Create or Rebuild Pepe Prefab`, then `Ganvest Company > Build Windows AssetBundle`.
- [ ] Deploy the newly built `ganvestcompany` AssetBundle to the active Thunderstore profile. The existing DLL does not need rebuilding for this material-only change.
- [ ] Relaunch solo and confirm Pepe is visible while its bite/health/despawn behavior still works.
- [ ] Repeat with a second player and confirm both clients see the same minions.

## Boundaries

A successful CI build validates source compilation against the pinned NuGet game libraries. It does not replace the required local configuration, AssetBundle, or in-game tests.
