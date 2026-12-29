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
        // Sandbox only. Starts full so boost and Uber can be tested immediately.
        public float sandboxStartMeter = 100f;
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
        public float boostFovKick = 12f;

        [Header("Uber")]
        public float uberWindowSeconds = 20f;
        public float uberMinAirtime = 0.8f;
        public float uberGravityScale = 0.55f;
        public float uberGravitySeconds = 1.6f;
        public float uberLandBlend = 0.35f;

        [Header("Jump Arc")]
        public float ollieLaunchSpeed = 11.0f;
        public float ollieChargeBonus = 1.6f;
        public float riseGravityScale = 0.62f;
        public float apexGravityScale = 0.48f;
        public float fallGravityScale = 1.0f;
        public float apexVerticalSpeed = 2.2f;
        public float kickerChargeBonus = 3.4f;
        public float kickerReleaseWindow = 0.18f;

        [Header("Trick Timing")]
        public float flipSeconds = 0.72f;
        public float spin180Seconds = 0.32f;
        public float spin360Seconds = 0.58f;
        public float spin540Seconds = 0.82f;
        public float spin720Seconds = 1.05f;
        public float grabBlendIn = 0.12f;
        public float grabBlendOut = 0.15f;
        public float grabReleaseGrace = 0.20f;

        [Header("Landing")]
        public float landAssistSeconds = 0.20f;
        public float landAssistDegrees = 30f;
        public float cleanTilt = 30f;
        public float cleanYaw = 35f;
        public float sloppyTilt = 50f;
        public float sloppyYaw = 60f;
        public float sloppySpeedLoss = 0.15f;
        public float wipeoutRecoverSeconds = 1.2f;

        [Header("Ragdoll")]
        public float ragdollImpactSpeed = 11f;
        public float ragdollBraceSeconds = 0.18f;
        public float ragdollSmallSeconds = 1.8f;
        public float ragdollBigSeconds = 3.2f;
        public float ragdollSettleSpeed = 1.6f;
        public float ragdollBlendSeconds = 0.4f;
        public float ragdollRecoverSpeed = 16f;
        public float ragdollSlideSlow = 5.5f;
        public float ragdollSlowMoImpact = 14f;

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
