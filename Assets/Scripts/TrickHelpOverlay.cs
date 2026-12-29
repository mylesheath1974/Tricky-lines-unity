using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TrickyLines
{
    /// <summary>
    /// H toggles the sandbox control list for carve, jump, tricks, boost, and Uber.
    /// </summary>
    public class TrickHelpOverlay : MonoBehaviour
    {
        public static bool DemoRunning;
        private bool _visible = true;
        private float _hideAt;
        private GUIStyle _style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<TrickHelpOverlay>() != null) return;
            GameObject go = new GameObject("TrickHelpOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<TrickHelpOverlay>();
        }

        private void Start()
        {
            _hideAt = Time.unscaledTime + 4f;
        }

        private void Update()
        {
            if (HPressed()) _visible = !_visible;
            if (_visible && !DemoRunning && Time.unscaledTime >= _hideAt) _visible = false;
        }

        private void OnGUI()
        {
            if (!_visible || DemoRunning) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft
                };
                _style.normal.textColor = Color.white;
            }

            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            GUI.DrawTexture(new Rect(12f, 100f, 620f, 340f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(24f, 108f, 600f, 324f),
                "CONTROLS  (H hides)\n" +
                "A/D or arrows: carve on snow, spin in the air\n" +
                "W/S or up/down: front flip / back flip in the air\n" +
                "Hold Space on snow, release to ollie. Hold in air to grab\n" +
                "Hold Space before a kicker, release on the lip for a bigger pop\n" +
                "Space + Left/Right/Up/Down: Mute / Melon / Method / Stalefish\n" +
                "Space with no direction: Indy. Tap Space again: Nose grab\n" +
                "Shift or BOOST: sandbox starts with a full meter\n" +
                "E or UBER: Uber window opens at the start of a sandbox run\n" +
                "U or FILL: sandbox only, fills the meter and opens Uber\n" +
                "T: sandbox trick demo\n" +
                "Q: shove. F1: perf overlay",
                _style);
        }

        private static bool HPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.H)) return true;
#endif
            return false;
        }
    }
}
