using System.IO;
using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Play Mode self-check written to Logs/trickdemo.txt:
    /// sideways stance is about 90 degrees of hips yaw versus the board,
    /// and a committed flip changes rider pitch by about 360 degrees.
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
            if (player == null || animator == null) return;
            if (_flipOpen) SampleVisiblePitch(player);
            if (!player.IsGrounded || player.IsAirborne) return;
            if (Time.unscaledTime < _nextStanceLog) return;
            _nextStanceLog = Time.unscaledTime + 2f;

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform board = player.transform;
            if (hips == null) return;

            Vector3 boardForward = player.CarveTravelDirection;
            Vector3 hipsForward = hips.forward;
            hipsForward.y = 0f;
            boardForward.y = 0f;
            if (hipsForward.sqrMagnitude < 0.0004f || boardForward.sqrMagnitude < 0.0004f) return;
            float yaw = Mathf.Abs(Vector3.SignedAngle(boardForward.normalized, hipsForward.normalized, Vector3.up));
            if (yaw > 180f) yaw = 360f - yaw;
            // Sideways stance faces across the board, so hips yaw versus travel is near 90.
            bool pass = yaw >= 55f && yaw <= 125f;
            Append((pass ? "PASS" : "FAIL") + " stance hipsYawVsBoard=" + yaw.ToString("0.0"));
        }

        private static void SampleVisiblePitch(SnowboardController player)
        {
            if (!_haveFlipStart) return;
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
