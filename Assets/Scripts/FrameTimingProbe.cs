using System.Diagnostics;
using System.Text;

namespace AlpineShred
{
    /// <summary>
    /// Cheap per-system Stopwatch totals. Systems call Begin/End around their
    /// Update or LateUpdate. The perf overlay reads the last completed frame.
    /// </summary>
    public static class FrameTimingProbe
    {
        public const int SlotCount = 12;

        public const int JettAnimatorBridge = 0;
        public const int SnowboardController = 1;
        public const int PackRivalAI = 2;
        public const int CourseArtDressing = 3;
        public const int TrickyFireworksDirector = 4;
        public const int TrickyPostFxPulse = 5;
        public const int UberCameraRig = 6;
        public const int ArcadeCameraJuice = 7;
        public const int MobileTouchHud = 8;
        public const int TrickPopupHud = 9;
        public const int SnowParticles = 10;
        public const int GrabPosePass = 11;

        private static readonly string[] Names =
        {
            "JettAnimatorBridge",
            "SnowboardController",
            "PackRivalAI",
            "CourseArtDressing",
            "TrickyFireworksDirector",
            "TrickyPostFxPulse",
            "UberCameraRig",
            "ArcadeCameraJuice",
            "MobileTouchHUD",
            "TrickPopupHUD",
            "SnowParticles",
            "GrabPosePass"
        };

        private static readonly long[] StartStamp = new long[SlotCount];
        private static readonly double[] FrameMs = new double[SlotCount];
        private static readonly double[] LastMs = new double[SlotCount];
        private static readonly int[] TopIndex = new int[5];
        private static readonly double TickToMs = 1000.0 / Stopwatch.Frequency;

        public static void Begin(int slot)
        {
            if ((uint)slot >= SlotCount) return;
            StartStamp[slot] = Stopwatch.GetTimestamp();
        }

        public static void End(int slot)
        {
            if ((uint)slot >= SlotCount) return;
            long start = StartStamp[slot];
            if (start == 0L) return;
            FrameMs[slot] += (Stopwatch.GetTimestamp() - start) * TickToMs;
            StartStamp[slot] = 0L;
        }

        public static void PublishFrame()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                LastMs[i] = FrameMs[i];
                FrameMs[i] = 0.0;
            }
        }

        public static void AppendTop(StringBuilder builder, int count)
        {
            if (builder == null) return;
            int n = count < 5 ? count : 5;
            for (int i = 0; i < n; i++) TopIndex[i] = -1;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                double ms = LastMs[slot];
                for (int rank = 0; rank < n; rank++)
                {
                    int current = TopIndex[rank];
                    if (current >= 0 && LastMs[current] >= ms) continue;
                    for (int shift = n - 1; shift > rank; shift--) TopIndex[shift] = TopIndex[shift - 1];
                    TopIndex[rank] = slot;
                    break;
                }
            }

            for (int rank = 0; rank < n; rank++)
            {
                int slot = TopIndex[rank];
                if (slot < 0) continue;
                if (rank > 0) builder.Append(' ');
                builder.Append(Names[slot]).Append('=').Append(LastMs[slot].ToString("0.00"));
            }
        }
    }
}
