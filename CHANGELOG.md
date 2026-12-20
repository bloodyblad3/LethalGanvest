# Changelog

## 0.3.1 - 2026-12-20 (development update)

### Fixed
- Decoupled Ganvest's AssetBundle, network prefab and WAV lifetime from the BepInEx Manager GameObject. A private `HideAndDontSave` + `DontDestroyOnLoad` runtime host now owns these resources, so Ganvest no longer requires changing the global `HideManagerGameObject` setting.
- Set Ganvest's health to three shovel hits both in the prefab and at runtime; each shovel contact removes exactly one hit point regardless of the item's force value.

### Added
- Added four event callouts (`fa.wav`, `pepe.wav`, `shene.wav`, `watafa.wav`), a special-summon tongue twister (`tongue_twister.wav`), and a random phrase bank (`random_phrases.wav`).
- Random phrase WAV files are automatically segmented at quiet gaps and selected randomly for ambient chatter.
- Added validation for the six-file PCM16 WAV bank.

### Important
- The six WAV binaries have not yet been added to the connected repository. Place them in `Audio/` using the exact filenames in `Audio/README.md`; they will be copied by the normal Release build.
- The new C# runtime host and health changes require a fresh Release DLL build. The updated Ganvest prefab should also be included in a rebuilt AssetBundle before final release testing.

## 0.3.0 - 2026-12-20 (development patch)

### Added
- Reworked Ganvest into a non-damaging pursuer: Observe, Hunting, Summon and Talk sub-phases retain the existing three EnemyAI Behaviour States.
- Added brief targeted movement stun (0.8s) with a 12s per-player cooldown; Ganvest itself never calls `DamagePlayer`.
- Added networked Pepe minions with server-authoritative navigation, 8 damage per hit, 3 shovel-hit health, 22s lifetime and a shared cap of three.
- Added 25s summon cooldown, two-minion regular summon and rare 20% triple summon when all slots are free.
- Added optional `ehali_pepe.wav` for the rare triple summon, plus targeted low-pass/echo voice whispers after a player escapes.
- Added Unity Editor tools to generate the Pepe prefab and wire the v13 animation clips into `GanvestAnimator`.
- Added Blender v13 `Observe`, `Summon`, `Talk`, and `Stun` clips and more expressive Walk/Run motion while preserving the v12 idle gesture.

### Important
- This is a development patch, not a verified release. The FBX, Unity prefab/Animator, Windows AssetBundle, Release DLL, and multiplayer runtime still need to be built/tested on the Windows development machine.

## 0.2.1 - 2026-12-20

### Fixed
- Fixed Blender 5.x render-engine selection by detecting supported engine identifiers at runtime (`BLENDER_EEVEE` in Blender 5.x, `BLENDER_EEVEE_NEXT` in Blender 4.x).
- Added an offline validator check for cross-version EEVEE engine selection.

## 0.2.0 - 2026-12-20

### Added
- Added a third Dancing AI state with randomized dance events.
- Added configurable aggression, dance chance, walk/run speed, attack damage, voice volume and spawn rarity.
- Added a first-pass procedural humanoid armature and six animation actions to the Blender scene generator.
- Added deterministic Unity AssetBundle labeling/build validation for `GanvestEnemyType`.
- Added a local UnityNetcodePatcher tool manifest.
- Added a Windows Release build/deploy script and a CI workflow for plugin compilation/patching.

### Fixed
- Added custom enemy health/death handling using the established ExampleEnemy pattern.
- Stopped the wandering search routine before entering the dance state.
- Corrected the distinction between the Unity Editor version (`2022.3.9f1`) and UnityNetcodePatcher's CLI compatibility target (`2022.3.62`).
- Corrected AssetBundle deployment path and made Release builds fail clearly when the bundle is absent.
- Updated the build target to patch the release assembly before deployment.

### Not yet complete
- Blender/FBX execution, mesh weight review, Unity prefab/AssetBundle creation, original or licensed WAV files, compilation against game assemblies, and in-game multiplayer testing.

## 0.1.0
- Initial mod scaffold, static character blockout, and setup documentation.
