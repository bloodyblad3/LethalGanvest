#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class VerifyGanvestBundle
{
    private static readonly string[] RequiredClips =
    {
        "Idle", "Walk", "Run", "Dance", "Death",
        "Observe", "Summon", "Talk", "Stun"
    };

    [MenuItem("Ganvest Company/Verify Built AssetBundle")]
    public static void Verify()
    {
        Debug.LogError("[Ganvest Verify] DIAGNOSTIC VERSION 2026-12-20-A");
        string root = System.IO.Directory.GetParent(Application.dataPath).FullName;
        string path = System.IO.Path.Combine(
            root, "BuildOutput", "StandaloneWindows64", "ganvestcompany");

        AssetBundle bundle = AssetBundle.LoadFromFile(path);

        if (bundle == null)
        {
            Debug.LogError("[Ganvest Verify] FAILED: Bundle could not be loaded.");
            return;
        }

        try
        {
            UnityEngine.Object[] assets = bundle.LoadAllAssets();

            EnemyType enemyType = null;
            bool hasPepe = false;

            foreach (UnityEngine.Object asset in assets)
            {
                if (asset is EnemyType)
                    enemyType = asset as EnemyType;

                if (asset is GameObject && asset.name == "GanvestPepe")
                    hasPepe = true;
            }

            Debug.Log("[Ganvest Verify] Loaded objects: " + assets.Length);
            Debug.Log("[Ganvest Verify] EnemyType found: " + (enemyType != null));
            Debug.Log("[Ganvest Verify] GanvestPepe found: " + hasPepe);

            if (enemyType == null)
            {
                Debug.LogError("[Ganvest Verify] FAILED: EnemyType missing.");
                return;
            }

            GameObject enemyPrefab = null;

            SerializedObject serialized = new SerializedObject(enemyType);
            SerializedProperty prefabProperty = serialized.FindProperty("enemyPrefab");

            if (prefabProperty != null)
            {
                enemyPrefab = prefabProperty.objectReferenceValue as GameObject;
                Debug.Log("[Ganvest Verify] enemyPrefab serialized reference found.");
            }
            else
            {
                FieldInfo field = typeof(EnemyType).GetField(
                    "enemyPrefab",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (field != null)
                    enemyPrefab = field.GetValue(enemyType) as GameObject;
            }

            if (enemyPrefab == null)
            {
                Debug.LogError("[Ganvest Verify] FAILED: EnemyType.enemyPrefab is NULL.");
                return;
            }

            Debug.Log("[Ganvest Verify] Enemy prefab: " + enemyPrefab.name);

            Animator[] animators = enemyPrefab.GetComponentsInChildren<Animator>(true);

            if (animators.Length == 0)
            {
                Debug.LogError("[Ganvest Verify] FAILED: No Animator found in enemy prefab.");
                return;
            }

            Animator animator = animators[0];
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;

            if (controller == null)
            {
                Debug.LogError("[Ganvest Verify] FAILED: Animator Controller is NULL.");
                return;
            }

            Debug.Log("[Ganvest Verify] Animator Controller: " + controller.name);
            // Inspect controller loaded from AssetBundle.
            var bundleController =
                controller as UnityEditor.Animations.AnimatorController;

            DumpAnimatorController(
                "ASSETBUNDLE CONTROLLER",
                bundleController
            );

            // Inspect original controller from Unity project.
            var sourceController =
                UnityEditor.AssetDatabase.LoadAssetAtPath<
                    UnityEditor.Animations.AnimatorController
                >(
                    "Assets/GanvestCompany/Animations/GanvestAnimator.controller"
                );

            DumpAnimatorController(
                "SOURCE PROJECT CONTROLLER",
                sourceController
            );
            // Inspect all imported FBX animation objects.
            string modelPath =
                "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";

            Debug.LogError(
                "[Ganvest Verify] ===== FBX IMPORTED ANIMATION ASSETS ====="
            );

            UnityEngine.Object[] allAssets =
                UnityEditor.AssetDatabase.LoadAllAssetsAtPath(modelPath);

            Debug.LogError(
                "[Ganvest Verify] FBX total objects: " + allAssets.Length
            );

            foreach (UnityEngine.Object asset in allAssets)
            {
                AnimationClip clip = asset as AnimationClip;

                if (clip == null)
                    continue;

                Debug.LogError(
                    "[Ganvest Verify] FBX ALL CLIP: '" + clip.name +
                    "' | Length: " + clip.length.ToString("F2") +
                    "s | SubAsset: " +
                    UnityEditor.AssetDatabase.IsSubAsset(clip)
                );
            }

            // Inspect actual imported representations.
            UnityEngine.Object[] representations =
                UnityEditor.AssetDatabase.LoadAllAssetRepresentationsAtPath(
                    modelPath
                );

            Debug.LogError(
                "[Ganvest Verify] FBX representation count: " +
                representations.Length
            );

            foreach (UnityEngine.Object asset in representations)
            {
                AnimationClip clip = asset as AnimationClip;

                if (clip == null)
                    continue;

                Debug.LogError(
                    "[Ganvest Verify] FBX REAL CLIP: '" + clip.name +
                    "' | Length: " + clip.length.ToString("F2") + "s"
                );
            }

            AnimationClip[] clips = controller.animationClips;
            Debug.LogError(
                "[Ganvest Verify] Controller runtime type: " +
                controller.GetType().FullName
            );

            Debug.LogError(
                "[Ganvest Verify] AnimationClip array length: " +
                (clips == null ? -1 : clips.Length)
            );

            for (int i = 0; clips != null && i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];

                if (clip == null)
                {
                    Debug.LogError(
                        "[Ganvest Verify] CLIP SLOT " + i + ": NULL"
                    );
                }
                else
                {
                    Debug.LogError(
                        "[Ganvest Verify] CLIP SLOT " + i +
                        ": " + clip.name +
                        " | Length: " + clip.length.ToString("F2") + "s"
                    );
                }
            }
            bool allFound = true;

            foreach (AnimationClip clip in clips)
            {
                if (clip != null)
                {
                    Debug.Log(
                        "[Ganvest Verify] ACTUAL CLIP: '" + clip.name +
                        "' | Length: " + clip.length.ToString("F2") + "s"
                    );
                }
            }

            foreach (string required in RequiredClips)
            {
                bool found = false;

                foreach (AnimationClip clip in clips)
                {
                    if (clip == null)
                        continue;

                    string actualName = clip.name;

                    int separator = actualName.LastIndexOf('|');
                    if (separator >= 0)
                        actualName = actualName.Substring(separator + 1);

                    separator = actualName.LastIndexOf('/');
                    if (separator >= 0)
                        actualName = actualName.Substring(separator + 1);

                    actualName = actualName.Trim();

                    if (string.Equals(
                        actualName,
                        required,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }

                Debug.Log("[Ganvest Verify] Clip " + required + ": " +
                        (found ? "FOUND" : "MISSING"));

                if (!found)
                    allFound = false;
            }
            Debug.Log("[Ganvest Verify] Controller clip count: " + clips.Length);

            if (hasPepe && enemyPrefab != null && controller != null && allFound)
                Debug.Log("[Ganvest Verify] SUCCESS: prefab reference and all 9 animation clips verified.");
            else
                Debug.LogError("[Ganvest Verify] FAILED: one or more checks did not pass.");
        }
        catch (Exception ex)
        {
            Debug.LogError("[Ganvest Verify] EXCEPTION: " + ex);
        }
        finally
        {
            bundle.Unload(false);
        }
    }
    private static void DumpAnimatorController(
        string label,
        UnityEditor.Animations.AnimatorController animatorController)
    {
        Debug.LogError(
            "[Ganvest Verify] ===== " + label + " ====="
        );

        if (animatorController == null)
        {
            Debug.LogError(
                "[Ganvest Verify] " + label + ": CONTROLLER NULL"
            );
            return;
        }

        var layers = animatorController.layers;

        Debug.LogError(
            "[Ganvest Verify] " + label +
            " | Layers: " + layers.Length
        );

        for (int i = 0; i < layers.Length; i++)
        {
            var layer = layers[i];

            Debug.LogError(
                "[Ganvest Verify] " + label +
                " | Layer: " + layer.name
            );

            DumpStateMachine(
                label,
                layer.stateMachine,
                layer.name
            );
        }
    }

    private static void DumpStateMachine(
        string label,
        UnityEditor.Animations.AnimatorStateMachine machine,
        string path)
    {
        if (machine == null)
        {
            Debug.LogError(
                "[Ganvest Verify] " + label +
                " | StateMachine NULL: " + path
            );
            return;
        }

        foreach (var child in machine.states)
        {
            var state = child.state;

            if (state == null)
            {
                Debug.LogError(
                    "[Ganvest Verify] " + label +
                    " | STATE NULL: " + path
                );
                continue;
            }

            DumpMotion(
                label,
                path + "/" + state.name,
                state.motion
            );
        }

        foreach (var childMachine in machine.stateMachines)
        {
            if (childMachine.stateMachine != null)
            {
                DumpStateMachine(
                    label,
                    childMachine.stateMachine,
                    path + "/" + childMachine.stateMachine.name
                );
            }
        }
    }

    private static void DumpMotion(
        string label,
        string statePath,
        UnityEngine.Motion motion)
    {
        if (motion == null)
        {
            Debug.LogError(
                "[Ganvest Verify] " + label +
                " | " + statePath + " | MOTION NULL"
            );
            return;
        }

        var clip = motion as AnimationClip;

        if (clip != null)
        {
            Debug.LogError(
                "[Ganvest Verify] " + label +
                " | " + statePath +
                " | CLIP: " + clip.name +
                " | Length: " + clip.length.ToString("F2") + "s"
            );
            return;
        }

        var blendTree = motion as UnityEditor.Animations.BlendTree;

        if (blendTree != null)
        {
            Debug.LogError(
                "[Ganvest Verify] " + label +
                " | " + statePath +
                " | BLEND TREE: " + blendTree.name +
                " | Children: " + blendTree.children.Length
            );

            var children = blendTree.children;

            for (int i = 0; i < children.Length; i++)
            {
                DumpMotion(
                    label,
                    statePath + "/BlendChild" + i,
                    children[i].motion
                );
            }

            return;
        }

        Debug.LogError(
            "[Ganvest Verify] " + label +
            " | " + statePath +
            " | UNKNOWN MOTION TYPE: " + motion.GetType().FullName
        );
    }
}
#endif
