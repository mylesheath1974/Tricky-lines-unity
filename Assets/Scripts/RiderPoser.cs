using System.Collections.Generic;
using UnityEngine;

namespace AlpineShred
{
    /// <summary>
    /// One explicit full-body pose. Positions are metres in the rider frame:
    /// +Z toward the nose, +X toward the toe edge, +Y up, origin on the snow.
    /// </summary>
    [System.Serializable]
    public struct RiderPose
    {
        public Vector3 hips;       // pelvis position
        public Vector3 pelvis;     // x lean forward, y twist toward tail, z lean toward nose
        public Vector3 spine;      // same axes, spread over the three spine bones
        public Vector3 board;      // deck centre
        public Vector3 boardRot;   // x nose up, y yaw right, z toe edge down
        public Vector3 tweak;      // whole rider + board around the hips: x nose up, y yaw, z roll
        public Vector3 handL, handR;     // wrist offset from the shoulder, chest frame
        public Vector3 elbowL, elbowR;   // elbow direction, chest frame
        public Vector3 kneeL, kneeR;     // knee direction, deck frame
        public Vector2 head;       // x turn toward nose, y nod down
        public Vector3 grab;       // grip point, deck frame
        public float grabL, grabR; // 0 free hand, 1 holding the grip point

        public static RiderPose Lerp(RiderPose a, RiderPose b, float t)
        {
            RiderPose p;
            p.hips = Vector3.Lerp(a.hips, b.hips, t);
            p.pelvis = Vector3.Lerp(a.pelvis, b.pelvis, t);
            p.spine = Vector3.Lerp(a.spine, b.spine, t);
            p.board = Vector3.Lerp(a.board, b.board, t);
            p.boardRot = Vector3.Lerp(a.boardRot, b.boardRot, t);
            p.tweak = Vector3.Lerp(a.tweak, b.tweak, t);
            p.handL = Vector3.Lerp(a.handL, b.handL, t);
            p.handR = Vector3.Lerp(a.handR, b.handR, t);
            p.elbowL = Vector3.Lerp(a.elbowL, b.elbowL, t);
            p.elbowR = Vector3.Lerp(a.elbowR, b.elbowR, t);
            p.kneeL = Vector3.Lerp(a.kneeL, b.kneeL, t);
            p.kneeR = Vector3.Lerp(a.kneeR, b.kneeR, t);
            p.head = Vector2.Lerp(a.head, b.head, t);
            bool ga = a.grabL + a.grabR > 0f, gb = b.grabL + b.grabR > 0f;
            p.grab = ga && gb ? Vector3.Lerp(a.grab, b.grab, t) : (gb ? b.grab : a.grab);
            p.grabL = Mathf.Lerp(a.grabL, b.grabL, t);
            p.grabR = Mathf.Lerp(a.grabR, b.grabR, t);
            return p;
        }
    }

    /// <summary>
    /// Sole owner of a rider's bones and board in Play Mode. Every frame the
    /// pose is rebuilt from the bind pose with explicit targets, so no other
    /// pass can accumulate or fight it.
    /// </summary>
    public class RiderPoser
    {
        // Board geometry measured from the jett_board mesh (model units).
        // Deck top sits 0.018 above the base, bindings at +-0.25 along the
        // length, highbacks on mesh +Y so the toe edge is mesh -Y.
        const float DeckTop = 0.018f;
        const float BindAlong = 0.25f;
        const float HalfLen = 0.79f;
        const float HalfWid = 0.125f;
        const float S = 1.036f; // authored rider scale used by the pose table
        public const float EdgeX = HalfWid * S;
        public const float NoseZ = 0.76f * S;

        public const int Ride = 0, Air = 1, Tuck = 2, G0 = 2; // grabs 3..8
        public static RiderPose[] Poses = BuildPoses();

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static RiderPose Base()
        {
            RiderPose p = new RiderPose();
            p.board = V(0f, 0.03f, 0f);
            p.hips = V(-0.05f, 0.84f, 0f);
            p.pelvis = V(8f, -8f, 0f);
            p.spine = V(8f, -8f, 0f);
            p.handL = V(-0.16f, -0.44f, 0.16f);
            p.handR = V(0.14f, -0.40f, 0.26f);
            p.elbowL = V(-0.6f, -0.2f, -0.8f);
            p.elbowR = V(0.6f, -0.2f, -0.8f);
            p.kneeL = V(1f, 0f, 0.45f);
            p.kneeR = V(1f, 0f, -0.35f);
            p.head = new Vector2(62f, 4f);
            return p;
        }

