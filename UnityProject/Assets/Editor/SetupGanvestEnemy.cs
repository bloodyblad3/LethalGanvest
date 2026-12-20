#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GanvestCompany;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GanvestCompany.Editor
{
    /// <summary>
    /// Creates a Ganvest-specific prefab from the tested ExampleEnemy prefab.
    /// Keeps all gameplay/networking children and replaces only the visual model.
    /// Requires GanvestCompany.dll to be present in Assets/Plugins first.
    /// </summary>
    public static class SetupGanvestEnemy
    {
        private const string BasePrefabPath = "Assets/ModAssets/ExampleEnemy/ExampleEnemyObj.prefab";
        private const string BaseEnemyTypePath = "Assets/ModAssets/ExampleEnemy/ExampleEnemy.asset";
        private const string FbxPath = "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";
        private const string OutputFolder = "Assets/ModAssets/GanvestCompany";
        private const string PrefabPath = OutputFolder + "/GanvestEnemyObj.prefab";
        private const string EnemyTypePath = OutputFolder + "/GanvestEnemyType.asset";
        private const string ControllerFolder = "Assets/GanvestCompany/Animations";
        private const string ControllerPath = ControllerFolder + "/GanvestAnimator.controller";

        private static readonly string[] ClipNames = { "Idle", "Walk", "Run", "Dance", "Death", "Observe", "Summon", "Talk", "Stun" };
        private static readonly string[] BehaviourNames = { "Wandering", "Hunting", "Dancing" };

        [MenuItem("Ganvest Company/Setup Enemy Prefab + Animator")]
        public static void Setup()
        {
            try
            {
                ValidateInputs();
                ConfigureFbxImporter();
                Dictionary<string, AnimationClip> clips = LoadGanvestClips();
                AnimatorController controller = CreateAnimatorController(clips);
                GameObject prefab = CreateGanvestPrefab(controller);
                EnemyType enemyType = CreateGanvestEnemyType(prefab);
                AssignEnemyTypeToPrefab(enemyType);
                LabelEnemyTypeForBundle();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[Ganvest] Setup completed. Prefab: " + PrefabPath + " | EnemyType: " + EnemyTypePath + " | Animator: " + ControllerPath);
                EditorUtility.DisplayDialog(
                    "Ganvest Company",
                    "Prefab, Animator Controller and EnemyType were created.\n\nNext: inspect the model scale/position and audio children, then use Ganvest Company > Build Windows AssetBundle.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Ganvest setup failed", exception.Message, "OK");
            }
        }

        private static void ValidateInputs()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath) == null)
                throw new FileNotFoundException("ExampleEnemy prefab not found: " + BasePrefabPath + ". Import the LC-ExampleEnemy project first.");
            if (AssetDatabase.LoadAssetAtPath<EnemyType>(BaseEnemyTypePath) == null)
                throw new FileNotFoundException("ExampleEnemy EnemyType asset not found: " + BaseEnemyTypePath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
                throw new FileNotFoundException("Ganvest FBX not found: " + FbxPath + ". Copy/import Ganvest_Cursed_Rigged.fbx into this location first.");
            EnsureFolder("Assets/ModAssets", "GanvestCompany");
            EnsureFolder("Assets/GanvestCompany", "Animations");
        }


