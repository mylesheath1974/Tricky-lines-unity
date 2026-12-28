using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Final LateUpdate write for air grabs and flip tucks. Runs after stance,
    /// rival pose, and animator holds so the grab is what the chase camera sees.
    /// </summary>
    [DefaultExecutionOrder(320)]
    public class PlayerTrickPosePass : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<PlayerTrickPosePass>() != null) return;
            GameObject go = new GameObject("PlayerTrickPosePass");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerTrickPosePass>();
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.GrabPosePass);
            JettAnimatorBridge.ApplyFinalPlayerTrickPose();
            FrameTimingProbe.End(FrameTimingProbe.GrabPosePass);
        }
    }
}
