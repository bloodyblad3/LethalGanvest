# Ganvest Company 0.3.1 — local integration checklist

 > **Runtime note:** Version 0.4.0 checks `BepInEx.cfg` during startup. If `[Chainloader] HideManagerGameObject` is `false`, it backs up the original config and changes only that value to `true`. Restart the game once for the setting to take effect.

This patch changes C# source and adds Unity/Blender editor tools. It does **not** contain a compiled DLL, game-specific AssetBundle, or voice recordings. Build those locally with the exact Lethal Company installation and Unity Editor used by the project.

## 1. Update the local project

Close Lethal Company and Unity. In PowerShell:

```powershell
cd D:\\LethalMods\\GanvestCompany
git fetch origin
git switch fix/pepe-prefab-runtime-reference
git pull --ff-only
```

Check `git status --short` first and preserve any local edits you have not committed. The private runtime host keeps the AssetBundle, Pepe prefab and voice bank alive independently. The plugin also enables `HideManagerGameObject` when the user's config is false, because this game/profile has demonstrated that the manager must be hidden for Ganvest to remain active.

## 2. Generate the v13 rigged model

From `D:\LethalMods\GanvestCompany` in PowerShell:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' --background --python '.\Art\Blender\create_ganvest_cursed_v13_behavior.py'
```

Expected outputs beside the script: `Ganvest_Cursed_Rigged.blend` and `Ganvest_Cursed_Rigged.fbx`. The v13 script preserves the v12 idle gesture, adds `Observe`, `Summon`, `Talk`, `Stun`, and exaggerates Walk/Run. The script has only been syntax-checked outside Blender; inspect the generated clips before using them.

Copy/reimport the FBX into the existing Unity model folder:

```powershell
Copy-Item '.\Art\Blender\Ganvest_Cursed_Rigged.fbx' '.\UnityProject\Assets\GanvestCompany\Models\Ganvest_Cursed_Rigged.fbx' -Force
```

If the model folder differs, use your existing imported FBX path. Keep the same filename.

## 3. Build the Debug DLL for Unity

Use the game directory and the active Thunderstore profile's BepInEx core:

```powershell
$GameDir = 'D:\games\SteamLibrary\steamapps\common\Lethal Company'
$BepInExCore = Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\core'
dotnet build '.\Plugin\GanvestCompany.csproj' -c Debug "/p:GameDir=$GameDir" "/p:BepInExDir=$BepInExCore"
Copy-Item '.\Plugin\bin\Debug\netstandard2.1\GanvestCompany.dll' '.\UnityProject\Assets\Plugins\GanvestCompany.dll' -Force
```

The DLL in `UnityProject\Assets\Plugins` is needed so Unity can resolve `GanvestPepeAI` on the generated prefab. Do not copy a Debug DLL into the game profile.

## 4. Run Unity Editor tools

Open `UnityProject` in **Unity 2022.3.9f1** and wait for scripts/FBX to import. In the menu `Ganvest Company`, run in this order:

1. `Create or Rebuild Pepe Prefab` — generates `Assets/ModAssets/GanvestCompany/GanvestPepe.prefab`.
2. `Update Animator for 0.3.0` — imports the four new action clips into the existing `GanvestAnimator` and preserves existing locomotion/death states.
3. `Build Windows AssetBundle` — includes both `GanvestEnemyType` and `GanvestPepe`.

**Rendering requirement:** Pepe's five materials must use `HDRP/Lit`, not Unity's Built-in `Standard` shader. The prefab generator now upgrades already-existing material assets to `HDRP/Lit` as well as creating new ones. After updating the source, run `Create or Rebuild Pepe Prefab` first and then rebuild the Windows AssetBundle; deploying only the DLL does not update these materials.

Check Unity Console for errors after each step. The Ganvest prefab's EnemyAI Behaviour States must remain `Wandering`, `Hunting`, `Dancing` in that order. Do not add new EnemyAI behaviour-state entries for Observe/Summon/Talk/Stun; they are animation/timing sub-phases.

## 5. Release build/deploy

Run the same `build-release-thunderstore.ps1` workflow that successfully built v0.2.0, using `$GameDir` and `$BepInExCore` for profile `self`. It must rebuild Release, patch with NetcodePatcher, copy the freshly built AssetBundle and DLL, and report a successful deployment. The release helper must run only after the Unity AssetBundle exists.

## 6. Audio files

Place all six recordings in `Audio` before Release so the build script copies them into the plugin folder:

- `fa.wav` — hunt begins.
- `pepe.wav` — regular Pepe summon.
- `sheine.wav` — observation / returning to wandering.
- `watafa.wav` — close-range stun.
- `tongue_twister.wav` — rare special triple-Pepe summon.
- `random_phrases.wav` — a compilation of Ganvest phrases. Runtime automatically splits it at quiet gaps (leave at least about 0.2s between phrases) and randomly selects a segment for ambient chatter.

Use signed 16-bit PCM, 44.1 kHz, mono or stereo. Legacy aliases `shene.wav`, `shneine.wav` and `ehali_pepe.wav` are accepted for the sheine and tongue-twister slots. Use only recordings you own or have permission to redistribute.

Validate with `python .\tools\validate_audio.py`, then use `python .\tools\validate_audio.py --strict` before packaging.

## 7. Text-only test checklist

Run a moon solo, then a lobby with a second player. Capture diagnostics without screenshots:

```powershell
$log = Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\LogOutput.log'
Select-String -Path $log -Pattern 'Ganvest|Pepe|ERROR|Exception' | ForEach-Object { $_.Line }
```

Verify: Ganvest observes then chases; Ganvest never damages players directly; short stun works and respects its per-player cooldown; regular summon produces up to two Pepe; rare summon can produce three; global active-plus-reserved count never exceeds three, even with multiple Ganvest; Pepe path around obstacles, bite for 8 damage, take three shovel hits, and despawn after 22 seconds or shortly after their commander dies; escape whisper is heard only by the player who escaped; both clients see the same Pepe and hear world voice once.

Do not publish until the Release compile, AssetBundle load, solo test and multiplayer test all pass.
