using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TrickyLines
{
    /// <summary>
    /// Mobile-safe chromatic aberration pulse during Uber Boost / big air.
    /// </summary>
    public class TrickyPostFxPulse : MonoBehaviour
    {
        public Volume volume;
        public SnowboardController controller;
        public UberTrickSystem uberSystem;
        public float idleIntensity = 0.04f;
        public float uberIntensity = 0.38f;
        public float airIntensity = 0.18f;
        public float pulseSpeed = 7.5f;

        private ChromaticAberration _chromatic;

        private void Awake()
        {
            if (volume == null) volume = GetComponent<Volume>();
            CacheOverride();
        }

        private void CacheOverride()
        {
            VolumeProfile profile = volume != null ? volume.profile : null;
            if (profile != null)
            {
                profile.TryGet(out _chromatic);
            }
        }

        private void LateUpdate()
        {
            if (_chromatic == null) CacheOverride();
            if (_chromatic == null) return;

            float target = idleIntensity;
            bool uber = uberSystem != null && (uberSystem.IsUberActive || uberSystem.HasInfiniteBoost);
            bool bigAir = controller != null && !controller.IsGrounded && !controller.IsGrinding;

            if (uber)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
                target = Mathf.Lerp(uberIntensity * 0.55f, uberIntensity, wave);
            }
            else if (bigAir)
            {
                target = airIntensity;
            }

            _chromatic.intensity.Override(Mathf.MoveTowards(_chromatic.intensity.value, target, Time.unscaledDeltaTime * 1.8f));
        }
    }
}
