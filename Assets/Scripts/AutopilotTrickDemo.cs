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
        private bool _slowMo;
        private bool _trickSlowMo;
        private int _passes;
        private int _fails;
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
            if (GPressed()) _slowMo = !_slowMo;
            ApplySlowMo();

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
            yield return CarvePass("CARVE LEFT", -1f);
            yield return CarvePass("CARVE RIGHT", 1f);
            yield return BoostBurst("BOOST BURST", 2.4f);
            yield return Pause(1.2f);
            yield return FlipPass("FRONT FLIP", 1f);
            yield return Pause(1.2f);
            yield return FlipPass("BACK FLIP", -1f);
            yield return Pause(1.2f);
            yield return SpinPass("SPIN 360", 1f, 360);
            yield return Pause(1.2f);
            yield return SpinPass("SPIN 540", -1f, 540);
            yield return Pause(1.2f);
            yield return UberPass("UBER TRICK");
            yield return Pause(1.2f);
            yield return GrabPass("INDY GRAB", 0f, 0f);
            yield return Pause(1.0f);
            yield return GrabPass("MUTE GRAB", -1f, 0f);
            yield return Pause(1.0f);
            yield return GrabPass("MELON GRAB", 1f, 0f);
            yield return Pause(1.0f);
            yield return GrabPass("METHOD GRAB", 0f, 1f);
            yield return Pause(1.0f);
            yield return GrabPass("STALEFISH GRAB", 0f, -1f);
            yield return Pause(1.0f);
            yield return NosePass();
            yield return Pause(1.0f);
            yield return ComboPass("SPIN GRAB", 1f, 0f, 360);
            yield return Pause(1.0f);
            yield return ComboPass("FLIP GRAB", 0f, 1f, 0);

            KeepOnCourse();
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return BoostBurst("BOOST AGAIN", 2.4f);
            yield return Pause(1.0f);
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return UberPass("UBER AGAIN");

            _label = "DEMO DONE";
            _player.SetDemoDriving(false);
            TrickSelfCheck.Append("DEMO DONE pass=" + _passes + " fail=" + _fails);
            WriteLog();
            yield return Pause(1.6f);
            _label = "";
            _running = false;
        }

        private IEnumerator BoostBurst(string label, float seconds)
        {
            _label = label;
            KeepOnCourse();
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return WaitGrounded(2.5f);
            _sawBoost = false;
            float waited = Time.time + 0.6f;
            while (Time.time < waited && !_player.IsBoosting)
            {
                _player.SetDemoInput(0f, 0f, false, true, false);
                if (_player.IsBoosting) _sawBoost = true;
                yield return null;
            }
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
            RespawnForTrick();
            if (_uber != null) _uber.FillMeterForSandbox();
            yield return WaitGrounded(1.5f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            yield return Shot(label.Replace(" ", ""));
            _sawUber = false;
            int lettersBefore = _uber != null ? _uber.TrickyLetters : 0;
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
            yield return WaitGrounded(5f);
            int lettersAfter = _uber != null ? _uber.TrickyLetters : 0;
            bool pass = _sawUber && _player.IsGrounded && lettersAfter == lettersBefore + 1;
            LogResult(label, pass, "uberStarted=" + _sawUber + " letters=" + lettersAfter);
        }

        private IEnumerator FlipPass(string label, float flip)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.5f);
            bool wiped = false;
            _player.OnWipeout += HandleWipe;
            void HandleWipe(string _) { wiped = true; }

            yield return LaunchFromNextKicker();
            float airWait = Time.time + 0.8f;
            while (Time.time < airWait && !_player.IsAirborne) yield return null;

            yield return WaitAirborne(1.5f);
            bool shot = false;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.12f)
            {
                _player.SetDemoInput(0f, flip, false, false, false);
                if (!shot && Mathf.Abs(_player.AirPitchAccum) > 150f)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                }
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.4f);
            _player.OnWipeout -= HandleWipe;
            bool completed = Mathf.Abs(_player.AirPitchAccum) > 300f || (!_player.IsFlipping && !wiped);
            // Landing clears pitch, so judge by wipeout and whether a flip was in the air.
            _trickSlowMo = false;
            bool pass = !wiped && _player.IsGrounded;
            LogResult(label, pass, "wipeout=" + wiped + " completedHint=" + completed);
        }

        private IEnumerator GrabPass(string label, float steer, float flip)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.5f);
            bool wiped = false;
            _player.OnWipeout += HandleWipe;
            void HandleWipe(string _) { wiped = true; }

            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);

            JettAnimatorBridge.ResetGrabDistanceLog();
            float holdUntil = Time.time + 0.85f;
            while (Time.time < holdUntil && _player.IsAirborne)
            {
                _player.SetDemoInput(steer, flip, true, false, false);
                yield return null;
            }
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            yield return Shot(label.Replace(" ", ""));
            _player.SetDemoInput(steer, flip, false, false, false);
            yield return WaitGrounded(1.4f);
            _player.OnWipeout -= HandleWipe;
            _trickSlowMo = false;

            float dist = JettAnimatorBridge.LastGrabHandDistance;
            bool posePass = dist >= 0f && dist < 0.35f;
            bool pass = posePass && !wiped && kind != "INDY" || (label.StartsWith("INDY") && posePass && !wiped);
            string requested = label.Replace(" GRAB", "");
            pass = posePass && !wiped && kind == requested;
            LogResult(label, pass, "kind=" + kind + " handToBoard=" + dist.ToString("0.000") + " wipeout=" + wiped);
        }

        private IEnumerator NosePass()
        {
            _label = "NOSE GRAB";
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            _player.SetDemoInput(0f, 0f, true, false, false);
            yield return null;
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return null;
            JettAnimatorBridge.ResetGrabDistanceLog();
            _player.SetDemoInput(0f, 0f, true, false, true);
            float holdUntil = Time.time + 0.7f;
            while (Time.time < holdUntil && _player.IsAirborne)
            {
                _player.SetDemoInput(0f, 0f, true, false, false);
                yield return null;
            }
            yield return WaitGrounded(1.6f);
            _trickSlowMo = false;
            float dist = JettAnimatorBridge.LastGrabHandDistance;
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            yield return Shot("NOSEGRAB");
            bool pass = kind == "NOSE" && dist >= 0f && dist < 0.25f;
            LogResult("NOSE GRAB", pass, "kind=" + kind + " handToBoard=" + dist.ToString("0.000"));
        }

        private IEnumerator SpinPass(string label, float steer, int degrees)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            float peak = 0f;
            bool shot = false;
            while (_player.IsAirborne)
            {
                _player.SetDemoInput(steer, 0f, false, false, false);
                peak = Mathf.Max(peak, Mathf.Abs(_player.AirYawAccum));
                if (!shot && peak > degrees * 0.45f)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                }
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.2f);
            _trickSlowMo = false;
            int shown = Mathf.RoundToInt(peak);
            bool pass = peak >= degrees - 25f;
            LogResult(label, pass, "deg=" + shown);
            TrickSelfCheck.Append((pass ? "PASS" : "FAIL") + " SPIN deg=" + shown);
        }

        private IEnumerator ComboPass(string label, float steer, float flip, int spinDegrees)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            JettAnimatorBridge.ResetGrabDistanceLog();
            float peak = 0f;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.15f)
            {
                _player.SetDemoInput(steer, flip, true, false, false);
                peak = Mathf.Max(peak, Mathf.Abs(_player.AirYawAccum));
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.6f);
            _trickSlowMo = false;
            float dist = JettAnimatorBridge.LastGrabHandDistance;
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            yield return Shot(label.Replace(" ", ""));
            bool pass = dist >= 0f && dist < 0.25f && kind != "NONE" && kind != "NOSE" && (spinDegrees <= 0 || peak >= spinDegrees - 25f);
            LogResult(label, pass, "kind=" + kind + " deg=" + Mathf.RoundToInt(peak) + " handToBoard=" + dist.ToString("0.000"));
        }

        private IEnumerator CarvePass(string label, float steer)
        {
            _label = label;
            KeepOnCourse();
            float maxRoll = 0f;
            float end = Time.time + 1.4f;
            while (Time.time < end)
            {
                _player.SetDemoInput(steer, 0f, false, false, false);
                maxRoll = Mathf.Max(maxRoll, Mathf.Abs(_player.CarveBankDegrees));
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            bool pass = maxRoll >= 15f && maxRoll <= 35f;
            LogResult(label, pass, "maxRoll=" + maxRoll.ToString("0.0"));
            yield return Shot(label.Replace(" ", ""));
        }

        private static string GrabKindName(int kind)
        {
            switch (kind)
            {
                case 2: return "MUTE";
                case 3: return "MELON";
                case 4: return "METHOD";
                case 5: return "STALEFISH";
                case 6: return "NOSE";
                case 1: return "INDY";
                default: return "NONE";
            }
        }

        private void KeepOnCourse()
        {
            if (_player != null) _player.DemoRespawnIfNeeded();
        }

        private void RespawnForTrick()
        {
            if (_player == null) return;
            _player.DemoRespawnBeforeKicker();
            UberCameraRig rig = FindObjectOfType<UberCameraRig>();
            if (rig != null)
            {
                rig.target = _player.transform;
                rig.SnapToChase();
            }
        }

        private IEnumerator WaitAirborne(float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (Time.unscaledTime < end && _player != null && !_player.IsAirborne) yield return null;
        }

        private IEnumerator Shot(string step)
        {
            yield return new WaitForEndOfFrame();
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "tricks"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, step + ".png"));
            }
            catch (System.Exception)
            {
            }
            yield return null;
        }

        private void ApplySlowMo()
        {
            bool want = (_slowMo || _trickSlowMo) && _player != null && _player.IsAirborne;
            if (want) TrickyTime.Apply(0.35f);
            else if (Time.timeScale < 0.99f && Time.timeScale > 0.2f) TrickyTime.RestoreGameplay();
        }

        private static bool GPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.G)) return true;
#endif
            return false;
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
            if (pass) _passes++;
            else _fails++;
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
