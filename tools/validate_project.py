#!/usr/bin/env python3
"""Static source and release-layout checks for Lethal Ganvest.

This script intentionally does not claim to build Unity AssetBundles, run
NetcodePatcher against a local game install, or verify in-game behavior.
"""
from pathlib import Path
import json
import re
import sys
import struct
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []
notes: list[str] = []

def require_file(relative: str, minimum_size: int = 1) -> None:
    path = ROOT / relative
    if not path.is_file() or path.stat().st_size < minimum_size:
        errors.append(f"Missing or empty required file: {relative}")

# Release metadata and build-tool manifests.
manifest: dict[str, object] = {}
try:
    manifest = json.loads((ROOT / "Thunderstore/manifest.json").read_text(encoding="utf-8"))
    package_name = manifest.get("name", "")
    if not isinstance(package_name, str) or re.fullmatch(r"[A-Za-z0-9_]{1,128}", package_name) is None:
        errors.append("Thunderstore manifest name must be 1-128 letters, digits or underscores")
    description = manifest.get("description", "")
    if not isinstance(description, str) or not 1 <= len(description) <= 250:
        errors.append("Thunderstore manifest description must contain 1-250 characters")
    website_url = manifest.get("website_url", "")
    if not isinstance(website_url, str) or not website_url.startswith("https://"):
        errors.append("Thunderstore manifest website_url must be a non-empty HTTPS URL")
    plugin_source_for_version = (ROOT / "Plugin/src/GanvestPlugin.cs").read_text(encoding="utf-8")
    manifest_version = manifest.get("version_number")
    if not isinstance(manifest_version, str) or re.fullmatch(r"\d+\.\d+\.\d+", manifest_version) is None:
        errors.append("Thunderstore manifest version_number must be semantic Major.Minor.Patch")
    plugin_version = re.search(r'PluginVersion = "([^"]+)"', plugin_source_for_version)
    if plugin_version is None or manifest_version != plugin_version.group(1):
        errors.append("Thunderstore manifest version_number must match the BepInPlugin version")
    changelog_text = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    if isinstance(manifest_version, str) and re.search(
        rf"^## {re.escape(manifest_version)} - \d{{4}}-\d{{2}}-\d{{2}}$",
        changelog_text,
        re.MULTILINE,
    ) is None:
        errors.append("CHANGELOG.md must contain a dated section for the current Thunderstore version")
    dependencies = manifest.get("dependencies", [])
    for dependency in ("BepInEx-BepInExPack-5.4.2100", "Evaisa-LethalLib-1.2.0"):
        if dependency not in dependencies:
            errors.append(f"Thunderstore manifest is missing required dependency: {dependency}")
    if "AinaVT-LethalConfig-1.4.6" in dependencies:
        errors.append("LethalConfig is optional and must not be a required Thunderstore dependency")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid Thunderstore manifest: {exc}")

try:
    tool_manifest = json.loads((ROOT / "Plugin/.config/dotnet-tools.json").read_text(encoding="utf-8"))
    patcher = tool_manifest["tools"]["evaisa.netcodepatcher.cli"]
    if "netcode-patch" not in patcher["commands"]:
        errors.append("NetcodePatcher tool manifest does not expose netcode-patch")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid .NET tool manifest: {exc}")

project = ROOT / "Plugin/GanvestCompany.csproj"
try:
    project_xml = ET.parse(project).getroot()
    if project_xml.attrib.get("Sdk") != "Microsoft.NET.Sdk":
        errors.append("Plugin project must remain an SDK-style .NET project")
    project_version = project_xml.findtext("./PropertyGroup/Version")
    manifest_version = manifest.get("version_number") if isinstance(manifest, dict) else None
    if project_version != manifest_version:
        errors.append("Plugin .csproj Version must match the Thunderstore manifest version_number")
except Exception as exc:  # noqa: BLE001
    errors.append(f"Invalid csproj XML: {exc}")

