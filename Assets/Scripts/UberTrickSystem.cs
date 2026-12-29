using System;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Adrenaline/boost meter, 20-second Uber window, and TRICKY letters.
    /// Letters light only after a landed Uber. Six letters grant infinite boost.
    /// </summary>
    public class UberTrickSystem : MonoBehaviour
    {
        [Header("Tuning")]
        public TrickTuning tuning;

        [Header("Camera Reference")]
        public UberCameraRig cameraRig;

        public float Meter => _meter;
        public float PendingMeter => _pendingMeter;
        public float MeterNormalized => Mathf.Clamp01(_meter / MaxMeter);
        public float PendingNormalized => Mathf.Clamp01((_meter + _pendingMeter) / MaxMeter);
        public int FilledSegments => _letters;
        public int TrickyLetters => _letters;
        public bool IsUberReady => (_uberWindow > 0f || HasInfiniteBoost) && !_uberActive;
        public bool IsUberActive => _uberActive;
        public bool HasInfiniteBoost => _letters >= 6;
        public float UberWindowRemaining => _uberWindow;
        public float UberWindowNormalized => tuningOrDefault.uberWindowSeconds <= 0.01f
            ? 0f
            : Mathf.Clamp01(_uberWindow / tuningOrDefault.uberWindowSeconds);
        public string ActiveUberName => _uberName;
        public float UberPoseT => _uberPoseT;
        public int ActiveUberIndex => _uberIndexActive;
        public TrickTuning tuningOrDefault => tuning != null ? tuning : TrickTuning.RuntimeDefault;

        public event Action<string> OnUberStarted;
        public event Action<string, int> OnUberCompleted;
        public event Action OnUberReady;
        public event Action<string> OnSandboxHint;
        public event Action OnBoostStarted;

        public float MeterFlash => _meterFlash;
        public bool SandboxToolsEnabled => Application.isEditor || Debug.isDebugBuild;

        private static readonly string[] UberTrickNames =
        {
            "BOARD SPIN",
            "SUPERMAN",
            "HANDSTAND SPIN"
        };

        private SnowboardController _controller;
        private float _meter;
        private float _pendingMeter;
        private float _uberWindow;
        private bool _uberActive;
        private int _letters;
        private int _uberIndex;
        private int _uberIndexActive;
        private string _uberName = "";
        private float _uberPoseT;
        private float _uberElapsed;
        private float _comboMul = 1f;
        private float _comboTimer;
        private string _lastTrickKey = "";
        private float _sinceLandedTrick = 99f;
        private float _boostBlend;
        private bool _readyAnnounced;
        private float _meterFlash;
        private bool _boostHeldLast;
        private bool _fillKeyHeld;
        private bool _boostAnnounced;

        private float MaxMeter => Mathf.Max(1f, tuningOrDefault.meterMax);

        private void Awake()
        {
            _controller = GetComponent<SnowboardController>();
            if (tuning == null) tuning = TrickTuning.RuntimeDefault;
            ApplySandboxStartMeter();
        }

        private void Update()
        {
            TrickTuning t = tuningOrDefault;
            float dt = Time.deltaTime;

            if (_meterFlash > 0f) _meterFlash -= dt;
            HandleSandboxFillKey();
            HandleBoostDeniedFeedback();

            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) _comboMul = 1f;
            }

            if (_uberWindow > 0f && !HasInfiniteBoost)
            {
                _uberWindow -= dt;
                if (_uberWindow < 0f) _uberWindow = 0f;
            }

            _sinceLandedTrick += dt;
            if (!HasInfiniteBoost && _sinceLandedTrick > t.decayDelay && _meter > 0f && !_uberActive)
            {
                _meter = Mathf.Max(0f, _meter - t.decayPerSecond * dt);
            }

            if (_uberActive)
            {
                _uberElapsed += dt;
                float duration = Mathf.Max(0.35f, t.uberGravitySeconds);
                _uberPoseT = Mathf.Clamp01(_uberElapsed / duration);
                // A missed landing must not leave Uber, low gravity, or slow-mo running.
                if (_uberElapsed >= 4f)
                {
                    FailUber();
                    TrickyTime.RestoreGameplay();
                }
            }

            bool wantBoost = _controller != null && _controller.WantsBoost;
            bool canBoost = HasInfiniteBoost || _meter >= t.boostMinMeter;
            float targetBlend = wantBoost && canBoost && _controller != null && !_controller.IsAirborne ? 1f : 0f;
            float ease = Mathf.Max(0.05f, t.boostEaseSeconds);
            _boostBlend = Mathf.MoveTowards(_boostBlend, targetBlend, dt / ease);

            if (_boostBlend > 0.01f && !HasInfiniteBoost)
            {
                _meter = Mathf.Max(0f, _meter - t.boostDrainPerSecond * _boostBlend * dt);
            }

            if (_boostBlend > 0.2f && !_boostAnnounced)
            {
                _boostAnnounced = true;
                OnBoostStarted?.Invoke();
            }
            else if (_boostBlend < 0.05f)
            {
                _boostAnnounced = false;
            }

            if (_meter >= MaxMeter - 0.01f && !_readyAnnounced)
            {
                _uberWindow = t.uberWindowSeconds;
                _readyAnnounced = true;
                OnUberReady?.Invoke();
            }
            else if (_meter < MaxMeter - 0.5f)
            {
                _readyAnnounced = false;
            }
        }

        public void SetPendingMeter(float pending)
        {
            _pendingMeter = Mathf.Max(0f, pending);
        }

        public float BoostBlend => _boostBlend;

        public float CurrentBoostMultiplier()
        {
            if (_boostBlend <= 0.001f && !HasInfiniteBoost) return 1f;
            float mul = BoostMultiplierForMeter();
            if (HasInfiniteBoost && _controller != null && _controller.WantsBoost) mul = Mathf.Max(mul, tuningOrDefault.boostRedMul);
            return Mathf.Lerp(1f, mul, HasInfiniteBoost && _controller != null && _controller.WantsBoost ? 1f : _boostBlend);
        }

        public float BoostMultiplierForMeter()
        {
            TrickTuning t = tuningOrDefault;
            if (HasInfiniteBoost || _meter >= 70f) return t.boostRedMul;
            if (_meter >= 40f) return t.boostOrangeMul;
            if (_meter > 0.05f) return t.boostYellowMul;
            return 1f;
        }

        public void AddMeter(float amount)
        {
            if (HasInfiniteBoost) return;
            _meter = Mathf.Clamp(_meter + amount, 0f, MaxMeter);
            if (_meter >= MaxMeter - 0.01f)
            {
                _uberWindow = tuningOrDefault.uberWindowSeconds;
            }
        }

        public void AddTrickyCharge(float amount)
        {
            AddMeter(amount);
        }

        public float AwardLandedTrick(string trickKey, float basePoints, bool clean)
        {
            TrickTuning t = tuningOrDefault;
            float points = Mathf.Max(0f, basePoints);
            if (!string.IsNullOrEmpty(_lastTrickKey) && _lastTrickKey == trickKey)
            {
                points *= t.repeatScale;
            }

            if (_comboTimer > 0f) _comboMul = Mathf.Min(t.comboMax, _comboMul + t.comboStep);
            else _comboMul = 1f;
            _comboTimer = t.comboWindow;
            _lastTrickKey = trickKey ?? "";
            _sinceLandedTrick = 0f;
            _pendingMeter = 0f;

            float awarded = points * _comboMul * (clean ? 1f : 0.5f);
            AddMeter(awarded);
            return awarded;
        }

        public void NotifyWipeout()
        {
            TrickTuning t = tuningOrDefault;
            _pendingMeter = 0f;
            _comboMul = 1f;
            _comboTimer = 0f;
            _lastTrickKey = "";
            if (!HasInfiniteBoost)
            {
                _meter = Mathf.Max(0f, _meter - t.wipeoutMeterLoss);
            }
            else
            {
                _letters = 0;
            }

            if (_uberActive)
            {
                FailUber();
            }
        }

        public bool TryTriggerUberTrick()
        {
            if (_controller == null) _controller = GetComponent<SnowboardController>();
            if (!IsUberReady)
            {
                FlashMeter();
                OnSandboxHint?.Invoke("Fill the meter to unlock UBER");
                return false;
            }
            if (_controller == null) return false;
            if (!_controller.IsAirborne)
            {
                // Ground press during the window pops a jump, then the Uber starts.
                _controller.ExecuteJump(1.2f);
            }

            _uberActive = true;
            _uberElapsed = 0f;
            _uberPoseT = 0f;
            _uberIndexActive = _uberIndex % UberTrickNames.Length;
            _uberIndex++;
            _uberName = UberTrickNames[_uberIndexActive];
            _controller.BeginUberAir(tuningOrDefault.uberGravityScale, tuningOrDefault.uberGravitySeconds);
            OnUberStarted?.Invoke(_uberName);
            return true;
        }

        public void NotifyUberLanded(bool clean)
        {
            if (!_uberActive) return;
            if (!clean)
            {
                FailUber();
                return;
            }

            _uberActive = false;
            _uberPoseT = 0f;
            if (_letters < 6) _letters++;
            AddMeter(tuningOrDefault.uberMeterPoints);
            if (_meter >= MaxMeter - 0.01f || HasInfiniteBoost)
            {
                _uberWindow = tuningOrDefault.uberWindowSeconds;
            }
            if (_controller != null) _controller.EndUberAir(true);
            TrickyTime.RestoreGameplay();
            OnUberCompleted?.Invoke(_uberName, _letters);
        }

        public void FailUber()
        {
            if (!_uberActive) return;
            _uberActive = false;
            _uberPoseT = 0f;
            _uberWindow = 0f;
            if (_controller != null) _controller.EndUberAir(false);
            TrickyTime.RestoreGameplay();
        }

        public void ResetActiveUberForRespawn()
        {
            if (_uberActive)
            {
                _uberActive = false;
                _uberPoseT = 0f;
                if (_controller != null) _controller.EndUberAir(false);
            }
            TrickyTime.RestoreGameplay();
        }

        public void FillMeterForSandbox()
        {
            if (!SandboxToolsEnabled) return;
            _meter = MaxMeter;
            _uberWindow = tuningOrDefault.uberWindowSeconds;
            _readyAnnounced = true;
            OnUberReady?.Invoke();
            OnSandboxHint?.Invoke("UBER READY");
        }

        public void ResetRun()
        {
            ApplySandboxStartMeter();
            _pendingMeter = 0f;
            _uberWindow = 0f;
            _uberActive = false;
            _letters = 0;
            _comboMul = 1f;
            _lastTrickKey = "";
            _readyAnnounced = false;
            _meterFlash = 0f;
        }

        private void ApplySandboxStartMeter()
        {
            _meter = Mathf.Clamp(tuningOrDefault.sandboxStartMeter, 0f, MaxMeter);
            if (_meter >= MaxMeter - 0.01f)
            {
                _uberWindow = tuningOrDefault.uberWindowSeconds;
                _readyAnnounced = true;
            }
        }

        private void FlashMeter()
        {
            _meterFlash = 0.7f;
        }

        private void HandleBoostDeniedFeedback()
        {
            bool held = _controller != null && _controller.WantsBoost;
            bool pressed = held && !_boostHeldLast;
            _boostHeldLast = held;
            if (!pressed) return;
            if (HasInfiniteBoost || _meter >= tuningOrDefault.boostMinMeter) return;
            FlashMeter();
            OnSandboxHint?.Invoke("Land tricks to fill BOOST");
        }

        private void HandleSandboxFillKey()
        {
            if (!SandboxToolsEnabled) return;
            bool down = FillKeyPressed();
            if (down && !_fillKeyHeld) FillMeterForSandbox();
            _fillKeyHeld = down;
        }

        private static bool FillKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.uKey.isPressed)
            {
                return true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.U)) return true;
#endif
            return false;
        }
    }
}
