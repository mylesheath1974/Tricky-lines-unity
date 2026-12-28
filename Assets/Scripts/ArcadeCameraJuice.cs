using UnityEngine;
using UnityEngine.UI;

namespace TrickyLines
{
    /// <summary>
    /// Arcade camera juice for the Gate 1 chase rig:
    /// speed/Uber FOV, big-air pull-back, landing/shove punch, unscaled hit-stop,
    /// and pooled radial speed lines with zero per-frame GC.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class ArcadeCameraJuice : MonoBehaviour
    {
        [Header("References")]
        public Camera targetCamera;
        public SnowboardController controller;
        public UberTrickSystem uberSystem;
        public UberCameraRig cameraRig;
        public RagdollShoveHandler shoveHandler;

        [Header("FOV")]
        public float baseFov = 66f;
        public float highSpeedFov = 70f;
        public float uberFovKick = 8.5f;
        public float fovSmooth = 4.6f;

        [Header("Big Air")]
        public float bigAirPullBack = 2.4f;
        public float bigAirLift = 0.55f;
        public float bigAirTilt = 6.5f;
        public float bigAirSmooth = 3.8f;

        [Header("Punch")]
        public float landingShake = 0.18f;
        public float shoveShake = 0.28f;
        public float shakeDecay = 7.5f;

        [Header("Hit-Stop")]
        public float shoveHitStop = 0.055f;
        public float uberLandHitStop = 0.07f;
        public float hitStopScale = 0.08f;

        [Header("Speed Lines")]
        public int speedLineCount = 22;
        public float speedLineStartMph = 72f;
        public float speedLineFullMph = 100f;

        private float _fov;
        private float _airBlend;
        private float _shake;
        private float _hitStopRemaining;
        private float _restoreTimeScale = 1f;
        private bool _hitStopActive;
        private bool _wasGrounded = true;
        private bool _wasUber;
        private float _airTimer;
        private Vector3 _shakeOffset;

        private Canvas _speedCanvas;
        private RectTransform[] _speedLines;
        private Image[] _speedLineImages;
        private float _speedLineAlpha;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            AutoWireIfNeeded();
            EnsureCameraRig();
            _fov = targetCamera != null ? targetCamera.fieldOfView : baseFov;
        }

        private void AutoWireIfNeeded()
        {
            if (controller == null) controller = FindObjectOfType<SnowboardController>();
            if (controller != null)
            {
                if (uberSystem == null) uberSystem = controller.GetComponent<UberTrickSystem>();
                if (shoveHandler == null) shoveHandler = controller.GetComponent<RagdollShoveHandler>();
            }
        }

        private void OnEnable()
        {
            BindEvents();
            EnsureSpeedLines();
        }

        private void Start()
        {
            BindEvents();
            EnsureSpeedLines();
        }

        private void OnDisable()
        {
            UnbindEvents();
            RestoreTimeScale();
        }

        private void OnDestroy()
        {
            UnbindEvents();
            RestoreTimeScale();
        }

        private void BindEvents()
        {
            if (controller != null)
            {
                controller.OnLanded -= HandleLanded;
                controller.OnLanded += HandleLanded;
                controller.OnShoveHit -= HandleShoveHit;
                controller.OnShoveHit += HandleShoveHit;
            }

            if (uberSystem != null)
            {
                uberSystem.OnUberCompleted -= HandleUberCompleted;
                uberSystem.OnUberCompleted += HandleUberCompleted;
            }

            if (shoveHandler != null)
            {
                shoveHandler.OnKnockedDown -= HandlePlayerKnockedDown;
                shoveHandler.OnKnockedDown += HandlePlayerKnockedDown;
            }
        }

        private void UnbindEvents()
        {
            if (controller != null)
            {
                controller.OnLanded -= HandleLanded;
                controller.OnShoveHit -= HandleShoveHit;
            }

            if (uberSystem != null)
            {
                uberSystem.OnUberCompleted -= HandleUberCompleted;
            }

            if (shoveHandler != null)
            {
                shoveHandler.OnKnockedDown -= HandlePlayerKnockedDown;
            }
        }

