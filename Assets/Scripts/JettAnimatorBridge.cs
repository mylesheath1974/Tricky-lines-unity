using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Drives Jett v2's Humanoid Animator from live snowboarder state.
    /// Uses CrossFadeInFixedTime and falls back safely if a clip/state is missing.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(40)]
    public class JettAnimatorBridge : MonoBehaviour
    {
        public const string IdleLounge = "Idle_Lounge";
        public const string CarveFlow = "Carve_Flow";
        public const string JumpIndyGrab = "Jump_Indy_Grab";
        public const string UberSuperman = "Uber_Superman";
        public const string RailGrindBalance = "Rail_Grind_Balance";
        public const string ShoveCheck = "Shove_Check";

        /// <summary>
        /// Play Mode diagnostics that bake meshes, search the scene, and allocate
        /// large log strings. Off by default so a normal ride stays smooth.
        /// </summary>
        public static bool VerboseDiagnostics = false;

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
        private float _diagUntil;
        private float _nextDiagLog;
        private string _diagLine = "";
        private static string _rivalDiagLine = "";
        private static string _drawDiagLine = "";
        private bool _drawDiagStarted;
        private static Mesh _drawBake;
        private Quaternion _lateHipsRot;
        private Quaternion _lateHeadRot;
        private bool _latePoseSaved;
        private static bool _skinRebound;
        private static bool _playModePrepared;
        private static SnowboardController _cachedPlayer;
        private static PackRivalAI[] _cachedRivals;
        private static RuntimeAnimatorController _sharedController;
        private static Avatar _sharedAvatar;
        private static readonly Dictionary<int, HumanPoseHandler> PoseHandlers = new Dictionary<int, HumanPoseHandler>();
        private static readonly Dictionary<int, HumanPose> CachedPoses = new Dictionary<int, HumanPose>();
        private static readonly Dictionary<int, int> LastStanceFrame = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> LastSkinDriveFrame = new Dictionary<int, int>();
        private static readonly Dictionary<int, Animator> CachedRiderAnimators = new Dictionary<int, Animator>();
        private static readonly Dictionary<int, Transform> CachedBoards = new Dictionary<int, Transform>();
        private static readonly Dictionary<int, SkinnedMeshRenderer> CachedBodySkins = new Dictionary<int, SkinnedMeshRenderer>();
        private static readonly Dictionary<int, Renderer[]> CachedBoardRenderers = new Dictionary<int, Renderer[]>();

        private void Awake()
        {
            BindIfNeeded();
        }

        private void OnEnable()
        {
            BindIfNeeded();
        }

        private void Start()
        {
            BindIfNeeded();
            if (!Application.isPlaying)
            {
                ApplyEditModeRidePose();
                return;
            }
            PreparePlayModeRiders();
            if (PoserFor(animator != null ? animator.transform : transform) != null) return;
            if (VerboseDiagnostics && controller != null && !_drawDiagStarted)
            {
                _drawDiagStarted = true;
                StartCoroutine(LogDrawnRiders());
            }
            if (animator == null || !HasAnimator) return;

            // Play Mode starts in the ride clip. The edit-mode Game view is posed
            // separately, because that view is drawn before Play begins.
            string start = FirstAvailable(CarveFlow, IdleLounge);
            animator.Play(start, 0, 0f);
            animator.Update(0f);
            _currentState = start;
            ApplyRideStance();
            _diagUntil = Time.time + 2f;
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnDestroy()
        {
            ReleasePoseHandler(animator);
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
                if (animator.runtimeAnimatorController == null)
                {
                    animator.runtimeAnimatorController = FindSharedController();
                }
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
            RiderPoser poser = controller != null ? RiderPoser.For(controller.transform) : null;
            if (poser != null) { poser.OnShove(); return; }
            CrossFadeSafe(ShoveCheck);
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.JettAnimatorBridge);
            LateUpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.JettAnimatorBridge);
        }

        private void LateUpdateBody()
        {
            if (!Application.isPlaying)
            {
                ApplyEditModeRidePose();
                PoseEveryRider();
                return;
            }

            BindIfNeeded();
            if (animator == null)
            {
                if (VerboseDiagnostics) ReportDiag("early-return animator=null");
                return;
            }

            if (PoserFor(animator.transform) != null) return;

            // A crash owns the bones. Ride stance and the shared pose pass
            // would freeze the rider upright and fight the ragdoll.
            if (RiderPoseLocked())
            {
                PoseEveryRider();
                return;
            }

            // Keep the ride clip on screen. CrossFade can leave Idle_Lounge, the
            // hands-on-hips pose, visible for the whole start and into the run.
            string desired = (controller == null && rival == null)
                ? CarveFlow
                : ResolveDesiredState();
            HoldState(desired);
            ApplyRideStance();
            PoseEveryRider();

            if (!HasAnimator)
            {
                if (VerboseDiagnostics) ReportDiag("stance-only hasAnimator=false");
                return;
            }

            if (VerboseDiagnostics)
            {
                ReportDiag(null);
                SaveLateBonePose();
            }
        }

        private void SaveLateBonePose()
        {
            if (animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hips != null) _lateHipsRot = hips.rotation;
            if (head != null) _lateHeadRot = head.rotation;
            _latePoseSaved = hips != null && head != null;
        }

        private bool AnimatorIsInState(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return false;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(stateName)) return true;
            return animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(stateName);
        }

        private void ReportDiag(string early)
        {
            if (!VerboseDiagnostics) return;
            if (Time.time > _diagUntil && _diagUntil > 0f) return;
            if (_diagUntil <= 0f) _diagUntil = Time.time + 2f;
            if (controller == null && rival == null && early == null) return;

            bool player = controller != null;
            if (!player && rival == null) return;

            string stateName = "none";
            float normalized = 0f;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                normalized = info.normalizedTime;
                if (info.IsName(IdleLounge)) stateName = IdleLounge;
                else if (info.IsName(CarveFlow)) stateName = CarveFlow;
                else if (info.IsName(JumpIndyGrab)) stateName = JumpIndyGrab;
                else stateName = "hash:" + info.shortNameHash;
            }

            Vector3 travel = Vector3.forward;
            if (controller != null) travel = controller.transform.forward;
            else if (rival != null) travel = rival.transform.forward;
            travel.y = 0f;
            if (travel.sqrMagnitude > 0.0004f) travel.Normalize();

            // Measure after the ride pose and the rigid turn, from the mesh that
            // is actually drawn. faceDot is face along downhill travel: +1 means
            // the camera behind the rider sees the back, -1 means the face is
            // toward the camera.
            Transform model = animator != null ? animator.transform : transform;
            float chestDot = 0f;
            float faceDot = 0f;
            Vector3 chest;
            if (TryGetChestForward(animator, model, out chest)) chestDot = Vector3.Dot(chest, travel);
            Vector3 face;
            if (TryGetStanceForward(animator, model, out face) && face.sqrMagnitude > 0.0004f)
            {
                face.y = 0f;
                if (face.sqrMagnitude > 0.0004f) faceDot = Vector3.Dot(face.normalized, travel);
            }
            bool cameraSeesFace = faceDot < -0.15f;

            bool grounded = controller != null && controller.IsGrounded;
            bool finished = controller != null && controller.RaceFinished;
            string who = player ? "Jett" : ("Rival:" + (rival != null ? rival.rivalName : name));
            string line = who
                + " state=" + stateName
                + " t=" + normalized.ToString("0.00")
                + " current=" + (_currentState ?? "null")
                + " grounded=" + grounded
                + " finished=" + finished
                + " early=" + (early ?? "no")
                + " chestDot=" + chestDot.ToString("0.00")
                + " faceDot=" + faceDot.ToString("0.00")
                + " cameraSeesFace=" + cameraSeesFace;

            if (player) _diagLine = line;
            else _rivalDiagLine = line;

            if (Time.time >= _nextDiagLog)
            {
                _nextDiagLog = Time.time + 0.25f;
                Debug.Log("[TrickyStance] " + line);
            }
        }

        private void ApplyEditModeRidePose()
        {
            BindIfNeeded();
            if (animator == null) return;

            // The Game view outside Play Mode draws the animator default state.
            // Sample Carve_Flow, then turn the rider visual as one piece.
            // animator.Update in edit mode writes the controller state over the
            // sampled ride clip. Some riders then stay in Idle_Lounge, facing
            // forward and straddling the board, while the sampled riders crouch.
            _currentState = CarveFlow;
            ApplyRideStance();
        }

        private void HoldState(string stateName)
        {
            if (animator == null || string.IsNullOrEmpty(stateName)) return;
            if (animator.runtimeAnimatorController == null) return;
            if (AnimatorIsInState(stateName))
            {
                _currentState = stateName;
                return;
            }

            animator.Play(stateName, 0, 0f);
            _currentState = stateName;
        }

        private static RuntimeAnimatorController FindSharedController()
        {
            if (_sharedController != null) return _sharedController;
            JettAnimatorBridge[] bridges = FindObjectsOfType<JettAnimatorBridge>();
            for (int i = 0; i < bridges.Length; i++)
            {
                Animator other = bridges[i] != null ? bridges[i].animator : null;
                if (other != null && other.runtimeAnimatorController != null)
                {
                    _sharedController = other.runtimeAnimatorController;
                    return _sharedController;
                }
            }
            return null;
        }

        private void OnGUI()
        {
            if (!VerboseDiagnostics) return;
            if (!Application.isPlaying) return;
            if (controller == null) return;
            if (_diagUntil > 0f && Time.time > _diagUntil) return;
            GUI.color = Color.white;
            GUI.Label(new Rect(16f, 120f, 1100f, 22f), _diagLine);
            GUI.Label(new Rect(16f, 142f, 1100f, 22f), _rivalDiagLine);
            GUI.Label(new Rect(16f, 164f, 1100f, 22f), _drawDiagLine);
        }

        private IEnumerator LogDrawnRiders()
        {
            float until = Time.time + 2f;
            float next = 0f;
            bool hidStrays = false;
            var wait = new WaitForEndOfFrame();
            while (Time.time <= until)
            {
                yield return wait;
                if (Time.time < next) continue;
                next = Time.time + 0.25f;
                LogDrawnRiderMeshes(controller != null ? controller.transform : transform);
                LogStartBonePoses();
                if (!hidStrays)
                {
                    hidStrays = true;
                    HideUnposedRiderMeshes();
                    RebindSkinsToAnimatorBones();
                }
            }
        }

        private static void LogDrawnRiderMeshes(Transform player)
        {
            Vector3 travel = player != null ? player.forward : Vector3.forward;
            travel.y = 0f;
            if (travel.sqrMagnitude > 0.0004f) travel.Normalize();
            Vector3 origin = player != null ? player.position : Vector3.zero;

            JettAnimatorBridge[] bridges = FindObjectsOfType<JettAnimatorBridge>();
            for (int i = 0; i < bridges.Length; i++)
            {
                JettAnimatorBridge bridge = bridges[i];
                if (bridge == null) continue;
                Transform posed = bridge.animator != null ? bridge.animator.transform : bridge.transform;
                Debug.Log("[TrickyDraw] bridge path=" + HierarchyPath(bridge.transform)
                    + " animator=" + HierarchyPath(posed)
                    + " modelEuler=" + posed.eulerAngles.ToString("F1")
                    + " parentEuler=" + (posed.parent != null ? posed.parent.eulerAngles.ToString("F1") : "none"));
            }

            Renderer[] renderers = FindObjectsOfType<Renderer>();
            int riderMeshes = 0;
            int strayMeshes = 0;
            string closestPath = "none";
            float closest = float.MaxValue;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is ParticleSystemRenderer) continue;
                if (!IsRiderRenderer(renderer)) continue;
                if ((renderer.bounds.center - origin).sqrMagnitude > 30f * 30f) continue;

                riderMeshes++;
                bool posed = IsUnderPosedRider(renderer.transform);
                if (!posed) strayMeshes++;

                float dist = player != null ? Vector3.Distance(renderer.bounds.center, origin) : 0f;
                if (dist < closest)
                {
                    closest = dist;
                    closestPath = HierarchyPath(renderer.transform);
                }

                string extra = "";
                SkinnedMeshRenderer skin = renderer as SkinnedMeshRenderer;
                if (skin != null)
                {
                    Transform rootBone = skin.rootBone;
                    extra += " rootBone=" + HierarchyPath(rootBone);
                    extra += " bones=" + (skin.bones != null ? skin.bones.Length : 0);
                    extra += " boneUnderBridge=" + (rootBone != null && IsUnderPosedRider(rootBone));
                    float faceDot;
                    if (TryBakeFaceDot(skin, travel, out faceDot)) extra += " bakeFaceDot=" + faceDot.ToString("0.00");
                }

                Vector3 size = renderer.bounds.size;
                extra += " longAxis=" + (size.x >= size.z ? "X" : "Z")
                    + " size=" + size.ToString("F2");

                Debug.Log("[TrickyDraw] mesh path=" + HierarchyPath(renderer.transform)
                    + " type=" + renderer.GetType().Name
                    + " posed=" + posed
                    + " pos=" + renderer.transform.position.ToString("F2")
                    + " euler=" + renderer.transform.eulerAngles.ToString("F1")
                    + " bounds=" + renderer.bounds.center.ToString("F2")
                    + extra);
            }

            _drawDiagLine = "draw riders=" + riderMeshes + " stray=" + strayMeshes + " closest=" + closestPath;
            Debug.Log("[TrickyDraw] " + _drawDiagLine);
        }

        private static void LogStartBonePoses()
        {
            JettAnimatorBridge[] bridges = FindObjectsOfType<JettAnimatorBridge>();
            for (int i = 0; i < bridges.Length; i++)
            {
                JettAnimatorBridge bridge = bridges[i];
                if (bridge == null || !bridge.ShouldLogBones()) continue;
                bridge.LogBonePose();
            }
        }

        private bool ShouldLogBones()
        {
            if (controller != null) return true;
            if (rival == null || string.IsNullOrEmpty(rival.rivalName)) return false;
            return rival.rivalName == "Torque" || rival.rivalName == "Blaze";
        }

        private void LogBonePose()
        {
            string who = controller != null ? "Jett" : rival.rivalName;
            Animator anim = animator;
            Debug.Log("[TrickyBones] " + who
                + " updateMode=" + (anim != null ? anim.updateMode.ToString() : "none")
                + " culling=" + (anim != null ? anim.cullingMode.ToString() : "none")
                + " human=" + (anim != null && anim.isHuman)
                + " avatar=" + (anim != null && anim.avatar != null ? anim.avatar.name : "null")
                + " animators=" + GetComponentsInChildren<Animator>(true).Length
                + " order=" + 40);

            LogOneBone(who, "Hips", HumanBodyBones.Hips, "hips");
            LogOneBone(who, "Spine", HumanBodyBones.Spine, "spine");
            LogOneBone(who, "Chest", HumanBodyBones.Chest, "chest");
            LogOneBone(who, "Neck", HumanBodyBones.Neck, "neck");
            LogOneBone(who, "Head", HumanBodyBones.Head, "head");
            LogOneBone(who, "LeftFoot", HumanBodyBones.LeftFoot, "leftfoot");
            LogOneBone(who, "RightFoot", HumanBodyBones.RightFoot, "rightfoot");

            Transform left = Bone(anim, transform, HumanBodyBones.LeftFoot, "leftfoot");
            Transform right = Bone(anim, transform, HumanBodyBones.RightFoot, "rightfoot");
            if (left != null && right != null)
            {
                Vector3 span = right.position - left.position;
                span.y = 0f;
                Debug.Log("[TrickyBones] " + who + " footSpan=" + span.ToString("F3")
                    + " len=" + span.magnitude.ToString("0.00"));
            }

            if (_latePoseSaved && anim != null && anim.isHuman)
            {
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                float hipsDelta = hips != null ? Quaternion.Angle(_lateHipsRot, hips.rotation) : -1f;
                float headDelta = head != null ? Quaternion.Angle(_lateHeadRot, head.rotation) : -1f;
                Debug.Log("[TrickyBones] " + who + " afterLate hipsDelta=" + hipsDelta.ToString("0.00")
                    + " headDelta=" + headDelta.ToString("0.00"));
            }

            SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform animHips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Transform animHead = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            for (int i = 0; i < skins.Length; i++)
            {
                SkinnedMeshRenderer skin = skins[i];
                if (skin == null || skin.sharedMesh == null) continue;
                Mesh mesh = skin.sharedMesh;
                int bindCount = mesh.bindposes != null ? mesh.bindposes.Length : 0;
                string bind0 = bindCount > 0 ? mesh.bindposes[0].ToString("F3") : "none";
                bool usesHips = SkinUsesBone(skin, animHips);
                bool usesHead = SkinUsesBone(skin, animHead);
                float blend = 0f;
                if (mesh.blendShapeCount > 0) blend = skin.GetBlendShapeWeight(0);
                Debug.Log("[TrickyBones] " + who
                    + " skin=" + skin.name
                    + " mesh=" + mesh.name
                    + " verts=" + mesh.vertexCount
                    + " bindposes=" + bindCount
                    + " bind0=" + bind0
                    + " blendShapes=" + mesh.blendShapeCount
                    + " blend0=" + blend.ToString("0.00")
                    + " rootBone=" + HierarchyPath(skin.rootBone)
                    + " usesAnimHips=" + usesHips
                    + " usesAnimHead=" + usesHead
                    + " bones=" + (skin.bones != null ? skin.bones.Length : 0));
            }
        }

        private void LogOneBone(string who, string label, HumanBodyBones bone, string token)
        {
            Transform t = Bone(animator, transform, bone, token);
            if (t == null)
            {
                Debug.Log("[TrickyBones] " + who + " " + label + "=missing");
                return;
            }
            Debug.Log("[TrickyBones] " + who + " " + label
                + " path=" + HierarchyPath(t)
                + " euler=" + t.eulerAngles.ToString("F1")
                + " fwd=" + t.forward.ToString("F2"));
        }

        private static bool SkinUsesBone(SkinnedMeshRenderer skin, Transform bone)
        {
            if (skin == null || bone == null || skin.bones == null) return false;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                if (skin.bones[i] == bone) return true;
            }
            return skin.rootBone == bone;
        }

        private static void RebindSkinsToAnimatorBones()
        {
            if (_skinRebound) return;
            _skinRebound = true;
            JettAnimatorBridge[] bridges = FindObjectsOfType<JettAnimatorBridge>();
            for (int b = 0; b < bridges.Length; b++)
            {
                JettAnimatorBridge bridge = bridges[b];
                if (bridge == null || bridge.animator == null || !bridge.animator.isHuman) continue;
                Transform hips = bridge.animator.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null) continue;

                Transform[] driven = bridge.transform.GetComponentsInChildren<Transform>(true);

                SkinnedMeshRenderer[] skins = bridge.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int s = 0; s < skins.Length; s++)
                {
                    SkinnedMeshRenderer skin = skins[s];
                    if (skin == null || skin.bones == null) continue;
                    if (SkinUsesBone(skin, hips)) continue;

                    Transform[] next = skin.bones;
                    int rebound = 0;
                    for (int i = 0; i < next.Length; i++)
                    {
                        if (next[i] == null) continue;
                        Transform match = FindDrivenBone(driven, next[i].name, hips);
                        if (match == null || match == next[i]) continue;
                        next[i] = match;
                        rebound++;
                    }
                    if (skin.rootBone != null)
                    {
                        Transform rootMatch = FindDrivenBone(driven, skin.rootBone.name, hips);
                        if (rootMatch != null) skin.rootBone = rootMatch;
                    }
                    skin.bones = next;
                    if (VerboseDiagnostics)
                    {
                        Debug.Log("[TrickyBones] rebound " + HierarchyPath(skin.transform)
                            + " to animator bones count=" + rebound
                            + " hips=" + HierarchyPath(hips));
                    }
                }
            }
        }

        private static Transform FindDrivenBone(Transform[] driven, string name, Transform hips)
        {
            Transform fallback = null;
            for (int i = 0; i < driven.Length; i++)
            {
                if (driven[i] == null || driven[i].name != name) continue;
                if (driven[i] == hips || driven[i].IsChildOf(hips) || hips.IsChildOf(driven[i]))
                {
                    return driven[i];
                }
                if (fallback == null) fallback = driven[i];
            }
            return fallback;
        }

        private static void HideUnposedRiderMeshes()
        {
            RebindSkinsWhoseBonesAreNotPosed();

            Renderer[] renderers = FindObjectsOfType<Renderer>();
            int hidden = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled) continue;
                if (renderer is ParticleSystemRenderer) continue;
                if (!IsRiderRenderer(renderer)) continue;
                if (IsUnderPosedRider(renderer.transform)) continue;

                Transform riderRoot = RiderRoot(renderer.transform);
                if (riderRoot != null && BridgeHasSameRole(riderRoot, renderer))
                {
                    renderer.enabled = false;
                    hidden++;
                    if (VerboseDiagnostics)
                    {
                        Debug.Log("[TrickyDraw] hid duplicate rider mesh " + HierarchyPath(renderer.transform));
                    }
                    continue;
                }

                if (riderRoot == null)
                {
                    renderer.enabled = false;
                    hidden++;
                    if (VerboseDiagnostics)
                    {
                        Debug.Log("[TrickyDraw] hid stray rider mesh " + HierarchyPath(renderer.transform));
                    }
                }
            }
            if (VerboseDiagnostics && hidden > 0) Debug.Log("[TrickyDraw] hid " + hidden + " unposed rider mesh(es)");
        }

        private static Transform RiderRoot(Transform t)
        {
            SnowboardController player = t.GetComponentInParent<SnowboardController>();
            if (player != null) return player.transform;
            PackRivalAI rival = t.GetComponentInParent<PackRivalAI>();
            return rival != null ? rival.transform : null;
        }

        private static bool BridgeHasSameRole(Transform riderRoot, Renderer candidate)
        {
            string role = RendererRole(candidate);
            JettAnimatorBridge bridge = riderRoot.GetComponentInChildren<JettAnimatorBridge>();
            if (bridge == null) return false;
            Renderer[] owned = bridge.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < owned.Length; i++)
            {
                if (owned[i] != null && owned[i].enabled && RendererRole(owned[i]) == role) return true;
            }
            return false;
        }

        private static string RendererRole(Renderer renderer)
        {
            string n = renderer != null ? renderer.name : "";
            if (n.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) return "goggle";
            if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) return "board";
            return "body";
        }

        private static void RebindSkinsWhoseBonesAreNotPosed()
        {
            JettAnimatorBridge[] bridges = FindObjectsOfType<JettAnimatorBridge>();
            for (int b = 0; b < bridges.Length; b++)
            {
                JettAnimatorBridge bridge = bridges[b];
                if (bridge == null) continue;
                Transform posed = bridge.animator != null ? bridge.animator.transform : bridge.transform;
                SkinnedMeshRenderer[] skins = bridge.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int s = 0; s < skins.Length; s++)
                {
                    SkinnedMeshRenderer skin = skins[s];
                    if (skin == null || skin.rootBone == null) continue;
                    if (skin.rootBone.IsChildOf(posed) || skin.rootBone == posed) continue;

                    Transform[] posedBones = posed.GetComponentsInChildren<Transform>(true);
                    Transform[] next = skin.bones;
                    int rebound = 0;
                    for (int i = 0; i < next.Length; i++)
                    {
                        if (next[i] == null) continue;
                        Transform match = FindNamed(posedBones, next[i].name);
                        if (match == null) continue;
                        next[i] = match;
                        rebound++;
                    }
                    Transform rootMatch = FindNamed(posedBones, skin.rootBone.name);
                    if (rootMatch != null) skin.rootBone = rootMatch;
                    skin.bones = next;
                    if (VerboseDiagnostics)
                    {
                        Debug.Log("[TrickyDraw] rebound " + HierarchyPath(skin.transform) + " bones=" + rebound
                            + " rootBone=" + HierarchyPath(skin.rootBone));
                    }
                }
            }
        }

        private static Transform FindNamed(Transform[] bones, string name)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i].name == name) return bones[i];
            }
            return null;
        }

        private static bool IsRiderRenderer(Renderer renderer)
        {
            Transform t = renderer.transform;
            while (t != null)
            {
                string n = t.name ?? "";
                if (n.IndexOf("Jett_Body", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("jett_goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("jett_board", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Jett_Model", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Rival_Model", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Jett_Snowboard", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                t = t.parent;
            }
            return false;
        }

        private static bool IsUnderPosedRider(Transform t)
        {
            return t != null && t.GetComponentInParent<JettAnimatorBridge>() != null;
        }

        private static bool TryBakeFaceDot(SkinnedMeshRenderer skin, Vector3 travel, out float faceDot)
        {
            faceDot = 0f;
            if (skin == null || skin.sharedMesh == null) return false;
            if (skin.name.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) < 0) return false;

            if (_drawBake == null) _drawBake = new Mesh();
            skin.BakeMesh(_drawBake);
            Vector3[] vertices = _drawBake.vertices;
            if (vertices == null || vertices.Length == 0) return false;

            int lens = FindLensSubmesh(skin);
            Vector3 sum = Vector3.zero;
            int used = 0;
            if (lens >= 0 && lens < _drawBake.subMeshCount)
            {
                int[] indices = _drawBake.GetIndices(lens);
                for (int i = 0; i < indices.Length; i++)
                {
                    int index = indices[i];
                    if (index < 0 || index >= vertices.Length) continue;
                    sum += vertices[index];
                    used++;
                }
            }
            if (used == 0)
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    sum += vertices[i];
                    used++;
                }
            }
            if (used == 0) return false;

            Vector3 lensPoint = skin.transform.TransformPoint(sum / used);
            Transform head = skin.rootBone;
            Animator animator = skin.GetComponentInParent<Animator>();
            if (animator != null && animator.isHuman)
            {
                Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                if (headBone != null) head = headBone;
            }
            if (head == null) return false;

            Vector3 face = lensPoint - head.position;
            face.y = 0f;
            if (face.sqrMagnitude < 0.0004f) return false;
            faceDot = Vector3.Dot(face.normalized, travel);
            return true;
        }

        private static string HierarchyPath(Transform t)
        {
            if (t == null) return "null";
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private bool RiderPoseLocked()
        {
            Transform rider = controller != null ? controller.transform : (rival != null ? rival.transform : transform.parent);
            if (rider == null) rider = transform;
            RiderRagdoll ragdoll = rider.GetComponent<RiderRagdoll>();
            if (ragdoll == null) ragdoll = rider.GetComponentInParent<RiderRagdoll>();
            return ragdoll != null && ragdoll.PoseLocked;
        }

        private static bool RiderRootPoseLocked(Transform riderRoot)
        {
            if (riderRoot == null) return false;
            RiderRagdoll ragdoll = riderRoot.GetComponent<RiderRagdoll>();
            return ragdoll != null && ragdoll.PoseLocked;
        }

        private void ApplyRideStance()
        {
            if (RiderPoseLocked()) return;
            Transform rider = controller != null ? controller.transform : (rival != null ? rival.transform : transform.parent);
            Vector3 travel = rider != null ? rider.forward : Vector3.forward;
            if (controller != null) travel = controller.CarveTravelDirection;
            Transform model = animator != null ? animator.transform : transform;
            if (!Application.isPlaying)
            {
                RebindSkinsToPosedHips(rider != null ? rider : model, animator);
            }
            ApplySnowboardStance(animator, model, travel);
        }

        private static void PreparePlayModeRiders()
        {
            if (!Application.isPlaying || _playModePrepared) return;
            _playModePrepared = true;
            CacheRiderRefs();
            ShareJettMeshWithRivals();
            RebindAllPlayModeSkins();
            HideUnposedRiderMeshes();
        }

        private static void CacheRiderRefs()
        {
            if (!Application.isPlaying)
            {
                _cachedPlayer = FindObjectOfType<SnowboardController>();
                _cachedRivals = FindObjectsOfType<PackRivalAI>();
                return;
            }

            if (_cachedPlayer == null) _cachedPlayer = FindObjectOfType<SnowboardController>();
            if (_cachedRivals == null || _cachedRivals.Length == 0)
            {
                _cachedRivals = FindObjectsOfType<PackRivalAI>();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPlayModeCaches()
        {
            _playModePrepared = false;
            _skinRebound = false;
            _cachedPlayer = null;
            _cachedRivals = null;
            _sharedController = null;
            _sharedAvatar = null;
            _posedFrame = -1;
            LastStanceFrame.Clear();
            LastSkinDriveFrame.Clear();
            CachedRiderAnimators.Clear();
            CachedBoards.Clear();
            CachedBodySkins.Clear();
            CachedBoardRenderers.Clear();
            foreach (KeyValuePair<int, HumanPoseHandler> pair in PoseHandlers)
            {
                if (pair.Value != null) pair.Value.Dispose();
            }
            PoseHandlers.Clear();
            CachedPoses.Clear();
        }

        private static void RebindAllPlayModeSkins()
        {
            CacheRiderRefs();
            if (_cachedPlayer != null)
            {
                Animator posed = _cachedPlayer.GetComponentInChildren<Animator>();
                if (posed != null) RebindSkinsToPosedHips(_cachedPlayer.transform, posed);
            }

            if (_cachedRivals == null) return;
            for (int i = 0; i < _cachedRivals.Length; i++)
            {
                PackRivalAI rival = _cachedRivals[i];
                if (rival == null) continue;
                Animator posed = rival.GetComponentInChildren<Animator>();
                if (posed != null) RebindSkinsToPosedHips(rival.transform, posed);
            }

            RebindSkinsToAnimatorBones();
        }

        private static int _posedFrame = -1;

        /// <summary>
        /// Some rivals can keep drawing Idle_Lounge even while their bridge logs
        /// Carve_Flow. Pose every rider root, including a rival whose bridge did
        /// not bind, and rebind any skin that is not following the animated hips.
        /// </summary>
        public static void PoseEveryRider()
        {
            int frame = Time.frameCount;
            // Edit-mode frame count can stay put while another pose pass writes
            // Idle_Lounge back onto the rider. Repose every edit-mode tick.
            if (Application.isPlaying && _posedFrame == frame) return;
            _posedFrame = frame;

            if (Application.isPlaying) PreparePlayModeRiders();
            CacheRiderRefs();

            SnowboardController player = _cachedPlayer;
            if (player != null)
            {
                Vector3 playerTravel = Application.isPlaying ? player.CarveTravelDirection : player.transform.forward;
                PoseRiderRoot(player.transform, playerTravel, Application.isPlaying ? player : null);
            }

            PackRivalAI[] rivals = _cachedRivals;
            if (rivals != null)
            {
                for (int i = 0; i < rivals.Length; i++)
                {
                    PackRivalAI rival = rivals[i];
                    if (rival == null) continue;
                    PoseRiderRoot(rival.transform, rival.transform.forward, null);
                }
            }

            if (!Application.isPlaying) ShareJettMeshWithRivals();

            if (!VerboseDiagnostics) return;
            if (Time.realtimeSinceStartup < _nextSkinLog) return;
            _nextSkinLog = Time.realtimeSinceStartup + 1f;
            if (player != null) LogRiderFrame(player.transform, player.GetComponentInChildren<Animator>());
            if (rivals == null) return;
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] == null) continue;
                LogRiderFrame(rivals[i].transform, rivals[i].GetComponentInChildren<Animator>());
            }
        }

        private static RiderPoser PoserFor(Transform model)
        {
            if (!Application.isPlaying || model == null) return null;
            PreparePlayModeRiders();
            return RiderPoser.For(FindRiderRoot(model));
        }

        private static void PoseRiderRoot(Transform riderRoot, Vector3 travel, SnowboardController player)
        {
            if (riderRoot == null) return;
            if (PoserFor(riderRoot) != null) return;
            if (RiderRootPoseLocked(riderRoot)) return;

            Animator posed = GetCachedRiderAnimator(riderRoot);
            if (posed != null)
            {
                PrepareAnimator(posed);
                if (Application.isPlaying && ShouldHoldRideClip(posed, player, riderRoot))
                {
                    // animator.Update writes the clip over the bones. The stance
                    // pass must run again afterward or the rider stays in the clip.
                    HoldCarveFlow(posed);
                    LastStanceFrame.Remove(posed.transform.GetHashCode());
                }
            }

            if (posed == null) return;
            if (!Application.isPlaying)
            {
                RebindSkinsToPosedHips(riderRoot, posed);
            }
            ApplySnowboardStance(posed, posed.transform, travel);
            DriveDrawnSkinsIfNeeded(riderRoot, posed);
        }

        private static void DriveDrawnSkinsIfNeeded(Transform riderRoot, Animator animator)
        {
            if (riderRoot == null || animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            int id = riderRoot.GetHashCode();
            int frame = Time.frameCount;
            int previous;
            if (Application.isPlaying && LastSkinDriveFrame.TryGetValue(id, out previous) && previous == frame)
            {
                return;
            }
            LastSkinDriveFrame[id] = frame;

            SkinnedMeshRenderer body = FindBodySkin(riderRoot);
            if (body != null && SkinFollowsHips(body, hips)) return;
            DriveDrawnSkinsFromAnimator(riderRoot, animator);
        }

        private static Animator GetCachedRiderAnimator(Transform riderRoot)
        {
            if (riderRoot == null) return null;
            int id = riderRoot.GetHashCode();
            Animator cached;
            if (CachedRiderAnimators.TryGetValue(id, out cached) && cached != null) return cached;

            Animator[] animators = riderRoot.GetComponentsInChildren<Animator>(true);
            Animator posed = null;
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                if (animator == null) continue;
                PrepareAnimator(animator);
                if (posed == null || animator.isHuman) posed = animator;
            }

            if (posed != null) CachedRiderAnimators[id] = posed;
            return posed;
        }

        /// <summary>
        /// Bone positions can match while the drawn mesh does not. If a rival
        /// body mesh or its bindposes differ from Jett, give that rival Jett's
        /// mesh and bone mapping, and keep the rival's team materials.
        /// </summary>
        public static void ShareJettMeshWithRivals()
        {
            CacheRiderRefs();
            SnowboardController player = _cachedPlayer;
            if (player == null) return;
            SkinnedMeshRenderer jettBody = FindBodySkin(player.transform);
            if (jettBody == null || jettBody.sharedMesh == null) return;

            PackRivalAI[] rivals = _cachedRivals;
            if (rivals == null) return;
            for (int i = 0; i < rivals.Length; i++)
            {
                if (rivals[i] == null) continue;
                SkinnedMeshRenderer body = FindBodySkin(rivals[i].transform);
                if (body == null) continue;
                if (!MeshDiffersFromJett(body, jettBody)) continue;

                Material[] colors = body.sharedMaterials;
                body.sharedMesh = jettBody.sharedMesh;
                body.bones = MapBonesByName(jettBody.bones, rivals[i].transform);
                Transform hips = FindNamedChild(rivals[i].transform, "Hips");
                if (hips != null) body.rootBone = hips;
                body.sharedMaterials = colors;
                body.updateWhenOffscreen = true;
                if (VerboseDiagnostics)
                {
                    Debug.Log("[TrickySkin] " + rivals[i].rivalName + " now uses Jett mesh " + jettBody.sharedMesh.name);
                }
            }
        }

        private static bool MeshDiffersFromJett(SkinnedMeshRenderer rival, SkinnedMeshRenderer jett)
        {
            if (rival.sharedMesh == null || jett.sharedMesh == null) return true;
            if (rival.sharedMesh == jett.sharedMesh) return false;
            if (rival.sharedMesh.vertexCount != jett.sharedMesh.vertexCount) return true;
            if (rival.sharedMesh.blendShapeCount != jett.sharedMesh.blendShapeCount) return true;
            if (BoneOrderKey(rival) != BoneOrderKey(jett)) return true;
            int rivalBind = BindposeHash(rival.sharedMesh);
            int jettBind = BindposeHash(jett.sharedMesh);
            if (rivalBind != 0 && jettBind != 0 && rivalBind != jettBind) return true;
            return rival.sharedMesh.name != jett.sharedMesh.name;
        }

        private static bool TryBakeBounds(SkinnedMeshRenderer skin, out Bounds bounds)
        {
            bounds = new Bounds();
            if (skin == null || skin.sharedMesh == null) return false;
            Mesh bake = new Mesh();
            skin.BakeMesh(bake);
            if (bake.vertexCount == 0)
            {
                Object.Destroy(bake);
                return false;
            }
            bounds = bake.bounds;
            Object.Destroy(bake);
            return true;
        }

        private static Transform[] MapBonesByName(Transform[] sourceBones, Transform riderRoot)
        {
            if (sourceBones == null) return null;
            Transform[] mapped = new Transform[sourceBones.Length];
            Transform[] riderBones = riderRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < sourceBones.Length; i++)
            {
                mapped[i] = sourceBones[i] == null ? null : FindNamedChild(riderBones, sourceBones[i].name);
            }
            return mapped;
        }

        private static Transform FindNamedChild(Transform root, string name)
        {
            return FindNamedChild(root.GetComponentsInChildren<Transform>(true), name);
        }

        private static Transform FindNamedChild(Transform[] bones, string name)
        {
            if (bones == null || string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i].name == name) return bones[i];
            }
            return null;
        }

        private static SkinnedMeshRenderer FindBodySkin(Transform root)
        {
            if (root == null) return null;
            int id = root.GetHashCode();
            SkinnedMeshRenderer cached;
            if (CachedBodySkins.TryGetValue(id, out cached) && cached != null) return cached;

            SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] == null || !skins[i].enabled || skins[i].sharedMesh == null) continue;
                string n = skins[i].name ?? "";
                if (n.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                CachedBodySkins[id] = skins[i];
                return skins[i];
            }
            return null;
        }

        private static string BoneOrderKey(SkinnedMeshRenderer skin)
        {
            if (skin == null || skin.bones == null) return "";
            string key = skin.bones.Length.ToString();
            int limit = Mathf.Min(skin.bones.Length, 8);
            for (int i = 0; i < limit; i++)
            {
                key += "," + (skin.bones[i] != null ? skin.bones[i].name : "null");
            }
            return key;
        }

        private static int BindposeHash(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable || mesh.bindposes == null) return 0;
            int hash = 17;
            Matrix4x4[] binds = mesh.bindposes;
            for (int i = 0; i < binds.Length; i++)
            {
                hash = hash * 31 + binds[i].GetHashCode();
            }
            return hash;
        }

        private static bool ShouldHoldRideClip(Animator animator, SnowboardController player, Transform riderRoot)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(JumpIndyGrab)) return false;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(ShoveCheck)) return false;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(UberSuperman)) return false;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(RailGrindBalance)) return false;

            if (player != null && riderRoot == player.transform)
            {
                if (player.RaceFinished) return false;
                if (!player.IsGrounded) return false;
            }

            // Idle_Lounge is the hands-on-hips pose. The start line and the run
            // both use the Carve_Flow crouch.
            return animator.GetCurrentAnimatorStateInfo(0).IsName(IdleLounge)
                || !animator.GetCurrentAnimatorStateInfo(0).IsName(CarveFlow);
        }

        private static void PrepareAnimator(Animator animator)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.runtimeAnimatorController == null)
            {
                animator.runtimeAnimatorController = FindSharedController();
            }
            if (animator.avatar == null)
            {
                animator.avatar = FindSharedAvatar();
            }
        }

        private static void HoldCarveFlow(Animator animator)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (Application.isPlaying && !animator.HasState(0, Animator.StringToHash(CarveFlow))) return;
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(CarveFlow)) return;
            animator.Play(CarveFlow, 0, 0f);
            animator.Update(0f);
        }

        private static Avatar FindSharedAvatar()
        {
            if (_sharedAvatar != null) return _sharedAvatar;
            Animator[] animators = FindObjectsOfType<Animator>();
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null && animators[i].avatar != null)
                {
                    _sharedAvatar = animators[i].avatar;
                    return _sharedAvatar;
                }
            }
            return null;
        }

        public static void RebindSkinsToPosedHips(Transform riderRoot, Animator animator)
        {
            if (riderRoot == null || animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            Transform[] driven = riderRoot.GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer[] skins = riderRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int s = 0; s < skins.Length; s++)
            {
                SkinnedMeshRenderer skin = skins[s];
                if (skin == null || skin.bones == null) continue;
                if (SkinFollowsHips(skin, hips)) continue;

                Transform[] next = skin.bones;
                for (int i = 0; i < next.Length; i++)
                {
                    if (next[i] == null) continue;
                    Transform match = FindDrivenBone(driven, next[i].name, hips);
                    if (match != null) next[i] = match;
                }
                if (skin.rootBone != null)
                {
                    Transform rootMatch = FindDrivenBone(driven, skin.rootBone.name, hips);
                    if (rootMatch != null) skin.rootBone = rootMatch;
                }
                skin.bones = next;
                skin.updateWhenOffscreen = true;
            }
        }

        private static bool SkinFollowsHips(SkinnedMeshRenderer skin, Transform hips)
        {
            if (skin == null || hips == null || skin.bones == null) return false;
            if (skin.rootBone != null && skin.rootBone != hips && !skin.rootBone.IsChildOf(hips) && !hips.IsChildOf(skin.rootBone))
            {
                return false;
            }

            for (int i = 0; i < skin.bones.Length; i++)
            {
                Transform bone = skin.bones[i];
                if (bone == null) continue;
                if (bone == hips || bone.IsChildOf(hips) || hips.IsChildOf(bone)) continue;
                return false;
            }
            return SkinUsesBone(skin, hips);
        }

        /// <summary>
        /// The animator can be in Carve_Flow while the drawn skin still shows
        /// Idle_Lounge. Copy the posed bone transforms onto the bones each
        /// visible skin actually uses.
        /// </summary>
        public static void DriveDrawnSkinsFromAnimator(Transform riderRoot, Animator animator)
        {
            if (riderRoot == null || animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            Transform[] posedBones = hips.GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer[] skins = riderRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool hasSkinnedBody = false;
            for (int s = 0; s < skins.Length; s++)
            {
                if (skins[s] != null && skins[s].enabled && skins[s].name.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) < 0
                    && skins[s].name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    hasSkinnedBody = true;
                }
            }

            if (hasSkinnedBody)
            {
                MeshRenderer[] meshes = riderRoot.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < meshes.Length; i++)
                {
                    MeshRenderer mesh = meshes[i];
                    if (mesh == null || !mesh.enabled) continue;
                    string n = mesh.name ?? "";
                    if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (n.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("jett", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mesh.enabled = false;
                    }
                }
            }

            for (int s = 0; s < skins.Length; s++)
            {
                SkinnedMeshRenderer skin = skins[s];
                if (skin == null || skin.bones == null) continue;
                skin.updateWhenOffscreen = true;

                Transform[] drawn = skin.bones;
                int[] order = BoneOrder(drawn);
                for (int n = 0; n < order.Length; n++)
                {
                    Transform bone = drawn[order[n]];
                    if (bone == null) continue;
                    Transform posed = FindPosedBone(posedBones, hips, bone.name);
                    if (posed == null || posed == bone) continue;
                    bone.SetPositionAndRotation(posed.position, posed.rotation);
                }
            }
        }

        private static int[] BoneOrder(Transform[] bones)
        {
            int[] order = new int[bones.Length];
            int[] depth = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                order[i] = i;
                depth[i] = BoneDepth(bones[i]);
            }
            System.Array.Sort(depth, order);
            return order;
        }

        private static int BoneDepth(Transform bone)
        {
            int depth = 0;
            while (bone != null)
            {
                depth++;
                bone = bone.parent;
            }
            return depth;
        }

        private static Transform FindPosedBone(Transform[] posedBones, Transform hips, string name)
        {
            if (hips != null && hips.name == name) return hips;
            if (posedBones == null || string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < posedBones.Length; i++)
            {
                if (posedBones[i] != null && posedBones[i].name == name) return posedBones[i];
            }
            return null;
        }

        private static float _nextSkinLog;

        public static void LogRiderFrame(Transform riderRoot, Animator animator)
        {
            if (!VerboseDiagnostics) return;
            if (riderRoot == null || animator == null) return;

            PackRivalAI rival = riderRoot.GetComponent<PackRivalAI>();
            string who = rival != null ? rival.rivalName : "Jett";
            SkinnedMeshRenderer body = FindBodySkin(riderRoot);
            Transform board = FindBoard(riderRoot);

            // The drawn mesh follows the bones on the skin. Animator bones can
            // match while those skin bones, and the baked vertices, do not.
            Transform hips = DrawnBone(body, animator, HumanBodyBones.Hips, "Hips");
            Transform leftHand = DrawnBone(body, animator, HumanBodyBones.LeftHand, "LeftHand");
            Transform rightHand = DrawnBone(body, animator, HumanBodyBones.RightHand, "RightHand");
            Transform leftFoot = DrawnBone(body, animator, HumanBodyBones.LeftFoot, "LeftFoot");
            Transform rightFoot = DrawnBone(body, animator, HumanBodyBones.RightFoot, "RightFoot");
            Transform head = DrawnBone(body, animator, HumanBodyBones.Head, "Head");

            int bakeHash = BakeVertexHash(body);
            string extras = NearbyExtraRenderers(riderRoot, body, hips != null ? hips.position : riderRoot.position);
            string state = "none";
            float clipTime = 0f;
            if (animator.runtimeAnimatorController != null)
            {
                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                clipTime = info.normalizedTime;
                if (info.IsName(CarveFlow)) state = CarveFlow;
                else if (info.IsName(IdleLounge)) state = IdleLounge;
                else if (info.IsName(JumpIndyGrab)) state = JumpIndyGrab;
                else state = "other";
            }
            Camera cam = Camera.main;
            float camDist = cam != null ? Vector3.Distance(cam.transform.position, riderRoot.position) : -1f;
            Debug.Log("[TrickyFrame] frame=" + Time.frameCount
                + " " + who
                + " state=" + state
                + " clip=" + clipTime.ToString("0.00")
                + " boardWorld=" + (board != null ? board.rotation.eulerAngles.ToString("F1") : "none")
                + " bodyWorld=" + (body != null ? body.transform.rotation.eulerAngles.ToString("F1") : "none")
                + " bodyScale=" + (body != null ? body.transform.lossyScale.ToString("F3") : "none")
                + " hips=" + BoneWorld(hips)
                + " leftHand=" + BoneWorld(leftHand)
                + " rightHand=" + BoneWorld(rightHand)
                + " leftFoot=" + BoneWorld(leftFoot)
                + " rightFoot=" + BoneWorld(rightFoot)
                + " head=" + BoneWorld(head)
                + " leftHandFromHips=" + BoneFromHips(leftHand, hips)
                + " rightHandFromHips=" + BoneFromHips(rightHand, hips)
                + " leftFootFromHips=" + BoneFromHips(leftFoot, hips)
                + " rightFootFromHips=" + BoneFromHips(rightFoot, hips)
                + " headFromHips=" + BoneFromHips(head, hips)
                + " skinVsAnim=" + SkinAnimatorGap(body, animator).ToString("0.000")
                + " faceForward=" + StanceForwardText(animator, riderRoot)
                + " faceDownhill=" + StanceDownhill(animator, riderRoot).ToString("0.00")
                + " modelLocalEuler=" + (animator != null ? animator.transform.localEulerAngles.ToString("F1") : "none")
                + " boardLocalEuler=" + (board != null ? board.localEulerAngles.ToString("F1") : "none")
                + " hipsWorldEuler=" + (hips != null ? hips.rotation.eulerAngles.ToString("F1") : "none")
                + " handsFromHips=" + HandsFromHips(leftHand, rightHand, hips)
                + " appliedYaw=" + AppliedYawText(animator)
                + " feetAlong=" + FeetAlongText(leftFoot, rightFoot, riderRoot)
                + " bakeHash=" + bakeHash
                + " camDist=" + camDist.ToString("0.00")
                + " fov=" + (cam != null ? cam.fieldOfView.ToString("0.0") : "none")
                + " extras=" + extras);

            if (who == "Jett" || who == "Nova") LogSkinDetail(who, body, hips);
        }

        /// <summary>
        /// Named bone positions can match while the renderer skins to a different
        /// transform, a mirrored scale, or a different baked vertex set.
        /// </summary>
        private static void LogSkinDetail(string who, SkinnedMeshRenderer body, Transform hips)
        {
            if (body == null)
            {
                Debug.Log("[TrickySkinDetail] frame=" + Time.frameCount + " " + who + " body=none");
                return;
            }

            string bones = "";
            Transform[] drawn = body.bones;
            int boneCount = drawn != null ? drawn.Length : 0;
            for (int i = 0; i < boneCount; i++)
            {
                if (i > 0) bones += "|";
                bones += i + ":" + HierarchyPath(drawn[i]);
            }

            Mesh bake = new Mesh();
            body.BakeMesh(bake);
            Vector3[] verts = bake.vertices;
            int[] samples = { 0, 256, 1024, 4096, 8192, 12000 };
            string localVerts = "";
            string hipVerts = "";
            int vertCount = verts != null ? verts.Length : 0;
            for (int s = 0; s < samples.Length; s++)
            {
                int index = samples[s];
                if (index >= vertCount) index = vertCount - 1;
                if (index < 0) continue;
                Vector3 local = verts[index];
                Vector3 world = body.transform.TransformPoint(local);
                Vector3 fromHips = hips != null ? world - hips.position : world;
                if (localVerts.Length > 0) localVerts += ";";
                if (hipVerts.Length > 0) hipVerts += ";";
                localVerts += index + "=" + local.ToString("F3");
                hipVerts += index + "=" + fromHips.ToString("F3");
            }
            if (Application.isPlaying) Object.Destroy(bake);
            else Object.DestroyImmediate(bake);

            Vector3 scale = body.transform.lossyScale;
            Debug.Log("[TrickySkinDetail] frame=" + Time.frameCount
                + " " + who
                + " renderer=" + HierarchyPath(body.transform)
                + " rootBone=" + HierarchyPath(body.rootBone)
                + " localScale=" + body.transform.localScale.ToString("F3")
                + " lossyScale=" + scale.ToString("F3")
                + " mirrored=" + (scale.x < 0f || scale.y < 0f || scale.z < 0f)
                + " boneCount=" + boneCount
                + " localVerts=" + localVerts
                + " hipVerts=" + hipVerts);
            Debug.Log("[TrickySkinDetail] frame=" + Time.frameCount + " " + who + " bones=" + bones);
        }

        private static string HandsFromHips(Transform leftHand, Transform rightHand, Transform hips)
        {
            if (leftHand == null || rightHand == null || hips == null) return "none";
            Vector3 hands = (leftHand.position + rightHand.position) * 0.5f - hips.position;
            return hands.ToString("F2");
        }

        private static string AppliedYawText(Animator animator)
        {
            if (animator == null) return "none";
            float yaw;
            if (!RiderAppliedYaw.TryGetValue(animator.transform.GetHashCode(), out yaw)) return "none";
            return yaw.ToString("0.0");
        }

        private static string FeetAlongText(Transform leftFoot, Transform rightFoot, Transform riderRoot)
        {
            if (leftFoot == null || rightFoot == null || riderRoot == null) return "none";
            Vector3 feet = rightFoot.position - leftFoot.position;
            feet.y = 0f;
            Vector3 travel = riderRoot.forward;
            travel.y = 0f;
            if (feet.sqrMagnitude < 0.0004f || travel.sqrMagnitude < 0.0004f) return "none";
            return Mathf.Abs(Vector3.Dot(feet.normalized, travel.normalized)).ToString("0.00");
        }

        private static string StanceForwardText(Animator animator, Transform riderRoot)
        {
            Vector3 face;
            Transform model = animator != null ? animator.transform : riderRoot;
            if (!TryGetStanceForward(animator, model, out face)) return "none";
            face.y = 0f;
            if (face.sqrMagnitude < 0.0004f) return "none";
            return face.normalized.ToString("F2");
        }

        private static float StanceDownhill(Animator animator, Transform riderRoot)
        {
            Vector3 face;
            Transform model = animator != null ? animator.transform : riderRoot;
            if (riderRoot == null || !TryGetStanceForward(animator, model, out face)) return 0f;
            face.y = 0f;
            Vector3 travel = riderRoot.forward;
            travel.y = 0f;
            if (face.sqrMagnitude < 0.0004f || travel.sqrMagnitude < 0.0004f) return 0f;
            return Vector3.Dot(face.normalized, travel.normalized);
        }

        private static Transform DrawnBone(SkinnedMeshRenderer body, Animator animator, HumanBodyBones bone, string boneName)
        {
            Transform skinBone = FindSkinBone(body, boneName);
            if (skinBone != null) return skinBone;
            if (animator != null && animator.isHuman) return animator.GetBoneTransform(bone);
            return null;
        }

        private static string BoneWorld(Transform bone)
        {
            return bone != null ? bone.position.ToString("F2") : "none";
        }

        private static string BoneFromHips(Transform bone, Transform hips)
        {
            if (bone == null || hips == null) return "none";
            return (bone.position - hips.position).ToString("F2");
        }

        private static float SkinAnimatorGap(SkinnedMeshRenderer body, Animator animator)
        {
            if (body == null || animator == null || !animator.isHuman) return -1f;
            float gap = 0f;
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.LeftHand, "LeftHand"));
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.RightHand, "RightHand"));
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.LeftFoot, "LeftFoot"));
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.RightFoot, "RightFoot"));
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.Head, "Head"));
            gap = Mathf.Max(gap, BoneGap(body, animator, HumanBodyBones.Hips, "Hips"));
            return gap;
        }

        private static float BoneGap(SkinnedMeshRenderer body, Animator animator, HumanBodyBones bone, string boneName)
        {
            Transform skinBone = FindSkinBone(body, boneName);
            Transform animBone = animator.GetBoneTransform(bone);
            if (skinBone == null || animBone == null) return 0f;
            return Vector3.Distance(skinBone.position, animBone.position);
        }

        private static int BakeVertexHash(SkinnedMeshRenderer body)
        {
            if (body == null || body.sharedMesh == null) return 0;
            Mesh bake = new Mesh();
            body.BakeMesh(bake);
            Vector3[] verts = bake.vertices;
            int bakeHash = 17;
            if (verts != null)
            {
                for (int i = 0; i < verts.Length; i++)
                {
                    bakeHash = bakeHash * 31 + verts[i].GetHashCode();
                }
            }
            if (Application.isPlaying) Object.Destroy(bake);
            else Object.DestroyImmediate(bake);
            return bakeHash;
        }

        private static string NearbyExtraRenderers(Transform riderRoot, SkinnedMeshRenderer body, Vector3 origin)
        {
            Renderer[] renderers = FindObjectsOfType<Renderer>();
            string extras = "";
            int count = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is ParticleSystemRenderer) continue;
                if (body != null && renderer == body) continue;

                bool underRider = renderer.transform == riderRoot || renderer.transform.IsChildOf(riderRoot);
                if (underRider)
                {
                    string n = renderer.name ?? "";
                    if (n.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                }
                else
                {
                    if (!(renderer is SkinnedMeshRenderer) && !IsRiderRenderer(renderer)) continue;
                    if ((renderer.transform.position - origin).sqrMagnitude > 1.6f * 1.6f) continue;
                    if (renderer.transform.IsChildOf(riderRoot)) continue;
                }

                count++;
                if (count <= 4)
                {
                    if (extras.Length > 0) extras += ";";
                    extras += HierarchyPath(renderer.transform);
                    SkinnedMeshRenderer extraSkin = renderer as SkinnedMeshRenderer;
                    if (extraSkin != null) extras += "#" + BakeVertexHash(extraSkin);
                }
            }
            return count == 0 ? "none" : extras;
        }

        public static void LogDrawnSkin(Transform riderRoot, Animator animator)
        {
            if (!VerboseDiagnostics) return;
            if (riderRoot == null || animator == null) return;

            PackRivalAI rival = riderRoot.GetComponent<PackRivalAI>();
            string who = rival != null ? rival.rivalName : "Jett";
            Transform animHips = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Transform animHand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;

            Renderer[] renderers = riderRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled) continue;
                if (renderer is ParticleSystemRenderer) continue;

                SkinnedMeshRenderer skin = renderer as SkinnedMeshRenderer;
                Transform skinHips = skin != null ? FindSkinBone(skin, "Hips") : null;
                Transform skinHand = skin != null ? FindSkinBone(skin, "LeftHand") : null;
                Mesh mesh = skin != null ? skin.sharedMesh : null;
                string meshAsset = mesh != null ? mesh.name : "none";
