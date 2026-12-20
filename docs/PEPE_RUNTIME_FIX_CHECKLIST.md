# Pepe runtime reference — fix checklist

## Scope

Resolve the runtime condition where Ganvest logs that the Pepe prefab was registered during plugin startup, but later refuses to summon Pepe because `GanvestPlugin.PepePrefab` is null.

Do not change Ganvest's intended behaviour, spawn limits, Pepe combat tuning, Unity prefab hierarchy, or AssetBundle naming unless evidence shows they are involved.

## Findings from source and logs

- [x] `GanvestPlugin.RegisterEnemyFromBundle()` loads the exact Pepe asset, validates its `NetworkObject`, registers it, and stores it in the static `PepePrefab` property.
- [x] `GanvestEnemyAI.BeginSummon()` is where the reported warning is emitted. Its condition is specifically `GanvestPlugin.PepePrefab == null`; this is not a NavMesh or network-spawn failure.
- [x] The only normal null assignments to that property in the current source are the invalid-prefab guard and `GanvestPlugin.OnDestroy()`. A successful registration log rules out the invalid-prefab branch for that load.
- [x] `OnDestroy()` currently clears the shared static reference without checking whether the destroying component owns it. This is a lifecycle hazard and is hardened below.
- [x] The BepInEx warning “Skipping ... because a newer version exists” means multiple copies with the same plugin GUID were discovered; the loader selects one version and skips the other. A timestamped backup was previously placed under the profile's `BepInEx/plugins` directory, so it must be moved outside the scanned plugin tree before the next in-game check.
- [x] After fixing NU1605, CI compiled the DLL but its post-build NetcodePatcher invocation failed with generic Windows process error 9020. The patcher is now gated to local Release builds; CI performs restore and compile-only validation using the pinned game reference assemblies.
- [x] Existing GitHub Actions run fails before compilation with NU1605: `LethalCompany.GameLibs.Steam 81.0.5-ngd.0` requires `UnityEngine.Modules >= 2022.3.62`, while the project pins `2022.3.9`.

## Implementation checklist

- [x] Log the exact DLL path and Unity component instance for each plugin load.
- [x] Prevent a second `GanvestPlugin` component from initializing shared static state.
- [x] Clear shared static state in `OnDestroy()` only when the destroying component is the active instance.
- [x] Make summon-time diagnostics distinguish a lost runtime reference from an AssetBundle lookup failure.
- [x] Capture the validated prefab reference once for a spawn group.
- [x] Align and pin CI compile-time Unity/GameLibs packages to resolve NU1605.
- [x] Run the existing offline project validator in GitHub Actions and add a regression assertion for lifecycle ownership.
- [x] Keep NetcodePatcher enabled for local Release builds while skipping its unsupported CI invocation.
- [x] Obtain a green GitHub Actions build (project validation, NuGet restore, and Release DLL compilation all passed on the current PR revision; NetcodePatcher is intentionally a local-only step).

## Required local verification

The GitHub connector cannot launch the user's Unity Editor or Lethal Company installation. After the branch build is green:

- [ ] Move every `GanvestCompany.backup.*` folder out of `BepInEx/plugins`; leave exactly one active `GanvestCompany.dll` and its matching `ganvestcompany` bundle in the plugin folder.
- [ ] Build/deploy the Release DLL with the user's local game assemblies and NetcodePatcher.
- [ ] Rebuild the Windows AssetBundle only if the local bundle does not already contain the validated Pepe prefab.
- [ ] Launch a solo game and confirm the log identifies the active DLL path, registers Pepe, begins summoning, and reports spawned Pepe instances without a null-reference warning.
- [ ] Repeat with a second player and verify the network prefab spawns on both clients.

## Boundaries

A successful CI build validates source compilation against the pinned NuGet game libraries. It does not replace the required local AssetBundle and in-game tests.
