using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlpineShred
{
    /// <summary>
    /// Mobile-safe chromatic aberration pulse during Uber Boost / big air.
    /// </summary>
    public class TrickyPostFxPulse : MonoBehaviour
    {
        public Volume volume;
        public SnowboardController controller;
        public UberTrickSystem uberSystem;
        public float idleIntensity = 0.012f;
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
            if (volume == null || volume.sharedProfile == null) return;

            // Volume.profile clones the asset and throws MissingReferenceException
            // when a Tonemapping sub-asset was destroyed across a domain reload.
            VolumeProfile shared = volume.sharedProfile;
            List<VolumeComponent> components = shared.components;
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] == null) return;
            }

            VolumeProfile profile = volume.profile;
            if (profile != null)
            {
                profile.TryGet(out _chromatic);
            }
        }

        private void LateUpdate()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.TrickyPostFxPulse);
            LateUpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.TrickyPostFxPulse);
        }

        private void LateUpdateBody()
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
