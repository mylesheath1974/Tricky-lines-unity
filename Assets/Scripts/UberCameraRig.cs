using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Smooth arcade chase camera that swings around and zooms in during 0.35x Uber Tricks.
    /// Lives in its own script file so Unity 2022.3 can serialize the Main Camera component.
    /// </summary>
    [DefaultExecutionOrder(400)]
    public class UberCameraRig : MonoBehaviour
    {
        public Transform target;
        public Vector3 normalOffset = new Vector3(0f, 2.45f, -5.8f);
        public Vector3 lookAheadOffset = new Vector3(0f, 1.2f, 8.5f);
        public float followSmooth = 8f;
        public float uberOrbitSpeed = 145f;
        public float uberOrbitRadius = 3.2f;
        public float uberHeight = 1.7f;

        private bool _uberOrbit;
        private float _orbitAngle;
        private bool _hasSnapped;
        private Vector3 _juiceOffset;
        private float _juicePitch;
        private Vector3 _avalancheShakeOffset;
        private float _avalancheShakeRoll;
        private Vector3 _followVelocity;
        private float _crashLook;

        public bool UberOrbitActive => _uberOrbit;

        private void Awake()
        {
            EnsureTarget();
        }

        public void SnapToChase()
        {
            EnsureTarget();
            if (target == null) return;
            transform.position = target.position + normalOffset;
            transform.LookAt(target.position + lookAheadOffset);
            _followVelocity = Vector3.zero;
            _crashLook = 0f;
            _hasSnapped = true;
        }

        public void SetUberOrbitMode(bool active)
        {
            _uberOrbit = active;
            _orbitAngle = 180f;
            if (active) SnapCloseToRider();
        }

        public void SnapCloseToRider()
        {
            EnsureTarget();
            if (target == null) return;
            Vector3 close = target.position + new Vector3(0f, uberHeight, -uberOrbitRadius);
            transform.position = close;
            transform.LookAt(target.position + Vector3.up * 1.1f);
            _followVelocity = Vector3.zero;
            _hasSnapped = true;
        }

        /// <summary>
        /// Air/shake framing applied on top of the chase pose. The rig owns the
        /// follow lerp, so these offsets cannot accumulate across frames.
        /// </summary>
        public void SetJuice(Vector3 worldOffset, float pitchDegrees)
        {
            _juiceOffset = worldOffset;
            _juicePitch = pitchDegrees;
        }

        public void SetAvalancheShake(Vector3 worldOffset, float rollDegrees)
        {
            _avalancheShakeOffset = worldOffset;
            _avalancheShakeRoll = rollDegrees;
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.UberCameraRig);
            LateUpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.UberCameraRig);
        }

        private void LateUpdateBody()
        {
            EnsureTarget();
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
                // Follow the interpolated rider transform in LateUpdate. A short
                // SmoothDamp keeps the chase readable without physics-rate stepping.
                Vector3 follow = target.position;
                RiderRagdoll ragdoll = target.GetComponent<RiderRagdoll>();
                if (ragdoll != null && ragdoll.PoseLocked && ragdoll.Pelvis != null) follow = ragdoll.Pelvis.position;
                Vector3 desiredPos = follow + normalOffset + _juiceOffset + _avalancheShakeOffset;
                SnowboardController rider = target.GetComponent<SnowboardController>();
                bool airborne = rider != null && rider.IsAirborne;
                if (ragdoll != null && ragdoll.PoseLocked)
                {
                    desiredPos = follow + new Vector3(3.6f, 1.15f, -1.2f);
                    if (desiredPos.y < follow.y + 0.7f) desiredPos.y = follow.y + 0.7f;
                    if (desiredPos.y < 0.85f) desiredPos.y = 0.85f;
                    RaycastHit block;
                    if (Physics.Linecast(desiredPos, follow + Vector3.up * 0.3f, out block, ~0, QueryTriggerInteraction.Ignore)
                        && block.collider != null
                        && block.collider.transform != target
                        && !block.collider.transform.IsChildOf(target))
                    {
                        desiredPos = follow + new Vector3(-3.4f, 1.4f, -0.6f);
                    }
                }
                if (airborne && (ragdoll == null || !ragdoll.PoseLocked))
                {
                    // Stay close and look at the rider so a spin stays centered.
                    desiredPos = target.position + new Vector3(0f, 1.8f, -4.6f) + _juiceOffset * 0.35f;
                }
                // Keep camera smoothly inside the Ice Cave ceiling and above the sculpted snow floor
                float camFloorY = MountainCourse.SampleHeight(desiredPos.x, desiredPos.z);
                if (MountainCourse.IsInsideIceCave(desiredPos.x, desiredPos.z, out float cFloor, out float cCeil))
                {
                    desiredPos.y = Mathf.Clamp(desiredPos.y, cFloor + 1.35f, cCeil - 2.1f);
                }
                else
                {
                    desiredPos.y = Mathf.Max(desiredPos.y, camFloorY + 1.25f);
                }
                if (!_hasSnapped)
                {
                    transform.position = desiredPos;
                    _hasSnapped = true;
                }
                else
                {
                    float smoothTime = 1f / Mathf.Max(8f, followSmooth * 2.4f);
                    transform.position = Vector3.SmoothDamp(
                        transform.position,
                        desiredPos,
                        ref _followVelocity,
                        smoothTime,
                        Mathf.Infinity,
                        Time.deltaTime);
                }

                Vector3 aheadPos = follow + lookAheadOffset;
                float aheadSnowY = MountainCourse.SampleHeight(aheadPos.x, aheadPos.z);
                aheadPos.y = Mathf.Min(aheadPos.y, aheadSnowY + 2.4f);
                Vector3 lookPoint = airborne ? follow + Vector3.up * 0.85f : aheadPos;
                if (ragdoll != null && ragdoll.PoseLocked) { lookPoint = follow + Vector3.up * 0.4f; _crashLook = 1f; }
                else if (_crashLook > 0f)
                {
                    // Keep the rider in frame while the camera swings back behind him.
                    _crashLook = Mathf.MoveTowards(_crashLook, 0f, Time.deltaTime / 0.6f);
                    lookPoint = Vector3.Lerp(lookPoint, follow + Vector3.up * 0.9f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, _crashLook * 1.6f)));
                }
                transform.LookAt(lookPoint);
                if (Mathf.Abs(_juicePitch) > 0.01f || Mathf.Abs(_avalancheShakeRoll) > 0.01f)
                {
                    transform.rotation *= Quaternion.Euler(_juicePitch, 0f, _avalancheShakeRoll);
                }
            }
        }

        private void EnsureTarget()
        {
            if (target != null) return;
            SnowboardController rider = FindObjectOfType<SnowboardController>();
            if (rider != null) target = rider.transform;
        }
    }
}
