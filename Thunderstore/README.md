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

### Optional rare jumpscare

The jumpscare is disabled by default. The host must enable `Jumpscare/Enabled` to schedule events; each client can independently leave it disabled to opt out locally. Ganvest checks every 25–35 seconds and has a 25% chance to scare one living player within 10 metres. A 60-second cooldown is shared per player across Ganvest instances.

The 60-second cooldown is the default for new installs. Existing BepInEx configs retain their saved value, so older profiles with `Jumpscare/Cooldown = 90` must change it to `60` manually. The effect uses a brief dark overlay, a stylized portrait and an existing short voice clip. There are no flashing lights, strobe effects or camera shake. The sound can be startling; use `Jumpscare/Volume` to lower it or leave the feature off.

## Compatibility

- Lethal Company
- BepInEx 5
- LethalLib
- LethalConfig (optional configuration UI)

Ganvest does not modify the shared BepInEx configuration file or global settings.

Report bugs and compatibility issues at the [GitHub repository](https://github.com/bloodyblad3/ganvestcompany).

Only original or properly licensed audio recordings should be redistributed with this mod.