        static RiderPose[] BuildPoses()
        {
            RiderPose[] t = new RiderPose[12];
            t[Ride] = Base();

            RiderPose a = Base();
            a.board = V(0f, 0.12f, 0f);
            a.hips = V(-0.07f, 0.84f, 0f);
            a.pelvis = V(14f, -8f, 0f);
            a.spine = V(10f, -8f, 0f);
            a.handL = V(-0.36f, -0.28f, 0.18f);
            a.handR = V(0.34f, -0.26f, 0.24f);
            t[Air] = a;

            RiderPose k = a;
            k.board = V(0.02f, 0.26f, 0f);
            k.hips = V(-0.10f, 0.84f, 0f);
            k.pelvis = V(22f, -5f, 0f);
            k.spine = V(18f, -5f, 0f);
            k.handL = V(-0.12f, -0.40f, 0.26f);
            k.handR = V(0.12f, -0.40f, 0.26f);
            k.kneeL = V(1f, 0.3f, 0.4f);
            k.kneeR = V(1f, 0.3f, -0.4f);
            t[Tuck] = k;

            RiderPose g = k;
            g.board = V(0.08f, 0.40f, 0f);
            g.hips = V(-0.14f, 0.86f, 0f);
            g.pelvis = V(28f, 0f, 0f);
            g.spine = V(30f, 0f, 0f);
            g.kneeL = V(1f, 0.6f, 0.7f);
            g.kneeR = V(1f, 0.6f, -0.7f);
            g.head = new Vector2(40f, 0f);

            // Indy: back hand, toe edge between the feet. Tail kicked up, front arm high.
            RiderPose p = g;
            p.grabR = 1f; p.grab = V(EdgeX, 0f, -0.07f);
            p.board = V(0.10f, 0.40f, -0.04f);
            p.spine = V(34f, -15f, -14f);
            p.boardRot = V(14f, 0f, -14f);
            p.tweak = V(0f, 50f, 0f);
            p.handL = V(-0.36f, 0.36f, 0.0f);
            p.elbowR = V(0.4f, 0.2f, 0.8f);
            t[G0 + 1] = p;

            // Mute: front hand, toe edge near the front foot. Nose dipped, back arm out.
            p = g;
            p.grabL = 1f; p.grab = V(EdgeX, 0f, 0.11f);
            p.board = V(0.12f, 0.38f, 0.08f);
            p.hips = V(-0.14f, 0.88f, -0.02f);
            p.spine = V(38f, 15f, 20f);
            p.boardRot = V(-28f, 0f, -8f);
            p.tweak = V(0f, 115f, 0f);
            p.handR = V(0.52f, -0.02f, -0.10f);
            p.elbowL = V(-0.4f, 0.2f, 0.8f);
            p.head = new Vector2(20f, 10f);
            t[G0 + 2] = p;

            // Melon: front hand, heel edge between the feet.
            p = g;
            p.grabL = 1f; p.grab = V(-EdgeX, 0f, 0.07f);
            p.board = V(0.08f, 0.40f, 0.12f);
            p.hips = V(-0.14f, 0.90f, -0.04f);
            p.pelvis = V(14f, -10f, 10f);
            p.spine = V(18f, -30f, 32f);
            p.boardRot = V(24f, 0f, 26f);
            p.kneeL = V(1f, 0.7f, 0.1f);
            p.kneeR = V(1f, 0.7f, 0.4f);
            p.tweak = V(0f, -55f, 0f);
            p.handR = V(0.44f, 0.24f, 0.10f);
            p.elbowL = V(-0.9f, 0.1f, -0.3f);
            t[G0 + 3] = p;

            // Method: front hand, heel edge, board pulled up behind, back arched.
            p = g;
            p.grabL = 1f; p.grab = V(-EdgeX, 0f, 0.08f);
            p.hips = V(0.05f, 0.80f, 0f);
            p.board = V(-0.42f, 0.70f, 0.06f);
            p.boardRot = V(10f, 0f, 110f);
            p.pelvis = V(35f, 0f, 0f);
            p.spine = V(-55f, -25f, 18f);
            p.kneeL = V(1f, 0.3f, 0.2f);
            p.kneeR = V(1f, 0.3f, 0.0f);
            p.tweak = V(0f, -15f, 0f);
            p.handR = V(0.40f, 0.05f, 0.35f);
            p.elbowL = V(-0.9f, 0.3f, -0.3f);
            p.head = new Vector2(55f, -12f);
            t[G0 + 4] = p;

            // Stalefish: back hand, heel edge behind the back leg.
            p = g;
            p.grabR = 1f; p.grab = V(-EdgeX, 0f, -0.40f);
            p.board = V(0.0f, 0.44f, 0.02f);
            p.hips = V(-0.14f, 0.88f, -0.06f);
            p.pelvis = V(16f, 12f, -8f);
            p.spine = V(18f, 32f, -30f);
            p.boardRot = V(-24f, 0f, 24f);
            p.kneeL = V(1f, 0.7f, 0.5f);
            p.kneeR = V(1f, 0.7f, 0.2f);
            p.tweak = V(0f, -125f, 0f);
            p.handL = V(-0.46f, 0.22f, 0.10f);
            p.elbowR = V(0.9f, 0.1f, -0.3f);
            p.head = new Vector2(10f, 0f);
            t[G0 + 5] = p;

            // Nose: front hand on the nose.
            p = g;
            p.grabL = 1f; p.grab = V(0f, 0.05f, NoseZ);
            p.board = V(0.04f, 0.42f, -0.24f);
            p.hips = V(-0.10f, 0.88f, 0.06f);
            p.pelvis = V(18f, -25f, 18f);
            p.spine = V(22f, -25f, 38f);
            p.boardRot = V(28f, 0f, 0f);
            p.tweak = V(0f, 80f, 0f);
            p.handR = V(0.50f, 0.12f, 0.0f);
            p.elbowL = V(-0.5f, 0.6f, -0.3f);
            t[G0 + 6] = p;

            // Uber 0: board spin.
            p = a;
            p.handL = V(-0.35f, 0.35f, 0.1f);
            p.handR = V(0.50f, 0.05f, 0.1f);
            t[9] = p;
            // Uber 1: superman.
            p = a;
            p.hips = V(0f, 0.9f, 0f);
            p.pelvis = V(75f, -80f, 0f);
            p.spine = V(-15f, 0f, 0f);
            p.handL = V(-0.05f, 0.54f, 0.05f);
            p.handR = V(0.05f, 0.54f, 0.05f);
            p.head = new Vector2(0f, -50f);
            t[10] = p;
            // Uber 2: handstand spin.
            p = a;
            p.hips = V(0f, 1.0f, 0f);
            p.pelvis = V(0f, 0f, 170f);
            p.spine = V(0f, 0f, 0f);
            p.handL = V(-0.05f, 0.54f, 0f);
            p.handR = V(0.05f, 0.54f, 0f);
            p.head = new Vector2(0f, -20f);
            t[11] = p;
            return t;
        }

