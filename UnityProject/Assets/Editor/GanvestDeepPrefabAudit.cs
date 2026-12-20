// Read-only deep audit for Ganvest Company Unity prefab integration.
// Unity 2022.3.9f1. Writes Ganvest_Deep_Prefab_Audit.txt to the project root.

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Audio;
using Unity.Netcode;

public static class GanvestDeepPrefabAudit
{
    private const string PrefabPath = "Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab";
    private const string EnemyTypePath = "Assets/ModAssets/GanvestCompany/GanvestEnemyType.asset";
    private const string ModelPath = "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";
    private static readonly StringBuilder Report = new StringBuilder(32768);

    [MenuItem("Ganvest Company/Diagnostics/Run Deep Prefab Audit")]
    public static void Run()
    {
        Report.Clear();
        Line("========== GANVEST DEEP UNITY PREFAB AUDIT ==========");
        Line("Unity: " + Application.unityVersion);
        Line("Project: " + Directory.GetParent(Application.dataPath)?.FullName);
        Line("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        Line("NOTE: Read-only inspection. No Unity assets are modified.");

        AuditModelImport();
        AuditPrefab();
        AuditEnemyType();
        AuditBundleAssignments();

        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrEmpty(projectRoot))
        {
            Debug.LogError("Ganvest deep audit: could not resolve project root.");
            return;
        }

        string output = Path.Combine(projectRoot, "Ganvest_Deep_Prefab_Audit.txt");
        File.WriteAllText(output, Report.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();
        Debug.Log("Ganvest deep audit completed: " + output);
        EditorUtility.RevealInFinder(output);
    }

    private static void AuditModelImport()
    {
        Section("MODEL IMPORT / AVATAR / CLIPS");
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Line("MODEL IMPORTER: NOT FOUND at " + ModelPath);
            return;
        }

        Line("MODEL: " + ModelPath);
        Line("animationType=" + importer.animationType +
             " importAnimation=" + importer.importAnimation +
             " avatarSetup=" + importer.avatarSetup +
             " avatarSource=" + importer.sourceAvatar);
        Line("scaleFactor=" + importer.globalScale + " meshCompression=" + importer.meshCompression);

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
        foreach (Avatar avatar in assets.OfType<Avatar>())
            Line("AVATAR: " + avatar.name + " isValid=" + avatar.isValid + " isHuman=" + avatar.isHuman);

        foreach (AnimationClip clip in assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
        {
            Line("CLIP: " + clip.name + " length=" + clip.length.ToString("0.###") +
                 "s frameRate=" + clip.frameRate.ToString("0.##") +
                 " legacy=" + clip.legacy + " loop=" + clip.isLooping);
        }

        DumpAssetImporter(ModelPath);
    }

    private static void AuditPrefab()
    {
        Section("GANVEST PREFAB");
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefabAsset == null)
        {
            Line("PREFAB NOT FOUND: " + PrefabPath);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Line("PREFAB: " + PrefabPath);
            Line("Root: " + root.name + " active=" + root.activeSelf +
                 " tag=" + root.tag + " layer=" + LayerMask.LayerToName(root.layer));

            Line("-- ROOT COMPONENTS --");
            foreach (Component component in root.GetComponents<Component>())
            {
                if (component == null) { Line("MISSING SCRIPT COMPONENT"); continue; }
                Line("COMPONENT: " + component.GetType().FullName + " enabled=" + IsEnabled(component));
                if (component.GetType().FullName == "GanvestCompany.GanvestEnemyAI")
                    DumpSerializedObject(component, "GANVEST AI SERIALIZED FIELDS");
            }

            NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                Line("NAVMESH: enabled=" + agent.enabled + " speed=" + agent.speed +
                     " angularSpeed=" + agent.angularSpeed + " acceleration=" + agent.acceleration +
                     " radius=" + agent.radius + " height=" + agent.height +
                     " baseOffset=" + agent.baseOffset + " stoppingDistance=" + agent.stoppingDistance +
                     " updatePosition=" + agent.updatePosition + " updateRotation=" + agent.updateRotation);
            }

            NetworkObject netObj = root.GetComponent<NetworkObject>();
            Line("NETWORK OBJECT: " + (netObj == null ? "MISSING" : "present"));

            Line("-- HIERARCHY / IMPORTANT COMPONENTS --");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string path = GetPath(root.transform, t);
                Line("NODE: " + path + " active=" + t.gameObject.activeSelf +
                     " tag=" + t.tag + " layer=" + LayerMask.LayerToName(t.gameObject.layer));

                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null) { Line("  COMPONENT: MISSING SCRIPT"); continue; }
                    if (c is Animator animator) DumpAnimator(animator, path);
                    else if (c is SkinnedMeshRenderer skinned) DumpSkinnedRenderer(skinned, path);
                    else if (c is AudioSource audio) DumpAudio(audio, path);
                    else if (c.GetType().Name == "ScanNodeProperties") DumpSerializedObject(c, "SCAN NODE FIELDS @ " + path);
                    else if (c.GetType().Name == "EnemyAICollisionDetect") Line("  COMPONENT: EnemyAICollisionDetect");
                    else if (c is Collider collider)
                        Line("  COLLIDER: " + c.GetType().Name + " enabled=" + collider.enabled +
                             " isTrigger=" + collider.isTrigger + " boundsSize=" + collider.bounds.size);
                    else if (c is Rigidbody body)
                        Line("  RIGIDBODY: isKinematic=" + body.isKinematic + " useGravity=" + body.useGravity +
                             " mass=" + body.mass + " constraints=" + body.constraints);
                    else if (!(c is Transform) && !(c is MeshRenderer) && !(c is MeshFilter))
                        Line("  COMPONENT: " + c.GetType().FullName + " enabled=" + IsEnabled(c));
                }
            }

            Line("-- RENDERER SUMMARY --");
            SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Line("SkinnedMeshRenderer count=" + renderers.Length);
            foreach (SkinnedMeshRenderer renderer in renderers) DumpSkinnedRenderer(renderer, GetPath(root.transform, renderer.transform));

            Line("-- ALL CHILD AUDIO SOURCES --");
            foreach (AudioSource audio in root.GetComponentsInChildren<AudioSource>(true))
                DumpAudio(audio, GetPath(root.transform, audio.transform));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void DumpAnimator(Animator animator, string path)
    {
        Line("ANIMATOR @ " + path + ": enabled=" + animator.enabled +
             " applyRootMotion=" + animator.applyRootMotion +
             " cullingMode=" + animator.cullingMode +
             " avatar=" + (animator.avatar == null ? "NULL" : animator.avatar.name) +
             " avatarValid=" + (animator.avatar != null && animator.avatar.isValid) +
             " controller=" + (animator.runtimeAnimatorController == null ? "NULL" : animator.runtimeAnimatorController.name));

        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        if (runtime == null) return;

        Line("  CONTROLLER TYPE: " + runtime.GetType().FullName + " clips=" + runtime.animationClips.Length);
        foreach (AnimationClip clip in runtime.animationClips)
            Line("  CONTROLLER CLIP: " + clip.name + " length=" + clip.length.ToString("0.###") +
                 "s loop=" + clip.isLooping + " legacy=" + clip.legacy);

        AnimatorController controller = runtime as AnimatorController;
        if (controller == null && runtime is AnimatorOverrideController overrideController)
        {
            Line("  OVERRIDE BASE: " + overrideController.runtimeAnimatorController?.name);
            controller = overrideController.runtimeAnimatorController as AnimatorController;
        }
        if (controller == null) return;

        foreach (AnimatorControllerParameter parameter in controller.parameters)
            Line("  PARAMETER: " + parameter.name + " type=" + parameter.type +
                 " defaultBool=" + parameter.defaultBool + " defaultFloat=" + parameter.defaultFloat +
                 " defaultInt=" + parameter.defaultInt);

        for (int i = 0; i < controller.layers.Length; i++)
        {
            AnimatorControllerLayer layer = controller.layers[i];
            Line("  LAYER[" + i + "]: " + layer.name + " weight=" + layer.defaultWeight +
                 " blending=" + layer.blendingMode + " defaultState=" + (layer.stateMachine.defaultState?.name ?? "NULL"));
            DumpStateMachine(layer.stateMachine, "    ");
        }
    }

    private static void DumpStateMachine(AnimatorStateMachine machine, string indent)
    {
        foreach (ChildAnimatorState child in machine.states)
        {
            AnimatorState state = child.state;
            string motionName = state.motion == null ? "NULL" : state.motion.name;
            Line(indent + "STATE: " + state.name + " motion=" + motionName +
                 " speed=" + state.speed + " tag=" + state.tag + " writeDefaults=" + state.writeDefaultValues);
            foreach (AnimatorStateTransition transition in state.transitions)
            {
                string conditions = string.Join(", ", transition.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold));
                Line(indent + "  TRANSITION: -> " + (transition.destinationState?.name ?? (transition.isExit ? "EXIT" : "<no destination>")) +
                     " exitTime=" + transition.hasExitTime + ":" + transition.exitTime +
                     " duration=" + transition.duration + " interruption=" + transition.interruptionSource +
                     " conditions=[" + conditions + "]");
            }
        }
        foreach (ChildAnimatorStateMachine childMachine in machine.stateMachines)
        {
            Line(indent + "SUBMACHINE: " + childMachine.stateMachine.name);
            DumpStateMachine(childMachine.stateMachine, indent + "  ");
        }
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
        {
            string conditions = string.Join(", ", transition.conditions.Select(c => c.parameter + " " + c.mode + " " + c.threshold));
            Line(indent + "ANY STATE TRANSITION: -> " + (transition.destinationState?.name ?? "<no destination>") +
                 " conditions=[" + conditions + "]");
        }
    }

    private static void DumpSkinnedRenderer(SkinnedMeshRenderer renderer, string path)
    {
        Mesh mesh = renderer.sharedMesh;
        Transform[] bones = renderer.bones;
        int missingBones = bones == null ? -1 : bones.Count(b => b == null);
        Line("SKINNED RENDERER @ " + path + ": enabled=" + renderer.enabled +
             " mesh=" + (mesh == null ? "NULL" : mesh.name) +
             " vertices=" + (mesh == null ? -1 : mesh.vertexCount) +
             " bones=" + (bones == null ? -1 : bones.Length) +
             " missingBones=" + missingBones +
             " rootBone=" + (renderer.rootBone == null ? "NULL" : renderer.rootBone.name) +
             " materials=" + renderer.sharedMaterials.Length +
             " updateWhenOffscreen=" + renderer.updateWhenOffscreen);
        if (renderer.sharedMaterials != null)
        {
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                Line("  MATERIAL[" + i + "]: " + (renderer.sharedMaterials[i] == null ? "NULL" : renderer.sharedMaterials[i].name));
        }
        if (bones != null)
        {
            foreach (Transform bone in bones.Where(b => b != null).Take(8))
                Line("  BONE SAMPLE: " + bone.name);
            if (bones.Length > 8) Line("  ... " + (bones.Length - 8) + " more bones");
        }
    }

    private static void DumpAudio(AudioSource audio, string path)
    {
        Line("AUDIO SOURCE @ " + path + ": enabled=" + audio.enabled +
             " clip=" + (audio.clip == null ? "NULL" : audio.clip.name) +
             " playOnAwake=" + audio.playOnAwake + " loop=" + audio.loop +
             " spatialBlend=" + audio.spatialBlend + " volume=" + audio.volume +
             " minDistance=" + audio.minDistance + " maxDistance=" + audio.maxDistance +
             " outputMixer=" + (audio.outputAudioMixerGroup == null ? "NULL" : audio.outputAudioMixerGroup.name));
    }

    private static void AuditEnemyType()
    {
        Section("ENEMY TYPE SCRIPTABLE OBJECT");
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(EnemyTypePath);
        if (asset == null)
        {
            Line("ENEMY TYPE NOT FOUND: " + EnemyTypePath);
            return;
        }

        Line("ASSET: " + EnemyTypePath + " type=" + asset.GetType().FullName + " name=" + asset.name);
        DumpSerializedObject(asset, "ENEMY TYPE SERIALIZED FIELDS");
        DumpAssetImporter(EnemyTypePath);
    }

    private static void AuditBundleAssignments()
    {
        Section("ASSET BUNDLE LABELS");
        DumpAssetImporter(PrefabPath);
        DumpAssetImporter(EnemyTypePath);
        DumpAssetImporter(ModelPath);

        string controllerPath = null;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null)
        {
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.runtimeAnimatorController != null)
                controllerPath = AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);
        }
        if (!string.IsNullOrEmpty(controllerPath)) DumpAssetImporter(controllerPath);
        else Line("CONTROLLER ASSET PATH: not resolved from prefab Animator");
    }

    private static void DumpAssetImporter(string path)
    {
        AssetImporter importer = AssetImporter.GetAtPath(path);
        if (importer == null) { Line("IMPORTER: unavailable for " + path); return; }
        Line("IMPORTER: " + path + " bundle='" + importer.assetBundleName + "' variant='" + importer.assetBundleVariant +
             "' labels=[" + string.Join(", ", AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(path))) + "]");
    }

    private static void DumpSerializedObject(UnityEngine.Object target, string heading)
    {
        Line("-- " + heading + " --");
        try
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty iterator = serialized.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.depth > 4) continue;
                string value;
                if (iterator.propertyType == SerializedPropertyType.ObjectReference)
                {
                    UnityEngine.Object reference = iterator.objectReferenceValue;
                    value = reference == null ? "NULL" : reference.name + " (" + reference.GetType().Name + ") @ " + AssetDatabase.GetAssetPath(reference);
                    if (iterator.objectReferenceInstanceIDValue != 0 && reference == null)
                        value += " [MISSING REFERENCE]";
                }
                else if (iterator.isArray && iterator.propertyType != SerializedPropertyType.String)
                    value = "Array size=" + iterator.arraySize;
                else if (iterator.propertyType == SerializedPropertyType.String)
                    value = "\"" + iterator.stringValue + "\"";
                else if (iterator.propertyType == SerializedPropertyType.Boolean)
                    value = iterator.boolValue.ToString();
                else if (iterator.propertyType == SerializedPropertyType.Integer)
                    value = iterator.intValue.ToString();
                else if (iterator.propertyType == SerializedPropertyType.Float)
                    value = iterator.floatValue.ToString("0.###");
                else if (iterator.propertyType == SerializedPropertyType.Enum)
                    value = iterator.enumDisplayNames.Length > iterator.enumValueIndex && iterator.enumValueIndex >= 0
                        ? iterator.enumDisplayNames[iterator.enumValueIndex] : iterator.enumValueIndex.ToString();
                else
                    value = iterator.propertyType.ToString();
                Line("  PROPERTY: " + iterator.propertyPath + " = " + value);
            }
        }
        catch (Exception ex)
        {
            Line("SERIALIZED OBJECT ERROR: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static string GetPath(Transform root, Transform current)
    {
        if (current == root) return root.name;
        List<string> parts = new List<string>();
        Transform t = current;
        while (t != null)
        {
            parts.Add(t.name);
            if (t == root) break;
            t = t.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    private static string IsEnabled(Component component)
    {
        if (component is Behaviour behaviour) return behaviour.enabled.ToString();
        return "n/a";
    }

    private static void Section(string title)
    {
        Line(string.Empty);
        Line("--- " + title + " ---");
    }

    private static void Line(string value) => Report.AppendLine(value);
}
