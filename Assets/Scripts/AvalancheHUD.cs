using UnityEngine;
using UnityEngine.UI;

namespace AlpineShred
{
    /// <summary>
    /// Crisp arcade HUD for Avalanche Escape:
    /// - Persistent top-left mode toggle button (AVALANCHE MODE [V] / RACE MODE [V])
    /// - Top-center danger readout ("AVALANCHE: 38m") with cyan -> amber -> pulsing red shift
    /// - Horizontal mountain progress track showing Avalanche wave vs Jett toward FINISH
    /// - Start warning banner & Buried / Escaped outcome cards with 1-tap RETRY
    /// </summary>
    public class AvalancheHUD : MonoBehaviour
    {
        private AvalancheChaseDirector _director;
        private Canvas _canvas;
        private Button _modeButton;
        private Text _modeButtonText;
        private Image _modeButtonBg;
        private Text _audioButtonText;
        private Image _audioButtonBg;

        private GameObject _dangerRoot;
        private Image _dangerBg;
        private Text _distanceText;
        private RectTransform _waveMarker;
        private RectTransform _playerMarker;
        private float _trackWidth = 380f;

        private GameObject _bannerRoot;
        private Text _bannerText;

        private GameObject _outcomeRoot;
        private Image _outcomeBg;
        private Text _outcomeTitle;
        private Text _outcomeDetail;
        private Text _retryBtnText;

        private void Start()
        {
            _director = GetComponent<AvalancheChaseDirector>();
            if (_director == null) _director = FindAnyObjectByType<AvalancheChaseDirector>();
            BuildCanvas();
        }

