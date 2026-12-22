using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Play Mode helper: F9 saves a PNG of the Game view to
    /// ~/.cache/tricky-play-frame.png (the user profile .cache folder).
    /// A hidden runner installs itself so the shortcut works even before the scene is rebuilt.
    /// </summary>
    public class PlayModeFrameCapture : MonoBehaviour
    {
        private bool _capturing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRunner()
        {
            if (FindObjectOfType<PlayModeFrameCapture>() != null) return;

            GameObject go = new GameObject("PlayModeFrameCapture");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<PlayModeFrameCapture>();
        }

        public static void RequestCapture()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Tricky Lines] Enter Play Mode, then press F9 or use Tricky Lines → Capture Play Mode Frame.");
                return;
            }

            PlayModeFrameCapture host = FindObjectOfType<PlayModeFrameCapture>();
            if (host == null)
            {
                GameObject go = new GameObject("PlayModeFrameCapture");
                DontDestroyOnLoad(go);
                host = go.AddComponent<PlayModeFrameCapture>();
            }

            host.BeginCapture();
        }

        public void BeginCapture()
        {
            if (!Application.isPlaying || _capturing) return;
            StartCoroutine(CaptureRoutine());
        }

        private void Update()
        {
            if (F9Pressed()) BeginCapture();
        }

        private static bool F9Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.f9Key.wasPressedThisFrame)
            {
                return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F9)) return true;
#endif
            return false;
        }

        private IEnumerator CaptureRoutine()
        {
            _capturing = true;
            yield return new WaitForEndOfFrame();

            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".cache/tricky-play-frame.png");

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null)
                {
                    Debug.LogWarning("[Tricky Lines] Could not capture the Game view.");
                    yield break;
                }

                byte[] png = tex.EncodeToPNG();
                Destroy(tex);
                File.WriteAllBytes(path, png);
                Debug.Log("[Tricky Lines] Saved play mode frame to " + path);
            }
            finally
            {
                _capturing = false;
            }
        }
    }
}
