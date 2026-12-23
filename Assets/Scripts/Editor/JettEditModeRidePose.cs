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

            SnowboardController player = Object.FindObjectOfType<SnowboardController>();
            PoseRoot(player != null ? player.transform : null, ride);

            PackRivalAI[] rivals = Object.FindObjectsOfType<PackRivalAI>();
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] == null) continue;
                PoseRoot(rivals[i].transform, ride);
            }

            JettAnimatorBridge.ShareJettMeshWithRivals();

            if (EditorApplication.timeSinceStartup < _nextSkinLog) return;
            _nextSkinLog = EditorApplication.timeSinceStartup + 1.0;
            if (player != null)
            {
                JettAnimatorBridge.LogRiderFrame(player.transform, player.GetComponentInChildren<Animator>());
            }
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] == null) continue;
                JettAnimatorBridge.LogRiderFrame(rivals[i].transform, rivals[i].GetComponentInChildren<Animator>());
            }
        }

        private static double _nextSkinLog;

        private static void PoseRoot(Transform riderRoot, AnimationClip ride)
        {
            if (riderRoot == null || ride == null) return;

            Animator[] animators = riderRoot.GetComponentsInChildren<Animator>(true);
            Animator posed = null;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                if (animator == null) continue;
                if (posed == null || animator.isHuman) posed = animator;

                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, ride, 0f);
                AnimationMode.EndSampling();
            }

            if (posed == null) return;
            JettAnimatorBridge.RebindSkinsToPosedHips(riderRoot, posed);
            JettAnimatorBridge.ApplySnowboardStance(posed, posed.transform, riderRoot.forward);
            JettAnimatorBridge.DriveDrawnSkinsFromAnimator(riderRoot, posed);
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
