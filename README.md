# Ganvest Company

A Lethal Company custom-enemy mod: a cursed, punk-styled Ganvest-inspired pursuer in a black leather jacket. In version 0.4.0 he stalks and chases players, survives four shovel hits, briefly stuns without dealing direct damage, summons up to three attacking Pepe frogs, and uses a synchronized six-file voice bank.


## Обновление 0.4.0

Подробная инструкция по применению development-патча, генерации Pepe prefab, обновлению Animator и сборке AssetBundle: [`CHANGELOG.md`](CHANGELOG.md) и [`docs/TEST_PLAN.md`](docs/TEST_PLAN.md).

## Подробный гайд на русском

Пошаговая инструкция для Windows — от установки инструментов и настройки LC-ExampleEnemy до Blender, Unity AssetBundle, Release DLL и проверки мультиплеера: [`docs/GUIDE_RU.md`](docs/GUIDE_RU.md).

## Current state

See [`docs/PROGRESS_REPORT.md`](docs/PROGRESS_REPORT.md) for the engineering report and remaining release blockers.

- [x] Initial C# plugin / AI scaffold.
- [x] Procedural low-poly 3D blockout generated as `GLB` and `OBJ/MTL`.
- [x] Model preview and reproducible mesh generator.
- [x] Blender-native scene/FBX export script with the v12 idle gesture preserved and a v13 expressive action set.
- [x] Unity import and enemy-prefab checklist.
- [x] Audio extraction/export guide.
- [ ] Final UVs and proper tattoo / jacket textures.
- [x] Version 0.4.0 C# update: four-hit Ganvest health, safe BepInEx Chainloader setting check, six-file voice bank, synchronized voice events and one complete ambient voice recording.
- [x] Version 0.3.0 Unity editor tooling: generate Pepe prefab, update Animator, include both prefabs in AssetBundle.
- [x] Version 0.3.0 Blender v13 action script (Python syntax-checked; not executed in Blender here).
- [ ] Import v13 FBX, run Unity editor automation, build AssetBundle, compile/patch DLL, and test in game.
- [ ] Add the six original/authorized WAV recordings listed in `Audio/README.md`.
- [ ] Multiplayer test with at least two players.

The 0.4.0 release package is assembled with `tools/package-thunderstore.ps1` after the Windows AssetBundle, patched Release DLL, and all six WAV files have been validated. The script creates the Thunderstore ZIP with `manifest.json`, `README.md`, `icon.png`, and the plugin files in the correct BepInEx path. The package must still be tested in a clean Thunderstore profile and multiplayer before public upload.

## Character art

See [`Art/README.md`](Art/README.md) for the visual specification and next art steps.

![Ganvest cursed low-poly model blockout](Art/Blender/Ganvest_Cursed_Preview.png)

Main 3D files:

- `Art/Blender/Ganvest_Cursed_Blockout.glb` — portable 3D model with materials.
- `Art/Blender/Ganvest_Cursed_Blockout.obj` and `material.mtl` — OBJ compatibility import.
- `Art/Blender/Ganvest_Cursed_Preview.png` — preview render.
- `Art/Blender/build_mesh_blockout.py` — Python/trimesh generator.
- `Art/Blender/create_ganvest_cursed_v13_behavior.py` — Blender scene + FBX export script.

## Rebuild / inspect the model

For the GLB/OBJ:

```bash
python -m pip install trimesh numpy
cd Art/Blender
python build_mesh_blockout.py
```

For an editable Blender scene and FBX, open Blender and run `Art/Blender/create_ganvest_cursed_v13_behavior.py` from the Scripting workspace. Blender is not installed in the current build environment, so the `.blend` and `.fbx` files are not claimed as generated yet.

The generated Blender scene now includes the accepted v12 idle gesture and new expressive `Observe`, `Summon`, `Talk`, and `Stun` actions, with more pronounced Walk/Run motion. The static GLB/OBJ remain non-rigged previews; the rigged FBX is only produced after running the Blender script, and its weights/animations still need manual inspection. See [`Art/README.md`](Art/README.md).

