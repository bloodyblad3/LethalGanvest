#!/usr/bin/env python3
"""Offline sanity checks for Ganvest Company source, 3D assets, and build metadata."""
from pathlib import Path
import ast
import json
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []
notes: list[str] = []

# Project/build metadata.
try:
    thunderstore_manifest = json.loads((ROOT / "Thunderstore/manifest.json").read_text(encoding="utf-8"))
    if thunderstore_manifest.get("version_number") != "0.4.0":
        errors.append("Thunderstore manifest version must match 0.4.0")
    if "BepInEx-BepInExPack-5.4.2100" not in thunderstore_manifest.get("dependencies", []):
        errors.append("Thunderstore manifest is missing BepInExPack dependency")
    if "Evaisa-LethalLib-1.2.0" not in thunderstore_manifest.get("dependencies", []):
        errors.append("Thunderstore manifest is missing LethalLib dependency")
    if "AinaVT-LethalConfig-1.4.6" not in thunderstore_manifest.get("dependencies", []):
        errors.append("Thunderstore manifest is missing LethalConfig dependency")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid Thunderstore manifest: {exc}")
project = ROOT / "Plugin" / "GanvestCompany.csproj"
try:
    ET.parse(project)
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid csproj XML: {exc}")

manifest = ROOT / "Plugin" / ".config" / "dotnet-tools.json"
try:
    tools = json.loads(manifest.read_text(encoding="utf-8"))
    tool = tools["tools"]["evaisa.netcodepatcher.cli"]
    if "netcode-patch" not in tool["commands"]:
        errors.append("NetcodePatcher manifest does not expose netcode-patch")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid dotnet tool manifest: {exc}")

required = [
    ROOT / "Plugin/src/GanvestPlugin.cs",
    ROOT / "Plugin/src/GanvestRuntimeHost.cs",
    ROOT / "Plugin/src/GanvestEnemyAI.cs",
    ROOT / "Plugin/src/GanvestPepeAI.cs",
    ROOT / "Plugin/src/GanvestLegInjury.cs",
    ROOT / "Plugin/src/PepeAudio.cs",
    ROOT / "Plugin/src/GanvestLog.cs",
    ROOT / "Audio/README.md",
    ROOT / "docs/UNITY_ASSET_SETUP.md",
    ROOT / "Art/README.md",
    ROOT / "Art/Unity/IMPORT_AND_ENEMY_PREFAB.md",
    ROOT / "docs/TEST_PLAN.md",
    ROOT / "docs/PROGRESS_REPORT.md",
    ROOT / "tools/build-release.ps1",
    ROOT / "tools/build-release-thunderstore.ps1",
    ROOT / "tools/package-thunderstore.ps1",
    ROOT / "Thunderstore/manifest.json",
    ROOT / "tools/validate_audio.py",
    ROOT / "Art/Blender/Ganvest_Cursed_Blockout.glb",
    ROOT / "Art/Blender/Ganvest_Cursed_Blockout.obj",
    ROOT / "Art/Blender/material.mtl",
    ROOT / "Art/Blender/Ganvest_Cursed_Preview.png",
    ROOT / "UnityProject/Assets/Editor/BuildGanvestBundle.cs",
    ROOT / "UnityProject/Assets/Editor/CreateGanvestPepePrefab.cs",
    ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab",
    ROOT / "UnityProject/Assets/Editor/UpdateGanvestAnimator.cs",
    ROOT / "Art/Blender/create_ganvest_cursed_v13_behavior.py",
]
for path in required:
    if not path.is_file() or path.stat().st_size == 0:
        errors.append(f"Missing or empty required file: {path.relative_to(ROOT)}")

# Python scripts must parse (Blender isn't needed for a syntax check).
for path in [
    ROOT / "Art/Blender/build_mesh_blockout.py",
    ROOT / "Art/Blender/create_ganvest_cursed.py",
    ROOT / "Art/Blender/create_ganvest_cursed_v13_behavior.py",
    ROOT / "tools/validate_project.py",
    ROOT / "tools/validate_audio.py",
]:
    try:
        ast.parse(path.read_text(encoding="utf-8"), filename=str(path))
    except Exception as exc:  # noqa: BLE001
        errors.append(f"Invalid Python syntax in {path.relative_to(ROOT)}: {exc}")

# OBJ / MTL relationship.
obj = ROOT / "Art/Blender/Ganvest_Cursed_Blockout.obj"
if obj.exists():
    obj_text = obj.read_text(encoding="utf-8", errors="replace")
    if "mtllib material.mtl" not in obj_text:
        errors.append("OBJ does not reference material.mtl")

