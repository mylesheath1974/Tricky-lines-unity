using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlpineShred
{
    /// <summary>
    /// Play Mode pass that keeps the Gate 1 sandbox cheap: one camera, capped
    /// particles, short shadows, instanced course materials, and a 0.75 Editor
    /// render scale on high-DPI Game views.
    /// </summary>
    public class SandboxSceneOptimizer : MonoBehaviour
    {
        private float _nextShadowCull;
        private Transform _player;
        private Renderer[] _shadowRenderers;
        private float[] _shadowZ;
        private Transform[] _kickerArches;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<SandboxSceneOptimizer>() != null) return;
            GameObject go = new GameObject("SandboxSceneOptimizer");
            DontDestroyOnLoad(go);
            go.AddComponent<SandboxSceneOptimizer>();
        }

        private void Start()
        {
            ApplyOnce();
        }

        private void LateUpdate()
        {
            FadeKickerGatesOverRider();
            if (Time.unscaledTime < _nextShadowCull) return;
            _nextShadowCull = Time.unscaledTime + 0.25f;
            CullDistantShadows();
        }

        private void CacheKickerArches()
        {
            GameObject[] roots = FindObjectsOfType<GameObject>();
            int count = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name.IndexOf("KickerNeonArch_", System.StringComparison.Ordinal) >= 0) count++;
            }
            _kickerArches = new Transform[count];
            int write = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null || roots[i].name.IndexOf("KickerNeonArch_", System.StringComparison.Ordinal) < 0) continue;
                _kickerArches[write++] = roots[i].transform;
            }
        }

        private void FadeKickerGatesOverRider()
        {
            if (_player == null)
            {
                SnowboardController rider = FindObjectOfType<SnowboardController>();
                if (rider != null) _player = rider.transform;
            }
            Camera cam = Camera.main;
            if (_player == null || cam == null) return;

            if (_kickerArches == null) CacheKickerArches();
            if (_kickerArches == null) return;
            for (int i = 0; i < _kickerArches.Length; i++)
            {
                if (_kickerArches[i] == null) continue;
                GameObject go = _kickerArches[i].gameObject;
                if (go == null) continue;
                LiftGatePart(go.transform, "ArchBeam", 18f);
                LiftGatePart(go.transform, "ArchAccentBeam", 18.5f);
                LiftNamedChildren(go.transform, "ArchBrace", 17.2f);

                Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
                if (_player == null || cam == null) return;
                Vector3 rider = _player.position + Vector3.up * 1.1f;
                Vector3 camPos = cam.transform.position;
                Vector3 view = rider - camPos;
                float viewLen = view.magnitude;
                Vector3 viewDir = viewLen > 0.001f ? view / viewLen : Vector3.forward;
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null) continue;
                    Vector3 closest = renderer.bounds.ClosestPoint(Vector3.Lerp(camPos, rider, 0.55f));
                    float along = Vector3.Dot(closest - camPos, viewDir);
                    bool between = along > 0.15f && along < viewLen + 0.4f
                        && renderer.bounds.SqrDistance(Vector3.Lerp(camPos, rider, 0.45f)) < 8f;
                    bool overlapsRider = renderer.bounds.SqrDistance(rider) < 1.6f;
                    renderer.enabled = !between && !overlapsRider;
                }
            }
        }

        private static void LiftGatePart(Transform root, string childName, float minY)
        {
            Transform part = root.Find(childName);
            if (part == null || part.position.y >= minY) return;
            part.position += Vector3.up * (minY - part.position.y);
        }

        private static void LiftNamedChildren(Transform root, string childName, float minY)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null || child.name != childName) continue;
                if (child.position.y >= minY) continue;
                child.position += Vector3.up * (minY - child.position.y);
            }
        }

        private void ApplyOnce()
        {
            KeepOneCamera();
            CapParticles();
            TunePipeline();
            EnableInstancingAndStatic();
            CacheShadowRenderers();
            CullDistantShadows();
            CacheKickerArches();
            CourseArtDressing dressing = FindObjectOfType<CourseArtDressing>();
            if (dressing != null) dressing.EnsureChunkedForest();
            StaticBatchDecor();
        }

        private static void KeepOneCamera()
        {
            Camera[] cameras = FindObjectsOfType<Camera>();
            Camera keep = Camera.main;
            if (keep == null && cameras.Length > 0) keep = cameras[0];
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam == null) continue;
                bool main = cam == keep;
                cam.enabled = main;
                if (!main) continue;
                cam.allowHDR = false;
                cam.allowMSAA = true;
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data == null) continue;
                data.renderShadows = true;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            AudioListener[] listeners = FindObjectsOfType<AudioListener>();
            bool kept = false;
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] == null) continue;
                bool main = keep != null && listeners[i].gameObject == keep.gameObject;
                listeners[i].enabled = main && !kept;
                if (main) kept = true;
            }
        }

        private static void CapParticles()
        {
            ParticleSystem[] systems = FindObjectsOfType<ParticleSystem>();
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                bool wasPlaying = ps.isPlaying;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = ps.main;
                string n = ps.gameObject.name ?? "";
                int cap = 80;
                if (n.IndexOf("Ambient", System.StringComparison.OrdinalIgnoreCase) >= 0) cap = 160;
                else if (n.IndexOf("Boost", System.StringComparison.OrdinalIgnoreCase) >= 0) cap = 90;
                else if (n.IndexOf("Firework", System.StringComparison.OrdinalIgnoreCase) >= 0) cap = 40;
                else if (n.IndexOf("Spray", System.StringComparison.OrdinalIgnoreCase) >= 0) cap = 70;
                if (main.maxParticles > cap) main.maxParticles = cap;

                ParticleSystem.EmissionModule emission = ps.emission;
                if (n.IndexOf("Ambient", System.StringComparison.OrdinalIgnoreCase) >= 0 && emission.rateOverTime.constant > 28f)
                {
                    emission.rateOverTime = 28f;
                }
                if (wasPlaying) ps.Play(true);
            }
        }

        private static void TunePipeline()
        {
            QualitySettings.shadowDistance = 40f;
            QualitySettings.shadowCascades = 2;
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;

            urp.shadowDistance = 40f;
            urp.supportsHDR = false;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.msaaSampleCount = 2;

            bool retina = Application.isEditor && (Screen.dpi >= 140f || Screen.width >= 1800 || Screen.height >= 1100);
            urp.renderScale = retina ? 0.75f : 1f;
        }

        private static void EnableInstancingAndStatic()
        {
            Renderer[] renderers = FindObjectsOfType<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Material[] mats = renderer.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null) mats[m].enableInstancing = true;
                }

                string n = renderer.gameObject.name ?? "";
                bool course = n.IndexOf("Pine", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Slalom", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SafetyNet", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Banner", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Arch", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (course) renderer.gameObject.isStatic = true;
            }
        }

        private void CacheShadowRenderers()
        {
            Renderer[] renderers = FindObjectsOfType<Renderer>();
            int count = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].shadowCastingMode != ShadowCastingMode.Off) count++;
            }

            _shadowRenderers = new Renderer[count];
            _shadowZ = new float[count];
            int w = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || renderer.shadowCastingMode == ShadowCastingMode.Off) continue;
                _shadowRenderers[w] = renderer;
                _shadowZ[w] = renderer.bounds.center.z;
                w++;
            }

            SnowboardController player = FindObjectOfType<SnowboardController>();
            _player = player != null ? player.transform : null;
        }

        private void CullDistantShadows()
        {
            if (_shadowRenderers == null) return;
            if (_player == null)
            {
                SnowboardController player = FindObjectOfType<SnowboardController>();
                if (player != null) _player = player.transform;
            }
            if (_player == null) return;

            float pz = _player.position.z;
            for (int i = 0; i < _shadowRenderers.Length; i++)
            {
                Renderer renderer = _shadowRenderers[i];
                if (renderer == null) continue;
                bool rider = renderer.GetComponentInParent<SnowboardController>() != null
                    || renderer.GetComponentInParent<PackRivalAI>() != null;
                float dz = Mathf.Abs(renderer.bounds.center.z - pz);
                if (rider)
                {
                    renderer.shadowCastingMode = dz > 40f ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
                else if (dz > 40f)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static void StaticBatchDecor()
        {
            CourseArtDressing dressing = FindObjectOfType<CourseArtDressing>();
            if (dressing == null) return;
            for (int i = 0; i < dressing.transform.childCount; i++)
            {
                Transform child = dressing.transform.GetChild(i);
                if (child == null) continue;
                string n = child.name ?? "";
                if (n.StartsWith("PineChunk")) continue;
                if (child.childCount < 2) continue;
                StaticBatchingUtility.Combine(child.gameObject);
            }
        }
    }
}