        private void BuildCanvas()
        {
            GameObject canvasObj = new GameObject("AvalancheEscape_HUD");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 25;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 1. Mode toggle button (top-left below Place/Speed so it never overlaps touch controls)
            GameObject btnObj = MakePanel(canvasObj.transform, "AvalancheModeToggle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -154f), new Vector2(268f, 48f), new Color(0.08f, 0.16f, 0.28f, 0.88f));
            _modeButtonBg = btnObj.GetComponent<Image>();
            _modeButton = btnObj.AddComponent<Button>();
            _modeButton.onClick.AddListener(() => { if (_director != null) _director.ToggleAvalancheMode(); });
            _modeButtonText = MakeText(btnObj.transform, "Label", "AVALANCHE MODE [V]", font, 21,
                new Color(0.18f, 0.94f, 1f), TextAnchor.MiddleCenter);
            Stretch(_modeButtonText.rectTransform);

            // 1b. Tidy Audio / Music toggle button right beneath Mode button (zero overlap!)
            GameObject audObj = MakePanel(canvasObj.transform, "AudioModeToggle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -210f), new Vector2(268f, 40f), new Color(0.08f, 0.16f, 0.28f, 0.84f));
            _audioButtonBg = audObj.GetComponent<Image>();
            Button audBtn = audObj.AddComponent<Button>();
            audBtn.onClick.AddListener(() => { if (AlpineAudioDirector.Instance != null) AlpineAudioDirector.Instance.CycleAudioMode(); });
            _audioButtonText = MakeText(audObj.transform, "AudioLabel", "AUDIO: ON [M]", font, 19,
                new Color(0.86f, 0.96f, 1f), TextAnchor.MiddleCenter);
            Stretch(_audioButtonText.rectTransform);

            // 2. Top-center Danger Readout + Progress Track
            _dangerRoot = MakePanel(canvasObj.transform, "AvalancheDangerPanel",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(460f, 88f), new Color(0.05f, 0.11f, 0.20f, 0.88f));
            _dangerBg = _dangerRoot.GetComponent<Image>();

            _distanceText = MakeText(_dangerRoot.transform, "DistanceText", "AVALANCHE: 55m", font, 32,
                new Color(0.18f, 0.94f, 1f), TextAnchor.MiddleCenter);
            _distanceText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _distanceText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _distanceText.rectTransform.offsetMin = Vector2.zero;
            _distanceText.rectTransform.offsetMax = Vector2.zero;

            // Progress bar track
            GameObject track = MakePanel(_dangerRoot.transform, "ProgressTrack",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(_trackWidth, 14f), new Color(0.15f, 0.24f, 0.36f, 0.95f));

            GameObject finishIcon = MakePanel(track.transform, "FinishIcon",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(14f, 22f), new Color(1f, 0.84f, 0.20f, 1f));
            finishIcon.name = "FinishIcon";

            GameObject waveObj = MakePanel(track.transform, "WaveMarker",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(22f, 22f), new Color(0.28f, 0.82f, 1f, 1f));
            _waveMarker = waveObj.GetComponent<RectTransform>();

            GameObject playerObj = MakePanel(track.transform, "PlayerMarker",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(20f, 0f), new Vector2(16f, 24f), new Color(1f, 0.68f, 0.14f, 1f));
            _playerMarker = playerObj.GetComponent<RectTransform>();

            // 3. Countdown Warning Banner
            _bannerRoot = MakePanel(canvasObj.transform, "AvalancheStartBanner",
                new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(760f, 88f), new Color(0.72f, 0.12f, 0.12f, 0.90f));
            _bannerText = MakeText(_bannerRoot.transform, "BannerText", "AVALANCHE TRIGGERED! GO!", font, 44, Color.white, TextAnchor.MiddleCenter);
            Stretch(_bannerText.rectTransform);

            // 4. Outcome Overlay (Buried / Escaped)
            _outcomeRoot = MakePanel(canvasObj.transform, "AvalancheOutcomeCard",
                new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 280f), new Color(0.06f, 0.11f, 0.20f, 0.92f));
            _outcomeBg = _outcomeRoot.GetComponent<Image>();

            _outcomeTitle = MakeText(_outcomeRoot.transform, "OutcomeTitle", "ESCAPED THE AVALANCHE!", font, 42,
                new Color(1f, 0.86f, 0.22f), TextAnchor.MiddleCenter);
            _outcomeTitle.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            _outcomeTitle.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            _outcomeTitle.rectTransform.offsetMin = Vector2.zero;
            _outcomeTitle.rectTransform.offsetMax = Vector2.zero;

            _outcomeDetail = MakeText(_outcomeRoot.transform, "OutcomeDetail", "", font, 26, Color.white, TextAnchor.MiddleCenter);
            _outcomeDetail.rectTransform.anchorMin = new Vector2(0.06f, 0.34f);
            _outcomeDetail.rectTransform.anchorMax = new Vector2(0.94f, 0.64f);
            _outcomeDetail.rectTransform.offsetMin = Vector2.zero;
            _outcomeDetail.rectTransform.offsetMax = Vector2.zero;

            // Retry & Race Mode buttons inside outcome card
            GameObject retryObj = MakePanel(_outcomeRoot.transform, "RetryButton",
                new Vector2(0.30f, 0.16f), new Vector2(0.30f, 0.16f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(230f, 56f), new Color(0.10f, 0.72f, 0.92f, 1f));
            Button retryBtn = retryObj.AddComponent<Button>();
            retryBtn.onClick.AddListener(() => { if (_director != null) _director.StartAvalancheRun(); });
            _retryBtnText = MakeText(retryObj.transform, "RetryText", "RETRY [V]", font, 26, Color.black, TextAnchor.MiddleCenter);
            Stretch(_retryBtnText.rectTransform);

            GameObject exitObj = MakePanel(_outcomeRoot.transform, "ExitModeButton",
                new Vector2(0.70f, 0.16f), new Vector2(0.70f, 0.16f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(230f, 56f), new Color(0.22f, 0.28f, 0.38f, 1f));
            Button exitBtn = exitObj.AddComponent<Button>();
            exitBtn.onClick.AddListener(() => { if (_director != null) _director.StopAvalancheMode(); });
            Text exitTxt = MakeText(exitObj.transform, "ExitText", "RACE MODE", font, 24, Color.white, TextAnchor.MiddleCenter);
            Stretch(exitTxt.rectTransform);

            _dangerRoot.SetActive(false);
            _bannerRoot.SetActive(false);
            _outcomeRoot.SetActive(false);
        }

        private void Update()
        {
            if (_director == null) _director = AvalancheChaseDirector.Instance;
            if (_director == null || _canvas == null) return;

            bool hideForDemo = TrickHelpOverlay.DemoRunning || RagdollDemo.IsRunning;
            _canvas.enabled = !hideForDemo;
            if (hideForDemo) return;

            AvalancheState st = _director.State;
            bool active = st != AvalancheState.Off;

            if (_audioButtonText != null && AlpineAudioDirector.Instance != null)
            {
                _audioButtonText.text = AlpineAudioDirector.Instance.AudioModeLabel();
                _audioButtonBg.color = AlpineAudioDirector.Instance.IsMuted
                    ? new Color(0.32f, 0.14f, 0.16f, 0.86f)
                    : (AlpineAudioDirector.Instance.IsMusicMuted
                        ? new Color(0.24f, 0.20f, 0.08f, 0.86f)
                        : new Color(0.08f, 0.16f, 0.28f, 0.84f));
            }

            if (_modeButtonText != null)
            {
                _modeButtonText.text = active ? "RACE MODE [V]" : "AVALANCHE MODE [V]";
                _modeButtonBg.color = active
                    ? new Color(0.68f, 0.16f, 0.16f, 0.90f)
                    : new Color(0.08f, 0.16f, 0.28f, 0.88f);
            }

            _dangerRoot.SetActive(active);
            _bannerRoot.SetActive(st == AvalancheState.Countdown);
            _outcomeRoot.SetActive(st == AvalancheState.Engulfed || st == AvalancheState.Escaped);

            if (!active) return;

            float dist = Mathf.Max(0f, _director.DistanceBehindPlayer);
            Color dangerCol;
            if (dist > 50f)
            {
                dangerCol = new Color(0.18f, 0.94f, 1f);
                _distanceText.text = $"AVALANCHE: {Mathf.RoundToInt(dist)}m";
                _dangerBg.color = new Color(0.05f, 0.11f, 0.20f, 0.86f);
            }
            else if (dist >= 20f)
            {
                dangerCol = new Color(1f, 0.78f, 0.18f);
                _distanceText.text = $"AVALANCHE: {Mathf.RoundToInt(dist)}m";
                _dangerBg.color = new Color(0.18f, 0.12f, 0.04f, 0.88f);
            }
            else
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 12f);
                dangerCol = Color.Lerp(new Color(1f, 0.24f, 0.20f), Color.white, pulse * 0.45f);
                _distanceText.text = st == AvalancheState.Engulfed ? "BURIED!" : $"DANGER! AVALANCHE: {Mathf.RoundToInt(dist)}m";
                _dangerBg.color = new Color(Mathf.Lerp(0.35f, 0.62f, pulse), 0.06f, 0.08f, 0.92f);
            }
            _distanceText.color = dangerCol;

            float pFrac = Mathf.Clamp01(_director.DistanceCovered / MountainCourse.FinishZ);
            float wFrac = Mathf.Clamp01(_director.AvalancheZ / MountainCourse.FinishZ);
            _playerMarker.anchoredPosition = new Vector2(pFrac * _trackWidth, 0f);
            _waveMarker.anchoredPosition = new Vector2(wFrac * _trackWidth, 0f);

            if (st == AvalancheState.Countdown)
            {
                _bannerText.text = "AVALANCHE TRIGGERED! GO!";
            }
            else if (st == AvalancheState.Engulfed)
            {
                _outcomeBg.color = new Color(0.24f, 0.06f, 0.08f, 0.93f);
                _outcomeTitle.color = new Color(1f, 0.34f, 0.28f);
                _outcomeTitle.text = "BURIED BY THE AVALANCHE";
                _outcomeDetail.text = $"Distance: {Mathf.RoundToInt(_director.DistanceCovered)}m / {Mathf.RoundToInt(MountainCourse.FinishZ)}m   |   Rivals Swallowed: {_director.RivalsSwallowed}";
                _retryBtnText.text = "RETRY [V]";
            }
            else if (st == AvalancheState.Escaped)
            {
                _outcomeBg.color = new Color(0.05f, 0.16f, 0.26f, 0.93f);
                _outcomeTitle.color = new Color(1f, 0.88f, 0.24f);
                _outcomeTitle.text = "ESCAPED THE AVALANCHE!";
                _outcomeDetail.text = $"Time: {_director.RunElapsed:F1}s   |   Closest Margin: {_director.ClosestMargin:F1}m   |   Rivals Swallowed: {_director.RivalsSwallowed}";
                _retryBtnText.text = "PLAY AGAIN [V]";
            }
        }

        private static GameObject MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static Text MakeText(Transform parent, string name, string content, Font font, int fontSize, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
