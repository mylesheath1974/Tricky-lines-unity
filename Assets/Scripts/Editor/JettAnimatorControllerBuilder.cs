#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TrickyLines.Editor
{
    /// <summary>
    /// Builds Assets/Characters/Jett/JettAnimator.controller from Jett v2's embedded clips.
    /// States are named after the clips so JettAnimatorBridge can CrossFade by name.
    /// </summary>
    public static class JettAnimatorControllerBuilder
    {
        public const string ControllerPath = "Assets/Characters/Jett/JettAnimator.controller";

        private static readonly string[] RequiredStates =
        {
            JettAnimatorBridge.IdleLounge,
            JettAnimatorBridge.CarveFlow,
            JettAnimatorBridge.JumpIndyGrab,
            JettAnimatorBridge.UberSuperman,
            JettAnimatorBridge.RailGrindBalance,
            JettAnimatorBridge.ShoveCheck
        };

        [InitializeOnLoadMethod]
        private static void UseCarveFlowOutsidePlayMode()
        {
            EditorApplication.delayCall += EnsureEditModeDefault;
        }

        private static void EnsureEditModeDefault()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) return;
            if (controller.layers == null || controller.layers.Length == 0) return;

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState carve = FindState(sm, JettAnimatorBridge.CarveFlow);
            if (carve == null || sm.defaultState == carve) return;

            // The Mac scene references this controller asset. Keep the same asset
            // and open it on Carve_Flow so the edit-mode Game view is the ride pose.
            sm.defaultState = carve;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tricky Lines] JettAnimator.controller default state set to Carve_Flow.");
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
        {
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].state != null && states[i].state.name == stateName) return states[i].state;
            }
            return null;
        }

        public static AnimatorController EnsureController()
        {
            string fbxPath = JettUrpAssetSetup.ResolveJettFbxPath();
            Dictionary<string, AnimationClip> clips = LoadClips(fbxPath);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            if (controller.layers == null || controller.layers.Length == 0)
            {
                controller.AddLayer("Base Layer");
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            ClearStates(sm);

            AnimatorState defaultState = null;
            foreach (string stateName in RequiredStates)
            {
                AnimationClip clip = FindClip(clips, stateName);
                AnimatorState state = sm.AddState(stateName);
                state.motion = clip;
                state.writeDefaultValues = true;
                if (clip == null)
                {
                    Debug.LogWarning($"[Tricky Lines] Missing Jett clip '{stateName}' on {fbxPath}. State kept as a safe empty fallback.");
                }

                if (stateName == JettAnimatorBridge.CarveFlow || defaultState == null)
                {
                    defaultState = state;
                }
            }

            if (defaultState != null)
            {
                sm.defaultState = defaultState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tricky Lines] JettAnimator.controller updated with v2 clips.");
            return controller;
        }

        private static Dictionary<string, AnimationClip> LoadClips(string fbxPath)
        {
            var map = new Dictionary<string, AnimationClip>();
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets == null) return map;

            foreach (Object asset in assets)
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip == null) continue;
                if (clip.name.StartsWith("__preview__")) continue;
                map[clip.name] = clip;
            }
            return map;
        }

        private static AnimationClip FindClip(Dictionary<string, AnimationClip> clips, string stateName)
        {
            if (clips.TryGetValue(stateName, out AnimationClip exact)) return exact;

            foreach (var pair in clips)
            {
                if (pair.Key.EndsWith(stateName) || pair.Key.IndexOf(stateName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Prefer the character clip over the *_Board companion.
                    if (pair.Key.IndexOf("_Board", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    return pair.Value;
                }
            }
            return null;
        }

        private static void ClearStates(AnimatorStateMachine sm)
        {
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                sm.RemoveState(states[i].state);
            }
        }
    }
}
#endif
