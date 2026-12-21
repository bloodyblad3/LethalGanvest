# Lethal Ganvest

**Lethal Ganvest adds a server-authoritative enemy to Lethal Company.** Ganvest hunts players, stuns nearby targets, summons networked Pepe minions, dances while wandering, and can trigger local screen jumpscares.

**Current Thunderstore release: 1.0.0.**

## Features

- Ganvest requires four shovel hits to defeat.
- Ganvest does not deal direct health damage; its close-range attack applies a movement stun.
- A successful stun has a 10% default chance to apply a limp until the player dies, is revived, or the crew returns to orbit.
- Ganvest summons two Pepe normally or up to three with the special summon, subject to the active-minion limit.
- Pepe minions bite for 12 damage by default, take three shovel hits to defeat, and despawn after 22 seconds.
- Ganvest can dance while wandering when no player is nearby.
- Six WAV recordings provide Ganvest voice lines; the ambient `koko-shneine-pepe.wav` recording plays as one complete clip.
- Jumpscares check every 25–35 seconds per Ganvest; a selected living player within 10 metres has a 40% chance to receive one.
- A 30-second cooldown is shared per player across Ganvest instances; each client can disable the local screen effect.
- Jumpscare audio is random: `pepe.wav` is selected 40% of the time; `fa.wav`, `shneine.wav`, and `watafa.wav` share the remaining 60%.

## Dependencies

Required Thunderstore packages:

- `BepInEx-BepInExPack-5.4.2100`
- `Evaisa-LethalLib-1.2.0`

Optional:

- `AinaVT-LethalConfig-1.4.6` — adds an in-game configuration menu. It is a soft dependency and is not required to load the mod.

## Installation

1. Open Thunderstore Mod Manager and select **Lethal Company**.
2. Create or select a profile, search for **LethalGanvest**, and install it. Allow Thunderstore Mod Manager to install the required dependencies.
3. Launch the game from that modded profile.

## Configuration

Settings are stored in `BepInEx/config/com.ganvestcompany.ganvestcompany.cfg`. LethalConfig can display these `ConfigEntry` settings when installed.

| Setting | Default | Description |
|---|---:|---|
| `Spawning/Rarity` | `60` | Relative indoor-enemy spawn weight, not a percentage. `0` disables spawning. Range: `0–1000`. |
| `Behaviour/AggressionChance` | `0.68` | Chance to begin hunting when a player is within detection range. Range: `0–1`. |
| `Behaviour/DanceChance` | `0.10` | Chance to dance during a wandering check when no player is nearby. Range: `0–1`. |
| `Behaviour/WalkSpeed` | `2.6` | Movement speed while wandering. Range: `0.5–10`. |
| `Behaviour/RunSpeed` | `5.5` | Movement speed while hunting. Range: `0.5–15`. |
| `Minions/SummonCooldown` | `25` s | Cooldown between Pepe summoning attempts. Range: `5–180` s. |
| `Minions/MaxActivePepe` | `3` | Maximum number of active summoned Pepe minions. Range: `1–3`. |
| `Combat/StunDuration` | `1.6` s | Duration of the movement lock caused by Ganvest's stun. Range: `0.3–4` s. |
| `Combat/StunCooldown` | `12` s | Per-player cooldown between Ganvest stuns. Range: `5–120` s. |
| `Combat/LegBreakChancePercent` | `10`% | Chance that a successful stun applies a persistent limp. Range: `0–100`%. |
| `Minions/SpecialSummonChancePercent` | `50`% | Chance to use the special three-Pepe summon on an attempt when a slot is free. Range: `0–100`%. |
| `Minions/PepeAttackDamage` | `12` | Damage dealt by each Pepe bite. Range: `1–50`. |
| `Audio/PepeSoundVolume` | `0.75` | Volume of generated Pepe spawn, bite, and hit sounds. Range: `0–1`. |
| `Audio/VoiceVolume` | `0.95` | Volume of Ganvest's spatial voice clips. Range: `0–1`. |
| `Jumpscare/Enabled` | `true` | Allows the host to schedule jumpscares and the local client to display them. Each client can opt out. |
| `Jumpscare/Volume` | `1.0` | Local jumpscare voice volume. `1` is the maximum. Range: `0–1`. |
| `Jumpscare/Delay` | `0.25` s | Local delay before the screen effect begins. Range: `0–2` s. |
| `Jumpscare/Cooldown` | `30` s | Server-authoritative cooldown per player, shared by all Ganvest instances. Range: `30–300` s. |

`Spawning/Rarity` is a relative weight in the moon's indoor-enemy selection pool. It does not represent a fixed spawn percentage. The enemy type uses `PowerLevel = 1` and `MaxCount = 2`.

## Compatibility and known limitations

- Install the same mod version on the host and every client. Ganvest and Pepe use networked prefabs.
- The host owns enemy AI and combat settings. Jumpscare scheduling requires `Jumpscare/Enabled = true` on the host; a client also needs it enabled locally to see the effect.
- BepInEx keeps saved configuration values when the mod is updated. Changing a default in a new release does not overwrite an existing profile's value.
- LethalConfig is optional. The plugin declares it as a soft dependency; the mod does not require LethalConfig to load.
- The repository's GitHub workflow performs static checks and a compile-only plugin build. It does not build the Unity AssetBundle, run NetcodePatcher against an installed game, or perform in-game multiplayer tests.

## Author and licensing

- Author / repository: [bloodyblad3](https://github.com/bloodyblad3) — [Lethal Ganvest](https://github.com/bloodyblad3/ganvestcompany).
- No repository-root license is declared for the original Lethal Ganvest code, models, or audio recordings. Do not assume they are licensed for redistribution.
- The included `LC-ExampleEnemy` template material is covered by the MIT notice in `ThirdPartyNotices/LC-ExampleEnemy-MIT.txt`; that notice does not license the original mod or its audio.
- The audio folder's README requires recordings to be owned by the uploader or cleared for redistribution.
