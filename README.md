# Lethal Ganvest

Lethal Ganvest is a custom enemy mod for **Lethal Company**. Ganvest watches and hunts players, briefly stuns nearby targets, dances, and summons networked Pepe minions.

## Features

- Ganvest is defeated after exactly **four shovel hits**.
- Ganvest does not deal direct contact damage. His close-range stun lasts **1.6 seconds** by default.
- A successful stun has a **10% chance** to apply a limp until the player dies or the crew returns to orbit.
- Ganvest can maintain up to **three** networked Pepe minions. Pepe bites deal **12 damage** by default; each Pepe can be defeated with three shovel hits and despawns after 22 seconds.
- Six voice recordings are included. The complete `koko-shneine-pepe.wav` line is played intact and is never split.
- The scanner identifies the enemy as **Ganvest**.

## Dependencies

Required Thunderstore dependencies:

- BepInExPack 5
- LethalLib

**LethalConfig is optional.** Install it only if you want its in-game configuration menu. The mod continues to use its BepInEx configuration without LethalConfig.

## Installation

Install **Lethal Ganvest** through Thunderstore Mod Manager. For multiplayer, every player should use the same mod version so all peers have the required network prefab registrations. The host's combat configuration is authoritative.

The packaged mod files are installed under:

```text
BepInEx/plugins/GanvestCompany/  # legacy runtime folder retained for upgrade compatibility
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

The visible mod name is **Lethal Ganvest**. The internal BepInEx directory and DLL retain their legacy identifiers (`GanvestCompany` / `GanvestCompany.dll`), and the BepInEx GUID/configuration filename are unchanged to preserve existing installations and settings.

Ganvest does not edit the shared `BepInEx/config/BepInEx.cfg` file or change global BepInEx settings.

## Configuration

The BepInEx configuration file remains `BepInEx/config/com.ganvestcompany.ganvestcompany.cfg`. The legacy plugin GUID is intentionally preserved so existing settings remain available after the rename.

| Setting | Default | Purpose |
|---|---:|---|
| `Spawning/Rarity` | 60 | Relative indoor spawn weight; 0 disables spawning |
| `Behaviour/AggressionChance` | 0.68 | Chance to start hunting |
| `Behaviour/DanceChance` | 0.10 | Chance to dance while wandering |
| `Behaviour/WalkSpeed` | 2.6 | Wandering speed |
| `Behaviour/RunSpeed` | 5.5 | Hunting speed |
| `Minions/SummonCooldown` | 25 s | Time between summon attempts |
| `Minions/MaxActivePepe` | 3 | Active Pepe limit |
| `Minions/SpecialSummonChancePercent` | 50% | Chance of the special summon when a slot is free |
| `Minions/PepeAttackDamage` | 12 | Damage per Pepe bite |
| `Combat/StunDuration` | 1.6 s | Player movement lock |
| `Combat/StunCooldown` | 12 s | Per-player stun cooldown |
| `Combat/LegBreakChancePercent` | 10% | Chance of a persistent limp after a stun |
| `Audio/PepeSoundVolume` | 0.75 | Generated Pepe sound volume |
| `Audio/VoiceVolume` | 0.95 | Ganvest voice volume |
| `Jumpscare/Enabled` | false | Enable rare Ganvest screen scares; must be enabled on the host and locally to display |
| `Jumpscare/Volume` | 0.35 | Local jumpscare voice volume |
| `Jumpscare/Delay` | 0.25 s | Local delay before the screen effect |
| `Jumpscare/Cooldown` | 90 s | Server cooldown per player shared by all Ganvest instances |

`Spawning/Rarity` is a relative weight in the indoor-enemy selection pool, not a fixed percentage. The default is 60; the actual selection probability depends on the moon and its other registered enemies. `GanvestEnemyType` retains `PowerLevel = 1` and `MaxCount = 2`, so this does not allow unlimited Ganvest spawns.

Existing BepInEx config values are preserved when defaults change. Existing profiles that still have `Spawning/Rarity = 8` must change it to `60` manually to use the new default. For consistent multiplayer behavior, change combat settings on the host.

### Optional rare jumpscare

The jumpscare is **off by default**. To use it, the host enables `Jumpscare/Enabled` so Ganvest can schedule events; each client can also leave that setting disabled locally to opt out of the screen effect, or tune their own volume and delay. Each active Ganvest checks every 25–35 seconds. When a living player is within 10 metres, a 25% roll can send a scare to that one player. A shared 60-second per-player cooldown prevents another Ganvest from immediately targeting the same player.

The new default cooldown is 60 seconds. BepInEx preserves saved settings from older installs, so an existing profile that still has `Jumpscare/Cooldown = 90` must change it to `60` manually to use the new default. The effect is a brief dark overlay and a stylized portrait with a short existing Ganvest voice clip. It does not use camera shake, flashing lights, strobing, or input lock. The short voice can still be startling; lower `Jumpscare/Volume` or keep the feature disabled if preferred.

## Build from source (Windows)

The repository contains source and Unity project files, not a ready-to-install DLL or built AssetBundle. A release package must be built locally.

The rigged FBX used by the Unity project is stored with Git LFS. After cloning, install Git LFS and retrieve the model object before opening Unity:

```powershell
git lfs install
git lfs pull
```

1. Install the .NET SDK, BepInExPack and Lethal Company.
2. Open `UnityProject/` with **Unity 2022.3.9f1**. Ensure the local game references are set up, then run **Lethal Ganvest → Build Windows AssetBundle**. The output is `UnityProject/BuildOutput/StandaloneWindows64/ganvestcompany`.
3. From the repository root, build and patch the plugin against the installed game:

   ```powershell
   .\tools\build-release.ps1 -GameDir "C:\path\to\Lethal Company" -NoDeploy
   ```

4. Ensure all six validated recordings are present under `Audio/`, then create the Thunderstore ZIP:

   ```powershell
   .\tools\package-thunderstore.ps1 -Version 0.4.0
   ```

The package script requires the locally generated Release DLL and Windows AssetBundle. It validates all six WAV files and creates a 256×256 Thunderstore icon from `Thunderstore/icon-source.png`.

The GitHub Actions workflow performs project-contract checks and a compile-only CI build. It does **not** run Unity, build the AssetBundle, run NetcodePatcher against an installed game, or perform in-game tests.

## License and third-party notices

The repository includes the upstream Unity template license under `UnityProject/LICENSE` and the corresponding notice in `ThirdPartyNotices/`. These notices cover the identified third-party template material; they do not declare a license for the original Lethal Ganvest mod or its recordings.