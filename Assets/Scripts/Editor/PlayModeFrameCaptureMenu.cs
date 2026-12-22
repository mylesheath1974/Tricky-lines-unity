#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace TrickyLines.Editor
{
    public static class PlayModeFrameCaptureMenu
    {
        [MenuItem("Tricky Lines/Capture Play Mode Frame")]
        public static void CapturePlayModeFrame()
        {
            PlayModeFrameCapture.RequestCapture();
        }
    }
}
#endif