#if UNITY_EDITOR
                if (mesh != null)
                {
                    string path = UnityEditor.AssetDatabase.GetAssetPath(mesh);
                    if (!string.IsNullOrEmpty(path)) meshAsset = path;
                }
#endif
                int bindCount = 0;
                string bind0 = "unreadable";
                int bindHash = 0;
                if (mesh != null && mesh.isReadable && mesh.bindposes != null)
                {
                    bindCount = mesh.bindposes.Length;
                    bindHash = BindposeHash(mesh);
                    if (bindCount > 0) bind0 = mesh.bindposes[0].ToString("F2");
                }
                float blend = 0f;
                if (skin != null && mesh != null && mesh.blendShapeCount > 0) blend = skin.GetBlendShapeWeight(0);
                Bounds baked;
                string bakedSize = TryBakeBounds(skin, out baked) ? baked.size.ToString("F2") : "none";
                string material = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "none";

                Debug.Log("[TrickySkin] " + who
                    + " renderer=" + HierarchyPath(renderer.transform)
                    + " type=" + renderer.GetType().Name
                    + " rootBone=" + HierarchyPath(skin != null ? skin.rootBone : null)
                    + " animator=" + HierarchyPath(animator.transform)
                    + " rootUnderAnimator=" + (skin != null && skin.rootBone != null && skin.rootBone.IsChildOf(animator.transform))
                    + " animHips=" + (animHips != null ? animHips.position.ToString("F2") : "none")
                    + " skinHips=" + (skinHips != null ? skinHips.position.ToString("F2") : "none")
                    + " animHand=" + (animHand != null ? animHand.position.ToString("F2") : "none")
                    + " skinHand=" + (skinHand != null ? skinHand.position.ToString("F2") : "none")
                    + " mesh=" + (mesh != null ? mesh.name : "none")
                    + " meshAsset=" + meshAsset
                    + " verts=" + (mesh != null ? mesh.vertexCount : 0)
                    + " readable=" + (mesh != null && mesh.isReadable)
                    + " bindposes=" + bindCount
                    + " bindHash=" + bindHash
                    + " bind0=" + bind0
                    + " bones=" + BoneOrderKey(skin)
                    + " blendShapes=" + (mesh != null ? mesh.blendShapeCount : 0)
                    + " blend0=" + blend.ToString("0.00")
                    + " bakedSize=" + bakedSize
                    + " material=" + material
                    + " timeScale=" + Time.timeScale.ToString("0.00"));
            }

            _nextSkinLog = Time.realtimeSinceStartup + 1f;
        }

        private static Transform FindSkinBone(SkinnedMeshRenderer skin, string name)
        {
            if (skin == null || skin.bones == null) return null;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                if (skin.bones[i] != null && skin.bones[i].name == name) return skin.bones[i];
            }
            if (skin.rootBone != null && skin.rootBone.name == name) return skin.rootBone;
            return null;
        }

        private static bool TryGetDrawnFaceDirection(Animator animator, Transform model, out Vector3 face)
        {
            if (TryGetPosedFaceDirection(animator, model, out face)) return true;
            return TryGetChestForward(animator, model, out face);
        }

        /// <summary>
        /// Keep the ride clip's own crouch. Rotate the rider model as one piece
        /// so the chase camera sees the back, then point the board down the hill.
        /// </summary>
        public static void ApplySnowboardStance(Animator animator, Transform model, Vector3 travelForward)
        {
            if (model == null) return;
            if (PoserFor(model) != null) return;

            if (Application.isPlaying)
            {
                int stanceId = model.GetHashCode();
                int frame = Time.frameCount;
                int previous;
                if (LastStanceFrame.TryGetValue(stanceId, out previous) && previous == frame) return;
                LastStanceFrame[stanceId] = frame;
            }

            travelForward.y = 0f;
            if (travelForward.sqrMagnitude < 0.0004f) travelForward = Vector3.forward;
            travelForward.Normalize();

            if (ShouldUseAthleticRidePose(animator))
            {
                ResetRideModelRotation(model);
                ApplyAthleticRidePose(animator, travelForward);
                ResetBoardDownhill(model, travelForward);
                AlignBoardBindings(animator, model, travelForward);
                PlantBootsOnBoard(animator, model);
                ApplyRideLeanAndAirPitch(animator, model, travelForward);
                EnforceSidewaysStance(animator, model, travelForward);
                SeatFeetInBindings(animator, model, travelForward);
                return;
            }

            TurnRiderVisualDownhill(animator, model, travelForward);
            AlignBoardDownhill(model, travelForward);
            AttachBoardToFeet(animator, model, travelForward);
        }

        private static void ResetRideModelRotation(Transform model)
        {
            int id = model.GetHashCode();
            Quaternion baseLocal;
            if (!RiderBaseLocalRotation.TryGetValue(id, out baseLocal))
            {
                baseLocal = model.localRotation;
                RiderBaseLocalRotation[id] = baseLocal;
            }
            model.localRotation = baseLocal;

            Vector3 baseLocalPosition;
            if (!RiderBaseLocalPosition.TryGetValue(id, out baseLocalPosition))
            {
                baseLocalPosition = model.localPosition;
                RiderBaseLocalPosition[id] = baseLocalPosition;
            }
            model.localPosition = baseLocalPosition;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Vector3> RiderBaseLocalPosition =
            new System.Collections.Generic.Dictionary<int, Vector3>();

        private static bool ShouldUseAthleticRidePose(Animator animator)
        {
            if (animator == null || !animator.isHuman) return false;
            if (!Application.isPlaying) return true;
            if (animator.runtimeAnimatorController == null) return true;

            SnowboardController player = animator.GetComponentInParent<SnowboardController>();
            if (player != null && player.IsAirborne) return true;

            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            return info.IsName(CarveFlow) || info.IsName(IdleLounge) || info.IsName(JumpIndyGrab);
        }

        /// <summary>
        /// Carve_Flow hunches the spine into a C-curve. The ride pose is built
        /// from the neutral humanoid rig instead: slight lean, soft knees, flat feet.
        /// </summary>
        public static void ApplyAthleticRidePose(Animator animator, Vector3 travelForward)
        {
            if (animator == null || !animator.isHuman || animator.avatar == null) return;

            travelForward.y = 0f;
            if (travelForward.sqrMagnitude < 0.0004f) travelForward = Vector3.forward;
            travelForward.Normalize();

            HumanPoseHandler handler = GetPoseHandler(animator);
            if (handler == null) return;
            HumanPose pose = GetCachedPose(animator);
            handler.GetHumanPose(ref pose);
            SnowboardController player = animator.GetComponentInParent<SnowboardController>();
            bool airborne = player != null && player.IsAirborne;
            bool grabbing = airborne && player.IsGrabbing;
            float carve = 0f;
            float carveSign = 0f;
            if (player != null && !airborne)
            {
                carve = Mathf.Clamp01(Mathf.Abs(player.CarveYawDegrees / 34f));
                carveSign = Mathf.Clamp(player.CarveYawDegrees / 34f, -1f, 1f);
            }

            if (pose.muscles != null)
            {
                for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = 0f;
                float knee = airborne ? 0.28f : Mathf.Lerp(0.65f, 0.42f, carve);
                float legTuck = airborne ? 0.48f : Mathf.Lerp(0.15f, 0.32f, carve);
                SetMuscle(pose, "Spine Front-Back", airborne ? 0.38f : 0.25f + carve * 0.10f);
                SetMuscle(pose, "Chest Front-Back", airborne ? 0.16f : 0.10f);
                SetMuscle(pose, "Spine Left-Right", 0f);
                SetMuscle(pose, "Left Upper Leg Front-Back", legTuck);
                SetMuscle(pose, "Right Upper Leg Front-Back", legTuck);
                SetMuscle(pose, "Left Upper Leg In-Out", -0.55f);
                SetMuscle(pose, "Right Upper Leg In-Out", -0.55f);
                SetMuscle(pose, "Left Lower Leg Stretch", knee);
                SetMuscle(pose, "Right Lower Leg Stretch", knee);
                SetMuscle(pose, "Left Foot Up-Down", 0.05f);
                SetMuscle(pose, "Right Foot Up-Down", 0.05f);
                SetMuscle(pose, "Left Arm Down-Up", grabbing ? -0.72f : -0.45f);
                SetMuscle(pose, "Right Arm Down-Up", airborne ? -0.38f : -0.45f);
                SetMuscle(pose, "Left Arm Front-Back", grabbing ? 0.42f : 0.08f);
                SetMuscle(pose, "Right Arm Front-Back", -0.08f);
                SetMuscle(pose, "Left Forearm Stretch", grabbing ? 0.28f : 0.60f);
                SetMuscle(pose, "Right Forearm Stretch", 0.60f);
                SetMuscle(pose, "Neck Turn Left-Right", -0.45f);
                SetMuscle(pose, "Head Turn Left-Right", -0.55f);
                SetMuscle(pose, "Head Nod Down-Up", grabbing ? -0.22f : -0.08f);
                if (player != null && airborne)
                {
                    ApplyTrickMuscles(pose, player);
                }
            }

            // bodyRotation is in the animator root's space. Keep it upright and
            // face the toe edge, angled slightly downhill. Lower the body only
            // enough for the knee bend so the rider stays on the board.
            Vector3 across = Vector3.Cross(Vector3.up, travelForward);
            if (across.sqrMagnitude < 0.0004f) across = Vector3.right;
            across.Normalize();
            Vector3 face = (across + travelForward * 0.25f).normalized;
            Quaternion worldFace = Quaternion.LookRotation(face, Vector3.up);
            pose.bodyRotation = Quaternion.Inverse(animator.transform.rotation) * worldFace;
            pose.bodyPosition = new Vector3(0f, 0.90f, 0f);

            handler.SetHumanPose(ref pose);
            CachedPoses[animator.GetHashCode()] = pose;
        }

        private static HumanPoseHandler GetPoseHandler(Animator animator)
        {
            if (animator == null || animator.avatar == null) return null;
            int id = animator.GetHashCode();
            HumanPoseHandler handler;
            if (PoseHandlers.TryGetValue(id, out handler) && handler != null) return handler;

            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            PoseHandlers[id] = handler;
            return handler;
        }

        private static HumanPose GetCachedPose(Animator animator)
        {
            int id = animator.GetHashCode();
            HumanPose pose;
            if (CachedPoses.TryGetValue(id, out pose)) return pose;
            pose = new HumanPose();
            CachedPoses[id] = pose;
            return pose;
        }

        private static void ReleasePoseHandler(Animator animator)
        {
            if (animator == null) return;
            int id = animator.GetHashCode();
            HumanPoseHandler handler;
            if (PoseHandlers.TryGetValue(id, out handler) && handler != null)
            {
                handler.Dispose();
            }
            PoseHandlers.Remove(id);
            CachedPoses.Remove(id);
            LastStanceFrame.Remove(animator.transform.GetHashCode());
        }

        private static Dictionary<string, int> _muscleIndex;

        private static Dictionary<string, int> MuscleIndex
        {
            get
            {
                if (_muscleIndex != null) return _muscleIndex;
                _muscleIndex = new Dictionary<string, int>(HumanTrait.MuscleCount);
                string[] names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length; i++)
                {
                    if (!_muscleIndex.ContainsKey(names[i])) _muscleIndex.Add(names[i], i);
                }
                return _muscleIndex;
            }
        }

        private static void SetMuscle(HumanPose pose, string muscleName, float value)
        {
            if (pose.muscles == null || string.IsNullOrEmpty(muscleName)) return;
            int index;
            if (!MuscleIndex.TryGetValue(muscleName, out index)) return;
            if (index >= 0 && index < pose.muscles.Length) pose.muscles[index] = value;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Quaternion> RiderBaseLocalRotation =
            new System.Collections.Generic.Dictionary<int, Quaternion>();

        private static void TurnRiderVisualDownhill(Animator animator, Transform model, Vector3 travelForward)
        {
            int id = model.GetHashCode();
            Quaternion baseLocal;
            if (!RiderBaseLocalRotation.TryGetValue(id, out baseLocal))
            {
                baseLocal = model.localRotation;
                RiderBaseLocalRotation[id] = baseLocal;
            }

            // Start from the authored model rotation so repeated stance calls
            // cannot accumulate yaw. The clip pose stays on the bones.
            model.localRotation = baseLocal;
            float appliedYaw = 0f;

            // Left foot leads downhill, right foot trails. The chest and knees
            // face the toe edge, across the board toward +X when travel is +Z.
            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (leftFoot != null && rightFoot != null)
            {
                Vector3 feet = leftFoot.position - rightFoot.position;
                feet.y = 0f;
                if (feet.sqrMagnitude > 0.0004f)
                {
                    feet.Normalize();
                    float footYaw = Vector3.SignedAngle(feet, travelForward, Vector3.up);
                    if (Mathf.Abs(footYaw) > 0.5f)
                    {
                        model.Rotate(0f, footYaw, 0f, Space.World);
                        appliedYaw += footYaw;
                    }
                }
            }

            RiderAppliedYaw[id] = appliedYaw;
        }

        private static readonly System.Collections.Generic.Dictionary<int, float> RiderAppliedYaw =
            new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>
        /// Edit mode does not keep Animator.Play. Sample Carve_Flow so every
        /// rider draws the same crouch before the whole-rider yaw.
        /// </summary>
        public static void SampleRideClip(Animator animator)
        {
#if UNITY_EDITOR
            if (Application.isPlaying || animator == null || animator.runtimeAnimatorController == null) return;

            AnimationClip ride = null;
            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null || clips[i].name.StartsWith("__preview__")) continue;
                if (clips[i].name == CarveFlow)
                {
                    ride = clips[i];
                    break;
                }
                if (ride == null && clips[i].name.IndexOf(CarveFlow, System.StringComparison.OrdinalIgnoreCase) >= 0
                    && clips[i].name.IndexOf("_Board", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    ride = clips[i];
                }
            }
            if (ride == null) return;

            if (!UnityEditor.AnimationMode.InAnimationMode()) UnityEditor.AnimationMode.StartAnimationMode();
            UnityEditor.AnimationMode.BeginSampling();
            UnityEditor.AnimationMode.SampleAnimationClip(animator.gameObject, ride, 0f);
            UnityEditor.AnimationMode.EndSampling();
#endif
        }

        /// <summary>
        /// Front of the crouched rider. The hand midpoint sits in front of the
        /// chest and stays consistent across the pack.
        /// </summary>
        public static bool TryGetStanceForward(Animator animator, Transform model, out Vector3 face)
        {
            face = Vector3.forward;
            Transform hips = Bone(animator, model, HumanBodyBones.Hips, "hips");
            Transform leftHand = Bone(animator, model, HumanBodyBones.LeftHand, "lefthand");
            Transform rightHand = Bone(animator, model, HumanBodyBones.RightHand, "righthand");
            Vector3 hands = Vector3.zero;
            bool haveHands = false;
            if (hips != null && leftHand != null && rightHand != null)
            {
                hands = (leftHand.position + rightHand.position) * 0.5f - hips.position;
                hands.y = 0f;
                haveHands = hands.sqrMagnitude > 0.0004f;
                if (haveHands) hands.Normalize();
            }

            // The hand midpoint stays in front of the crouch on every rider.
            // A shoulder cross product can point backward on one rider and
            // forward on another, which turns those riders to opposite sides.
            if (haveHands)
            {
                face = hands;
                return true;
            }

            Vector3 chest;
            if (TryGetChestForward(animator, model, out chest))
            {
                face = chest;
                return true;
            }
            return TryGetDrawnFaceDirection(animator, model, out face);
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

        private static bool TryGetChestForward(Animator animator, Transform model, out Vector3 chest)
        {
            chest = Vector3.forward;
            Transform left = Bone(animator, model, HumanBodyBones.LeftShoulder, "leftshoulder");
            Transform right = Bone(animator, model, HumanBodyBones.RightShoulder, "rightshoulder");
            if (left == null) left = Bone(animator, model, HumanBodyBones.LeftUpperArm, "leftarm");
            if (right == null) right = Bone(animator, model, HumanBodyBones.RightUpperArm, "rightarm");
            if (left == null || right == null) return false;

            Vector3 shoulder = right.position - left.position;
            shoulder.y = 0f;
            if (shoulder.sqrMagnitude < 0.0004f) return false;
            shoulder.Normalize();

            // Right minus left, crossed with up, points out of the chest.
            chest = Vector3.Cross(shoulder, Vector3.up);
            if (chest.sqrMagnitude < 0.0004f) return false;
            chest.Normalize();
            return true;
        }

        /// <summary>
        /// jett_board is an unskinned mesh on the rider root. Jump_Indy_Grab lifts
        /// the hips and leaves that mesh behind, so pin it under the boots every frame.
        /// </summary>
        private static void AttachBoardToFeet(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            if (board == null) return;

            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (leftFoot == null || rightFoot == null)
            {
                AlignBoardDownhill(model, travelForward);
                return;
            }

            Vector3 up = model.up.sqrMagnitude > 0.0004f ? model.up.normalized : Vector3.up;
            Vector3 travel = Vector3.ProjectOnPlane(travelForward, up);
            // The ride clip keeps the feet with the board. Point the deck down the
            // hill, the same way the rider visual faces, and pin it under the boots.
            Vector3 length = travel.sqrMagnitude > 0.0004f ? travel : (rightFoot.position - leftFoot.position);
            length = Vector3.ProjectOnPlane(length, up);
            if (length.sqrMagnitude < 0.0004f) return;
            length.Normalize();

            if (!OrientBoard(board, length, up))
            {
                AlignBoardDownhill(model, travelForward);
            }

            Bounds worldBounds;
            if (!TryBoardWorldBounds(board, out worldBounds)) return;

            Vector3 mid = (leftFoot.position + rightFoot.position) * 0.5f;
            float scale = Mathf.Max(0.01f, model.lossyScale.y);
            // Foot bones sit at the ankle. Drop the deck to the sole.
            float soleDrop = 0.08f * scale;
            float halfThickness = Vector3.Dot(worldBounds.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
            Vector3 targetCenter = mid - up * (soleDrop + halfThickness);
            board.position += targetCenter - worldBounds.center;
        }

        private static bool OrientBoard(Transform board, Vector3 length, Vector3 up)
        {
            Renderer renderer = BoardRenderer(board);
            if (renderer == null) return false;

            Vector3 size = renderer.localBounds.size;
            int lengthAxis = 0;
            int thinAxis = 0;
            float longest = -1f;
            float thinnest = float.MaxValue;
            float[] components = { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };
            for (int i = 0; i < 3; i++)
            {
                if (components[i] > longest)
                {
                    longest = components[i];
                    lengthAxis = i;
                }
                if (components[i] < thinnest)
                {
                    thinnest = components[i];
                    thinAxis = i;
                }
            }
            if (lengthAxis == thinAxis || longest < 0.0001f) return false;

            Vector3 lengthLocal = AxisVector(lengthAxis);
            Vector3 thinLocal = AxisVector(thinAxis);
            if (renderer.transform != board)
            {
                lengthLocal = board.InverseTransformDirection(renderer.transform.TransformDirection(lengthLocal));
                thinLocal = board.InverseTransformDirection(renderer.transform.TransformDirection(thinLocal));
            }
            if (lengthLocal.sqrMagnitude < 0.0001f || thinLocal.sqrMagnitude < 0.0001f) return false;
            lengthLocal.Normalize();
            thinLocal.Normalize();

            Quaternion localBasis = Quaternion.LookRotation(lengthLocal, thinLocal);
            board.rotation = Quaternion.LookRotation(length, up) * Quaternion.Inverse(localBasis);
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            if (Vector3.Dot(thinWorld, up) < 0f)
            {
                board.Rotate(length, 180f, Space.World);
            }
            return true;
        }

        private static Renderer BoardRenderer(Transform board)
        {
            if (board == null) return null;
            Renderer renderer = board.GetComponent<Renderer>();
            if (renderer == null) renderer = board.GetComponentInChildren<Renderer>(true);
            return renderer;
        }

        /// <summary>
        /// Bindings have a toe side and a heel side. After the board points
        /// downhill, spin it 180 degrees if that toe side faces away from the boots.
        /// </summary>
        private static void AlignBoardBindings(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) return;

            Vector3 toe = ToeEdgeDirection(animator, model, travelForward);
            Vector3 bindingToe;
            if (toe.sqrMagnitude < 0.0004f || !TryGetBindingToeDirection(board, out bindingToe)) return;
            if (Vector3.Dot(bindingToe, toe) < 0f)
            {
                // World Y only. The board stays flat and pointed downhill.
                board.Rotate(0f, 180f, 0f, Space.World);
            }
        }

        private static void ResetBoardDownhill(Transform model, Vector3 travelForward)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) return;
            board.localPosition = new Vector3(0f, 0.04f, 0f);
            OrientBoard(board, travelForward, Vector3.up);
        }

        private static Transform FindRideBoard(Transform model)
        {
            if (model == null) return null;
            Transform board = FindBoard(model);
            if (board == null && model.parent != null) board = FindBoard(model.parent);
            return board;
        }

        private static Transform FindBoardRoot(Transform model)
        {
            Transform board = FindRideBoard(model);
            if (board == null) return null;

            Transform root = board;
            while (root.parent != null)
            {
                string parentName = root.parent.name ?? "";
                bool parentIsBoard = parentName.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || parentName.IndexOf("snowboard", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!parentIsBoard) break;
                root = root.parent;
            }
            return root;
        }

        private static Transform FindRiderRoot(Transform model)
        {
            Transform riderRoot = model;
            while (riderRoot != null)
            {
                if (riderRoot.GetComponent<SnowboardController>() != null ||
                    riderRoot.GetComponent<PackRivalAI>() != null)
                {
                    return riderRoot;
                }
                riderRoot = riderRoot.parent;
            }
            return model.parent != null ? model.parent : model;
        }

        private static void PlantBootsOnBoard(Animator animator, Transform model)
        {
            Transform board = FindBoardRoot(model);
            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (board == null || leftFoot == null || rightFoot == null) return;

            Bounds boardBounds;
            if (!TryBoardWorldBounds(board, out boardBounds)) return;

            Vector3 feetMid = (leftFoot.position + rightFoot.position) * 0.5f;
            Transform riderRoot = FindRiderRoot(model);
            Vector3 boardShift = Vector3.zero;
            boardShift.x = Mathf.Clamp(feetMid.x - boardBounds.center.x, -2.5f, 2.5f);
            boardShift.z = Mathf.Clamp(feetMid.z - boardBounds.center.z, -2.5f, 2.5f);
            boardShift.y = Mathf.Clamp((riderRoot.position.y + 0.02f) - boardBounds.min.y, -2.5f, 2.5f);
            board.position += boardShift;

            if (!TryBoardWorldBounds(board, out boardBounds)) return;
            float footY = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            float lift = Mathf.Clamp(boardBounds.max.y - footY, -2f, 2f);
            // The board may be parented under the rider model. Keep the deck on
            // the snow while the boots rise onto the top of the board.
            Vector3 boardWorld = board.position;
            model.position += Vector3.up * lift;
            board.position = boardWorld;
        }

        /// <summary>
        /// bodyRotation alone has been leaving the rider square to the hill.
        /// Yaw the hips so hips.right runs along the board and the chest faces
        /// the toe edge. Board and feet stay pointed along travel.
        /// </summary>
        private static void EnforceSidewaysStance(Animator animator, Transform model, Vector3 travelForward)
        {
            if (animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            Transform board = FindBoardRoot(model);
            Vector3 boardForward = travelForward;
            Vector3 lengthDir;
            if (board != null && TryGetBoardLength(board, out lengthDir))
            {
                lengthDir.y = 0f;
                if (lengthDir.sqrMagnitude > 0.0004f)
                {
                    lengthDir.Normalize();
                    if (Vector3.Dot(lengthDir, travelForward) < 0f) lengthDir = -lengthDir;
                    boardForward = lengthDir;
                }
            }

            Vector3 hipsRight = hips.right;
            hipsRight.y = 0f;
            if (hipsRight.sqrMagnitude < 0.0004f) return;
            hipsRight.Normalize();

            float along = Vector3.SignedAngle(hipsRight, boardForward, Vector3.up);
            float against = Vector3.SignedAngle(hipsRight, -boardForward, Vector3.up);
            float yaw = Mathf.Abs(along) <= Mathf.Abs(against) ? along : against;
            if (Mathf.Abs(yaw) > 0.4f)
            {
                hips.Rotate(0f, yaw, 0f, Space.World);
            }

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                Vector3 look = travelForward;
                look.y = 0f;
                Vector3 headFlat = head.forward;
                headFlat.y = 0f;
                if (look.sqrMagnitude > 0.0004f && headFlat.sqrMagnitude > 0.0004f)
                {
                    float headYaw = Vector3.SignedAngle(headFlat.normalized, look.normalized, Vector3.up);
                    headYaw = Mathf.Clamp(headYaw, -70f, 70f);
                    head.Rotate(0f, headYaw * 0.65f, 0f, Space.World);
                }
            }
        }

        private static void ApplyRideLeanAndAirPitch(Animator animator, Transform model, Vector3 travelForward)
        {
            SnowboardController player = animator != null ? animator.GetComponentInParent<SnowboardController>() : null;
            if (player == null || model == null) return;

            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (leftFoot == null || rightFoot == null) return;

            Vector3 feetMid = (leftFoot.position + rightFoot.position) * 0.5f;
            Vector3 travel = travelForward;
            travel.y = 0f;
            if (travel.sqrMagnitude > 0.0004f)
            {
                travel.Normalize();
                // Regular stance: left foot leads a left carve, right foot leads a right carve.
                float lead = Mathf.Clamp(player.CarveYawDegrees / 34f, -1f, 1f) * 0.045f;
                if (!player.IsAirborne && Mathf.Abs(lead) > 0.002f)
                {
                    leftFoot.position += travel * -lead;
                    rightFoot.position += travel * lead;
                }
            }
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0004f) travel = Vector3.forward;
            travel.Normalize();

            Transform board = FindBoardRoot(model);
            float bank = player.IsAirborne ? 0f : player.CarveBankDegrees;
            if (Mathf.Abs(bank) > 0.05f && board != null)
            {
                // Carve turns the board and feet. The hips stay sideways.
                board.RotateAround(feetMid, travel, bank);
                leftFoot.RotateAround(feetMid, travel, bank);
                rightFoot.RotateAround(feetMid, travel, bank);
            }

            if (!player.IsAirborne) return;

            float yaw = player.AirYawAccum;
            if (Mathf.Abs(yaw) > 0.05f)
            {
                RotateRiderAndBoard(model, board, feetMid, Vector3.up, yaw);
            }

            Vector3 across = Vector3.Cross(Vector3.up, travel);
            if (across.sqrMagnitude < 0.0004f) across = Vector3.right;
            across.Normalize();
            // Nose-up only here. The full flip is applied as the last visible
            // rotation so a later stance rebuild cannot cancel it mid-air.
            float pitch = player.AirNosePitchDegrees;
            if (Mathf.Abs(pitch) > 0.05f)
            {
                RotateRiderAndBoard(model, board, feetMid, across, -pitch);
            }

            if (player.BoardDetached && board != null)
            {
                float t = player.UberPoseT;
                board.position += Vector3.up * Mathf.Lerp(0.15f, 0.85f, t) + travel * 0.35f;
                board.Rotate(Vector3.up, 220f * t, Space.World);
            }
        }

        private static void ApplyTrickMuscles(HumanPose pose, SnowboardController player)
        {
            if (player.ActiveUberPose >= 0)
            {
                float t = player.UberPoseT;
                if (player.ActiveUberPose == 1)
                {
                    SetMuscle(pose, "Left Arm Front-Back", 0.85f);
                    SetMuscle(pose, "Right Arm Front-Back", 0.85f);
                    SetMuscle(pose, "Left Arm Down-Up", 0.15f);
                    SetMuscle(pose, "Right Arm Down-Up", 0.15f);
                    SetMuscle(pose, "Left Upper Leg Front-Back", 0.05f);
                    SetMuscle(pose, "Right Upper Leg Front-Back", 0.05f);
                    SetMuscle(pose, "Spine Front-Back", -0.15f);
                }
                else if (player.ActiveUberPose == 2)
                {
                    SetMuscle(pose, "Left Arm Down-Up", -0.9f);
                    SetMuscle(pose, "Right Arm Down-Up", 0.7f);
                    SetMuscle(pose, "Spine Front-Back", 0.55f);
                    SetMuscle(pose, "Left Upper Leg Front-Back", 0.7f);
                    SetMuscle(pose, "Right Upper Leg Front-Back", -0.2f);
                }
                else
                {
                    SetMuscle(pose, "Left Arm Down-Up", 0.8f);
                    SetMuscle(pose, "Right Arm Down-Up", -0.2f);
                    SetMuscle(pose, "Left Forearm Stretch", 0.2f);
                    SetMuscle(pose, "Spine Front-Back", 0.2f + 0.2f * t);
                }
                return;
            }

            if (player.IsFlipping)
            {
                float tuck = Mathf.Sin(player.FlipProgress01 * Mathf.PI);
                SetMuscle(pose, "Left Upper Leg Front-Back", 0.35f + 0.45f * tuck);
                SetMuscle(pose, "Right Upper Leg Front-Back", 0.35f + 0.45f * tuck);
                SetMuscle(pose, "Left Lower Leg Stretch", 0.25f + 0.45f * tuck);
                SetMuscle(pose, "Right Lower Leg Stretch", 0.25f + 0.45f * tuck);
                SetMuscle(pose, "Spine Front-Back", 0.25f + 0.35f * tuck);
            }

            if (player.GrabPoseBlend <= 0.05f) return;
            float g = player.GrabPoseBlend;
            SetMuscle(pose, "Left Lower Leg Stretch", Mathf.Lerp(0.28f, -0.15f, g));
            SetMuscle(pose, "Right Lower Leg Stretch", Mathf.Lerp(0.28f, -0.15f, g));
            SetMuscle(pose, "Left Upper Leg Front-Back", Mathf.Lerp(0.48f, 0.95f, g));
            SetMuscle(pose, "Right Upper Leg Front-Back", Mathf.Lerp(0.48f, 0.95f, g));
            SetMuscle(pose, "Spine Front-Back", Mathf.Lerp(0.38f, 0.62f, g));
            SetMuscle(pose, "Chest Front-Back", Mathf.Lerp(0.16f, 0.38f, g));
            switch (player.GrabKind)
            {
                case 2: // Mute
                    SetMuscle(pose, "Left Arm Down-Up", -0.95f);
                    SetMuscle(pose, "Left Arm Front-Back", 0.72f);
                    SetMuscle(pose, "Left Forearm Stretch", -0.15f);
                    SetMuscle(pose, "Right Arm Down-Up", -0.18f);
                    SetMuscle(pose, "Right Arm Front-Back", -0.12f);
                    SetMuscle(pose, "Spine Left-Right", 0.28f);
                    break;
                case 3: // Melon
                    SetMuscle(pose, "Left Arm Down-Up", -0.92f);
                    SetMuscle(pose, "Left Arm Front-Back", -0.62f);
                    SetMuscle(pose, "Right Arm Down-Up", -0.12f);
                    SetMuscle(pose, "Right Arm Front-Back", 0.18f);
                    break;
                case 4: // Method
                    SetMuscle(pose, "Left Arm Down-Up", -0.95f);
                    SetMuscle(pose, "Left Arm Front-Back", -0.35f);
                    SetMuscle(pose, "Right Arm Down-Up", -0.05f);
                    SetMuscle(pose, "Right Arm Front-Back", 0.22f);
                    SetMuscle(pose, "Spine Front-Back", -0.15f);
                    SetMuscle(pose, "Chest Front-Back", -0.25f);
                    break;
                case 5: // Stalefish
                    SetMuscle(pose, "Right Arm Down-Up", -0.95f);
                    SetMuscle(pose, "Right Arm Front-Back", -0.7f);
                    SetMuscle(pose, "Left Arm Down-Up", -0.1f);
                    SetMuscle(pose, "Left Arm Front-Back", 0.16f);
                    SetMuscle(pose, "Spine Twist Left-Right", 0.35f);
                    break;
                case 6: // Nose
                    SetMuscle(pose, "Left Arm Front-Back", 0.9f);
                    SetMuscle(pose, "Left Arm Down-Up", -0.85f);
                    SetMuscle(pose, "Right Arm Down-Up", 0.4f);
                    SetMuscle(pose, "Spine Front-Back", 0.55f);
                    break;
                default: // Indy
                    SetMuscle(pose, "Right Arm Down-Up", -0.95f);
                    SetMuscle(pose, "Right Arm Front-Back", 0.68f);
                    SetMuscle(pose, "Right Forearm Stretch", -0.2f);
                    SetMuscle(pose, "Left Arm Down-Up", 0.58f);
                    SetMuscle(pose, "Left Arm Front-Back", -0.25f);
                    break;
            }
        }

        public const float GrabReachPassMeters = 0.12f;
        public const float BootLockPassMeters = 0.06f;
        public static float LastGrabHandDistance = -1f;
        public static float LastLeftBootToBoard = -1f;
        public static float LastRightBootToBoard = -1f;
        public static float PeakGrabHandDistance = -1f;
        public static float PeakLeftBootToBoard = -1f;
        public static float PeakRightBootToBoard = -1f;
        public static float PeakLeftBinding = -1f;
        public static float PeakRightBinding = -1f;
        public static float PeakHipAboveDeck = 99f;
        public static float PeakKneeAboveDeck = 99f;
        public static float PeakAnkleSpacing = -1f;
        public static float PeakFootDeckAngle = -1f;
        public static bool PeakBodyThroughBoard;
        public static int LastAppliedGrabKind;
        private static bool _grabDistanceLogged;
        private static MaterialPropertyBlock _boardGlowBlock;
        private static MaterialPropertyBlock BoardGlowBlock
        {
            get
            {
                if (_boardGlowBlock == null) _boardGlowBlock = new MaterialPropertyBlock();
                return _boardGlowBlock;
            }
        }

        public static void ResetGrabDistanceLog()
        {
            _grabDistanceLogged = false;
            LastGrabHandDistance = -1f;
            LastLeftBootToBoard = -1f;
            LastRightBootToBoard = -1f;
            PeakGrabHandDistance = -1f;
            PeakLeftBootToBoard = -1f;
            PeakRightBootToBoard = -1f;
            PeakLeftBinding = -1f;
            PeakRightBinding = -1f;
            PeakHipAboveDeck = 99f;
            PeakKneeAboveDeck = 99f;
            PeakAnkleSpacing = -1f;
            PeakFootDeckAngle = -1f;
            PeakBodyThroughBoard = false;
            LastAppliedGrabKind = 0;
        }

        /// <summary>
        /// Last write of the frame. Rebuilds the 238b54d sideways ride stance,
        /// then layers grab and flip on top. Does not replace the stance.
        /// </summary>
        public static void ApplyFinalPlayerTrickPose()
        {
            if (!Application.isPlaying) return;
            CacheRiderRefs();

            SnowboardController player = _cachedPlayer;
            if (player != null)
            {
                RiderRagdoll playerRagdoll = player.GetComponent<RiderRagdoll>();
                Animator animator = player.GetComponentInChildren<Animator>();
                if (playerRagdoll != null && playerRagdoll.PoseLocked)
                {
                    animator = null;
                }
                RiderPoser poser = animator != null ? PoserFor(player.transform) : null;
                if (poser != null)
                {
                    ApplyBoostBoardGlow(player, animator);
                    poser.Tick();
                    MeasurePoser(poser, player);
                    TrickSelfCheck.Sample(player, animator);
                    animator = null;
                }
                if (animator != null && animator.isHuman)
                {
                    ApplyBoostBoardGlow(player, animator);
                    LastStanceFrame.Remove(animator.transform.GetHashCode());
                    ApplySnowboardStance(animator, animator.transform, player.CarveTravelDirection);
                    ApplyVisibleFlip(player, animator);
                    if (player.IsAirborne || Mathf.Abs(player.CarveBankDegrees) > 0.05f)
                    {
                        LastStanceFrame.Remove(animator.transform.GetHashCode());
                        EnforceSidewaysStance(animator, animator.transform, player.CarveTravelDirection);
                    }
                    if (player.GrabPoseBlend > 0.2f)
                    {
                        ReachGrabHandToBoard(animator, animator.transform, player);
                        LogGrabDistanceOnce(animator, animator.transform, player);
                    }
                    else if (player.ActiveUberPose >= 0 && !player.BoardDetached)
                    {
                        LockBoardToBoots(animator, animator.transform, player);
                        MeasureBootLock(animator, animator.transform);
                    }
                    else if (player.IsGrounded && player.GrabPoseBlend < 0.05f)
                    {
                        LogRideBootLock(animator, animator.transform);
                    }
                    DriveDrawnSkinsFromAnimator(player.transform, animator);
                    TrickSelfCheck.Sample(player, animator);
                }
            }

            PackRivalAI[] rivals = _cachedRivals;
            if (rivals != null)
            {
                for (int i = 0; i < rivals.Length; i++)
                {
                    PackRivalAI rival = rivals[i];
                    if (rival == null) continue;
                    RiderRagdoll rivalRagdoll = rival.GetComponent<RiderRagdoll>();
                    if (rivalRagdoll != null && rivalRagdoll.PoseLocked) continue;
                    RiderPoser rivalPoser = PoserFor(rival.transform);
                    if (rivalPoser != null) { rivalPoser.Tick(); continue; }
                    Animator posed = rival.GetComponentInChildren<Animator>();
                    if (posed == null) continue;
                    LastStanceFrame.Remove(posed.transform.GetHashCode());
                    ApplySnowboardStance(posed, posed.transform, rival.transform.forward);
                    DriveDrawnSkinsFromAnimator(rival.transform, posed);
                }
            }

            TrickSelfCheck.SampleAll();
        }

        private static float _nextPoserMeasure;

        private static void MeasurePoser(RiderPoser poser, SnowboardController player)
        {
            if (player.IsGrounded && player.GrabPoseBlend < 0.05f)
            {
                if (Time.unscaledTime < _nextRideBootLog) return;
                _nextRideBootLog = Time.unscaledTime + 1f;
                RiderPoser.Measure g = poser.MeasureMesh();
                LastRideLeftBootToBoard = LastLeftBootToBoard = g.gapL;
                LastRideRightBootToBoard = LastRightBootToBoard = g.gapR;
                TrickSelfCheck.Append((g.crossed ? "WARNING" : "INFO") + " ride leftBootToBoard=" + g.gapL.ToString("0.000")
                    + " rightBootToBoard=" + g.gapR.ToString("0.000") + " crossed=" + g.crossed);
                return;
            }
            if (player.GrabPoseBlend < 0.85f || !player.GrabNameSettled || !player.IsAirborne || poser.Switching) return;
            if (_grabDistanceLogged && Time.unscaledTime < _nextPoserMeasure) return;
            _nextPoserMeasure = Time.unscaledTime + 0.1f;

            RiderPoser.Measure m = poser.MeasureMesh();
            LastGrabHandDistance = m.hand;
            LastLeftBootToBoard = m.gapL;
            LastRightBootToBoard = m.gapR;
            PeakGrabHandDistance = Mathf.Max(PeakGrabHandDistance, m.hand);
            PeakLeftBootToBoard = Mathf.Max(PeakLeftBootToBoard, m.gapL);
            PeakRightBootToBoard = Mathf.Max(PeakRightBootToBoard, m.gapR);
            PeakLeftBinding = Mathf.Max(PeakLeftBinding, m.soleL);
            PeakRightBinding = Mathf.Max(PeakRightBinding, m.soleR);
            PeakHipAboveDeck = Mathf.Min(PeakHipAboveDeck, m.hip);
            PeakKneeAboveDeck = Mathf.Min(PeakKneeAboveDeck, m.knee);
            PeakAnkleSpacing = PeakAnkleSpacing < 0f ? m.spacing : Mathf.Min(PeakAnkleSpacing, m.spacing);
            PeakFootDeckAngle = Mathf.Max(PeakFootDeckAngle, m.footAngle);
            if (m.through || m.crossed) PeakBodyThroughBoard = true;
            LastAppliedGrabKind = player.GrabKind;
            if (_grabDistanceLogged) return;
            _grabDistanceLogged = true;
            bool ok = m.hand < GrabReachPassMeters && m.gapL < BootLockPassMeters && m.gapR < BootLockPassMeters;
            TrickSelfCheck.Append((ok ? "PASS" : "FAIL") + " grab kind=" + player.GrabName
                + " handToBoard=" + m.hand.ToString("0.000")
                + " leftBootToBoard=" + m.gapL.ToString("0.000")
                + " rightBootToBoard=" + m.gapR.ToString("0.000"));
        }

        /// <summary>
        /// Rotate the visible rider and board around the board's lateral axis.
        /// Applied after stance so a later alignment pass cannot leave the flip unseen.
        /// </summary>
        private static void ApplyVisibleFlip(SnowboardController player, Animator animator)
        {
            if (player == null || animator == null || !player.IsAirborne) return;
            float pitch = player.AirPitchAccum;
            if (Mathf.Abs(pitch) < 0.05f) return;

            Transform model = animator.transform;
            Transform board = FindBoardRoot(model);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Vector3 pivot = model.position + Vector3.up * 0.9f;
            if (leftFoot != null && rightFoot != null) pivot = (leftFoot.position + rightFoot.position) * 0.5f;

            Vector3 travel = player.CarveTravelDirection;
            Vector3 lateral = Vector3.Cross(Vector3.up, travel);
            if (lateral.sqrMagnitude < 0.0004f) lateral = Vector3.right;
            lateral.Normalize();

            // Stance already applied nose pitch. Add the accumulated flip on the same axis.
            float already = player.AirNosePitchDegrees;
            float extra = pitch;
            if (Mathf.Abs(extra) < 0.05f) return;
            RotateRiderAndBoard(model, board, pivot, lateral, -extra);
        }

        private static void ReachGrabHandToBoard(Animator animator, Transform model, SnowboardController player)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            if (board == null) return;

            bool leftHand = player.GrabKind == 2 || player.GrabKind == 3 || player.GrabKind == 4 || player.GrabKind == 6;
            HumanBodyBones handBone = leftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            HumanBodyBones lowerBone = leftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            HumanBodyBones upperBone = leftHand ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
            Transform hand = animator.GetBoneTransform(handBone);
            Transform lower = animator.GetBoneTransform(lowerBone);
            Transform upper = animator.GetBoneTransform(upperBone);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (hand == null || lower == null || upper == null) return;

            float blend = Mathf.Clamp01(player.GrabPoseBlend);
            Vector3 travel = player.CarveTravelDirection;
            TuckLegsAndFoldTorso(animator, hips, chest, travel, blend, player.GrabKind);
            SeatFeetInBindings(animator, model, travel);
            LockBoardToBoots(animator, model, player);
            SeatFeetInBindings(animator, model, travel);

            Vector3 target;
            if (!TryGrabTarget(board, player, out target)) return;

            Vector3 pole = (chest != null ? chest.position : upper.position)
                + Vector3.Cross(Vector3.up, travel) * (leftHand ? -0.35f : 0.35f)
                - travel * 0.12f;
            // Lean the chest toward the edge so the hand can actually reach it.
            if (chest != null && blend > 0.2f)
            {
                Vector3 toTarget = target - chest.position;
                if (toTarget.sqrMagnitude > 0.0004f)
                {
                    chest.rotation = Quaternion.Slerp(chest.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 0.35f * blend);
                }
            }
            for (int pass = 0; pass < 4; pass++)
            {
                SolveTwoBoneIK(upper, lower, hand, target, pole, blend);
            }
            LockBoardToBoots(animator, model, player);
            SeatFeetInBindings(animator, model, travel);
            if (!TryGrabTarget(board, player, out target)) return;
            for (int pass = 0; pass < 2; pass++)
            {
                SolveTwoBoneIK(upper, lower, hand, target, pole, blend);
            }
            LockBoardToBoots(animator, model, player);
            SeatFeetInBindings(animator, model, travel);
            PoseFreeArm(animator, player, travel, blend);
        }

        private static void TuckLegsAndFoldTorso(Animator animator, Transform hips, Transform chest, Vector3 travel, float blend, int grabKind)
        {
            if (animator == null || !animator.isHuman || blend <= 0.001f) return;

            Transform leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (leftUpper == null || leftLower == null || leftFoot == null || rightUpper == null || rightLower == null || rightFoot == null) return;

            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0004f) travel = Vector3.forward;
            travel.Normalize();

            // Feet stay on the bindings. The knees fold up toward the chest and
            // the hips stay above the deck. Dropping the hips put the seat through the board.
            Vector3 leftHold = leftFoot.position;
            Vector3 rightHold = rightFoot.position;
            float deckY = Mathf.Min(leftHold.y, rightHold.y);
            if (hips != null && hips.position.y < deckY + 0.28f)
            {
                Vector3 hip = hips.position;
                hip.y = deckY + 0.34f;
                hips.position = hip;
            }

            float fold = grabKind == 4 ? 28f : 16f;
            float lean = grabKind == 4 ? -22f : 14f;
            Vector3 axis = Vector3.Cross(Vector3.up, travel).normalized;
            if (hips != null) hips.Rotate(axis, lean * blend, Space.World);
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (spine != null) spine.Rotate(axis, fold * blend, Space.World);
            if (grabKind == 5 && hips != null) hips.Rotate(Vector3.up, -16f * blend, Space.World);
            if (grabKind == 2 && chest != null) chest.Rotate(axis, 10f * blend, Space.World);

            Vector3 chestPoint = chest != null ? chest.position : (hips != null ? hips.position + Vector3.up * 0.25f : leftHold + Vector3.up * 0.7f);
            Vector3 leftPole = leftHold + Vector3.up * 0.42f + (chestPoint - leftHold) * 0.15f;
            Vector3 rightPole = rightHold + Vector3.up * 0.42f + (chestPoint - rightHold) * 0.15f;
            SolveTwoBoneIK(leftUpper, leftLower, leftFoot, leftHold, leftPole, blend);
            SolveTwoBoneIK(rightUpper, rightLower, rightFoot, rightHold, rightPole, blend);
        }

        /// <summary>
        /// Regular stance: left foot in the front binding, right foot in the back,
        /// knees over their own boots. The torso stays sideways.
        /// </summary>
        private static void SeatFeetInBindings(Animator animator, Transform model, Vector3 travelForward)
        {
            if (animator == null || !animator.isHuman || model == null) return;
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            Transform leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Renderer renderer = BoardRenderer(board);
            if (board == null || renderer == null || leftFoot == null || rightFoot == null) return;

            int lengthAxis;
            int widthAxis;
            int thinAxis;
            if (!TryBoardLocalAxes(renderer, out lengthAxis, out widthAxis, out thinAxis)) return;

            Vector3 travel = travelForward;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0004f) travel = Vector3.forward;
            travel.Normalize();
            Vector3 lengthWorld = renderer.transform.TransformDirection(AxisVector(lengthAxis));
            float lengthSign = Vector3.Dot(lengthWorld, travel) >= 0f ? 1f : -1f;
            Bounds local = renderer.localBounds;
            float stance = Mathf.Min(0.22f, local.extents[lengthAxis] * 0.42f);

            Vector3 frontLocal = local.center;
            Vector3 backLocal = local.center;
            frontLocal[lengthAxis] += lengthSign * stance;
            backLocal[lengthAxis] -= lengthSign * stance;
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            float thinSign = Vector3.Dot(thinWorld, Vector3.up) >= 0f ? 1f : -1f;
            frontLocal[thinAxis] += thinSign * local.extents[thinAxis];
            backLocal[thinAxis] += thinSign * local.extents[thinAxis];

            SnowboardController rider = animator.GetComponentInParent<SnowboardController>();
            if (rider != null && !rider.IsAirborne)
            {
                float lead = Mathf.Clamp(rider.CarveYawDegrees / 34f, -1f, 1f) * 0.03f;
                frontLocal[lengthAxis] += lengthSign * -lead;
                backLocal[lengthAxis] += lengthSign * lead;
            }

            float scale = Mathf.Max(0.01f, model.lossyScale.y);
            Vector3 front = renderer.transform.TransformPoint(frontLocal) + Vector3.up * (0.07f * scale);
            Vector3 back = renderer.transform.TransformPoint(backLocal) + Vector3.up * (0.07f * scale);
            Vector3 leftPole = front + Vector3.up * 0.28f + travel * 0.08f;
            Vector3 rightPole = back + Vector3.up * 0.28f - travel * 0.04f;
            SolveTwoBoneIK(leftUpper, leftLower, leftFoot, front, leftPole, 1f);
            SolveTwoBoneIK(rightUpper, rightLower, rightFoot, back, rightPole, 1f);

            Vector3 toe = Vector3.Cross(Vector3.up, travel).normalized;
            if (toe.sqrMagnitude > 0.0004f)
            {
                leftFoot.rotation = Quaternion.LookRotation(toe, Vector3.up);
                rightFoot.rotation = Quaternion.LookRotation(toe, Vector3.up);
            }
        }

        private static void PoseFreeArm(Animator animator, SnowboardController player, Vector3 travel, float blend)
        {
            if (animator == null || player == null || blend < 0.2f) return;
            bool leftGrabs = player.GrabKind == 2 || player.GrabKind == 3 || player.GrabKind == 4 || player.GrabKind == 6;
            HumanBodyBones upperBone = leftGrabs ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm;
            HumanBodyBones lowerBone = leftGrabs ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm;
            HumanBodyBones handBone = leftGrabs ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
            Transform upper = animator.GetBoneTransform(upperBone);
            Transform lower = animator.GetBoneTransform(lowerBone);
            Transform hand = animator.GetBoneTransform(handBone);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (upper == null || lower == null || hand == null) return;
            Vector3 side = Vector3.Cross(Vector3.up, travel).normalized * (leftGrabs ? -1f : 1f);
            Vector3 target = (chest != null ? chest.position : upper.position) + side * 0.28f + Vector3.down * 0.18f - travel * 0.04f;
            SolveTwoBoneIK(upper, lower, hand, target, upper.position + side * 0.2f, blend * 0.85f);
        }

        private static void LockBoardToBoots(Animator animator, Transform model, SnowboardController player)
        {
            if (animator == null || model == null || player == null || player.BoardDetached) return;
            PinBoardToSoles(animator, model, player.CarveTravelDirection);
        }

        /// <summary>
        /// Seat the deck on both soles in board space. World AABB placement
        /// drops the board when the rider tucks or flips.
        /// </summary>
        private static void PinBoardToSoles(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Renderer renderer = BoardRenderer(board);
            if (board == null || leftFoot == null || rightFoot == null || renderer == null) return;

            int lengthAxis;
            int widthAxis;
            int thinAxis;
            if (!TryBoardLocalAxes(renderer, out lengthAxis, out widthAxis, out thinAxis)) return;

            float scale = Mathf.Max(0.01f, model.lossyScale.y);
            Vector3 upHint = model.up.sqrMagnitude > 0.0004f ? model.up.normalized : Vector3.up;
            Vector3 soleLeft = leftFoot.position - upHint * (0.07f * scale);
            Vector3 soleRight = rightFoot.position - upHint * (0.07f * scale);
            Vector3 soleMid = (soleLeft + soleRight) * 0.5f;

            Vector3 length = soleRight - soleLeft;
            length = Vector3.ProjectOnPlane(length, upHint);
            if (length.sqrMagnitude < 0.0004f)
            {
                length = Vector3.ProjectOnPlane(travelForward, upHint);
            }
            if (length.sqrMagnitude < 0.0004f) return;
            length.Normalize();
            // Keep the nose toward travel when the feet already span the deck.
            Vector3 travel = Vector3.ProjectOnPlane(travelForward, upHint);
            if (travel.sqrMagnitude > 0.0004f && Vector3.Dot(length, travel) < 0f) length = -length;

            Vector3 across = Vector3.Cross(upHint, length);
            if (across.sqrMagnitude < 0.0004f) across = Vector3.right;
            across.Normalize();
            Vector3 deckUp = Vector3.Cross(length, across).normalized;
            if (Vector3.Dot(deckUp, upHint) < 0f) deckUp = -deckUp;

            if (!OrientBoard(board, length, deckUp)) return;

            Bounds local = renderer.localBounds;
            Vector3 deckLocal = local.center;
            float thinSign = 1f;
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            if (Vector3.Dot(thinWorld, deckUp) < 0f) thinSign = -1f;
            deckLocal[thinAxis] += thinSign * local.extents[thinAxis];

            Vector3 deckWorld = renderer.transform.TransformPoint(deckLocal);
            board.position += soleMid - deckWorld;

            // Slide along the deck so each sole sits over its binding, not past the edge.
            Vector3 leftLocal = renderer.transform.InverseTransformPoint(soleLeft);
            Vector3 rightLocal = renderer.transform.InverseTransformPoint(soleRight);
            float soleLength = (leftLocal[lengthAxis] + rightLocal[lengthAxis]) * 0.5f;
            float deckLength = local.center[lengthAxis];
            float lengthScale = AxisWorldScale(renderer.transform, lengthAxis);
            board.position += renderer.transform.TransformDirection(AxisVector(lengthAxis)) * ((soleLength - deckLength) * lengthScale);
        }

        private static bool TryBoardLocalAxes(Renderer renderer, out int lengthAxis, out int widthAxis, out int thinAxis)
        {
            lengthAxis = 0;
            widthAxis = 2;
            thinAxis = 1;
            if (renderer == null) return false;
            Vector3 size = renderer.localBounds.size;
            float[] components = { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };
            lengthAxis = 0;
            thinAxis = 0;
            for (int i = 1; i < 3; i++)
            {
                if (components[i] > components[lengthAxis]) lengthAxis = i;
                if (components[i] < components[thinAxis]) thinAxis = i;
            }
            if (lengthAxis == thinAxis) return false;
            widthAxis = 3 - lengthAxis - thinAxis;
            return true;
        }

        private static float AxisWorldScale(Transform t, int axis)
        {
            Vector3 scale = t.lossyScale;
            float value = axis == 0 ? scale.x : axis == 1 ? scale.y : scale.z;
            return Mathf.Max(0.01f, Mathf.Abs(value));
        }

        public static float LastRideLeftBootToBoard = -1f;
        public static float LastRideRightBootToBoard = -1f;
        private static float _nextRideBootLog;

        private static void MeasureBootLock(Animator animator, Transform model)
        {
            if (animator == null || model == null) return;
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (board == null || leftFoot == null || rightFoot == null) return;

            LastLeftBootToBoard = SoleToBindingLocal(board, leftFoot, model);
            LastRightBootToBoard = SoleToBindingLocal(board, rightFoot, model);
        }

        public static void LogRideBootLock(Animator animator, Transform model)
        {
            if (animator == null || model == null || Time.unscaledTime < _nextRideBootLog) return;
            _nextRideBootLog = Time.unscaledTime + 1f;
            MeasureBootLock(animator, model);
            LastRideLeftBootToBoard = LastLeftBootToBoard;
            LastRideRightBootToBoard = LastRightBootToBoard;
            TrickSelfCheck.Append("INFO ride leftBootToBoard=" + LastRideLeftBootToBoard.ToString("0.000")
                + " rightBootToBoard=" + LastRideRightBootToBoard.ToString("0.000"));
        }

        private static void MeasureGrabPose(Animator animator, Transform model, SnowboardController player)
        {
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            Renderer renderer = BoardRenderer(board);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (renderer == null || leftFoot == null || rightFoot == null || hips == null) return;

            int lengthAxis;
            int widthAxis;
            int thinAxis;
            if (!TryBoardLocalAxes(renderer, out lengthAxis, out widthAxis, out thinAxis)) return;
            Vector3 travel = player.CarveTravelDirection;
            Vector3 lengthWorld = renderer.transform.TransformDirection(AxisVector(lengthAxis));
            float lengthSign = Vector3.Dot(lengthWorld, travel) >= 0f ? 1f : -1f;
            Bounds local = renderer.localBounds;
            float stance = Mathf.Min(0.22f, local.extents[lengthAxis] * 0.42f);
            Vector3 frontLocal = local.center;
            Vector3 backLocal = local.center;
            frontLocal[lengthAxis] += lengthSign * stance;
            backLocal[lengthAxis] -= lengthSign * stance;
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            float thinSign = Vector3.Dot(thinWorld, Vector3.up) >= 0f ? 1f : -1f;
            frontLocal[thinAxis] += thinSign * local.extents[thinAxis];
            backLocal[thinAxis] += thinSign * local.extents[thinAxis];
            Vector3 front = renderer.transform.TransformPoint(frontLocal);
            Vector3 back = renderer.transform.TransformPoint(backLocal);
            float scale = Mathf.Max(0.01f, model.lossyScale.y);
            Vector3 leftSole = leftFoot.position - Vector3.up * (0.07f * scale);
            Vector3 rightSole = rightFoot.position - Vector3.up * (0.07f * scale);
            float leftBind = Vector3.Distance(leftSole, front);
            float rightBind = Vector3.Distance(rightSole, back);
            PeakLeftBinding = PeakLeftBinding < 0f ? leftBind : Mathf.Max(PeakLeftBinding, leftBind);
            PeakRightBinding = PeakRightBinding < 0f ? rightBind : Mathf.Max(PeakRightBinding, rightBind);

            float deckY = (front.y + back.y) * 0.5f;
            float hipAbove = hips.position.y - deckY;
            float kneeAbove = 99f;
            if (leftKnee != null) kneeAbove = Mathf.Min(kneeAbove, leftKnee.position.y - deckY);
            if (rightKnee != null) kneeAbove = Mathf.Min(kneeAbove, rightKnee.position.y - deckY);
            PeakHipAboveDeck = Mathf.Min(PeakHipAboveDeck, hipAbove);
            PeakKneeAboveDeck = Mathf.Min(PeakKneeAboveDeck, kneeAbove);
            float spacing = Vector3.Distance(leftFoot.position, rightFoot.position);
            PeakAnkleSpacing = PeakAnkleSpacing < 0f ? spacing : Mathf.Min(PeakAnkleSpacing, spacing);
            float footAngle = Vector3.Angle(leftFoot.up, thinWorld * thinSign);
            footAngle = Mathf.Max(footAngle, Vector3.Angle(rightFoot.up, thinWorld * thinSign));
            PeakFootDeckAngle = Mathf.Max(PeakFootDeckAngle, footAngle);
            if (hipAbove < 0.12f || kneeAbove < 0.02f || hips.position.y < deckY) PeakBodyThroughBoard = true;
        }

        public static bool GrabPoseHonest()
        {
            return PeakLeftBinding >= 0f && PeakLeftBinding < 0.08f
                && PeakRightBinding >= 0f && PeakRightBinding < 0.08f
                && PeakHipAboveDeck > 0.16f
                && PeakKneeAboveDeck > 0.04f
                && PeakAnkleSpacing > 0.28f
                && PeakFootDeckAngle < 55f
                && !PeakBodyThroughBoard
                && PeakGrabHandDistance >= 0f && PeakGrabHandDistance < GrabReachPassMeters;
        }

        private static float SoleToBindingLocal(Transform board, Transform foot, Transform model)
        {
            Renderer renderer = BoardRenderer(board);
            if (renderer == null || board == null || foot == null) return 99f;

            int lengthAxis;
            int widthAxis;
            int thinAxis;
            if (!TryBoardLocalAxes(renderer, out lengthAxis, out widthAxis, out thinAxis)) return 99f;

            float scale = model != null ? Mathf.Max(0.01f, model.lossyScale.y) : 1f;
            Vector3 upHint = model != null && model.up.sqrMagnitude > 0.0004f ? model.up.normalized : Vector3.up;
            Vector3 sole = foot.position - upHint * (0.07f * scale);

            Bounds local = renderer.localBounds;
            Vector3 soleLocal = renderer.transform.InverseTransformPoint(sole);
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            float thinSign = Vector3.Dot(thinWorld, upHint) >= 0f ? 1f : -1f;

            Vector3 binding = local.center;
            binding[thinAxis] += thinSign * local.extents[thinAxis];
            binding[lengthAxis] = Mathf.Clamp(soleLocal[lengthAxis], local.min[lengthAxis], local.max[lengthAxis]);
            binding[widthAxis] = Mathf.Clamp(soleLocal[widthAxis], local.min[widthAxis], local.max[widthAxis]);

            Vector3 bindingWorld = renderer.transform.TransformPoint(binding);
            float distance = Vector3.Distance(sole, bindingWorld);
            // A boot under the deck is off the binding even if the thin-axis gap is small.
            float side = (soleLocal[thinAxis] - local.center[thinAxis]) * thinSign;
            if (side < -0.01f) distance = Mathf.Max(distance, 0.08f);
            return distance;
        }

        private static void SolveTwoBoneIK(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole, float blend)
        {
            if (upper == null || lower == null || hand == null || blend <= 0.001f) return;

            Vector3 root = upper.position;
            float lenUpper = Vector3.Distance(root, lower.position);
            float lenLower = Vector3.Distance(lower.position, hand.position);
            if (lenUpper < 0.01f || lenLower < 0.01f) return;

            Vector3 toTarget = target - root;
            float dist = Mathf.Clamp(toTarget.magnitude, 0.02f, lenUpper + lenLower - 0.002f);
            Vector3 dir = toTarget.sqrMagnitude > 0.000001f ? toTarget.normalized : upper.forward;

            float cosShoulder = (lenUpper * lenUpper + dist * dist - lenLower * lenLower) / (2f * lenUpper * dist);
            cosShoulder = Mathf.Clamp(cosShoulder, -1f, 1f);
            float shoulderAngle = Mathf.Acos(cosShoulder) * Mathf.Rad2Deg;

            Vector3 poleDir = pole - root;
            Vector3 axis = Vector3.Cross(dir, poleDir);
            if (axis.sqrMagnitude < 0.000001f) axis = Vector3.Cross(dir, Vector3.up);
            if (axis.sqrMagnitude < 0.000001f) axis = Vector3.right;
            axis.Normalize();

            Vector3 elbowDir = Quaternion.AngleAxis(shoulderAngle, axis) * dir;
            Vector3 elbow = root + elbowDir * lenUpper;

            RotateBoneToward(upper, lower.position, elbow, blend);
            RotateBoneToward(lower, hand.position, target, blend);
            RotateBoneToward(upper, hand.position, target, blend * 0.35f);
            RotateBoneToward(lower, hand.position, target, blend);
        }

        private static void RotateBoneToward(Transform bone, Vector3 currentEnd, Vector3 desiredEnd, float blend)
        {
            Vector3 from = currentEnd - bone.position;
            Vector3 to = desiredEnd - bone.position;
            if (from.sqrMagnitude < 0.000001f || to.sqrMagnitude < 0.000001f) return;
            Quaternion delta = Quaternion.FromToRotation(from, to);
            bone.rotation = Quaternion.Slerp(bone.rotation, delta * bone.rotation, Mathf.Clamp01(blend));
        }

        private static bool TryGrabTarget(Transform board, SnowboardController player, out Vector3 target)
        {
            target = Vector3.zero;
            Renderer renderer = BoardRenderer(board);
            if (renderer == null || player == null) return false;

            int lengthAxis;
            int widthAxis;
            int thinAxis;
            if (!TryBoardLocalAxes(renderer, out lengthAxis, out widthAxis, out thinAxis)) return false;

            Bounds local = renderer.localBounds;
            Vector3 travel = player.CarveTravelDirection;
            Vector3 lengthWorld = renderer.transform.TransformDirection(AxisVector(lengthAxis));
            float lengthSign = Vector3.Dot(lengthWorld, travel) >= 0f ? 1f : -1f;
            Vector3 widthWorld = renderer.transform.TransformDirection(AxisVector(widthAxis));
            Vector3 toe = Vector3.Cross(Vector3.up, travel);
            float toeSign = Vector3.Dot(widthWorld, toe) >= 0f ? 1f : -1f;
            Vector3 thinWorld = renderer.transform.TransformDirection(AxisVector(thinAxis));
            float thinSign = Vector3.Dot(thinWorld, Vector3.up) >= 0f ? 1f : -1f;

            Vector3 localTarget = local.center;
            localTarget[thinAxis] += thinSign * local.extents[thinAxis];
            float halfLength = local.extents[lengthAxis];
            float halfWidth = local.extents[widthAxis];
            switch (player.GrabKind)
            {
                case 2: // Mute: front hand, toe edge, near the front foot
                    localTarget[widthAxis] += toeSign * halfWidth;
                    localTarget[lengthAxis] += lengthSign * halfLength * 0.42f;
                    break;
                case 3: // Melon: front hand, heel edge, between the feet
                    localTarget[widthAxis] += -toeSign * halfWidth;
                    localTarget[lengthAxis] += lengthSign * halfLength * 0.05f;
                    break;
                case 4: // Method: front hand, heel edge, board pulled up behind
                    localTarget[widthAxis] += -toeSign * halfWidth;
                    localTarget[lengthAxis] += -lengthSign * halfLength * 0.28f;
                    break;
                case 5: // Stalefish: back hand, heel edge, behind the back leg
                    localTarget[widthAxis] += -toeSign * halfWidth;
                    localTarget[lengthAxis] += -lengthSign * halfLength * 0.55f;
                    break;
                case 6: // Nose
                    localTarget[lengthAxis] += lengthSign * halfLength * 0.92f;
                    break;
                default: // Indy: back hand, toe edge
                    localTarget[widthAxis] += toeSign * halfWidth;
                    localTarget[lengthAxis] += -lengthSign * halfLength * 0.25f;
                    break;
            }

            target = renderer.transform.TransformPoint(localTarget);
            return true;
        }

        private static void LogGrabDistanceOnce(Animator animator, Transform model, SnowboardController player)
        {
            if (player.GrabPoseBlend < 0.85f) return;
            if (!player.GrabNameSettled) return;
            if (!player.IsAirborne) return;
            bool leftHand = player.GrabKind == 2 || player.GrabKind == 3 || player.GrabKind == 4 || player.GrabKind == 6;
            Transform hand = animator.GetBoneTransform(leftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform board = FindBoardRoot(model);
            if (board == null) board = FindBoard(model);
            if (hand == null || board == null) return;

            Vector3 target;
            if (!TryGrabTarget(board, player, out target)) return;
            LastGrabHandDistance = Vector3.Distance(hand.position, target);
            MeasureBootLock(animator, model);
            MeasureGrabPose(animator, model, player);
            PeakGrabHandDistance = PeakGrabHandDistance < 0f ? LastGrabHandDistance : Mathf.Max(PeakGrabHandDistance, LastGrabHandDistance);
            PeakLeftBootToBoard = PeakLeftBootToBoard < 0f ? LastLeftBootToBoard : Mathf.Max(PeakLeftBootToBoard, LastLeftBootToBoard);
            PeakRightBootToBoard = PeakRightBootToBoard < 0f ? LastRightBootToBoard : Mathf.Max(PeakRightBootToBoard, LastRightBootToBoard);
            LastAppliedGrabKind = player.GrabKind;
            if (_grabDistanceLogged) return;
            _grabDistanceLogged = true;

            try
            {
                string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Logs"));
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, "trickdemo.txt");
                bool bootsOk = PeakLeftBootToBoard >= 0f && PeakLeftBootToBoard < BootLockPassMeters
                    && PeakRightBootToBoard >= 0f && PeakRightBootToBoard < BootLockPassMeters;
                bool handOk = PeakGrabHandDistance >= 0f && PeakGrabHandDistance < GrabReachPassMeters;
                string line = (handOk && bootsOk ? "PASS" : "FAIL")
                    + " grab kind=" + player.GrabName
                    + " handToBoard=" + PeakGrabHandDistance.ToString("0.000")
                    + " leftBootToBoard=" + PeakLeftBootToBoard.ToString("0.000")
                    + " rightBootToBoard=" + PeakRightBootToBoard.ToString("0.000");
                System.IO.File.AppendAllText(path, line + "\n");
            }
            catch (System.Exception)
            {
            }
        }

        private static void ApplyBoostBoardGlow(SnowboardController player, Animator animator)
        {
            Transform board = FindBoardRoot(animator.transform);
            if (board == null) board = FindBoard(animator.transform);
            if (board == null) return;
            Renderer[] renderers = GetCachedBoardRenderers(board);
            bool glow = player.IsBoosting;
            Color emission = glow ? new Color(1.6f, 0.85f, 0.15f, 1f) : Color.black;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(BoardGlowBlock);
                BoardGlowBlock.SetColor("_EmissionColor", emission);
                renderer.SetPropertyBlock(BoardGlowBlock);
                if (glow && renderer.sharedMaterial != null) renderer.sharedMaterial.EnableKeyword("_EMISSION");
            }
        }

        private static void RotateRiderAndBoard(Transform model, Transform board, Vector3 pivot, Vector3 axis, float degrees)
        {
            model.RotateAround(pivot, axis, degrees);
            if (board != null && board != model && !board.IsChildOf(model))
            {
                board.RotateAround(pivot, axis, degrees);
            }
        }

        private static bool TryBoardWorldBounds(Transform board, out Bounds bounds)
        {
            bounds = new Bounds();
            Renderer[] renderers = GetCachedBoardRenderers(board);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled) continue;
                if (IsBodyRenderer(renderer)) continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else bounds.Encapsulate(renderer.bounds);
            }
            return any;
        }

        private static bool IsBodyRenderer(Renderer renderer)
        {
            Transform t = renderer.transform;
            while (t != null)
            {
                string n = t.name ?? "";
                if (n.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                t = t.parent;
            }
            return false;
        }

        private static void PinBoardUnderFeet(Animator animator, Transform model)
        {
            Transform board = FindBoard(model);
            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (board == null || leftFoot == null || rightFoot == null) return;

            Bounds worldBounds;
            if (!TryBoardWorldBounds(board, out worldBounds)) return;

            Vector3 mid = (leftFoot.position + rightFoot.position) * 0.5f;
            Vector3 delta = mid - worldBounds.center;
            delta.y = 0f;
            board.position += delta;
        }

        private static Vector3 ToeEdgeDirection(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform leftToe = Bone(animator, model, HumanBodyBones.LeftToes, "lefttoe");
            Transform rightToe = Bone(animator, model, HumanBodyBones.RightToes, "righttoe");
            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            Vector3 toe = Vector3.zero;
            if (leftToe != null && leftFoot != null) toe += leftToe.position - leftFoot.position;
            if (rightToe != null && rightFoot != null) toe += rightToe.position - rightFoot.position;
            toe.y = 0f;
            if (toe.sqrMagnitude > 0.0004f) return toe.normalized;

            Vector3 chest;
            if (TryGetChestForward(animator, model, out chest))
            {
                chest.y = 0f;
                if (chest.sqrMagnitude > 0.0004f) return chest.normalized;
            }
            Vector3 across = Vector3.Cross(Vector3.up, travelForward);
            return across.sqrMagnitude > 0.0004f ? across.normalized : Vector3.right;
        }

        private static bool TryGetBindingToeDirection(Transform board, out Vector3 toe)
        {
            // jett_board is not readable, so binding direction cannot come from
            // mesh vertices. Renderer bounds do not encode the highback side.
            toe = Vector3.zero;
            return false;
        }

        private static Vector3 AxisVector(int axis)
        {
            if (axis == 0) return Vector3.right;
            if (axis == 1) return Vector3.up;
            return Vector3.forward;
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

        private static Renderer[] GetCachedBoardRenderers(Transform board)
        {
            if (board == null) return System.Array.Empty<Renderer>();
            int id = board.GetHashCode();
            Renderer[] cached;
            if (CachedBoardRenderers.TryGetValue(id, out cached) && cached != null) return cached;
            cached = board.GetComponentsInChildren<Renderer>(true);
            CachedBoardRenderers[id] = cached;
            return cached;
        }

        private static Transform FindBoard(Transform model)
        {
            if (model == null) return null;
            int id = model.GetHashCode();
            Transform cached;
            if (CachedBoards.TryGetValue(id, out cached) && cached != null) return cached;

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
            if (best != null)
            {
                CachedBoards[id] = best;
                return best;
            }
            Transform board = FindChildContaining(model, "jett_board");
            if (board == null) board = FindChildContaining(model, "board");
            if (board != null) CachedBoards[id] = board;
            return board;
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
            if (head == null) return false;

            // Whole-goggle bounds include the strap behind the skull. In Idle_Lounge
            // that center can sit on the wrong side of the head bone, so the face
            // read fails or points backward while the rider is standing still.
            // The mirror-lens submesh stays on the front of the goggles.
            Vector3 lensPoint;
            if (TryGetLensPoint(model, out lensPoint))
            {
                face = lensPoint - head.position;
                face.y = 0f;
                if (face.sqrMagnitude > 0.0004f) return true;
            }

            Transform lens = FindLens(model);
            if (lens == null) return false;

            Bounds lensBounds;
            if (!TryRendererBounds(lens, out lensBounds)) return false;

            face = lensBounds.center - head.position;
            face.y = 0f;
            return face.sqrMagnitude > 0.0004f;
        }

        private static Mesh _lensBake;

        private static bool TryGetLensPoint(Transform model, out Vector3 lensPoint)
        {
            lensPoint = Vector3.zero;
            SkinnedMeshRenderer skin = FindGoggleSkin(model);
            if (skin == null || skin.sharedMesh == null) return false;

            int lensSubmesh = FindLensSubmesh(skin);
            if (lensSubmesh < 0) return false;

            if (_lensBake == null) _lensBake = new Mesh();
            skin.BakeMesh(_lensBake);
            if (lensSubmesh >= _lensBake.subMeshCount) return false;

            int[] indices = _lensBake.GetIndices(lensSubmesh);
            Vector3[] vertices = _lensBake.vertices;
            if (indices == null || indices.Length == 0 || vertices == null || vertices.Length == 0) return false;

            Vector3 sum = Vector3.zero;
            int used = 0;
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i];
                if (index < 0 || index >= vertices.Length) continue;
                sum += vertices[index];
                used++;
            }
            if (used == 0) return false;

            lensPoint = skin.transform.TransformPoint(sum / used);
            return true;
        }

        private static SkinnedMeshRenderer FindGoggleSkin(Transform model)
        {
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] != null && skins[i].name.IndexOf("goggle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return skins[i];
                }
            }
            return null;
        }

        private static int FindLensSubmesh(SkinnedMeshRenderer skin)
        {
            Material[] materials = skin.sharedMaterials;
            int count = skin.sharedMesh.subMeshCount;
            for (int i = 0; i < count; i++)
            {
                string key = skin.name;
                if (materials != null && i < materials.Length && materials[i] != null)
                {
                    key += " " + materials[i].name;
                }
                key = key.ToLowerInvariant();
                if (key.Contains("strap")) continue;
                if (key.Contains("lens") || key.Contains("mirror")) return i;
            }
            return -1;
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

            // IsGrounded stays false until the first ground check. That check now
            // runs in Start, before the first LateUpdate. Do not treat the start
            // line as a jump: Jump_Indy_Grab opens on the same camera-facing
            // straddle as Idle_Lounge, and the rivals never take this branch.
            // Keep the clean HumanPose ride stance in the air. Jump_Indy_Grab
            // twists the rider sideways, so the ollie is posed instead.
            if (!controller.IsGrounded && !controller.IsGrinding)
            {
                return FirstAvailable(CarveFlow, IdleLounge);
            }

            // Stay in the ride clip at the start line, including 0 MPH. Idle_Lounge
            // is the finish pose, after the race is over.
            if (!controller.RaceFinished)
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
            float vertical = body != null ? RiderPhysics.GetVelocity(body).y : 0f;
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
