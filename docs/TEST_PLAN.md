# Ganvest Company verification plan

This plan separates checks that can be automated from those that require the actual game.

## Automated checks

Run from the repository root:

```powershell
python tools/validate_project.py
python tools/validate_audio.py
python tools/validate_audio.py --strict
```

- `validate_project.py` checks project XML/tool manifest, source structure, AI/animation contracts, GLB dimensions/parts, OBJ/MTL link, Unity bundle naming, and Python syntax.
- `validate_audio.py` checks the six expected WAV files for PCM 16-bit, 44.1 kHz, non-empty audio and short duration. Missing clips are expected until the user supplies recordings; `--strict` is required for final packaging.
- A successful offline check does not establish that the C# plugin compiles or that the enemy works in-game.

## Local build checks

1. Install BepInExPack and HookGenPatcher, launch the game once, and verify MMHOOK assemblies are generated.
2. Download the MIT `LC-ExampleEnemy` project and run `SETUP-PROJECT.py`.
3. Run the v13 Blender generator, inspect/refine the generated armature and ten clips, export the FBX.
4. Build the Debug plugin DLL and copy it into Unity `Assets/Plugins` so Unity can resolve `GanvestPepeAI`.
5. Open the Unity project in 2022.3.9f1. Run `Create or Rebuild Pepe Prefab`, `Update Animator for 0.3.0`, and `Build Windows AssetBundle` from the `Ganvest Company` menu. Preserve the existing three EnemyAI Behaviour States in their original order.
6. Build the plugin in Release and confirm NetcodePatcher reports success.
6. Build Release again; verify the patched DLL, `ganvestcompany` bundle, and available WAVs are deployed under `BepInEx/plugins/GanvestCompany`.

## Historical v0.2.x single-player checks

- Game reaches the main menu without plugin load exceptions.
- BepInEx log says the enemy was registered and no missing bundle/asset messages appear.
- Ganvest spawns in an indoor area and can navigate doors/corridors without getting permanently stuck.
- Wandering, Observe, random dance, hunt, summoning, targeted stun, Pepe attacks, shovel damage/death, commander-death cleanup and escape whisper all work.
- Voice clips are spatial, audible at distance, and do not play as flat 2D audio.
- Missing optional audio logs warnings but does not crash the plugin.

## Historical v0.2.x multiplayer checks (at least two players)

- Host and client see the same spawned enemy and its movement remains stable.
- Only the owner/server determines random mood transitions and attack damage.
- All connected players hear the same voice/animation events once each.
- Client joining after the enemy has spawned does not break AI state or audio.
- Killing/stunning the enemy on either player's screen does not create duplicate death or damage events.

## Release gate

Do not call the mod complete or publish a release until the actual DLL builds, the Unity AssetBundle loads in-game, the audio clips are present/licensed, and the multiplayer checklist passes.


## Version 0.3.0 — Ganvest + Pepe combat test

### Solo
- [ ] Ganvest observes the player before beginning a chase.
- [ ] Ganvest deals **zero direct damage** on contact.
- [ ] A close-range stun disables movement for about 0.8s and cannot repeat on the same player for 12s.
- [ ] Regular summon creates no more than two Pepe.
- [ ] Rare special summon can create three Pepe when all global slots are free.
- [ ] Active plus reserved Pepe never exceeds three, even with two Ganvest alive.
- [ ] Pepe navigate around room geometry and do not bite through walls.
- [ ] Each Pepe bite deals 8 damage, with a 2s per-frog cooldown.
- [ ] Three shovel hits kill a Pepe; it despawns after 22s or shortly after Ganvest dies.
- [ ] After escaping beyond the chase radius, only the escaping player hears the filtered voice whispers.
- [ ] Missing optional `ehali_pepe.wav` falls back to `fa.wav` without errors.

### Multiplayer
- [ ] Host and client see the same networked Pepe instances.
- [ ] Pepe movement and despawn replicate correctly.
- [ ] Pepe damage is applied once per bite, not once per client.
- [ ] Stun is applied only to the targeted player.
- [ ] Escape whisper plays only for the escaped player.
- [ ] The global three-Pepe cap is respected across multiple Ganvest instances.
- [ ] No RPC, prefab-registration, or missing-asset errors appear in `LogOutput.log`.


## 0.4.0 release checks

- [ ] Install from the Thunderstore ZIP in a clean Thunderstore Mod Manager profile.
- [ ] Confirm the first launch changes only `[Chainloader] HideManagerGameObject=false` to `true`, creates `BepInEx.cfg.ganvest-backup`, and logs that a restart is required.
- [ ] Relaunch and verify the Chainloader setting is `true` and Ganvest remains active after scene changes.
- [ ] Verify the scan node displays `Ganvest`.
- [ ] Hit Ganvest with a shovel: the first three hits must leave it alive; the fourth must kill it.
- [ ] Verify fa, pepe, sheine and watafa callouts; verify the tongue twister on a special triple summon; verify koko-shneine-pepe.wav plays from start to finish as one intact ambient line without being split.
- [ ] Test two players: all clients see/hear the same Ganvest and Pepe, and the four-hit counter is authoritative.
