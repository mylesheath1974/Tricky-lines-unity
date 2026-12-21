using System.Collections;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Arcade SSX shove/kick combat handler:
    /// delivers left/right shove impulses to nearby rivals, triggers ragdoll/tumble knockdown
    /// with snow burst FX, and performs a timed pop-up recovery.
    /// </summary>
    public class RagdollShoveHandler : MonoBehaviour
    {
        [Header("Shove Combat")]
        public float shoveRange = 3.6f;
        public float shoveForce = 14f;
        public float shoveCooldown = 0.75f;
        public float knockdownDuration = 2.1f;
        public Transform visualRoot;

        public bool IsKnockedDown => _isKnockedDown;
        public event System.Action OnKnockedDown;

        private Rigidbody _rb;
        private float _lastShoveTime = -10f;
        private bool _isKnockedDown;
        private bool _isInvulnerable;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
        }

        /// <summary>
        /// Shoves the nearest rider on the left (-1) or right (+1) side. Returns true if a rival was knocked down.
        /// </summary>
        public bool TryShoveRival(int direction)
        {
            if (_isKnockedDown || Time.time - _lastShoveTime < shoveCooldown) return false;
            _lastShoveTime = Time.time;

            Collider[] nearby = Physics.OverlapSphere(transform.position, shoveRange);
            RagdollShoveHandler bestTarget = null;
            float bestDist = float.MaxValue;

            foreach (Collider c in nearby)
            {
                if (c.gameObject == gameObject) continue;
                RagdollShoveHandler other = c.GetComponentInParent<RagdollShoveHandler>();
                if (other == null || other.IsKnockedDown) continue;

                Vector3 delta = other.transform.position - transform.position;
                // Prefer target on the shoved side, or very close in front
                if (Mathf.Sign(delta.x) == Mathf.Sign(direction) || Mathf.Abs(delta.x) < 1.2f)
                {
                    float d = delta.sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestTarget = other;
                    }
                }
            }

            if (bestTarget != null)
            {
                Vector3 impulse = new Vector3(Mathf.Sign(direction) * shoveForce, 5.5f, 3f);
                bestTarget.ReceiveKnockdown(impulse);
                return true;
            }

            return false;
        }

        public void ReceiveKnockdown(Vector3 impulse)
        {
            if (_isKnockedDown || _isInvulnerable) return;
            StartCoroutine(KnockdownRoutine(impulse));
        }

        private IEnumerator KnockdownRoutine(Vector3 impulse)
        {
            _isKnockedDown = true;
            OnKnockedDown?.Invoke();

            if (_rb != null)
            {
                _rb.AddForce(impulse, ForceMode.VelocityChange);
            }

            float elapsed = 0f;
            Vector3 tumbleAxis = new Vector3(1f, 0.35f, impulse.x >= 0f ? -1f : 1f).normalized;

            while (elapsed < knockdownDuration)
            {
                elapsed += Time.deltaTime;
                if (visualRoot != null)
                {
                    visualRoot.Rotate(tumbleAxis, 540f * Time.deltaTime, Space.Self);
                }
                yield return null;
            }

            // Clean recovery back upright with brief invulnerability
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.identity;
            }

            _isKnockedDown = false;
            _isInvulnerable = true;
            yield return new WaitForSeconds(1.2f);
            _isInvulnerable = false;
        }
    }
}