required_files = [
    "README.md",
    "CHANGELOG.md",
    "Thunderstore/manifest.json",
    "Thunderstore/README.md",
    "Thunderstore/icon.png",
    "ThirdPartyNotices/LC-ExampleEnemy-MIT.txt",
    "UnityProject/LICENSE",
    "Plugin/GanvestCompany.csproj",
    "Plugin/.config/dotnet-tools.json",
    "Plugin/src/GanvestPlugin.cs",
    "Plugin/src/GanvestRuntimeHost.cs",
    "Plugin/src/GanvestEnemyAI.cs",
    "Plugin/src/GanvestPepeAI.cs",
    "Plugin/src/GanvestLegInjury.cs",
    "Plugin/src/PepeAudio.cs",
    "Plugin/src/GanvestLog.cs",
    "Audio/README.md",
    "tools/build-release.ps1",
    "tools/build-release-thunderstore.ps1",
    "tools/package-thunderstore.ps1",
    "tools/setup-unity-dependencies.ps1",
    "tools/validate_audio.py",
    "tools/validate_project.py",
    "UnityProject/ProjectSettings/ProjectVersion.txt",
    "UnityProject/README.md",
    "UnityProject/Assets/Editor/BuildGanvestBundle.cs",
    "UnityProject/Assets/Editor/SetupGanvestEnemy.cs",
    "UnityProject/Assets/Editor/CreateGanvestPepePrefab.cs",
    "UnityProject/Assets/Editor/UpdateGanvestAnimator.cs",
    "UnityProject/Assets/Editor/FixGanvestAnimatorClipReferences.cs",
    "UnityProject/Assets/ModAssets/ExampleEnemy/ExampleEnemyObj.prefab",
    "UnityProject/Assets/ModAssets/ExampleEnemy/ExampleEnemy.asset",
    "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab",
    "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyType.asset",
    "UnityProject/Assets/ModAssets/GanvestCompany/GanvestPepe.prefab",
    "UnityProject/Assets/GanvestCompany/Animations/GanvestAnimator.controller",
    "UnityProject/Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx",
    "UnityProject/Assets/Plugins/Hamunii.ExampleEnemy.dll",
    "UnityProject/Assets/Plugins/LethalLib.dll",
    "UnityProject/ProjectSettings/GraphicsSettings.asset",
]
for relative in required_files:
    require_file(relative)

# Thunderstore requires a 256x256 PNG at the archive root.
icon_path = ROOT / "Thunderstore/icon.png"
if icon_path.is_file():
    icon_bytes = icon_path.read_bytes()
    if len(icon_bytes) < 24 or icon_bytes[:8] != b"\x89PNG\r\n\x1a\n":
        errors.append("Thunderstore/icon.png is not a valid PNG header")
    elif struct.unpack(">II", icon_bytes[16:24]) != (256, 256):
        errors.append("Thunderstore/icon.png must be exactly 256x256 pixels")

audio_names = (
    "fa.wav",
    "pepe.wav",
    "shneine.wav",
    "watafa.wav",
    "ehal-pepe-rmx.wav",
    "koko-shneine-pepe.wav",
)
for name in audio_names:
    require_file(f"Audio/{name}", 44)

# Runtime C# files are included by the SDK-style project's default Compile glob.
source_dir = ROOT / "Plugin/src"
cs_files = sorted(source_dir.glob("*.cs"))
if len(cs_files) != 7:
    errors.append(f"Expected 7 runtime C# source files, found {len(cs_files)}")
if "<EnableDefaultCompileItems>false</EnableDefaultCompileItems>" in project.read_text(encoding="utf-8"):
    errors.append("SDK default C# source inclusion is disabled; runtime files may be omitted")

def strip_csharp_literals(source: str) -> str:
    pattern = re.compile(
        r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'',
        re.MULTILINE,
    )
    return pattern.sub(" ", source)

sources: dict[str, str] = {}
for path in cs_files:
    source = path.read_text(encoding="utf-8")
    sources[path.name] = source
    clean = strip_csharp_literals(source)
    if clean.count("{") != clean.count("}"):
        errors.append(f"Unbalanced C# braces in {path.relative_to(ROOT)}")
    if clean.count("(") != clean.count(")"):
        errors.append(f"Unbalanced C# parentheses in {path.relative_to(ROOT)}")
    if "Debug.Log(" in source or "Debug.LogWarning(" in source or "Debug.LogError(" in source:
        errors.append(f"Unity Debug.Log call found in runtime code: {path.name}")

