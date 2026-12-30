using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Active ragdoll for Jett and the pack.
    /// The torso is a simulated rigid body (gravity, momentum, ground contact
    /// impulses and snow friction). Muscles steer it through the fall that
    /// belongs to each crash type, then let go. Hands, head and the strapped
    /// board are spring-driven masses: strong while bracing, loose after
    /// impact. Limbs are solved from those masses, so joints never stretch
    /// and both boots stay in the bindings.
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class RiderRagdoll : MonoBehaviour
    {
        public bool IsActive => _active;
        public bool IsBlending => _getting;
        public bool PoseLocked => _active || _getting;
        public bool UsingFullRig => true;
        public Transform Pelvis => _rig != null ? _rig.B[RiderPoser.Hips] : _pelvis;
        public RiderCrashType CrashType => _type;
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
        public float DriveStrength => _drive;
        public float ActiveTime => _t;

        const float Step = 1f / 120f;
        const float GetUpSeconds = 1.1f;
        const float Gravity = 15f;
        static readonly Vector3 Com = new Vector3(0f, 0.28f, 0f);
        static readonly Vector3[] Probes =
        {
            new Vector3(0f, 0f, 0f), new Vector3(-0.06f, -0.02f, 0f), new Vector3(0.06f, -0.02f, 0f),
            new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.4f, 0f),
            new Vector3(-0.15f, 0.46f, 0f), new Vector3(0.15f, 0.46f, 0f), new Vector3(0f, 0.8f, 0.02f),
        };
        static readonly float[] Radii = { 0.15f, 0.13f, 0.13f, 0.15f, 0.16f, 0.11f, 0.11f, 0.14f };
        static readonly string[] ProbeNames = { "Hips", "LeftUpLeg", "RightUpLeg", "Spine", "Spine1", "LeftArm", "RightArm", "Head" };
        static readonly RaycastHit[] SnowHits = new RaycastHit[16];

        Rigidbody _rb;
        Collider _col;
        Transform _pelvis;
        RiderPoser _rig;
        RiderCrashFx _fx;
        TrickTuning _tuning;
        SnowboardController _player;
        PackRivalAI _rival;
        bool _active, _getting, _wasKinematic, _slowMo, _hit;

        RiderCrashType _type;
        float _t, _hitT, _acc, _drive, _power, _duration, _rolled, _side, _ground, _spray;
        Vector3 _groundN = Vector3.up, _groundP;
        Vector3 _pos, _vel, _ang;          // centre of mass
        Quaternion _rot, _rot0, _rest;
        Vector3 _F, _R, _C, _fall, _origin;
        Vector3 _boardP, _boardV;
        Quaternion _boardQ;
        readonly Vector3[] _handP = new Vector3[2], _handV = new Vector3[2];
        Vector3 _bend, _bendV;             // spine bend (pitch, twist, side) degrees
        Vector3 _nod, _nodV;
        Vector3 _lastPelvis, _lastVel;
        bool _first;

        // get-up
        float _g;
        Body _from, _mid, _to;

        struct Body
        {
            public Vector3 hip, board, handL, handR, kneeL, kneeR, elbowL, elbowR;
            public Quaternion pel, chest, head, boardQ;
        }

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

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<Collider>();
            _player = GetComponent<SnowboardController>();
            _rival = GetComponent<PackRivalAI>();
            Animator an = GetComponentInChildren<Animator>();
            if (an != null && an.isHuman) _pelvis = an.GetBoneTransform(HumanBodyBones.Hips);
            UberTrickSystem uber = GetComponent<UberTrickSystem>();
            _tuning = uber != null ? uber.tuningOrDefault : TrickTuning.RuntimeDefault;
        }

        void Start() { _fx = RiderCrashFx.Ensure(); }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-3f ? v.normalized : fallback;
        }

        public void BeginCrash(RiderCrashType type, Vector3 impulse, float impact)
        {
            if (_active) return;
            _rig = RiderPoser.For(transform);
            if (_rig == null) return;
            if (!_rig.HasPose && !_getting) _rig.Tick();
            bool again = _getting;
            _getting = false;
            _rig.ReadDeck();

            Vector3 v = _rb != null && !_rb.isKinematic ? RiderPhysics.GetVelocity(_rb) : Vector3.zero;
            _type = type;
            _F = Flat(v, Vector3.forward);
            if (Vector3.Dot(_F, Vector3.forward) < 0.3f) _F = Vector3.forward;
            _R = Vector3.Cross(Vector3.up, _F);
            _rot = _rot0 = _rig.GetFrame(RiderPoser.Hips);
            _C = Flat(_rot * Vector3.forward, _R);
            _pos = _rig.B[RiderPoser.Hips].position + _rot * Com;
            _origin = _lastPelvis = _rig.B[RiderPoser.Hips].position;
            SampleGround(_pos);

            float speed = new Vector3(v.x, 0f, v.z).magnitude;
            _power = Mathf.InverseLerp(6f, 40f, Mathf.Max(speed, impact * 0.8f));
            _duration = Mathf.Lerp(1.5f, 2.5f, _power);
            // Carry the momentum in, scaled so a 40 m/s wreck stays readable.
            float carry = Mathf.Lerp(5f, 13f, _power);
            _vel = _F * carry + Vector3.up * Mathf.Clamp(v.y, -12f, 2f);
            _lastVel = _vel;
            _rotPrev = _rot;

            Vector3 imp = Flat(impulse, _R);
            _side = Vector3.Dot(imp, _R) >= 0f ? 1f : -1f;
            Setup(imp);
            _lastVel = _vel;
            _landed = Height(_pos) < 1.5f;
            _ft = 0f;

            _boardP = _rig.DeckPos; _boardQ = _rig.DeckRot; _boardV = _vel;
            for (int i = 0; i < 2; i++) { _handP[i] = _rig.B[i == 0 ? RiderPoser.HandL : RiderPoser.HandR].position; _handV[i] = _vel; }
            (Quaternion.Inverse(_rot) * _rig.GetFrame(RiderPoser.Upper)).ToAngleAxis(out float ba, out Vector3 bx);
            if (ba > 180f) ba -= 360f;
            _bend = float.IsInfinity(bx.x) ? Vector3.zero : bx * ba; _bendV = Vector3.zero;
            _nod = Vector3.zero; _nodV = Vector3.zero;
            _headFrom = _rig.GetFrame(RiderPoser.Head);

            _t = _hitT = _acc = _rolled = _spray = 0f;
            _hit = false; _first = true; _drive = 1f;
            _active = true;
            Recovered = SawNaN = false;
            MaxBoneSpeed = MaxJointSeparation = BoardToBoot = PeakHeightGain = MaxTorsoTipDegrees = TorsoTiltSigned = 0f;
            MaxBlendBoardDrift = MaxFrameStep = CurrentBoneSpeed = LastFirstFrameJump = LastSlideMeters = LastRecoverSeconds = 0f;
            LowestBoneAboveSnow = ClosestHandToSnow = 99f;
            PeakImpact = impact; FirstSnowContact = ""; RollCount = 0; _tiltSet = false;

            if (!again)
            {
                if (_rb != null) { _wasKinematic = _rb.isKinematic; _rb.isKinematic = true; _rb.detectCollisions = false; }
                if (_col != null) _col.enabled = false;
            }
            if (_fx == null) _fx = RiderCrashFx.Ensure();
            if (_player != null && impact >= (_tuning != null ? _tuning.ragdollSlowMoImpact : 14f))
            {
                _slowMo = true;
                TrickyTime.Apply(0.35f);
                CancelInvoke(nameof(RestoreSlowMo));
                Invoke(nameof(RestoreSlowMo), 0.1f);
            }
        }

        Quaternion _headFrom, _rotPrev;
        bool _landed;
        float _ft; // time since the fall began on the snow
        bool _tiltSet;

        void RestoreSlowMo()
        {
            if (!_slowMo) return;
            _slowMo = false;
            TrickyTime.RestoreGameplay();
        }

        // Torso orientation from where the spine points and where the chest faces.
        static Quaternion Torso(Vector3 up, Vector3 chest)
        {
            up.Normalize();
            chest = Vector3.ProjectOnPlane(chest, up);
            if (chest.sqrMagnitude < 1e-4f) chest = Vector3.ProjectOnPlane(Vector3.up, up);
            return Quaternion.LookRotation(chest.normalized, up);
        }
        static Vector3 Spin(Vector3 fallDir, float rate) { return Vector3.Cross(Vector3.up, fallDir) * rate; }

        void Setup(Vector3 imp)
        {
            Vector3 U = Vector3.up;
            float k = Mathf.Lerp(0.85f, 1.2f, _power);
            switch (_type)
            {
                case RiderCrashType.HeelCatch:
                    // Feet shoot out toward the toe side; the body whips back.
                    _fall = Flat(-_C + _F * 0.6f, _F);
                    _rest = Torso(_fall + U * 0.05f, U);
                    _ang = Spin(_fall, 2f * k);
                    _vel *= 0.9f;
                    break;
                case RiderCrashType.ToeCatch:
                    _fall = Flat(_C * 0.8f + _F, _F);
                    _rest = Torso(_fall + U * 0.05f, -U);
                    _ang = Spin(_fall, 2f * k);
                    _vel *= 0.85f;
                    break;
                case RiderCrashType.ShortLanding:
                    // Drop onto the trailing hip and slide on the side.
                    _fall = Flat(-_F + _R * 0.5f, -_F);
                    _rest = Torso(_fall + U * 0.1f, Vector3.Cross(_fall, U) + U * 0.45f);
                    _ang = Vector3.zero;
                    _vel *= 0.9f;
                    break;
                case RiderCrashType.NoseDive:
                    _fall = _F;
                    _rest = Torso(_F + U * 0.05f, U);
                    _ang = _R * 10f * k;
                    break;
                case RiderCrashType.ObstacleHit:
                    _fall = Flat(-_F + _R * _side, -_F);
                    _rest = Torso(_fall + U * 0.05f, U + _R * 0.5f * _side);
                    _vel = -_F * Mathf.Lerp(1.5f, 3.5f, _power) + _R * (_side * 3f) + U * 1.5f;
                    _ang = U * (9f * _side) + Spin(_fall, 2.5f);
                    break;
                default:
                    // Shove: knocked over sideways, away from the hit, onto a shoulder.
                    _fall = Flat(_R * _side + _F * 0.35f, _R);
                    _rest = Torso(_fall + U * 0.08f, Vector3.Cross(U, _fall) * _side + U * 0.3f);
                    _vel += _R * (_side * 3.5f);
                    _ang = Spin(_fall, 2f * k);
                    break;
            }
        }

        public void CancelAndReset()
        {
            if (!PoseLocked) return;
            _active = _getting = false;
            ReleaseRoot();
            if (_rig != null) _rig.ResetState();
            RestoreSlowMo();
        }

        void ReleaseRoot()
        {
            if (_col != null) _col.enabled = true;
            if (_rb != null) { _rb.isKinematic = _wasKinematic; _rb.detectCollisions = true; }
        }

        // ------------------------------------------------------------ ground
        static bool IsSnow(Collider c)
        {
            if (c == null || c.attachedRigidbody != null) return false;
            if (c.CompareTag("SnowGround")) return true;
            if (c.CompareTag("GrindRail") || c.CompareTag("Kicker")) return false;
            string n = c.name;
            if (n.IndexOf("rail", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (c.transform.parent != null && c.transform.parent.name.IndexOf("rail", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return !RiderObstacle.IsObstacle(c);
        }

        bool Ground(Vector3 at, out RaycastHit best)
        {
            best = default(RaycastHit);
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 4f, Vector3.down, SnowHits, 60f, ~0, QueryTriggerInteraction.Ignore);
            bool found = false, tagged = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = SnowHits[i];
                if (h.normal.y < 0.5f || !IsSnow(h.collider)) continue;
                bool tag = h.collider.CompareTag("SnowGround");
                if (!found || (tag && !tagged) || (tag == tagged && h.point.y > best.point.y)) { best = h; found = true; tagged = tag; }
            }
            return found;
        }
        void SampleGround(Vector3 at)
        {
            RaycastHit h;
            if (Ground(at, out h)) { _groundP = h.point; _groundN = h.normal; }
            else { _groundP = new Vector3(at.x, MountainCourse.SampleHeight(at.x, at.z), at.z); _groundN = MountainCourse.SampleNormal(at.x, at.z); }
            _ground = _groundP.y;
        }
        float SampleSnowY(Vector3 at) { RaycastHit h; return Ground(at, out h) ? h.point.y : MountainCourse.SampleHeight(at.x, at.z); }
        float Height(Vector3 p) { return Vector3.Dot(p - _groundP, _groundN); }
        Vector3 Above(Vector3 p, float r) { float h = Height(p); return h < r ? p + _groundN * (r - h) : p; }

        // ------------------------------------------------------------ simulation
        void LateUpdate()
        {
            if (!PoseLocked) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            if (_active)
            {
                SampleGround(_pos);
                _acc += dt;
                float sim = 0f;
                while (_acc >= Step) { Simulate(Step); _acc -= Step; sim += Step; }
                Pose(Current());
                if (sim > 0f) Track(sim);
                if ((_landed && _ft >= _duration) || _t > 4f || (_hit && _t - _hitT > 1.1f && _vel.magnitude < 0.6f && _t > 1.4f)) BeginGetUp();
            }
            else
            {
                _g = Mathf.Min(1f, _g + dt / GetUpSeconds);
                Body b = _g < 0.5f ? Mix(_from, _mid, Smooth(_g / 0.5f)) : Mix(_mid, _to, Smooth((_g - 0.5f) / 0.5f));
                Pose(b);
                MaxBlendBoardDrift = Mathf.Max(MaxBlendBoardDrift, _rig.FootError());
                if (_g >= 1f) FinishGetUp();
            }
        }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        static Vector3 Delta(Quaternion from, Quaternion to)
        {
            float a; Vector3 ax;
            (to * Quaternion.Inverse(from)).ToAngleAxis(out a, out ax);
            if (a > 180f) a -= 360f;
            if (float.IsNaN(ax.x) || float.IsInfinity(ax.x)) return Vector3.zero;
            return ax * (a * Mathf.Deg2Rad);
        }

        void Simulate(float h)
        {
            _t += h;
            if (!_landed)
            {
                // Thrown off balance in the air: drop first, then play out the wreck.
                _vel.y -= 24f * h;
                _pos += _vel * h;
                Quaternion tip = Quaternion.Slerp(_rot0, _rest, _type == RiderCrashType.NoseDive ? 0.45f : 0.2f);
                _rot = Quaternion.Slerp(_rot, tip, 1f - Mathf.Exp(-4f * h));
                if (Height(_pos) < 1.05f) { _landed = true; _vel.y = Mathf.Max(_vel.y, -6f); if (_fx != null) _fx.Burst(_pos - _groundN * Height(_pos), _vel, 16f); }
                SimulateLimbs(h, 0f);
                return;
            }
            _ft += h;
            float since = _hit ? _t - _hitT : 0f;
            _drive = _hit ? Mathf.Lerp(1f, 0.25f, Smooth(since / 0.5f)) : 1f;

            // --- balance muscles on the torso
            float gain = 45f;
            // The fall gathers pace instead of snapping flat.
            float prog = Mathf.Clamp01(_ft / (_type == RiderCrashType.HeelCatch ? 0.38f : 0.48f));
            Quaternion goal = Quaternion.Slerp(_rot0, _rest, 0.15f + 0.85f * prog * prog);
            Vector3 torque;
            switch (_type)
            {
                case RiderCrashType.ShortLanding:
                    prog = Mathf.Clamp01((_ft - 0.22f) / 0.45f);
                    goal = Quaternion.Slerp(_rot0, _rest, 0.1f + 0.9f * prog);
                    break;
                case RiderCrashType.ObstacleHit:
                    if (_ft < 0.35f) gain = 0f;
                    else { gain = 30f; goal = _rest; }
                    break;
                case RiderCrashType.NoseDive:
                    goal = _rest;
                    if (_rolled < 400f && _ft < 1.3f) gain = -1f;
                    break;
            }
            if (gain < 0f)
            {
                // Cartwheel: keep rotating over the nose, twisting as it goes.
                Vector3 want = _R * Mathf.Lerp(8f, 11f, _power) + _F * 1.5f;
                torque = (want - _ang) * 12f;
                _rolled += Vector3.Dot(_ang, _R) * h * Mathf.Rad2Deg;
            }
            else
            {
                if (_hit && since > 0.6f) gain *= 0.5f;
                torque = Delta(_rot, goal) * gain - _ang * (2f * Mathf.Sqrt(Mathf.Max(gain, 1f)) * 0.8f);
            }
            _ang += torque * h;
            _ang = Vector3.ClampMagnitude(_ang, 14f);

            _vel.y -= Gravity * h;

            // Legs hold the body up briefly, then give way.
            float hold = _type == RiderCrashType.ShortLanding ? 0.45f : _type == RiderCrashType.NoseDive ? 0.7f : _type == RiderCrashType.ObstacleHit ? 0.5f : 0.5f;
            float top = _type == RiderCrashType.ShortLanding ? 0.7f : _type == RiderCrashType.NoseDive ? 0.8f : 1.05f;
            if (_ft < hold)
            {
                float want = Mathf.Lerp(top, 0.4f, _ft / hold);
                float err = want - Height(_pos);
                if (err > 0f && _vel.y < 1f) _vel.y += Mathf.Clamp(err * 200f - _vel.y * 16f + Gravity, 0f, 60f) * h;
            }

            _pos += _vel * h;
            float w = _ang.magnitude;
            if (w > 1e-4f) _rot = Quaternion.Normalize(Quaternion.AngleAxis(w * h * Mathf.Rad2Deg, _ang / w) * _rot);

            // --- ground contacts
            bool touching = false;
            for (int it = 0; it < 3; it++)
                for (int i = 0; i < Probes.Length; i++)
                {
                    Vector3 r = _rot * (Probes[i] - Com);
                    float pen = Radii[i] - Height(_pos + r);
                    if (pen <= 0f) continue;
                    touching = true;
                    _pos += _groundN * (pen * 0.6f);
                    Vector3 pv = _vel + Vector3.Cross(_ang, r);
                    float vn = Vector3.Dot(pv, _groundN);
                    if (vn >= 0f) continue;
                    const float invI = 6f;
                    Vector3 rn = Vector3.Cross(r, _groundN);
                    float j = -vn * 1.08f / (1f + invI * rn.sqrMagnitude);
                    _vel += _groundN * j;
                    _ang += rn * (j * invI);
                    if (!_hit && _ft > 0.08f)
                    {
                        _hit = true; _hitT = _t;
                        if (string.IsNullOrEmpty(FirstSnowContact)) FirstSnowContact = ProbeNames[i];
                        if (_fx != null) _fx.Burst(_pos - _groundN * Height(_pos), _vel, Mathf.Lerp(10f, 30f, _power));
                        _bendV += new Vector3(_type == RiderCrashType.ToeCatch ? -500f : 500f, 200f * _side, 0f);
                        _nodV += new Vector3(600f, 0f, 0f);
                    }
                }
            if (touching)
            {
                Vector3 vt = Vector3.ProjectOnPlane(_vel, _groundN);
                float decel = Mathf.Lerp(5f, 7.5f, _power) * (_t > _duration - 0.6f ? 2.5f : 1f);
                _vel -= Vector3.ClampMagnitude(vt, decel * h);
                _ang *= 1f - 2.5f * h;
                if (_vel.y > 2.5f) _vel.y = 2.5f;
            }
            if (_pos.x < -24f && _vel.x < 0f || _pos.x > 24f && _vel.x > 0f) _vel.x *= -0.3f;

            SimulateLimbs(h, since);
        }

        Vector3 Hip { get { return _pos - _rot * Com; } }

        void LegGoal(out Vector3 p, out Quaternion q)
        {
            // Board placement in the pelvis frame. Neutral: board below, nose to the body's left.
            Vector3 off; float pitch;
            float since = _hit ? _t - _hitT : 0f;
            switch (_type)
            {
                case RiderCrashType.HeelCatch: off = new Vector3(0f, -0.62f, 0.38f); pitch = 55f; break;
                case RiderCrashType.ToeCatch: off = new Vector3(0f, -0.72f, -0.12f); pitch = -30f; break;
                case RiderCrashType.ShortLanding: off = _ft < 0.25f ? new Vector3(0f, -0.45f, 0.12f) : new Vector3(0.05f, -0.55f, 0.32f); pitch = 30f; break;
                case RiderCrashType.NoseDive: off = new Vector3(0f, -0.6f, 0.25f); pitch = 20f; break;
                case RiderCrashType.ObstacleHit: off = new Vector3(0.1f * _side, -0.62f, 0.25f); pitch = 35f; break;
                default: off = new Vector3(0f, -0.66f, 0.22f); pitch = 25f; break;
            }
            if (!_landed) { off = new Vector3(0f, -0.68f, 0.1f); pitch = 0f; }
            if (_hit) off += new Vector3(0.08f * Mathf.Sin(since * 5f), 0.05f, 0f) * (1f - _drive);
            p = Hip + _rot * off;
            q = _rot * Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f);
            if (_hit && (_type != RiderCrashType.NoseDive || _rolled >= 400f || _ft >= 1.3f))
            {
                // Down on the snow the deck lies low instead of standing on end.
                Vector3 away = Flat(p - Hip, -_fall);
                if (_type == RiderCrashType.ToeCatch) away = Flat(-(_rot * Vector3.up) + (_rot * Vector3.right) * 0.5f, away);
                Vector3 nose = Flat(q * Vector3.forward, Vector3.Cross(Vector3.up, away));
                Vector3 across = Vector3.Cross(Vector3.up, away);
                if (Vector3.Dot(nose, across) < 0f) across = -across;
                nose = Vector3.Slerp(nose, across, 0.6f).normalized;
                Vector3 up = (Vector3.up * 0.75f - away * 0.65f).normalized;
                if (_type == RiderCrashType.ToeCatch) up = (Vector3.up * 0.8f - away * 0.6f).normalized;
                Quaternion flat = Quaternion.LookRotation(Vector3.ProjectOnPlane(nose, up).normalized, up);
                float w = Smooth(since / (_type == RiderCrashType.ObstacleHit || _type == RiderCrashType.Shove ? 0.2f : 0.35f));
                q = Quaternion.Slerp(q, flat, w);
                Vector3 low = Hip + away * (_type == RiderCrashType.ToeCatch ? 0.7f : 0.62f);
                low -= _groundN * (Height(low) - 0.14f);
                p = Vector3.Lerp(p, low, w);
            }
        }

        void SimulateLimbs(float h, float since)
        {
            // spine
            Vector3 goal;
            switch (_type)
            {
                case RiderCrashType.HeelCatch: goal = new Vector3(_hit ? 12f : -15f, 0, 0); break;
                case RiderCrashType.ToeCatch: goal = new Vector3(_hit ? -18f : 20f, 0, 0); break;
                case RiderCrashType.ShortLanding: goal = new Vector3(_hit ? 20f : 15f, 0, 0); break;
                case RiderCrashType.NoseDive: goal = new Vector3(30f, 15f, 0); break;
                case RiderCrashType.ObstacleHit: goal = new Vector3(_hit ? 10f : 35f, 25f * _side, 0); break;
                default: goal = new Vector3(15f, 0, 15f); break;
            }
            Spring(ref _bend, ref _bendV, goal, Mathf.Lerp(50f, 140f, _drive), h);
            _bend = Vector3.ClampMagnitude(_bend, 55f);
            Spring(ref _nod, ref _nodV, new Vector3(_type == RiderCrashType.ToeCatch ? -25f : 15f, 20f * _side, 0), 70f, h);
            _nod = Vector3.ClampMagnitude(_nod, 45f);

            // board on the legs
            Vector3 gp; Quaternion gq;
            LegGoal(out gp, out gq);
            float kL = Mathf.Lerp(70f, 160f, _drive);
            _boardV += ((gp - _boardP) * kL + (_vel - _boardV) * (1.6f * Mathf.Sqrt(kL)) + Vector3.down * Gravity * 0.5f) * h;
            _boardP += _boardV * h;
            _boardQ = Quaternion.Slerp(_boardQ, gq, 1f - Mathf.Exp(-Mathf.Lerp(6f, 12f, _drive) * h));
            ClampBoard(ref _boardP, _boardQ, Hip, _rot);
            if (Height(_boardP) < 0.2f && _boardV.y < 0f) _boardV.y = 0f;

            // arms
            Quaternion chest = _rot * Q(_bend);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Vector3 sh = Shoulder(i, chest);
                Vector3 tgt;
                if (!_hit || since < 0.12f)
                {
                    // Reach out to brace in the direction of the fall.
                    Vector3 reach = (_fall + Vector3.down * 0.9f + chest * new Vector3(s * 0.5f, 0, 0)).normalized;
                    if (_type == RiderCrashType.ObstacleHit) reach = (chest * new Vector3(s, 0.4f, 0.5f)).normalized;
                    tgt = sh + reach * 0.55f;
                }
                else
                {
                    Vector3 rest = _type == RiderCrashType.ToeCatch ? new Vector3(s * 0.32f, 0.05f, 0.3f)
                        : _type == RiderCrashType.HeelCatch ? new Vector3(s * 0.45f, -0.2f, 0.05f)
                        : new Vector3(s * 0.3f, -0.3f, 0.3f);
                    tgt = sh + chest * rest;
                }
                float kA = Mathf.Lerp(25f, 180f, _drive);
                _handV[i] += ((tgt - _handP[i]) * kA + (_vel - _handV[i]) * (1.3f * Mathf.Sqrt(kA)) + Vector3.down * Gravity) * h;
                _handP[i] += _handV[i] * h;
                _handP[i] = sh + Vector3.ClampMagnitude(_handP[i] - sh, _rig.ArmReach * 0.97f);
                if (Height(_handP[i]) < 0.06f)
                {
                    _handP[i] = Above(_handP[i], 0.06f);
                    if (_handV[i].y < 0f) _handV[i].y = 0f;
                    if (string.IsNullOrEmpty(FirstSnowContact) && _t > 0.05f) FirstSnowContact = i == 0 ? "LeftHand" : "RightHand";
                }
            }
        }

        Vector3 Shoulder(int i, Quaternion chest)
        {
            Vector3 o = _rig.RestOffset(i == 0 ? RiderPoser.ArmL : RiderPoser.ArmR);
            return Hip + _rot * new Vector3(0, 0.2f, 0) + chest * (o - new Vector3(0, 0.2f, 0));
        }
        static Quaternion Q(Vector3 rv) { float a = rv.magnitude; return a < 1e-3f ? Quaternion.identity : Quaternion.AngleAxis(a, rv / a); }
        static void Spring(ref Vector3 x, ref Vector3 v, Vector3 goal, float k, float h)
        {
            v += ((goal - x) * k - v * (1.2f * Mathf.Sqrt(k))) * h;
            x += v * h;
        }

        void ClampBoard(ref Vector3 p, Quaternion q, Vector3 hip, Quaternion pel)
        {
            float max = _rig.LegReach * 0.93f;
            for (int it = 0; it < 4; it++)
            {
                // Keep the deck's corners out of the snow.
                float low = 0f;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 corner = p + q * new Vector3((c & 1) == 0 ? 0.13f : -0.13f, -0.02f, (c & 2) == 0 ? 0.8f : -0.8f);
                    low = Mathf.Max(low, 0.01f - Height(corner));
                }
                p += _groundN * low;
                for (int s = 0; s < 2; s++)
                {
                    Vector3 sock = hip + pel * _rig.RestOffset(s == 0 ? RiderPoser.ThighL : RiderPoser.ThighR);
                    Vector3 d = _rig.AnkleTarget(s == 0, p, q) - sock;
                    float m = d.magnitude;
                    if (m > max) p -= d / m * (m - max);
                    else if (m < 0.3f && m > 1e-3f) p += d / m * (0.3f - m);
                }
            }
        }

        Body Current()
        {
            Body b;
            b.hip = Hip; b.pel = _rot; b.chest = _rot * Q(_bend);
            b.head = Quaternion.Slerp(_headFrom, b.chest * Q(_nod), Smooth(_t / 0.15f));
            b.board = _boardP; b.boardQ = _boardQ;
            b.handL = _handP[0]; b.handR = _handP[1];
            Vector3 fwd = (_rot * Vector3.forward + _boardQ * Vector3.right).normalized;
            b.kneeL = fwd + _rot * new Vector3(-0.35f, 0, 0);
            b.kneeR = fwd + _rot * new Vector3(0.35f, 0, 0);
            float prone = Mathf.Clamp01(-(_rot * Vector3.forward).y * 1.5f - 0.5f) * (_hit ? 1f : 0f);
            if (prone > 0f && _type == RiderCrashType.ToeCatch)
            {
                b.kneeL = Vector3.Slerp(b.kneeL.normalized, _rot * Vector3.left, prone);
                b.kneeR = Vector3.Slerp(b.kneeR.normalized, _rot * Vector3.right, prone);
            }
            b.elbowL = b.chest * new Vector3(-0.8f, -0.2f, -0.5f);
            b.elbowR = b.chest * new Vector3(0.8f, -0.2f, -0.5f);
            return b;
        }

        void Pose(Body b)
        {
            Transform[] B = _rig.B;
            _rig.ResetLocals();
            B[RiderPoser.Hips].position = b.hip;
            _rig.SetFrame(RiderPoser.Hips, b.pel);
            for (int i = 1; i <= 3; i++) _rig.SetFrame(i, Quaternion.Slerp(b.pel, b.chest, i / 3f));
            _rig.SetFrame(RiderPoser.Neck, Quaternion.Slerp(b.chest, b.head, 0.5f));
            _rig.SetFrame(RiderPoser.Head, b.head);
            _rig.PlaceDeck(b.board, b.boardQ);
            for (int s = 0; s < 2; s++)
            {
                int t = s == 0 ? RiderPoser.ThighL : RiderPoser.ThighR;
                Vector3 ankle = _rig.AnkleTarget(s == 0, b.board, b.boardQ);
                Vector3 pole = s == 0 ? b.kneeL : b.kneeR;
                _rig.Limb(t, t + 1, ankle, pole);
                // Swing the knee up out of the snow.
                float kh = Height(B[t + 1].position);
                if (kh < 0.1f) _rig.Limb(t, t + 1, ankle, pole.normalized + _groundN * Mathf.Min(3f, (0.1f - kh) * 12f));
                _rig.LockFoot(s == 0);
                int a = s == 0 ? RiderPoser.ArmL : RiderPoser.ArmR;
                Vector3 ep = s == 0 ? b.elbowL : b.elbowR;
                Vector3 hand = Above(s == 0 ? b.handL : b.handR, 0.06f);
                _rig.Limb(a, a + 1, hand, ep);
                float eh = Height(B[a + 1].position);
                if (eh < 0.07f) _rig.Limb(a, a + 1, hand, ep.normalized + _groundN * Mathf.Min(3f, (0.07f - eh) * 15f));
            }
        }

        // ------------------------------------------------------------ metrics
        void Track(float dt)
        {
            Transform[] B = _rig.B;
            Vector3 p = B[0].position;
            if (float.IsNaN(p.x) || float.IsNaN(p.y)) SawNaN = true;
            // Discontinuity: how far the pelvis moved beyond what its velocity explains.
            Vector3 comNow = p + _rot * Com, comWas = _lastPelvis + _rotPrev * Com;
            _rotPrev = _rot;
            float jump = (comNow - (comWas + _lastVel * dt)).magnitude;
            if (_first) { LastFirstFrameJump = jump; _first = false; }
            else MaxFrameStep = Mathf.Max(MaxFrameStep, jump);
            _lastPelvis = p; _lastVel = _vel;

            CurrentBoneSpeed = _vel.magnitude;
            MaxBoneSpeed = Mathf.Max(MaxBoneSpeed, CurrentBoneSpeed);
            MaxJointSeparation = Mathf.Max(MaxJointSeparation, _rig.JointError());
            BoardToBoot = Mathf.Max(BoardToBoot, _rig.FootError());
            for (int i = 0; i < RiderPoser.Count; i++) LowestBoneAboveSnow = Mathf.Min(LowestBoneAboveSnow, Height(B[i].position));
            ClosestHandToSnow = Mathf.Min(ClosestHandToSnow, Mathf.Min(Height(B[RiderPoser.HandL].position), Height(B[RiderPoser.HandR].position)));
            PeakHeightGain = Mathf.Max(PeakHeightGain, p.y - _origin.y);
            Vector3 torso = (B[RiderPoser.Head].position - p).normalized;
            float tip = Vector3.Angle(Vector3.up, torso);
            MaxTorsoTipDegrees = Mathf.Max(MaxTorsoTipDegrees, tip);
            // Signed fall: +1 onto the chest, -1 onto the back, 0 onto the side.
            if (tip > 60f && (!_tiltSet || (_hit && _t - _hitT < 0.6f)))
            {
                _tiltSet = true;
                TorsoTiltSigned = -(_rot * Vector3.forward).y;
            }
            Vector3 sl = p - _origin; sl.y = 0f;
            LastSlideMeters = sl.magnitude;
            RollCount = Mathf.FloorToInt((_rolled + 90f) / 360f);

            if (_fx != null && _hit && CurrentBoneSpeed > 1.5f && Height(p) < 0.6f)
            {
                _spray += dt * CurrentBoneSpeed * 5f;
                int n = (int)_spray;
                if (n > 0) { _spray -= n; _fx.Spray(p - _groundN * (Height(p) - 0.08f), _vel, n); }
            }
        }

        public void SampleMetrics() { }

        void OnCollisionEnter(Collision collision)
        {
            if (PoseLocked || _player != null || collision.contactCount == 0) return;
            if (collision.GetContact(0).normal.y > 0.55f) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed >= (_tuning != null ? _tuning.ragdollImpactSpeed : 11f) && RiderObstacle.IsObstacle(collision.collider))
                BeginCrash(RiderCrashType.ObstacleHit, collision.relativeVelocity * 0.12f, speed);
        }

        // ------------------------------------------------------------ get-up
        void BeginGetUp()
        {
            _active = false;
            _from = Current();
            SampleGround(_from.board);
            MountainCourse.GetRideableBounds(_from.board.z, out float recoverMinX, out float recoverMaxX);
            Vector3 stand = new Vector3(Mathf.Clamp(_from.board.x, recoverMinX + 2f, recoverMaxX - 2f), 0f, _from.board.z);
            stand.y = SampleSnowY(new Vector3(stand.x, _ground + 0.5f, stand.z));

            // Move the root under the body without disturbing the pose.
            transform.SetPositionAndRotation(stand, Quaternion.identity);
            if (_rb != null) { _rb.position = stand; _rb.rotation = Quaternion.identity; }
            if (_player != null) _player.NotifyRagdollRecovered(0f);
            if (_rival != null) _rival.NotifyRagdollRecovered(0f);

            _rig.ResetState();
            _rig.Tick();
            _to = Capture();

            // Sit up over the board, then rise.
            RiderPose sit = _rig.RidePose;
            sit.hips = new Vector3(-0.22f, 0.36f, 0f);
            sit.pelvis = new Vector3(5f, -8f, 0f);
            sit.spine = new Vector3(30f, -8f, 0f);
            sit.handL = new Vector3(-0.2f, -0.45f, 0.1f);
            sit.handR = new Vector3(0.2f, -0.45f, 0.1f);
            sit.kneeL = new Vector3(1f, 0.8f, 0.4f);
            sit.kneeR = new Vector3(1f, 0.8f, -0.4f);
            if ((_from.pel * Vector3.forward).y < -0.4f)
            {
                // Face down: push up over the knees into a low crouch instead of rolling over.
                sit.hips = new Vector3(-0.16f, 0.46f, 0f);
                sit.pelvis = new Vector3(45f, -8f, 0f);
                sit.spine = new Vector3(10f, -8f, 0f);
                sit.handL = new Vector3(-0.15f, -0.1f, 0.5f);
                sit.handR = new Vector3(0.15f, -0.1f, 0.5f);
                sit.kneeL = new Vector3(1f, 0.1f, 0.5f);
                sit.kneeR = new Vector3(1f, 0.1f, -0.5f);
            }
            _rig.Apply(sit, stand, Quaternion.identity, 0f, 0f, false, 0f);
            _mid = Capture();

            _g = 0f;
            _getting = true;
            Pose(_from);
        }

        Body Capture()
        {
            Transform[] B = _rig.B;
            Body b;
            b.hip = B[0].position; b.pel = _rig.GetFrame(0); b.chest = _rig.GetFrame(RiderPoser.Upper); b.head = _rig.GetFrame(RiderPoser.Head);
            b.board = _rig.DeckPos; b.boardQ = _rig.DeckRot;
            b.handL = B[RiderPoser.HandL].position; b.handR = B[RiderPoser.HandR].position;
            b.kneeL = Pole(RiderPoser.ThighL); b.kneeR = Pole(RiderPoser.ThighR);
            b.elbowL = Pole(RiderPoser.ArmL); b.elbowR = Pole(RiderPoser.ArmR);
            return b;
        }
        Vector3 Pole(int a)
        {
            Transform[] B = _rig.B;
            return (B[a + 1].position - (B[a].position + B[a + 2].position) * 0.5f).normalized;
        }

        Body Mix(Body a, Body c, float t)
        {
            Body b;
            b.hip = Vector3.Lerp(a.hip, c.hip, t);
            b.pel = Quaternion.Slerp(a.pel, c.pel, t);
            b.chest = Quaternion.Slerp(a.chest, c.chest, t);
            b.head = Quaternion.Slerp(a.head, c.head, t);
            b.board = Vector3.Lerp(a.board, c.board, t);
            b.boardQ = Quaternion.Slerp(a.boardQ, c.boardQ, t);
            b.handL = Vector3.Lerp(a.handL, c.handL, t); b.handR = Vector3.Lerp(a.handR, c.handR, t);
            b.kneeL = Vector3.Slerp(a.kneeL, c.kneeL, t); b.kneeR = Vector3.Slerp(a.kneeR, c.kneeR, t);
            b.elbowL = Vector3.Slerp(a.elbowL, c.elbowL, t); b.elbowR = Vector3.Slerp(a.elbowR, c.elbowR, t);
            if (t > 0f && t < 1f)
            {
                // Ease the pelvis toward the deck if the blend overreaches.
                for (int s = 0; s < 2; s++)
                {
                    Vector3 d = _rig.AnkleTarget(s == 0, b.board, b.boardQ) - (b.hip + b.pel * _rig.RestOffset(s == 0 ? RiderPoser.ThighL : RiderPoser.ThighR));
                    float max = _rig.LegReach * 0.97f;
                    if (d.magnitude > max) b.hip += d.normalized * (d.magnitude - max);
                }
            }
            return b;
        }

        void FinishGetUp()
        {
            _getting = false;
            Recovered = true;
            LastRecoverSeconds = _t + GetUpSeconds;
            ReleaseRoot();
            if (_rb != null && !_rb.isKinematic) { RiderPhysics.SetVelocity(_rb, new Vector3(0, 0, 2f)); _rb.angularVelocity = Vector3.zero; }
            if (_player != null) _player.NotifyRagdollRecovered(2f);
            if (_rival != null) _rival.NotifyRagdollRecovered(2f);
            _rig.ResetState();
        }
    }
}
