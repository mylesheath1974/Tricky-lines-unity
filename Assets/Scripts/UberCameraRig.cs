using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Smooth arcade chase camera that swings around and zooms in during 0.35x Uber Tricks.
    /// Lives in its own script file so Unity 2022.3 can serialize the Main Camera component.
    /// </summary>
    [DefaultExecutionOrder(0)]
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
        private Vector3 _juiceOffset;
        private float _juicePitch;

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
            _hasSnapped = true;
        }

        public void SetUberOrbitMode(bool active)
        {
            _uberOrbit = active;
            _orbitAngle = 180f;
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

        private void LateUpdate()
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
                Vector3 desiredPos = target.position + normalOffset + _juiceOffset;
                if (!_hasSnapped)
                {
                    transform.position = desiredPos;
                    _hasSnapped = true;
                }
                else
                {
                    float blend = 1f - Mathf.Exp(-followSmooth * Time.unscaledDeltaTime);
                    transform.position = Vector3.Lerp(transform.position, desiredPos, blend);
                }
                transform.LookAt(target.position + lookAheadOffset);
                if (Mathf.Abs(_juicePitch) > 0.01f)
                {
                    transform.rotation *= Quaternion.Euler(_juicePitch, 0f, 0f);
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
