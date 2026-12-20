# Ganvest Company — engineering progress

## Version 0.3.0 development patch

### Runtime changes drafted
- Ganvest keeps the original EnemyAI Behaviour States and order: `Wandering`, `Hunting`, `Dancing`. Observe/summon/talk are timed sub-phases, avoiding changes to existing prefab state indices.
- Ganvest deals no direct damage. He can briefly stun a player (0.8 seconds; 12-second per-player cooldown), pursue at 5.5 speed, and summon Pepe.
- Pepe uses its own network prefab and server-authoritative `NavMeshAgent`. Current tuning: three active globally, 8 damage per bite, 2-second attack interval, three shovel hits to kill, 22-second lifetime, 25-second summon cooldown.
- Normal summon requests up to two Pepe. A rare 20% special summon requests three only when all three global slots are free.
- After a player escapes beyond the chase radius, only that player's client plays a short sequence of low-pass/echo voice whispers.
- Required voice clips remain `pepe.wav`, `shneine.wav`, and `fa.wav`; optional `ehali_pepe.wav` is used for the rare triple-summon line. Missing optional audio falls back to `fa.wav`.

### Unity and art tooling added
- Added an Editor script to generate the first playable low-poly Pepe prefab with `NetworkObject`, `NetworkTransform`, `NavMeshAgent`, collider, and `GanvestPepeAI`.
- Updated AssetBundle builder to include both `GanvestEnemyType` and the Pepe prefab.
- Added an idempotent Animator updater for `Observe`, `Summon`, `Talk`, and `Stun`; existing states and death transition are preserved.
- Added Blender v13 generation script with new one-shot actions and more expressive Walk/Run. The v12 idle middle-finger gesture is deliberately preserved.

### Verification performed in this environment
- Python syntax checks for project validators and Blender v13 generator.
- C# delimiter and source-contract checks (not equivalent to a C# compile).
- Project XML and NetcodePatcher manifest parsing.
- Existing GLB geometry, OBJ material reference, and project assets checks.

### Required local verification before this can be called a release
1. Run the v13 Blender generator in Blender 5.3.1 and inspect the FBX actions/rig.
2. Copy the new FBX into the Unity project and let Unity reimport it.
3. Build the Pepe prefab and update `GanvestAnimator` using the new Editor menu items.
4. Build the Windows AssetBundle.
5. Build Release against the installed game libraries, run NetcodePatcher, and deploy to Thunderstore profile `self`.
6. Test solo and with at least two players: minion cap, pathing, bites, shovel damage, stun cooldown, escape whispers, and duplicate-free audio.

**Not yet verified:** this environment has no Blender, Unity Editor, .NET SDK/game assemblies, or Lethal Company runtime. The new code has not been compiled against the current game install, and the new AssetBundle has not been built. No ready-to-install release is claimed.

---

## Historical implementation status (0.2.x)

### Runtime
- BepInEx plugin loads `ganvestcompany` AssetBundle and registers the `GanvestEnemyType` through LethalLib.
- Host/owner-authoritative AI has three ordered states: wandering, hunting, and dancing.
- Hunting has a configured chase speed, time limit, distance limit, attack cooldown, configurable damage, and custom health/death handling.
- Random dance events stop the wander search coroutine and resume roaming after a short interval.
- Voice and animation cues are sent through ClientRpc methods.
- BepInEx config exposes spawn rarity, aggression chance, dance chance, walk/run speed, attack damage, and voice volume.

### Character
- Static GLB/OBJ blockout exists with 126 geometry parts and 16 material groups.
- Blender scene generator now authors a first-pass 18-bone humanoid armature and `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death` actions.
- The FBX/BLEND output is generated only when the script is run inside Blender; it has not been executed in this environment. Vertex weights are intentionally rigid first-pass weights and need deformation inspection.

### Build and tooling
- Unity Editor target is 2022.3.9f1.
- NetcodePatcher CLI is pinned locally and configured with the separate compatibility arguments `-uv 2022.3.62 -nv 1.12.2 -tv 1.0.0`.
- Unity editor builder labels the `GanvestEnemyType` asset and exports a Windows x64 bundle to the path expected by the .NET build.
- Windows PowerShell release helper validates prerequisites, restores the tool, builds/patches, and deploys the plugin, bundle, and available WAV files.
- GitHub Actions workflow is configured to restore dependencies, compile, and run NetcodePatcher without requiring a local Unity Editor or AssetBundle in CI.
- Offline validators and a manual multiplayer test plan are included.

## Verification performed here

- Python syntax validation: passed.
- C# delimiter/source contract checks: passed (not a C# compiler).
- `.csproj` XML and .NET tool manifest parsing: passed.
- GLB re-import and geometry bounds: passed.
- OBJ material-library reference: passed.
- Unity / MSBuild / PowerShell bundle-path agreement: passed.
- Offline project validator: passed.

## Remaining release blockers

1. Run Blender 4.5 LTS script; inspect and refine mesh weights/actions; produce FBX and `.blend`.
2. Use the MIT `LC-ExampleEnemy` Unity project to create the real prefab and `EnemyType` ScriptableObject. Preserve the required network, navigation, collision, scan and map components.
3. Build Windows AssetBundle with Unity 2022.3.9f1.
4. Supply six original or licensed 16-bit PCM WAV files: `fa.wav`, `pepe.wav`, `shneine.wav`, `watafa.wav`, `ehal-pepe-rmx.wav`, and `koko-shneine-pepe.wav`.
5. Build the DLL with the installed game libraries, confirm NetcodePatcher success, load in Lethal Company, and complete the two-player test plan.

The project is still a development prototype and is not an installable release. The current execution environment does not contain Blender, .NET SDK, Unity Editor, Lethal Company game assemblies, or the game itself, so those release blockers cannot honestly be marked as complete here.


## Blender 5.x compatibility fix (2026-12-20)

- Replaced the version-number-based EEVEE engine assignment with runtime inspection of the render-engine enum.
- Blender 5.x uses `BLENDER_EEVEE`; Blender 4.x uses `BLENDER_EEVEE_NEXT`. The generator now selects an engine actually supported by the running Blender build.
- The offline validator checks that both identifiers and runtime enum detection remain present.
- Python syntax and project validation were rerun after this change. Actual Blender execution/export still needs to be confirmed on the user's Windows installation.


## 0.4.0 release scope

- Ganvest health is now exactly four shovel contacts; Pepe minions retain their own three-hit health.
- The Ganvest ScanNode header is `Ganvest`.
- The plugin checks `BepInEx.cfg` at startup and safely enables `[Chainloader] HideManagerGameObject` only when it is false. This is persisted for the next game launch.
- The six WAV slots are integrated: four event callouts, the special-summon tongue twister, and one complete ambient voice recording played intact.
- A Thunderstore manifest and ZIP packaging script are included. The six user-owned WAV binaries, local patched DLL and Unity AssetBundle are still required before the package can be generated and published.


## 0.4.0 combat/audio balance update

- The tongue-twister summon now rolls on every summon attempt with at least one free Pepe slot (50% default chance) and uses up to three available slots.
- Default Ganvest stun duration is 1.6 seconds; each successful stun has a 10% default chance to apply the native limp injury until death/revive or return to orbit.
- Pepe bite damage is 12 by default.
- Pepe spawn, bite and shovel-hit sounds are synthesized locally at runtime and spatialized; no extra WAVs or AssetBundle rebuild are required for these procedural effects.
- BepInEx settings are exposed through LethalConfig, included as a Thunderstore dependency.
- Actual in-game and multiplayer verification remains required for injury replication, config UI and audio playback.
