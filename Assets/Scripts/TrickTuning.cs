using UnityEngine;

namespace TrickyLines
{
    /// <summary>
    /// Tunable SSX-style trick, boost, and Uber values for the Gate 1 sandbox.
    /// Numeric defaults follow the Alpine Shred suggested spec.
    /// </summary>
    [CreateAssetMenu(menuName = "Tricky Lines/Trick Tuning", fileName = "TrickTuning")]
    public class TrickTuning : ScriptableObject
    {
        [Header("Meter")]
        public float meterMax = 100f;
        // Sandbox only. The real mountain run will probably start at 0.
        public float sandboxStartMeter = 50f;
        public float boostMinMeter = 5f;
        public float plainJumpAirtime = 0.6f;
        public float plainJumpPoints = 3f;
        public float spin180Points = 6f;
        public float spin360Points = 10f;
        public float spin540Points = 16f;
        public float flipPoints = 18f;
        public float grabBasicBase = 6f;
        public float grabHardBase = 8f;
        public float grabHoldPerSecond = 8f;
        public float grabBasicMax = 14f;
        public float grabHardMax = 16f;
        public float uberMeterPoints = 40f;
        public float basicJumpCap = 45f;
        public float comboWindow = 4f;
        public float comboStep = 0.1f;
        public float comboMax = 1.5f;
        public float repeatScale = 0.5f;

        [Header("Boost")]
        public float boostDrainPerSecond = 25f;
        public float boostYellowMul = 1.15f;
        public float boostOrangeMul = 1.25f;
        public float boostRedMul = 1.35f;
        public float boostEaseSeconds = 0.2f;
        public float decayDelay = 5f;
        public float decayPerSecond = 2f;
        public float wipeoutMeterLoss = 25f;
        public float boostFovKick = 6f;

        [Header("Uber")]
        public float uberWindowSeconds = 20f;
        public float uberMinAirtime = 0.8f;
        public float uberGravityScale = 0.55f;
        public float uberGravitySeconds = 1.6f;
        public float uberLandBlend = 0.35f;

        [Header("Trick Timing")]
        public float flipSeconds = 0.75f;
        public float spin180Seconds = 0.30f;
        public float spin360Seconds = 0.55f;
        public float spin540Seconds = 0.80f;

        [Header("Landing")]
        public float landAssistSeconds = 0.20f;
        public float landAssistDegrees = 30f;
        public float cleanTilt = 30f;
        public float cleanYaw = 35f;
        public float sloppyTilt = 50f;
        public float sloppyYaw = 60f;
        public float sloppySpeedLoss = 0.15f;
        public float wipeoutRecoverSeconds = 1.2f;

        private static TrickTuning _runtimeDefault;

        public static TrickTuning RuntimeDefault
        {
            get
            {
                if (_runtimeDefault == null)
                {
                    _runtimeDefault = CreateInstance<TrickTuning>();
                    _runtimeDefault.name = "TrickTuning_Runtime";
                }
                return _runtimeDefault;
            }
        }
    }
}