private static void ConfigureFbxImporter()
{
    ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
    if (importer == null)
        throw new InvalidOperationException(
            "Unity did not recognize this FBX as a ModelImporter: " + FbxPath);

    bool changed = false;

    if (importer.animationType != ModelImporterAnimationType.Generic)
    {
        importer.animationType = ModelImporterAnimationType.Generic;
        changed = true;
    }

    if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
    {
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        changed = true;
    }

    // Read the actual Takes from the current FBX.
    ModelImporterClipAnimation[] defaultClips = importer.defaultClipAnimations;

    if (defaultClips == null || defaultClips.Length == 0)
        throw new InvalidOperationException(
            "The current Ganvest FBX contains no default animation Takes: " + FbxPath);

    var expectedNames = new HashSet<string>(
        ClipNames, StringComparer.OrdinalIgnoreCase);

    var actualNames = new HashSet<string>(
        defaultClips.Select(clip => NormalizeClipName(clip.name)),
        StringComparer.OrdinalIgnoreCase);

    string missing = string.Join(", ",
        ClipNames.Where(name => !actualNames.Contains(name)));

    string unexpected = string.Join(", ",
        actualNames.Where(name => !expectedNames.Contains(name)));

    if (!string.IsNullOrEmpty(missing) ||
        !string.IsNullOrEmpty(unexpected) ||
        actualNames.Count != ClipNames.Length ||
        defaultClips.Length != ClipNames.Length)
    {
        throw new InvalidOperationException(
            "Ganvest FBX animation Takes do not match the expected nine clips. " +
            "Missing: [" + missing + "]. Unexpected: [" + unexpected +
            "]. Found: [" + string.Join(", ", actualNames) + "].");
    }

    // Existing clipAnimations can contain stale Takes from an older FBX.
    // Reset only when the actual Take definitions no longer match the FBX.
    ModelImporterClipAnimation[] currentClips = importer.clipAnimations;

    bool resetClipDefinitions =
        currentClips == null ||
        currentClips.Length != defaultClips.Length;

    if (!resetClipDefinitions)
    {
        for (int i = 0; i < defaultClips.Length; i++)
        {
            ModelImporterClipAnimation current = currentClips[i];
            ModelImporterClipAnimation actual = defaultClips[i];

            if (!string.Equals(current.name, actual.name, StringComparison.Ordinal) ||
                !string.Equals(current.takeName, actual.takeName, StringComparison.Ordinal) ||
                !Mathf.Approximately(current.firstFrame, actual.firstFrame) ||
                !Mathf.Approximately(current.lastFrame, actual.lastFrame))
            {
                resetClipDefinitions = true;
                break;
            }
        }
    }

    ModelImporterClipAnimation[] clipAnimations;

    if (resetClipDefinitions)
    {
        clipAnimations = defaultClips;
        changed = true;

        Debug.Log(
            "[Ganvest] Reset stale FBX clip definitions using the current FBX Takes.");
    }
    else
    {
        // Preserve existing custom settings when the Take definitions are valid.
        clipAnimations = currentClips;
    }

    foreach (ModelImporterClipAnimation clip in clipAnimations)
    {
        string normalized = NormalizeClipName(clip.name);

        bool shouldLoop =
            normalized == "Idle" ||
            normalized == "Walk" ||
            normalized == "Run" ||
            normalized == "Dance";

        if (clip.loopTime != shouldLoop)
        {
            clip.loopTime = shouldLoop;
            changed = true;
        }

        if (!shouldLoop && clip.loopPose)
        {
            clip.loopPose = false;
            changed = true;
        }
    }

    if (changed)
    {
        importer.clipAnimations = clipAnimations;
        importer.SaveAndReimport();
    }

    Debug.Log(
        "[Ganvest] FBX animation import configured: " +
        string.Join(", ", clipAnimations.Select(
            clip => NormalizeClipName(clip.name))));
}


        private static Dictionary<string, AnimationClip> LoadGanvestClips()
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip == null)
                    continue;
                string normalized = NormalizeClipName(clip.name);
                if (ClipNames.Contains(normalized) && !result.ContainsKey(normalized))
                    result.Add(normalized, clip);
            }

            string missing = string.Join(", ", ClipNames.Where(name => !result.ContainsKey(name)));
            if (!string.IsNullOrEmpty(missing))
                throw new InvalidOperationException("FBX is missing required animation clip(s): " + missing + ". Found: " + string.Join(", ", result.Keys));
            return result;
        }

        private static AnimatorController CreateAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>(StringComparer.OrdinalIgnoreCase);

            foreach (string clipName in ClipNames)
            {
                AnimatorState state = machine.AddState(clipName);
                state.motion = clips[clipName];
                states.Add(clipName, state);
            }
            machine.defaultState = states["Idle"];

            // Death is entered by the base EnemyAI KillEnemy trigger.
            AddTrigger(controller, "KillEnemy");
            AddTrigger(controller, "Stun");
            AddTrigger(controller, "Observe");
            AddTrigger(controller, "Summon");
            AddTrigger(controller, "Talk");
            AddTrigger(controller, "Dance");
            AddTrigger(controller, "Run");
            AddTrigger(controller, "Walk");
            AddTrigger(controller, "Idle");

            // Keep temporary actions under AI control: they do not auto-return by Exit Time.
            // Add high-priority action transitions before ordinary locomotion transitions.
            AddAnyStateTrigger(machine, states["Death"], "KillEnemy", 0.04f);
            AddAnyStateTrigger(machine, states["Stun"], "Stun", 0.04f);
            AddAnyStateTrigger(machine, states["Observe"], "Observe", 0.08f);
            AddAnyStateTrigger(machine, states["Summon"], "Summon", 0.08f);
            AddAnyStateTrigger(machine, states["Talk"], "Talk", 0.06f);
            AddAnyStateTrigger(machine, states["Dance"], "Dance", 0.10f);
            AddAnyStateTrigger(machine, states["Run"], "Run", 0.08f);
            AddAnyStateTrigger(machine, states["Walk"], "Walk", 0.08f);
            AddAnyStateTrigger(machine, states["Idle"], "Idle", 0.08f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }
        private static void AddTrigger(AnimatorController controller, string name)
        {
            if (!controller.parameters.Any(parameter => parameter.name == name))
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        }

        private static void AddAnyStateTrigger(AnimatorStateMachine machine, AnimatorState target, string trigger, float duration)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(target);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        }

        private static GameObject CreateGanvestPrefab(AnimatorController controller)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BasePrefabPath);
            try
            {
                Transform oldVisual = FindDeepChild(root.transform, "ExampleEnemyModel");
                if (oldVisual == null)
                    throw new InvalidOperationException("Could not find the ExampleEnemyModel child in the base prefab. The prefab structure differs from the audited version.");

                Transform visualParent = oldVisual.parent;
                int siblingIndex = oldVisual.GetSiblingIndex();
                Vector3 localPosition = oldVisual.localPosition;
                Quaternion localRotation = oldVisual.localRotation;
                Vector3 localScale = oldVisual.localScale;
                UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);

                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
                GameObject modelInstance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
                if (modelInstance == null)
                    modelInstance = UnityEngine.Object.Instantiate(modelAsset);
                modelInstance.name = "GanvestModel";
                modelInstance.transform.SetParent(visualParent, false);
                modelInstance.transform.localPosition = localPosition;
                modelInstance.transform.localRotation = localRotation;
                modelInstance.transform.localScale = localScale;
                modelInstance.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, visualParent.childCount - 1));

                Animator animator = modelInstance.GetComponentInChildren<Animator>(true);
                if (animator == null)
                    animator = modelInstance.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
                if (avatar != null)
                    animator.avatar = avatar;

                // Replace the ExampleEnemy AI script with the project's real script.
                foreach (MonoBehaviour component in root.GetComponents<MonoBehaviour>())
                {
                    if (component != null && component.GetType().FullName == "ExampleEnemy.ExampleEnemyAI")
                        UnityEngine.Object.DestroyImmediate(component, true);
                }
                GanvestEnemyAI ai = root.GetComponent<GanvestEnemyAI>();
                if (ai == null)
                    ai = root.AddComponent<GanvestEnemyAI>();

                AssignAiReferences(ai, animator, modelInstance);
                ConfigureBehaviourStates(ai);
                ConfigureCollisionReferences(root, ai);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        private static void AssignAiReferences(GanvestEnemyAI ai, Animator animator, GameObject modelInstance)
        {
            var serialized = new SerializedObject(ai);
            Assign(serialized, "creatureAnimator", animator);

            Transform voice = FindDeepChild(ai.transform, "CreatureVoice");
            Transform sfx = FindDeepChild(ai.transform, "CreatureSFX");
            Transform eye = FindDeepChild(ai.transform, "Eye");

            AudioSource voiceSource = voice != null ? voice.GetComponent<AudioSource>() : null;
            if (voiceSource != null)
            {
                // The source prefab contains a third-party looping music clip.
                // Keep the AudioSource but remove that clip from the generated Ganvest prefab.
                voiceSource.clip = null;
                voiceSource.playOnAwake = false;
                voiceSource.loop = false;
                voiceSource.volume = 1f;
                Assign(serialized, "creatureVoice", voiceSource);
            }

            AudioSource sfxSource = sfx != null ? sfx.GetComponent<AudioSource>() : null;
            if (sfxSource != null)
            {
                sfxSource.clip = null;
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                Assign(serialized, "creatureSFX", sfxSource);
            }

            if (eye != null) Assign(serialized, "eye", eye);

            // Do not inherit the ExampleEnemy death sound into Ganvest.
            SerializedProperty deathClip = serialized.FindProperty("dieSFX");
            if (deathClip != null && deathClip.propertyType == SerializedPropertyType.ObjectReference)
                deathClip.objectReferenceValue = null;

            SetRendererArray(serialized, "skinnedMeshRenderers", modelInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            SetRendererArray(serialized, "meshRenderers", modelInstance.GetComponentsInChildren<MeshRenderer>(true));

            SerializedProperty interval = serialized.FindProperty("AIIntervalTime");
            if (interval != null && interval.propertyType == SerializedPropertyType.Float)
                interval.floatValue = 0.2f;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ai);
        }
        private static void ConfigureBehaviourStates(GanvestEnemyAI ai)
        {
            var serialized = new SerializedObject(ai);
            SerializedProperty states = serialized.FindProperty("enemyBehaviourStates");
            if (states == null || !states.isArray)
            {
                Debug.LogWarning("[Ganvest] EnemyAI.enemyBehaviourStates was not found. Set Behaviour States manually: Wandering, Hunting, Dancing.");
                return;
            }

            states.arraySize = BehaviourNames.Length;
            for (int index = 0; index < BehaviourNames.Length; index++)
            {
                SerializedProperty state = states.GetArrayElementAtIndex(index);
                SerializedProperty name = state.FindPropertyRelative("name");
                if (name != null) name.stringValue = BehaviourNames[index];
                SetBool(state, "playOneShotVoice", false);
                SetBool(state, "playOneShotSFX", false);
                SetBool(state, "IsAnimTrigger", false);
                SetString(state, "parameterString", string.Empty);
                SetBool(state, "boolValue", false);
                SetObject(state, "VoiceClip", null);
                SetObject(state, "SFXClip", null);
            }

            SerializedProperty indexProperty = serialized.FindProperty("currentBehaviourStateIndex");
            if (indexProperty != null) indexProperty.intValue = 0;
            SerializedProperty interval = serialized.FindProperty("AIIntervalTime");
            if (interval != null && interval.propertyType == SerializedPropertyType.Float) interval.floatValue = 0.2f;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ai);
        }

        private static void ConfigureCollisionReferences(GameObject root, GanvestEnemyAI ai)
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour.GetType().Name != "EnemyAICollisionDetect")
                    continue;
                var serialized = new SerializedObject(behaviour);
                Assign(serialized, "mainScript", ai);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(behaviour);
            }
        }

        private static EnemyType CreateGanvestEnemyType(GameObject prefab)
        {
            EnemyType template = AssetDatabase.LoadAssetAtPath<EnemyType>(BaseEnemyTypePath);
            EnemyType enemyType = AssetDatabase.LoadAssetAtPath<EnemyType>(EnemyTypePath);
            if (enemyType == null)
            {
                enemyType = UnityEngine.Object.Instantiate(template);
                enemyType.name = "GanvestEnemyType";
                AssetDatabase.CreateAsset(enemyType, EnemyTypePath);
            }

            var serialized = new SerializedObject(enemyType);
            SerializedProperty name = serialized.FindProperty("enemyName");
            SerializedProperty enemyPrefab = serialized.FindProperty("enemyPrefab");
            if (name == null || enemyPrefab == null)
                throw new InvalidOperationException("Could not locate EnemyType.enemyName / enemyPrefab serialized properties.");
            name.stringValue = "Ganvest";
            enemyPrefab.objectReferenceValue = prefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(enemyType);
            return enemyType;
        }

        private static void AssignEnemyTypeToPrefab(EnemyType enemyType)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                GanvestEnemyAI ai = root.GetComponent<GanvestEnemyAI>();
                if (ai == null)
                    throw new InvalidOperationException("GanvestEnemyAI is missing on the generated prefab.");
                var serialized = new SerializedObject(ai);
                Assign(serialized, "enemyType", enemyType);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void LabelEnemyTypeForBundle()
        {
            AssetImporter importer = AssetImporter.GetAtPath(EnemyTypePath);
            if (importer == null)
                throw new InvalidOperationException("Could not get AssetImporter for " + EnemyTypePath);
            importer.assetBundleName = "ganvestcompany";
            importer.assetBundleVariant = string.Empty;
            importer.SaveAndReimport();
        }

        private static void Assign(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogWarning("[Ganvest] Serialized property not found: " + propertyName);
                return;
            }
            property.objectReferenceValue = value;
        }

        private static void SetRendererArray(SerializedObject serialized, string propertyName, Renderer[] renderers)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null || !property.isArray)
            {
                Debug.LogWarning("[Ganvest] Renderer list not found: " + propertyName);
                return;
            }
            property.arraySize = renderers.Length;
            for (int index = 0; index < renderers.Length; index++)
                property.GetArrayElementAtIndex(index).objectReferenceValue = renderers[index];
        }

        private static void SetBool(SerializedProperty parent, string name, bool value)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.Boolean)
                property.boolValue = value;
        }

        private static void SetString(SerializedProperty parent, string name, string value)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.String)
                property.stringValue = value;
        }

        private static void SetObject(SerializedProperty parent, string name, UnityEngine.Object value)
        {
            SerializedProperty property = parent.FindPropertyRelative(name);
            if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
                property.objectReferenceValue = value;
        }

        private static Transform FindDeepChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                    return child;
                Transform nested = FindDeepChild(child, childName);
                if (nested != null)
                    return nested;
            }
            return null;
        }

        private static string NormalizeClipName(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            int separator = value.LastIndexOf('|');
            return separator >= 0 ? value.Substring(separator + 1).Trim() : value.Trim();
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
#endif
