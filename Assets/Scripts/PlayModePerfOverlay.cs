using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AlpineShred
{
    /// <summary>
    /// Editor/device frame pacing, mid quality defaults, and a toggleable FPS overlay.
    /// F1 shows or hides the overlay. A breakdown is written to Logs/perf.txt every 2 seconds.
    /// </summary>
    public class PlayModePerfOverlay : MonoBehaviour
    {
        private const int SampleCapacity = 180;
        private const float LogInterval = 2f;
        private const int MaxLogLines = 30;

        private readonly float[] _frameMs = new float[SampleCapacity];
        private int _sampleCount;
        private int _sampleWrite;
        private float _windowAge;
        private float _logTimer;
        private float _overlayRefresh;
        private string _overlayText = "PERF";
        private bool _visible;
        private GUIStyle _style;
        private readonly StringBuilder _builder = new StringBuilder(512);

        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _gpuFrame;
        private ProfilerRecorder _gcAlloc;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _setPass;
        private ProfilerRecorder _triangles;
        private ProfilerRecorder _vertices;
        private ProfilerRecorder _waitPresent;
        private ProfilerRecorder _waitGfx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            ApplyRuntimeTuning();
            if (FindObjectOfType<PlayModePerfOverlay>() != null) return;

            GameObject go = new GameObject("PlayModePerfOverlay");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayModePerfOverlay>();
        }

        public static void ApplyRuntimeTuning()
        {
            QualitySettings.vSyncCount = 0;

            RefreshRate ratio = Screen.currentResolution.refreshRateRatio;
            int refresh = ratio.denominator > 0
                ? Mathf.RoundToInt((float)ratio.numerator / ratio.denominator)
                : 60;
            int target = 60;
            if (refresh >= 30 && refresh < 60) target = refresh;
            Application.targetFrameRate = target;

            ApplyMidQuality();
            TuneUrpForPlay();
            TrickyTime.RestoreGameplay();
        }

        private static void ApplyMidQuality()
        {
            string[] names = QualitySettings.names;
            if (names != null && names.Length > 0)
            {
                int chosen = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    if (string.Equals(names[i], "Medium", System.StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = i;
                        break;
                    }

                    if (i == names.Length / 2) chosen = i;
                }

                if (QualitySettings.GetQualityLevel() != chosen)
                {
                    QualitySettings.SetQualityLevel(chosen, true);
                }
            }

            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium;
            QualitySettings.shadowCascades = 2;
            QualitySettings.shadowDistance = 40f;
            QualitySettings.antiAliasing = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            QualitySettings.softParticles = false;
            QualitySettings.realtimeReflectionProbes = false;
        }

        private static void TuneUrpForPlay()
        {
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;

            urp.msaaSampleCount = 2;
            urp.shadowDistance = 40f;
            urp.shadowCascadeCount = 2;
            urp.supportsHDR = false;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            bool retina = Application.isEditor && (Screen.dpi >= 140f || Screen.width >= 1800 || Screen.height >= 1100);
            urp.renderScale = retina ? 0.75f : 1f;
        }

        private void Awake()
        {
            _visible = Application.isEditor;
            _logTimer = LogInterval;
        }

        private void OnEnable()
        {
            StartRecorders();
        }

        private void OnDisable()
        {
            DisposeRecorders();
        }

        private void Update()
        {
            if (F1Pressed()) _visible = !_visible;

            float dt = Time.unscaledDeltaTime;
            float ms = dt * 1000f;
            _frameMs[_sampleWrite] = ms;
            _sampleWrite = (_sampleWrite + 1) % SampleCapacity;
            if (_sampleCount < SampleCapacity) _sampleCount++;
            _windowAge += dt;
            if (_windowAge > 1f) _windowAge = 1f;

            _overlayRefresh += dt;
            if (_visible && _overlayRefresh >= 0.25f)
            {
                _overlayRefresh = 0f;
                RebuildOverlayText();
            }

            _logTimer += dt;
            if (_logTimer >= LogInterval)
            {
                _logTimer = 0f;
                WritePerfLog();
            }
        }

        private void LateUpdate()
        {
            FrameTimingProbe.PublishFrame();
        }

        private void OnGUI()
        {
            if (!_visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft
                };
                _style.normal.textColor = Color.white;
            }

            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(12f, 12f, 520f, 96f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(20f, 16f, 500f, 88f), _overlayText, _style);
        }

        private void RebuildOverlayText()
        {
            float avg;
            float max;
            float fps;
            SampleWindow(out avg, out max, out fps);
            _builder.Length = 0;
            _builder.Append("FPS ").Append(fps.ToString("0.0"));
            _builder.Append("   avg ").Append(avg.ToString("0.00")).Append(" ms");
            _builder.Append("   max ").Append(max.ToString("0.00")).Append(" ms\n");
            _builder.Append("fixedDeltaTime ").Append(Time.fixedDeltaTime.ToString("0.0000"));
            _builder.Append("   timeScale ").Append(Time.timeScale.ToString("0.00"));
            _builder.Append("\n").Append(Screen.width).Append("x").Append(Screen.height);
            _builder.Append("  scale ").Append(CurrentRenderScale().ToString("0.00"));
            _builder.Append("   F1 hides");
            _overlayText = _builder.ToString();
        }

        private void SampleWindow(out float avgMs, out float maxMs, out float fps)
        {
            avgMs = 0f;
            maxMs = 0f;
            int used = 0;
            float accum = 0f;
            int index = _sampleWrite;
            for (int i = 0; i < _sampleCount; i++)
            {
                index--;
                if (index < 0) index = SampleCapacity - 1;
                float ms = _frameMs[index];
                if (ms <= 0f) continue;
                accum += ms;
                if (ms > maxMs) maxMs = ms;
                used++;
                if (accum >= 1000f) break;
            }

            avgMs = used > 0 ? accum / used : 0f;
            fps = avgMs > 0.001f ? 1000f / avgMs : 0f;
        }

        private void WritePerfLog()
        {
            float avg;
            float max;
            float fps;
            SampleWindow(out avg, out max, out fps);

            int particleSystems;
            int particles;
            CountParticles(out particleSystems, out particles);
            int lights;
            int shadowCasters;
            CountLights(out lights, out shadowCasters);
            int cameras = CountCameras();

            _builder.Length = 0;
            _builder.Append("t=").Append(Time.realtimeSinceStartup.ToString("0.0"));
            _builder.Append(" fps=").Append(fps.ToString("0.0"));
            _builder.Append(" avgMs=").Append(avg.ToString("0.00"));
            _builder.Append(" maxMs=").Append(max.ToString("0.00"));
            _builder.Append(" fixedDeltaTime=").Append(Time.fixedDeltaTime.ToString("0.0000"));
            _builder.Append(" timeScale=").Append(Time.timeScale.ToString("0.00"));
            _builder.Append(" targetFps=").Append(Application.targetFrameRate);
            _builder.Append(" vSync=").Append(QualitySettings.vSyncCount);
            _builder.Append(" mainMs=").Append(RecorderMs(_mainThread));
            _builder.Append(" renderMs=").Append(RecorderMs(_renderThread));
            _builder.Append(" gpuMs=").Append(RecorderMs(_gpuFrame));
            _builder.Append(" gcBytes=").Append(RecorderValue(_gcAlloc));
            _builder.Append(" batches=").Append(RecorderValue(_batches));
            _builder.Append(" setPass=").Append(RecorderValue(_setPass));
            _builder.Append(" tris=").Append(RecorderValue(_triangles));
            _builder.Append(" verts=").Append(RecorderValue(_vertices));
            _builder.Append(" waitPresentMs=").Append(RecorderMs(_waitPresent));
            _builder.Append(" waitGfxMs=").Append(RecorderMs(_waitGfx));
            _builder.Append(" screen=").Append(Screen.width).Append("x").Append(Screen.height);
            _builder.Append(" renderScale=").Append(CurrentRenderScale().ToString("0.00"));
            _builder.Append(" particleSys=").Append(particleSystems);
            _builder.Append(" particles=").Append(particles);
            _builder.Append(" lights=").Append(lights);
            _builder.Append(" shadowCasters=").Append(shadowCasters);
            _builder.Append(" cameras=").Append(cameras);
            _builder.Append(" top=");
            FrameTimingProbe.AppendTop(_builder, 5);

            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "perf.txt");

                string[] existing = File.Exists(path) ? File.ReadAllLines(path) : new string[0];
                int start = existing.Length >= MaxLogLines ? existing.Length - (MaxLogLines - 1) : 0;
                StringBuilder next = new StringBuilder(2048);
                for (int i = start; i < existing.Length; i++)
                {
                    if (string.IsNullOrEmpty(existing[i])) continue;
                    next.AppendLine(existing[i]);
                }
                next.AppendLine(_builder.ToString());
                File.WriteAllText(path, next.ToString());
            }
            catch (System.Exception)
            {
                // Remote log is best-effort; never hitch gameplay on disk errors.
            }
        }

        private void StartRecorders()
        {
            _mainThread = StartRecorder(ProfilerCategory.Internal, "Main Thread", true);
            _renderThread = StartRecorder(ProfilerCategory.Internal, "Render Thread", true);
            _gpuFrame = StartRecorder(ProfilerCategory.Render, "GPU Frame Time", true);
            if (!_gpuFrame.Valid) _gpuFrame = StartRecorder(ProfilerCategory.Internal, "GPU Frame Time", true);
            _gcAlloc = StartRecorder(ProfilerCategory.Memory, "GC Allocated In Frame", false);
            _batches = StartRecorder(ProfilerCategory.Render, "Batches Count", false);
            _setPass = StartRecorder(ProfilerCategory.Render, "SetPass Calls Count", false);
            _triangles = StartRecorder(ProfilerCategory.Render, "Triangles Count", false);
            _vertices = StartRecorder(ProfilerCategory.Render, "Vertices Count", false);
            _waitPresent = StartRecorder(ProfilerCategory.Render, "Gfx.WaitForPresent", true);
            if (!_waitPresent.Valid) _waitPresent = StartRecorder(ProfilerCategory.Internal, "Gfx.WaitForPresent", true);
            _waitGfx = StartRecorder(ProfilerCategory.Render, "Gfx.WaitForGfxCommandsFromMainThread", true);
            if (!_waitGfx.Valid) _waitGfx = StartRecorder(ProfilerCategory.Internal, "Gfx.WaitForGfxCommandsFromMainThread", true);
        }

        private static ProfilerRecorder StartRecorder(ProfilerCategory category, string name, bool timing)
        {
            ProfilerRecorder recorder = ProfilerRecorder.StartNew(category, name, 15);
            return recorder;
        }

        private void DisposeRecorders()
        {
            Dispose(ref _mainThread);
            Dispose(ref _renderThread);
            Dispose(ref _gpuFrame);
            Dispose(ref _gcAlloc);
            Dispose(ref _batches);
            Dispose(ref _setPass);
            Dispose(ref _triangles);
            Dispose(ref _vertices);
            Dispose(ref _waitPresent);
            Dispose(ref _waitGfx);
        }

        private static void Dispose(ref ProfilerRecorder recorder)
        {
            if (recorder.Valid) recorder.Dispose();
            recorder = default;
        }

        private static string RecorderMs(ProfilerRecorder recorder)
        {
            if (!recorder.Valid) return "n/a";
            double ns = recorder.LastValue;
            if (recorder.Count > 0) ns = recorder.LastValue;
            return (ns * 1e-6).ToString("0.00");
        }

        private static string RecorderValue(ProfilerRecorder recorder)
        {
            if (!recorder.Valid) return "n/a";
            return recorder.LastValue.ToString();
        }

        private static float CurrentRenderScale()
        {
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            return urp != null ? urp.renderScale : 1f;
        }

        private static void CountParticles(out int systems, out int particles)
        {
            systems = 0;
            particles = 0;
            ParticleSystem[] all = FindObjectsOfType<ParticleSystem>();
            for (int i = 0; i < all.Length; i++)
            {
                ParticleSystem ps = all[i];
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;
                systems++;
                particles += ps.particleCount;
            }
        }

        private static void CountLights(out int lights, out int shadowCasters)
        {
            lights = 0;
            shadowCasters = 0;
            Light[] allLights = FindObjectsOfType<Light>();
            for (int i = 0; i < allLights.Length; i++)
            {
                Light light = allLights[i];
                if (light == null || !light.enabled || !light.gameObject.activeInHierarchy) continue;
                lights++;
            }

            Renderer[] renderers = FindObjectsOfType<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer.shadowCastingMode != ShadowCastingMode.Off) shadowCasters++;
            }
        }

        private static int CountCameras()
        {
            int count = 0;
            Camera[] cameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam != null && cam.enabled && cam.gameObject.activeInHierarchy) count++;
            }
            return count;
        }

        private static bool F1Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) return true;
#endif
            return false;
        }
    }
}
