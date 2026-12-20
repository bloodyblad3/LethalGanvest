# Changelog

## Unreleased — spawn balance

- Raised the default Ganvest indoor spawn weight from 8 to 60. LethalLib treats rarity as a relative weight in each moon's enemy pool, not as a direct percentage; actual probability varies by moon and by the other registered enemies.
- Kept Ganvest `PowerLevel = 1` and `MaxCount = 2` to increase selection likelihood without allowing unlimited spawns.

## 0.4.0 - 2026-12-20

### Changed
- Ganvest now requires exactly four shovel contacts to defeat.
- The in-game scanner displays "Ganvest" instead of "Example Enemy".
- On startup, Ganvest checks BepInEx.cfg. If Chainloader.HideManagerGameObject is false, it backs up the original file and changes only that setting to true. The change takes effect after restarting the game.
- The canonical observation voice filename is now sheine.wav; shene.wav and shneine.wav remain accepted aliases.
- All six WAV roles are used: four event callouts, the rare triple-summon tongue twister, and the complete koko-shneine-pepe.wav ambient line played intact.

### Added
- Thunderstore manifest and release packaging script for Thunderstore Mod Manager.
- Strict release gate requiring all six valid PCM16 WAV recordings.

### Combat and audio balance
- Raised the default Ganvest stun duration from 0.8s to 1.6s (runtime configurable).
- Raised Pepe bite damage from 8 to 12 (runtime configurable).
- Added a 10% default chance for a successful Ganvest stun to apply the vanilla limp injury until death/revive or return to orbit.
- Raised the special tongue-twister summon chance from 20% to 50% and removed the all-three-slots-free restriction; the special summon uses as many free slots as are available.
- Seeded each Ganvest instance's random generator independently so recreating the same enemy slot on the same map cannot replay a fixed summon roll sequence.
- Added synthesized spatial Pepe spawn, bite and hit sounds without requiring extra WAV assets.
- Added LethalConfig as a Thunderstore dependency so all BepInEx settings can be edited in-game.

### Release notes
- The user must provide the six authorized recordings in Audio/ before packaging.
- The Windows AssetBundle and NetcodePatcher-processed Release DLL must be built locally and verified in-game and in multiplayer before public upload.

## 0.3.1 - 2026-12-20 (development update)

### Fixed
- Decoupled Ganvest's AssetBundle, network prefab and WAV lifetime from the BepInEx Manager GameObject using a private persistent runtime host.
- Set Ganvest health to three shovel hits in the previous development build.

### Added
- Four event callouts, a special-summon tongue twister, and one complete ambient voice recording played without segmentation.
- Validation for the six-file PCM16 WAV bank.

## 0.3.0 - 2026-12-20 (development patch)

### Added
- Reworked Ganvest into a non-damaging pursuer with Observe, Hunting, Summon and Talk sub-phases.
- Added brief targeted movement stun and networked Pepe minions.
- Added Unity Editor tools for the Pepe prefab and Animator.
- Added Blender action clips for Observe, Summon, Talk and Stun.

## 0.2.1 - 2026-12-20

### Fixed
- Blender 5.x render-engine selection and offline validation.

## 0.2.0 - 2026-12-20

### Added
- Dancing AI state, configurable behaviour, procedural armature and Unity AssetBundle tooling.
- Local NetcodePatcher manifest and Windows Release build/deploy scripts.

## 0.1.0
- Initial mod scaffold, character blockout and setup documentation.
