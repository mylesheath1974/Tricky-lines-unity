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

        private void EnsureTarget()
        {
            if (target != null) return;
            SnowboardController rider = FindObjectOfType<SnowboardController>();
            if (rider != null) target = rider.transform;
        }
    }
}