ai = sources.get("GanvestEnemyAI.cs", "")
for token in (
    "NetworkVariable<int> _animationState",
    "NetworkVariableReadPermission.Everyone",
    "NetworkVariableWritePermission.Server",
    "private const int AnimationStateMask = 0x0F;",
    "private const int AnimationRevisionShift = 4;",
    "ApplyAnimationTrigger(newState & AnimationStateMask)",
    "ApplyAnimationTrigger(_animationState.Value & AnimationStateMask)",
    "revision + 1",
    "Animator.StringToHash(\"KillEnemy\")",
    "Animator.StringToHash(\"Stun\")",
    "Animator.StringToHash(\"Observe\")",
    "Animator.StringToHash(\"Summon\")",
    "Animator.StringToHash(\"Talk\")",
    "Animator.StringToHash(\"Dance\")",
    "Animator.StringToHash(\"Run\")",
    "Animator.StringToHash(\"Walk\")",
    "Animator.StringToHash(\"Idle\")",
    "foreach (int triggerHash in AnimationTriggerHashes)",
    "SetAnimationState(AnimationState.Observe)",
    "SetAnimationState(AnimationState.Summon)",
    "SetAnimationState(AnimationState.Talk)",
    "SetAnimationState(AnimationState.Stun)",
    "SetAnimationState(AnimationState.Dance)",
    "OnAnimationStateChanged",
    "public void PlayAnimationClientRpc(string triggerName)",
    "if (!IsServer || !IsOwner || stunNormalizedTimer > 0f)",
    "isEnemyDead || !IsServer || !IsOwner",
    "private void TryStunPlayer(PlayerControllerB player)",
    "private void SpawnPepeGroup(int requestedCount)",
    "public override void HitEnemy",
):
    if token not in ai:
        errors.append(f"Ganvest AI is missing expected animation/network contract: {token}")
if ai.count("PlayAnimationClientRpc(") != 1:
    errors.append("Internal animation transitions must use SetAnimationState; keep only the public compatibility RPC declaration")

# The rare-scare scheduler must remain a presentation-only side path. It must not
# mutate Ganvest's existing target, behaviour state, NavMesh path, or Animator.
scheduler_start = ai.find("private void TickJumpscareScheduler()")
selector_start = ai.find("private PlayerControllerB? SelectNearbyJumpscareTarget()", scheduler_start + 1)
if scheduler_start < 0 or selector_start < 0:
    errors.append("Server-side jumpscare scheduler or target-selection method is missing")
else:
    scheduler_source = ai[scheduler_start:selector_start]
    for forbidden in (
        "SetAnimationState(",
        "ApplyAnimationTrigger(",
        "SwitchToBehaviourClientRpc(",
        "SetDestinationToPosition(",
        "currentBehaviourStateIndex",
        "_isObserving",
        "_isSummoning",
        "agent.",
        "targetPlayer =",
    ):
        if forbidden in scheduler_source:
            errors.append(f"Jumpscare scheduler must not alter normal AI/Animator behavior: {forbidden}")
if "SetTrigger(\"" in ai or "ResetTrigger(\"" in ai:
    errors.append("Animator triggers must use cached hashes, not string overloads")
if "DamagePlayer(" in strip_csharp_literals(ai):
    errors.append("Ganvest AI must not directly damage players; only Pepe may deal damage")

pepe = sources.get("GanvestPepeAI.cs", "")
for token in (
    "[ServerRpc(RequireOwnership = false)]",
    "ApplyHitServerRpc(ServerRpcParams rpcParams = default)",
    "rpcParams.Receive.SenderClientId",
    "player.actualClientId",
    "maximumHitDistance",
    "ApplyHitOnServer()",
    "if (!IsServer || !IsSpawned || _despawning)",
    "DamagePlayer(attackDamage)",
):
    if token not in pepe:
        errors.append(f"Pepe AI is missing expected server-side hit validation: {token}")
if "ApplyHitOnServer(int force)" in pepe or "ApplyHitServerRpc(int force)" in pepe:
    errors.append("Pepe health must not trust a client-supplied hit force")