## AI behaviour and config

On startup, the plugin checks `[Chainloader] HideManagerGameObject` in `BepInEx/config/BepInEx.cfg`. If the value is `false`, it creates a one-time `.ganvest-backup` copy and changes only that value to `true`; if already `true`, the config is not rewritten. Because BepInEx reads this setting before loading plugins, the game must be restarted once after the automatic change.

The original EnemyAI Behaviour States remain ordered `Wandering` (0), `Hunting` (1), and `Dancing` (2). Observation, summoning and talking are timed sub-phases, not additional EnemyAI behaviour indices. Ganvest survives exactly four shovel contacts and does not deal direct damage. His close-range stun lasts **1.6 seconds by default** (12-second per-player cooldown); each successful stun has a **10% default chance** to apply the game's limp/critical-injury state until the player dies or the crew returns to orbit.

Ganvest summons up to three networked Pepe. Each Pepe deals **12 damage by default** every 2 seconds, survives three shovel hits, and despawns after 22 seconds. A regular summon spawns up to two Pepe; the special tongue-twister summon now has a **50% default chance on every summon attempt with at least one free Pepe slot**, spawning up to three according to available capacity. The server log records each special-summon roll to make testing easier.

`Spawning/Rarity` is a relative weight in the indoor-enemy selection pool, not a fixed spawn percentage. The default was raised from 8 to 60 so Ganvest is selected much more often than a typical mid-weight indoor enemy; the exact chance varies by moon and by the other enemies in its pool. `GanvestEnemyType` keeps `PowerLevel = 1` and `MaxCount = 2` as guardrails, so this change does not allow unlimited Ganvest spawns.

BepInEx config keys include `Spawning/Rarity` (default **60**), `Behaviour/AggressionChance`, `Behaviour/DanceChance`, `Behaviour/WalkSpeed`, `Behaviour/RunSpeed`, `Minions/SummonCooldown`, `Minions/MaxActivePepe`, `Minions/SpecialSummonChancePercent`, `Minions/PepeAttackDamage`, `Combat/StunDuration`, `Combat/StunCooldown`, `Combat/LegBreakChancePercent`, `Audio/PepeSoundVolume`, and `Audio/VoiceVolume`. With LethalConfig installed, these values appear in its in-game configuration menu; combat values are read when the next eligible action occurs. The host's combat settings determine authoritative enemy/minion behavior.

Pepe have generated spatial sounds for spawning, biting and being hit; these sounds are synthesized at runtime and need no additional WAV assets or Unity AssetBundle changes. The Animator Controller keeps the existing locomotion/death setup and adds triggers `Observe`, `Summon`, `Talk`, and `Stun`. Run `Ganvest Company > Update Animator for 0.3.0` after importing the v13 FBX.

## Voice assets

The runtime voice bank uses the six filenames supplied for this release: `fa.wav`, `pepe.wav`, `shneine.wav`, `watafa.wav`, `ehal-pepe-rmx.wav`, and `koko-shneine-pepe.wav`. The special track is played during the 50%-chance special Pepe summon. The complete `koko-shneine-pepe.wav` recording remains one intact 9.7-second voice line and is never split at pauses. See [`Audio/README.md`](Audio/README.md) for format and validation details.

## Game / Unity requirements

- Lethal Company.
- BepInExPack, HookGenPatcher, and LethalLib (for the custom enemy registration workflow).
- LethalConfig 1.4.6 for the in-game configuration menu.
- .NET SDK for the plugin build.
- **Unity 2022.3.9f1** for the AssetBundle workflow, as specified in the current Lethal Company Modding Wiki custom-enemy guide. Install it from Unity Hub → Installs → Install Editor → Archive, or use <https://unity.com/releases/editor/whats-new/2022.3.9f1>.
- **Blender 5.3.1** (the version used for the current local art workflow) for the editable art scene, rig, animation actions, and FBX export.

