#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace AlpineShred.Editor
{
    public static class PlayModeFrameCaptureMenu
    {
        [MenuItem("Alpine Shred/Capture Play Mode Frame")]
        public static void CapturePlayModeFrame()
        {
            PlayModeFrameCapture.RequestCapture();
        }
    }
}
#endif
