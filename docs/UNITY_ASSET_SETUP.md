# Unity AssetBundle setup

Use Unity **2022.3.9f1** for the game AssetBundle. This is the Lethal Company editor version stated in the official custom-enemy guide. UnityNetcodePatcher's separate `-uv` argument is `2022.3.62` (with NGO `1.12.2` and transport `1.0.0`); do not mistake that CLI compatibility target for the Unity Editor version.

## Source template

Use the MIT-licensed `https://github.com/Hamunii/LC-ExampleEnemy` project as the complete reference for the Unity project, required game/BepInEx/MMHOOK assemblies, and enemy prefab hierarchy. Run its `SETUP-PROJECT.py` on a Windows machine where Lethal Company and BepInEx are installed and HookGenPatcher has generated MMHOOK after one game launch.

## Model and script

1. Run `Art/Blender/create_ganvest_cursed.py` in Blender 4.5 LTS. It generates `Ganvest_Cursed_Rigged.blend` and `Ganvest_Cursed_Rigged.fbx` with a first-pass armature and `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death` actions. Inspect/refine weights before shipping.
2. Build `Plugin/GanvestCompany.csproj` in Release after restoring the local .NET tool manifest (`dotnet tool restore` in `Plugin/`). The patched DLL must be copied to `UnityProject/Assets/Plugins` before attaching `GanvestEnemyAI` to the prefab.
3. Import the FBX and configure the Animator with `Walk`, `Run`, `Dance`, `Attack` triggers. The AI has exactly three behavior states: `Wandering` (0), `Hunting` (1), and `Dancing` (2). Configure the Behaviour States list in the same order and set AI Interval Time to 0.2 seconds.

## Prefab and EnemyType

Start from the working `ExampleEnemy` prefab; preserve its NetworkObject, NavMeshAgent, collision child (EnemyAICollisionDetect, trigger collider, Rigidbody, Enemy tag and Enemies layer), ScanNode, MapDot, CreatureSFX, CreatureVoice and Eye hierarchy. Replace the visual mesh/Animator, add `GanvestEnemyAI`, and assign every serialized reference.

Create a ScriptableObject asset file named exactly `GanvestEnemyType.asset`, with its EnemyType `enemyPrefab` assigned to the configured prefab. The editor menu script searches for this asset and labels it `ganvestcompany`.

## Build and install

In Unity select `Ganvest Company > Build Windows AssetBundle`. The editor script builds `StandaloneWindows64` and writes `UnityProject/BuildOutput/StandaloneWindows64/ganvestcompany`. Copy this file beside `GanvestCompany.dll`. Add local/authorized voice clips as `Audio/pepe.wav`, `Audio/shneine.wav`, and `Audio/fa.wav`.

No DLL or AssetBundle can be considered release-ready until the game launches, the enemy spawns, damage/death works, and a two-player test confirms state/voice synchronization.