Important distinction: the Unity Editor / AssetBundle version is `2022.3.9f1`; UnityNetcodePatcher's separate `-uv` compatibility argument is `2022.3.62`. These values refer to different tooling stages and must not be interchanged.

Start from the MIT-licensed [`Hamunii/LC-ExampleEnemy`](https://github.com/Hamunii/LC-ExampleEnemy) repository. It contains the example source, Unity project, and Blender assets. Run its `SETUP-PROJECT.py` as documented, then use its prefab hierarchy and asset-bundle setup as the source of truth. See:

- <https://lethal.wiki/dev/apis/lethallib/custom-enemies/overview>
- <https://lethal.wiki/dev/apis/lethallib/custom-enemies/unity-project>
- <https://lethal.wiki/dev/apis/lethallib/custom-enemies/coding-ai>
- [`Art/Unity/IMPORT_AND_ENEMY_PREFAB.md`](Art/Unity/IMPORT_AND_ENEMY_PREFAB.md)
- [`docs/TEST_PLAN.md`](docs/TEST_PLAN.md)
- [`docs/PROGRESS_REPORT.md`](docs/PROGRESS_REPORT.md)
- [`docs/UNITY_ASSET_SETUP.md`](docs/UNITY_ASSET_SETUP.md)

## Thunderstore release package

The C# project must be compiled against a local Lethal Company install for a release build. Set `GameDir` (or `LETHAL_COMPANY_DIR`) to the game directory and run `dotnet tool restore` from `Plugin/` before a Release build. The local tool manifest pins UnityNetcodePatcher CLI 4.4.2. Release builds use its `-uv 2022.3.62 -nv 1.12.2 -tv 1.0.0` target and deploy only after the patch step. Do not copy an unpatched DLL into the game.

Once the final enemy prefab and bundle exist, the expected mod folder will look like:

```text
BepInEx/plugins/GanvestCompany/
├── GanvestCompany.dll
├── ganvestcompany
└── Audio/
    ├── fa.wav
    ├── pepe.wav
    ├── shneine.wav
    ├── watafa.wav
    ├── ehal-pepe-rmx.wav
    └── koko-shneine-pepe.wav
```

## Build on Windows

After creating the Unity AssetBundle and installing BepInExPack, open PowerShell in the repository root and run:

```powershell
.\tools\build-release.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Lethal Company"
```

The script checks the game/BepInEx paths and AssetBundle, restores the pinned local NetcodePatcher tool, builds Release, patches the DLL, and deploys the patched DLL + AssetBundle + any local WAV files into `BepInEx/plugins/GanvestCompany`. Use `-NoDeploy` to build without copying files into the game.

## Tests and release gates

- Python syntax compilation of both model-generation scripts.
- GLB export and re-import validation with finite dimensions.
- OBJ/MTL generated and OBJ references the material library.
- Project structure / C# source contract checks via `tools/validate_project.py`.
- WAV validation utility and a single-player / multiplayer release test plan.

See [`docs/TEST_PLAN.md`](docs/TEST_PLAN.md) for the complete final verification checklist. Not performed: Blender execution, FBX export, .NET compilation, Unity import, AssetBundle build, or in-game multiplayer testing. Those require Blender, Unity 2022.3.9f1, a local Lethal Company installation, and the game libraries.


## Build the Thunderstore package

After the local Release build has produced a NetcodePatcher-processed DLL and Unity has built the Windows AssetBundle, place all six valid recordings in `Audio/` and run:

```powershell
.\tools\package-thunderstore.ps1 -Version 0.4.0
```

The packager creates `dist/bloodyblad3-GanvestCompany-0.4.0.zip` with the required Thunderstore manifest, generated 256×256 icon, README, plugin DLL, AssetBundle and six WAV files. Upload that ZIP to Thunderstore's Lethal Company community to publish it; it will then appear in Thunderstore Mod Manager's online list.