# Validate the actual exported GLB structure and bounds where trimesh is installed.
try:
    import numpy as np
    import trimesh

    glb = trimesh.load(ROOT / "Art/Blender/Ganvest_Cursed_Blockout.glb", force="scene")
    if not glb.geometry:
        errors.append("GLB contains no geometry")
    bounds = glb.bounds
    size = bounds[1] - bounds[0]
    if not np.isfinite(size).all() or size[2] < 2.0 or size[2] > 5.0:
        errors.append(f"GLB dimensions are implausible: {size.tolist()}")
    if len(glb.geometry) < 50:
        errors.append(f"GLB has too few parts: {len(glb.geometry)}")
except ImportError:
    notes.append("trimesh/numpy unavailable; GLB structural test skipped")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Could not inspect GLB: {exc}")

# C# structural smoke check: braces must balance after stripping comments/strings.
def strip_csharp_literals(source: str) -> str:
    pattern = re.compile(
        r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'',
        re.MULTILINE,
    )
    return pattern.sub(" ", source)

cs_files = [
    ROOT / "Plugin/src/GanvestPlugin.cs",
    ROOT / "Plugin/src/GanvestRuntimeHost.cs",
    ROOT / "Plugin/src/GanvestEnemyAI.cs",
    ROOT / "Plugin/src/GanvestPepeAI.cs",
    ROOT / "Plugin/src/GanvestLegInjury.cs",
    ROOT / "Plugin/src/PepeAudio.cs",
    ROOT / "Plugin/src/GanvestLog.cs",
]
for path in cs_files:
    source = path.read_text(encoding="utf-8")
    clean = strip_csharp_literals(source)
    if clean.count("{") != clean.count("}"):
        errors.append(f"Unbalanced C# braces in {path.relative_to(ROOT)}")
    if clean.count("(") != clean.count(")"):
        errors.append(f"Unbalanced C# parentheses in {path.relative_to(ROOT)}")

ai = (ROOT / "Plugin/src/GanvestEnemyAI.cs").read_text(encoding="utf-8")
ai_code = strip_csharp_literals(ai)
for token in [
    "[ClientRpc]",
    "SwitchToBehaviourClientRpc",
    "Mood.Dancing",
    "BeginDance()",
    "BeginObserve(",
    "BeginSummon()",
    "Guid.NewGuid().GetHashCode()",
    "SpawnPepeGroup(",
    "StunPlayerClientRpc(",
    "ApplyLegBreakClientRpc(",
    "GanvestLegInjury.Apply(player)",
    "PlayEscapeWhisper(",
    'PlayAnimationClientRpc("Observe")',
    'PlayAnimationClientRpc("Summon")',
    'PlayAnimationClientRpc("Talk")',
    'PlayAnimationClientRpc("Stun")',
    "public override void HitEnemy",
]:
    if token not in ai:
        errors.append(f"Ganvest AI is missing expected feature: {token}")
if "DamagePlayer(" in ai_code:
    errors.append("Ganvest AI must not directly damage players; only summoned Pepe can deal damage")

pepe = (ROOT / "Plugin/src/GanvestPepeAI.cs").read_text(encoding="utf-8")
for token in [
    "NetworkBehaviour, IHittable",
    "bool IHittable.Hit(int force, Vector3 hitDirection, PlayerControllerB playerWhoHit, bool playHitSFX, int hitID)",
    "[ServerRpc(RequireOwnership = false)]",
    "DamagePlayer(attackDamage)",
    "GanvestPlugin.PepeAttackDamage",
    "PepeAudio.SpawnClip",
    "PepeAudio.BiteClip",
    "PepeAudio.HitClip",
    "ApplyHitServerRpc",
    "NetworkObject.Despawn(true)",
    "ActiveOrReservedCount",
    "ReserveSpawnSlots",
    "HasClearAttackPath",
    "SetCommanderNetworkObjectId",
    "IsCommanderAlive",
]:
    if token not in pepe:
        errors.append(f"Pepe AI is missing expected feature: {token}")

