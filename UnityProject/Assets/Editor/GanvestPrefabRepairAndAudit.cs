#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace GanvestCompany.Editor
{
    /// <summary>
    /// Repairs only the generated Ganvest prefab and its EnemyType asset.
    /// Creates a backup outside UnityProject before making changes.
    /// </summary>
    public static class GanvestPrefabRepairAndAudit
    {
        private const string PrefabPath = "Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab";
        private const string EnemyTypePath = "Assets/ModAssets/GanvestCompany/GanvestEnemyType.asset";
        private const string ControllerPath = "Assets/GanvestCompany/Animations/GanvestAnimator.controller";
        private const int ExpectedEnemyHp = 4;
        private const float ExpectedSyncMovementSpeed = 0.22f;
        private const float ExpectedUpdatePositionThreshold = 0.4f;
        private const float ExpectedAiInterval = 0.2f;

        private static readonly string[] StateNames = { "Wandering", "Hunting", "Dancing" };

        [MenuItem("Ganvest Company/Repair + Verify Generated Prefab")]
        public static void RepairAndVerify()
        {
            string backupDirectory = null;
            try
            {
                ValidateAssets();
                backupDirectory = CreateBackup();
                RepairPrefab();
                RepairEnemyType();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                string report = BuildReport(backupDirectory);
                string reportPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                    "Ganvest_Prefab_Repair_Audit.txt");
                File.WriteAllText(reportPath, report, new UTF8Encoding(false));

                Debug.Log("[Ganvest] Prefab repair complete. Backup: " + backupDirectory +
                          " | Report: " + reportPath);
                EditorUtility.DisplayDialog("Ganvest Company",
                    "Generated prefab settings repaired and verified.\n\n" +
                    "Backup: " + backupDirectory + "\n\n" +
                    "Report: Ganvest_Prefab_Repair_Audit.txt\n\n" +
                    "Do not rerun the old Setup Enemy Prefab + Animator wizard; use this repair script if needed.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Ganvest repair failed", exception.Message, "OK");
            }
        }

        private static void ValidateAssets()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
                throw new FileNotFoundException("Generated prefab not found: " + PrefabPath);
            if (AssetDatabase.LoadAssetAtPath<EnemyType>(EnemyTypePath) == null)
                throw new FileNotFoundException("EnemyType asset not found: " + EnemyTypePath);
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null)
                throw new FileNotFoundException("Animator Controller not found: " + ControllerPath);
        }

        private static string CreateBackup()
        {
            string unityProjectRoot = Directory.GetParent(Application.dataPath).FullName;
            string projectRoot = Directory.GetParent(unityProjectRoot).FullName;
            string backupRoot = Path.Combine(projectRoot,
                "_GanvestPrefabBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupRoot);

            BackupAsset(PrefabPath, backupRoot);
            BackupAsset(EnemyTypePath, backupRoot);
            BackupAsset(ControllerPath, backupRoot);
            return backupRoot;
        }

        private static void BackupAsset(string assetPath, string backupRoot)
        {
            string source = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length)
                .Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(source))
                throw new FileNotFoundException("Cannot back up asset file: " + source);

            string destination = Path.Combine(backupRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(source, destination, true);
            if (File.Exists(source + ".meta"))
                File.Copy(source + ".meta", destination + ".meta", true);
        }

        private static void RepairPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                GanvestEnemyAI ai = root.GetComponent<GanvestEnemyAI>();
                if (ai == null)
                    throw new InvalidOperationException("GanvestEnemyAI is missing from the prefab root.");

                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                if (agent == null)
                    throw new InvalidOperationException("NavMeshAgent is missing from the prefab root.");

                Animator animator = FindChildComponent<Animator>(root.transform, "GanvestModel");
                if (animator == null || animator.runtimeAnimatorController == null)
                    throw new InvalidOperationException("GanvestModel Animator or its Controller is missing.");

                AudioSource voice = FindChildComponent<AudioSource>(root.transform, "CreatureVoice");
                AudioSource sfx = FindChildComponent<AudioSource>(root.transform, "CreatureSFX");
                Transform eye = FindChildTransform(root.transform, "Eye");
                if (voice == null || sfx == null || eye == null)
                    throw new InvalidOperationException("CreatureVoice, CreatureSFX or Eye is missing.");

                var serialized = new SerializedObject(ai);
                SetObject(serialized, "agent", agent, required: true);
                SetObject(serialized, "creatureAnimator", animator, required: true);
                SetObject(serialized, "creatureVoice", voice, required: true);
                SetObject(serialized, "creatureSFX", sfx, required: true);
                SetObject(serialized, "eye", eye, required: true);
                SetObject(serialized, "dieSFX", null, required: false); // No Ganvest death clip supplied yet.
                SetObject(serialized, "enemyType", AssetDatabase.LoadAssetAtPath<EnemyType>(EnemyTypePath), required: true);
                SetInt(serialized, "enemyHP", ExpectedEnemyHp, required: true);
                SetInt(serialized, "currentBehaviourStateIndex", 0, required: true);
                SetFloat(serialized, "AIIntervalTime", ExpectedAiInterval, required: true);
                SetFloat(serialized, "syncMovementSpeed", ExpectedSyncMovementSpeed, required: true);
                SetFloat(serialized, "updatePositionThreshold", ExpectedUpdatePositionThreshold, required: true);
                SetRendererArray(serialized, "skinnedMeshRenderers", animator.GetComponentsInChildren<SkinnedMeshRenderer>(true));
                SetRendererArray(serialized, "meshRenderers", animator.GetComponentsInChildren<MeshRenderer>(true));
                ConfigureBehaviourStates(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ai);

                // The mod plays pepe.wav / shneine.wav / fa.wav with PlayOneShot.
                // AudioSource.clip must not retain the template's looping music.
                voice.clip = null;
                voice.playOnAwake = false;
                voice.loop = false;
                voice.spatialBlend = 1f;
                EditorUtility.SetDirty(voice);

                sfx.clip = null;
                sfx.playOnAwake = false;
                sfx.loop = false;
                EditorUtility.SetDirty(sfx);

                Component scanNodeProperties = FindComponentByTypeName(root.transform, "ScanNode", "ScanNodeProperties");
                if (scanNodeProperties == null)
                    throw new InvalidOperationException("ScanNodeProperties component is missing under ScanNode.");
                var scanSerialized = new SerializedObject(scanNodeProperties);
                SetString(scanSerialized, "headerText", "Ganvest", required: true);
                scanSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(scanNodeProperties);

                ConfigureCollisionReference(root, ai);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void RepairEnemyType()
        {
            EnemyType enemyType = AssetDatabase.LoadAssetAtPath<EnemyType>(EnemyTypePath);
            var serialized = new SerializedObject(enemyType);
            SetString(serialized, "enemyName", "Ganvest", required: true);
            SetObject(serialized, "enemyPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), required: true);
            // Remove the ExampleEnemy template's Skibidi hit voice. Ganvest has its own external WAV voice clips.
            SetObject(serialized, "hitEnemyVoiceSFX", null, required: false);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(enemyType);

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureBehaviourStates(SerializedObject serialized)
        {
            SerializedProperty states = serialized.FindProperty("enemyBehaviourStates");
            if (states == null || !states.isArray)
                throw new InvalidOperationException("EnemyAI.enemyBehaviourStates array was not found.");

            states.arraySize = StateNames.Length;
            for (int i = 0; i < StateNames.Length; i++)
            {
                SerializedProperty state = states.GetArrayElementAtIndex(i);
                SetRelativeString(state, "name", StateNames[i], required: true);
                SetRelativeObject(state, "VoiceClip", null);
                SetRelativeBool(state, "playOneShotVoice", false);
                SetRelativeObject(state, "SFXClip", null);
                SetRelativeBool(state, "playOneShotSFX", false);
                SetRelativeBool(state, "IsAnimTrigger", false);
                SetRelativeString(state, "parameterString", string.Empty, required: false);
                SetRelativeBool(state, "boolValue", false);
            }
        }

        private static void ConfigureCollisionReference(GameObject root, GanvestEnemyAI ai)
        {
            Component collision = FindComponentByTypeName(root.transform, "Collision", "EnemyAICollisionDetect");
            if (collision == null)
                throw new InvalidOperationException("EnemyAICollisionDetect is missing under Collision.");
            var serialized = new SerializedObject(collision);
            SetObject(serialized, "mainScript", ai, required: true);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(collision);
        }

        private static string BuildReport(string backupDirectory)
        {
            EnemyType enemyType = AssetDatabase.LoadAssetAtPath<EnemyType>(EnemyTypePath);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                GanvestEnemyAI ai = root.GetComponent<GanvestEnemyAI>();
                NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
                Animator animator = FindChildComponent<Animator>(root.transform, "GanvestModel");
                AudioSource voice = FindChildComponent<AudioSource>(root.transform, "CreatureVoice");
                Component scanNode = FindComponentByTypeName(root.transform, "ScanNode", "ScanNodeProperties");
                var aiSerialized = new SerializedObject(ai);
                SerializedProperty states = aiSerialized.FindProperty("enemyBehaviourStates");
                SerializedProperty enemyHp = aiSerialized.FindProperty("enemyHP");
                SerializedProperty sync = aiSerialized.FindProperty("syncMovementSpeed");
                SerializedProperty threshold = aiSerialized.FindProperty("updatePositionThreshold");
                SerializedProperty agentProperty = aiSerialized.FindProperty("agent");
                SerializedProperty dieSfxProperty = aiSerialized.FindProperty("dieSFX");

                StringBuilder report = new StringBuilder();
                report.AppendLine("========== GANVEST PREFAB REPAIR AUDIT ==========");
                report.AppendLine("Unity: " + Application.unityVersion);
                report.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                report.AppendLine("Backup: " + backupDirectory);
                report.AppendLine("NOTE: Repair script modified only the generated Ganvest prefab and EnemyType assets.");
                report.AppendLine();
                report.AppendLine("--- AI CORE ---");
                report.AppendLine("GanvestEnemyAI=" + (ai != null));
                report.AppendLine("NavMeshAgent=" + (agent != null));
                report.AppendLine("AI.agent assigned=" + (agentProperty != null && agentProperty.objectReferenceValue == agent));
                report.AppendLine("enemyHP=" + (enemyHp != null ? enemyHp.intValue.ToString() : "MISSING"));
                report.AppendLine("syncMovementSpeed=" + (sync != null ? sync.floatValue.ToString("0.###") : "MISSING"));
                report.AppendLine("updatePositionThreshold=" + (threshold != null ? threshold.floatValue.ToString("0.###") : "MISSING"));
                report.AppendLine("AIIntervalTime=" + (aiSerialized.FindProperty("AIIntervalTime")?.floatValue.ToString("0.###") ?? "MISSING"));
                report.AppendLine("dieSFX=" + (dieSfxProperty != null && dieSfxProperty.objectReferenceValue != null ? dieSfxProperty.objectReferenceValue.name : "None (intentional until Ganvest death audio is supplied)"));
                report.AppendLine();
                report.AppendLine("--- BEHAVIOUR STATES ---");
                if (states == null || !states.isArray)
                    report.AppendLine("enemyBehaviourStates=MISSING");
                else
                {
                    report.AppendLine("count=" + states.arraySize);
                    for (int i = 0; i < states.arraySize; i++)
                    {
                        SerializedProperty state = states.GetArrayElementAtIndex(i);
                        report.AppendLine("STATE[" + i + "] name=" + ReadRelativeString(state, "name") +
                            " voice=" + ReadRelativeObjectName(state, "VoiceClip") +
                            " playVoice=" + ReadRelativeBool(state, "playOneShotVoice") +
                            " sfx=" + ReadRelativeObjectName(state, "SFXClip") +
                            " playSfx=" + ReadRelativeBool(state, "playOneShotSFX") +
                            " animTrigger=" + ReadRelativeBool(state, "IsAnimTrigger") +
                            " parameter=" + ReadRelativeString(state, "parameterString") +
                            " bool=" + ReadRelativeBool(state, "boolValue"));
                    }
                }
                report.AppendLine();
                report.AppendLine("--- AUDIO / SCAN ---");
                report.AppendLine("CreatureVoice clip=" + (voice != null && voice.clip != null ? voice.clip.name : "None"));
                report.AppendLine("CreatureVoice playOnAwake=" + (voice != null && voice.playOnAwake));
                report.AppendLine("CreatureVoice loop=" + (voice != null && voice.loop));
                report.AppendLine("ScanNode header=" + (scanNode != null ? ReadSerializedString(scanNode, "headerText") : "MISSING"));
                report.AppendLine("EnemyType hitEnemyVoiceSFX=" + (enemyType.hitEnemyVoiceSFX != null ? enemyType.hitEnemyVoiceSFX.name : "None"));
                report.AppendLine();
                report.AppendLine("--- ANIMATOR ---");
                report.AppendLine("Controller=" + (animator != null && animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "MISSING"));
                report.AppendLine("Avatar valid=" + (animator != null && animator.avatar != null && animator.avatar.isValid));
                report.AppendLine("Base Layer defaultWeight=" + (controller != null && controller.layers.Length > 0 ? controller.layers[0].defaultWeight.ToString("0.###") : "MISSING"));
                report.AppendLine("Base Layer note=Unity ignores defaultWeight for the first Animator layer; the reported 0 is not a blocker.");
                report.AppendLine();
                report.AppendLine("--- ENEMY TYPE ---");
                report.AppendLine("EnemyType=" + (enemyType != null ? enemyType.name : "MISSING"));
                report.AppendLine("enemyName=" + (enemyType != null ? enemyType.enemyName : "MISSING"));
                report.AppendLine("enemyPrefab=" + (enemyType != null && enemyType.enemyPrefab != null ? enemyType.enemyPrefab.name : "MISSING"));
                return report.ToString();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            Transform child = FindChildTransform(parent, childName);
            return child != null ? child.GetComponent<T>() : null;
        }

        private static Transform FindChildTransform(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName) return child;
                Transform nested = FindChildTransform(child, childName);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Component FindComponentByTypeName(Transform parent, string childName, string typeName)
        {
            Transform child = FindChildTransform(parent, childName);
            if (child == null) return null;
            foreach (Component component in child.GetComponents<Component>())
                if (component != null && component.GetType().Name == typeName)
                    return component;
            return null;
        }

        private static void SetObject(SerializedObject so, string name, UnityEngine.Object value, bool required)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null || p.propertyType != SerializedPropertyType.ObjectReference)
            {
                if (required) throw new InvalidOperationException("Required object reference not found: " + name);
                return;
            }
            p.objectReferenceValue = value;
        }

        private static void SetInt(SerializedObject so, string name, int value, bool required)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null || p.propertyType != SerializedPropertyType.Integer)
            {
                if (required) throw new InvalidOperationException("Required integer property not found: " + name);
                return;
            }
            p.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string name, float value, bool required)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null || p.propertyType != SerializedPropertyType.Float)
            {
                if (required) throw new InvalidOperationException("Required float property not found: " + name);
                return;
            }
            p.floatValue = value;
        }

        private static void SetString(SerializedObject so, string name, string value, bool required)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null || p.propertyType != SerializedPropertyType.String)
            {
                if (required) throw new InvalidOperationException("Required string property not found: " + name);
                return;
            }
            p.stringValue = value;
        }

        private static void SetRendererArray(SerializedObject so, string name, Renderer[] renderers)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null || !p.isArray)
                throw new InvalidOperationException("Renderer array not found: " + name);
            p.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }

        private static void SetRelativeString(SerializedProperty parent, string name, string value, bool required)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p == null || p.propertyType != SerializedPropertyType.String)
            {
                if (required) throw new InvalidOperationException("BehaviourState string field not found: " + name);
                return;
            }
            p.stringValue = value;
        }

        private static void SetRelativeObject(SerializedProperty parent, string name, UnityEngine.Object value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null && p.propertyType == SerializedPropertyType.ObjectReference)
                p.objectReferenceValue = value;
        }

        private static void SetRelativeBool(SerializedProperty parent, string name, bool value)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean)
                p.boolValue = value;
        }

        private static string ReadRelativeString(SerializedProperty parent, string name)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            return p != null ? p.stringValue : "<missing>";
        }

        private static string ReadRelativeObjectName(SerializedProperty parent, string name)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            return p != null && p.objectReferenceValue != null ? p.objectReferenceValue.name : "None";
        }

        private static bool ReadRelativeBool(SerializedProperty parent, string name)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            return p != null && p.boolValue;
        }

        private static string ReadSerializedString(UnityEngine.Object target, string name)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(name);
            return p != null ? p.stringValue : "<missing>";
        }
    }
}
#endif