injury = sources.get("GanvestLegInjury.cs", "")
if 'Animator.StringToHash("Limp")' not in injury:
    errors.append("Player Limp animator parameter must use a cached hash")
update_start = injury.find("private void Update()")
apply_start = injury.find("private void ApplyState()")
if update_start < 0 or apply_start < 0 or "ApplyState();" in injury[update_start:apply_start]:
    errors.append("Leg injury must not reassert vanilla player state on every Update")

plugin = sources.get("GanvestPlugin.cs", "")
spawn_rarity = re.search(r'Config\.Bind\("Spawning",\s*"Rarity",\s*(\d+)', plugin)
if spawn_rarity is None or spawn_rarity.group(1) != "60":
    errors.append("Ganvest default Spawning/Rarity must be 60")
for token in (
    "[BepInDependency(LethalLib.Plugin.ModGUID)]",
    '[BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]',
    "GanvestRuntimeHost.Initialize(Info.Location, Logger)",
    'public const string PluginName = "Lethal Ganvest";',
    "InitializeNetcodePatcher();",
):
    if token not in plugin:
        errors.append(f"Plugin bootstrap is missing expected dependency/lifecycle contract: {token}")
for token in ("EnsureBepInExManagerHidden", "HideManagerGameObject", "BepInEx.cfg", "WriteBepInExConfigSafely"):
    if token in plugin:
        errors.append(f"Plugin must not mutate global BepInEx configuration: {token}")
for token in (
    "AcceptableValueRange<int>(0, 1000)",
    "AcceptableValueRange<float>(0f, 1f)",
    "AcceptableValueRange<float>(0.5f, 10f)",
    "AcceptableValueRange<float>(0.5f, 15f)",
    "AcceptableValueRange<int>(1, 3)",
    "AcceptableValueRange<float>(0.3f, 4f)",
    "AcceptableValueRange<int>(0, 100)",
    "AcceptableValueRange<int>(1, 50)",
):
    if token not in plugin:
        errors.append(f"Plugin config is missing an explicit acceptable value range: {token}")
if "method.Invoke(null, null)" not in plugin or "!method.IsStatic" not in plugin or "method.GetParameters().Length != 0" not in plugin:
    errors.append("NetcodePatcher reflection must invoke only static, zero-argument initialization methods")
if "TargetInvocationException" not in plugin:
    errors.append("NetcodePatcher reflection invocation must catch target exceptions")

# Rare jumpscare is enabled by default, uses maximum local volume, and has a 30s cooldown by default.
for token in (
    'Config.Bind("Jumpscare", "Enabled", true',
    'Config.Bind("Jumpscare", "Volume", 1f',
    'Config.Bind("Jumpscare", "Delay", 0.25f',
    'Config.Bind("Jumpscare", "Cooldown", 30f',
    "AcceptableValueRange<float>(0f, 1f)",
    "AcceptableValueRange<float>(0f, 2f)",
    "AcceptableValueRange<float>(30f, 300f)",
):
    if token not in plugin:
        errors.append(f"Jumpscare config is missing its safe default or range: {token}")

# Server scheduling uses its own timer/RNG, an eligible nearby player, a shared
# cooldown and a client-targeted RPC. The normal AI RNG and state remain separate.
for token in (
    "private const float JumpscareCheckMinInterval = 25f;",
    "private const float JumpscareCheckMaxInterval = 35f;",
    "private const float JumpscareRange = 10f;",
    "private const double JumpscareChance = 0.40;",
    "private static readonly Dictionary<ulong, float> JumpscareCooldowns",
    "private System.Random _jumpscareRandom",
    "_nextJumpscareCheckAt = Time.time + NextJumpscareCheckInterval();",
    "TickJumpscareScheduler();",
    "private void TickJumpscareScheduler()",
    "private PlayerControllerB? SelectNearbyJumpscareTarget()",
    "JumpscareCooldowns[clientId] = Time.time + cooldown;",
    "Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }",
):
    if token not in ai:
        errors.append(f"Jumpscare server/network contract is missing: {token}")

