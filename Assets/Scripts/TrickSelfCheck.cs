using System.IO;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Play Mode stance assertion. Every 0.5s, Logs/trickdemo.txt records the
    /// angle between the board long axis and the hips right axis, and the angle
    /// between hips forward and the board long axis.
    /// </summary>
    public static class TrickSelfCheck
    {
        private static float _flipMaxPitch;
        private static bool _flipOpen;
        private static float _nextStanceLog;
        private static Quaternion _flipStartRotation;
        private static bool _haveFlipStart;

        public static void BeginFlip(SnowboardController player)
        {
            _flipOpen = true;
            _flipMaxPitch = 0f;
            _haveFlipStart = false;
            if (player == null) return;
            Transform root = VisibleRoot(player);
            if (root == null) return;
            _flipStartRotation = root.rotation;
            _haveFlipStart = true;
        }

        public static void SampleFlip(SnowboardController player)
        {
            if (!_flipOpen || player == null) return;
            float pitch = Mathf.Abs(player.AirPitchAccum);
            if (pitch > _flipMaxPitch) _flipMaxPitch = pitch;
        }

        public static void EndFlip(SnowboardController player)
        {
            if (!_flipOpen) return;
            _flipOpen = false;
            SampleFlip(player);
            float rootPitch = _flipMaxPitch;
            if (_haveFlipStart && player != null)
            {
                Transform root = VisibleRoot(player);
                if (root != null)
                {
                    rootPitch = Mathf.Max(rootPitch, Quaternion.Angle(_flipStartRotation, root.rotation));
                }
            }

            bool pass = rootPitch >= 300f || _flipMaxPitch >= 300f;
            Append((pass ? "PASS" : "FAIL")
                + " flip maxPitch=" + _flipMaxPitch.ToString("0.0")
                + " rootPitch=" + rootPitch.ToString("0.0"));
        }

        public static void Sample(SnowboardController player, Animator animator)
        {
            if (player != null && animator != null && _flipOpen) SampleVisiblePitch(player);
        }

        public static void SampleAll()
        {
            if (Time.unscaledTime < _nextStanceLog) return;
            _nextStanceLog = Time.unscaledTime + 0.5f;

            SnowboardController player = Object.FindObjectOfType<SnowboardController>();
            if (player != null)
            {
                Animator animator = player.GetComponentInChildren<Animator>();
                SampleRider("Jett", animator, player.transform);
            }

            for (int i = 0; i < PackRivalAI.ActiveRivals.Count; i++)
            {
                PackRivalAI rival = PackRivalAI.ActiveRivals[i];
                if (rival == null) continue;
                Animator posed = rival.GetComponentInChildren<Animator>();
                SampleRider(rival.rivalName, posed, rival.transform);
            }
        }

        public static void SampleRider(string who, Animator animator, Transform riderRoot)
        {
            if (animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            Transform board = FindBoardTransform(riderRoot);
            Vector3 boardForward = BoardForward(riderRoot, animator);
            Vector3 hipsRight = hips.right;
            Vector3 hipsForward = hips.forward;
            if (board != null)
            {
                // Project onto the board deck so a flip or spin does not change
                // the stance angles. The board and rider rotate together.
                Vector3 deck = board.up;
                boardForward = Vector3.ProjectOnPlane(boardForward, deck);
                hipsRight = Vector3.ProjectOnPlane(hipsRight, deck);
                hipsForward = Vector3.ProjectOnPlane(hipsForward, deck);
            }
            else
            {
                boardForward.y = 0f;
                hipsRight.y = 0f;
                hipsForward.y = 0f;
            }

            if (boardForward.sqrMagnitude < 0.0004f || hipsRight.sqrMagnitude < 0.0004f || hipsForward.sqrMagnitude < 0.0004f)
            {
                return;
            }

            boardForward.Normalize();
            hipsRight.Normalize();
            hipsForward.Normalize();

            float rightVsBoard = Mathf.Abs(Vector3.Angle(hipsRight, boardForward));
            if (rightVsBoard > 90f) rightVsBoard = 180f - rightVsBoard;
            float forwardVsBoard = Mathf.Abs(Vector3.Angle(hipsForward, boardForward));
            if (forwardVsBoard > 90f) forwardVsBoard = 180f - forwardVsBoard;

            bool rightOk = rightVsBoard <= 25f;
            bool forwardOk = forwardVsBoard >= 70f && forwardVsBoard <= 110f;
            string line = (rightOk && forwardOk ? "PASS" : "WARNING")
                + " stance " + who
                + " hipsRightVsBoard=" + rightVsBoard.ToString("0.0")
                + " hipsForwardVsBoard=" + forwardVsBoard.ToString("0.0");
            Append(line);
        }

        private static Transform FindBoardTransform(Transform riderRoot)
        {
            if (riderRoot == null) return null;
            Renderer[] renderers = riderRoot.GetComponentsInChildren<Renderer>(true);
            Transform board = null;
            float best = -1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                string n = renderers[i].name ?? "";
                if (n.IndexOf("board", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("snowboard", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                Vector3 size = renderers[i].bounds.size;
                float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                if (longest > best)
                {
                    best = longest;
                    board = renderers[i].transform;
                }
            }
            return board;
        }

        private static Vector3 BoardForward(Transform riderRoot, Animator animator)
        {
            Transform board = FindBoardTransform(riderRoot);
            if (board != null)
            {
                Renderer renderer = board.GetComponent<Renderer>();
                Vector3 size = renderer != null ? renderer.bounds.size : Vector3.one;
                Vector3 axis = board.forward;
                if (size.x >= size.y && size.x >= size.z) axis = board.right;
                else if (size.z >= size.x && size.z >= size.y) axis = board.forward;
                axis.y = 0f;
                if (axis.sqrMagnitude > 0.0004f) return axis;
            }
            if (riderRoot != null) return riderRoot.forward;
            return animator != null ? animator.transform.forward : Vector3.forward;
        }

        private static void SampleVisiblePitch(SnowboardController player)
        {
            if (!_haveFlipStart || player == null) return;
            Transform root = VisibleRoot(player);
            if (root == null) return;
            float angle = Quaternion.Angle(_flipStartRotation, root.rotation);
            if (angle > _flipMaxPitch) _flipMaxPitch = angle;
        }

        private static Transform VisibleRoot(SnowboardController player)
        {
            if (player.riderVisualRoot != null) return player.riderVisualRoot;
            return player.transform;
        }

        public static void Append(string line)
        {
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "trickdemo.txt"), line + "\n");
            }
            catch (System.Exception)
            {
            }
        }
    }
}
