using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Drives Jett v2's Humanoid Animator from live snowboarder state.
    /// Uses CrossFadeInFixedTime and falls back safely if a clip/state is missing.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class JettAnimatorBridge : MonoBehaviour
    {
        public const string IdleLounge = "Idle_Lounge";
        public const string CarveFlow = "Carve_Flow";
        public const string JumpIndyGrab = "Jump_Indy_Grab";
        public const string UberSuperman = "Uber_Superman";
        public const string RailGrindBalance = "Rail_Grind_Balance";
        public const string ShoveCheck = "Shove_Check";

        [Header("References")]
        public Animator animator;
        public SnowboardController controller;
        public UberTrickSystem uberSystem;
        public RagdollShoveHandler shoveHandler;
        public PackRivalAI rival;

        [Header("Blending")]
        public float crossFadeSeconds = 0.12f;
        public float idleSpeedThreshold = 5.5f;
        public float shoveHoldSeconds = 0.55f;

        public string CurrentState => _currentState;
        public bool HasAnimator => animator != null && animator.runtimeAnimatorController != null;

        private string _currentState;
        private float _shoveUntil;
        private bool _bound;
        private bool _facingAligned;

        private void Awake()
        {
            BindIfNeeded();
        }

        private void OnEnable()
        {
            BindIfNeeded();
        }

        private void OnDisable()
        {
            Unbind();
        }

        public void BindIfNeeded()
        {
            if (controller == null) controller = GetComponentInParent<SnowboardController>();
            if (uberSystem == null) uberSystem = GetComponentInParent<UberTrickSystem>();
            if (shoveHandler == null) shoveHandler = GetComponentInParent<RagdollShoveHandler>();
            if (rival == null) rival = GetComponentInParent<PackRivalAI>();
            if (animator == null) animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            if (!_bound && controller != null)
            {
                controller.OnShoveStarted += HandleShoveStarted;
                _bound = true;
            }
        }

        private void Unbind()
        {
            if (_bound && controller != null)
            {
                controller.OnShoveStarted -= HandleShoveStarted;
            }
            _bound = false;
        }

        private void HandleShoveStarted(int _)
        {
            _shoveUntil = Time.time + shoveHoldSeconds;
            CrossFadeSafe(ShoveCheck);
        }

        private void LateUpdate()
        {
            if (!HasAnimator) return;
            if (controller == null && rival == null) return;

            AlignPosedFacingDownhill();

            string desired = ResolveDesiredState();
            if (desired != _currentState)
            {
                CrossFadeSafe(desired);
            }
        }

        private void AlignPosedFacingDownhill()
        {
            if (_facingAligned) return;
            if (animator != null) animator.Update(0f);

            Transform goggles = FindGoggles();
            if (goggles == null)
            {
                _facingAligned = true;
                return;
            }

            Bounds goggleBounds;
            if (!TryBounds(goggles, out goggleBounds)) 
            {
                _facingAligned = true;
                return;
            }

            Bounds bodyBounds;
            if (!TryBodyBounds(goggles, out bodyBounds))
            {
                _facingAligned = true;
                return;
            }

            Vector3 face = goggleBounds.center - bodyBounds.center;
            face.y = 0f;
            Vector3 downhill = transform.parent != null ? transform.parent.forward : Vector3.forward;
            downhill.y = 0f;
            if (face.sqrMagnitude > 0.0004f && downhill.sqrMagnitude > 0.0004f &&
                Vector3.Dot(face.normalized, downhill.normalized) < 0.15f)
            {
                transform.Rotate(0f, 180f, 0f, Space.World);
            }

            _facingAligned = true;
        }

        private Transform FindGoggles()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] == transform) continue;
                if (children[i].name.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return children[i];
                }
            }
            return null;
        }

        private static bool TryBounds(Transform root, out Bounds bounds)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bounds = new Bounds(root.position, Vector3.zero);
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return true;
        }

        private bool TryBodyBounds(Transform goggles, out Bounds bounds)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bounds = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Transform candidate = renderers[i].transform;
                if (candidate == goggles || candidate.IsChildOf(goggles)) continue;
                if (candidate.name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!any)
                {
                    bounds = renderers[i].bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }
            return any;
        }

        private string ResolveDesiredState()
        {
            if (controller == null && rival != null)
            {
                return ResolveRivalState();
            }

            if (Time.time < _shoveUntil || (shoveHandler != null && shoveHandler.IsKnockedDown))
            {
                return FirstAvailable(ShoveCheck, CarveFlow, IdleLounge);
            }

            if (uberSystem != null && uberSystem.IsUberActive)
            {
                return FirstAvailable(UberSuperman, JumpIndyGrab, CarveFlow);
            }

            if (controller.IsGrinding)
            {
                return FirstAvailable(RailGrindBalance, CarveFlow, IdleLounge);
            }

            if (!controller.IsGrounded)
            {
                return FirstAvailable(JumpIndyGrab, CarveFlow, IdleLounge);
            }

            bool moving = controller.CurrentSpeedMph > idleSpeedThreshold && !controller.RaceFinished;
            if (moving)
            {
                return FirstAvailable(CarveFlow, IdleLounge);
            }

            return FirstAvailable(IdleLounge, CarveFlow);
        }

        private string ResolveRivalState()
        {
            if (shoveHandler != null && shoveHandler.IsKnockedDown)
            {
                return FirstAvailable(ShoveCheck, CarveFlow, IdleLounge);
            }

            Rigidbody body = rival != null ? rival.GetComponent<Rigidbody>() : null;
            float vertical = body != null ? body.velocity.y : 0f;
            if (vertical > 3.2f)
            {
                return FirstAvailable(JumpIndyGrab, CarveFlow, IdleLounge);
            }

            return FirstAvailable(CarveFlow, IdleLounge);
        }

        private string FirstAvailable(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (HasState(names[i])) return names[i];
            }
            return names.Length > 0 ? names[0] : IdleLounge;
        }

        private bool HasState(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return false;
            return animator.HasState(0, Animator.StringToHash(stateName));
        }

        private void CrossFadeSafe(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return;

            if (!HasState(stateName))
            {
                string fallback = FirstAvailable(CarveFlow, IdleLounge, JumpIndyGrab);
                if (!HasState(fallback)) return;
                stateName = fallback;
            }

            animator.CrossFadeInFixedTime(stateName, Mathf.Max(0.02f, crossFadeSeconds), 0);
            _currentState = stateName;
        }
    }
}