        private void Update()
        {
            TickHitStop();

            if (controller == null) return;

            bool grounded = controller.IsGrounded || controller.IsGrinding;
            if (!grounded) _airTimer += Time.deltaTime;
            else if (_wasGrounded) _airTimer = 0f;
            _wasGrounded = grounded;

            bool uberNow = uberSystem != null && uberSystem.IsUberActive;
            if (_wasUber && !uberNow && grounded)
            {
                Punch(0.22f);
            }
            _wasUber = uberNow;
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.ArcadeCameraJuice);
            LateUpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.ArcadeCameraJuice);
        }

        private void LateUpdateBody()
        {
            if (targetCamera == null || controller == null) return;

            EnsureCameraRig();
            UpdateFov();
            ApplyBigAirAndShake();
            UpdateSpeedLines();
        }

        private void EnsureCameraRig()
        {
            if (cameraRig == null) cameraRig = GetComponent<UberCameraRig>();
            if (cameraRig == null)
            {
                // A missing serialized UberCameraRig leaves the chase camera frozen.
                // Recreate it so Play Mode can follow Jett even before the scene is rebuilt.
                cameraRig = gameObject.AddComponent<UberCameraRig>();
            }

            if (cameraRig.target == null && controller != null)
            {
                cameraRig.target = controller.transform;
                cameraRig.SnapToChase();
            }

            if (uberSystem != null && uberSystem.cameraRig == null)
            {
                uberSystem.cameraRig = cameraRig;
            }
        }

        private void UpdateFov()
        {
            float mph = controller.CurrentSpeedMph;
            float speedT = Mathf.InverseLerp(28f, 98f, mph);
            float target = Mathf.Lerp(baseFov, highSpeedFov, speedT);

            bool uberBoost = uberSystem != null && (uberSystem.IsUberActive || uberSystem.HasInfiniteBoost);
            if (uberBoost || controller.IsBoosting)
            {
                float kick = uberSystem != null ? uberSystem.tuningOrDefault.boostFovKick : 12f;
                target += kick;
            }

            _fov = Mathf.Lerp(_fov, target, 1f - Mathf.Exp(-fovSmooth * Time.unscaledDeltaTime));
            targetCamera.fieldOfView = _fov;
        }

        private void ApplyBigAirAndShake()
        {
            bool orbit = cameraRig != null && cameraRig.UberOrbitActive;
            bool bigAir = !orbit && controller.IsAirborne && _airTimer > 0.08f;
            float airTarget = bigAir ? 1f : 0f;
            _airBlend = Mathf.MoveTowards(_airBlend, airTarget, bigAirSmooth * Time.unscaledDeltaTime);

            if (_shake > 0.001f)
            {
                _shake = Mathf.MoveTowards(_shake, 0f, shakeDecay * Time.unscaledDeltaTime);
                float t = Time.unscaledTime * 38f;
                _shakeOffset = new Vector3(
                    (Mathf.PerlinNoise(t, 0.13f) - 0.5f) * 2f,
                    (Mathf.PerlinNoise(0.37f, t) - 0.5f) * 2f,
                    (Mathf.PerlinNoise(t, t) - 0.5f)) * _shake;
            }
            else
            {
                _shakeOffset = Vector3.zero;
            }

            if (cameraRig == null) return;

            if (orbit)
            {
                cameraRig.SetJuice(Vector3.zero, 0f);
                return;
            }

            // Keep Jett readable in the air. The old world-space pull was added
            // after the chase lerp, so it accumulated and shoved the camera far back.
            Vector3 back = -controller.transform.forward;
            back.y = 0f;
            if (back.sqrMagnitude < 0.0001f) back = Vector3.back;
            back.Normalize();

            // Airborne: about 40% closer and a little lower so the trick reads.
            float closer = 5.8f * 0.40f * _airBlend;
            float lift = -0.45f * _airBlend;
            float pitch = Mathf.Min(bigAirTilt, 1.0f) * _airBlend;
            cameraRig.SetJuice(-back * closer + Vector3.up * lift + _shakeOffset, pitch);
        }

        private void HandleLanded(float airTime)
        {
            float punch = Mathf.Lerp(0.08f, landingShake, Mathf.Clamp01(airTime / 1.15f));
            Punch(punch);
        }

        private void HandleShoveHit()
        {
            Punch(shoveShake);
            BeginHitStop(shoveHitStop);
        }

        private void HandlePlayerKnockedDown()
        {
            Punch(shoveShake * 1.15f);
            BeginHitStop(shoveHitStop);
        }

        private void HandleUberCompleted(string _, int __)
        {
            Punch(landingShake * 1.25f);
            BeginHitStop(uberLandHitStop);
        }

        private void Punch(float amount)
        {
            _shake = Mathf.Max(_shake, amount);
        }

        public void BeginHitStop(float duration)
        {
            if (uberSystem != null && uberSystem.IsUberActive) return;
            if (duration <= 0f) return;

            if (!_hitStopActive)
            {
                _restoreTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
            }

            _hitStopActive = true;
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, duration);
            TrickyTime.Apply(hitStopScale);
        }

        private void TickHitStop()
        {
            if (!_hitStopActive) return;

            _hitStopRemaining -= Time.unscaledDeltaTime;
            if (_hitStopRemaining <= 0f)
            {
                RestoreTimeScale();
            }
        }

        private void RestoreTimeScale()
        {
            if (!_hitStopActive) return;
            _hitStopActive = false;
            _hitStopRemaining = 0f;

            if (uberSystem != null && uberSystem.IsUberActive)
            {
                TrickyTime.RestoreAfterOverride(uberSystem);
                return;
            }

            float restoreScale = _restoreTimeScale <= 0.001f ? 1f : _restoreTimeScale;
            TrickyTime.Apply(restoreScale);
        }

        private void EnsureSpeedLines()
        {
            if (_speedLines != null) return;

            GameObject canvasObj = new GameObject("ArcadeSpeedLines");
            canvasObj.transform.SetParent(transform, false);
            _speedCanvas = canvasObj.AddComponent<Canvas>();
            _speedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _speedCanvas.sortingOrder = 4;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = canvasObj.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            int count = Mathf.Clamp(speedLineCount, 8, 32);
            _speedLines = new RectTransform[count];
            _speedLineImages = new Image[count];

            for (int i = 0; i < count; i++)
            {
                GameObject line = new GameObject("SpeedLine_" + i);
                line.transform.SetParent(canvasObj.transform, false);
                RectTransform rt = line.AddComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                float angle = (i / (float)count) * 360f;
                rt.localRotation = Quaternion.Euler(0f, 0f, angle);
                rt.sizeDelta = new Vector2(10f + (i % 3) * 4f, 280f + (i % 5) * 20f);
                rt.anchoredPosition = (Vector2)(rt.localRotation * new Vector3(0f, 360f, 0f));

                Image img = line.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = new Color(0.75f, 0.95f, 1f, 0f);
                _speedLines[i] = rt;
                _speedLineImages[i] = img;
            }
        }

        private void UpdateSpeedLines()
        {
            if (_speedLineImages == null) return;

            float mph = controller.CurrentSpeedMph;
            float target = Mathf.InverseLerp(speedLineStartMph, speedLineFullMph, mph);
            bool uberBoost = uberSystem != null && (uberSystem.IsUberActive || uberSystem.HasInfiniteBoost);
            if (uberBoost) target = Mathf.Max(target, 0.72f + 0.28f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)));
            else if (controller.IsBoosting) target = Mathf.Max(target, 0.92f);

            _speedLineAlpha = Mathf.MoveTowards(_speedLineAlpha, target, Time.unscaledDeltaTime * 3.4f);

            float spin = uberBoost ? 18f : 6f;
            float stretch = 1f + _speedLineAlpha * 0.35f;
            for (int i = 0; i < _speedLineImages.Length; i++)
            {
                Image img = _speedLineImages[i];
                Color c = img.color;
                float edge = 0.55f + 0.45f * ((i % 2 == 0) ? 1f : 0.7f);
                c.a = _speedLineAlpha * (controller.IsBoosting ? 0.42f : 0.16f) * edge;
                if (uberBoost) c = Color.Lerp(c, new Color(1f, 0.45f, 0.9f, c.a), 0.45f);
                else if (controller.IsBoosting) c = Color.Lerp(c, new Color(1f, 0.82f, 0.25f, c.a), 0.55f);
                img.color = c;

                RectTransform rt = _speedLines[i];
                rt.localScale = new Vector3(1f, stretch, 1f);
                rt.Rotate(0f, 0f, spin * Time.unscaledDeltaTime * ((i % 2 == 0) ? 1f : -1f));
            }
        }
    }
}
