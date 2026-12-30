#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    /// <summary>
    /// The edit-mode Game view uses the same upright ride stance as Play Mode.
    /// Carve_Flow is not sampled, because that clip hunches the spine.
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
            if (EditorApplication.timeSinceStartup < _nextPoseTick) return;
            _nextPoseTick = EditorApplication.timeSinceStartup + 0.1;

            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                return;
            }

            SnowboardController player = Object.FindObjectOfType<SnowboardController>();
            PoseRoot(player != null ? player.transform : null);

            PackRivalAI[] rivals = Object.FindObjectsOfType<PackRivalAI>();
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] == null) continue;
                PoseRoot(rivals[i].transform);
            }

            JettAnimatorBridge.ShareJettMeshWithRivals();

            if (!JettAnimatorBridge.VerboseDiagnostics) return;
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
        private static double _nextPoseTick;

        private static void PoseRoot(Transform riderRoot)
        {
            if (riderRoot == null) return;

            Animator[] animators = riderRoot.GetComponentsInChildren<Animator>(true);
            Animator posed = null;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                if (animator == null) continue;
                if (posed == null || animator.isHuman) posed = animator;
            }

            if (posed == null) return;
            JettAnimatorBridge.RebindSkinsToPosedHips(riderRoot, posed);
            JettAnimatorBridge.ApplySnowboardStance(posed, posed.transform, riderRoot.forward);
            JettAnimatorBridge.DriveDrawnSkinsFromAnimator(riderRoot, posed);
        }
    }
}
#endif
