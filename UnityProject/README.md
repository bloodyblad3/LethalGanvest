# Ganvest Company — Unity asset project

This folder is the Unity authoring project used to build the mod's Windows AssetBundle. It is not a separate generic Lethal Company template.

## Required versions and source assets

- Unity Editor: **2022.3.9f1**.
- The rigged model `Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx` is stored with Git LFS. From the repository root, run `git lfs install` and `git lfs pull` before opening the project.
- The project uses game and BepInEx assemblies from a local Lethal Company / Thunderstore profile.

## Restore local Unity references

From the repository root, run PowerShell:

```powershell
.\tools\setup-unity-dependencies.ps1 -GameDir "C:\path\to\Lethal Company" -ProfileDir "C:\path\to\Thunderstore\profiles\your-profile"
```

The script copies the required game, BepInEx, HookGenPatcher and LethalLib reference assemblies into `UnityProject/Assets/Plugins`. Run it again after changing the game or modding profile.

## Build the AssetBundle

1. Open this `UnityProject` folder with Unity **2022.3.9f1**.
2. Resolve any missing local references before building.
3. In the Unity menu, choose **Ganvest Company → Build Windows AssetBundle**.
4. Confirm that the build completes and creates:

   ```text
   UnityProject/BuildOutput/StandaloneWindows64/ganvestcompany
   ```

The bundle builder includes the Ganvest enemy type and Pepe prefab plus their referenced models, animations, materials and other Unity dependencies.

## Runtime audio

The six voice recordings are intentionally not stored in the AssetBundle. The plugin loads them from `BepInEx/plugins/GanvestCompany/Audio/`; keep the six files in the repository's `Audio/` folder so the release build and Thunderstore packager can copy them into the plugin directory.

## Source assets that must remain

- `Assets/ModAssets/GanvestCompany/` contains the registered Ganvest enemy and Pepe prefabs.
- `Assets/ModAssets/ExampleEnemy/` is the upstream example prefab source used by `SetupGanvestEnemy.cs`; do not remove it without changing that builder first.
- `Assets/GanvestCompany/Animations/` and `Assets/GanvestCompany/Models/` contain the Animator and imported model used by the live prefabs.

The Unity template's third-party license is retained in this folder. See `../ThirdPartyNotices/` for the corresponding notice.