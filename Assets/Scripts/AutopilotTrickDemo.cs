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
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 280f, 168f, 560f, 52f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width * 0.5f - 270f, 172f, 540f, 44f), _label, _style);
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
            TrickHelpOverlay.DemoRunning = true;
            TrickyTime.RestoreGameplay();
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
            _trickSlowMo = false;
            TrickHelpOverlay.DemoRunning = false;
            TrickyTime.RestoreGameplay();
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
            RespawnForBoost();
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
            EndStepSlowMo();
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
            if (!_player.IsAirborne)
            {
                LogNoLaunch(label);
                EndStepSlowMo();
                yield break;
            }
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
            KeepCameraClose();
            yield return Shot(label.Replace(" ", ""));
            timeout = Time.time + 4f;
            while (Time.time < timeout && _uber != null && _uber.IsUberActive)
            {
                yield return null;
            }
            yield return WaitGrounded(5f);
            if (_uber != null && _uber.IsUberActive) _uber.ResetActiveUberForRespawn();
            yield return Shot(label.Replace(" ", "") + "_land");
            int lettersAfter = _uber != null ? _uber.TrickyLetters : 0;
            bool pass = _sawUber && _player.IsGrounded && lettersAfter == lettersBefore + 1;
            LogResult(label, pass, "uberStarted=" + _sawUber + " letters=" + lettersAfter);
            EndStepSlowMo();
        }

        private IEnumerator FlipPass(string label, float flip)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(1.2f);
            if (_player.IsAirborne || !_player.IsGrounded)
            {
                RespawnForTrick();
                yield return WaitGrounded(1.2f);
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return Pause(0.12f);
            bool wiped = false;
            _player.OnWipeout += HandleWipe;
            void HandleWipe(string _) { wiped = true; }

            yield return LaunchFromNextKicker();
            float airWait = Time.time + 0.8f;
            while (Time.time < airWait && !_player.IsAirborne) yield return null;

            yield return WaitAirborne(1.5f);
            if (!_player.IsAirborne)
            {
                _player.OnWipeout -= HandleWipe;
                LogNoLaunch(label);
                EndStepSlowMo();
                yield break;
            }
            bool shot = false;
            float peakPitch = 0f;
            float flipUntil = Time.time + 0.22f;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.12f)
            {
                bool holdFlip = Time.time < flipUntil;
                _player.SetDemoInput(0f, holdFlip ? flip : 0f, false, false, false);
                peakPitch = Mathf.Max(peakPitch, Mathf.Abs(_player.AirPitchAccum));
                if (!shot && peakPitch > 150f)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                }
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.4f);
            yield return Shot(label.Replace(" ", "") + "_land");
            _player.OnWipeout -= HandleWipe;
            _trickSlowMo = false;
            float landedPitch = Mathf.Max(peakPitch, _player.LastLandedPitchDegrees);
            bool pass = landedPitch >= 330f && _player.LastLandedUpright && !wiped && _player.IsGrounded;
            LogResult(label, pass, "wipeout=" + wiped + " pitch=" + landedPitch.ToString("0.0") + " upright=" + _player.LastLandedUpright);
            EndStepSlowMo();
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
            if (!_player.IsAirborne)
            {
                _player.OnWipeout -= HandleWipe;
                LogNoLaunch(label);
                EndStepSlowMo();
                yield break;
            }

            JettAnimatorBridge.ResetGrabDistanceLog();
            float holdUntil = Time.time + 0.85f;
            bool shot = false;
            float peakYaw = 0f;
            float peakPitch = 0f;
            string requested = label.Replace(" GRAB", "");
            while (Time.time < holdUntil && _player.IsAirborne && _player.PredictedAirtime > 0.22f)
            {
                _player.SetDemoInput(steer, flip, true, false, false);
                peakYaw = Mathf.Max(peakYaw, Mathf.Abs(_player.AirYawAccum));
                peakPitch = Mathf.Max(peakPitch, Mathf.Abs(_player.AirPitchAccum));
                if (!shot && _player.GrabPoseBlend > 0.85f && GrabKindName(_player.GrabKind) == requested)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                    yield return ShotSide(label.Replace(" ", "") + "_side");
                }
                yield return null;
            }
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            if (!shot) yield return Shot(label.Replace(" ", ""));
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGroundedUnscaled(8f);
            if (_player.IsGrounded) yield return Shot(label.Replace(" ", "") + "_land");
            _player.OnWipeout -= HandleWipe;
            _trickSlowMo = false;

            float dist = JettAnimatorBridge.PeakGrabHandDistance;
            bool bootsOk = BootsLocked();
            bool pass = dist >= 0f && dist < JettAnimatorBridge.GrabReachPassMeters && bootsOk
                && JettAnimatorBridge.PeakLeftBinding < 0.08f && JettAnimatorBridge.PeakRightBinding < 0.08f
                && !wiped && kind == requested && _player.IsGrounded
                && peakYaw < 45f && peakPitch < 45f;
            LogResult(label, pass, "kind=" + kind + " handToBoard=" + dist.ToString("0.000")
                + " leftBind=" + JettAnimatorBridge.PeakLeftBinding.ToString("0.000")
                + " rightBind=" + JettAnimatorBridge.PeakRightBinding.ToString("0.000")
                + " hip=" + JettAnimatorBridge.PeakHipAboveDeck.ToString("0.000")
                + " knee=" + JettAnimatorBridge.PeakKneeAboveDeck.ToString("0.000")
                + " stance=" + JettAnimatorBridge.PeakAnkleSpacing.ToString("0.000")
                + " through=" + JettAnimatorBridge.PeakBodyThroughBoard
                + " yaw=" + peakYaw.ToString("0.0") + " pitch=" + peakPitch.ToString("0.0")
                + " grounded=" + _player.IsGrounded + " wipeout=" + wiped);
            EndStepSlowMo();
        }

        private IEnumerator NosePass()
        {
            _label = "NOSE GRAB";
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            if (!_player.IsAirborne)
            {
                LogNoLaunch("NOSE GRAB");
                EndStepSlowMo();
                yield break;
            }
            // Same hold / release / hold path a real Space key uses.
            // Hold the first grab long enough to be visible before the Nose tap.
            _player.SetDemoInput(0f, 0f, true, false, false);
            float firstHold = Time.time + 0.18f;
            while (Time.time < firstHold && _player.IsAirborne) 
            {
                _player.SetDemoInput(0f, 0f, true, false, false);
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return null;
            yield return null;
            JettAnimatorBridge.ResetGrabDistanceLog();
            _player.SetDemoInput(0f, 0f, true, false, false);
            float holdUntil = Time.time + 0.7f;
            bool shot = false;
            while (Time.time < holdUntil && _player.IsAirborne && _player.PredictedAirtime > 0.22f)
            {
                _player.SetDemoInput(0f, 0f, true, false, false);
                if (!shot && _player.GrabPoseBlend > 0.85f && _player.GrabKind == 6)
                {
                    shot = true;
                    yield return Shot("NOSEGRAB");
                    yield return ShotSide("NOSEGRAB_side");
                }
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGroundedUnscaled(8f);
            if (_player.IsGrounded) yield return Shot("NOSEGRAB_land");
            _trickSlowMo = false;
            float dist = JettAnimatorBridge.PeakGrabHandDistance;
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            bool pass = kind == "NOSE" && dist >= 0f && dist < JettAnimatorBridge.GrabReachPassMeters
                && BootsLocked() && _player.IsGrounded && shot;
            LogResult("NOSE GRAB", pass, "kind=" + kind + " handToBoard=" + dist.ToString("0.000")
                + " leftBoot=" + JettAnimatorBridge.PeakLeftBootToBoard.ToString("0.000")
                + " rightBoot=" + JettAnimatorBridge.PeakRightBootToBoard.ToString("0.000")
                + " grounded=" + _player.IsGrounded);
            EndStepSlowMo();
        }

        private IEnumerator SpinPass(string label, float steer, int degrees)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            if (!_player.IsAirborne)
            {
                LogNoLaunch(label);
                EndStepSlowMo();
                yield break;
            }
            float peak = 0f;
            bool shot = false;
            while (_player.IsAirborne)
            {
                peak = Mathf.Max(peak, Mathf.Abs(_player.AirYawAccum));
                bool holdSpin = peak < degrees - 8f;
                _player.SetDemoInput(holdSpin ? steer : 0f, 0f, false, false, false);
                if (!shot && peak > degrees * 0.45f)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                }
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGrounded(1.2f);
            yield return Shot(label.Replace(" ", "") + "_land");
            _trickSlowMo = false;
            int landed = _player.LastLandedSpinDegrees;
            bool pass = landed == degrees && !_player.LastLandedWipeout;
            LogResult(label, pass, "deg=" + landed + " requested=" + degrees);
            TrickSelfCheck.Append((pass ? "PASS" : "FAIL") + " SPIN deg=" + landed);
            EndStepSlowMo();
        }

        private IEnumerator ComboPass(string label, float steer, float flip, int spinDegrees)
        {
            _label = label;
            _trickSlowMo = true;
            RespawnForTrick();
            yield return WaitGrounded(0.4f);
            yield return LaunchFromNextKicker();
            yield return WaitAirborne(1.5f);
            if (!_player.IsAirborne)
            {
                LogNoLaunch(label);
                EndStepSlowMo();
                yield break;
            }
            JettAnimatorBridge.ResetGrabDistanceLog();
            float peakYaw = 0f;
            float peakPitch = 0f;
            float flipTapUntil = Time.time + 0.16f;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.35f)
            {
                peakYaw = Mathf.Max(peakYaw, Mathf.Abs(_player.AirYawAccum));
                peakPitch = Mathf.Max(peakPitch, Mathf.Abs(_player.AirPitchAccum));
                bool spinningReady = spinDegrees > 0 && peakYaw >= spinDegrees - 20f;
                bool flippingReady = spinDegrees <= 0 && peakPitch >= 90f;
                if (spinningReady || flippingReady) break;
                bool holdFlip = spinDegrees <= 0 && Time.time < flipTapUntil;
                _player.SetDemoInput(spinDegrees > 0 ? steer : 0f, holdFlip ? flip : 0f, false, false, false);
                yield return null;
            }

            // Grab with a neutral direction first so the started rotation keeps going.
            float neutralUntil = Time.time + 0.28f;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.22f && Time.time < neutralUntil)
            {
                _player.SetDemoInput(0f, 0f, true, false, false);
                peakYaw = Mathf.Max(peakYaw, Mathf.Abs(_player.AirYawAccum));
                peakPitch = Mathf.Max(peakPitch, Mathf.Abs(_player.AirPitchAccum));
                yield return null;
            }

            // Then a new direction changes the grab without cancelling the rotation.
            float newSteer = spinDegrees > 0 ? -1f : 0f;
            float newFlip = spinDegrees > 0 ? 0f : 1f;
            string expected = spinDegrees > 0 ? "MUTE" : "METHOD";
            JettAnimatorBridge.ResetGrabDistanceLog();
            bool shot = false;
            while (_player.IsAirborne && _player.PredictedAirtime > 0.22f)
            {
                _player.SetDemoInput(newSteer, newFlip, true, false, false);
                peakYaw = Mathf.Max(peakYaw, Mathf.Abs(_player.AirYawAccum));
                peakPitch = Mathf.Max(peakPitch, Mathf.Abs(_player.AirPitchAccum));
                if (!shot && _player.GrabPoseBlend > 0.85f && GrabKindName(_player.GrabKind) == expected)
                {
                    shot = true;
                    yield return Shot(label.Replace(" ", ""));
                }
                yield return null;
            }
            if (!shot) yield return Shot(label.Replace(" ", ""));
            _player.SetDemoInput(0f, 0f, false, false, false);
            yield return WaitGroundedUnscaled(8f);
            if (_player.IsGrounded) yield return Shot(label.Replace(" ", "") + "_land");
            _trickSlowMo = false;
            float dist = JettAnimatorBridge.PeakGrabHandDistance;
            string kind = GrabKindName(JettAnimatorBridge.LastAppliedGrabKind);
            float landedPitch = _player.LastLandedPitchDegrees;
            bool rotated = spinDegrees > 0
                ? peakYaw >= spinDegrees - 40f
                : Mathf.Abs(landedPitch - 360f) <= 30f;
            bool pass = dist >= 0f && dist < JettAnimatorBridge.GrabReachPassMeters && BootsLocked()
                && kind == expected && rotated && _player.IsGrounded && !_player.LastLandedWipeout;
            LogResult(label, pass, "kind=" + kind + " deg=" + Mathf.RoundToInt(spinDegrees > 0 ? peakYaw : landedPitch)
                + " handToBoard=" + dist.ToString("0.000")
                + " leftBoot=" + JettAnimatorBridge.PeakLeftBootToBoard.ToString("0.000")
                + " rightBoot=" + JettAnimatorBridge.PeakRightBootToBoard.ToString("0.000")
                + " grounded=" + _player.IsGrounded);
            EndStepSlowMo();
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
            yield return Shot(label.Replace(" ", "") + "_land");
            EndStepSlowMo();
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
            if (_uber != null) _uber.FillMeterForSandbox();
            TrickyTime.RestoreGameplay();
            KeepCameraClose();
        }

        private void RespawnForBoost()
        {
            if (_player == null) return;
            _player.DemoRespawnBeforeKicker();
            _player.DemoNudgeBack(80f);
            if (_uber != null) _uber.FillMeterForSandbox();
            TrickyTime.RestoreGameplay();
            KeepCameraClose();
        }

        private void EndStepSlowMo()
        {
            _trickSlowMo = false;
            if (!_slowMo) TrickyTime.RestoreGameplay();
        }

        private void LogNoLaunch(string label)
        {
            string pos = _player != null ? _player.transform.position.ToString("F1") : "none";
            string kicker = _player != null ? _player.NearestKickerName() : "none";
            float air = _player != null ? _player.AirTime : 0f;
            LogResult(label, false, "no-launch pos=" + pos + " kicker=" + kicker + " air=" + air.ToString("0.00"));
        }

        private void KeepCameraClose()
        {
            if (_player == null) return;
            UberCameraRig rig = FindObjectOfType<UberCameraRig>();
            if (rig == null) return;
            rig.target = _player.transform;
            if (_uber != null && _uber.IsUberActive)
            {
                if (!rig.UberOrbitActive) rig.SnapCloseToRider();
            }
            else rig.SnapToChase();
        }

        private IEnumerator WaitAirborne(float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (Time.unscaledTime < end && _player != null && !_player.IsAirborne) yield return null;
        }

        private IEnumerator ShotSide(string step)
        {
            Camera cam = Camera.main;
            if (cam == null || _player == null)
            {
                yield return Shot(step);
                yield break;
            }
            Vector3 savedPos = cam.transform.position;
            Quaternion savedRot = cam.transform.rotation;
            Vector3 rider = _player.transform.position + Vector3.up * 0.7f;
            Vector3 side = Vector3.Cross(Vector3.up, _player.CarveTravelDirection).normalized;
            if (side.sqrMagnitude < 0.0004f) side = Vector3.right;
            cam.transform.position = rider + side * 3.4f + Vector3.up * 0.35f;
            cam.transform.LookAt(rider);
            yield return Shot(step);
            cam.transform.SetPositionAndRotation(savedPos, savedRot);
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
            bool crashSlow = _player != null && _player.Ragdoll != null && _player.Ragdoll.PoseLocked;
            bool want = (_slowMo || _trickSlowMo) && _player != null && _player.IsAirborne;
            if (crashSlow) return;
            if (want) TrickyTime.Apply(0.35f);
            else if (!_slowMo && Time.timeScale < 0.99f) TrickyTime.RestoreGameplay();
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
            yield return LaunchFromKicker(SnowboardController.DemoKickerIndex);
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

        private IEnumerator WaitGroundedUnscaled(float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (Time.unscaledTime < end && _player != null && !_player.IsGrounded) yield return null;
            if (_player != null) _player.SetDemoInput(0f, 0f, false, false, false);
        }

        private static bool BootsLocked()
        {
            return JettAnimatorBridge.GrabPoseHonest();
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
            string diag = "";
            if (_player != null)
            {
                diag = " pos=" + _player.transform.position.ToString("F1")
                    + " kicker=" + _player.NearestKickerName()
                    + " air=" + _player.AirTime.ToString("0.00");
            }
            TrickSelfCheck.Append((pass ? "PASS " : "FAIL ") + label + " " + detail + diag);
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
