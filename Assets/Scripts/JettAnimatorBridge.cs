using System.Collections;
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
            if (controller != null && !_drawDiagStarted)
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
            if (!Application.isPlaying)
            {
                ApplyEditModeRidePose();
                return;
            }

            BindIfNeeded();
            if (animator == null)
            {
                ReportDiag("early-return animator=null");
                return;
            }
            if (controller == null && rival == null)
            {
                ReportDiag("early-return controller=null rival=null");
                return;
            }

            // Pose even if the controller asset is missing. Rivals still need the stance.
            ApplyRideStance();

            if (!HasAnimator)
            {
                ReportDiag("stance-only hasAnimator=false");
                return;
            }

            string desired = ResolveDesiredState();
            // Start() records Carve_Flow even when Play did not leave Idle_Lounge.
            // Trust the animator, not _currentState, or the idle clip never changes.
            if (desired != _currentState || !AnimatorIsInState(desired))
            {
                CrossFadeSafe(desired);
            }

            ReportDiag(null);
            SaveLateBonePose();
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

            float chestDot = 0f;
            float faceDot = 0f;
            Vector3 chest;
            if (TryGetChestForward(animator, transform, out chest)) chestDot = Vector3.Dot(chest, travel);
            Vector3 face;
            if (TryGetPosedFaceDirection(animator, transform, out face) && face.sqrMagnitude > 0.0004f)
            {
                faceDot = Vector3.Dot(face.normalized, travel);
            }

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
                + " faceDot=" + faceDot.ToString("0.00");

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
            // Sample Carve_Flow, then apply the same sideways stance used while riding.
            if (HasAnimator && !AnimatorIsInState(CarveFlow))
            {
                animator.Play(CarveFlow, 0, 0f);
                animator.Update(0f);
                _currentState = CarveFlow;
            }

            ApplyRideStance();
        }

        private void OnGUI()
        {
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
                    Debug.Log("[TrickyBones] rebound " + HierarchyPath(skin.transform)
                        + " to animator bones count=" + rebound
                        + " hips=" + HierarchyPath(hips));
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
                    Debug.Log("[TrickyDraw] hid duplicate rider mesh " + HierarchyPath(renderer.transform));
                    continue;
                }

                if (riderRoot == null)
                {
                    renderer.enabled = false;
                    hidden++;
                    Debug.Log("[TrickyDraw] hid stray rider mesh " + HierarchyPath(renderer.transform));
                }
            }
            if (hidden > 0) Debug.Log("[TrickyDraw] hid " + hidden + " unposed rider mesh(es)");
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
                    Debug.Log("[TrickyDraw] rebound " + HierarchyPath(skin.transform) + " bones=" + rebound
                        + " rootBone=" + HierarchyPath(skin.rootBone));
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

        private void ApplyRideStance()
        {
            Transform rider = controller != null ? controller.transform : (rival != null ? rival.transform : transform.parent);
            Vector3 travel = rider != null ? rider.forward : Vector3.forward;
            ApplySnowboardStance(animator, transform, travel);
        }

        /// <summary>
        /// Snowboard stance: board length follows travel, chest and face point
        /// across the board. Yawing the whole model cannot do this, because the
        /// board is part of the same rider and would turn with the body.
        /// The board mesh is rigid and parented to the rider root, while jump
        /// clips lift the hips, so the board is pinned to the feet after posing.
        /// </summary>
        public static void ApplySnowboardStance(Animator animator, Transform model, Vector3 travelForward)
        {
            if (model == null) return;

            travelForward.y = 0f;
            if (travelForward.sqrMagnitude < 0.0004f) travelForward = Vector3.forward;
            travelForward.Normalize();

            AlignFeetAlongBoard(animator, model, travelForward);
            // Idle_Lounge can leave the chest facing the chase camera even after the
            // foot-span yaw. Turn the hips until the chest is across the board.
            YawHipsIfFacingAlongRun(animator, model, travelForward);
            AlignChestAcrossBoard(animator, model, travelForward);
            AlignHeadToChest(animator, model, travelForward);
            AttachBoardToFeet(animator, model, travelForward);
        }

        private static void YawHipsIfFacingAlongRun(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform hips = Bone(animator, model, HumanBodyBones.Hips, "hips");
            Vector3 chest;
            if (hips == null || !TryGetChestForward(animator, model, out chest)) return;
            if (Mathf.Abs(Vector3.Dot(chest, travelForward)) < 0.55f) return;

            Vector3 desired = DesiredAcrossBoard(chest, travelForward);
            float yaw = Vector3.SignedAngle(chest, desired, Vector3.up);
            if (Mathf.Abs(yaw) > 1f)
            {
                hips.Rotate(0f, yaw, 0f, Space.World);
            }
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
            if (hips == null) return;

            Vector3 span = Vector3.zero;
            if (leftFoot != null && rightFoot != null)
            {
                span = rightFoot.position - leftFoot.position;
                span.y = 0f;
            }

            // Idle_Lounge can stack the sampled foot span. If that read fails, yaw the
            // hips from the chest so the start-line rider still turns sideways.
            if (span.sqrMagnitude < 0.0004f)
            {
                YawHipsFromChest(animator, model, hips, travelForward);
                return;
            }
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

        private static void YawHipsFromChest(Animator animator, Transform model, Transform hips, Vector3 travelForward)
        {
            Vector3 chest;
            if (!TryGetChestForward(animator, model, out chest)) return;

            Vector3 desired = DesiredAcrossBoard(chest, travelForward);
            float yaw = Vector3.SignedAngle(chest, desired, Vector3.up);
            if (Mathf.Abs(yaw) > 1f)
            {
                hips.Rotate(0f, yaw, 0f, Space.World);
            }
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
            Vector3 chest;
            if (!TryGetChestForward(animator, model, out chest)) return;

            Vector3 desiredChest = DesiredAcrossBoard(chest, travelForward);
            Transform spine = Bone(animator, model, HumanBodyBones.Spine, "spine");
            if (spine == null) spine = Bone(animator, model, HumanBodyBones.Chest, "chest");
            if (spine == null) return;

            YawBoneToward(spine, chest, desiredChest, Vector3.up);
        }

        /// <summary>
        /// Ride clips can leave the head turned away from the chest. Measure the
        /// face on its own and yaw Neck, then Head, so the gaze follows the chest.
        /// </summary>
        private static void AlignHeadToChest(Animator animator, Transform model, Vector3 travelForward)
        {
            Vector3 chest;
            if (!TryGetChestForward(animator, model, out chest))
            {
                chest = DesiredAcrossBoard(travelForward, travelForward);
            }

            // The chest must not finish looking back at the chase camera, and the
            // face has to follow that same across-board direction.
            Vector3 aim = chest;
            if (Vector3.Dot(aim, travelForward) < 0.15f)
            {
                aim = DesiredAcrossBoard(aim, travelForward);
            }

            Transform neck = Bone(animator, model, HumanBodyBones.Neck, "neck");
            Transform head = Bone(animator, model, HumanBodyBones.Head, "head");
            YawHeadToward(animator, model, neck, head, aim);

            Vector3 face;
            if (TryGetPosedFaceDirection(animator, model, out face) && Vector3.Dot(face, travelForward) < 0.2f)
            {
                // Idle_Lounge can still leave the lens looking uphill at the camera.
                YawHeadToward(animator, model, neck, head, DesiredAcrossBoard(face, travelForward));
            }
        }

        private static void YawHeadToward(Animator animator, Transform model, Transform neck, Transform head, Vector3 aim)
        {
            Vector3 face;
            if (!TryGetPosedFaceDirection(animator, model, out face)) return;

            if (neck != null)
            {
                YawBoneToward(neck, face, aim, Vector3.up);
                TryGetPosedFaceDirection(animator, model, out face);
            }
            if (head != null)
            {
                YawBoneToward(head, face, aim, Vector3.up);
            }
        }

        private static Vector3 DesiredAcrossBoard(Vector3 currentForward, Vector3 travelForward)
        {
            Vector3 across = Vector3.Cross(Vector3.up, travelForward);
            if (across.sqrMagnitude < 0.0004f) return travelForward;
            across.Normalize();

            Vector3 desiredA = (across + travelForward * 0.45f).normalized;
            Vector3 desiredB = (-across + travelForward * 0.45f).normalized;
            Vector3 desired = Vector3.Dot(currentForward, desiredB) > Vector3.Dot(currentForward, desiredA) ? desiredB : desiredA;
            // Keep the chest and face from finishing toward the chase camera.
            if (Vector3.Dot(desired, travelForward) < 0.15f)
            {
                desired = (desired + travelForward).normalized;
            }
            return desired;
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

        private static void YawBoneToward(Transform bone, Vector3 currentDir, Vector3 desiredDir, Vector3 up)
        {
            if (bone == null) return;
            currentDir = Vector3.ProjectOnPlane(currentDir, up);
            desiredDir = Vector3.ProjectOnPlane(desiredDir, up);
            if (currentDir.sqrMagnitude < 0.0004f || desiredDir.sqrMagnitude < 0.0004f) return;

            float yaw = Vector3.SignedAngle(currentDir.normalized, desiredDir.normalized, up);
            if (Mathf.Abs(yaw) > 0.5f)
            {
                bone.rotation = Quaternion.AngleAxis(yaw, up) * bone.rotation;
            }
        }

        /// <summary>
        /// jett_board is an unskinned mesh on the rider root. Jump_Indy_Grab lifts
        /// the hips and leaves that mesh behind, so pin it under the boots every frame.
        /// </summary>
        private static void AttachBoardToFeet(Animator animator, Transform model, Vector3 travelForward)
        {
            Transform board = FindBoard(model);
            if (board == null) return;

            Transform leftFoot = Bone(animator, model, HumanBodyBones.LeftFoot, "leftfoot");
            Transform rightFoot = Bone(animator, model, HumanBodyBones.RightFoot, "rightfoot");
            if (leftFoot == null || rightFoot == null)
            {
                AlignBoardDownhill(model, travelForward);
                return;
            }

            Vector3 up = model.up.sqrMagnitude > 0.0004f ? model.up.normalized : Vector3.up;
            Vector3 length = rightFoot.position - leftFoot.position;
            length = Vector3.ProjectOnPlane(length, up);
            Vector3 travel = Vector3.ProjectOnPlane(travelForward, up);
            Vector3 chest;
            Vector3 face;
            bool facingAlongRun = travel.sqrMagnitude > 0.0004f && (
                (TryGetChestForward(animator, model, out chest) && Mathf.Abs(Vector3.Dot(chest, travel.normalized)) > 0.55f) ||
                (TryGetPosedFaceDirection(animator, model, out face) && Mathf.Abs(Vector3.Dot(face.normalized, travel.normalized)) > 0.55f));
            // Idle at the start line still faces the chase camera, with the feet
            // across the deck. Aim that board down the hill. Once the rider is
            // sideways, keep the board on the feet, including during a grab.
            if (length.sqrMagnitude < 0.0004f || travel.sqrMagnitude < 0.0004f ||
                (facingAlongRun && length.sqrMagnitude > 0.0004f &&
                 Mathf.Abs(Vector3.Dot(length.normalized, travel.normalized)) < 0.55f))
            {
                length = travel;
            }
            if (length.sqrMagnitude < 0.0004f) return;
            length.Normalize();
            if (travel.sqrMagnitude > 0.0004f && Vector3.Dot(length, travel) < 0f) length = -length;

            if (!OrientBoard(board, length, up))
            {
                AlignBoardDownhill(model, travelForward);
            }

            Bounds localBounds;
            if (!TryBoardLocalBounds(board, out localBounds)) return;

            Vector3 mid = (leftFoot.position + rightFoot.position) * 0.5f;
            float scale = Mathf.Max(0.01f, model.lossyScale.y);
            // Foot bones sit at the ankle. Drop the deck to the sole.
            float soleDrop = 0.08f * scale;
            Vector3 targetCenter = mid - up * (soleDrop + BoardHalfThickness(board, localBounds, up));

            Vector3 currentCenter = board.TransformPoint(localBounds.center);
            board.position += targetCenter - currentCenter;
        }

        private static bool OrientBoard(Transform board, Vector3 length, Vector3 up)
        {
            Mesh mesh = BoardMesh(board);
            if (mesh == null) return false;

            Vector3 size = mesh.bounds.size;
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
            Quaternion localBasis = Quaternion.LookRotation(lengthLocal, thinLocal);
            board.rotation = Quaternion.LookRotation(length, up) * Quaternion.Inverse(localBasis);
            if (Vector3.Dot(board.TransformDirection(thinLocal), up) < 0f)
            {
                board.Rotate(length, 180f, Space.World);
            }
            return true;
        }

        private static float BoardHalfThickness(Transform board, Bounds localBounds, Vector3 up)
        {
            Vector3 extents = localBounds.extents;
            Vector3 center = localBounds.center;
            float minD = float.MaxValue;
            float maxD = float.MinValue;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = board.TransformPoint(center + new Vector3(extents.x * x, extents.y * y, extents.z * z));
                        float d = Vector3.Dot(corner, up);
                        minD = Mathf.Min(minD, d);
                        maxD = Mathf.Max(maxD, d);
                    }
                }
            }
            return Mathf.Max(0.005f, (maxD - minD) * 0.5f);
        }

        private static bool TryBoardLocalBounds(Transform board, out Bounds bounds)
        {
            Mesh mesh = BoardMesh(board);
            if (mesh == null)
            {
                bounds = new Bounds(Vector3.zero, Vector3.zero);
                return false;
            }
            bounds = mesh.bounds;
            return true;
        }

        private static Mesh BoardMesh(Transform board)
        {
            MeshFilter filter = board.GetComponent<MeshFilter>();
            if (filter == null) filter = board.GetComponentInChildren<MeshFilter>(true);
            if (filter != null && filter.sharedMesh != null) return filter.sharedMesh;

            SkinnedMeshRenderer skinned = board.GetComponent<SkinnedMeshRenderer>();
            if (skinned == null) skinned = board.GetComponentInChildren<SkinnedMeshRenderer>(true);
            return skinned != null ? skinned.sharedMesh : null;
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
            if (!controller.IsGrounded)
            {
                return FirstAvailable(JumpIndyGrab, CarveFlow, IdleLounge);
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
