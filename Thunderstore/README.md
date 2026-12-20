# Ganvest Company

A new custom enemy for Lethal Company. Ganvest watches, hunts, briefly stuns players, talks, dances, and summons small Pepe minions to join the chase.

## Features

- Ganvest takes exactly **4 shovel hits** to defeat.
- Ganvest does not deal direct contact damage; his close-range effect is a brief movement stun.
- Summons up to 3 networked Pepe minions. Pepe bite players and can be defeated with shovels.
- Ganvest uses six voice recordings: four contextual callouts, a special-summon tongue twister, and one complete ambient voice line.
- The scanner identifies the enemy as **Ganvest**.

## Installation

Install **Ganvest Company** through Thunderstore Mod Manager for Lethal Company. The package declares BepInExPack and LethalLib dependencies; the manager will install required dependencies.

All players in a multiplayer lobby should use the same mod version so enemy and Pepe network prefabs are available consistently.

## First launch

Ganvest checks the BepInEx Chainloader setting in `BepInEx/config/BepInEx.cfg`.

- If `HideManagerGameObject = false`, the mod backs up the original config to `BepInEx.cfg.ganvest-backup` and changes only this setting to `true`.
- If the setting is already `true`, the config is left untouched.
- BepInEx reads this setting before loading plugins, so restart the game once if Ganvest reports that it changed the setting.

The backup is kept beside the original config and is not overwritten.

## Audio

The release includes all six voice files. The complete `koko-shneine-pepe.wav` ambient recording (Pepe, Shneine, fa, watafa and watafo) is played from beginning to end as one clip; it is never split at pauses. The special tongue-twister recording is used during rare triple-Pepe summons.

## Compatibility

- Lethal Company
- BepInEx 5
- LethalLib

Report bugs and compatibility issues at the [GitHub repository](https://github.com/bloodyblad3/ganvestcompany).

Only original or properly licensed audio recordings should be redistributed with this mod.
