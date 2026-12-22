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

            ApplyRideStance();

            string desired = ResolveDesiredState();
            if (desired != _currentState)
            {
                CrossFadeSafe(desired);
            }
        }

        private void ApplyRideStance()
        {
            Vector3 travel = transform.parent != null ? transform.parent.forward : Vector3.forward;
            ApplySnowboardStance(animator, transform, travel);
        }

        /// <summary>
        /// Snowboard stance: board length follows travel, chest and face point
        /// across the board. Yawing the whole model cannot do this, because the
        /// board is part of the same rider and would turn with the body.
        /// </summary>
        public static void ApplySnowboardStance(Animator animator, Transform model, Vector3 travelForward)
        {
            if (model == null) return;

            travelForward.y = 0f;
            if (travelForward.sqrMagnitude < 0.0004f) travelForward = Vector3.forward;
            travelForward.Normalize();

            AlignBoardDownhill(model, travelForward);

            Vector3 face;
            if (!TryGetPosedFaceDirection(animator, model, out face)) return;

            Vector3 across = Vector3.Cross(Vector3.up, travelForward);
            if (across.sqrMagnitude < 0.0004f) return;
            across.Normalize();

            // Face across the board and slightly downhill so the chase camera
            // sees the back or back three-quarter, not the face.
            Vector3 desiredA = (across + travelForward * 0.4f).normalized;
            Vector3 desiredB = (-across + travelForward * 0.4f).normalized;
            Vector3 desiredFace = Vector3.Dot(face, desiredB) > Vector3.Dot(face, desiredA) ? desiredB : desiredA;

            Transform spine = null;
            if (animator != null && animator.isHuman)
            {
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (spine == null) spine = animator.GetBoneTransform(HumanBodyBones.Chest);
            }
            if (spine == null) spine = FindChildContaining(model, "spine");
            if (spine == null) return;

            float yaw = Vector3.SignedAngle(face, desiredFace, Vector3.up);
            if (Mathf.Abs(yaw) > 0.5f)
            {
                spine.Rotate(0f, yaw, 0f, Space.World);
            }
        }

        private static void AlignBoardDownhill(Transform model, Vector3 travelForward)
        {
            Transform board = FindChildContaining(model, "jett_board");
            if (board == null) board = FindChildContaining(model, "board");
            if (board == null) return;

            Vector3 lengthDir;
            if (!TryGetBoardLength(board, out lengthDir)) return;

            lengthDir.y = 0f;
            if (lengthDir.sqrMagnitude < 0.0004f) return;
            lengthDir.Normalize();
            if (Vector3.Dot(lengthDir, travelForward) < 0f) lengthDir = -lengthDir;

            float yaw = Vector3.SignedAngle(lengthDir, travelForward, Vector3.up);
            if (Mathf.Abs(yaw) > 0.5f)
            {
                board.Rotate(0f, yaw, 0f, Space.World);
            }
        }

        private static bool TryGetBoardLength(Transform board, out Vector3 lengthDir)
        {
            lengthDir = board.forward;
            Mesh mesh = null;
            MeshFilter filter = board.GetComponent<MeshFilter>();
            if (filter == null) filter = board.GetComponentInChildren<MeshFilter>(true);
            if (filter != null) mesh = filter.sharedMesh;
            if (mesh == null)
            {
                SkinnedMeshRenderer skinned = board.GetComponent<SkinnedMeshRenderer>();
                if (skinned == null) skinned = board.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (skinned != null) mesh = skinned.sharedMesh;
            }
            if (mesh == null) return false;

            Vector3 size = mesh.bounds.size;
            Vector3 local = Vector3.right;
            if (size.y >= size.x && size.y >= size.z) local = Vector3.up;
            else if (size.z >= size.x && size.z >= size.y) local = Vector3.forward;

            Transform meshTransform = filter != null ? filter.transform : board;
            lengthDir = meshTransform.TransformDirection(local);
            return lengthDir.sqrMagnitude > 0.0004f;
        }

        public static bool TryGetPosedFaceDirection(Animator animator, Transform model, out Vector3 face)
        {
            face = Vector3.forward;
            if (model == null) return false;

            Transform head = null;
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            if (head == null) head = FindChildContaining(model, "head");

            Transform lens = FindLens(model);
            if (head == null || lens == null) return false;

            Bounds lensBounds;
            if (!TryRendererBounds(lens, out lensBounds)) return false;

            face = lensBounds.center - head.position;
            face.y = 0f;
            return face.sqrMagnitude > 0.0004f;
        }

        private static Transform FindLens(Transform model)
        {
            Transform[] children = model.GetComponentsInChildren<Transform>(true);
            Transform fallback = null;
            for (int i = 0; i < children.Length; i++)
            {
                string name = children[i].name;
                if (string.IsNullOrEmpty(name)) continue;
                if (name.IndexOf("strap", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (name.IndexOf("lens", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("mirror", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return children[i];
                }
                if (fallback == null && name.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    fallback = children[i];
                }
            }
            return fallback;
        }

        private static Transform FindChildContaining(Transform model, string token)
        {
            Transform[] children = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return children[i];
                }
            }
            return null;
        }

        private static bool TryRendererBounds(Transform root, out Bounds bounds)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bounds = new Bounds(root.position, Vector3.zero);
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return true;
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
