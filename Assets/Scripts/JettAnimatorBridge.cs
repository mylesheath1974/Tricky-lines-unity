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
            AlignFeetAlongBoard(animator, model, travelForward);
            AlignChestAcrossBoard(animator, model, travelForward);
        }

        private static void AlignBoardDownhill(Transform model, Vector3 travelForward)
        {
            Transform board = FindBoard(model);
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

        private static void AlignFeetAlongBoard(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform hips = Bone(animator, model, HumanBodyBones.Hips, "hips");
            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (hips == null || leftFoot == null || rightFoot == null) return;

            Vector3 span = rightFoot.position - leftFoot.position;
            span.y = 0f;
            if (span.sqrMagnitude < 0.0004f) return;
            span.Normalize();

            // The ride clips keep the feet side by side. Yaw the hips so that
            // span lies along the board, one foot toward the nose and one toward the tail.
            float hipYaw = Vector3.SignedAngle(span, travelForward, Vector3.up);
            if (Mathf.Abs(hipYaw) > 90f)
            {
                hipYaw += hipYaw > 0f ? -180f : 180f;
            }
            if (Mathf.Abs(hipYaw) > 1f)
            {
                hips.Rotate(0f, hipYaw, 0f, Space.World);
            }

            Vector3 across = Vector3.Cross(Vector3.up, travelForward).normalized;
            AimFootAcrossBoard(animator, model, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, "leftfoot", across);
            AimFootAcrossBoard(animator, model, HumanBodyBones.RightFoot, HumanBodyBones.RightToes, "rightfoot", across);
            BendKnee(animator, model, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, "leftupleg");
            BendKnee(animator, model, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, "rightupleg");
        }

        private static void AimFootAcrossBoard(Animator animator, Transform model, HumanBodyBones footBone, HumanBodyBones toeBone, string footToken, Vector3 across)
        {
            Transform foot = Bone(animator, model, footBone, footToken);
            if (foot == null) return;

            Vector3 toeDir = foot.forward;
            Transform toe = animator != null && animator.isHuman ? animator.GetBoneTransform(toeBone) : null;
            if (toe != null)
            {
                toeDir = toe.position - foot.position;
            }
            toeDir.y = 0f;
            if (toeDir.sqrMagnitude < 0.0004f) return;
            toeDir.Normalize();

            Vector3 desired = across;
            if (Vector3.Dot(toeDir, desired) < 0f) desired = -desired;
            float yaw = Vector3.SignedAngle(toeDir, desired, Vector3.up);
            if (Mathf.Abs(yaw) > 1f)
            {
                foot.Rotate(0f, yaw, 0f, Space.World);
            }
        }

        private static void BendKnee(Animator animator, Transform model, HumanBodyBones upperBone, HumanBodyBones lowerBone, string upperToken)
        {
            Transform upper = Bone(animator, model, upperBone, upperToken);
            Transform lower = animator != null && animator.isHuman ? animator.GetBoneTransform(lowerBone) : null;
            if (upper == null || lower == null) return;

            Vector3 thigh = lower.position - upper.position;
            if (thigh.sqrMagnitude < 0.0004f) return;
            // Keep a riding crouch if the clip left the leg nearly straight.
            if (Vector3.Dot(thigh.normalized, Vector3.down) > 0.92f)
            {
                upper.Rotate(18f, 0f, 0f, Space.Self);
            }
        }

        private static void AlignChestAcrossBoard(Animator animator, Transform model, Vector3 travelForward)
        {
            Vector3 face;
            if (!TryGetPosedFaceDirection(animator, model, out face)) return;

            Vector3 across = Vector3.Cross(Vector3.up, travelForward);
            if (across.sqrMagnitude < 0.0004f) return;
            across.Normalize();

            Vector3 desiredA = (across + travelForward * 0.45f).normalized;
            Vector3 desiredB = (-across + travelForward * 0.45f).normalized;
            Vector3 desiredFace = Vector3.Dot(face, desiredB) > Vector3.Dot(face, desiredA) ? desiredB : desiredA;
            // Never finish with the face pointing back at the chase camera.
            if (Vector3.Dot(desiredFace, travelForward) < 0.15f)
            {
                desiredFace = (desiredFace + travelForward).normalized;
            }

            Transform spine = Bone(animator, model, HumanBodyBones.Spine, "spine");
            if (spine == null) spine = Bone(animator, model, HumanBodyBones.Chest, "chest");
            if (spine == null) return;

            float yaw = Vector3.SignedAngle(face, desiredFace, Vector3.up);
            if (Mathf.Abs(yaw) > 0.5f)
            {
                spine.Rotate(0f, yaw, 0f, Space.World);
            }
        }

        private static Transform Bone(Animator animator, Transform model, HumanBodyBones bone, string token)
        {
            if (animator != null && animator.isHuman)
            {
                Transform found = animator.GetBoneTransform(bone);
                if (found != null) return found;
            }
            return FindChildContaining(model, token);
        }

        private static Transform FindBoard(Transform model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            Transform best = null;
            float bestSize = -1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                string name = renderers[i].name;
                if (name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("topsheet", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                Vector3 size = renderers[i].bounds.size;
                float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                if (longest > bestSize)
                {
                    bestSize = longest;
                    best = renderers[i].transform;
                }
            }
            if (best != null) return best;
            Transform board = FindChildContaining(model, "jett_board");
            return board != null ? board : FindChildContaining(model, "board");
        }

        private static bool TryGetBoardLength(Transform board, out Vector3 lengthDir)
        {
            lengthDir = board.forward;
            Renderer renderer = board.GetComponent<Renderer>();
            if (renderer == null) renderer = board.GetComponentInChildren<Renderer>(true);
            if (renderer == null) return false;

            // World bounds are reliable here because the ride clips keep the board axis-aligned
            // until this LateUpdate yaw. The long horizontal side is the board length.
            Vector3 size = renderer.bounds.size;
            lengthDir = size.x >= size.z ? Vector3.right : Vector3.forward;
            return true;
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
