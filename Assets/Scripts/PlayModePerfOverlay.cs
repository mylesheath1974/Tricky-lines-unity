using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TrickyLines
{
    /// <summary>
    /// Editor/device frame pacing, mid quality defaults, and a toggleable FPS overlay.
    /// F1 shows or hides the overlay. A short rolling summary is written to Logs/perf.txt.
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
        private readonly StringBuilder _builder = new StringBuilder(128);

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
            QualitySettings.shadowDistance = 55f;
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
            urp.shadowDistance = 55f;
            urp.shadowCascadeCount = 2;
        }

        private void Awake()
        {
            _visible = Application.isEditor;
            _logTimer = LogInterval;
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
            GUI.DrawTexture(new Rect(12f, 12f, 430f, 78f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(20f, 16f, 414f, 70f), _overlayText, _style);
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
            _builder.Append("\nF1 hides this overlay");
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

            string line = "t=" + Time.realtimeSinceStartup.ToString("0.0")
                + " fps=" + fps.ToString("0.0")
                + " avgMs=" + avg.ToString("0.00")
                + " maxMs=" + max.ToString("0.00")
                + " fixedDeltaTime=" + Time.fixedDeltaTime.ToString("0.0000")
                + " timeScale=" + Time.timeScale.ToString("0.00")
                + " targetFps=" + Application.targetFrameRate
                + " vSync=" + QualitySettings.vSyncCount;

            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "perf.txt");

                string[] existing = File.Exists(path) ? File.ReadAllLines(path) : new string[0];
                int start = existing.Length >= MaxLogLines ? existing.Length - (MaxLogLines - 1) : 0;
                var next = new StringBuilder(1024);
                for (int i = start; i < existing.Length; i++)
                {
                    if (string.IsNullOrEmpty(existing[i])) continue;
                    next.AppendLine(existing[i]);
                }
                next.AppendLine(line);
                File.WriteAllText(path, next.ToString());
            }
            catch (System.Exception)
            {
                // Remote log is best-effort; never hitch gameplay on disk errors.
            }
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
