using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class FixGanvestAnimatorClipReferences
{
    private const string ControllerPath =
        "Assets/GanvestCompany/Animations/GanvestAnimator.controller";

    private const string FbxPath =
        "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";

    private static readonly string[] RequiredClips =
    {
        "Idle", "Walk", "Run", "Dance", "Death",
        "Observe", "Summon", "Talk", "Stun"
    };

    [MenuItem("Ganvest Company/Repair Animator Clip References")]
    public static void Repair()
    {
        try
        {
            AnimatorController controller =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(
                    ControllerPath
                );

            if (controller == null)
            {
                Debug.LogError(
                    "[Ganvest Repair] Animator Controller not found."
                );
                return;
            }

            UnityEngine.Object[] importedAssets =
                AssetDatabase.LoadAllAssetRepresentationsAtPath(FbxPath);

            Dictionary<string, AnimationClip> clips =
                new Dictionary<string, AnimationClip>();

            foreach (UnityEngine.Object asset in importedAssets)
            {
                AnimationClip clip = asset as AnimationClip;

                if (clip == null)
                    continue;

                if (!AssetDatabase.IsSubAsset(clip))
                    continue;

                if (clip.name.StartsWith(
                    "__preview__", StringComparison.Ordinal))
                    continue;

                int separator = clip.name.LastIndexOf('|');

                string shortName = separator >= 0
                    ? clip.name.Substring(separator + 1)
                    : clip.name;

                bool required = Array.IndexOf(
                    RequiredClips, shortName
                ) >= 0;

                if (!required)
                    continue;

                if (clips.ContainsKey(shortName))
                {
                    Debug.LogError(
                        "[Ganvest Repair] Duplicate clip: " + shortName
                    );
                    return;
                }

                clips.Add(shortName, clip);
            }

            foreach (string required in RequiredClips)
            {
                if (!clips.ContainsKey(required))
                {
                    Debug.LogError(
                        "[Ganvest Repair] Missing real FBX clip: " +
                        required
                    );
                    return;
                }
            }

            Dictionary<string, AnimatorState> states =
                new Dictionary<string, AnimatorState>();

            HashSet<string> duplicates = new HashSet<string>();

            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                CollectStates(
                    layer.stateMachine,
                    states,
                    duplicates
                );
            }

            foreach (string required in RequiredClips)
            {
                if (duplicates.Contains(required))
                {
                    Debug.LogError(
                        "[Ganvest Repair] Duplicate state: " + required
                    );
                    return;
                }

                if (!states.ContainsKey(required))
                {
                    Debug.LogError(
                        "[Ganvest Repair] Missing Animator state: " +
                        required
                    );
                    return;
                }
            }

            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;

            string controllerFullPath = Path.Combine(
                projectRoot,
                ControllerPath.Replace(
                    '/', Path.DirectorySeparatorChar
                )
            );

            string backupPath = Path.Combine(
                projectRoot,
                "GanvestAnimator.controller.backup." +
                DateTime.Now.ToString("yyyyMMdd_HHmmss")
            );

            File.Copy(controllerFullPath, backupPath, false);

            Debug.Log(
                "[Ganvest Repair] Backup created: " + backupPath
            );

            Undo.RecordObject(
                controller,
                "Repair Ganvest Animation References"
            );

            foreach (string required in RequiredClips)
            {
                AnimatorState state = states[required];
                Motion oldMotion = state.motion;

                state.motion = clips[required];

                EditorUtility.SetDirty(state);

                Debug.Log(
                    "[Ganvest Repair] " + required +
                    " | Old: " +
                    (oldMotion != null ? oldMotion.name : "NULL") +
                    " | New: " + clips[required].name
                );
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            // Reload and verify saved references.
            AnimatorController savedController =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(
                    ControllerPath
                );

            Dictionary<string, AnimatorState> savedStates =
                new Dictionary<string, AnimatorState>();

            HashSet<string> savedDuplicates =
                new HashSet<string>();

            foreach (AnimatorControllerLayer layer in savedController.layers)
            {
                CollectStates(
                    layer.stateMachine,
                    savedStates,
                    savedDuplicates
                );
            }

            bool success = true;

            foreach (string required in RequiredClips)
            {
                bool valid =
                    savedStates.ContainsKey(required) &&
                    savedStates[required].motion == clips[required];

                Debug.Log(
                    "[Ganvest Repair] Saved " + required +
                    ": " + (valid ? "OK" : "FAILED")
                );

                if (!valid)
                    success = false;
            }

            if (success)
            {
                Debug.LogError(
                    "[Ganvest Repair] SUCCESS: all 9 Animator states " +
                    "now reference real FBX AnimationClip sub-assets. " +
                    "Transitions and parameters were preserved."
                );
            }
            else
            {
                Debug.LogError(
                    "[Ganvest Repair] FAILED: saved reference check failed."
                );
            }
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "[Ganvest Repair] Exception: " + ex
            );
        }
    }

    private static void CollectStates(
        AnimatorStateMachine machine,
        Dictionary<string, AnimatorState> states,
        HashSet<string> duplicates)
    {
        if (machine == null)
            return;

        foreach (ChildAnimatorState child in machine.states)
        {
            AnimatorState state = child.state;

            if (state == null)
                continue;

            if (states.ContainsKey(state.name))
                duplicates.Add(state.name);
            else
                states.Add(state.name, state);
        }

        foreach (ChildAnimatorStateMachine childMachine
            in machine.stateMachines)
        {
            CollectStates(
                childMachine.stateMachine,
                states,
                duplicates
            );
        }
    }
}