plugin = (ROOT / "Plugin/src/GanvestPlugin.cs").read_text(encoding="utf-8")
for token in [
    "GanvestRuntimeHost.Initialize(Info.Location, Logger)",
    'Config.Bind("Spawning", "Rarity", 60',
    'Config.Bind("Behaviour", "AggressionChance"',
    'Config.Bind("Behaviour", "DanceChance"',
    'Config.Bind("Minions", "MaxActivePepe"',
    'Config.Bind("Combat", "StunDuration"',
    'Config.Bind("Combat", "LegBreakChancePercent", 10',
    'Config.Bind("Minions", "SpecialSummonChancePercent", 50',
    'Config.Bind("Minions", "PepeAttackDamage", 12',
    'Config.Bind("Audio", "PepeSoundVolume", 0.75f',
    'BepInDependency("ainavt.lc.lethalconfig"',
    'PluginVersion = "0.4.0"',
]:
    if token not in plugin:
        errors.append(f"Plugin bootstrap/configuration is missing expected token: {token}")

runtime_host = (ROOT / "Plugin/src/GanvestRuntimeHost.cs").read_text(encoding="utf-8")
for token in [
    "new GameObject(\"GanvestCompany_IsolatedRuntime\")",
    "runtimeObject.hideFlags = HideFlags.HideAndDontSave",
    "DontDestroyOnLoad(runtimeObject)",
    "NetworkPrefabs.RegisterNetworkPrefab",
    "Enemies.RegisterEnemy",
    "LoadVoiceClips()",
    "ReadPcm16Wave",
    'CreateAudioClip("Ganvest_AmbientVoice", wave, 0, wave.FrameCount)',
    "AmbientVoiceClip",
    '"random_phrases.wav"',
]:
    if token not in runtime_host:
        errors.append(f"Persistent runtime host is missing expected feature: {token}")

# The BaseUnityPlugin component may be destroyed by game cleanup, but its private
# persistent host owns the AssetBundle, prefab and clips and must outlive it.
for token in [
    "private static GanvestPlugin? _activeInstance;",
    "Duplicate {PluginName} component detected",
    "if (ReferenceEquals(_activeInstance, this))",
    "isolated persistent runtime host retains the AssetBundle",
]:
    if token not in plugin:
        errors.append(f"Plugin lifecycle protection is missing expected token: {token}")

on_destroy_start = plugin.find("private void OnDestroy()")
if on_destroy_start < 0:
    errors.append("GanvestPlugin.OnDestroy() is missing")
else:
    on_destroy_source = plugin[on_destroy_start:]
    if "PepePrefab = null;" in on_destroy_source or "VoiceClips = Array.Empty" in on_destroy_source or "AssetBundle.Unload" in on_destroy_source:
        errors.append("GanvestPlugin.OnDestroy() must not clear resources owned by the isolated runtime host")

host_destroy_start = runtime_host.find("private void OnDestroy()")
if host_destroy_start < 0:
    errors.append("GanvestRuntimeHost.OnDestroy() is missing")
else:
    host_destroy_source = runtime_host[host_destroy_start:]
    owner_guard = host_destroy_source.find("if (!ReferenceEquals(Instance, this))")
    shared_clear = host_destroy_source.find("GanvestPlugin.PepePrefab = null;")
    if owner_guard < 0 or shared_clear < owner_guard:
        errors.append("Only the persistent runtime host may clear its shared runtime references")

# Ganvest is configured for exactly four shovel contacts, independent of hit force.
for token in ["_shovelHitsRemaining = 4;", "enemyHP = _shovelHitsRemaining;", "Ganvest was killed after four hits."]:
    if token not in ai:
        errors.append(f"Ganvest four-hit health contract is missing: {token}")
if "base.HitEnemy(0, playerWhoHit, playHitSFX, hitID);" not in ai:
    errors.append("Ganvest must suppress base damage before counting one shovel contact per hit")
