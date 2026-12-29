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
                SampleRider("Jett", animator, player.transform, player);
            }

            for (int i = 0; i < PackRivalAI.ActiveRivals.Count; i++)
            {
                PackRivalAI rival = PackRivalAI.ActiveRivals[i];
                if (rival == null) continue;
                Animator posed = rival.GetComponentInChildren<Animator>();
                SampleRider(rival.rivalName, posed, rival.transform, null);
            }
        }

        public static void SampleRider(string who, Animator animator, Transform riderRoot)
        {
            SampleRider(who, animator, riderRoot, null);
        }

        public static void SampleRider(string who, Animator animator, Transform riderRoot, SnowboardController player)
        {
            if (animator == null || !animator.isHuman) return;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return;

            string phase;
            string trick;
            DescribePhase(player, out phase, out trick);

            RiderPoser poser = RiderPoser.For(riderRoot);
            if (poser != null)
            {
                RiderRagdoll rag = riderRoot.GetComponent<RiderRagdoll>();
                if (rag != null && rag.PoseLocked) { phase = "wipeout"; trick = "wipeout"; }
                poser.ReadDeck();
                Vector3 nose = poser.DeckRot * Vector3.forward;
                Vector3 up = poser.DeckRot * Vector3.up;
                Vector3 chest = Vector3.Cross(poser.B[RiderPoser.ThighR].position - poser.B[RiderPoser.ThighL].position, poser.GetFrame(RiderPoser.Hips) * Vector3.up);
                float chestVsNose = Vector3.SignedAngle(nose, chest, up);
                // Carving turns only the deck, so judge the hips against the unturned heading.
                if (player == null && phase != "wipeout" && Mathf.Abs(poser.CarveYaw) > 4f) phase = "carve";
                chestVsNose = Mathf.DeltaAngle(0f, chestVsNose + poser.CarveYaw);
                bool ok = Mathf.Abs(chestVsNose - 90f) <= 20f;
                bool free = phase == "grab" || phase == "uber" || phase == "wipeout";
                Append((free ? "INFO" : (ok ? "PASS" : "WARNING")) + " stance " + who + " phase=" + phase + " trick=" + trick
                    + " chestVsNose=" + chestVsNose.ToString("0.0"));
                return;
            }

            Transform board = FindBoardTransform(riderRoot);
            Vector3 boardNose = BoardNoseAxis(riderRoot, animator, board);
            Vector3 boardUp = board != null ? board.up : Vector3.up;
            // Carve turns the board and feet. The hips stay with travel, so
            // measure that pose against the hill, not the turned deck.
            if (phase == "carve" && player != null)
            {
                boardNose = player.CarveTravelDirection;
                boardUp = Vector3.up;
            }
            if (boardNose.sqrMagnitude < 0.0004f || hips.right.sqrMagnitude < 0.0004f || hips.forward.sqrMagnitude < 0.0004f)
            {
                return;
            }

            boardNose.Normalize();
            if (boardUp.sqrMagnitude < 0.0004f) boardUp = Vector3.up;
            boardUp.Normalize();

            // Signed full 3D angles against the board nose. A sideways stance
            // keeps hips.right near 0 and hips.forward near +/-90.
            float rightVsBoard = Vector3.SignedAngle(boardNose, hips.right, boardUp);
            float forwardVsBoard = Vector3.SignedAngle(boardNose, hips.forward, boardUp);

            float rightLimit = phase == "spin" ? 15f : 25f;
            bool rightOk = Mathf.Abs(rightVsBoard) <= rightLimit;
            bool forwardOk = Mathf.Abs(Mathf.Abs(forwardVsBoard) - 90f) <= 20f;
            bool deliberate = phase == "grab" || phase == "uber" || phase == "wipeout";
            string verdict = deliberate ? "INFO" : (rightOk && forwardOk ? "PASS" : "WARNING");
            string line = verdict
                + " stance " + who
                + " phase=" + phase
                + " trick=" + trick
                + " hipsRightVsBoard=" + rightVsBoard.ToString("0.0")
                + " hipsForwardVsBoard=" + forwardVsBoard.ToString("0.0");
            Append(line);
        }

        private static void DescribePhase(SnowboardController player, out string phase, out string trick)
        {
            phase = "ground";
            trick = "ride";
            if (player == null) return;

            if (player.IsWipingOut)
            {
                phase = "wipeout";
                trick = "wipeout";
                return;
            }
            if (player.ActiveUberPose >= 0)
            {
                phase = "uber";
                trick = "uber";
                return;
            }
            if (player.GrabHeld || player.GrabPoseBlend > 0.2f)
            {
                phase = "grab";
                trick = string.IsNullOrEmpty(player.GrabName) ? "grab" : player.GrabName;
                return;
            }
            if (player.IsFlipping)
            {
                phase = "flip";
                trick = player.AirPitchAccum >= 0f ? "frontflip" : "backflip";
                return;
            }
            if (player.IsSpinning)
            {
                phase = "spin";
                trick = "spin" + Mathf.RoundToInt(Mathf.Abs(player.AirYawAccum));
                return;
            }
            if (!player.IsGrounded)
            {
                phase = "air";
                trick = "air";
                return;
            }
            if (Mathf.Abs(player.CarveYawDegrees) > 4f || Mathf.Abs(player.CarveBankDegrees) > 4f)
            {
                phase = "carve";
                trick = "carve";
            }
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

        private static Vector3 BoardNoseAxis(Transform riderRoot, Animator animator, Transform board)
        {
            if (board != null)
            {
                Renderer renderer = board.GetComponent<Renderer>();
                Vector3 size = renderer != null ? renderer.localBounds.size : Vector3.one;
                Vector3 localAxis = Vector3.forward;
                if (size.x >= size.y && size.x >= size.z) localAxis = Vector3.right;
                else if (size.y >= size.x && size.y >= size.z) localAxis = Vector3.up;
                Vector3 axis = board.TransformDirection(localAxis);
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
