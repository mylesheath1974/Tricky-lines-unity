using System.Collections.Generic;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Active ragdoll for Jett and the pack. Joints stay driven: strong while bracing,
    /// looser through the tumble, stronger again while getting up. Crash type comes
    /// from the rider's velocity, board angle, and impact.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class RiderRagdoll : MonoBehaviour
    {
        private const int MaxFullRagdolls = 3;
        private static readonly List<RiderRagdoll> Active = new List<RiderRagdoll>(8);

        public bool IsActive => _active;
        public bool IsBlending => _blendLeft > 0f;
        public bool PoseLocked => _active || _blendLeft > 0f;
        public bool UsingFullRig => _fullRig;
        public Transform Pelvis => _pelvis;
        public RiderCrashType CrashType => _crashType;
        public float LastRecoverSeconds { get; private set; }
        public float LastSlideMeters { get; private set; }
        public float LastFirstFrameJump { get; private set; }
        public float MaxBoneSpeed { get; private set; }
        public float MaxJointSeparation { get; private set; }
        public float LowestBoneAboveSnow { get; private set; }
        public float BoardToBoot { get; private set; }
        public float PeakImpact { get; private set; }
        public float PeakHeightGain { get; private set; }
        public float MaxTorsoTipDegrees { get; private set; }
        public float TorsoTiltSigned { get; private set; }
        public string FirstSnowContact { get; private set; }
        public float ClosestHandToSnow { get; private set; }
        public float MaxBlendBoardDrift { get; private set; }
        public float MaxFrameStep { get; private set; }
        public float CurrentBoneSpeed { get; private set; }
        public int RollCount { get; private set; }
        public bool SawNaN { get; private set; }
        public bool Recovered { get; private set; }
        public float DriveStrength => _driveStrength;

        private readonly List<Rigidbody> _bodies = new List<Rigidbody>(16);
        private readonly List<Collider> _colliders = new List<Collider>(16);
        private readonly List<ConfigurableJoint> _joints = new List<ConfigurableJoint>(16);
        private readonly List<Transform> _bones = new List<Transform>(16);
        private readonly List<Quaternion> _restLocal = new List<Quaternion>(16);
        private readonly List<Quaternion> _blendFrom = new List<Quaternion>(16);
        private readonly List<bool> _limb = new List<bool>(16);

        private Animator _animator;
        private Rigidbody _rootBody;
        private Collider _rootCollider;
        private Transform _board;
        private Rigidbody _boardBody;
        private Collider _boardCollider;
        private Transform _pelvis;
        private Rigidbody _pelvisBody;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private Transform _head;
        private Transform _leftHand;
        private Transform _rightHand;
        private bool _built;
        private bool _active;
        private bool _fullRig = true;
        private float _activeTime;
        private float _settleTime;
        private float _blendLeft;
        private float _blendDuration = 0.4f;
        private float _driveStrength = 1f;
        private float _rollAccum;
        private float _lastPelvisPitch;
        private Vector3 _lastPelvisSample;
        private Vector3 _crashOrigin;
        private Vector3 _pelvisBefore;
        private Vector3 _crashVelocity;
        private Vector3 _fallDir = Vector3.forward;
        private bool _awaitingFirstStep;
        private bool _rootWasKinematic;
        private bool _rootDetectCollisions = true;
        private bool _playerHitSlowMo;
        private TrickTuning _tuning;
        private RiderCrashFx _fx;
#if UNITY_6000_0_OR_NEWER
        private PhysicsMaterial _slideMat;
        private PhysicsMaterial _digMat;
#else
        private PhysicMaterial _slideMat;
        private PhysicMaterial _digMat;
#endif

        public static RiderRagdoll Ensure(GameObject rider)
        {
            if (rider == null) return null;
            RiderRagdoll ragdoll = rider.GetComponent<RiderRagdoll>();
            if (ragdoll == null) ragdoll = rider.AddComponent<RiderRagdoll>();
            return ragdoll;
        }

        public static RiderCrashType Classify(Vector3 velocity, float boardYawVsTravel, float bodyPitch, float bodyRoll, bool obstacle, bool shove, bool airborneOrLanding)
        {
            if (shove) return RiderCrashType.Shove;
            if (obstacle) return RiderCrashType.ObstacleHit;
            float speed = velocity.magnitude;
            if (airborneOrLanding && bodyPitch > 35f) return RiderCrashType.NoseDive;
            if (airborneOrLanding && (bodyPitch < -20f || bodyRoll > 40f)) return RiderCrashType.ShortLanding;
            if (Mathf.Abs(boardYawVsTravel) > 28f && boardYawVsTravel < 0f) return RiderCrashType.HeelCatch;
            if (Mathf.Abs(boardYawVsTravel) > 28f) return RiderCrashType.ToeCatch;
            if (speed > 18f && bodyPitch > 18f) return RiderCrashType.NoseDive;
            if (bodyPitch < -8f) return RiderCrashType.HeelCatch;
            return RiderCrashType.ToeCatch;
        }

        private void Awake()
        {
            _rootBody = GetComponent<Rigidbody>();
            _rootCollider = GetComponent<Collider>();
            _animator = GetComponentInChildren<Animator>();
            SnowboardController player = GetComponent<SnowboardController>();
            UberTrickSystem uber = player != null ? player.GetComponent<UberTrickSystem>() : GetComponent<UberTrickSystem>();
            _tuning = uber != null ? uber.tuningOrDefault : TrickTuning.RuntimeDefault;
        }

        private void Start()
        {
            BuildIfNeeded();
            SetSimulating(false);
            _fx = RiderCrashFx.Ensure();
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        public void BeginCrash(RiderCrashType type, Vector3 impulse, float impact)
        {
            BuildIfNeeded();
            if (!_built || _active) return;

            _crashType = type;
            _pelvisBefore = _pelvis != null ? _pelvis.position : transform.position;
            _crashVelocity = RiderPhysics.GetVelocity(_rootBody);
            _crashOrigin = _pelvisBefore;
            _fallDir = _crashVelocity.sqrMagnitude > 0.2f ? _crashVelocity.normalized : transform.forward;
            _active = true;
            _activeTime = 0f;
            _settleTime = 0f;
            _blendLeft = 0f;
            _driveStrength = 1f;
            _rollAccum = 0f;
            _lastPelvisPitch = _pelvis != null ? _pelvis.eulerAngles.x : 0f;
            Recovered = false;
            SawNaN = false;
            MaxBoneSpeed = 0f;
            MaxJointSeparation = 0f;
            LowestBoneAboveSnow = 99f;
            BoardToBoot = 0f;
            PeakImpact = impact;
            PeakHeightGain = 0f;
            MaxTorsoTipDegrees = 0f;
            TorsoTiltSigned = 0f;
            FirstSnowContact = "";
            ClosestHandToSnow = 99f;
            MaxBlendBoardDrift = 0f;
            MaxFrameStep = 0f;
            _lastPelvisSample = _pelvisBefore;
            CurrentBoneSpeed = 0f;
            RollCount = 0;
            LastFirstFrameJump = 0f;
            LastSlideMeters = 0f;
            LastRecoverSeconds = 0f;
            _awaitingFirstStep = true;
            AssignRigBudget();

            if (_animator != null) _animator.enabled = false;
            if (_rootBody != null)
            {
                _rootWasKinematic = _rootBody.isKinematic;
                _rootDetectCollisions = _rootBody.detectCollisions;
                _rootBody.isKinematic = true;
                _rootBody.detectCollisions = false;
            }
            if (_rootCollider != null) _rootCollider.enabled = false;

            Vector3 spin = _rootBody != null ? _rootBody.angularVelocity : Vector3.zero;
            SetSimulating(true);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                if (body == null || body.isKinematic) continue;
                RiderPhysics.SetVelocity(body, _crashVelocity);
                body.angularVelocity = spin;
            }

            RebindJointsFromCurrentPose();
            FitBoardCollider();
            ApplyCrashImpulse(type, impulse);
            if (_pelvisBody != null) _crashVelocity = RiderPhysics.GetVelocity(_pelvisBody);
            if (_fx != null) _fx.Burst(_pelvisBefore, Mathf.Max(2f, impact));
            MaybePlayerSlowMo(impact);
        }

        private RiderCrashType _crashType;

        public void CancelAndReset()
        {
            if (!_built) return;
            _active = false;
            _blendLeft = 0f;
            _awaitingFirstStep = false;
            SetSimulating(false);
            RestoreRootBody();
            if (_animator != null) _animator.enabled = true;
            if (_fx != null) _fx.SetSlide(null, false);
            RestoreSlowMo();
            TrickyTime.RestoreGameplay();
        }

        public void SampleMetrics()
        {
            if (!_built) return;
            float snowY = SampleSnowY(_pelvis != null ? _pelvis.position : transform.position);
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                if (body == null) continue;
                Vector3 p = body.position;
                Vector3 v = RiderPhysics.GetVelocity(body);
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z))
                {
                    SawNaN = true;
                }
                if (!body.isKinematic)
                {
                    CurrentBoneSpeed = Mathf.Max(CurrentBoneSpeed, v.magnitude);
                    MaxBoneSpeed = Mathf.Max(MaxBoneSpeed, v.magnitude);
                }
                LowestBoneAboveSnow = Mathf.Min(LowestBoneAboveSnow, p.y - snowY);
            }

            if (_pelvis != null)
            {
                PeakHeightGain = Mathf.Max(PeakHeightGain, _pelvis.position.y - _crashOrigin.y);
            }
            if (_pelvis != null && _head != null)
            {
                Vector3 torso = _head.position - _pelvis.position;
                if (torso.sqrMagnitude > 0.0004f)
                {
                    MaxTorsoTipDegrees = Mathf.Max(MaxTorsoTipDegrees, Vector3.Angle(Vector3.up, torso));
                    Vector3 travel = _fallDir;
                    travel.y = 0f;
                    if (travel.sqrMagnitude > 0.0004f)
                    {
                        TorsoTiltSigned = Vector3.Dot(torso.normalized, travel.normalized);
                    }
                }
            }
            if (_pelvis != null)
            {
                float step = Vector3.Distance(_pelvis.position, _lastPelvisSample);
                if (_activeTime > 0.02f) MaxFrameStep = Mathf.Max(MaxFrameStep, step);
                _lastPelvisSample = _pelvis.position;
            }
            float snow = SampleSnowY(_pelvis != null ? _pelvis.position : transform.position);
            NoteHand(snow, _leftHand);
            NoteHand(snow, _rightHand);

            for (int i = 0; i < _joints.Count; i++)
            {
                ConfigurableJoint joint = _joints[i];
                if (joint == null || joint.connectedBody == null) continue;
                Vector3 a = joint.transform.TransformPoint(joint.anchor);
                Vector3 b = joint.connectedBody.transform.TransformPoint(joint.connectedAnchor);
                MaxJointSeparation = Mathf.Max(MaxJointSeparation, Vector3.Distance(a, b));
            }

            if (_active) BoardToBoot = Mathf.Max(BoardToBoot, MeasureBoardToBoot());
            if (_pelvis != null)
            {
                Vector3 slide = _pelvis.position - _crashOrigin;
                slide.y = 0f;
                LastSlideMeters = slide.magnitude;
                float pitch = _pelvis.eulerAngles.x;
                _rollAccum += Mathf.Abs(Mathf.DeltaAngle(_lastPelvisPitch, pitch));
                _lastPelvisPitch = pitch;
                RollCount = Mathf.FloorToInt(_rollAccum / 360f);
            }
        }

        private void FixedUpdate()
        {
            if (!_active) return;
            _activeTime += Time.fixedDeltaTime;
            AssignRigBudget();
            UpdateDrives();
            ApplyProtectivePose();
            UpdateBoardFriction();
            MaybeEdgeRetrip();
            CurrentBoneSpeed = 0f;
            SampleMetrics();
            ClampRunawayLaunch();

            if (_awaitingFirstStep && _pelvis != null)
            {
                Vector3 expected = _pelvisBefore + _crashVelocity * Time.fixedDeltaTime;
                LastFirstFrameJump = Mathf.Max(0f, Vector3.Distance(_pelvis.position, expected) - 0.08f);
                _awaitingFirstStep = false;
            }

            // Do not move the rider root while the bones are simulating under it.
            // Shifting the parent dragged the pelvis and launched the rider upward.
            if (!_fullRig) FollowCheapLimbs();
            SlowSlide();
            if (_fx != null) _fx.SetSlide(_pelvis, CurrentBoneSpeed > 2.5f);

            float speed = _crashVelocity.magnitude;
            float maxSeconds = speed > 16f
                ? (_tuning != null ? _tuning.ragdollBigSeconds : 3.2f)
                : (_tuning != null ? _tuning.ragdollSmallSeconds : 1.8f);
            float settleSpeed = _tuning != null ? _tuning.ragdollSettleSpeed : 1.6f;
            bool settled = CurrentBoneSpeed < settleSpeed && _activeTime > 0.4f;
            if (settled) _settleTime += Time.fixedDeltaTime;
            else _settleTime = 0f;

            float minSeconds = speed > 16f ? 2.4f : 1.4f;
            if (_activeTime >= maxSeconds || (_settleTime >= 0.25f && _activeTime >= minSeconds)) BeginRecovery();
        }

        private void LateUpdate()
        {
            if (_blendLeft <= 0f) return;
            _blendLeft -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(_blendLeft / Mathf.Max(0.05f, _blendDuration));
            // Get-up: hips first, then the ride pose.
            float eased = t * t * (3f - 2f * t);
            for (int i = 0; i < _bones.Count; i++)
            {
                if (_bones[i] == null) continue;
                _bones[i].localRotation = Quaternion.Slerp(_blendFrom[i], _bones[i].localRotation, eased);
            }
            if (_board != null && _leftFoot != null && _rightFoot != null)
            {
                Vector3 feet = (_leftFoot.position + _rightFoot.position) * 0.5f;
                MaxBlendBoardDrift = Mathf.Max(MaxBlendBoardDrift, Vector3.Distance(_board.position, feet));
                _board.position += feet - _board.position;
            }
            if (_blendLeft <= 0f)
            {
                Recovered = true;
                LastRecoverSeconds = _activeTime + _blendDuration;
                if (_fx != null) _fx.SetSlide(null, false);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            NotifyHit(collision);
        }

        public void NoteSnowContact(string boneName)
        {
            if (_active && string.IsNullOrEmpty(FirstSnowContact) && !string.IsNullOrEmpty(boneName))
            {
                FirstSnowContact = boneName;
            }
        }

        public void NotifyHit(Collision collision)
        {
            if (!_active && collision != null && collision.contactCount > 0 && collision.GetContact(0).normal.y <= 0.55f)
            {
                float speed = collision.relativeVelocity.magnitude;
                float need = _tuning != null ? _tuning.ragdollImpactSpeed : 11f;
                string n = collision.collider != null ? collision.collider.name : "";
                if (RiderObstacle.IsObstacle(collision.collider) && speed >= need)
                {
                    BeginCrash(RiderCrashType.ObstacleHit, collision.relativeVelocity * 0.12f, speed);
                }
            }
            if (!_active || collision == null) return;
            float impulse = collision.impulse.magnitude;
            if (impulse > PeakImpact) PeakImpact = impulse;
            if (collision.contactCount > 0 && string.IsNullOrEmpty(FirstSnowContact) && collision.GetContact(0).normal.y > 0.45f)
            {
                Collider self = collision.collider;
                FirstSnowContact = self != null ? self.name : "Body";
            }
            if (impulse < 2.5f || _fx == null || collision.contactCount <= 0) return;
            ContactPoint contact = collision.GetContact(0);
            _fx.Burst(contact.point, impulse);
        }

        private void BeginRecovery()
        {
            if (!_active) return;
            SampleMetrics();
            _active = false;
            LastRecoverSeconds = _activeTime;

            Vector3 pelvis = _pelvis != null ? _pelvis.position : transform.position;
            float snowY = SampleSnowY(pelvis);
            Vector3 stand = new Vector3(pelvis.x, snowY + 0.05f, pelvis.z);
            Vector3 face = _fallDir;
            face.y = 0f;
            if (face.sqrMagnitude < 0.01f) face = Vector3.forward;

            // Moving the root drags child rigidbodies. Keep the board and bones
            // where the crash left them, then blend up from that pose.
            Vector3[] worldPos = new Vector3[_bones.Count];
            Quaternion[] worldRot = new Quaternion[_bones.Count];
            for (int i = 0; i < _bones.Count; i++)
            {
                worldPos[i] = _bones[i] != null ? _bones[i].position : Vector3.zero;
                worldRot[i] = _bones[i] != null ? _bones[i].rotation : Quaternion.identity;
            }
            Vector3 boardPos = _board != null ? _board.position : Vector3.zero;
            Quaternion boardRot = _board != null ? _board.rotation : Quaternion.identity;

            transform.SetPositionAndRotation(stand, Quaternion.LookRotation(face.normalized, Vector3.up));
            if (_rootBody != null)
            {
                _rootBody.position = stand;
                _rootBody.rotation = transform.rotation;
            }
            for (int i = 0; i < _bones.Count; i++)
            {
                if (_bones[i] == null) continue;
                _bones[i].SetPositionAndRotation(worldPos[i], worldRot[i]);
                if (i < _bodies.Count && _bodies[i] != null)
                {
                    _bodies[i].position = worldPos[i];
                    _bodies[i].rotation = worldRot[i];
                }
            }
            if (_board != null)
            {
                _board.SetPositionAndRotation(boardPos, boardRot);
                if (_boardBody != null)
                {
                    _boardBody.position = boardPos;
                    _boardBody.rotation = boardRot;
                }
            }

            CaptureBlendPose();
            SetSimulating(false);
            RestoreRootBody();
            if (_animator != null) _animator.enabled = true;

            float recoverSpeed = 4f;
            if (_rootBody != null)
            {
                RiderPhysics.SetVelocity(_rootBody, new Vector3(0f, 0f, recoverSpeed));
                _rootBody.angularVelocity = Vector3.zero;
            }

            SnowboardController player = GetComponent<SnowboardController>();
            if (player != null) player.NotifyRagdollRecovered(recoverSpeed);
            PackRivalAI rival = GetComponent<PackRivalAI>();
            if (rival != null) rival.NotifyRagdollRecovered(recoverSpeed);

            _blendDuration = 1.0f;
            _blendLeft = _blendDuration;
            RestoreSlowMo();
            TrickyTime.RestoreGameplay();
            if (_fx != null) _fx.SetSlide(null, false);
        }

        private void ApplyCrashImpulse(RiderCrashType type, Vector3 impulse)
        {
            if (_pelvisBody == null) return;
            Vector3 travel = _fallDir;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.01f) travel = Vector3.forward;
            travel.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, travel).normalized;
            Vector3 vel = impulse.sqrMagnitude > 0.01f ? impulse : Vector3.zero;
            Vector3 torque = Vector3.zero;
            float speed = _crashVelocity.magnitude;
            switch (type)
            {
                case RiderCrashType.HeelCatch:
                    // Heel edge bites: whip backward onto the back and shoulders.
                    torque = -right * (2.2f + speed * 0.04f);
                    vel += -travel * 0.6f + Vector3.up * 0.4f;
                    break;
                case RiderCrashType.ToeCatch:
                    // Toe edge: slam forward onto hands, chest, and knees.
                    torque = right * (2.0f + speed * 0.035f);
                    vel += travel * 0.4f;
                    break;
                case RiderCrashType.ShortLanding:
                    torque = right * 0.8f + travel * 1.6f;
                    vel += Vector3.down * 1.2f;
                    CompressLegs();
                    break;
                case RiderCrashType.NoseDive:
                    torque = right * (speed > 22f ? 3.4f : 1.8f);
                    vel += travel * 1.1f;
                    break;
                case RiderCrashType.ObstacleHit:
                    torque = Vector3.up * (impulse.x >= 0f ? 3.2f : -3.2f);
                    vel += -travel * 2.4f + right * Mathf.Sign(impulse.x == 0f ? 1f : impulse.x) * 1.4f;
                    break;
                case RiderCrashType.Shove:
                    Vector3 away = impulse.sqrMagnitude > 0.01f ? impulse.normalized : right;
                    away.y = 0f;
                    torque = Vector3.Cross(Vector3.up, away) * 2.4f;
                    vel += away * 1.6f;
                    break;
            }
            _pelvisBody.AddForce(vel, ForceMode.VelocityChange);
            _pelvisBody.AddTorque(torque, ForceMode.VelocityChange);
        }

        private void CompressLegs()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_bodies[i] == null || _bones[i] == null) continue;
                if (_bones[i].name.IndexOf("Leg", System.StringComparison.OrdinalIgnoreCase) < 0
                    && _bones[i].name.IndexOf("Shin", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                RiderPhysics.SetVelocity(_bodies[i], RiderPhysics.GetVelocity(_bodies[i]) + Vector3.down * 1.4f);
            }
        }

        private void RebindJointsFromCurrentPose()
        {
            for (int i = 0; i < _joints.Count; i++)
            {
                ConfigurableJoint joint = _joints[i];
                if (joint == null || joint.connectedBody == null) continue;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero;
                joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(joint.transform.position);
                joint.targetRotation = Quaternion.identity;
            }
            for (int i = 0; i < _bones.Count; i++)
            {
                if (_bones[i] != null && i < _restLocal.Count) _restLocal[i] = _bones[i].localRotation;
            }
        }

        private void FitBoardCollider()
        {
            if (_board == null) return;
            Renderer renderer = _board.GetComponent<Renderer>();
            if (renderer == null) renderer = _board.GetComponentInChildren<Renderer>();
            BoxCollider box = _boardCollider as BoxCollider;
            if (box == null) box = _board.GetComponent<BoxCollider>();
            if (renderer == null || box == null) return;
            Bounds local = renderer.localBounds;
            if (renderer.transform != _board)
            {
                box.center = _board.InverseTransformPoint(renderer.transform.TransformPoint(local.center));
                Vector3 size = renderer.transform.TransformVector(local.size);
                size = _board.InverseTransformVector(size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            else
            {
                box.center = local.center;
                box.size = local.size;
            }
            _boardCollider = box;
        }

        private Vector3 BoardDeckNormal()
        {
            if (_board == null) return Vector3.up;
            Renderer renderer = _board.GetComponent<Renderer>();
            if (renderer == null) renderer = _board.GetComponentInChildren<Renderer>();
            if (renderer == null) return _board.up;
            Vector3 size = renderer.localBounds.size;
            int thin = 0;
            if (Mathf.Abs(size.y) < Mathf.Abs(size.x) && Mathf.Abs(size.y) <= Mathf.Abs(size.z)) thin = 1;
            else if (Mathf.Abs(size.z) < Mathf.Abs(size.x) && Mathf.Abs(size.z) <= Mathf.Abs(size.y)) thin = 2;
            Vector3 axis = thin == 0 ? Vector3.right : thin == 1 ? Vector3.up : Vector3.forward;
            Vector3 normal = renderer.transform.TransformDirection(axis);
            if (Vector3.Dot(normal, Vector3.up) < 0f) normal = -normal;
            return normal.sqrMagnitude > 0.0004f ? normal.normalized : Vector3.up;
        }

        private void NoteHand(float snowY, Transform hand)
        {
            if (hand == null) return;
            ClosestHandToSnow = Mathf.Min(ClosestHandToSnow, hand.position.y - snowY);
        }

        private void UpdateDrives()
        {
            float brace = _tuning != null ? _tuning.ragdollBraceSeconds : 0.18f;
            float getUp = 0.35f;
            float maxSeconds = _crashVelocity.magnitude > 16f ? 3.2f : 1.8f;
            if (_activeTime < brace) _driveStrength = 1f;
            else if (_activeTime > maxSeconds - getUp) _driveStrength = 0.85f;
            else _driveStrength = Mathf.Lerp(1f, 0.22f, Mathf.InverseLerp(brace, brace + 0.45f, _activeTime));

            float spring = Mathf.Lerp(40f, 900f, _driveStrength);
            float damper = Mathf.Lerp(4f, 40f, _driveStrength);
            for (int i = 0; i < _joints.Count; i++)
            {
                ConfigurableJoint joint = _joints[i];
                if (joint == null) continue;
                JointDrive drive = joint.slerpDrive;
                drive.positionSpring = spring;
                drive.positionDamper = damper;
                drive.maximumForce = 1200f;
                joint.slerpDrive = drive;
            }
        }

        private void ApplyProtectivePose()
        {
            // Targets stay near the crash pose, with a small protective offset.
            // Arms reach toward the snow, the head tucks, knees absorb.
            for (int i = 0; i < _joints.Count; i++)
            {
                ConfigurableJoint joint = _joints[i];
                if (joint == null) continue;
                Transform bone = joint.transform;
                Quaternion target = Quaternion.identity;
                if (_head != null && bone == _head)
                {
                    target = Quaternion.Euler(-18f, 0f, 0f);
                }
                else if ((_leftHand != null && bone == _leftHand.parent) || (_rightHand != null && bone == _rightHand.parent))
                {
                    target = Quaternion.Euler(25f, 0f, 0f);
                }
                else if (bone.name.IndexOf("Leg", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || bone.name.IndexOf("Shin", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    target = Quaternion.Euler(38f, 0f, 0f);
                }
                if (_leftHand != null && bone == _leftHand.parent && _crashType == RiderCrashType.ToeCatch)
                {
                    target = Quaternion.Euler(55f, 0f, 0f);
                }
                if (_crashType == RiderCrashType.HeelCatch || _crashType == RiderCrashType.ShortLanding)
                {
                    if (_pelvis != null && bone.parent == _pelvis) target = Quaternion.Euler(-16f, 0f, 0f);
                }
                joint.targetRotation = target;
            }
        }

        private void UpdateBoardFriction()
        {
            if (_board == null || _boardCollider == null) return;
            float flat = Mathf.Abs(Vector3.Dot(BoardDeckNormal(), Vector3.up));
            bool sliding = flat > 0.72f;
            _boardCollider.sharedMaterial = sliding ? _slideMat : _digMat;
        }

        private void MaybeEdgeRetrip()
        {
            if (_boardBody == null || _board == null) return;
            float speed = RiderPhysics.GetVelocity(_boardBody).magnitude;
            float edge = 1f - Mathf.Abs(Vector3.Dot(BoardDeckNormal(), Vector3.up));
            if (speed > 10f && edge > 0.45f && _pelvisBody != null)
            {
                _pelvisBody.AddTorque(_board.right * 1.8f, ForceMode.Acceleration);
            }
        }

        private void ClampRunawayLaunch()
        {
            if (_pelvis == null) return;
            float rise = _pelvis.position.y - _crashOrigin.y;
            if (rise < 4.5f && CurrentBoneSpeed < 28f) return;
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                if (body == null || body.isKinematic) continue;
                Vector3 v = RiderPhysics.GetVelocity(body);
                if (v.y > 6f) v.y = 6f;
                if (v.magnitude > 26f) v = v.normalized * 26f;
                RiderPhysics.SetVelocity(body, v);
            }
        }

        private void FollowCheapLimbs()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (i >= _limb.Count || !_limb[i] || _bodies[i] == null || _bones[i] == null) continue;
                Transform parent = _bones[i].parent;
                if (parent == null) continue;
                _bodies[i].position = _bones[i].position;
                _bodies[i].rotation = parent.rotation * _restLocal[i];
            }
        }

        private void SlowSlide()
        {
            float slow = _tuning != null ? _tuning.ragdollSlideSlow : 5.5f;
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                if (body == null || body.isKinematic) continue;
                Vector3 v = RiderPhysics.GetVelocity(body);
                Vector3 flat = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), Vector3.zero, slow * Time.fixedDeltaTime);
                RiderPhysics.SetVelocity(body, new Vector3(flat.x, v.y, flat.z));
            }
        }

        private void AssignRigBudget()
        {
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : transform.position;
            int closer = 0;
            float myDist = (transform.position - camPos).sqrMagnitude;
            for (int i = 0; i < Active.Count; i++)
            {
                RiderRagdoll other = Active[i];
                if (other == null || other == this || !other._active) continue;
                if ((other.transform.position - camPos).sqrMagnitude < myDist) closer++;
            }
            bool full = closer < MaxFullRagdolls;
            if (full == _fullRig) return;
            _fullRig = full;
            if (_active) SetSimulating(true);
        }

        private void RestoreRootBody()
        {
            if (_rootCollider != null) _rootCollider.enabled = true;
            if (_rootBody == null) return;
            _rootBody.isKinematic = _rootWasKinematic;
            _rootBody.detectCollisions = _rootDetectCollisions;
        }

        private void MaybePlayerSlowMo(float impact)
        {
            if (GetComponent<SnowboardController>() == null) return;
            float threshold = _tuning != null ? _tuning.ragdollSlowMoImpact : 14f;
            if (impact < threshold) return;
            _playerHitSlowMo = true;
            TrickyTime.Apply(0.22f);
            CancelInvoke(nameof(RestoreSlowMo));
            Invoke(nameof(RestoreSlowMo), 0.12f);
        }

        private void RestoreSlowMo()
        {
            if (!_playerHitSlowMo) return;
            _playerHitSlowMo = false;
            TrickyTime.RestoreGameplay();
        }

        private void BuildIfNeeded()
        {
            if (_built) return;
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator == null || !_animator.isHuman) return;

            _pelvis = Bone(HumanBodyBones.Hips);
            Transform spine = Bone(HumanBodyBones.Spine);
            Transform chest = Bone(HumanBodyBones.Chest);
            if (chest == null) chest = spine;
            _head = Bone(HumanBodyBones.Head);
            _leftFoot = Bone(HumanBodyBones.LeftFoot);
            _rightFoot = Bone(HumanBodyBones.RightFoot);
            _leftHand = Bone(HumanBodyBones.LeftHand);
            _rightHand = Bone(HumanBodyBones.RightHand);
            if (_pelvis == null || _head == null) return;

            CreateMaterials();
            _pelvisBody = AddBody(_pelvis, 14f, false, HumanBodyBones.Hips, spine);
            Rigidbody spineBody = AddBody(spine != null ? spine : chest, 10f, false, HumanBodyBones.Spine, chest);
            Rigidbody chestBody = chest != spine ? AddBody(chest, 12f, false, HumanBodyBones.Chest, _head) : spineBody;
            AddBody(_head, 5f, false, HumanBodyBones.Head, null);
            Rigidbody leftArm = AddBody(Bone(HumanBodyBones.LeftUpperArm), 2.6f, true, HumanBodyBones.LeftUpperArm, Bone(HumanBodyBones.LeftLowerArm));
            Rigidbody leftFore = AddBody(Bone(HumanBodyBones.LeftLowerArm), 1.6f, true, HumanBodyBones.LeftLowerArm, _leftHand);
            Rigidbody rightArm = AddBody(Bone(HumanBodyBones.RightUpperArm), 2.6f, true, HumanBodyBones.RightUpperArm, Bone(HumanBodyBones.RightLowerArm));
            Rigidbody rightFore = AddBody(Bone(HumanBodyBones.RightLowerArm), 1.6f, true, HumanBodyBones.RightLowerArm, _rightHand);
            Rigidbody leftThigh = AddBody(Bone(HumanBodyBones.LeftUpperLeg), 8.2f, true, HumanBodyBones.LeftUpperLeg, Bone(HumanBodyBones.LeftLowerLeg));
            Rigidbody leftShin = AddBody(Bone(HumanBodyBones.LeftLowerLeg), 4.2f, true, HumanBodyBones.LeftLowerLeg, _leftFoot);
            Rigidbody rightThigh = AddBody(Bone(HumanBodyBones.RightUpperLeg), 8.2f, true, HumanBodyBones.RightUpperLeg, Bone(HumanBodyBones.RightLowerLeg));
            Rigidbody rightShin = AddBody(Bone(HumanBodyBones.RightLowerLeg), 4.2f, true, HumanBodyBones.RightLowerLeg, _rightFoot);

            Connect(spineBody, _pelvisBody, 25f);
            if (chestBody != spineBody) Connect(chestBody, spineBody, 20f);
            Connect(_head.GetComponent<Rigidbody>(), chestBody, 35f);
            Connect(leftArm, chestBody, 70f);
            Connect(rightArm, chestBody, 70f);
            ConnectHinge(leftFore, leftArm, 140f);
            ConnectHinge(rightFore, rightArm, 140f);
            Connect(leftThigh, _pelvisBody, 55f);
            Connect(rightThigh, _pelvisBody, 55f);
            ConnectHinge(leftShin, leftThigh, 130f);
            ConnectHinge(rightShin, rightThigh, 130f);
            BuildBoard(leftShin, rightShin);
            IgnoreOwnCollisions();
            _built = true;
        }

        private void CreateMaterials()
        {
#if UNITY_6000_0_OR_NEWER
            _slideMat = new PhysicsMaterial("RagdollSlide");
            _slideMat.dynamicFriction = 0.06f;
            _slideMat.staticFriction = 0.05f;
            _digMat = new PhysicsMaterial("RagdollDig");
            _digMat.dynamicFriction = 0.55f;
            _digMat.staticFriction = 0.5f;
#else
            _slideMat = new PhysicMaterial("RagdollSlide");
            _slideMat.dynamicFriction = 0.06f;
            _slideMat.staticFriction = 0.05f;
            _digMat = new PhysicMaterial("RagdollDig");
            _digMat.dynamicFriction = 0.55f;
            _digMat.staticFriction = 0.5f;
#endif
        }

        private Rigidbody AddBody(Transform bone, float mass, bool limb, HumanBodyBones id, Transform child)
        {
            if (bone == null) return null;
            Rigidbody body = bone.GetComponent<Rigidbody>();
            if (body == null) body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = (id == HumanBodyBones.Hips || id == HumanBodyBones.Head)
                ? CollisionDetectionMode.ContinuousDynamic
                : CollisionDetectionMode.Discrete;
            body.maxDepenetrationVelocity = 2.5f;
            body.maxAngularVelocity = 12f;
            body.solverIterations = 12;
            body.solverVelocityIterations = 4;
            RiderPhysics.SetDrag(body, 0.28f, 0.7f);

            float length = child != null ? Vector3.Distance(bone.position, child.position) : 0.18f;
            length = Mathf.Max(0.08f, length);
            Collider collider;
            if (id == HumanBodyBones.Head)
            {
                SphereCollider sphere = bone.gameObject.GetComponent<SphereCollider>();
                if (sphere == null) sphere = bone.gameObject.AddComponent<SphereCollider>();
                sphere.radius = 0.11f;
                collider = sphere;
            }
            else if (!limb)
            {
                BoxCollider box = bone.gameObject.GetComponent<BoxCollider>();
                if (box == null) box = bone.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(Mathf.Clamp(length * 0.8f, 0.16f, 0.34f), Mathf.Clamp(length * 0.55f, 0.12f, 0.28f), 0.18f);
                collider = box;
            }
            else
            {
                CapsuleCollider capsule = bone.gameObject.GetComponent<CapsuleCollider>();
                if (capsule == null) capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.height = length;
                capsule.radius = Mathf.Clamp(length * 0.18f, 0.04f, 0.09f);
                capsule.center = new Vector3(0f, length * 0.5f, 0f);
                collider = capsule;
            }
            collider.sharedMaterial = _slideMat;
            _colliders.Add(collider);
            _bodies.Add(body);
            _bones.Add(bone);
            _restLocal.Add(bone.localRotation);
            _limb.Add(limb);
            RiderRagdollHitRelay relay = bone.gameObject.GetComponent<RiderRagdollHitRelay>();
            if (relay == null) relay = bone.gameObject.AddComponent<RiderRagdollHitRelay>();
            relay.Owner = this;
            return body;
        }

        private void Connect(Rigidbody body, Rigidbody parent, float swing)
        {
            if (body == null || parent == null) return;
            ConfigurableJoint joint = body.gameObject.GetComponent<ConfigurableJoint>();
            if (joint == null) joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent;
            joint.enablePreprocessing = false;
            joint.configuredInWorldSpace = false;
            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;
            SoftJointLimit limit = new SoftJointLimit { limit = swing };
            joint.lowAngularXLimit = new SoftJointLimit { limit = -swing };
            joint.highAngularXLimit = limit;
            joint.angularYLimit = limit;
            joint.angularZLimit = limit;
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            _joints.Add(joint);
        }

        private void ConnectHinge(Rigidbody body, Rigidbody parent, float bend)
        {
            Connect(body, parent, 12f);
            if (body == null) return;
            ConfigurableJoint joint = body.GetComponent<ConfigurableJoint>();
            if (joint == null) return;
            // Knees and elbows do not bend backward.
            joint.lowAngularXLimit = new SoftJointLimit { limit = 0f };
            joint.highAngularXLimit = new SoftJointLimit { limit = bend };
        }

        private void BuildBoard(Rigidbody leftShin, Rigidbody rightShin)
        {
            _board = FindBoard();
            if (_board == null) return;
            _boardBody = _board.GetComponent<Rigidbody>();
            if (_boardBody == null) _boardBody = _board.gameObject.AddComponent<Rigidbody>();
            _boardBody.mass = 3.2f;
            _boardBody.interpolation = RigidbodyInterpolation.Interpolate;
            _boardBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _boardBody.maxDepenetrationVelocity = 2f;
            RiderPhysics.SetDrag(_boardBody, 0.18f, 0.5f);
            _boardCollider = _board.GetComponent<Collider>();
            if (_boardCollider == null)
            {
                BoxCollider box = _board.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(0.28f, 0.05f, 1.45f);
                _boardCollider = box;
            }
            _boardCollider.sharedMaterial = _slideMat;
            _colliders.Add(_boardCollider);
            _bodies.Add(_boardBody);
            _limb.Add(false);
            Strap(leftShin);
            Strap(rightShin);
        }

        private void Strap(Rigidbody shin)
        {
            if (_boardBody == null || shin == null) return;
            FixedJoint strap = _board.gameObject.AddComponent<FixedJoint>();
            strap.connectedBody = shin;
            strap.enablePreprocessing = false;
            strap.enableCollision = false;
        }

        private void IgnoreOwnCollisions()
        {
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_rootCollider != null && _colliders[i] != null) Physics.IgnoreCollision(_colliders[i], _rootCollider, true);
                for (int j = i + 1; j < _colliders.Count; j++)
                {
                    if (_colliders[i] == null || _colliders[j] == null) continue;
                    Transform a = _colliders[i].transform;
                    Transform b = _colliders[j].transform;
                    if (a == _board || b == _board || a.parent == b || b.parent == a || a.parent == b.parent)
                    {
                        Physics.IgnoreCollision(_colliders[i], _colliders[j], true);
                    }
                }
            }
        }

        private void SetSimulating(bool simulating)
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                Rigidbody body = _bodies[i];
                if (body == null) continue;
                bool limb = i < _limb.Count && _limb[i];
                bool cheapLimb = simulating && !_fullRig && limb;
                body.isKinematic = !simulating || cheapLimb;
                body.detectCollisions = simulating && !cheapLimb;
            }
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i] == null) continue;
                bool limb = i < _limb.Count && _limb[i];
                _colliders[i].enabled = simulating && (_fullRig || !limb);
            }
        }

        private void CaptureBlendPose()
        {
            _blendFrom.Clear();
            for (int i = 0; i < _bones.Count; i++)
            {
                _blendFrom.Add(_bones[i] != null ? _bones[i].localRotation : Quaternion.identity);
            }
        }

        private float MeasureBoardToBoot()
        {
            if (_board == null || _leftFoot == null || _rightFoot == null) return 99f;
            float left = DistanceToBoardDeck(_leftFoot.position);
            float right = DistanceToBoardDeck(_rightFoot.position);
            return Mathf.Max(left, right);
        }

        private float DistanceToBoardDeck(Vector3 ankle)
        {
            Collider boardCollider = _boardCollider;
            if (boardCollider == null) return Vector3.Distance(ankle, _board.position);
            Vector3 closest = boardCollider.ClosestPoint(ankle);
            return Vector3.Distance(ankle, closest);
        }

        private static readonly RaycastHit[] SnowHits = new RaycastHit[12];

        private float SampleSnowY(Vector3 at)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 6f, Vector3.down, SnowHits, 16f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = SnowHits[i].collider;
                if (hitCollider == null) continue;
                if (hitCollider.transform == transform || hitCollider.transform.IsChildOf(transform)) continue;
                if (SnowHits[i].normal.y < 0.35f) continue;
                if (!found || SnowHits[i].point.y > bestY)
                {
                    bestY = SnowHits[i].point.y;
                    found = true;
                }
            }
            if (found) return bestY;
            count = Physics.RaycastNonAlloc(new Vector3(at.x, at.y + 40f, at.z), Vector3.down, SnowHits, 80f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hitCollider = SnowHits[i].collider;
                if (hitCollider == null) continue;
                if (hitCollider.transform == transform || hitCollider.transform.IsChildOf(transform)) continue;
                if (SnowHits[i].normal.y < 0.35f) continue;
                if (!found || SnowHits[i].point.y > bestY)
                {
                    bestY = SnowHits[i].point.y;
                    found = true;
                }
            }
            return found ? bestY : 0f;
        }

        private Transform Bone(HumanBodyBones bone)
        {
            return _animator != null ? _animator.GetBoneTransform(bone) : null;
        }

        private Transform FindBoard()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            Transform best = null;
            float bestSize = -1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                string n = renderers[i].name ?? "";
                if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                float size = renderers[i].bounds.size.sqrMagnitude;
                if (size > bestSize)
                {
                    bestSize = size;
                    best = renderers[i].transform;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Limb colliders do not bubble collisions to the rider root. Forward them
    /// so a hand or board hit still starts the crash burst.
    /// </summary>
    public class RiderRagdollHitRelay : MonoBehaviour
    {
        public RiderRagdoll Owner;

        private void OnCollisionEnter(Collision collision)
        {
            if (Owner == null) return;
            if (collision != null && collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.45f)
            {
                Owner.NoteSnowContact(name);
            }
            Owner.NotifyHit(collision);
        }
    }
}
