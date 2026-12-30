using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace AlpineShred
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
        public bool IsGrabbing => _isGrabbing || _grabPoseBlend > 0.05f;
        public float GrabPoseBlend => _grabPoseBlend;
        public bool GrabHeld => _isGrabbing;
        public bool IsAirborne => !_isGrounded && !_isGrinding;
        public bool IsBoosting => _uberSystem != null && _uberSystem.BoostBlend > 0.05f;
        public bool WantsBoost => _boostHeld;
        public float PredictedAirtime => _predictedAirtime;
        public int GrabKind => _grabKind;
        public float FlipProgress01 => _flipDuration <= 0.01f ? 0f : Mathf.Clamp01(_flipElapsed / _flipDuration);
        public bool IsFlipping => _flipActive;
        public bool IsSpinning => _spinActive;
        public bool IsWipingOut => _wipeoutTimer > 0f;
        public int LastLandedSpinDegrees { get; private set; }
        public float LastLandedPitchDegrees { get; private set; }
        public bool LastLandedUpright { get; private set; }
        public bool LastLandedWipeout { get; private set; }
        public int ActiveUberPose => _uberSystem != null && _uberSystem.IsUberActive ? _uberSystem.ActiveUberIndex : -1;
        public float UberPoseT => _uberSystem != null ? _uberSystem.UberPoseT : 0f;
        public bool BoardDetached => ActiveUberPose == 1 || ActiveUberPose == 2;
        public bool DemoDriving => _demoDriving;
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
        private RiderRagdoll _ragdoll;
        private Collider[] _ownColliders;
        private readonly RaycastHit[] _groundHits = new RaycastHit[16];

        private float _currentSpeed;
        private float _recoverRamp;
        private float _rawFlipError, _rawYawError;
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
        private bool _spinActive;
        private int _spinDir;
        private float _spinTarget;
        private float _spinElapsed;
        private float _spinDuration;
        private bool _flipActive;
        private int _flipDir;
        private float _flipTarget;
        private float _flipElapsed;
        private float _flipDuration;
        private int _grabKind;
        private float _predictedAirtime;
        private float _gravityScale = 1f;
        private float _uberGravityTimer;
        private float _wipeoutTimer;
        private bool _grabHeldAtLand;
        private bool _demoDriving;
        private float _demoSteer;
        private float _demoFlip;
        private bool _demoJumpHeld;
        private bool _demoBoostHeld;
        private bool _demoJumpPressed;
        private bool _demoJumpHeldPrev;
        private float _flipBuffer;
        private int _flipBufferDir;
        private bool _jumpHeldPrev;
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
        private float _grabPoseBlend;
        private float _airTime;
        private string _activeGrabName = "INDY GRAB";
        private bool _chargingJump;
        private float _jumpReleasedAgo = 99f;
        private KickerLaunch _pendingKicker;
        private bool _flipHeldThrough;
        private bool _flipCommitted;
        private bool _demoUberPressed;
        private bool _grabDirLatched;
        private float _noseTapWindow;
        private bool _spaceHeldFromGround;
        private bool _grabFromFreshAirPress;
        private float _grabHeldSeconds;
        private float _grabNameDelay;
        private bool _grabNameAnnounced;
        private int _announcedGrabKind;
        private readonly Collider[] _railHits = new Collider[8];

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
            _ragdoll = RiderRagdoll.Ensure(gameObject);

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
            FrameTimingProbe.Begin(FrameTimingProbe.SnowboardController);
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
            RecoverIfOffCourse();

            if (_wipeoutTimer > 0f) _wipeoutTimer -= Time.deltaTime;
            if (_uberGravityTimer > 0f)
            {
                _uberGravityTimer -= Time.deltaTime;
                if (_uberGravityTimer <= 0f) _gravityScale = 1f;
            }

            UpdateJumpAndAirInput();
            UpdateGrabBlend();
            UpdatePendingMeter();
            UpdateRiderVisualTilt();
            FrameTimingProbe.Begin(FrameTimingProbe.SnowParticles);
            UpdateSnowFX();
            FrameTimingProbe.End(FrameTimingProbe.SnowParticles);
            FrameTimingProbe.End(FrameTimingProbe.SnowboardController);
        }

        private void LateUpdate()
        {
            UpdateCarvePose();

            // Start-line idle is still 0 MPH. Pose Jett even if the bridge has not bound yet.
            BindVisualRoot();
            if (riderVisualRoot == null) return;
            if (_ragdoll != null && _ragdoll.PoseLocked) return;
            if (_shoveHandler != null && _shoveHandler.IsKnockedDown) return;

            if (_riderAnimator == null) _riderAnimator = riderVisualRoot.GetComponentInChildren<Animator>();
            if (_riderAnimator == null) return;
            JettAnimatorBridge.ApplySnowboardStance(_riderAnimator, _riderAnimator.transform, CarveTravelDirection);
        }

        private void FixedUpdate()
        {
            if (_ragdoll != null && _ragdoll.PoseLocked) return;

            if (_shoveHandler != null && _shoveHandler.IsKnockedDown)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 6f, 20f * Time.fixedDeltaTime);
                return;
            }

            if (_wipeoutTimer > 0f)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 8f, 18f * Time.fixedDeltaTime);
                Vector3 wipeVel = RiderPhysics.GetVelocity(_rb);
                wipeVel.z = _currentSpeed;
                wipeVel.x = Mathf.MoveTowards(wipeVel.x, 0f, 20f * Time.fixedDeltaTime);
                RiderPhysics.SetVelocity(_rb, wipeVel);
                CheckGround();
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
            float boostMul = _uberSystem != null ? _uberSystem.CurrentBoostMultiplier() : 1f;

            float targetSpeed = maxCarveSpeed;
            if (boostMul > 1.01f)
            {
                // Boost has to beat carve speed so the MPH jump is obvious.
                targetSpeed = Mathf.Max(maxCarveSpeed * boostMul, boostMaxSpeed);
            }
            if (_raceFinished) targetSpeed = 8f;

            // Carving gently sheds a tiny bit of speed while building snappy lateral grip
            float carveDrag = Mathf.Abs(steer) * 2.5f;
            float accel = acceleration;
            if (_recoverRamp > 0f) { _recoverRamp -= Time.fixedDeltaTime; accel = Mathf.Min(acceleration, 11f); }
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed - carveDrag, accel * Time.fixedDeltaTime);

            Vector3 vel = RiderPhysics.GetVelocity(_rb);
            vel.z = _currentSpeed;
            float targetLateral = steer * carveTurnSpeed;
            float lateralSmooth = _isGrounded ? 0.20f : 0.32f;
            _lateralVelocity = Mathf.SmoothDamp(_lateralVelocity, targetLateral, ref _lateralVelocityRate, lateralSmooth, Mathf.Infinity, Time.fixedDeltaTime);
            vel.x = _lateralVelocity;

            // Follow curved mountain rideable bounds (including Ice Cave split path)
            MountainCourse.GetRideableBounds(transform.position.z, out float minBoundX, out float maxBoundX);
            if (transform.position.x < minBoundX + 1.2f && vel.x < 0f)
            {
                vel.x = 0f;
                _lateralVelocity = 0f;
            }
            if (transform.position.x > maxBoundX - 1.2f && vel.x > 0f)
            {
                vel.x = 0f;
                _lateralVelocity = 0f;
            }

            // Halfpipe Canyon lip launch: carving high up a pipe wall launches cleanly back into the pipe
            float hpBlend = MountainCourse.HalfpipeBlend(transform.position.z);
            if (_isGrounded && _jumpLockTimer <= 0f && hpBlend > 0.55f)
            {
                float hpDx = transform.position.x - MountainCourse.GetMainCenterX(transform.position.z);
                if (Mathf.Abs(hpDx) >= MountainCourse.HalfpipeTotalHalfWidth - 3.6f && hpDx * vel.x > 3.5f)
                {
                    vel.y = Mathf.Clamp(Mathf.Abs(vel.x) * 0.25f + 9.0f, 12.0f, 14.5f);
                    vel.x = -Mathf.Sign(hpDx) * 9.0f;
                    _lateralVelocity = vel.x;
                    _isGrounded = false;
                    _jumpLockTimer = 0.24f;
                    _coyoteTimer = 0f;
                    _airTime = 0.05f;
                }
            }

            bool airborne = !_isGrounded || _jumpLockTimer > 0f;
            if (!airborne)
            {
                // Project grounded vertical velocity onto the real 3D downhill & halfpipe surface tangent
                MountainCourse.SampleSlopeDerivatives(transform.position.x, transform.position.z, out float dydx, out float dydz);
                float surfVelY = dydz * vel.z + dydx * vel.x;
                vel.y = surfVelY - 2.2f;
                float surfY = MountainCourse.SampleHeight(transform.position.x, transform.position.z);
                if (transform.position.y < surfY - 0.12f)
                {
                    Vector3 p = transform.position;
                    p.y = surfY + 0.05f;
                    transform.position = p;
                    if (_rb != null) _rb.position = p;
                }
            }
            if (airborne)
            {
                TrickTuning jumpTune = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
                float gravityScale = jumpTune.fallGravityScale;
                if (vel.y > jumpTune.apexVerticalSpeed) gravityScale = jumpTune.riseGravityScale;
                else if (vel.y > -jumpTune.apexVerticalSpeed) gravityScale = jumpTune.apexGravityScale;
                vel.y -= extraGravity * _gravityScale * gravityScale * Time.fixedDeltaTime;
                TrySnapToNearbyRail();
            }

            if (_rb != null && !_rb.isKinematic) RiderPhysics.SetVelocity(_rb, vel);
        }

        private void SampleInput()
        {
            _steerInput = ReadSteerInput();
            _airFlipInput = ReadAirFlipInput();
            _jumpHeld = ReadJumpHeld();
            _jumpPressed = ReadJumpPressed();
            _boostHeld = ReadBoostHeld();
            _shoveLeftPressed = ReadKeyDown(KeyCode.Q);
            _shoveRightPressed = false;
            _uberPressed = ReadKeyDown(KeyCode.E) || ReadKeyDown(KeyCode.F);
            if (_demoUberPressed)
            {
                _uberPressed = true;
                _demoUberPressed = false;
            }

            if (_demoDriving)
            {
                _steerInput = Mathf.Clamp(_demoSteer, -1f, 1f);
                _airFlipInput = Mathf.Clamp(_demoFlip, -1f, 1f);
                // Edge-detect against the previous demo hold, not the keyboard.
                // Comparing with the keyboard made every held demo frame look
                // like a fresh Space press, which switched every grab to Nose.
                _jumpPressed = _demoJumpHeld && !_demoJumpHeldPrev;
                _jumpHeld = _demoJumpHeld;
                _demoJumpHeldPrev = _demoJumpHeld;
                _boostHeld = _demoBoostHeld;
                if (_demoJumpPressed)
                {
                    _jumpPressed = true;
                    _demoJumpPressed = false;
                }
            }

            // Space owns Up/Down. Do not buffer a flip while the grab key is held
            // or while a grab direction is still waiting to be released.
            bool grabOwnsFlip = _jumpHeld || _isGrabbing || _grabDirLatched;
            if (!grabOwnsFlip && (Mathf.Abs(_airFlipInput) > 0.55f || FlipTapped()))
            {
                _flipBuffer = 0.28f;
                _flipBufferDir = FlipTappedDir() != 0 ? FlipTappedDir() : (_airFlipInput > 0f ? 1 : -1);
            }
            else if (grabOwnsFlip)
            {
                _flipBuffer = 0f;
            }
            else if (_flipBuffer > 0f)
            {
                _flipBuffer -= Time.deltaTime;
            }
        }

        public void SetDemoDriving(bool driving)
        {
            _demoDriving = driving;
            if (!driving)
            {
                _demoSteer = 0f;
                _demoFlip = 0f;
                _demoJumpHeld = false;
                _demoBoostHeld = false;
                _demoJumpPressed = false;
            }
        }

        public void SetDemoInput(float steer, float flip, bool jumpHeld, bool boostHeld, bool jumpPressed)
        {
            _demoDriving = true;
            _demoSteer = steer;
            _demoFlip = flip;
            _demoJumpHeld = jumpHeld;
            _demoBoostHeld = boostHeld;
            if (jumpPressed) _demoJumpPressed = true;
        }

        public const int DemoKickerIndex = 2;

        public void DemoRespawnIfNeeded()
        {
            float surfY = MountainCourse.SampleHeight(transform.position.x, transform.position.z);
            MountainCourse.GetRideableBounds(transform.position.z, out float minX, out float maxX);
            if (!_raceFinished && transform.position.z < MountainCourse.FinishZ - 20f && transform.position.z > -20f
                && transform.position.y > surfY - 6f && transform.position.x > minX - 8f && transform.position.x < maxX + 8f)
            {
                return;
            }
            DemoRespawnBeforeKicker();
        }

        public void DemoNudgeBack(float meters)
        {
            Vector3 pos = transform.position;
            pos.z -= Mathf.Abs(meters);
            pos.y = MountainCourse.SampleHeight(pos.x, pos.z) + 0.35f;
            transform.position = pos;
            if (_rb != null) _rb.position = pos;
        }

        public void ResetForAvalancheStart()
        {
            float startZ = 3f;
            float startX = MountainCourse.GetMainCenterX(startZ);
            float startY = MountainCourse.SampleHeight(startX, startZ) + 0.04f;
            ResetRiderToCourse(new Vector3(startX, startY, startZ));
            _raceTimer = 0f;
            _totalScore = 0;
            _comboMultiplier = 1;
            _currentSpeed = baseDownhillSpeed;
            if (_rb != null && !_rb.isKinematic)
            {
                MountainCourse.SampleSlopeDerivatives(startX, startZ, out _, out float dydz);
                RiderPhysics.SetVelocity(_rb, new Vector3(0f, dydz * baseDownhillSpeed, baseDownhillSpeed));
            }
        }

        public void DemoRespawnOpenSnow()
        {
            float z = 290f;
            float x = MountainCourse.GetMainCenterX(z) - 4f;
            float y = MountainCourse.SampleHeight(x, z) + 0.35f;
            Vector3 pos = new Vector3(x, y, z);
            ResetRiderToCourse(pos);
            _currentSpeed = 18f;
            MountainCourse.SampleSlopeDerivatives(x, z, out _, out float dydz);
            if (_rb != null) RiderPhysics.SetVelocity(_rb, new Vector3(0f, dydz * 18f, 18f));
        }

        public void DemoRespawnBeforeKicker()
        {
            int index = Mathf.Clamp(DemoKickerIndex, 0, AlpineDaylight.KickerZ.Length - 1);
            float spawnZ = AlpineDaylight.KickerZ[index] - 36f;
            float spawnX = AlpineDaylight.KickerX[index];
            float spawnY = MountainCourse.SampleHeight(spawnX, spawnZ) + 0.35f;
            ResetRiderToCourse(new Vector3(spawnX, spawnY, spawnZ));
        }

        public string NearestKickerName()
        {
            int best = 0;
            float bestDist = float.MaxValue;
            float z = transform.position.z;
            for (int i = 0; i < AlpineDaylight.KickerZ.Length; i++)
            {
                float dist = Mathf.Abs(AlpineDaylight.KickerZ[i] - z);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return "BigAirKicker_" + (best + 1);
        }

        private void RecoverIfOffCourse()
        {
            if (_ragdoll != null && _ragdoll.PoseLocked) return;
            Vector3 pos = transform.position;
            float surfY = MountainCourse.SampleHeight(pos.x, pos.z);
            MountainCourse.GetRideableBounds(pos.z, out float minX, out float maxX);
            bool off = pos.y < surfY - 8f || pos.z < -30f || pos.z > MountainCourse.CourseLength + 20f || pos.x < minX - 10f || pos.x > maxX + 10f;
            if (!off) return;
            float safeZ = Mathf.Clamp(pos.z, 12f, MountainCourse.FinishZ - 40f);
            float safeX = MountainCourse.GetMainCenterX(safeZ);
            ResetRiderToCourse(new Vector3(safeX, MountainCourse.SampleHeight(safeX, safeZ) + 0.4f, safeZ));
        }

        private void ResetRiderToCourse(Vector3 pos)
        {
            _raceFinished = false;
            transform.position = pos;
            transform.rotation = Quaternion.identity;
            if (_rb != null)
            {
                _rb.position = pos;
                _rb.rotation = Quaternion.identity;
                if (!_rb.isKinematic)
                {
                    RiderPhysics.SetVelocity(_rb, new Vector3(0f, 0f, baseDownhillSpeed));
                    _rb.angularVelocity = Vector3.zero;
                }
            }
            _currentSpeed = baseDownhillSpeed;
            _isGrounded = true;
            _coyoteTimer = coyoteTime;
            _jumpLockTimer = 0f;
            _pendingKicker = null;
            _chargingJump = false;
            _jumpCharge = 0f;
            _jumpQueued = false;
            ClearAirTrickState();
            _grabPoseBlend = 0f;
            _spaceHeldFromGround = false;
            _grabFromFreshAirPress = false;
            _grabHeldSeconds = 0f;
            _wipeoutTimer = 0f;
            _recoverRamp = 0f;
            _carveYawDegrees = 0f;
            _carveBankDegrees = 0f;
            _airTime = 0f;
            if (_uberSystem != null) _uberSystem.ResetActiveUberForRespawn();
            if (_ragdoll != null) _ragdoll.CancelAndReset();
            TrickyTime.RestoreGameplay();
        }

        public RiderRagdoll Ragdoll => _ragdoll;

        public void ForceCrash(RiderCrashType type)
        {
            StartRagdoll(type, Vector3.zero, RiderPhysics.GetVelocity(_rb).magnitude);
        }

        public void NotifyRagdollRecovered(float speed)
        {
            _currentSpeed = speed;
            _isGrounded = true;
            _isGrinding = false;
            _wipeoutTimer = 0f;
            _recoverRamp = 2.5f;
            _lateralVelocity = _lateralVelocityRate = 0f;
            _carveYawDegrees = _carveBankDegrees = _carveYawRate = _carveBankRate = 0f;
            _jumpCharge = 0f; _chargingJump = false; _jumpQueued = false; _pendingKicker = null;
            _airTime = 0f;
            ClearAirTrickState();
            _grabPoseBlend = 0f;
            if (riderVisualRoot != null) { riderVisualRoot.localRotation = Quaternion.identity; riderVisualRoot.localPosition = Vector3.zero; }
            float recSurfY = MountainCourse.SampleHeight(transform.position.x, transform.position.z);
            MountainCourse.GetRideableBounds(transform.position.z, out float rMinX, out float rMaxX);
            if (transform.position.y < recSurfY - 6f || transform.position.z > MountainCourse.CourseLength + 20f || transform.position.x < rMinX - 8f || transform.position.x > rMaxX + 8f)
            {
                RecoverIfOffCourse();
            }
        }

        public void StartRagdoll(RiderCrashType type, Vector3 impulse, float impact)
        {
            if (_ragdoll == null) _ragdoll = RiderRagdoll.Ensure(gameObject);
            if (_ragdoll == null || _ragdoll.IsActive) return;
            _ragdoll.BeginCrash(type, impulse, impact);
        }

        public RiderCrashType ClassifyCrash(bool obstacle, bool shove)
        {
            Vector3 travel = CarveTravelDirection;
            Vector3 boardForward = transform.forward;
            if (riderVisualRoot != null)
            {
                Transform board = riderVisualRoot.Find("Board");
                if (board == null)
                {
                    Renderer[] renderers = riderVisualRoot.GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null && renderers[i].name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            board = renderers[i].transform;
                            break;
                        }
                    }
                }
                if (board != null) boardForward = BoardLengthDirection(board, travel);
            }
            float yaw = Vector3.SignedAngle(travel, boardForward, Vector3.up);
            if (yaw > 90f) yaw -= 180f;
            if (yaw < -90f) yaw += 180f;
            Transform body = riderVisualRoot != null ? riderVisualRoot : transform;
            float pitch = Vector3.SignedAngle(Vector3.up, body.up, body.right);
            float roll = Mathf.Abs(Vector3.SignedAngle(Vector3.up, body.up, body.forward));
            if (_riderAnimator != null)
            {
                Transform hips = _riderAnimator.GetBoneTransform(HumanBodyBones.Hips);
                Transform head = _riderAnimator.GetBoneTransform(HumanBodyBones.Head);
                if (hips != null && head != null)
                {
                    Vector3 torso = head.position - hips.position;
                    pitch = Vector3.SignedAngle(Vector3.up, torso, body.right);
                    roll = Vector3.Angle(Vector3.up, torso);
                }
            }
            return RiderRagdoll.Classify(RiderPhysics.GetVelocity(_rb), yaw, pitch, roll, obstacle, shove, IsAirborne || _airTime > 0.05f);
        }

        private static Vector3 BoardLengthDirection(Transform board, Vector3 travel)
        {
            Renderer renderer = board.GetComponent<Renderer>();
            if (renderer == null) renderer = board.GetComponentInChildren<Renderer>();
            if (renderer == null) return board.forward;
            Vector3 size = renderer.localBounds.size;
            int axis = 0;
            if (Mathf.Abs(size.y) > Mathf.Abs(size.x) && Mathf.Abs(size.y) >= Mathf.Abs(size.z)) axis = 1;
            else if (Mathf.Abs(size.z) > Mathf.Abs(size.x) && Mathf.Abs(size.z) >= Mathf.Abs(size.y)) axis = 2;
            Vector3 local = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            Vector3 world = renderer.transform.TransformDirection(local);
            world.y = 0f;
            if (world.sqrMagnitude < 0.0004f) return travel;
            world.Normalize();
            return world;
        }

        public void SetDemoUberPressed()
        {
            _demoDriving = true;
            _demoUberPressed = true;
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

        private bool FlipTapped()
        {
            return ReadKeyDown(KeyCode.W) || ReadKeyDown(KeyCode.S) || ReadKeyDown(KeyCode.UpArrow) || ReadKeyDown(KeyCode.DownArrow);
        }

        private int FlipTappedDir()
        {
            if (ReadKeyDown(KeyCode.W) || ReadKeyDown(KeyCode.UpArrow)) return 1;
            if (ReadKeyDown(KeyCode.S) || ReadKeyDown(KeyCode.DownArrow)) return -1;
            return 0;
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
                case KeyCode.T: mapped = Key.T; break;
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

            // Catch fast downhill landings that pass through the short ground ray.
            Vector3 groundPos = transform.position;
            float terrainY = MountainCourse.SampleHeight(groundPos.x, groundPos.z);
            if (_rb != null && !_rb.isKinematic && groundPos.y < terrainY - 0.05f &&
                RiderPhysics.GetVelocity(_rb).y <= 0f &&
                groundPos.z >= -30f && groundPos.z <= MountainCourse.CourseLength + 60f)
            {
                groundPos.y = terrainY + 0.01f;
                transform.position = groundPos;
                _rb.position = groundPos;
                _isGrounded = true;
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
                UpdatePredictedAirtime();
                AssistLandingAlignment();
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

            bool airborneForTricks = IsAirborne || _jumpLockTimer > 0f;
            if (!jumpHeld && _wasJumpHeld) _jumpReleasedAgo = 0f;
            else _jumpReleasedAgo += Time.deltaTime;

            if (!airborneForTricks && CanStartJump())
            {
                // Hold Space on the snow to charge. Release pops the ollie.
                // The same charge feeds a kicker when it is released on the lip.
                if (jumpHeld) _spaceHeldFromGround = true;
                if (jumpHeld)
                {
                    _chargingJump = true;
                    _jumpCharge = Mathf.Min(jumpChargeTime, _jumpCharge + Time.deltaTime);
                }
                else if (_chargingJump && _wasJumpHeld && !_jumpConsumedForThisHold && _pendingKicker == null)
                {
                    QueueJump(_jumpCharge);
                    _jumpConsumedForThisHold = true;
                    _chargingJump = false;
                    _jumpCharge = 0f;
                }
                else if (!jumpHeld)
                {
                    _chargingJump = false;
                    if (_jumpReleasedAgo > 0.2f) _jumpCharge = 0f;
                }

                TryLaunchPendingKicker();
            }
            else if (airborneForTricks)
            {
                // Mid-air: A/D spin, W/S flip, Space holds a grab.
                // Coyote/jump-lock must not send Space back into the jump path.
                if (_uberSystem == null || !_uberSystem.IsUberActive)
                {
                    UpdateAirTricks();
                }

                if (_noseTapWindow > 0f) _noseTapWindow -= Time.deltaTime;

                // A late grab release still lands. Wipeouts stay for unfinished
                // flips and bad spin angles.
                if (_isGrabbing && _predictedAirtime < 0.2f)
                {
                    _isGrabbing = false;
                    _noseTapWindow = 0f;
                    _grabFromFreshAirPress = false;
                }

                // A Space hold that began as the ollie becomes a grab once airborne.
                // A fresh Space press in the air also starts the grab.
                // The Nose window opens only after a fresh mid-air grab that was
                // held long enough to see. Releasing the takeoff hold never opens it.
                if (jumpHeld || _jumpPressed)
                {
                    if (!_isGrabbing)
                    {
                        bool freshAirPress = _jumpPressed && !_spaceHeldFromGround;
                        BeginGrab();
                        _grabFromFreshAirPress = freshAirPress;
                        _grabHeldSeconds = 0f;
                        if (freshAirPress && _noseTapWindow > 0f)
                        {
                            _grabKind = 6;
                            _activeGrabName = "NOSE GRAB";
                            _grabNameAnnounced = true;
                            _announcedGrabKind = 6;
                            OnGrabStarted?.Invoke(_activeGrabName);
                            _noseTapWindow = 0f;
                            _grabFromFreshAirPress = false;
                        }
                    }
                    else if (_grabKind != 6)
                    {
                        // Direction can arrive after the grab starts. Keep the
                        // named grab matched to the held steer or flip.
                        SelectGrabFromInput();
                    }
                    _grabDuration += Time.deltaTime;
                    _grabHeldSeconds += Time.deltaTime;
                }
                else if (_isGrabbing)
                {
                    bool visibleGrab = _grabHeldSeconds > 0.12f || _grabPoseBlend > 0.5f;
                    _isGrabbing = false;
                    if (_grabFromFreshAirPress && visibleGrab) _noseTapWindow = 0.3f;
                    else _noseTapWindow = 0f;
                    _grabFromFreshAirPress = false;
                    LatchGrabDirection();
                }

                if (!jumpHeld) _spaceHeldFromGround = false;
                AnnounceGrabWhenNamed();
            }

            _jumpHeldPrev = jumpHeld;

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

            TrickTuning jumpTune = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            float chargeT = Mathf.Clamp01(charge / jumpChargeTime);
            float jumpImpulse = (jumpTune.ollieLaunchSpeed + jumpTune.ollieChargeBonus * chargeT) * kickerBonus;

            Vector3 vel = RiderPhysics.GetVelocity(_rb);
            vel.y = jumpImpulse;
            RiderPhysics.SetVelocity(_rb, vel);

            _isGrounded = false;
            _coyoteTimer = 0f;
            _jumpCharge = 0f;
            _airYawAccum = 0f;
            _airPitchAccum = 0f;
            _grabDuration = 0f;
            _isGrabbing = false;
            _grabKind = 0;
            _airTime = 0f;
            _takeoffGrace = 0.12f;
            _jumpLockTimer = jumpGroundIgnoreTime;
            _airNosePitchDegrees = 12f;
            _grabDirLatched = false;
            _noseTapWindow = 0f;
            _spaceHeldFromGround = _jumpHeld;
            _grabFromFreshAirPress = false;
            _grabHeldSeconds = 0f;
            ResetTrickMotion();
        }

        private void ResolveAirLanding()
        {
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            if (_isGrabbing && _predictedAirtime < 0.2f) _isGrabbing = false;
            _grabHeldAtLand = _isGrabbing;
            int landedSpin = Mathf.RoundToInt(Mathf.Abs(_airYawAccum) / 180f) * 180;
            LastLandedSpinDegrees = landedSpin;
            LastLandedPitchDegrees = Mathf.Abs(_airPitchAccum);
            // Judge the rotation the rider actually arrived with.
            _rawFlipError = AngleToNearest(_airPitchAccum, 360f);
            _rawYawError = AngleToNearest(_airYawAccum, 180f);
            bool uber = _uberSystem != null && _uberSystem.IsUberActive;
            if (!uber && (_rawFlipError > BadFlipDegrees || _rawYawError > BadYawDegrees))
            {
                TrickSelfCheck.Append("INFO badlanding flipErr=" + _rawFlipError.ToString("0") + " yawErr=" + _rawYawError.ToString("0"));
                LastLandedUpright = false;
                LastLandedWipeout = true;
                BeginWipeout("WIPEOUT!");
                ClearAirTrickState();
                return;
            }
            FinishOpenTricks();
            if (landedSpin >= 180)
            {
                TrickSelfCheck.Append("PASS SPIN deg=" + landedSpin);
            }

            float yawError = AngleToNearest(_airYawAccum, 180f);
            float flipError = AngleToNearest(_airPitchAccum, 360f);
            float boardYaw = 0f;
            if (riderVisualRoot != null)
            {
                boardYaw = Mathf.Abs(Vector3.SignedAngle(CarveTravelDirection, riderVisualRoot.forward, Vector3.up));
                if (boardYaw > 90f) boardYaw = 180f - boardYaw;
            }
            bool badFlipRelease = !_flipCommitted && !_flipHeldThrough && (_flipActive || flipError > tuning.sloppyTilt);
            if (_flipCommitted && flipError < 40f) badFlipRelease = false;
            int quality = 0; // 0 clean, 1 sloppy, 2 wipeout
            // Wipeout only for a grab still held at touchdown, or a flip released mid-rotation.
            bool unfinishedSpin = Mathf.Abs(_airYawAccum) > 25f && yawError > 25f;
            bool unfinishedFlip = Mathf.Abs(_airPitchAccum) > 25f && flipError > 25f;
            bool sideways = boardYaw > 28f;
            if (_grabHeldAtLand || badFlipRelease || yawError > tuning.sloppyYaw || unfinishedSpin || unfinishedFlip || sideways)
            {
                quality = 2;
            }
            else if (yawError > tuning.cleanYaw || flipError > tuning.cleanTilt)
            {
                quality = 1;
            }

            LastLandedUpright = quality < 2 && flipError <= tuning.cleanTilt && yawError <= tuning.cleanYaw;
            LastLandedWipeout = quality == 2;

            if (riderVisualRoot != null && !HasJettAnimator())
            {
                riderVisualRoot.localRotation = Quaternion.identity;
            }

            if (_uberSystem != null && _uberSystem.IsUberActive)
            {
                _uberSystem.NotifyUberLanded(quality < 2);
                if (quality == 0)
                {
                    AwardTrick("UBER " + _uberSystem.ActiveUberName + "  CLEAN", 4000, 0f);
                    _currentSpeed = Mathf.Min(boostMaxSpeed * 1.2f, _currentSpeed + 10f);
                }
                else
                {
                    BeginWipeout("UBER MISSED");
                }
                ClearAirTrickState();
                return;
            }

            if (quality == 2)
            {
                BeginWipeout("WIPEOUT!");
                ClearAirTrickState();
                return;
            }

            string label = BuildTrickLabel();
            float meter = ComputeAirMeter(tuning);
            bool didTrick = meter > 0.1f || label.Length > 0;
            if (didTrick)
            {
                if (quality == 0) label = (label.Length > 0 ? label + "  " : "") + "CLEAN";
                else label = (label.Length > 0 ? label + "  " : "") + "SLOPPY";

                float awarded = meter;
                if (_uberSystem != null)
                {
                    awarded = _uberSystem.AwardLandedTrick(label, meter, quality == 0);
                }
                int pts = Mathf.RoundToInt(awarded * 100f);
                AwardTrick(label.Trim(), pts, 0f);
                if (quality == 1)
                {
                    _currentSpeed *= 1f - tuning.sloppySpeedLoss;
                }
                else
                {
                    _currentSpeed = Mathf.Min(boostMaxSpeed, _currentSpeed + 3f);
                }
            }
            else if (_airTime >= 0.25f)
            {
                float plain = tuning.plainJumpPoints * Mathf.Clamp01(_airTime / Mathf.Max(0.2f, tuning.plainJumpAirtime));
                if (_uberSystem != null) _uberSystem.AwardLandedTrick("OLLIE", plain, quality == 0);
            }

            ClearAirTrickState();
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
            if (_railCooldown > 0f || RiderPhysics.GetVelocity(_rb).y > 4f) return;

            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, railSnapRadius, _railHits);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = _railHits[i];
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
            RiderPhysics.SetVelocity(_rb, Vector3.zero);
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
            Vector3 railDir = _activeRail.forward;
            float railSlope = railDir.y / Mathf.Max(0.001f, railDir.z);
            nextPos.y = railPos.y + (nextPos.z - railPos.z) * railSlope + 0.95f;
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
                StartRagdoll(RiderCrashType.ObstacleHit, transform.right * 2f, 8f);
                return;
            }

            // Clean dismount at end of rail
            if (nextPos.z > railPos.z + halfLen * Mathf.Max(0.001f, _activeRail.forward.z))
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
            RiderPhysics.SetVelocity(_rb, new Vector3(0f, clean ? 5f : 1f, grindSpeed));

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
                targetBank = -steer * 26f;
            }

            float dt = Time.deltaTime;
            _carveYawDegrees = Mathf.SmoothDamp(_carveYawDegrees, targetYaw, ref _carveYawRate, 0.14f, Mathf.Infinity, dt);
            _carveBankDegrees = Mathf.SmoothDamp(_carveBankDegrees, targetBank, ref _carveBankRate, 0.14f, Mathf.Infinity, dt);

            float targetNose = 0f;
            if (IsAirborne && _rb != null && RiderPhysics.GetVelocity(_rb).y > 0.35f) targetNose = 12f;
            _airNosePitchDegrees = Mathf.MoveTowards(_airNosePitchDegrees, targetNose, 48f * dt);
        }

        private void UpdateSnowFX()
        {
            if (snowSprayFX != null)
            {
                var emission = snowSprayFX.emission;
                bool spraying = _isGrounded && !_isGrinding && _currentSpeed > 10f && (_ragdoll == null || !_ragdoll.PoseLocked);
                float carveIntensity = Mathf.Abs(_steerInput);
                float spray = spraying ? Mathf.Lerp(18f, 95f, carveIntensity) : 0f;
                if (IsBoosting) spray = Mathf.Max(spray, 70f);
                emission.rateOverTime = spray;
            }

            if (boostTrailFX != null)
            {
                var em = boostTrailFX.emission;
                bool boostActive = IsBoosting;
                em.rateOverTime = boostActive ? 64f : 0f;
            }
        }

        private bool HasJettAnimator()
        {
            if (_jettAnimatorCached) return _hasJettAnimator;
            _hasJettAnimator = riderVisualRoot != null && riderVisualRoot.GetComponentInChildren<JettAnimatorBridge>() != null;
            _jettAnimatorCached = riderVisualRoot != null;
            return _hasJettAnimator;
        }

        private void UpdateAirTricks()
        {
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            float dt = Time.deltaTime;
            float steer = _steerInput;
            float flip = _airFlipInput;
            // Space owns the direction keys from the first held frame through
            // release and back to neutral. They choose the grab only.
            if (_isGrabbing || _jumpHeld || _jumpPressed)
            {
                LatchGrabDirection();
                steer = 0f;
                flip = 0f;
            }
            else if (_grabDirLatched)
            {
                // A direction used to pick a grab must return to neutral
                // before it can drive spin or flip.
                if (Mathf.Abs(_steerInput) < 0.25f && Mathf.Abs(_airFlipInput) < 0.25f)
                {
                    _grabDirLatched = false;
                }
                else
                {
                    steer = 0f;
                    flip = 0f;
                }
            }

            if (!_spinActive && Mathf.Abs(steer) > 0.55f)
            {
                _spinActive = true;
                _spinDir = steer > 0f ? 1 : -1;
                _spinTarget = _spinDir * 180f;
                _spinElapsed = 0f;
                _spinDuration = tuning.spin180Seconds;
            }
            else if (_spinActive && Mathf.Abs(steer) > 0.55f && Mathf.Sign(steer) == _spinDir && _predictedAirtime > 0.3f)
            {
                float absTarget = Mathf.Abs(_spinTarget);
                if (absTarget < 359f && _spinElapsed >= _spinDuration * 0.85f)
                {
                    _spinTarget = _spinDir * 360f;
                    _spinDuration = tuning.spin360Seconds;
                }
                else if (absTarget < 539f && absTarget >= 359f && _spinElapsed >= _spinDuration * 0.85f)
                {
                    _spinTarget = _spinDir * 540f;
                    _spinDuration = tuning.spin540Seconds;
                }
                else if (absTarget < 719f && absTarget >= 539f && _spinElapsed >= _spinDuration * 0.85f && _predictedAirtime > 0.7f)
                {
                    _spinTarget = _spinDir * 720f;
                    _spinDuration = tuning.spin720Seconds;
                }
            }
            else if (_spinActive && Mathf.Abs(steer) < 0.25f && !_isGrabbing)
            {
                float nearest = Mathf.Round(_airYawAccum / 180f) * 180f;
                if (Mathf.Abs(nearest) < 1f) nearest = _spinDir * 180f;
                _spinTarget = nearest;
            }

            if (_spinActive)
            {
                _spinElapsed += dt;
                float speed = Mathf.Abs(_spinTarget) / Mathf.Max(0.08f, _spinDuration);
                _airYawAccum = Mathf.MoveTowards(_airYawAccum, _spinTarget, speed * dt);
                if (Mathf.Abs(_airYawAccum - _spinTarget) < 0.4f && Mathf.Abs(steer) < 0.25f)
                {
                    _spinActive = false;
                }
            }

            bool flipHeld = Mathf.Abs(flip) > 0.55f;
            bool flipBuffered = _flipBuffer > 0f && !_jumpHeld && !_isGrabbing && !_grabDirLatched;
            // Holding on after a finished flip only adds another when it can be completed.
            bool repeat = Mathf.Abs(_airPitchAccum) > 1f;
            if (repeat && !_flipActive && !flipHeld) _flipBuffer = 0f;
            bool roomForAnother = !repeat || (flipHeld && _predictedAirtime > 0.85f && Mathf.Abs(_airPitchAccum) < 540f);
            if (!_flipActive && (flipHeld || flipBuffered) && roomForAnother)
            {
                // A tap commits a full 360. The rider does not need to keep holding.
                _flipActive = true;
                _flipDir = flipHeld ? (flip > 0f ? 1 : -1) : _flipBufferDir;
                if (_flipDir == 0) _flipDir = 1;
                _flipTarget = _flipDir * 360f;
                if (Mathf.Abs(_airPitchAccum) > 1f) _flipTarget = _airPitchAccum + _flipDir * 360f;
                _flipElapsed = 0f;
                float air = _predictedAirtime > 0.2f ? _predictedAirtime : Mathf.Max(0.7f, _airTime + 0.45f);
                // Readable pace: one turn across most of a normal kicker, and
                // still finished before the snow.
                _flipDuration = Mathf.Clamp(air * 0.70f, 0.62f, Mathf.Max(0.70f, air - 0.16f));
                if (repeat) _flipDuration = Mathf.Clamp(air * 0.62f, 0.62f, 1.05f);
                _flipHeldThrough = true;
                _flipCommitted = true;
                _flipBuffer = 0f;
                TrickSelfCheck.BeginFlip(this);
            }

            if (_flipActive)
            {
                _flipElapsed += dt;
                float speed = 360f / Mathf.Max(0.08f, _flipDuration);
                _airPitchAccum = Mathf.MoveTowards(_airPitchAccum, _flipTarget, speed * dt);
                if (_jumpHeld || _isGrabbing)
                {
                    // A grab holds the flip at the turn already started. It does not add another.
                    float cap = _flipDir >= 0 ? 360f : -360f;
                    if (_flipDir >= 0 && _airPitchAccum > cap) _airPitchAccum = cap;
                    if (_flipDir < 0 && _airPitchAccum < cap) _airPitchAccum = cap;
                    if (Mathf.Abs(_flipTarget) > 360f) _flipTarget = cap;
                }
                TrickSelfCheck.SampleFlip(this);
                if (Mathf.Abs(_airPitchAccum - _flipTarget) < 0.4f)
                {
                    int turns = Mathf.RoundToInt(Mathf.Abs(_flipTarget) / 360f);
                    bool bigAir = (_airTime + _predictedAirtime) >= 2.4f || _predictedAirtime >= 1.4f;
                    if (flipHeld && !_isGrabbing && !_jumpHeld && !_grabDirLatched && bigAir && turns < 2 && _predictedAirtime > 0.85f && Mathf.Abs(_airPitchAccum) < 540f)
                    {
                        _flipTarget += _flipDir * 360f;
                        _flipElapsed = 0f;
                        _flipDuration = Mathf.Clamp(_predictedAirtime * 0.62f, 0.62f, 1.05f);
                    }
                    else
                    {
                        _flipActive = false;
                        _flipHeldThrough = true;
                    }
                }
            }
        }

        private void UpdateGrabBlend()
        {
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            float target = _isGrabbing ? 1f : 0f;
            float seconds = target > _grabPoseBlend ? tuning.grabBlendIn : tuning.grabBlendOut;
            _grabPoseBlend = Mathf.MoveTowards(_grabPoseBlend, target, Time.deltaTime / Mathf.Max(0.04f, seconds));
            if (!_isGrabbing && _grabPoseBlend <= 0.001f) _grabKind = 0;
        }

        private void TryLaunchPendingKicker()
        {
            if (_pendingKicker == null || _jumpLockTimer > 0f) return;
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            bool releasedOnLip = _jumpReleasedAgo <= tuning.kickerReleaseWindow;
            float chargeT = (_jumpHeld || releasedOnLip || _chargingJump) ? Mathf.Clamp01(_jumpCharge / jumpChargeTime) : 0f;
            float launch = _pendingKicker.launchSpeed + tuning.kickerChargeBonus * chargeT;
            float lip = _pendingKicker.lipHeight;

            Vector3 pos = transform.position;
            if (pos.y < lip) pos.y = lip;
            transform.position = pos;
            if (_rb != null) _rb.position = pos;

            Vector3 vel = RiderPhysics.GetVelocity(_rb);
            vel.y = launch;
            vel.z = _currentSpeed;
            RiderPhysics.SetVelocity(_rb, vel);

            _pendingKicker = null;
            _isGrounded = false;
            _coyoteTimer = 0f;
            _jumpCharge = 0f;
            _chargingJump = false;
            _jumpConsumedForThisHold = true;
            _airYawAccum = 0f;
            _airPitchAccum = 0f;
            _grabDuration = 0f;
            _isGrabbing = false;
            _grabKind = 0;
            _airTime = 0f;
            _takeoffGrace = 0.12f;
            _jumpLockTimer = jumpGroundIgnoreTime;
            _airNosePitchDegrees = 10f;
            _grabDirLatched = false;
            _noseTapWindow = 0f;
            _spaceHeldFromGround = _jumpHeld;
            _grabFromFreshAirPress = false;
            _grabHeldSeconds = 0f;
            ResetTrickMotion();
            UpdatePredictedAirtime();
        }

        private void BeginGrab()
        {
            _isGrabbing = true;
            SelectGrabFromInput();
            _grabNameDelay = 0.34f;
            _grabNameAnnounced = false;
            _announcedGrabKind = 0;
        }

        private void AnnounceGrabWhenNamed()
        {
            if (!_isGrabbing) return;
            _grabNameDelay -= Time.deltaTime;
            if (_grabNameDelay > 0f) return;
            // Neutral Indy waits until the direction window closes. A later
            // Mute, Nose, or Method must be the name that actually shows.
            if (_grabKind == 1 && _grabHeldSeconds < 0.34f) return;
            if (_grabNameAnnounced && _announcedGrabKind == _grabKind) return;
            _grabNameAnnounced = true;
            _announcedGrabKind = _grabKind;
            OnGrabStarted?.Invoke(_activeGrabName);
        }

        private void SelectGrabFromInput()
        {
            float steer = _steerInput;
            float flip = _airFlipInput;
            int kind = 1;
            string name = "INDY GRAB";
            if (flip > 0.45f)
            {
                kind = 4;
                name = "METHOD GRAB";
            }
            else if (flip < -0.45f)
            {
                kind = 5;
                name = "STALEFISH GRAB";
            }
            else if (steer < -0.35f)
            {
                kind = 2;
                name = "MUTE GRAB";
            }
            else if (steer > 0.35f)
            {
                kind = 3;
                name = "MELON GRAB";
            }

            if (kind != 1) LatchGrabDirection();
            if (kind == _grabKind && _isGrabbing) return;
            _grabKind = kind;
            _activeGrabName = name;
            if (_isGrabbing && _announcedGrabKind != kind)
            {
                _grabNameAnnounced = false;
                _grabNameDelay = 0.08f;
            }
        }

        private void LatchGrabDirection()
        {
            if (Mathf.Abs(_steerInput) > 0.35f || Mathf.Abs(_airFlipInput) > 0.45f)
            {
                _grabDirLatched = true;
            }
        }

        public bool GrabNameSettled => _grabNameAnnounced;

        public string GrabName
        {
            get { return string.IsNullOrEmpty(_activeGrabName) ? "INDY" : _activeGrabName.Replace(" GRAB", ""); }
        }

        private void FinishOpenTricks()
        {
            if (_spinActive)
            {
                _spinTarget = Mathf.Round(_airYawAccum / 180f) * 180f;
                _airYawAccum = _spinTarget;
                _spinActive = false;
            }
            if (_flipCommitted || (_flipActive && _flipHeldThrough))
            {
                float nearest = Mathf.Round(_airPitchAccum / 360f) * 360f;
                if (Mathf.Abs(nearest) < 1f) nearest = _flipDir * 360f;
                _airPitchAccum = nearest;
                _flipActive = false;
                TrickSelfCheck.EndFlip(this);
            }
        }

        private void ResetTrickMotion()
        {
            _spinActive = false;
            _flipActive = false;
            _spinTarget = 0f;
            _flipTarget = 0f;
            _spinElapsed = 0f;
            _flipElapsed = 0f;
        }

        private void ClearAirTrickState()
        {
            _airYawAccum = 0f;
            _airPitchAccum = 0f;
            _grabDuration = 0f;
            _isGrabbing = false;
            _grabKind = 0;
            _airNosePitchDegrees = 0f;
            _flipCommitted = false;
            _grabDirLatched = false;
            _noseTapWindow = 0f;
            _spaceHeldFromGround = _jumpHeld;
            _grabFromFreshAirPress = false;
            _grabHeldSeconds = 0f;
            ResetTrickMotion();
            if (_uberSystem != null) _uberSystem.SetPendingMeter(0f);
        }

        private string BuildTrickLabel()
        {
            string label = "";
            int spins = Mathf.RoundToInt(Mathf.Abs(_airYawAccum) / 180f) * 180;
            if (spins > 720) spins = 720;
            int flips = Mathf.RoundToInt(Mathf.Abs(_airPitchAccum) / 360f);
            if (flips >= 1) label += (_airPitchAccum >= 0f ? "FRONT FLIP " : "BACK FLIP ");
            if (spins >= 180) label += spins + " ";
            if (_grabDuration >= 0.2f) label += _activeGrabName;
            return label.Trim();
        }

        private float ComputeAirMeter(TrickTuning tuning)
        {
            float meter = 0f;
            int spins = Mathf.RoundToInt(Mathf.Abs(_airYawAccum) / 180f) * 180;
            if (spins > 720) spins = 720;
            int flips = Mathf.RoundToInt(Mathf.Abs(_airPitchAccum) / 360f);
            if (flips >= 1) meter += tuning.flipPoints * flips;
            if (spins >= 720) meter += tuning.spin540Points + 6f;
            else if (spins >= 540) meter += tuning.spin540Points;
            else if (spins >= 360) meter += tuning.spin360Points;
            else if (spins >= 180) meter += tuning.spin180Points;

            if (_grabDuration >= 0.2f)
            {
                bool hard = _grabKind == 5 || _grabKind == 6;
                float bas = hard ? tuning.grabHardBase : tuning.grabBasicBase;
                float max = hard ? tuning.grabHardMax : tuning.grabBasicMax;
                meter += Mathf.Min(max, bas + _grabDuration * tuning.grabHoldPerSecond);
            }

            if (meter < 0.1f && _airTime >= 0.25f)
            {
                meter = tuning.plainJumpPoints * Mathf.Clamp01(_airTime / Mathf.Max(0.2f, tuning.plainJumpAirtime));
            }

            return Mathf.Min(tuning.basicJumpCap, meter);
        }

        private void UpdatePendingMeter()
        {
            if (_uberSystem == null) return;
            if (!IsAirborne)
            {
                _uberSystem.SetPendingMeter(0f);
                return;
            }
            _uberSystem.SetPendingMeter(ComputeAirMeter(_uberSystem.tuningOrDefault));
        }

        private void UpdatePredictedAirtime()
        {
            _predictedAirtime = 0.4f;
            if (_rb == null) return;
            Vector3 p = transform.position;
            Vector3 v = RiderPhysics.GetVelocity(_rb);
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            // Simulate against the descending mountain surface instead of the old y = 0 plane.
            const float dt = 0.02f;
            float t = 0f;
            float previous = p.y - MountainCourse.SampleHeight(p.x, p.z);
            for (int i = 0; i < 400; i++)
            {
                float scale = v.y > tuning.apexVerticalSpeed ? tuning.riseGravityScale :
                    (v.y < -tuning.apexVerticalSpeed ? tuning.fallGravityScale : tuning.apexGravityScale);
                v.y -= (9.81f + extraGravity * _gravityScale * scale) * dt;
                p.y += v.y * dt;
                p.z += v.z * dt;
                p.x += v.x * dt;
                float relative = p.y - MountainCourse.SampleHeight(p.x, p.z);
                // Ground detection uses a ray beginning 0.6 m above the rider and ending 0.55 m below.
                if (v.y < 0f && relative <= 0f)
                {
                    float f = previous > relative ? Mathf.Clamp01(previous / (previous - relative)) : 1f;
                    _predictedAirtime = Mathf.Max(0.01f, t + dt * f);
                    return;
                }
                previous = relative;
                t += dt;
            }
            _predictedAirtime = t;
        }

        private void AssistLandingAlignment()
        {
            TrickTuning tuning = _uberSystem != null ? _uberSystem.tuningOrDefault : TrickTuning.RuntimeDefault;
            if (_predictedAirtime > tuning.landAssistSeconds) return;
            // Keep the grab pose until the last moment so a held Space stays visible in the air.
            float grabGrace = Mathf.Max(0.2f, tuning.grabReleaseGrace);
            if (_isGrabbing && _predictedAirtime <= grabGrace)
            {
                _isGrabbing = false;
                _noseTapWindow = 0f;
            }

            float yawTarget = Mathf.Round(_airYawAccum / 180f) * 180f;
            float pitchTarget = Mathf.Round(_airPitchAccum / 360f) * 360f;
            // Assist tidies near misses only; a rotation well short stays short.
            if (Mathf.Abs(yawTarget - _airYawAccum) < BadYawDegrees && !(_spinActive && Mathf.Abs(_steerInput) > 0.55f))
                _airYawAccum = Mathf.MoveTowards(_airYawAccum, yawTarget, tuning.landAssistDegrees * Time.fixedDeltaTime * 8f);
            if ((_flipHeldThrough || !_flipActive) && Mathf.Abs(pitchTarget - _airPitchAccum) < BadFlipDegrees)
            {
                _airPitchAccum = Mathf.MoveTowards(_airPitchAccum, pitchTarget, 420f * Time.fixedDeltaTime);
            }
        }

        private const float BadFlipDegrees = 70f;
        private const float BadYawDegrees = 55f;

        private static float AngleToNearest(float degrees, float step)
        {
            float nearest = Mathf.Round(degrees / step) * step;
            return Mathf.Abs(degrees - nearest);
        }

        private void BeginWipeout(string message)
        {
            _wipeoutTimer = (_uberSystem != null ? _uberSystem.tuningOrDefault.wipeoutRecoverSeconds : 1.2f);
            if (_uberSystem != null) _uberSystem.NotifyWipeout();
            OnWipeout?.Invoke(message);
            RiderCrashType type = ClassifyCrash(false, false);
            float yawError = AngleToNearest(_airYawAccum, 180f);
            float flipError = AngleToNearest(_airPitchAccum, 360f);
            if (Mathf.Abs(_airPitchAccum) > 40f && flipError > 25f)
            {
                // Where the head points at touchdown: forward dives, backward sits down.
                float lean = Mathf.DeltaAngle(0f, _airPitchAccum);
                type = lean > 0f ? RiderCrashType.NoseDive : RiderCrashType.ShortLanding;
            }
            else if (Mathf.Abs(_airYawAccum) > 30f && yawError > 25f)
            {
                float lean = Mathf.DeltaAngle(0f, _airYawAccum);
                type = lean < 0f ? RiderCrashType.HeelCatch : RiderCrashType.ToeCatch;
            }
            StartRagdoll(type, Vector3.zero, RiderPhysics.GetVelocity(_rb).magnitude);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || _ragdoll != null && _ragdoll.IsActive) return;
            if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.55f) return;
            Collider hit = collision.collider;
            if (hit == null || hit.CompareTag("SnowGround") || hit.CompareTag("Kicker")) return;
            float speed = collision.relativeVelocity.magnitude;
            float need = _uberSystem != null ? _uberSystem.tuningOrDefault.ragdollImpactSpeed : 11f;
            if (speed < need) return;
            if (!RiderObstacle.IsObstacle(hit)) return;
            StartRagdoll(RiderCrashType.ObstacleHit, collision.relativeVelocity * 0.15f, speed);
        }

        public void BeginUberAir(float gravityScale, float seconds)
        {
            _gravityScale = Mathf.Clamp(gravityScale, 0.2f, 1f);
            _uberGravityTimer = seconds;
            _isGrabbing = false;
            _grabKind = 0;
        }

        public void EndUberAir(bool landedClean)
        {
            _gravityScale = 1f;
            _uberGravityTimer = 0f;
            if (landedClean)
            {
                _currentSpeed = Mathf.Min(boostMaxSpeed * 1.25f, _currentSpeed + 12f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_ragdoll != null && _ragdoll.PoseLocked) return;
            if (other.CompareTag("Kicker"))
            {
                KickerLaunch kicker = other.GetComponent<KickerLaunch>();
                if (kicker == null) kicker = other.GetComponentInParent<KickerLaunch>();
                _pendingKicker = kicker;
                TryLaunchPendingKicker();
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
