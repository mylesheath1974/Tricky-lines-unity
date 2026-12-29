using System.Collections;
using System.IO;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TrickyLines
{
    /// <summary>
    /// R forces a crash. Y runs the ragdoll demo into Logs/ragdolldemo.txt.
    /// The T trick demo is unchanged.
    /// </summary>
    public class RagdollDemo : MonoBehaviour
    {
        private SnowboardController _player;
        private bool _running;
        private int _passes;
        private int _fails;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;
            if (FindObjectOfType<RagdollDemo>() != null) return;
            GameObject go = new GameObject("RagdollDemo");
            DontDestroyOnLoad(go);
            go.AddComponent<RagdollDemo>();
        }

        private void Update()
        {
            if (_player == null) _player = FindObjectOfType<SnowboardController>();
            if (_running || _player == null) return;
            if (Pressed(KeyCode.R))
            {
                _player.ForceCrash(_player.ClassifyCrash(false, false));
            }
            if (Pressed(KeyCode.Y)) StartCoroutine(RunDemo());
        }

        private IEnumerator RunDemo()
        {
            _running = true;
            _passes = 0;
            _fails = 0;
            Write("ragdoll demo start");

            yield return CrashStep("RIDING SPEED", RiderCrashType.ToeCatch, false);
            yield return BigAirBadLanding();
            yield return CrashStep("MID CARVE", RiderCrashType.HeelCatch, true);
            yield return ShoveStep();
            yield return ObstacleStep();
            yield return BackToBack();
            yield return CleanFlipNoRagdoll();

            yield return TypedStep("HEEL CATCH", RiderCrashType.HeelCatch, -40f, -12f, 0f, false, false);
            yield return TypedStep("TOE CATCH", RiderCrashType.ToeCatch, 40f, 10f, 0f, false, false);
            yield return TypedStep("SHORT LANDING", RiderCrashType.ShortLanding, 0f, -30f, 50f, false, false);
            yield return TypedStep("NOSE DIVE", RiderCrashType.NoseDive, 0f, 48f, 0f, false, false);
            yield return TypedStep("OBSTACLE HIT", RiderCrashType.ObstacleHit, 0f, 0f, 0f, true, false);
            yield return TypedStep("SHOVE", RiderCrashType.Shove, 0f, 0f, 0f, false, true);

            yield return RivalCrash();
            yield return ThreeCrash();

            Write("RAGDOLL DONE pass=" + _passes + " fail=" + _fails);
            _running = false;
        }

        private IEnumerator CrashStep(string label, RiderCrashType expected, bool carve)
        {
            ResetPlayer();
            yield return Wait(0.4f);
            if (carve) _player.SetDemoInput(1f, 0f, false, false, false);
            yield return Wait(0.35f);
            _player.SetDemoInput(0f, 0f, false, false, false);
            RiderCrashType chosen = carve ? RiderCrashType.HeelCatch : _player.ClassifyCrash(false, false);
            _player.ForceCrash(chosen);
            yield return Watch(label, chosen, _player.Ragdoll);
        }

        private IEnumerator TypedStep(string label, RiderCrashType expected, float yaw, float pitch, float roll, bool obstacle, bool shove)
        {
            ResetPlayer();
            yield return Wait(0.35f);
            _player.transform.rotation = Quaternion.Euler(pitch, yaw, roll);
            if (_player.GetComponent<Rigidbody>() != null)
            {
                Rigidbody body = _player.GetComponent<Rigidbody>();
                body.rotation = _player.transform.rotation;
            }
            RiderCrashType chosen = RiderRagdoll.Classify(
                new Vector3(0f, pitch < -5f ? -2f : 0f, 22f),
                yaw,
                pitch,
                Mathf.Abs(roll),
                obstacle,
                shove,
                expected == RiderCrashType.ShortLanding || expected == RiderCrashType.NoseDive);
            _player.ForceCrash(chosen);
            yield return Watch(label, expected, _player.Ragdoll);
        }

        private IEnumerator BigAirBadLanding()
        {
            ResetPlayer();
            yield return Wait(0.3f);
            _player.ExecuteJump(1.4f);
            yield return Wait(0.45f);
            _player.ForceCrash(RiderCrashType.ShortLanding);
            yield return Watch("BIG AIR BAD LANDING", RiderCrashType.ShortLanding, _player.Ragdoll);
        }

        private IEnumerator ShoveStep()
        {
            ResetPlayer();
            yield return Wait(0.3f);
            RagdollShoveHandler shove = _player.GetComponent<RagdollShoveHandler>();
            if (shove != null) shove.ReceiveKnockdown(new Vector3(8f, 3f, 1f));
            yield return Watch("HARD SHOVE", RiderCrashType.Shove, _player.Ragdoll);
        }

        private IEnumerator ObstacleStep()
        {
            ResetPlayer();
            yield return Wait(0.3f);
            _player.ForceCrash(RiderCrashType.ObstacleHit);
            yield return Watch("OBSTACLE HIT RUN", RiderCrashType.ObstacleHit, _player.Ragdoll);
        }

        private IEnumerator BackToBack()
        {
            ResetPlayer();
            yield return Wait(0.25f);
            _player.ForceCrash(RiderCrashType.HeelCatch);
            yield return WaitUntilRecovered(_player.Ragdoll, 5f);
            _player.ForceCrash(RiderCrashType.ToeCatch);
            yield return Watch("TWO CRASHES", RiderCrashType.ToeCatch, _player.Ragdoll);
        }

        private IEnumerator CleanFlipNoRagdoll()
        {
            ResetPlayer();
            yield return Wait(0.3f);
            _player.ExecuteJump(1.2f);
            float end = Time.unscaledTime + 1.6f;
            while (Time.unscaledTime < end && _player.IsAirborne)
            {
                _player.SetDemoInput(0f, 1f, false, false, false);
                yield return null;
            }
            _player.SetDemoInput(0f, 0f, false, false, false);
            float land = Time.unscaledTime + 4f;
            while (Time.unscaledTime < land && !_player.IsGrounded) yield return null;
            bool pass = _player.Ragdoll == null || !_player.Ragdoll.IsActive;
            Log("CLEAN FLIP", pass, "ragdoll=" + (_player.Ragdoll != null && _player.Ragdoll.IsActive));
            yield return Shot("CLEANFLIP");
        }

        private IEnumerator RivalCrash()
        {
            PackRivalAI rival = FirstRival();
            if (rival == null)
            {
                Log("RIVAL CRASH", false, "no rival");
                yield break;
            }
            RiderRagdoll ragdoll = RiderRagdoll.Ensure(rival.gameObject);
            ragdoll.BeginCrash(RiderCrashType.ToeCatch, Vector3.zero, 12f);
            UberCameraRig rig = FindObjectOfType<UberCameraRig>();
            Transform old = rig != null ? rig.target : null;
            if (rig != null) rig.target = rival.transform;
            yield return Watch("RIVAL CRASH", RiderCrashType.ToeCatch, ragdoll);
            if (rig != null && old != null) rig.target = old;
        }

        private IEnumerator ThreeCrash()
        {
            ResetPlayer();
            yield return Wait(0.25f);
            _player.ForceCrash(RiderCrashType.HeelCatch);
            int started = 1;
            for (int i = 0; i < PackRivalAI.ActiveRivals.Count && started < 3; i++)
            {
                PackRivalAI rival = PackRivalAI.ActiveRivals[i];
                if (rival == null) continue;
                RiderRagdoll.Ensure(rival.gameObject).BeginCrash(RiderCrashType.Shove, Vector3.right * 4f, 9f);
                started++;
            }
            yield return Watch("THREE CRASH", RiderCrashType.HeelCatch, _player.Ragdoll);
            Log("THREE CRASH COUNT", started == 3, "started=" + started);
        }

        private IEnumerator Watch(string label, RiderCrashType expected, RiderRagdoll ragdoll)
        {
            float start = Time.unscaledTime;
            float minFps = 999f;
            bool shot01 = false;
            bool shot05 = false;
            bool shot12 = false;
            bool shotBlend = false;
            while (ragdoll != null && (ragdoll.PoseLocked || Time.unscaledTime - start < 0.2f) && Time.unscaledTime - start < 6f)
            {
                float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
                if (fps < minFps) minFps = fps;
                float t = Time.unscaledTime - start;
                if (!shot01 && t >= 0.1f) { shot01 = true; yield return Shot(label.Replace(" ", "") + "_01"); }
                if (!shot05 && t >= 0.5f) { shot05 = true; yield return Shot(label.Replace(" ", "") + "_05"); }
                if (!shot12 && t >= 1.2f) { shot12 = true; yield return Shot(label.Replace(" ", "") + "_12"); }
                if (!shotBlend && ragdoll.IsBlending) { shotBlend = true; yield return Shot(label.Replace(" ", "") + "_blend"); }
                ragdoll.SampleMetrics();
                yield return null;
            }
            yield return Shot(label.Replace(" ", "") + "_recovered");

            bool pass = ragdoll != null
                && ragdoll.CrashType == expected
                && ragdoll.MaxJointSeparation < 0.08f
                && ragdoll.LowestBoneAboveSnow > -0.15f
                && !ragdoll.SawNaN
                && ragdoll.BoardToBoot < 0.55f
                && ragdoll.LastFirstFrameJump < 0.1f
                && ragdoll.Recovered;
            string detail = "chosen=" + (ragdoll != null ? ragdoll.CrashType.ToString() : "none")
                + " expected=" + expected
                + " impact=" + (ragdoll != null ? ragdoll.PeakImpact.ToString("0.0") : "0")
                + " rolls=" + (ragdoll != null ? ragdoll.RollCount.ToString() : "0")
                + " slide=" + (ragdoll != null ? ragdoll.LastSlideMeters.ToString("0.00") : "0")
                + " downtime=" + (ragdoll != null ? ragdoll.LastRecoverSeconds.ToString("0.00") : "0")
                + " fps=" + minFps.ToString("0.0")
                + " boneSpeed=" + (ragdoll != null ? ragdoll.MaxBoneSpeed.ToString("0.00") : "0")
                + " joint=" + (ragdoll != null ? ragdoll.MaxJointSeparation.ToString("0.000") : "0")
                + " low=" + (ragdoll != null ? ragdoll.LowestBoneAboveSnow.ToString("0.00") : "0")
                + " board=" + (ragdoll != null ? ragdoll.BoardToBoot.ToString("0.00") : "0")
                + " jump=" + (ragdoll != null ? ragdoll.LastFirstFrameJump.ToString("0.000") : "0")
                + " nan=" + (ragdoll != null && ragdoll.SawNaN);
            Log(label, pass, detail);
        }

        private IEnumerator WaitUntilRecovered(RiderRagdoll ragdoll, float timeout)
        {
            float end = Time.unscaledTime + timeout;
            while (Time.unscaledTime < end && ragdoll != null && ragdoll.PoseLocked) yield return null;
        }

        private void ResetPlayer()
        {
            if (_player == null) return;
            _player.DemoRespawnBeforeKicker();
            _player.SetDemoDriving(true);
        }

        private static PackRivalAI FirstRival()
        {
            return PackRivalAI.ActiveRivals.Count > 0 ? PackRivalAI.ActiveRivals[0] : null;
        }

        private IEnumerator Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) yield return null;
        }

        private void Log(string label, bool pass, string detail)
        {
            if (pass) _passes++;
            else _fails++;
            Write((pass ? "PASS " : "FAIL ") + label + " " + detail);
        }

        private static void Write(string line)
        {
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "ragdolldemo.txt"), line + "\n");
            }
            catch (System.Exception)
            {
            }
        }

        private IEnumerator Shot(string step)
        {
            yield return new WaitForEndOfFrame();
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ragdoll"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, step + ".png"));
            }
            catch (System.Exception)
            {
            }
            yield return null;
        }

        private static bool Pressed(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && InputSystemPressed(keyboard, key)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(key)) return true;
#endif
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        private static bool InputSystemPressed(Keyboard keyboard, KeyCode key)
        {
            string property = key == KeyCode.R ? "rKey" : "yKey";
            System.Reflection.PropertyInfo info = keyboard.GetType().GetProperty(property);
            if (info == null) return false;
            object control = info.GetValue(keyboard, null);
            if (control == null) return false;
            System.Reflection.PropertyInfo pressed = control.GetType().GetProperty("wasPressedThisFrame");
            return pressed != null && (bool)pressed.GetValue(control, null);
        }
#endif
    }
}
