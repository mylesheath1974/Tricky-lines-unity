using System.Collections.Generic;
using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// Competitive SSX-style Pack Rival AI with rubber-banding so the 5-rival pack
    /// stays tightly contested around Jett, carves dynamically, hits kickers, and tracks race placement.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(RagdollShoveHandler))]
    public class PackRivalAI : MonoBehaviour
    {
        public static readonly List<PackRivalAI> ActiveRivals = new List<PackRivalAI>();

        [Header("Rival Profile")]
        public string rivalName = "Rival";
        public float baseSpeed = 29f;
        public float rubberBandStrength = 0.22f;
        public float laneChangeInterval = 2.4f;
        public float slopeHalfWidth = 19f;
        public Transform visualRoot;

        public Transform playerTarget;

        private Rigidbody _rb;
        private RagdollShoveHandler _shoveHandler;
        private float _targetLaneX;
        private float _laneTimer;
        private float _personalBias;
        private float _visualSteerX;
        private Animator _cachedAnimator;
        private float _recoverRamp;

        private void OnEnable()
        {
            if (!ActiveRivals.Contains(this)) ActiveRivals.Add(this);
        }

        private void OnDisable()
        {
            ActiveRivals.Remove(this);
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _shoveHandler = GetComponent<RagdollShoveHandler>();
            RiderRagdoll.Ensure(gameObject);
            BindVisualRoot();
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _personalBias = Random.Range(-1.8f, 2.2f);
            _targetLaneX = transform.position.x;
            _laneTimer = Random.Range(0.5f, laneChangeInterval);
        }

        private void FixedUpdate()
        {
            if (_shoveHandler != null && _shoveHandler.IsKnockedDown)
            {
                return;
            }

            _laneTimer -= Time.fixedDeltaTime;
            if (_laneTimer <= 0f)
            {
                _laneTimer = laneChangeInterval + Random.Range(-0.6f, 0.9f);
                float cx = MountainCourse.GetMainCenterX(transform.position.z + 35f);
                float hw = Mathf.Min(slopeHalfWidth, MountainCourse.GetMainHalfWidth(transform.position.z + 35f) - 4f);
                _targetLaneX = cx + Random.Range(-hw, hw);
            }

            float targetSpeed = baseSpeed + _personalBias;
            if (playerTarget != null)
            {
                float dz = playerTarget.position.z - transform.position.z;
                // Gentle rubber-banding keeps the pack thrilling without feeling unfair
                targetSpeed += Mathf.Clamp(dz * rubberBandStrength, -5.5f, 8.5f);
            }

            float dx = _targetLaneX - transform.position.x;
            float steerX = Mathf.Clamp(dx * 1.4f, -12f, 12f);

            Vector3 vel = RiderPhysics.GetVelocity(_rb);
            if (_recoverRamp > 0f)
            {
                _recoverRamp -= Time.fixedDeltaTime;
                vel.z = Mathf.MoveTowards(vel.z, targetSpeed, 12f * Time.fixedDeltaTime);
            }
            else vel.z = Mathf.Lerp(vel.z, targetSpeed, 4f * Time.fixedDeltaTime);
            vel.x = Mathf.Lerp(vel.x, steerX, 5f * Time.fixedDeltaTime);
            MountainCourse.SampleSlopeDerivatives(transform.position.x, transform.position.z, out float dydx, out float dydz);
            float surfY = MountainCourse.SampleHeight(transform.position.x, transform.position.z);
            if (transform.position.y <= surfY + 1.1f)
            {
                vel.y = dydz * vel.z + dydx * vel.x - 2.0f;
                if (transform.position.y < surfY - 0.1f)
                {
                    Vector3 rp = transform.position; rp.y = surfY + 0.05f;
                    transform.position = rp; _rb.position = rp;
                }
            }
            RiderPhysics.SetVelocity(_rb, vel);
            _visualSteerX = steerX;
        }

        public void NotifyRagdollRecovered(float speed)
        {
            _recoverRamp = 2.5f;
            _visualSteerX = 0f;
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.PackRivalAI);
            LateUpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.PackRivalAI);
        }

        private void LateUpdateBody()
        {
            // Same ride-clip crouch as Jett, even if the rival bridge did not bind.
            BindVisualRoot();
            if (visualRoot == null) return;
            RiderRagdoll ragdoll = GetComponent<RiderRagdoll>();
            if (ragdoll != null && ragdoll.PoseLocked) return;
            if (_shoveHandler != null && _shoveHandler.IsKnockedDown) return;

            if (RiderPoser.For(transform) != null)
            {
                visualRoot.localRotation = Quaternion.identity;
                return;
            }

            if (visualRoot != null)
            {
                float roll = -Mathf.Clamp(_visualSteerX / 12f, -1f, 1f) * 22f;
                visualRoot.localRotation = Quaternion.Slerp(
                    visualRoot.localRotation,
                    Quaternion.Euler(0f, _visualSteerX * 1.2f, roll),
                    8f * Time.deltaTime);
            }

            if (_cachedAnimator == null) _cachedAnimator = visualRoot.GetComponentInChildren<Animator>();
            Animator animator = _cachedAnimator;
            Transform model = animator != null ? animator.transform : visualRoot;
            if (animator != null && animator.runtimeAnimatorController != null
                && animator.HasState(0, Animator.StringToHash(JettAnimatorBridge.CarveFlow))
                && !animator.GetCurrentAnimatorStateInfo(0).IsName(JettAnimatorBridge.CarveFlow)
                && !animator.GetCurrentAnimatorStateInfo(0).IsName(JettAnimatorBridge.JumpIndyGrab)
                && !animator.GetCurrentAnimatorStateInfo(0).IsName(JettAnimatorBridge.ShoveCheck))
            {
                animator.Play(JettAnimatorBridge.CarveFlow, 0, 0f);
                animator.Update(0f);
            }
            JettAnimatorBridge.ApplySnowboardStance(animator, model, transform.forward);
        }

        private void BindVisualRoot()
        {
            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                if (found != null) visualRoot = found;
            }

            if (visualRoot != null && _cachedAnimator == null)
            {
                _cachedAnimator = visualRoot.GetComponentInChildren<Animator>();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            RiderRagdoll ragdoll = GetComponent<RiderRagdoll>();
            if (ragdoll != null && ragdoll.PoseLocked) return;
            if (other.CompareTag("Kicker") && _rb != null)
            {
                KickerLaunch kicker = other.GetComponent<KickerLaunch>();
                Vector3 v = RiderPhysics.GetVelocity(_rb);
                v.y = kicker != null ? kicker.launchSpeed : 16f;
                RiderPhysics.SetVelocity(_rb, v);
                if (kicker != null && transform.position.y < kicker.lipHeight)
                {
                    Vector3 pos = transform.position;
                    pos.y = kicker.lipHeight;
                    transform.position = pos;
                }
            }
        }

        /// <summary>
        /// Computes 1-based race placement (1st..6th) for the player against all active rivals.
        /// </summary>
        public static int ComputePlayerRank(float playerZ)
        {
            int ahead = 0;
            for (int i = 0; i < ActiveRivals.Count; i++)
            {
                if (ActiveRivals[i] != null && ActiveRivals[i].transform.position.z > playerZ)
                {
                    ahead++;
                }
            }
            return ahead + 1;
        }
    }
}