        // ------------------------------------------------------------ rig
        public const int Hips = 0, Spine = 1, Chest = 2, Upper = 3, Neck = 4, Head = 5,
            ShL = 6, ArmL = 7, ForeL = 8, HandL = 9, ShR = 10, ArmR = 11, ForeR = 12, HandR = 13,
            ThighL = 14, ShinL = 15, FootL = 16, ToeL = 17, ThighR = 18, ShinR = 19, FootR = 20, ToeR = 21, Count = 22;
        static readonly HumanBodyBones[] Map =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
        };

        static readonly Dictionary<Transform, RiderPoser> All = new Dictionary<Transform, RiderPoser>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Poses = BuildPoses(); }

        public static RiderPoser For(Transform root)
        {
            if (root == null || !Application.isPlaying) return null;
            RiderPoser r;
            if (All.TryGetValue(root, out r) && r != null && r.Model != null) return r;
            r = new RiderPoser();
            if (!r.Init(root)) return null;
            All[root] = r;
            return r;
        }

        public Transform Root, Model, Board;
        public Animator Animator;
        public SkinnedMeshRenderer Skin;
        public readonly Transform[] B = new Transform[Count];
        readonly Quaternion[] _bind = new Quaternion[Count];   // bone rotation in body frame
        readonly Quaternion[] _restLocal = new Quaternion[Count];
        readonly Vector3[] _restPos = new Vector3[Count];
        readonly Vector3[] _bindPos = new Vector3[Count];      // body frame, metres
        readonly Quaternion[] _seg = new Quaternion[Count];    // segment basis -> bone
        readonly float[] _len = new float[Count];
        Quaternion _boardToDeck;   // deck frame -> board transform
        Vector3 _deckInBoard;      // deck origin in board local units
        float _scale, _k;
        Vector3 _soleL, _soleR;    // ankle -> sole centre, body frame
        float _palm = 0.075f;

        SnowboardController _player;
        PackRivalAI _rival;
        Rigidbody _rb;

        public Vector3 DeckPos { get; private set; }
        public Quaternion DeckRot { get; private set; }
        public Vector3 GripPoint { get; private set; }
        public bool GripLeft { get; private set; }
        public float Scale { get { return _k; } }

        bool Init(Transform root)
        {
            Root = root;
            _player = root.GetComponent<SnowboardController>();
            _rival = root.GetComponent<PackRivalAI>();
            _rb = root.GetComponent<Rigidbody>();
            foreach (Animator an in root.GetComponentsInChildren<Animator>(true))
                if (an.isHuman) { Animator = an; break; }
            if (Animator == null) return false;
            Model = Animator.transform;
            foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null) continue;
                s.updateWhenOffscreen = true;
                if (Skin == null || s.sharedMesh.vertexCount > Skin.sharedMesh.vertexCount) Skin = s;
            }
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.name.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) >= 0) { Board = mf.transform; break; }
            if (Skin == null || Board == null) return false;

            Transform[] bones = Skin.bones;
            Matrix4x4[] bp = Skin.sharedMesh.bindposes;
            if (bp.Length != bones.Length) return false;
            Matrix4x4[] m = new Matrix4x4[Count];
            for (int i = 0; i < Count; i++)
            {
                B[i] = Animator.GetBoneTransform(Map[i]);
                if (B[i] == null) return false;
                int j = System.Array.IndexOf(bones, B[i]);
                if (j < 0) return false;
                m[i] = bp[j].inverse;
            }
            _scale = B[Hips].lossyScale.x;
            _k = _scale / S;

            // Body frame inside mesh space, from the bind skeleton itself.
            Vector3 right = ((Vector3)m[ThighR].GetColumn(3) - (Vector3)m[ThighL].GetColumn(3)).normalized;
            Vector3 up = ((Vector3)m[Neck].GetColumn(3) - (Vector3)m[Hips].GetColumn(3)).normalized;
            up = Snap(Vector3.ProjectOnPlane(up, right));
            right = Snap(right);
            Quaternion toBody = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(right, up), up));
            for (int i = 0; i < Count; i++)
            {
                _bind[i] = toBody * m[i].rotation;
                _bindPos[i] = toBody * (Vector3)m[i].GetColumn(3) * _scale;
            }
            for (int i = 1; i < Count; i++)
            {
                int par = System.Array.IndexOf(B, B[i].parent);
                if (par < 0) return false;
                _restLocal[i] = Quaternion.Inverse(_bind[par]) * _bind[i];
                _restPos[i] = Quaternion.Inverse(_bind[par]) * (_bindPos[i] - _bindPos[par]) / _scale;
            }

            Seg(ThighL, ShinL, Vector3.forward); Seg(ShinL, FootL, Vector3.forward);
            Seg(ThighR, ShinR, Vector3.forward); Seg(ShinR, FootR, Vector3.forward);
            Seg(ArmL, ForeL, Vector3.back); Seg(ForeL, HandL, Vector3.back);
            Seg(ArmR, ForeR, Vector3.back); Seg(ForeR, HandR, Vector3.back);

            // Hand basis: fingers along the bind hand, "up" is the back of the hand.
            _seg[HandL] = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-0.42f, -0.9f, 0.05f), new Vector3(-0.9f, 0.42f, 0f))) * _bind[HandL];
            _seg[HandR] = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0.42f, -0.9f, 0.05f), new Vector3(0.9f, 0.42f, 0f))) * _bind[HandR];

            // Board: mesh +X length, +Z up, -Y toe edge. Deck +X = toe, +Y = up, +Z = nose.
            // Cross(up=+Z, toe=-Y) ... deck forward = Cross(right, up).
            Vector3 bUp = Vector3.forward, bToe = Vector3.down;
            Quaternion deckInMesh = Quaternion.LookRotation(Vector3.Cross(bToe, bUp), bUp);
            _boardToDeck = Quaternion.Inverse(deckInMesh);
            _deckInBoard = new Vector3(0f, 0f, DeckTop);

            Animator.enabled = false;
            ResetLocals();
            CalibrateMesh(toBody);
            return true;
        }

        static Vector3 Snap(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(v.x), 0, 0);
            if (a.y >= a.z) return new Vector3(0, Mathf.Sign(v.y), 0);
            return new Vector3(0, 0, Mathf.Sign(v.z));
        }

        void Seg(int a, int b, Vector3 hint)
        {
            Vector3 d = _bindPos[b] - _bindPos[a];
            _len[a] = d.magnitude;
            _seg[a] = Quaternion.Inverse(Quaternion.LookRotation(d, hint)) * _bind[a];
        }

        public void ResetLocals()
        {
            for (int i = 1; i < Count; i++) { B[i].localPosition = _restPos[i]; B[i].localRotation = _restLocal[i]; }
        }

        /// <summary>Sets a bone so its bind-pose body frame matches <paramref name="frame"/>.</summary>
        public void SetFrame(int i, Quaternion frame) { B[i].rotation = frame * _bind[i]; }
        public Quaternion GetFrame(int i) { return B[i].rotation * Quaternion.Inverse(_bind[i]); }

        public void PlaceDeck(Vector3 pos, Quaternion rot)
        {
            DeckPos = pos; DeckRot = rot;
            Quaternion br = rot * _boardToDeck;
            Board.SetPositionAndRotation(pos - br * (_deckInBoard * Board.lossyScale.x), br);
        }
        public void ReadDeck()
        {
            DeckRot = Board.rotation * Quaternion.Inverse(_boardToDeck);
            DeckPos = Board.TransformPoint(_deckInBoard);
        }
        public Vector3 DeckToWorld(Vector3 d) { return DeckPos + DeckRot * (d * _k); }
        public Vector3 WorldToDeck(Vector3 w) { return Quaternion.Inverse(DeckRot) * (w - DeckPos) / _k; }

        // ------------------------------------------------------------ visible mesh samples
        // Real vertices of the body mesh, skinned on demand with their own weights.
        class Samples
        {
            public Vector3[] v;
            public BoneWeight[] w;
            public int[] soleL, soleR, handL, handR, body;
            public Vector3 offL, offR;
        }
        static readonly Dictionary<Mesh, Samples> SampleCache = new Dictionary<Mesh, Samples>();
        Samples _smp;
        Transform[] _skinBones;
        Matrix4x4[] _skinBind, _skinNow;

        Vector3 W(int i)
        {
            BoneWeight w = _smp.w[i];
            Vector3 v = _smp.v[i];
            Vector3 r = _skinNow[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0;
            if (w.weight1 > 0f) r += _skinNow[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1;
            if (w.weight2 > 0f) r += _skinNow[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2;
            if (w.weight3 > 0f) r += _skinNow[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
            return r;
        }
        void Bake()
        {
            for (int i = 0; i < _skinBones.Length; i++) _skinNow[i] = _skinBones[i].localToWorldMatrix * _skinBind[i];
        }
        Vector3 Centroid(int[] l)
        {
            Vector3 c = Vector3.zero;
            for (int i = 0; i < l.Length; i++) c += W(l[i]);
            return l.Length > 0 ? c / l.Length : c;
        }

        void CalibrateMesh(Quaternion toBody)
        {
            Mesh mesh = Skin.sharedMesh;
            _skinBones = Skin.bones;
            _skinBind = mesh.bindposes;
            _skinNow = new Matrix4x4[_skinBones.Length];
            _soleL = new Vector3(-0.015f, -0.13f, 0.045f) * _scale;
            _soleR = new Vector3(0.015f, -0.13f, 0.045f) * _scale;
            if (!mesh.isReadable) { Debug.LogWarning("RiderPoser: body mesh is not readable; reimport jett_rigged_v2.fbx."); return; }
            if (!SampleCache.TryGetValue(mesh, out _smp))
            {
                Samples s = new Samples();
                s.v = mesh.vertices; s.w = mesh.boneWeights;
                int[] rig = new int[_skinBones.Length];
                for (int i = 0; i < rig.Length; i++) rig[i] = System.Array.IndexOf(B, _skinBones[i]);
                Vector3[] p = new Vector3[s.v.Length];
                float floor = float.MaxValue;
                for (int i = 0; i < p.Length; i++) { p[i] = toBody * s.v[i] * _scale; floor = Mathf.Min(floor, p[i].y); }
                List<int> sl = new List<int>(), sr = new List<int>(), hl = new List<int>(), hr = new List<int>(), bd = new List<int>();
                int nl = 0, nr = 0, nb = 0;
                for (int i = 0; i < p.Length; i++)
                {
                    int b = rig[s.w[i].boneIndex0];
                    bool low = p[i].y < floor + 0.02f * _scale;
                    if (low && (b == FootL || b == ToeL)) { sl.Add(i); s.offL += p[i]; }
                    if (low && (b == FootR || b == ToeR)) { sr.Add(i); s.offR += p[i]; }
                    if (b == HandL && (nl++ % 8) == 0) hl.Add(i);
                    if (b == HandR && (nr++ % 8) == 0) hr.Add(i);
                    bool torsoOrThigh = b <= Upper || b == ShL || b == ShR || b == ThighL || b == ThighR || b == ArmL || b == ArmR;
                    if (torsoOrThigh && (nb++ % 12) == 0) bd.Add(i);
                }
                s.soleL = sl.ToArray(); s.soleR = sr.ToArray(); s.handL = hl.ToArray(); s.handR = hr.ToArray(); s.body = bd.ToArray();
                s.offL = s.offL / Mathf.Max(1, sl.Count) - _bindPos[FootL];
                s.offR = s.offR / Mathf.Max(1, sr.Count) - _bindPos[FootR];
                // Seat the lowest sole vertices on the deck rather than the band centre.
                s.offL.y = floor - _bindPos[FootL].y + 0.006f;
                s.offR.y = floor - _bindPos[FootR].y + 0.006f;
                SampleCache[mesh] = _smp = s;
            }
            _soleL = _smp.offL; _soleR = _smp.offR;
        }

        public struct Measure
        {
            public float hand, soleL, soleR, gapL, gapR, hip, knee, spacing, footAngle;
            public bool through, crossed;
        }

        /// <summary>Measures the baked, visible body mesh against the deck.</summary>
        public Measure MeasureMesh()
        {
            Measure r = new Measure();
            ReadDeck();
            if (_smp == null) { r.hand = r.soleL = r.soleR = r.gapL = r.gapR = 9f; r.through = true; return r; }
            Bake();
            Vector3 sl = WorldToDeck(Centroid(_smp.soleL)), sr = WorldToDeck(Centroid(_smp.soleR));
            r.soleL = (sl - BindPoint(true)).magnitude * _k;
            r.soleR = (sr - BindPoint(false)).magnitude * _k;
            r.gapL = Mathf.Abs(sl.y) * _k;
            r.gapR = Mathf.Abs(sr.y) * _k;
            int[] hv = GripLeft ? _smp.handL : _smp.handR;
            float best = float.MaxValue;
            for (int i = 0; i < hv.Length; i++) best = Mathf.Min(best, (W(hv[i]) - GripPoint).sqrMagnitude);
            r.hand = Mathf.Sqrt(best);
            r.hip = WorldToDeck(B[Hips].position).y * _k;
            Vector3 kl = WorldToDeck(B[ShinL].position), kr = WorldToDeck(B[ShinR].position);
            r.knee = Mathf.Min(kl.y, kr.y) * _k;
            r.spacing = Vector3.Distance(B[FootL].position, B[FootR].position);
            Vector3 up = DeckRot * Vector3.up;
            r.footAngle = Mathf.Max(Vector3.Angle(GetFrame(FootL) * Vector3.up, up), Vector3.Angle(GetFrame(FootR) * Vector3.up, up));
            r.crossed = sl.z < sr.z || kl.z < kr.z;
            int inside = 0;
            for (int i = 0; i < _smp.body.Length; i++)
            {
                Vector3 d = WorldToDeck(W(_smp.body[i]));
                if (Mathf.Abs(d.z) < 0.72f && Mathf.Abs(d.x) < 0.10f && d.y < -0.01f && d.y > -0.25f) inside++;
            }
            r.through = inside > 3 || r.hip < 0.12f || r.knee < 0.02f;
            return r;
        }

        // ------------------------------------------------------------ solving
        static Vector3 BindPoint(bool left) { return new Vector3(0.0f, 0.004f, (left ? 1f : -1f) * BindAlong * S); }
        static Quaternion FootYaw(bool left) { return Quaternion.Euler(0f, left ? 90f - 12f : 90f + 4f, 0f); }

        public void LockFoot(bool left) { SetFrame(left ? FootL : FootR, DeckRot * FootYaw(left)); }
        public float FootError()
        {
            return Mathf.Max(Vector3.Distance(B[FootL].position, AnkleTarget(true, DeckPos, DeckRot)),
                             Vector3.Distance(B[FootR].position, AnkleTarget(false, DeckPos, DeckRot)));
        }
        public float JointError()
        {
            float e = 0f;
            for (int i = 1; i < Count; i++) e = Mathf.Max(e, (B[i].localPosition - _restPos[i]).magnitude * _scale);
            return e;
        }
        public Vector3 RestOffset(int i) { return _bindPos[i] - _bindPos[Hips]; }
        public Vector3 AnkleTarget(bool left, Vector3 dp, Quaternion dr)
        {
            Quaternion fr = dr * FootYaw(left);
            return dp + dr * (BindPoint(left) * _k) - fr * (left ? _soleL : _soleR);
        }

        /// <summary>Two-bone IK with a fixed bend plane, so twist never flips.</summary>
        public void Limb(int a, int b, Vector3 target, Vector3 pole)
        {
            Vector3 s = B[a].position;
            float l1 = _len[a], l2 = _len[b];
            Vector3 d = target - s;
            float dist = Mathf.Clamp(d.magnitude, 0.08f, (l1 + l2) * 0.995f);
            Vector3 dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-5f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            bend.Normalize();
            float x = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 mid = s + dir * x + bend * h;
            Vector3 end = s + dir * dist;
            Vector3 n = Vector3.Cross(dir, bend);
            Vector3 d1 = (mid - s).normalized, d2 = (end - mid).normalized;
            B[a].rotation = Quaternion.LookRotation(d1, Vector3.Cross(n, d1)) * _seg[a];
            B[b].rotation = Quaternion.LookRotation(d2, Vector3.Cross(n, d2)) * _seg[b];
        }

        public float ArmReach { get { return _len[ArmL] + _len[ForeL]; } }
        public float LegReach { get { return _len[ThighL] + _len[ShinL]; } }

        static Quaternion BoardQ(Vector3 e) { return Quaternion.Euler(0f, e.y, 0f) * Quaternion.Euler(-e.x, 0f, 0f) * Quaternion.Euler(0f, 0f, -e.z); }

        /// <summary>
        /// Applies a pose in the given rider frame. carveYaw/carveBank turn only
        /// the deck and feet; the torso stays with the frame.
        /// </summary>
        public void Apply(RiderPose p, Vector3 origin, Quaternion frame, float carveYaw, float carveBank, bool freeLegs, float lookYaw)
        {
            ResetLocals();
            Quaternion tw = BoardQ(p.tweak);
            Vector3 pivot = p.hips;
            Quaternion fr = frame * tw;
            Vector3 hipW = origin + frame * (p.hips * _k);
            Vector3 dp = hipW + fr * ((p.board - pivot) * _k);
            Quaternion dr = fr * Quaternion.Euler(0f, carveYaw, 0f) * BoardQ(p.boardRot) * Quaternion.Euler(0f, 0f, carveBank);

            Quaternion pel = fr * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(p.pelvis);
            B[Hips].SetPositionAndRotation(hipW, pel * _bind[Hips]);
            Quaternion q = pel;
            Quaternion part = Quaternion.Euler(p.spine / 3f);
            for (int i = Spine; i <= Upper; i++) { q = q * part; SetFrame(i, q); }
            Quaternion chest = q;

            // Head: turn about the frame's up axis, measured from the neutral chest facing.
            Quaternion look = fr * Quaternion.Euler(0f, 90f - p.head.x + lookYaw, 0f);
            Vector3 chestUp = chest * Vector3.up;
            Quaternion tilt = Quaternion.FromToRotation(fr * Vector3.up, Vector3.Slerp(fr * Vector3.up, chestUp, freeLegs ? 1f : 0.35f));
            Quaternion headQ = tilt * look * Quaternion.Euler(p.head.y, 0f, 0f);
            SetFrame(Neck, Quaternion.Slerp(chest, headQ, 0.45f));
            SetFrame(Head, headQ);

            float grip = Mathf.Max(p.grabL, p.grabR);
            bool gl = p.grabL >= p.grabR;
            float reach = (ArmReach + _palm) * 0.95f;
            if (grip > 0f && !freeLegs)
            {
                // Pull the deck toward the gripping shoulder until it is in reach.
                Vector3 sh = B[gl ? ArmL : ArmR].position;
                Vector3 g = dp + dr * (p.grab * _k);
                Vector3 d = g - sh;
                if (d.magnitude > reach) dp -= d.normalized * ((d.magnitude - reach) * grip);
            }
            if (!freeLegs)
            {
                // Keep both ankles within leg reach by easing the pelvis toward the deck.
                for (int it = 0; it < 3; it++)
                    for (int s = 0; s < 2; s++)
                    {
                        Vector3 d = AnkleTarget(s == 0, dp, dr) - B[s == 0 ? ThighL : ThighR].position;
                        float max = LegReach * 0.97f;
                        if (d.magnitude > max) B[Hips].position += d.normalized * (d.magnitude - max);
                    }
            }
            PlaceDeck(dp, dr);
            GripLeft = gl;
            GripPoint = DeckToWorld(p.grab);

            if (freeLegs)
            {
                for (int s = 0; s < 2; s++)
                {
                    int t = s == 0 ? ThighL : ThighR;
                    Vector3 tgt = B[t].position + pel * new Vector3(s == 0 ? -0.12f : 0.12f, -LegReach * 0.97f, 0.02f);
                    Limb(t, t + 1, tgt, pel * Vector3.forward);
                }
            }
            else
            {
                // Knees follow the deck, softened toward the pelvis so a carve does not wrench them.
                Vector3 pf = pel * Vector3.forward;
                for (int s = 0; s < 2; s++)
                {
                    bool left = s == 0;
                    int t = left ? ThighL : ThighR;
                    Vector3 pole = dr * (left ? p.kneeL : p.kneeR).normalized;
                    if (Mathf.Abs(carveYaw) > 0.01f) pole = Vector3.Slerp(pole, (pf + fr * new Vector3(0, 0, left ? 0.4f : -0.3f)).normalized, 0.4f);
                    Limb(t, t + 1, AnkleTarget(left, dp, dr), pole);
                    SetFrame(t + 2, dr * FootYaw(left));
                }
            }

            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                int a = left ? ArmL : ArmR;
                Vector3 sh = B[a].position;
                Vector3 tgt = sh + chest * ((left ? p.handL : p.handR) * _k);
                float w = left ? p.grabL : p.grabR;
                Vector3 pole = chest * (left ? p.elbowL : p.elbowR);
                if (w > 0f)
                {
                    // Fingers hook over the edge, back of the hand facing out.
                    Vector3 outward = dr * (Mathf.Abs(p.grab.z) > 0.6f ? new Vector3(0, 0, Mathf.Sign(p.grab.z)) : new Vector3(Mathf.Sign(p.grab.x), 0, 0));
                    Vector3 dUp = dr * Vector3.up;
                    Vector3 fingers = (outward * 0.45f - dUp + (GripPoint - sh).normalized * 0.6f).normalized;
                    Vector3 hold = GripPoint + outward * 0.02f - fingers * _palm;
                    Limb(a, a + 1, Vector3.Lerp(tgt, hold, w), pole);
                    Quaternion hq = Quaternion.LookRotation(fingers, outward + dUp * 0.5f) * _seg[a + 2];
                    B[a + 2].rotation = Quaternion.Slerp(B[a + 2].rotation, hq, w);
                }
                else Limb(a, a + 1, tgt, pole);
            }
        }

        // ------------------------------------------------------------ per-frame driving
        float _air, _tuck, _uber, _carveYaw, _carveBank, _switch = 1f, _shove;
        int _kind, _uberIdx;
        RiderPose _from, _cur;
        int _lastFrame = -1;
        public bool HasPose;

        public void OnShove() { _shove = 1f; }

        public void Tick()
        {
            if (_lastFrame == Time.frameCount) return;
            _lastFrame = Time.frameCount;
            if (Animator.enabled) Animator.enabled = false;
            float dt = Time.deltaTime;
            bool snap = !HasPose;

            Vector3 fwd = Root.forward; fwd.y = 0f;
            Quaternion frame = Quaternion.LookRotation(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, Vector3.up);
            Vector3 origin = Root.position;

            bool air; float yaw = 0f, bank = 0f, tuck = 0f, charge = 0f;
            if (_player != null)
            {
                air = _player.IsAirborne;
                yaw = _player.CarveYawDegrees;
                bank = _player.CarveBankDegrees;
                if (_player.IsFlipping) tuck = Mathf.Sin(_player.FlipProgress01 * Mathf.PI);
                else if (_player.IsSpinning) tuck = 0.35f;
                charge = _player.JumpChargeNormalized;
                _carveYaw = yaw; _carveBank = bank;
            }
            else
            {
                Vector3 v = _rb != null ? RiderPhysics.GetVelocity(_rb) : Vector3.zero;
                air = Mathf.Abs(v.y) > 3.2f || origin.y > 1.5f;
                float st = air ? 0f : Mathf.Clamp(v.x / 12f, -1f, 1f);
                _carveYaw = Mathf.Lerp(_carveYaw, st * 20f, 1f - Mathf.Exp(-6f * dt));
                _carveBank = Mathf.Lerp(_carveBank, -st * 14f, 1f - Mathf.Exp(-6f * dt));
            }
            _air = snap ? (air ? 1f : 0f) : Mathf.MoveTowards(_air, air ? 1f : 0f, dt * 6f);
            _tuck = snap ? tuck : Mathf.MoveTowards(_tuck, tuck, dt * 5f);

            RiderPose p = RiderPose.Lerp(Poses[Ride], Poses[Air], _air);
            if (_tuck > 0f) p = RiderPose.Lerp(p, Poses[Tuck], _tuck);
            float c = Mathf.Abs(_carveYaw) / 34f;
            p.hips.y -= 0.05f * c + 0.16f * charge;
            p.board.y += Mathf.Abs(Mathf.Sin(_carveBank * Mathf.Deg2Rad)) * 0.11f;
            if (_shove > 0f)
            {
                _shove = Mathf.MoveTowards(_shove, 0f, dt * 2f);
                float s = Mathf.Sin(_shove * Mathf.PI);
                p.handR = Vector3.Lerp(p.handR, new Vector3(0.2f, -0.05f, 0.52f), s);
                p.spine.x += 15f * s;
            }

            bool freeLegs = false;
            float extraYaw = 0f;
            if (_player != null)
            {
                int kind = _player.GrabKind;
                float g = _player.GrabPoseBlend;
                if (kind >= 1 && kind <= 6)
                {
                    if (kind != _kind) { _from = _cur; _switch = (_kind != 0 && g > 0.3f) ? 0f : 1f; _kind = kind; }
                }
                else if (g <= 0.001f) _kind = 0;
                if (_kind != 0 && g > 0f)
                {
                    _switch = Mathf.MoveTowards(_switch, 1f, dt / 0.12f);
                    _cur = _switch < 1f ? RiderPose.Lerp(_from, Poses[G0 + _kind], Mathf.SmoothStep(0, 1, _switch)) : Poses[G0 + _kind];
                    p = RiderPose.Lerp(p, _cur, Mathf.SmoothStep(0f, 1f, g));
                }

                int u = _player.ActiveUberPose;
                if (u >= 0) _uberIdx = Mathf.Clamp(u, 0, 2);
                _uber = Mathf.MoveTowards(_uber, u >= 0 ? 1f : 0f, dt * 4f);
                if (_uber > 0f)
                {
                    p = RiderPose.Lerp(p, Poses[9 + _uberIdx], Mathf.SmoothStep(0, 1, _uber));
                    freeLegs = _uberIdx > 0 && _uber > 0.5f;
                    float ut = _player.UberPoseT;
                    if (_uberIdx != 1) extraYaw = 720f * ut;
                }

                if (air)
                {
                    // Spin about up, then flip about the travel lateral axis, both through the hips.
                    Vector3 piv = origin + frame * (p.hips * _k);
                    // Positive flip input (W) tips the head forward into a front flip.
                    Quaternion rot = Quaternion.AngleAxis(_player.AirPitchAccum - _player.AirNosePitchDegrees, frame * Vector3.right)
                        * Quaternion.AngleAxis(_player.AirYawAccum + extraYaw, Vector3.up);
                    origin = piv + rot * (origin - piv);
                    frame = rot * frame;
                }
            }

            Model.SetPositionAndRotation(origin, frame);
            // Head looks along the direction of travel.
            Apply(p, origin, frame, _carveYaw, _carveBank, freeLegs, _carveYaw * 0.8f);
            if (freeLegs)
            {
                float ut = _player.UberPoseT;
                PlaceDeck(B[Hips].position + frame * new Vector3(0f, _uberIdx == 2 ? -0.95f : -0.45f, 0.1f), frame * Quaternion.Euler(0f, 360f * ut, 0f));
            }
            HasPose = true;
        }

        /// <summary>Clears smoothed state so the next Tick is the plain ride stance.</summary>
        public void ResetState()
        {
            _air = _tuck = _uber = _carveYaw = _carveBank = _shove = 0f;
            _kind = 0; _switch = 1f; HasPose = false; _lastFrame = -1;
        }
        public RiderPose RidePose { get { return Poses[Ride]; } }

        public float CarveYaw { get { return _carveYaw; } }
        public bool Switching { get { return _switch < 1f; } }
    }
}
