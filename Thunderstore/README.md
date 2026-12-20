# Lethal Ganvest

A custom pursuer for Lethal Company. Ganvest watches, hunts, stuns, talks, dances, and summons small Pepe minions.

## Features

- Ganvest takes exactly **4 shovel hits** to defeat.
- Ganvest does not deal direct contact damage; his close-range stun lasts 1.6 seconds by default.
- A successful stun has a 10% default chance to leave the target limping until death/revive or return to orbit.
- Summons up to 3 networked Pepe minions. Their bites deal 12 damage by default; each Pepe can be defeated with three shovel hits.
- Pepe have procedural spatial sounds for spawning, biting and being hit.
- Six voice recordings are included. The complete `koko-shneine-pepe.wav` ambient line is played as one intact clip.
- The scanner identifies the enemy as **Ganvest**.

## Installation

Install **Lethal Ganvest** through Thunderstore Mod Manager for Lethal Company.

Required dependencies are **BepInExPack** and **LethalLib**. **LethalConfig is optional** and only adds an in-game configuration menu; it is not required to run the mod.

For multiplayer, every player should use the same mod version so enemy and Pepe network prefabs are available consistently. The host's combat configuration is authoritative; client-side combat config values do not override it.

## Configuration

BepInEx settings are stored in `BepInEx/config/com.ganvestcompany.ganvestcompany.cfg`. LethalConfig users can also edit these settings in its in-game menu. The old BepInEx GUID is deliberately retained so an update from the previous Ganvest Company build keeps its existing configuration.

### Rare jumpscare (enabled by default)

The host must have `Jumpscare/Enabled = true` to schedule events, and each client must also have it enabled to display the effect. Clients can opt out independently by setting it to `false`. Each Ganvest checks at random 25–35 second intervals. If a living player is within 10 metres and off cooldown, one player is selected and has a 40% chance of receiving the scare. A shared 30-second per-player cooldown applies across all Ganvest instances.

The selected player sees a brief dark overlay and a procedurally drawn portrait with a random voice clip: `pepe.wav` is chosen for 40% of scares; the other 60% are split evenly between `fa.wav`, `shneine.wav`, and `watafa.wav`. The long `ehal-pepe-rmx.wav` remains reserved for the special summon. The screen effect lasts about 0.64 seconds after the default 0.25-second delay. It does not deal damage, stun, lock controls, shake the camera, alter game speed, or flash/strobe. It stops if the player dies or the scene unloads. The default `Jumpscare/Volume = 1.0` is the maximum value exposed by the mod; reduce it if needed. Existing BepInEx profiles preserve saved values: set `Jumpscare/Enabled = true` manually if an older profile still has it set to `false`, set `Jumpscare/Volume = 1.0` if it still has `0.35`, and set `Jumpscare/Cooldown = 30` if it still has `60` or `90`.

## Compatibility

- Lethal Company
- BepInEx 5
- LethalLib
- LethalConfig (optional configuration UI)

Ganvest does not modify the shared BepInEx configuration file or global settings.

Report bugs and compatibility issues at the [GitHub repository](https://github.com/bloodyblad3/ganvestcompany).

Only original or properly licensed audio recordings should be redistributed with this mod.