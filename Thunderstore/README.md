# Ganvest Company

A new custom enemy for Lethal Company. Ganvest watches, hunts, briefly stuns players, talks, dances, and summons small Pepe minions to join the chase.

## Features

- Ganvest takes exactly **4 shovel hits** to defeat.
- Ganvest does not deal direct contact damage; his close-range stun lasts 1.6 seconds by default.
- A successful stun has a 10% default chance to leave the target limping until death/revive or return to orbit.
- Summons up to 3 networked Pepe minions. Their bites deal 12 damage by default and Pepe can be defeated with shovels.
- Pepe have procedural spatial sounds for spawning, biting and being hit; no extra audio files are required.
- Ganvest uses six voice recordings: four contextual callouts, a special-summon tongue twister, and one complete ambient voice line.
- The scanner identifies the enemy as **Ganvest**.

## Installation

Install **Ganvest Company** through Thunderstore Mod Manager for Lethal Company. The package declares BepInExPack, LethalLib and LethalConfig dependencies; the manager will install required dependencies.

Open the in-game LethalConfig menu to adjust the mod's BepInEx settings. Combat values such as stun duration, leg-break chance, Pepe bite damage and special-summon chance are read at runtime and take effect on the next eligible action.

All players in a multiplayer lobby should use the same mod version so enemy and Pepe network prefabs are available consistently. For consistent combat settings, the host should keep the same Ganvest config values as the other players.

## First launch

Ganvest checks the BepInEx Chainloader setting in `BepInEx/config/BepInEx.cfg`.

- If `HideManagerGameObject = false`, the mod backs up the original config to `BepInEx.cfg.ganvest-backup` and changes only this setting to `true`.
- If the setting is already `true`, the config is left untouched.
- BepInEx reads this setting before loading plugins, so restart the game once if Ganvest reports that it changed the setting.

The backup is kept beside the original config and is not overwritten.

## Audio

The release includes all six voice files. The complete `koko-shneine-pepe.wav` ambient recording (Pepe, Shneine, fa, watafa and watafo) is played from beginning to end as one clip; it is never split at pauses. The special tongue-twister recording is rolled on every summon attempt that has at least one free Pepe slot (50% default chance); it summons up to three Pepe, limited by available slots.

## Compatibility

- Lethal Company
- BepInEx 5
- LethalLib
- LethalConfig (in-game configuration menu)

Report bugs and compatibility issues at the [GitHub repository](https://github.com/bloodyblad3/ganvestcompany).

Only original or properly licensed audio recordings should be redistributed with this mod.