ganvest_prefab = (ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab").read_text(encoding="utf-8")
if "  enemyHP: 4" not in ganvest_prefab:
    errors.append("Ganvest prefab must serialize enemyHP as 4")

ganvest_enemy_type = (ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyType.asset").read_text(encoding="utf-8")
if "  PowerLevel: 1" not in ganvest_enemy_type or "  MaxCount: 2" not in ganvest_enemy_type:
    errors.append("Ganvest spawn balance must retain PowerLevel 1 and MaxCount 2")

if "GameObject? pepePrefab = GanvestPlugin.PepePrefab;" not in ai:
    errors.append("Pepe spawn phase must capture the static prefab reference once")
if "Instantiate(pepePrefab," not in ai:
    errors.append("Pepe spawn phase must instantiate from the captured prefab reference")
if "Pepe prefab runtime reference is null at summon time" not in ai:
    errors.append("Pepe summon diagnostic must identify a missing runtime reference, not a missing bundle asset")


scan_node = (ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab").read_text(encoding="utf-8")
if "headerText: Ganvest" not in scan_node:
    errors.append("Ganvest ScanNode must display 'Ganvest', not the example enemy name")

# Verify the startup config check is conservative and only writes false -> true.
for token in ["EnsureBepInExManagerHidden()", "HideManagerGameObject", "BepInEx.cfg was left untouched"]:
    if token not in plugin:
        errors.append(f"Plugin BepInEx config guard is missing expected behavior: {token}")

# Blender rig generator should include the existing idle gesture and new one-shot actions.
blender_script = (ROOT / "Art/Blender/create_ganvest_cursed_v13_behavior.py").read_text(encoding="utf-8")
for token in [
    'create_idle_action_v12()', 'create_action("Walk"',
    'create_action("Run"', 'create_action("Dance"', 'create_action("Attack"',
    'create_action("Death"', 'create_action("Observe"', 'create_action("Summon"',
    'create_action("Talk"', 'create_action("Stun"',
    'object_types={"MESH", "ARMATURE"}', 'bake_anim_use_all_actions=True',
    'def select_render_engine(target_scene):', 'engine_property.enum_items',
    '"BLENDER_EEVEE"', '"BLENDER_EEVEE_NEXT"',
]:
    if token not in blender_script:
        errors.append(f"Blender rig generator is missing expected feature: {token}")

# Ensure Unity Editor version and NetcodePatcher's distinct CLI target aren't confused.
unity_editor = "2022.3.9f1"
patcher_unity = "-uv 2022.3.62"
for path in [ROOT / "README.md", ROOT / "docs/UNITY_ASSET_SETUP.md", ROOT / "Art/Unity/IMPORT_AND_ENEMY_PREFAB.md"]:
    content = path.read_text(encoding="utf-8")
    if unity_editor not in content:
        errors.append(f"Unity editor version {unity_editor} missing from {path.relative_to(ROOT)}")
csproj_content = (ROOT / "Plugin/GanvestCompany.csproj").read_text(encoding="utf-8")
if patcher_unity not in csproj_content:
    errors.append("NetcodePatcher CLI compatibility target is missing from csproj")
if "'$(Configuration)' == 'Release' and '$(CI)' != 'true'" not in csproj_content:
    errors.append("NetcodePatcher must be skipped in CI and run only in the local game environment")

unity_builder = (ROOT / "UnityProject/Assets/Editor/BuildGanvestBundle.cs").read_text(encoding="utf-8")
for token in ["GanvestEnemyType", "GanvestPepe", "GanvestPepeAI", '"ganvestcompany"', "BuildTarget.StandaloneWindows64", "BuildPipeline.BuildAssetBundles"]:
    if token not in unity_builder:
        errors.append(f"Unity bundle builder is missing expected token: {token}")

# Pepe's generated materials must match Lethal Company's HDRP render pipeline.
pepe_builder = (ROOT / "UnityProject/Assets/Editor/CreateGanvestPepePrefab.cs").read_text(encoding="utf-8")
for token in ['Shader.Find("HDRP/Lit")', "material.shader = shader", 'SetColor("_BaseColor", color)']:
    if token not in pepe_builder:
        errors.append(f"Pepe prefab builder is missing HDRP material compatibility step: {token}")
graphics_settings = (ROOT / "UnityProject/ProjectSettings/GraphicsSettings.asset").read_text(encoding="utf-8")
if "HDRenderPipeline" not in graphics_settings:
    errors.append("Unity project is no longer configured for the expected HDRP render pipeline")

animator_editor = (ROOT / "UnityProject/Assets/Editor/UpdateGanvestAnimator.cs").read_text(encoding="utf-8")
for token in ["Observe", "Summon", "Talk", "Stun", "AddAnyStateTransition", "EnsureReturnToIdle"]:
    if token not in animator_editor:
        errors.append(f"Unity Animator updater is missing expected feature: {token}")

if errors:
    print("FAILED")
    for error in errors:
        print(f" - {error}")
    sys.exit(1)

print("OK: project XML and tool manifest parsed.")
print("OK: C# structural checks, non-damaging Ganvest AI, configurable Pepe damage, procedural Pepe SFX, injury RPCs, and configuration contracts passed.")
print("OK: Blender v13 action syntax/contracts, Animator updater, Unity bundle builder, and version contracts passed.")
if not notes:
    print("OK: GLB geometry, bounds, OBJ material link, and required assets passed.")
for note in notes:
    print(f"NOTE: {note}")
print("LIMITATION: Blender, .NET SDK, Unity Editor, game assemblies, AssetBundle build, and in-game multiplayer test are unavailable in this environment.")
