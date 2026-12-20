#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GanvestCompany.Editor
{
    /// <summary>
    /// Idempotently imports the 0.3.0 FBX clips and wires the new one-shot
    /// personality actions into the existing GanvestAnimator controller.
    /// Existing locomotion/death states and enemy Behaviour States are preserved.
    /// </summary>
    public static class UpdateGanvestAnimator
    {
        private const string PrefabPath = "Assets/ModAssets/GanvestCompany/GanvestEnemyObj.prefab";
        private const string ModelFileName = "Ganvest_Cursed_Rigged.fbx";
        private static readonly string[] OneShotActions = { "Observe", "Summon", "Talk", "Stun" };
        private static readonly HashSet<string> LoopingClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "Dance"
        };

        [MenuItem("Ganvest Company/Update Animator for 0.3.0")]
        public static void UpdateController()
        {
            string modelPath = FindModelPath();
            if (string.IsNullOrEmpty(modelPath))
            {
                Debug.LogError("Could not find " + ModelFileName + ". Copy the v13 FBX into Assets/GanvestCompany/Models first.");
                return;
            }

            ConfigureFbxClipLooping(modelPath);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);

            if (!File.Exists(PrefabPath))
            {
                Debug.LogError("Could not find Ganvest prefab: " + PrefabPath);
                return;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Animator animator = prefabRoot.GetComponentInChildren<Animator>(true);
                if (animator == null)
                {
                    Debug.LogError("GanvestEnemyObj has no child Animator component.");
                    return;
                }

                AnimatorController controller = animator.runtimeAnimatorController as AnimatorController;
                if (controller == null)
                    controller = FindController();

                if (controller == null)
                {
                    Debug.LogError("Could not find AnimatorController GanvestAnimator. Assign/create it first.");
                    return;
                }

                animator.runtimeAnimatorController = controller;
                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState idle = FindState(machine, "Idle");
                if (idle == null)
                {
                    Debug.LogError("GanvestAnimator must contain an Idle state before the 0.3.0 update.");
                    return;
                }

                Dictionary<string, AnimationClip> clips = LoadNamedClips(modelPath);

                // Rebind existing states as well, so the revised Walk/Run/Dance/Death
                // clips replace the old takes even when Unity reimport changes subasset IDs.
                string[] existingStates = { "Idle", "Walk", "Run", "Dance", "Attack", "Death" };
                foreach (string stateName in existingStates)
                {
                    AnimatorState existingState = FindState(machine, stateName);
                    if (existingState != null && clips.TryGetValue(stateName, out AnimationClip existingClip) && existingClip != null)
                        existingState.motion = existingClip;
                }

                foreach (string actionName in OneShotActions)
                {
                    if (!clips.TryGetValue(actionName, out AnimationClip clip) || clip == null)
                    {
                        Debug.LogError("Animation clip '" + actionName + "' is missing in " + modelPath + ". Run the v13 Blender script and reimport the FBX.");
                        continue;
                    }

                    EnsureTrigger(controller, actionName);
                    AnimatorState actionState = FindState(machine, actionName);
                    if (actionState == null)
                        actionState = machine.AddState(actionName, new Vector3(420f, 40f + Array.IndexOf(OneShotActions, actionName) * 90f, 0f));

                    actionState.motion = clip;
                    EnsureAnyStateTrigger(machine, actionState, actionName);
                    EnsureReturnToIdle(actionState, idle);
                }

                EditorUtility.SetDirty(controller);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("GanvestAnimator updated: Observe, Summon, Talk and Stun are wired. Existing Behaviour States are unchanged.");
                EditorUtility.DisplayDialog("Ganvest Company", "Animator updated for 0.3.0. Now run Build Windows AssetBundle.", "OK");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static string FindModelPath()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model " + Path.GetFileNameWithoutExtension(ModelFileName));
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileName(path), ModelFileName, StringComparison.OrdinalIgnoreCase))
                    return path;
            }
            return null;
        }

        private static void ConfigureFbxClipLooping(string modelPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
                return;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            bool changed = false;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                string clipName = NormalizeClipName(clip.name);
                if (LoopingClips.Contains(clipName) && !clip.loopTime)
                {
                    clip.loopTime = true;
                    changed = true;
                }
                else if (!LoopingClips.Contains(clipName) && clip.loopTime)
                {
                    clip.loopTime = false;
                    changed = true;
                }
            }

            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static Dictionary<string, AnimationClip> LoadNamedClips(string modelPath)
        {
            var result = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    continue;

                string normalized = NormalizeClipName(clip.name);
                if (!result.ContainsKey(normalized))
                    result.Add(normalized, clip);
            }
            return result;
        }

        private static string NormalizeClipName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return string.Empty;
            int separator = name.LastIndexOf('|');
            return separator >= 0 ? name.Substring(separator + 1) : name;
        }

        private static AnimatorController FindController()
        {
            string[] guids = AssetDatabase.FindAssets("GanvestAnimator t:AnimatorController");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller != null)
                    return controller;
            }
            return null;
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (ChildAnimatorState child in machine.states)
            {
                if (string.Equals(child.state.name, name, StringComparison.OrdinalIgnoreCase))
                    return child.state;
            }
            return null;
        }

        private static void EnsureTrigger(AnimatorController controller, string name)
        {
            AnimatorControllerParameter existing = controller.parameters.FirstOrDefault(parameter => parameter.name == name);
            if (existing != null)
            {
                if (existing.type != AnimatorControllerParameterType.Trigger)
                    Debug.LogError("Animator parameter '" + name + "' exists but is not a Trigger. Change its type manually, then rerun this tool.");
                return;
            }

            controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        }

        private static void EnsureAnyStateTrigger(AnimatorStateMachine machine, AnimatorState state, string triggerName)
        {
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                if (transition.destinationState == state && transition.conditions.Any(condition => condition.parameter == triggerName))
                    return;
            }

            AnimatorStateTransition created = machine.AddAnyStateTransition(state);
            created.hasExitTime = false;
            created.hasFixedDuration = true;
            created.duration = 0.08f;
            created.canTransitionToSelf = false;
            created.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
        }

        private static void EnsureReturnToIdle(AnimatorState state, AnimatorState idle)
        {
            foreach (AnimatorStateTransition transition in state.transitions)
            {
                if (transition.destinationState == idle && transition.hasExitTime)
                    return;
            }

            AnimatorStateTransition created = state.AddTransition(idle);
            created.hasExitTime = true;
            created.exitTime = 0.96f;
            created.hasFixedDuration = true;
            created.duration = 0.08f;
        }
    }
}
#endif
