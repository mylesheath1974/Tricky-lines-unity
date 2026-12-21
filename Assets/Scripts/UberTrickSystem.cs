using System;
using System.Collections;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// SSX Tricky segmented T-R-I-C-K-Y meter & 0.35x slow-motion Uber Trick system
    /// with dynamic swing-around camera orbit and post-landing infinite boost aura.
    /// </summary>
    public class UberTrickSystem : MonoBehaviour
    {
        [Header("Tricky Meter")]
        [Range(0f, 100f)] public float trickyMeter = 0f;
        public float maxTrickyMeter = 100f;
        public int totalSegments = 6; // T-R-I-C-K-Y

        [Header("Uber Trick Settings")]
        public float uberSlowMoScale = 0.35f;
        public float uberDurationRealtime = 1.65f;
        public float infiniteBoostDuration = 8f;
        public int uberTrickPoints = 5000;

        [Header("Camera Reference")]
        public UberCameraRig cameraRig;

        public bool IsUberReady => trickyMeter >= maxTrickyMeter && !_isUberActive;
        public bool IsUberActive => _isUberActive;
        public bool HasInfiniteBoost => _infiniteBoostTimer > 0f;
        public int FilledSegments => Mathf.FloorToInt((trickyMeter / maxTrickyMeter) * totalSegments);
        public float MeterNormalized => Mathf.Clamp01(trickyMeter / maxTrickyMeter);

        public event Action<string> OnUberStarted;
        public event Action<string, int> OnUberCompleted;

        private static readonly string[] UberTrickNames =
        {
            "SUPERMAN BOARD-SLAP",
            "TRICKY HELICOPTER 900",
            "METEOR TAIL-WHIP",
            "ALPINE SKY-WALKER"
        };

        private SnowboardController _controller;
        private bool _isUberActive;
        private float _infiniteBoostTimer;
        private int _uberIndex;

        private void Awake()
        {
            _controller = GetComponent<SnowboardController>();
        }

        private void Update()
        {
            if (_infiniteBoostTimer > 0f)
            {
                _infiniteBoostTimer -= Time.deltaTime;
            }
        }

        public void AddTrickyCharge(float amount)
        {
            if (_isUberActive) return;
            trickyMeter = Mathf.Clamp(trickyMeter + amount, 0f, maxTrickyMeter);
        }

        public bool TryTriggerUberTrick()
        {
            if (!IsUberReady) return false;
            StartCoroutine(UberTrickRoutine());
            return true;
        }

        private IEnumerator UberTrickRoutine()
        {
            _isUberActive = true;
            trickyMeter = 0f;

            string trickName = UberTrickNames[_uberIndex % UberTrickNames.Length];
            _uberIndex++;

            // Pop rider high into the air if triggered on snow
            if (_controller != null && _controller.IsGrounded)
            {
                _controller.ExecuteJump(1.35f);
            }

            OnUberStarted?.Invoke(trickName);

            // Enter 0.35x dramatic slow-mo + swing-around camera zoom
            Time.timeScale = uberSlowMoScale;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;

            if (cameraRig != null)
            {
                cameraRig.SetUberOrbitMode(true);
            }

            float elapsed = 0f;
            Transform vis = _controller != null ? _controller.riderVisualRoot : null;
            bool animatorDriven = vis != null && vis.GetComponentInChildren<JettAnimatorBridge>() != null;

            while (elapsed < uberDurationRealtime)
            {
                elapsed += Time.unscaledDeltaTime;
                if (vis != null && !animatorDriven)
                {
                    // Dramatic stylized 720 board-whip spin during slow-mo
                    vis.Rotate(Vector3.up, 440f * Time.unscaledDeltaTime, Space.Self);
                    vis.Rotate(Vector3.forward, 220f * Time.unscaledDeltaTime, Space.Self);
                }
                yield return null;
            }

            // Restore normal time & camera
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            if (vis != null) vis.localRotation = Quaternion.identity;
            if (cameraRig != null) cameraRig.SetUberOrbitMode(false);

            _infiniteBoostTimer = infiniteBoostDuration;
            _isUberActive = false;

            if (_controller != null)
            {
                _controller.AwardTrick($"UBER: {trickName}", uberTrickPoints, 0f);
            }

            OnUberCompleted?.Invoke(trickName, uberTrickPoints);
        }

        private void OnDestroy()
        {
            // Safety reset in case scene reloads mid-Uber
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }
    }

    /// <summary>
    /// Smooth arcade chase camera that swings around and zooms in during 0.35x Uber Tricks.
    /// </summary>
    public class UberCameraRig : MonoBehaviour
    {
        public Transform target;
        public Vector3 normalOffset = new Vector3(0f, 2.45f, -5.8f);
        public Vector3 lookAheadOffset = new Vector3(0f, 1.2f, 8.5f);
        public float followSmooth = 8f;
        public float uberOrbitSpeed = 145f;
        public float uberOrbitRadius = 4.2f;
        public float uberHeight = 2.1f;

        private bool _uberOrbit;
        private float _orbitAngle;
        private bool _hasSnapped;

        public bool UberOrbitActive => _uberOrbit;

        public void SnapToChase()
        {
            if (target == null) return;
            transform.position = target.position + normalOffset;
            transform.LookAt(target.position + lookAheadOffset);
            _hasSnapped = true;
        }

        public void SetUberOrbitMode(bool active)
        {
            _uberOrbit = active;
            _orbitAngle = 180f;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            if (_uberOrbit)
            {
                _orbitAngle += uberOrbitSpeed * Time.unscaledDeltaTime;
                float rad = _orbitAngle * Mathf.Deg2Rad;
                Vector3 orbitOffset = new Vector3(Mathf.Sin(rad) * uberOrbitRadius, uberHeight, Mathf.Cos(rad) * uberOrbitRadius);
                transform.position = Vector3.Lerp(transform.position, target.position + orbitOffset, 10f * Time.unscaledDeltaTime);
                transform.LookAt(target.position + Vector3.up * 1.1f);
            }
            else
            {
                Vector3 desiredPos = target.position + normalOffset;
                if (!_hasSnapped)
                {
                    transform.position = desiredPos;
                    _hasSnapped = true;
                }
                else
                {
                    transform.position = Vector3.Lerp(transform.position, desiredPos, followSmooth * Time.deltaTime);
                }
                transform.LookAt(target.position + lookAheadOffset);
            }
        }
    }
}
