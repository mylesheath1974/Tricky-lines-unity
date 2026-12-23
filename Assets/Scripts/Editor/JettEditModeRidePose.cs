#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace TrickyLines.Editor
{
    /// <summary>
    /// The edit-mode Game view does not keep a runtime Animator.Play pose.
    /// Sample Carve_Flow onto every rider while the editor is stopped, then
    /// turn each rider visual as one piece, the same pose used in Play Mode.
    /// </summary>
    [InitializeOnLoad]
    public static class JettEditModeRidePose
    {
        static JettEditModeRidePose()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                return;
            }

            AnimationClip ride = FindRideClip();
            if (ride == null) return;

            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();

            JettAnimatorBridge[] bridges = Object.FindObjectsOfType<JettAnimatorBridge>();
            for (int i = 0; i < bridges.Length; i++)
            {
                JettAnimatorBridge bridge = bridges[i];
                if (bridge == null) continue;
                bridge.BindIfNeeded();
                Animator animator = bridge.animator;
                if (animator == null) continue;

                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, ride, 0f);
                AnimationMode.EndSampling();

                Transform rider = bridge.controller != null
                    ? bridge.controller.transform
                    : (bridge.rival != null ? bridge.rival.transform : bridge.transform.parent);
                Vector3 travel = rider != null ? rider.forward : Vector3.forward;
                JettAnimatorBridge.ApplySnowboardStance(animator, animator.transform, travel);
            }
        }

        private static AnimationClip FindRideClip()
        {
            string fbxPath = JettUrpAssetSetup.ResolveJettFbxPath();
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets == null) return null;

            AnimationClip boardClip = null;
            for (int i = 0; i < assets.Length; i++)
            {
                AnimationClip clip = assets[i] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__")) continue;
                if (clip.name == JettAnimatorBridge.CarveFlow) return clip;
                if (boardClip == null && clip.name.IndexOf(JettAnimatorBridge.CarveFlow, System.StringComparison.OrdinalIgnoreCase) >= 0
                    && clip.name.IndexOf("_Board", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    boardClip = clip;
                }
            }
            return boardClip;
        }
    }
}
#endif
