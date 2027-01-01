using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlpineShred
{
    /// <summary>
    /// Single unified runtime graphics controller for Alpine Shred.
    /// Keeps Linear + HDR + Depth Texture + Soft Shadows + ACES Post-Processing
    /// consistent across Desktop (High) and Mobile (iOS/Android) tiers without
    /// PlayModePerfOverlay or SandboxSceneOptimizer fighting over URP settings.
    /// </summary>
    public static class AlpineGraphicsQuality
    {
        public static bool UsePhotoreal = true;

        public static bool IsMobileTier =>
            Application.platform == RuntimePlatform.IPhonePlayer ||
            Application.platform == RuntimePlatform.Android;

        public static void Apply(Camera targetCam = null)
        {
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;

            bool mobile = IsMobileTier;
            if (urp != null)
            {
                urp.supportsHDR = UsePhotoreal;
                urp.supportsCameraDepthTexture = UsePhotoreal;
                urp.supportsCameraOpaqueTexture = false;
                urp.shadowDistance = UsePhotoreal ? (mobile ? 85f : 165f) : 55f;
                urp.shadowCascadeCount = UsePhotoreal ? (mobile ? 2 : 4) : 2;
                urp.renderScale = mobile ? 0.85f : 1.0f;
                urp.msaaSampleCount = mobile ? 2 : 4;
            }

            Camera cam = targetCam != null ? targetCam : Camera.main;
            if (cam != null)
            {
                cam.allowHDR = UsePhotoreal;
                cam.allowMSAA = true;
                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = UsePhotoreal;
                    camData.renderShadows = true;
                    camData.requiresDepthOption = UsePhotoreal ? CameraOverrideOption.On : CameraOverrideOption.Off;
                    camData.antialiasing = mobile
                        ? AntialiasingMode.FastApproximateAntialiasing
                        : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = mobile ? AntialiasingQuality.Medium : AntialiasingQuality.High;
                }
            }
        }
    }
}
