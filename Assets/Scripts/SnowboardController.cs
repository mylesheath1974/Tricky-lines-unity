using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace TrickyLines
{
    /// <summary>
    /// SSX Tricky-inspired arcade snowboard controller:
    /// responsive edge carving, boost tuck, jump charge/pop, mid-air spin/flip/grab,
    /// magnetic rail grind snap & balance, and snow spray FX.
    /// Supports both iPhone MobileTouchHUD inputs and keyboard/gamepad testing in Editor.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class SnowboardController : MonoBehaviour
    {
        [Header("Downhill Carving & Speed")]
        public float baseDownhillSpeed = 24f;
        public float maxCarveSpeed = 38f;
        public float boostMaxSpeed = 48f;
        public float acceleration = 18f;
        public float carveTurnSpeed = 22f;
        public float carveTiltAngle = 28f;
        public float slopeHalfWidth = 22f;

        [Header("Jump & Mid-Air Tricks")]
        public float minJumpForce = 10.5f;
        public float maxJumpForce = 16.5f;
        public float jumpChargeTime = 0.65f;
        public float coyoteTime = 0.14f;
        public float jumpGroundIgnoreTime = 0.18f;
        public float airSpinSpeed = 320f;
        public float airFlipSpeed = 250f;
        public float extraGravity = 22f;

        [Header("Rail Grind")]
        public float railSnapRadius = 2.4f;
        public float grindSpeed = 30f;
        public float grindBalanceDrift = 0.85f;
        public float grindBalanceControl = 2.2f;

        [Header("Visuals & FX")]
        public Transform riderVisualRoot;
        public ParticleSystem snowSprayFX;
        public ParticleSystem boostTrailFX;

        // Public state for HUD & Camera
        public float CurrentSpeedMph => _currentSpeed * 2.23694f;
        public bool IsGrounded => _isGrounded;
        public bool IsGrinding => _isGrinding;
        public bool IsGrabbing => _isGrabbing;
        public bool IsAirborne => !_isGrounded && !_isGrinding;
        public bool IsBoosting => _boostHeld || (_uberSystem != null && _uberSystem.HasInfiniteBoost);
        public float CurrentSteerInput => _steerInput;
        public float CarveYawDegrees => _carveYawDegrees;
        public float CarveBankDegrees => _carveBankDegrees;
        public float AirYawAccum => _airYawAccum;
        public float AirPitchAccum => _airPitchAccum;
        public float AirNosePitchDegrees => _airNosePitchDegrees;
        public Vector3 CarveTravelDirection
        {
            get
            {
                Vector3 travel = transform.forward;
                travel.y = 0f;
                if (travel.sqrMagnitude < 0.0004f) travel = Vector3.forward;
                travel.Normalize();
                float yaw = _carveYawDegrees;
                if (IsAirborne) yaw += _airYawAccum;
                return Quaternion.AngleAxis(yaw, Vector3.up) * travel;
            }
        }
        public float JumpChargeNormalized => Mathf.Clamp01(_jumpCharge / jumpChargeTime);
        public float GrindBalance => _grindBalance; // -1..+1
        public float DistanceDownSlope => transform.position.z;
        public int TotalScore => _totalScore;
        public int ComboMultiplier => _comboMultiplier;
        public bool RaceFinished => _raceFinished;
        public float RaceTimer => _raceTimer;

        // Events for HUD & UberTrickSystem
        public event Action<string, int, float> OnTrickLanded; // (trickName, points, trickyGain)
        public event Action<string> OnWipeout;
        public event Action<int> OnCheckpointPassed;
        public event Action<float> OnRaceFinished;
        public event Action<int> OnShoveStarted;
        public event Action OnShoveHit;
        public event Action<float> OnLanded;
        public event Action<string> OnGrabStarted;
        public event Action OnGrindStarted;
        public float AirTime => _airTime;
        public bool IsBigAir => IsAirborne && _airTime >= 0.45f;

        // Touch / External input overrides (wired by MobileTouchHUD)
        [HideInInspector] public float touchSteerInput;
        [HideInInspector] public bool touchJumpHeld;
        [HideInInspector] public bool touchBoostHeld;

        private Rigidbody _rb;
        private UberTrickSystem _uberSystem;
        private RagdollShoveHandler _shoveHandler;
        private Collider[] _ownColliders;
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];

        private float _currentSpeed;
        private bool _isGrounded = true;
        private bool _groundChecked;
        private float _coyoteTimer;
        private float _jumpCharge;
        private bool _wasJumpHeld;
        private bool _jumpConsumedForThisHold;
        private bool _jumpQueued;
        private float _queuedJumpCharge;
        private float _jumpLockTimer;

        private float _steerInput;
        private float _airFlipInput;
        private bool _jumpHeld;
        private bool _jumpPressed;
        private bool _boostHeld;
        private bool _shoveLeftPressed;
        private bool _shoveRightPressed;
        private bool _uberPressed;

        // Mid-air tracking
        private float _airYawAccum;
        private float _airPitchAccum;
        private float _carveYawDegrees;
        private float _carveBankDegrees;
        private float _carveYawRate;
        private float _carveBankRate;
        private float _lateralVelocity;
        private float _lateralVelocityRate;
        private float _takeoffGrace;
        private float _airNosePitchDegrees;
        private bool _isGrabbing;
        private float _grabDuration;
        private float _airTime;
        private string _activeGrabName = "INDY GRAB";

        // Rail grind state
        private bool _isGrinding;
        private Transform _activeRail;
        private float _grindBalance;
        private float _grindDuration;
        private float _railCooldown;

        // Score & Race
        private int _totalScore;
        private int _comboMultiplier = 1;
        private float _comboResetTimer;
        private bool _raceFinished;
        private float _raceTimer;

        private bool _jettAnimatorCached;
        private bool _hasJettAnimator;
        private Animator _riderAnimator;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _uberSystem = GetComponent<UberTrickSystem>();
            _shoveHandler = GetComponent<RagdollShoveHandler>();

            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.mass = 75f;
            _rb.useGravity = true;
            _currentSpeed = baseDownhillSpeed * 0.5f;
            CacheOwnColliders();
            BindVisualRoot();
        }

        private void CacheOwnColliders()
        {
            _ownColliders = GetComponentsInChildren<Collider>(true);
        }

        private void BindVisualRoot()
        {
            if (riderVisualRoot == null)
            {
                Transform found = transform.Find("RiderVisualRoot");
                if (found != null) riderVisualRoot = found;
            }

            if (riderVisualRoot != null && _riderAnimator == null)
            {
                _riderAnimator = riderVisualRoot.GetComponentInChildren<Animator>();
            }
        }

        private void Start()
        {
            // The first Update runs before the first FixedUpdate. Until that ground
            // check, Jett must not be treated as airborne or the bridge leaves
            // Carve_Flow for Jump_Indy_Grab while the rivals stay in the ride clip.
            CacheOwnColliders();
            CheckGround();
        }

        private void Update()
        {
            SampleInput();

            if (!_raceFinished)
            {
                _raceTimer += Time.deltaTime;
            }

            if (_railCooldown > 0f) _railCooldown -= Time.deltaTime;

            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= Time.deltaTime;
                if (_comboResetTimer <= 0f) _comboMultiplier = 1;
            }

            if (IsAirborne) _airTime += Time.deltaTime;
            else if (_isGrounded || _isGrinding) _airTime = 0f;

            if (_takeoffGrace > 0f) _takeoffGrace -= Time.deltaTime;
            if (_jumpLockTimer > 0f) _jumpLockTimer -= Time.deltaTime;

            if (_shoveLeftPressed) TriggerShove(-1);
            if (_shoveRightPressed) TriggerShove(1);
            if (_uberPressed && _uberSystem != null) _uberSystem.TryTriggerUberTrick();

            UpdateJumpAndAirInput();
            UpdateRiderVisualTilt();
            UpdateSnowFX();
        }

        private void LateUpdate()
        {
            UpdateCarvePose();

            // Start-line idle is still 0 MPH. Pose Jett even if the bridge has not bound yet.
            BindVisualRoot();
            if (riderVisualRoot == null) return;
            if (_shoveHandler != null && _shoveHandler.IsKnockedDown) return;

            if (_riderAnimator == null) _riderAnimator = riderVisualRoot.GetComponentInChildren<Animator>();
            if (_riderAnimator == null) return;
            JettAnimatorBridge.ApplySnowboardStance(_riderAnimator, _riderAnimator.transform, CarveTravelDirection);
        }

        private void FixedUpdate()
        {
            if (_shoveHandler != null && _shoveHandler.IsKnockedDown)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 6f, 20f * Time.fixedDeltaTime);
                return;
            }

            CheckGround();
            ConsumeQueuedJump();

            if (_isGrinding)
            {
                UpdateRailGrindPhysics();
                return;
            }

            float steer = _steerInput;
            bool boosting = _boostHeld || (_uberSystem != null && _uberSystem.HasInfiniteBoost);

            float targetSpeed = boosting ? boostMaxSpeed : maxCarveSpeed;
            if (_raceFinished) targetSpeed = 8f;

            // Carving gently sheds a tiny bit of speed while building snappy lateral grip
            float carveDrag = Mathf.Abs(steer) * 2.5f;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed - carveDrag, acceleration * Time.fixedDeltaTime);

            Vector3 vel = _rb.velocity;
            vel.z = _currentSpeed;
            float targetLateral = steer * carveTurnSpeed;
            float lateralSmooth = _isGrounded ? 0.20f : 0.32f;
            _lateralVelocity = Mathf.SmoothDamp(_lateralVelocity, targetLateral, ref _lateralVelocityRate, lateralSmooth, Mathf.Infinity, Time.fixedDeltaTime);
            vel.x = _lateralVelocity;

            // Keep riders on the groomed run. Invisible berm guardrails are the hard stop.
            if (transform.position.x < -slopeHalfWidth && vel.x < 0f)
            {
                vel.x = 0f;
                _lateralVelocity = 0f;
            }
            if (transform.position.x > slopeHalfWidth && vel.x > 0f)
            {
                vel.x = 0f;
                _lateralVelocity = 0f;
            }

            bool airborne = !_isGrounded || _jumpLockTimer > 0f;
            if (airborne)
            {
                vel.y -= extraGravity * Time.fixedDeltaTime;
                TrySnapToNearbyRail();
            }

            _rb.velocity = vel;
        }

        private void SampleInput()
        {
            _steerInput = ReadSteerInput();
            _airFlipInput = ReadAirFlipInput();
            _jumpHeld = ReadJumpHeld();
            _jumpPressed = ReadJumpPressed();
            _boostHeld = ReadBoostHeld();
            _shoveLeftPressed = ReadKeyDown(KeyCode.Q);
            _shoveRightPressed = ReadKeyDown(KeyCode.E);
            _uberPressed = ReadKeyDown(KeyCode.F);
        }

        private float ReadSteerInput()
        {
            float kb = ReadAxisRawHorizontal();
            float keys = 0f;
            if (ReadKey(KeyCode.A) || ReadKey(KeyCode.LeftArrow)) keys -= 1f;
            if (ReadKey(KeyCode.D) || ReadKey(KeyCode.RightArrow)) keys += 1f;
            if (Mathf.Abs(keys) > 0.01f) kb = keys;
            return Mathf.Clamp(kb + touchSteerInput, -1f, 1f);
        }

        private float ReadAirFlipInput()
        {
            float kb = ReadAxisRawVertical();
            float keys = 0f;
            if (ReadKey(KeyCode.W) || ReadKey(KeyCode.UpArrow)) keys += 1f;
            if (ReadKey(KeyCode.S) || ReadKey(KeyCode.DownArrow)) keys -= 1f;
            if (Mathf.Abs(keys) > 0.01f) kb = keys;
            return Mathf.Clamp(kb, -1f, 1f);
        }

        private bool ReadJumpHeld()
        {
            return ReadKey(KeyCode.Space) || touchJumpHeld;
        }

        private bool ReadJumpPressed()
        {
            bool keyboard = ReadKeyDown(KeyCode.Space);
            bool touch = touchJumpHeld && !_wasJumpHeld;
            return keyboard || touch;
        }

        private bool ReadBoostHeld()
        {
            return ReadKey(KeyCode.LeftShift) || ReadKey(KeyCode.RightShift) || touchBoostHeld;
        }

        private static float ReadAxisRawHorizontal()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetAxisRaw("Horizontal");