rpc_declaration = ai.find("private void JumpscareClientRpc(")
rpc_start = ai.rfind("[ClientRpc]", 0, rpc_declaration) if rpc_declaration >= 0 else -1
rpc_end = ai.find("[ClientRpc]", rpc_declaration + 1) if rpc_declaration >= 0 else -1
jumpscare_rpc = ai[rpc_start:rpc_end] if rpc_start >= 0 and rpc_end > rpc_start else ""
for token in (
    "localPlayer.playerClientId != clientId",
    "localPlayer.isPlayerDead",
    "GanvestPlugin.EnableJumpscare.Value",
    "GanvestRuntimeHost.PlayJumpscare(delay, volume)",
):
    if token not in jumpscare_rpc:
        errors.append(f"Targeted jumpscare RPC is missing receiver-side validation: {token}")
if not jumpscare_rpc:
    errors.append("Jumpscare ClientRpc declaration is missing or malformed")

runtime_host = sources.get("GanvestRuntimeHost.cs", "")
for token in (
    'new GameObject("LethalGanvest_IsolatedRuntime")',
    "runtimeObject.hideFlags = HideFlags.HideAndDontSave",
    "DontDestroyOnLoad(runtimeObject)",
    "NetworkPrefabs.RegisterNetworkPrefab",
    "Enemies.RegisterEnemy",
    "AssetBundle.LoadFromFile",
    "LoadVoiceClips()",
    "ReadPcm16Wave",
):
    if token not in runtime_host:
        errors.append(f"Persistent runtime host is missing expected release feature: {token}")
for name in audio_names:
    if name not in runtime_host and name != "koko-shneine-pepe.wav":
        # The ambient clip is loaded as a fallback in the runtime host.
        errors.append(f"Runtime host does not reference required voice asset: {name}")
if "CreateAudioClip(\"Ganvest_AmbientVoice\"" not in runtime_host:
    errors.append("Runtime host must load the complete ambient WAV as one intact clip")

# Jumpscare voice selection must favor Pepe 4/10 times and randomly choose
# among the other short voice clips for the remaining 6/10 outcomes.
for token in (
    "JumpscarePepeVoiceClipIndex = 1;",
    "JumpscareOtherVoiceClipIndices = { 0, 2, 3 };",
    "UnityEngine.Random.Range(0, 10) < 4",
    "UnityEngine.Random.Range(0, alternativeCount)",
    "With the full voice bank this is exactly 4/10 Pepe and 6/10 other clips.",
):
    if token not in runtime_host:
        errors.append(f"Jumpscare random voice distribution is missing: {token}")

# The screen effect is strictly local presentation: no camera manipulation,
# strobing, input lock, or gameplay time-scale changes.
for token in (
    "internal static void PlayJumpscare(float delay, float volume)",
    "RenderMode.ScreenSpaceOverlay",
    "canvas.sortingOrder = 32760",
    "_jumpscareFaceImage.preserveAspect = true",
    "_jumpscareAudioSource.spatialBlend = 0f",
    "WaitForSecondsRealtime(clampedDelay)",
    "Time.unscaledDeltaTime",
    "HasLivingLocalPlayer()",
    "SceneManager.sceneUnloaded += OnSceneUnloaded",
    "SceneManager.sceneUnloaded -= OnSceneUnloaded",
    "StopJumpscarePresentation()",
    "Destroy(_jumpscareFaceSprite)",
    "Destroy(_jumpscareFaceTexture)",
):
    if token not in runtime_host:
        errors.append(f"Local jumpscare presentation/lifecycle contract is missing: {token}")
for forbidden in ("Camera.main", "transform.Rotate(", "Time.timeScale", "disableMoveInput"):
    if forbidden in runtime_host:
        errors.append(f"Jumpscare presenter must not manipulate camera/input/game time: {forbidden}")

# No Harmony patches are currently part of this mod; fail CI if one is introduced
# without a deliberate compatibility review.
for filename, source in sources.items():
    if "[HarmonyPatch" in source or "HarmonyPriority" in source or "PatchAll(" in source:
        errors.append(f"Unexpected Harmony patch found in runtime source: {filename}")

