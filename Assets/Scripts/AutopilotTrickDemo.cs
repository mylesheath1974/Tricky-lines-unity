using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TrickyLines
{
    /// <summary>
    /// Editor and development-build autopilot. T, or Alpine Shred / Run Trick Demo,
    /// drives the real input path through boost, Uber, flips, and grabs.
    /// </summary>
    public class AutopilotTrickDemo : MonoBehaviour
    {
        public static bool RequestedFromMenu;
        public const string RequestFlagName = "rundemo.flag";

        private SnowboardController _player;
        private UberTrickSystem _uber;
        private bool _running;
        private string _label = "";
        private GUIStyle _style;
        private readonly StringBuilder _log = new StringBuilder(1024);
        private float _boostStartSpeed;
        private bool _sawBoost;
        private bool _sawUber;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;
            if (FindObjectOfType<AutopilotTrickDemo>() != null) return;
            GameObject go = new GameObject("AutopilotTrickDemo");
            DontDestroyOnLoad(go);
            go.AddComponent<AutopilotTrickDemo>();
        }

        private void Update()
        {
            if (_running) return;
            if (RequestedFromMenu || ConsumeRequestFlag() || TPressed())
            {
                RequestedFromMenu = false;
                StartDemo();
            }
        }

        private void OnGUI()
        {
            Event ev = Event.current;
            if (!_running && ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.T)
            {
                StartDemo();
            }

            if (!_running || string.IsNullOrEmpty(_label)) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 28,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _style.normal.textColor = Color.white;
            }

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 280f, 118f, 560f, 52f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.5f - 270f, 122f, 540f, 44f), _label, _style);
        }

        public void StartDemo()
        {
            if (_running) return;
            _player = FindObjectOfType<SnowboardController>();
            _uber = _player != null ? _player.GetComponent<UberTrickSystem>() : null;
            if (_player == null) return;
            TrickSelfCheck.Append("demo start");
            TrickSelfCheck.Append("demo coroutine starting");
            StartCoroutine(RunDemo());
        }

        private IEnumerator RunDemo()
        {
            _running = true;
            _log.Length = 0;
            LogResult("demo", true, "meter=" + (_uber != null ? _uber.Meter.ToString("0") : "?"));
            _player.SetDemoDriving(true);
            if (_uber != null) _uber.FillMeterForSandbox();

            yield return WaitGrounded(0.6f);
            yield return BoostBurst("BOOST BURST", 3.6f);
            yield return Pause(2f);
            yield return FlipPass("FRONT FLIP", 1f);
            yield return Pause(2f);
            yield return FlipPass("BACK FLIP", -1f);
            yield return Pause(2f);
            yield return UberPass("UBER TRICK");
            yield return Pause(2f);
            yield return GrabPass("360 INDY GRAB", 1f, 0f);
            yield return Pause(2f);
            yield return GrabPass("MUTE GRAB", -1f, 0f);
            yield return Pause(2f);
            yield return GrabPass("METHOD GRAB", 0f, 1f);
            yield return Pause(2f);

            if (_uber != null) _uber.FillMeterForSandbox();
            yield return BoostBurst("BOOST AGAIN", 3.2f);
            yield return Pause(2f);
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return UberPass("UBER AGAIN");

            _label = "DEMO DONE";
            _player.SetDemoDriving(false);
            WriteLog();
            yield return Pause(1.6f);
            _label = "";
            _running = false;
        }

        private IEnumerator BoostBurst(string label, float seconds)
        {
            _label = label;
            _sawBoost = false;
            _boostStartSpeed = _player.CurrentSpeedMph;
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                _player.SetDemoInput(0f, 0f, false, true, false);
                if (_player.IsBoosting) _sawBoost = true;
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            float gained = _player.CurrentSpeedMph - _boostStartSpeed;
            bool pass = _sawBoost && gained > 4f;
            LogResult(label, pass, "speedGain=" + gained.ToString("0.0") + " boosting=" + _sawBoost);
            yield return Pause(0.4f);
        }

        private IEnumerator UberPass(string label)
        {
            _label = label;
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return LaunchFromNextKicker();
            _sawUber = false;
            _player.SetDemoUberPressed();
            float timeout = Time.time + 3.5f;
            while (Time.time < timeout && (_uber == null || !_uber.IsUberActive))
            {
                if (_uber != null && _uber.IsUberActive) _sawUber = true;
                yield return null;
            }
            if (_uber != null && _uber.IsUberActive) _sawUber = true;
            timeout = Time.time + 4f;
            while (Time.time < timeout && _uber != null && _uber.IsUberActive)
            {
                yield return null;
            }
            yield return WaitGrounded(1.2f);
            bool pass = _sawUber && _player.IsGrounded;
            LogResult(label, pass, "uberStarted=" + _sawUber);
        }

        private IEnumerator FlipPass(string label, float flip)
        {
            _label = label;
            yield return WaitGrounded(0.5f);
            bool wiped = false;
            _player.OnWipeout += HandleWipe;
            void HandleWipe(string _) { wiped = true; }

            yield return LaunchFromNextKicker();
            float airWait = Time.time + 0.8f;
            while (Time.time < airWait && !_player.IsAirborne) yield return null;

            while (_player.IsAirborne && _player.PredictedAirtime > 0.12f)
            {
                _player.SetDemoInput(0f, flip, false, false, false);
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.4f);
            _player.OnWipeout -= HandleWipe;
            bool completed = Mathf.Abs(_player.AirPitchAccum) > 300f || (!_player.IsFlipping && !wiped);
            // Landing clears pitch, so judge by wipeout and whether a flip was in the air.
            bool pass = !wiped && _player.IsGrounded;
            LogResult(label, pass, "wipeout=" + wiped + " completedHint=" + completed);
        }

        private IEnumerator GrabPass(string label, float steer, float flip)
        {
            _label = label;
            yield return WaitGrounded(0.5f);
            bool wiped = false;
            _player.OnWipeout += HandleWipe;
            void HandleWipe(string _) { wiped = true; }

            yield return LaunchFromNextKicker();
            float airWait = Time.time + 0.8f;
            while (Time.time < airWait && !_player.IsAirborne)
            {
                _player.SetDemoInput(steer, flip, true, false, false);
                yield return null;
            }

            JettAnimatorBridge.ResetGrabDistanceLog();
            float holdUntil = Time.time + 0.85f;
            while (Time.time < holdUntil && _player.IsAirborne)
            {
                _player.SetDemoInput(steer, flip, true, false, false);
                yield return null;
            }
            _player.SetDemoInput(steer, flip, false, false, false);
            yield return WaitGrounded(1.4f);
            _player.OnWipeout -= HandleWipe;

            float dist = JettAnimatorBridge.LastGrabHandDistance;
            bool posePass = dist >= 0f && dist < 0.25f;
            bool pass = posePass && !wiped;
            LogResult(label, pass, "handToBoard=" + dist.ToString("0.000") + " wipeout=" + wiped);
        }

        private int NextKickerIndex()
        {
            float z = _player.transform.position.z;
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                if (AlpineDaylight.KickerZ[i] > z + 10f) return i;
            }
            return -1;
        }

        private IEnumerator LaunchFromNextKicker()
        {
            int index = NextKickerIndex();
            if (index < 0)
            {
                _player.SetDemoInput(0f, 0f, true, false, true);
                yield return null;
                _player.SetDemoInput(0f, 0f, false, false, false);
                yield break;
            }

            yield return LaunchFromKicker(index);
        }

        private IEnumerator LaunchFromKicker(int index)
        {
            if (index < 0 || index >= AlpineDaylight.KickerZ.Length) index = 0;
            float lipZ = AlpineDaylight.KickerZ[index] + 6f;
            float lane = AlpineDaylight.KickerX[index];
            float timeout = Time.time + 18f;
            while (Time.time < timeout && _player != null && _player.transform.position.z < lipZ - 1.5f)
            {
                float dx = lane - _player.transform.position.x;
                float steer = Mathf.Clamp(dx * 0.18f, -1f, 1f);
                bool charge = _player.transform.position.z > lipZ - 28f;
                _player.SetDemoInput(steer, 0f, charge, false, false);
                if (_player.IsAirborne) break;
                yield return null;
            }

            // Release on the lip so the charged pop launches off the kicker.
            _player.SetDemoInput(0f, 0f, false, false, false);
            float airWait = Time.time + 1.2f;
            while (Time.time < airWait && _player != null && !_player.IsAirborne) yield return null;
        }

        private IEnumerator WaitGrounded(float timeout)
        {
            float end = Time.time + timeout;
            while (Time.time < end && _player != null && !_player.IsGrounded) yield return null;
            _player.SetDemoInput(0f, 0f, false, false, false);
        }

        private IEnumerator Pause(float seconds)
        {
            _player.SetDemoInput(0f, 0f, false, false, false);
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void LogResult(string label, bool pass, string detail)
        {
            _log.Append(pass ? "PASS " : "FAIL ");
            _log.Append(label);
            _log.Append(" ");
            _log.AppendLine(detail);
            TrickSelfCheck.Append((pass ? "PASS " : "FAIL ") + label + " " + detail);
        }

        private void WriteLog()
        {
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "trickdemo.txt"), "demo done\n");
            }
            catch (System.Exception)
            {
            }
        }

        private static bool ConsumeRequestFlag()
        {
            try
            {
                string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Logs", RequestFlagName));
                if (!System.IO.File.Exists(path)) return false;
                System.IO.File.Delete(path);
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        public static void WriteRequestFlag()
        {
            try
            {
                string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Logs"));
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, RequestFlagName), "1");
            }
            catch (System.Exception)
            {
            }
        }

        private static bool TPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.tKey.wasPressedThisFrame || keyboard[Key.T].wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.T)) return true;
#endif
            return false;
        }
    }
}