#else
            return 0f;
#endif
        }

        private static float ReadAxisRawVertical()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetAxisRaw("Vertical");
#else
            return 0f;
#endif
        }

        private static bool ReadKey(KeyCode key)
        {
            bool held = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            held |= Input.GetKey(key);
#endif
#if ENABLE_INPUT_SYSTEM
            held |= ReadInputSystemKey(key, false);
#endif
            return held;
        }

        private static bool ReadKeyDown(KeyCode key)
        {
            bool down = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            down |= Input.GetKeyDown(key);
#endif
#if ENABLE_INPUT_SYSTEM
            down |= ReadInputSystemKey(key, true);
#endif
            return down;
        }

#if ENABLE_INPUT_SYSTEM
        private static bool ReadInputSystemKey(KeyCode key, bool pressedThisFrame)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return false;

            Key mapped;
            switch (key)
            {
                case KeyCode.Space: mapped = Key.Space; break;
                case KeyCode.A: mapped = Key.A; break;
                case KeyCode.D: mapped = Key.D; break;
                case KeyCode.W: mapped = Key.W; break;
                case KeyCode.S: mapped = Key.S; break;
                case KeyCode.Q: mapped = Key.Q; break;
                case KeyCode.E: mapped = Key.E; break;
                case KeyCode.F: mapped = Key.F; break;
                case KeyCode.LeftArrow: mapped = Key.LeftArrow; break;
                case KeyCode.RightArrow: mapped = Key.RightArrow; break;
                case KeyCode.UpArrow: mapped = Key.UpArrow; break;
                case KeyCode.DownArrow: mapped = Key.DownArrow; break;
                case KeyCode.LeftShift: mapped = Key.LeftShift; break;
                case KeyCode.RightShift: mapped = Key.RightShift; break;
                default: return false;
            }

            UnityEngine.InputSystem.Controls.KeyControl control = keyboard[mapped];
            if (control == null) return false;
            return pressedThisFrame ? control.wasPressedThisFrame : control.isPressed;
        }