# Prefab and registration contracts.
enemy_type = (ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyType.asset").read_text(encoding="utf-8")
if "  PowerLevel: 1" not in enemy_type or "  MaxCount: 2" not in enemy_type:
    errors.append("Ganvest spawn balance must retain PowerLevel 1 and MaxCount 2")

enemy_prefab = (ROOT / "UnityProject/Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab").read_text(encoding="utf-8")
if "  enemyHP: 4" not in enemy_prefab:
    errors.append("Ganvest prefab must serialize enemyHP as 4")
if "headerText: Ganvest" not in enemy_prefab:
    errors.append("Ganvest ScanNode must display Ganvest")
if "GameObject? pepePrefab = GanvestPlugin.PepePrefab;" not in ai or "Instantiate(pepePrefab," not in ai:
    errors.append("Pepe spawn must use the registered static runtime prefab reference")

bundle_builder = (ROOT / "UnityProject/Assets/Editor/BuildGanvestBundle.cs").read_text(encoding="utf-8")
for token in ("GanvestEnemyType", "GanvestPepe", "GanvestPepeAI", '"ganvestcompany"', "BuildTarget.StandaloneWindows64", "BuildPipeline.BuildAssetBundles", 'MenuItem("Lethal Ganvest/Build Windows AssetBundle")'):
    if token not in bundle_builder:
        errors.append(f"Unity bundle builder is missing expected feature: {token}")

pepe_builder = (ROOT / "UnityProject/Assets/Editor/CreateGanvestPepePrefab.cs").read_text(encoding="utf-8")
for token in ('Shader.Find("HDRP/Lit")', "material.shader = shader", 'SetColor("_BaseColor", color)'):
    if token not in pepe_builder:
        errors.append(f"Pepe prefab builder is missing HDRP material compatibility step: {token}")
graphics_settings = (ROOT / "UnityProject/ProjectSettings/GraphicsSettings.asset").read_text(encoding="utf-8")
if "HDRenderPipeline" not in graphics_settings:
    errors.append("Unity project is no longer configured for the expected HDRP render pipeline")

animator_controller = (ROOT / "UnityProject/Assets/GanvestCompany/Animations/GanvestAnimator.controller").read_text(encoding="utf-8")
for trigger in ("KillEnemy", "Stun", "Observe", "Summon", "Talk", "Dance", "Run", "Walk", "Idle"):
    if f"m_Name: {trigger}" not in animator_controller:
        errors.append(f"Animator controller is missing trigger/state parameter: {trigger}")
if "m_AnyStateTransitions:" not in animator_controller or "m_Name: Base Layer" not in animator_controller:
    errors.append("Animator controller must retain the expected base layer and Any State transitions")

unity_readme = (ROOT / "UnityProject/README.md").read_text(encoding="utf-8")
for token in ("2022.3.9f1", "git lfs pull", "Build Windows AssetBundle", "Assets/ModAssets/ExampleEnemy/"):
    if token not in unity_readme:
        errors.append(f"Unity project README is missing required setup detail: {token}")

# Project branding is separate from the retained BepInEx / assembly identifiers.
if manifest.get("name") != "LethalGanvest":
    errors.append("Thunderstore package identifier must be LethalGanvest")
if "<Product>Lethal Ganvest</Product>" not in project.read_text(encoding="utf-8"):
    errors.append("Plugin project Product metadata must identify Lethal Ganvest")
project_settings = (ROOT / "UnityProject/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8")
for token in ("productName: Lethal Ganvest", "projectName: Lethal Ganvest"):
    if token not in project_settings:
        errors.append(f"Unity project branding is missing: {token}")
for path in (
    "UnityProject/Assets/Editor/BuildGanvestBundle.cs",
    "UnityProject/Assets/Editor/CreateGanvestPepePrefab.cs",
    "UnityProject/Assets/Editor/SetupGanvestEnemy.cs",
    "UnityProject/Assets/Editor/UpdateGanvestAnimator.cs",
    "UnityProject/Assets/Editor/FixGanvestAnimatorClipReferences.cs",
):
    source = (ROOT / path).read_text(encoding="utf-8")
    if 'MenuItem("Lethal Ganvest/' not in source:
        errors.append(f"Unity Editor command is not branded Lethal Ganvest: {path}")

# Unity editor and NetcodePatcher target are deliberately different versions.
if "2022.3.9f1" not in (ROOT / "UnityProject/ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8"):
    errors.append("Unity project must target editor version 2022.3.9f1")
csproj_text = project.read_text(encoding="utf-8")
if "-uv 2022.3.62" not in csproj_text:
    errors.append("NetcodePatcher compatibility target -uv 2022.3.62 is missing")
if "'$(Configuration)' == 'Release' and '$(CI)' != 'true'" not in csproj_text:
    errors.append("NetcodePatcher must run only for local Release builds, not CI")
if "ValidateAssetBundle" not in csproj_text or "DeployToGame" not in csproj_text:
    errors.append("Release project must validate the AssetBundle and retain the deployment target")

# Packaging must not silently substitute build outputs or omit the actual runtime files.
packager = (ROOT / "tools/package-thunderstore.ps1").read_text(encoding="utf-8")
for token in ("GanvestCompany.dll", "ganvestcompany", "$iconFile", "icon.png", "validate_audio.py", "ThirdPartyNotices", "koko-shneine-pepe.wav"):
    if token not in packager:
        errors.append(f"Thunderstore packager is missing expected release input: {token}")
for token in ("manifestData.name -notmatch", "$description.Length -gt 250", "Image]::FromFile($iconFile)", "256x256 pixels", "ImageFormat]::Png", "Compress-Archive"):
    if token not in packager:
        errors.append(f"Thunderstore packager is missing a package validation step: {token}")
if "$changelog" in packager or "CHANGELOG.md" in packager:
    errors.append("Thunderstore ZIP should not contain the development changelog")
if "Join-Path $audioDir $name" not in packager:
    errors.append("Thunderstore packager must copy all six WAV files into the plugin Audio folder")

# Root README must not link to development-only directories removed from the release repository.
root_readme = (ROOT / "README.md").read_text(encoding="utf-8")
thunderstore_readme = (ROOT / "Thunderstore/README.md").read_text(encoding="utf-8")
config_keys = (
    "Spawning/Rarity",
    "Behaviour/AggressionChance",
    "Behaviour/DanceChance",
    "Behaviour/WalkSpeed",
    "Behaviour/RunSpeed",
    "Minions/SummonCooldown",
    "Minions/MaxActivePepe",
    "Combat/StunDuration",
    "Combat/StunCooldown",
    "Combat/LegBreakChancePercent",
    "Minions/SpecialSummonChancePercent",
    "Minions/PepeAttackDamage",
    "Audio/PepeSoundVolume",
    "Audio/VoiceVolume",
    "Jumpscare/Enabled",
    "Jumpscare/Volume",
    "Jumpscare/Delay",
    "Jumpscare/Cooldown",
)
for readme_path, content in (("README.md", root_readme), ("Thunderstore/README.md", thunderstore_readme)):
    for setting in config_keys:
        if f"`{setting}`" not in content:
            errors.append(f"{readme_path} is missing config setting {setting}")
    for dependency_version in ("5.4.2100", "1.2.0", "1.4.6"):
        if dependency_version not in content:
            errors.append(f"{readme_path} is missing dependency version {dependency_version}")
for stale_reference in ("docs/", "Art/", "References/"):
    if stale_reference in root_readme:
        errors.append(f"Root README still references removed development material: {stale_reference}")

# The local release license is not inferred from the upstream template license.
if not (ROOT / "LICENSE").is_file():
    notes.append("No root LICENSE exists; project owner must choose and confirm a license for original Lethal Ganvest material")

if errors:
    print("FAILED")
    for error in errors:
        print(f" - {error}")
    sys.exit(1)

print("OK: release metadata, project XML, tool manifest and required files checked.")
print("OK: static animation-state, server-authority, RPC validation, injury and compatibility contracts checked.")
print("OK: LethalLib registration, prefabs, Animator controller and AssetBundle builder references checked.")
print("OK: Thunderstore packager references required runtime assets and optional LethalConfig is not required.")
for note in notes:
    print(f"NOTE: {note}")
print("LIMITATION: this static validator does not build Unity AssetBundles, invoke the local-game NetcodePatcher, or run in-game/multiplayer tests.")
