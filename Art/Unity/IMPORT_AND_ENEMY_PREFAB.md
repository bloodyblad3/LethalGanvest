# Importing Ganvest and configuring the enemy prefab

## Required editor

Use **Unity 2022.3.9f1** for the AssetBundle. This is the exact game editor version documented by the Lethal Company Modding Wiki.

## Base project and script reference

1. Download/clone the MIT-licensed `Hamunii/LC-ExampleEnemy` project into the same development workspace (it contains the game-compatible Unity project and correct prefab dependencies). Its complete Unity project is not duplicated in this source pack.
2. Run its `SETUP-PROJECT.py` on a Windows development machine with Lethal Company, BepInExPack and HookGenPatcher installed. Launch the modded game once so MMHOOK assemblies are generated.
3. Copy `GanvestCompany.dll` into the Unity project's `Assets/Plugins` before creating the prefab component. AssetBundles do not contain C# scripts; Unity must serialize a reference to the compiled DLL component.
4. Import `Ganvest_Cursed_Rigged.fbx` once the Blender rigging script has been run. Do not use the GLB/OBJ blockout as the final animated asset.

## Prefab contract

Start with the working ExampleEnemy prefab and replace its visual mesh/Animator Controller. Keep the ExampleEnemy gameplay hierarchy and required components rather than creating a bare mesh prefab from scratch. Assign:

- `GanvestEnemyAI` (script from `GanvestCompany.dll`)
- `NetworkObject`
- `NavMeshAgent`
- `Animator` with the imported rig and the clips below
- `CreatureSFX`, `CreatureVoice`, `Eye`
- `Collision` child with `EnemyAICollisionDetect`, trigger collider, Rigidbody, `Enemy` tag and `Enemies` layer
- Scan node and map-dot components/layers copied from the working base prefab

Configure `EnemyAI.AIIntervalTime` to `0.2`. The `Behaviour States` collection must contain **exactly these three entries in this order**:

| Index | Name | Notes |
|---:|---|---|
| 0 | Wandering | Default movement / search |
| 1 | Hunting | Fast chase |
| 2 | Dancing | Stops navigation while dance animation runs |

If the state list is shorter or differently ordered, state transitions will be invalid.

## Animator contract

The controller needs trigger parameters with these exact names:

- `Walk`
- `Run`
- `Dance`
- `Attack`

Import the FBX actions as clips named `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`. Set Idle/Walk/Run/Dance to loop where appropriate. Configure the controller transitions from Any State by the named trigger, and add a return from Dance to locomotion. Death should be a terminal state.

## EnemyType

Create an EnemyType asset named exactly `GanvestEnemyType`, assign the configured prefab to `enemyPrefab`, and keep it in an editor-visible project folder. Start with a conservative max count and spawn weight. The plugin binds the spawn weight to the BepInEx config and registers the enemy for `Levels.LevelTypes.All` using the default spawn type.

## AssetBundle

1. In Unity, choose `Ganvest Company > Build Windows AssetBundle`.
2. The build script searches for an `EnemyType` asset whose filename is `GanvestEnemyType`, assigns it the `ganvestcompany` bundle label, and builds for `StandaloneWindows64`.
3. Copy the resulting file `UnityProject/BuildOutput/StandaloneWindows64/ganvestcompany` beside `GanvestCompany.dll` in the plugin folder.
4. Install `pepe.wav`, `shneine.wav`, and `fa.wav` into the plugin's `Audio` folder.

The plugin logs an explicit error when the bundle/asset is missing. It cannot spawn the enemy until a valid EnemyType and network-ready prefab are present.