#endif

        private void CheckGround()
        {
            _groundChecked = true;
            bool prevGrounded = _isGrounded;

            if (_jumpLockTimer > 0f)
            {
                _isGrounded = false;
                _coyoteTimer = 0f;
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 0.6f;
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 1.15f, ~0, QueryTriggerInteraction.Ignore);
            _isGrounded = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _groundHits[i].collider;
                if (hit == null || IsOwnCollider(hit)) continue;
                _isGrounded = true;
                break;
            }

            if (_isGrounded)
            {
                _coyoteTimer = coyoteTime;
                if (!prevGrounded)
                {
                    float landedAir = _airTime;
                    ResolveAirLanding();
                    OnLanded?.Invoke(landedAir);
                    _airTime = 0f;
                }
            }
            else
            {
                _coyoteTimer -= Time.fixedDeltaTime;
            }
        }

        private bool IsOwnCollider(Collider hit)
        {
            if (hit == null) return false;
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) return true;
            if (_ownColliders == null) return false;
            for (int i = 0; i < _ownColliders.Length; i++)
            {
                if (_ownColliders[i] == hit) return true;
            }
            return false;
        }

        private bool CanStartJump()
        {
            if (_jumpLockTimer > 0f) return false;
            return !_groundChecked || _isGrounded || _coyoteTimer > 0f || _isGrinding;
        }

        private void UpdateJumpAndAirInput()
        {
            bool jumpHeld = _jumpHeld;

            if (CanStartJump())
            {
                bool startJump = _jumpPressed || (jumpHeld && !_wasJumpHeld);
                if (startJump && !_jumpConsumedForThisHold)
                {
                    // A tap must ollie immediately. Charge stays at 0 so the pop
                    // uses minJumpForce; holding after takeoff becomes a grab.
                    QueueJump(0f);
                    _jumpConsumedForThisHold = true;
                }
            }
            else
            {
                // Mid-air: spin with horizontal steer, grab while holding Jump button!
                float steer = _steerInput;
                float vInput = _airFlipInput;

                float yawDelta = 0f;
                float pitchDelta = 0f;
                if (_takeoffGrace <= 0f)
                {
                    yawDelta = steer * airSpinSpeed * Time.deltaTime;
                    pitchDelta = vInput * airFlipSpeed * Time.deltaTime;
                }

                _airYawAccum += yawDelta;
                _airPitchAccum += pitchDelta;

                if (riderVisualRoot != null && !HasJettAnimator())
                {
                    riderVisualRoot.Rotate(Vector3.up, yawDelta, Space.Self);
                    riderVisualRoot.Rotate(Vector3.right, pitchDelta, Space.Self);
                }

                if (jumpHeld)
                {
                    if (!_isGrabbing)
                    {
                        _isGrabbing = true;
                        _activeGrabName = steer < -0.25f ? "METHOD GRAB" : (steer > 0.25f ? "TAIL GRAB" : "INDY GRAB");
                        OnGrabStarted?.Invoke(_activeGrabName);
                    }
                    _grabDuration += Time.deltaTime;
                }
                else
                {
                    _isGrabbing = false;
                }
            }

            if (!jumpHeld) _jumpConsumedForThisHold = false;
            _wasJumpHeld = jumpHeld;
        }

        private void QueueJump(float charge)
        {
            _jumpQueued = true;
            _queuedJumpCharge = charge;
        }

        private void ConsumeQueuedJump()
        {
            if (!_jumpQueued) return;
            _jumpQueued = false;
            ExecuteJump(1f, _queuedJumpCharge);
        }

        public void ExecuteJump(float kickerBonus = 1f)
        {
            ExecuteJump(kickerBonus, _jumpCharge);
        }

        private void ExecuteJump(float kickerBonus, float charge)
        {
            if (_isGrinding)
            {
                FinishRailGrind(true);
            }

            float chargeT = Mathf.Clamp01(charge / jumpChargeTime);
            float jumpImpulse = Mathf.Lerp(minJumpForce, maxJumpForce, chargeT) * kickerBonus;

            Vector3 vel = _rb.velocity;
            vel.y = jumpImpulse;
            _rb.velocity = vel;

            _isGrounded = false;
            _coyoteTimer = 0f;
            _jumpCharge = 0f;
            _airYawAccum = 0f;
            _airPitchAccum = 0f;
            _grabDuration = 0f;
            _isGrabbing = false;
            _airTime = 0f;
            _takeoffGrace = 0.12f;
            _jumpLockTimer = jumpGroundIgnoreTime;
            _airNosePitchDegrees = 12f;
        }

        private void ResolveAirLanding()
        {
            float absSpin = Mathf.Abs(_airYawAccum);
            float absFlip = Mathf.Abs(_airPitchAccum);
            int spins = Mathf.FloorToInt((absSpin + 60f) / 180f) * 180;
            int flips = Mathf.FloorToInt((absFlip + 60f) / 360f);

            // Reset visual orientation smoothly back to slope alignment
            if (riderVisualRoot != null && !HasJettAnimator())
            {
                riderVisualRoot.localRotation = Quaternion.identity;
            }

            bool didTrick = spins >= 180 || flips >= 1 || _grabDuration >= 0.25f;
            if (didTrick)
            {
                string label = "";
                int pts = 0;
                float trickyGain = 0f;

                if (flips >= 1)
                {
                    label += flips > 1 ? $"{flips}X FLIP " : "BACKFLIP ";
                    pts += flips * 1800;
                    trickyGain += flips * 22f;
                }
                if (spins >= 180)
                {
                    label += $"{spins} ";
                    pts += (spins / 180) * 650;
                    trickyGain += (spins / 180) * 10f;
                }
                if (_grabDuration >= 0.25f)
                {
                    label += _activeGrabName;
                    pts += Mathf.RoundToInt(_grabDuration * 1200f);
                    trickyGain += Mathf.Min(20f, _grabDuration * 14f);
                }

                AwardTrick(label.Trim(), pts, trickyGain);
                _currentSpeed = Mathf.Min(boostMaxSpeed, _currentSpeed + 5f); // Landing boost!
            }

            _airYawAccum = 0f;
            _airPitchAccum = 0f;
            _grabDuration = 0f;
            _isGrabbing = false;
            _airNosePitchDegrees = 0f;
        }

        public void AwardTrick(string trickName, int basePoints, float trickyMeterGain)
        {
            int finalPoints = basePoints * _comboMultiplier;
            _totalScore += finalPoints;
            _comboMultiplier = Mathf.Min(8, _comboMultiplier + 1);
            _comboResetTimer = 5.5f;

            if (_uberSystem != null)
            {
                _uberSystem.AddTrickyCharge(trickyMeterGain);
            }

            OnTrickLanded?.Invoke(trickName, finalPoints, trickyMeterGain);
        }

        private void TrySnapToNearbyRail()
        {
            if (_railCooldown > 0f || _rb.velocity.y > 4f) return;

            Collider[] hits = Physics.OverlapSphere(transform.position, railSnapRadius);
            foreach (Collider hit in hits)
            {
                if (hit != null && hit.CompareTag("GrindRail"))
                {
                    StartRailGrind(hit.transform);
                    break;
                }
            }
        }

        private void StartRailGrind(Transform rail)
        {
            _isGrinding = true;
            _activeRail = rail;
            _grindBalance = UnityEngine.Random.Range(-0.18f, 0.18f);
            _grindDuration = 0f;
            OnGrindStarted?.Invoke();
            _rb.useGravity = false;
            _rb.velocity = Vector3.zero;
            if (riderVisualRoot != null)
            {
                riderVisualRoot.localRotation = HasJettAnimator()
                    ? Quaternion.identity
                    : Quaternion.Euler(0f, 90f, 0f); // Boardslide fallback when no clip is bound
            }
        }

        private void UpdateRailGrindPhysics()
        {
            if (_activeRail == null)
            {
                FinishRailGrind(false);
                return;
            }

            _grindDuration += Time.fixedDeltaTime;
            float steer = _steerInput;

            // Natural balance wobble + player counter-steer
            float wobbleDir = _grindBalance >= 0f ? 1f : -1f;
            _grindBalance += (wobbleDir * grindBalanceDrift + steer * grindBalanceControl) * Time.fixedDeltaTime;

            // Advance along rail Z
            Vector3 railPos = _activeRail.position;
            float halfLen = _activeRail.localScale.z * 0.5f;
            Vector3 nextPos = transform.position + Vector3.forward * (grindSpeed * Time.fixedDeltaTime);
            nextPos.x = railPos.x;
            nextPos.y = railPos.y + 0.95f;
            _rb.MovePosition(nextPos);

            if (riderVisualRoot != null)
            {
                riderVisualRoot.localRotation = HasJettAnimator()
                    ? Quaternion.Euler(0f, 0f, -_grindBalance * 18f)
                    : Quaternion.Euler(0f, 82f, -_grindBalance * 32f);
            }

            // Bail off rail if balance exceeds limit
            if (Mathf.Abs(_grindBalance) >= 1.0f)
            {
                FinishRailGrind(false);
                OnWipeout?.Invoke("RAIL BAIL!");
                return;
            }

            // Clean dismount at end of rail
            if (nextPos.z > railPos.z + halfLen)
            {
                FinishRailGrind(true);
            }
        }

        private void FinishRailGrind(bool clean)
        {
            _isGrinding = false;
            _activeRail = null;
            _railCooldown = 0.6f;
            _rb.useGravity = true;
            _rb.velocity = new Vector3(0f, clean ? 5f : 1f, grindSpeed);

            if (riderVisualRoot != null) riderVisualRoot.localRotation = Quaternion.identity;

            if (clean && _grindDuration >= 0.35f)
            {
                int pts = Mathf.RoundToInt(_grindDuration * 1400f);
                AwardTrick("50-50 BOARDSLIDE GRIND", pts, Mathf.Min(28f, _grindDuration * 16f));
            }
        }

        public void TriggerShove(int direction)
        {
            OnShoveStarted?.Invoke(direction);
            if (_shoveHandler != null)
            {
                bool hit = _shoveHandler.TryShoveRival(direction);
                if (hit)
                {
                    OnShoveHit?.Invoke();
                    AwardTrick(direction < 0 ? "LEFT SHOVE KNOCKDOWN" : "RIGHT SHOVE KNOCKDOWN", 900, 18f);
                }
            }
        }

        private void UpdateRiderVisualTilt()
        {
            if (riderVisualRoot == null || !_isGrounded || _isGrinding) return;

            float crouchY = -JumpChargeNormalized * 0.25f;
            riderVisualRoot.localPosition = Vector3.Lerp(riderVisualRoot.localPosition, new Vector3(0f, crouchY, 0f), 14f * Time.deltaTime);

            // The posed rider owns carve yaw and bank. Raw visual-root rotation
            // would fight that stance and slide the board sideways.
            if (HasJettAnimator())
            {
                riderVisualRoot.localRotation = Quaternion.identity;
                return;
            }

            float steer = _steerInput;
            float targetRoll = -steer * carveTiltAngle;
            Quaternion targetRot = Quaternion.Euler(0f, steer * 16f, targetRoll);
            riderVisualRoot.localRotation = Quaternion.Slerp(riderVisualRoot.localRotation, targetRot, 12f * Time.deltaTime);
        }

        private void UpdateCarvePose()
        {
            float steer = _steerInput;
            float targetYaw = 0f;
            float targetBank = 0f;
            if (_isGrounded && !_isGrinding)
            {
                targetYaw = steer * 34f;
                targetBank = -steer * 22f;
            }

            float dt = Time.deltaTime;
            _carveYawDegrees = Mathf.SmoothDamp(_carveYawDegrees, targetYaw, ref _carveYawRate, 0.14f, Mathf.Infinity, dt);
            _carveBankDegrees = Mathf.SmoothDamp(_carveBankDegrees, targetBank, ref _carveBankRate, 0.14f, Mathf.Infinity, dt);

            float targetNose = 0f;
            if (IsAirborne && _rb != null && _rb.velocity.y > 0.35f) targetNose = 12f;
            _airNosePitchDegrees = Mathf.MoveTowards(_airNosePitchDegrees, targetNose, 48f * dt);
        }

        private void UpdateSnowFX()
        {
            if (snowSprayFX != null)
            {
                var emission = snowSprayFX.emission;
                bool spraying = _isGrounded && !_isGrinding && _currentSpeed > 10f;
                float carveIntensity = Mathf.Abs(_steerInput);
                emission.rateOverTime = spraying ? Mathf.Lerp(18f, 95f, carveIntensity) : 0f;
            }

            if (boostTrailFX != null)
            {
                var em = boostTrailFX.emission;
                bool boostActive = IsBoosting;
                em.rateOverTime = boostActive ? 78f : 0f;
            }
        }

        private bool HasJettAnimator()
        {
            if (_jettAnimatorCached) return _hasJettAnimator;
            _hasJettAnimator = riderVisualRoot != null && riderVisualRoot.GetComponentInChildren<JettAnimatorBridge>() != null;
            _jettAnimatorCached = riderVisualRoot != null;
            return _hasJettAnimator;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Kicker"))
            {
                ExecuteJump(1.45f);
            }
            else if (other.CompareTag("Checkpoint"))
            {
                other.enabled = false;
                AwardTrick("CHECKPOINT BONUS", 1000, 12f);
                OnCheckpointPassed?.Invoke(_totalScore);
            }
            else if (other.CompareTag("FinishGate") && !_raceFinished)
            {
                _raceFinished = true;
                OnRaceFinished?.Invoke(_raceTimer);
            }
        }
    }
}
