using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlpineShred
{
    /// <summary>
    /// Responsive iPhone/Android landscape touch controls & slanted SSX-style arcade HUD:
    /// - Left thumb steer pad (carve / air spin)
    /// - Right thumb Jump/Grab, Shove L/R, and glowing UBER TRICK button
    /// - Top slanted HUD: Speed (MPH), Race Place (1st/6), Score & Combo, T-R-I-C-K-Y segmented bar, Trick Banner
    /// </summary>
    public class MobileTouchHUD : MonoBehaviour
    {
        [Header("Gameplay References")]
        public SnowboardController player;
        public UberTrickSystem uberSystem;

        [Header("HUD Text Elements")]
        public Text speedText;
        public Text placeText;
        public Text scoreText;
        public Text trickBannerText;
        public Text trickyLettersText;
        public Image trickyFillImage;
        public Image grindBalanceMarker;
        public GameObject grindBarRoot;
        public Button uberButton;
        public Image uberButtonBg;

        private float _bannerTimer;
        private int _touchSteerDir;
        private bool _arcadePopupsActive;
        private float _hudRefresh;
        private int _lastSpeedMph = int.MinValue;
        private int _lastRank = int.MinValue;
        private int _lastScore = int.MinValue;
        private int _lastCombo = int.MinValue;
        private int _lastLit = int.MinValue;
        private bool _lastUberReady;

        private void Start()
        {
            _arcadePopupsActive = FindObjectOfType<TrickPopupHUD>() != null;
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = false;
                EventSystem.current.SetSelectedGameObject(null);
            }
            EnsureBoostButton();
            EnsureBoostLabel();
            EnsureFillButton();
            if (player != null)
            {
                player.OnTrickLanded += HandleTrickLanded;
                player.OnWipeout += HandleWipeout;
                player.OnRaceFinished += HandleRaceFinished;
            }
            if (uberSystem != null)
            {
                uberSystem.OnSandboxHint += HandleSandboxHint;
                uberSystem.OnUberReady += HandleUberReady;
                uberSystem.OnUberStarted += name =>
                {
                    if (!_arcadePopupsActive) ShowBanner($"UBER TRICK: {name}!", 2.2f);
                };
            }
            if (trickBannerText != null) trickBannerText.text = "DROP IN! CARVE & HIT KICKERS!";
            _bannerTimer = 2.5f;
        }

        private void Update()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.MobileTouchHud);
            UpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.MobileTouchHud);
        }

        private void UpdateBody()
        {
            if (player == null) return;

            player.touchSteerInput = _touchSteerDir;

            _hudRefresh += Time.unscaledDeltaTime;
            bool refreshText = _hudRefresh >= 0.1f;
            if (refreshText) _hudRefresh = 0f;

            if (refreshText && speedText != null)
            {
                int mph = Mathf.RoundToInt(player.CurrentSpeedMph);
                if (mph != _lastSpeedMph)
                {
                    _lastSpeedMph = mph;
                    speedText.text = mph + " MPH";
                }
            }

            if (refreshText && placeText != null)
            {
                int rank = PackRivalAI.ComputePlayerRank(player.DistanceDownSlope);
                if (rank != _lastRank)
                {
                    _lastRank = rank;
                    string suffix = rank == 1 ? "ST" : (rank == 2 ? "ND" : (rank == 3 ? "RD" : "TH"));
                    placeText.text = rank + suffix + " / " + (PackRivalAI.ActiveRivals.Count + 1);
                }
            }

            if (refreshText && scoreText != null)
            {
                if (player.TotalScore != _lastScore || player.ComboMultiplier != _lastCombo)
                {
                    _lastScore = player.TotalScore;
                    _lastCombo = player.ComboMultiplier;
                    scoreText.text = player.TotalScore.ToString("N0") + "  x" + player.ComboMultiplier;
                }
            }

            if (uberSystem != null)
            {
                if (trickyFillImage != null)
                {
                    trickyFillImage.fillAmount = player.IsBoosting
                        ? uberSystem.MeterNormalized
                        : uberSystem.PendingNormalized;
                    float meter = uberSystem.MeterNormalized;
                    if (uberSystem.MeterFlash > 0f && Mathf.PingPong(Time.time * 10f, 1f) > 0.5f)
                    {
                        trickyFillImage.color = Color.white;
                    }
                    else if (meter >= 0.70f) trickyFillImage.color = new Color(0.95f, 0.22f, 0.18f, 0.95f);
                    else if (meter >= 0.40f) trickyFillImage.color = new Color(1f, 0.55f, 0.12f, 0.95f);
                    else trickyFillImage.color = new Color(0.95f, 0.86f, 0.18f, 0.95f);
                }
                if (refreshText && trickyLettersText != null)
                {
                    int lit = uberSystem.FilledSegments;
                    if (lit != _lastLit)
                    {
                        _lastLit = lit;
                        trickyLettersText.text = lit >= 6 ? "★ TRICKY READY! ★" : TrickyLetters(lit);
                    }
                }
                if (uberButton != null)
                {
                    uberButton.interactable = true;
                    _lastUberReady = uberSystem.IsUberReady;
                }
                if (uberButtonBg != null)
                {
                    uberButtonBg.color = uberSystem.IsUberReady
                        ? Color.Lerp(new Color(0.05f, 0.9f, 1f), new Color(1f, 0.35f, 0.05f), Mathf.PingPong(Time.time * 4f, 1f))
                        : new Color(0.16f, 0.20f, 0.28f, 0.65f);
                }
            }

            if (grindBarRoot != null)
            {
                grindBarRoot.SetActive(player.IsGrinding);
                if (player.IsGrinding && grindBalanceMarker != null)
                {
                    grindBalanceMarker.rectTransform.anchoredPosition = new Vector2(player.GrindBalance * 110f, 0f);
                }
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.deltaTime;
                if (_bannerTimer <= 0f && trickBannerText != null)
                {
                    trickBannerText.text = "";
                }
            }
        }

        private void HandleTrickLanded(string trickName, int pts, float _)
        {
            if (_arcadePopupsActive) return;
            ShowBanner($"{trickName}  +{pts:N0}!", 2.0f);
        }

        private void HandleWipeout(string msg)
        {
            if (_arcadePopupsActive) return;
            ShowBanner(msg, 1.6f);
        }

        private void HandleRaceFinished(float timeSec)
        {
            int rank = PackRivalAI.ComputePlayerRank(player.DistanceDownSlope);
            ShowBanner($"FINISH! #{rank}  |  {timeSec:0.0}s  |  SCORE {player.TotalScore:N0}", 10f);
        }

        private void HandleSandboxHint(string msg)
        {
            ShowBanner(msg, 1.6f);
        }

        private void HandleUberReady()
        {
            ShowBanner("UBER READY  →  meter", 1.8f);
        }

        private void ShowBanner(string msg, float duration)
        {
            if (trickBannerText != null) trickBannerText.text = msg;
            _bannerTimer = duration;
        }

        private static string TrickyLetters(int lit)
        {
            const string word = "TRICKY";
            char[] chars = { '·', '·', '·', '·', '·', '·' };
            int count = Mathf.Clamp(lit, 0, 6);
            for (int i = 0; i < count; i++) chars[i] = word[i];
            return new string(chars);
        }

        // Touch Button Callbacks
        public void SetSteerLeft(bool held) => _touchSteerDir = held ? -1 : (_touchSteerDir == -1 ? 0 : _touchSteerDir);
        public void SetSteerRight(bool held) => _touchSteerDir = held ? 1 : (_touchSteerDir == 1 ? 0 : _touchSteerDir);
        public void SetJumpHeld(bool held) { if (player != null) player.touchJumpHeld = held; }
        public void SetBoostHeld(bool held) { if (player != null) player.touchBoostHeld = held; }
        public void PressShoveLeft() { if (player != null) player.TriggerShove(-1); }
        public void PressShoveRight() { if (player != null) player.TriggerShove(1); }
        public void PressUberTrick() { if (uberSystem != null) uberSystem.TryTriggerUberTrick(); }
        public void PressFillMeter() { if (uberSystem != null) uberSystem.FillMeterForSandbox(); }

        /// <summary>
        /// Builds the complete iPhone-ready HUD Canvas programmatically so the scene works out-of-the-box.
        /// </summary>
        public static MobileTouchHUD CreateDefaultHUD(SnowboardController ctrl, UberTrickSystem uber)
        {
            GameObject canvasObj = new GameObject("TrickyLines_MobileHUD");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            MobileTouchHUD hud = canvasObj.AddComponent<MobileTouchHUD>();
            hud.player = ctrl;
            hud.uberSystem = uber;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Top-Left: Place & Speed
            hud.placeText = MakeLabel(canvasObj.transform, "PlaceText", "1ST / 6", font, 46, new Vector2(0f, 1f), new Vector2(36, -30), new Vector2(300, 64), new Color(0.05f, 0.92f, 1f), TextAnchor.MiddleLeft);
            hud.speedText = MakeLabel(canvasObj.transform, "SpeedText", "0 MPH", font, 34, new Vector2(0f, 1f), new Vector2(36, -92), new Vector2(300, 48), Color.white, TextAnchor.MiddleLeft);

            // Top-Right: Score & Segmented TRICKY Bar
            hud.scoreText = MakeLabel(canvasObj.transform, "ScoreText", "0  x1", font, 42, new Vector2(1f, 1f), new Vector2(-36, -30), new Vector2(460, 60), Color.white, TextAnchor.MiddleRight);

            GameObject barBgObj = MakePanel(canvasObj.transform, "TrickyBarBg", new Vector2(1f, 1f), new Vector2(-36, -100), new Vector2(380, 34), new Color(0.08f, 0.11f, 0.18f, 0.85f));
            GameObject barFillObj = MakePanel(barBgObj.transform, "TrickyBarFill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(380, 34), new Color(0.05f, 0.88f, 1f, 0.95f));
            Image fillImg = barFillObj.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            hud.trickyFillImage = fillImg;

            hud.trickyLettersText = MakeLabel(barBgObj.transform, "TrickyLetters", "······", font, 24, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380, 34), Color.white, TextAnchor.MiddleCenter);
            MakeLabel(canvasObj.transform, "BoostMeterLabel", "BOOST", font, 22, new Vector2(1f, 1f), new Vector2(-36, -78), new Vector2(380, 28), new Color(1f, 0.86f, 0.2f), TextAnchor.MiddleRight);

            // Center-Top: Live Trick Banner
            hud.trickBannerText = MakeLabel(canvasObj.transform, "TrickBanner", "", font, 44, new Vector2(0.5f, 1f), new Vector2(0f, -155f), new Vector2(1100, 68), new Color(1f, 0.85f, 0.15f), TextAnchor.MiddleCenter);

            // Center: Grind Balance Bar (hidden unless grinding)
            GameObject grindRoot = MakePanel(canvasObj.transform, "GrindBalanceBar", new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(240, 20), new Color(0.1f, 0.12f, 0.18f, 0.85f));
            GameObject marker = MakePanel(grindRoot.transform, "BalanceMarker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 32), new Color(0.05f, 0.92f, 1f, 1f));
            hud.grindBarRoot = grindRoot;
            hud.grindBalanceMarker = marker.GetComponent<Image>();
            grindRoot.SetActive(false);

            // Bottom-Left: Thumb Steer Buttons (LEFT / RIGHT)
            MakeHoldButton(canvasObj.transform, "BtnSteerLeft", "◀ CARVE", font, new Vector2(0f, 0f), new Vector2(54, 54), new Vector2(190, 140), new Color(0.08f, 0.14f, 0.24f, 0.72f), hud.SetSteerLeft);
            MakeHoldButton(canvasObj.transform, "BtnSteerRight", "CARVE ▶", font, new Vector2(0f, 0f), new Vector2(268, 54), new Vector2(190, 140), new Color(0.08f, 0.14f, 0.24f, 0.72f), hud.SetSteerRight);

            // Bottom-Right: JUMP/GRAB, SHOVE L/R, and UBER TRICK
            MakeHoldButton(canvasObj.transform, "BtnJumpGrab", "JUMP /\nGRAB", font, new Vector2(1f, 0f), new Vector2(-54, 54), new Vector2(220, 150), new Color(0.05f, 0.65f, 0.88f, 0.82f), hud.SetJumpHeld);
            MakeHoldButton(canvasObj.transform, "BtnBoost", "BOOST", font, new Vector2(1f, 0f), new Vector2(-54, 320), new Vector2(220, 72), new Color(0.95f, 0.55f, 0.08f, 0.86f), hud.SetBoostHeld);
            MakeClickButton(canvasObj.transform, "BtnShoveL", "SHOVE L", font, new Vector2(1f, 0f), new Vector2(-300, 54), new Vector2(145, 78), new Color(0.88f, 0.34f, 0.10f, 0.82f), hud.PressShoveLeft);
            MakeClickButton(canvasObj.transform, "BtnShoveR", "SHOVE R", font, new Vector2(1f, 0f), new Vector2(-300, 148), new Vector2(145, 78), new Color(0.88f, 0.34f, 0.10f, 0.82f), hud.PressShoveRight);

            Button uberBtn = MakeClickButton(canvasObj.transform, "BtnUberTrick", "★ UBER ★", font, new Vector2(1f, 0f), new Vector2(-54, 224), new Vector2(220, 88), new Color(0.16f, 0.20f, 0.28f, 0.65f), hud.PressUberTrick);
            hud.uberButton = uberBtn;
            hud.uberButtonBg = uberBtn.GetComponent<Image>();

            return hud;
        }

        private static Text MakeLabel(Transform parent, string name, string text, Font font, int size, Vector2 anchor, Vector2 offset, Vector2 dims, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = dims;
            Text t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.BoldAndItalic;
            t.color = color;
            t.alignment = align;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
            ol.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static GameObject MakePanel(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 dims, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = dims;
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private void EnsureBoostButton()
        {
            if (transform.Find("BtnBoost") != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            MakeHoldButton(transform, "BtnBoost", "BOOST", font, new Vector2(1f, 0f), new Vector2(-54, 320), new Vector2(220, 72), new Color(0.95f, 0.55f, 0.08f, 0.86f), SetBoostHeld);
        }

        private void EnsureBoostLabel()
        {
            if (transform.Find("BoostMeterLabel") != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            MakeLabel(transform, "BoostMeterLabel", "BOOST", font, 22, new Vector2(1f, 1f), new Vector2(-36, -78), new Vector2(380, 28), new Color(1f, 0.86f, 0.2f), TextAnchor.MiddleRight);
        }

        private void EnsureFillButton()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;
            if (transform.Find("BtnFillMeter") != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            MakeClickButton(transform, "BtnFillMeter", "FILL", font, new Vector2(1f, 0f), new Vector2(-300, 240), new Vector2(145, 64), new Color(0.2f, 0.75f, 0.35f, 0.88f), PressFillMeter);
        }

        private static Button MakeClickButton(Transform parent, string name, string label, Font font, Vector2 anchor, Vector2 offset, Vector2 dims, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = MakePanel(parent, name, anchor, offset, dims, bg);
            Button btn = go.AddComponent<Button>();
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(onClick);
            MakeLabel(go.transform, "Label", label, font, 26, new Vector2(0.5f, 0.5f), Vector2.zero, dims, Color.white, TextAnchor.MiddleCenter);
            return btn;
        }

        private static void MakeHoldButton(Transform parent, string name, string label, Font font, Vector2 anchor, Vector2 offset, Vector2 dims, Color bg, System.Action<bool> onState)
        {
            GameObject go = MakePanel(parent, name, anchor, offset, dims, bg);
            MakeLabel(go.transform, "Label", label, font, 28, new Vector2(0.5f, 0.5f), Vector2.zero, dims, Color.white, TextAnchor.MiddleCenter);

            EventTrigger et = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => onState(true));
            et.triggers.Add(down);

            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onState(false));
            et.triggers.Add(up);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onState(false));
            et.triggers.Add(exit);
        }
    }
}
