using UnityEngine;
using UnityEngine.UI;

namespace AlpineShred
{
    /// <summary>
    /// Bold SSX-style arcade trick callouts with pooled labels, scale-punch, float-up fade,
    /// and combo multiplier feedback. Lives on its own overlay so touch controls stay clear.
    /// </summary>
    public class TrickPopupHUD : MonoBehaviour
    {
        public SnowboardController player;
        public UberTrickSystem uberSystem;

        private const int PoolSize = 6;
        private readonly PopupSlot[] _pool = new PopupSlot[PoolSize];
        private Font _font;
        private bool _trickyAnnounced;
        private int _nextSlot;
        private Text _comboText;
        private float _comboTimer;
        private RectTransform _comboRect;

        private struct PopupSlot
        {
            public RectTransform rect;
            public Text text;
            public CanvasGroup group;
            public float age;
            public float duration;
            public Vector2 origin;
            public bool active;
        }

        public static TrickPopupHUD Create(SnowboardController controller, UberTrickSystem uber)
        {
            GameObject canvasObj = new GameObject("TrickyLines_TrickPopups");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = canvasObj.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            TrickPopupHUD hud = canvasObj.AddComponent<TrickPopupHUD>();
            hud.player = controller;
            hud.uberSystem = uber;
            hud.BuildPool();
            return hud;
        }

        private void Start()
        {
            if (_pool[0].text == null) BuildPool();
            if (player == null) player = FindObjectOfType<SnowboardController>();
            if (uberSystem == null && player != null) uberSystem = player.GetComponent<UberTrickSystem>();
            Bind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Bind()
        {
            if (player != null)
            {
                player.OnTrickLanded -= HandleTrickLanded;
                player.OnTrickLanded += HandleTrickLanded;
                player.OnGrabStarted -= HandleGrabStarted;
                player.OnGrabStarted += HandleGrabStarted;
                player.OnGrindStarted -= HandleGrindStarted;
                player.OnGrindStarted += HandleGrindStarted;
                player.OnWipeout -= HandleWipeout;
                player.OnWipeout += HandleWipeout;
                player.OnRaceFinished -= HandleRaceFinished;
                player.OnRaceFinished += HandleRaceFinished;
            }

            if (uberSystem != null)
            {
                uberSystem.OnUberStarted -= HandleUberStarted;
                uberSystem.OnUberStarted += HandleUberStarted;
                uberSystem.OnBoostStarted -= HandleBoostStarted;
                uberSystem.OnBoostStarted += HandleBoostStarted;
            }
        }

        private void Unbind()
        {
            if (player != null)
            {
                player.OnTrickLanded -= HandleTrickLanded;
                player.OnGrabStarted -= HandleGrabStarted;
                player.OnGrindStarted -= HandleGrindStarted;
                player.OnWipeout -= HandleWipeout;
                player.OnRaceFinished -= HandleRaceFinished;
            }

            if (uberSystem != null)
            {
                uberSystem.OnUberStarted -= HandleUberStarted;
                uberSystem.OnBoostStarted -= HandleBoostStarted;
            }
        }

        private void Update()
        {
            FrameTimingProbe.Begin(FrameTimingProbe.TrickPopupHud);
            UpdateBody();
            FrameTimingProbe.End(FrameTimingProbe.TrickPopupHud);
        }

        private void UpdateBody()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < PoolSize; i++)
            {
                if (!_pool[i].active) continue;
                _pool[i].age += dt;
                float t = Mathf.Clamp01(_pool[i].age / _pool[i].duration);
                float punch = t < 0.18f
                    ? Mathf.Lerp(0.42f, 1.22f, t / 0.18f)
                    : Mathf.Lerp(1.22f, 1.0f, Mathf.Clamp01((t - 0.18f) / 0.22f));
                _pool[i].rect.localScale = new Vector3(punch, punch, 1f);
                _pool[i].rect.anchoredPosition = _pool[i].origin + new Vector2(0f, t * 48f);
                _pool[i].group.alpha = t < 0.62f ? 1f : 1f - ((t - 0.62f) / 0.38f);

                if (t >= 1f)
                {
                    _pool[i].active = false;
                    _pool[i].group.alpha = 0f;
                    _pool[i].text.text = string.Empty;
                }
            }

            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 14f);
                if (_comboRect != null) _comboRect.localScale = new Vector3(pulse, pulse, 1f);
                if (_comboText != null)
                {
                    Color c = _comboText.color;
                    c.a = Mathf.Clamp01(_comboTimer / 0.35f);
                    _comboText.color = c;
                }
            }
            else if (_comboText != null && _comboText.color.a > 0f)
            {
                Color c = _comboText.color;
                c.a = 0f;
                _comboText.color = c;
            }

            if (uberSystem != null)
            {
                if (uberSystem.IsUberReady && !_trickyAnnounced)
                {
                    _trickyAnnounced = true;
                    ShowPopup("TRICKY!", new Color(1f, 0.86f, 0.18f), 1.35f);
                }
                else if (!uberSystem.IsUberReady && !uberSystem.IsUberActive)
                {
                    _trickyAnnounced = false;
                }
            }
        }

        private void HandleTrickLanded(string trickName, int pts, float _)
        {
            ShowPopup(FormatCallout(trickName, pts), ColorForTrick(trickName), 1.45f);
            if (player != null && player.ComboMultiplier > 2)
            {
                ShowCombo(player.ComboMultiplier - 1);
            }
        }

        private void HandleGrabStarted(string grabName)
        {
            ShowPopup(grabName + "!", new Color(0.2f, 0.95f, 1f), 0.85f);
        }

        private void HandleGrindStarted()
        {
            ShowPopup("RAIL GRIND!", new Color(1f, 0.55f, 0.12f), 1.05f);
        }

        private void HandleWipeout(string msg)
        {
            ShowPopup(string.IsNullOrEmpty(msg) ? "WIPEOUT!" : msg, new Color(1f, 0.28f, 0.32f), 1.2f);
        }

        private void HandleRaceFinished(float timeSec)
        {
            int rank = player != null ? PackRivalAI.ComputePlayerRank(player.DistanceDownSlope) : 1;
            ShowPopup("FINISH!  #" + rank, new Color(1f, 0.9f, 0.25f), 2.4f);
        }

        private void HandleBoostStarted()
        {
            ShowPopup("BOOST!", new Color(1f, 0.78f, 0.15f), 0.9f);
        }

        private void HandleUberStarted(string trickName)
        {
            string label = string.IsNullOrEmpty(trickName) ? "UBER SUPERMAN" : ("UBER " + ShortUberName(trickName));
            ShowPopup(label + "!", new Color(0.95f, 0.32f, 0.95f), 1.7f);
        }

        private void ShowCombo(int multiplier)
        {
            if (_comboText == null) return;
            _comboText.text = "COMBO  x" + multiplier;
            Color c = new Color(1f, 0.82f, 0.2f, 1f);
            _comboText.color = c;
            _comboTimer = 1.35f;
        }

        private void ShowPopup(string message, Color color, float duration)
        {
            int index = _nextSlot;
            _nextSlot = (_nextSlot + 1) % PoolSize;

            // Recycle the oldest slot if the chosen one is still animating.
            if (_pool[index].active)
            {
                float oldest = -1f;
                for (int i = 0; i < PoolSize; i++)
                {
                    if (_pool[i].age > oldest)
                    {
                        oldest = _pool[i].age;
                        index = i;
                    }
                }
            }

            _pool[index].active = true;
            _pool[index].age = 0f;
            _pool[index].duration = Mathf.Max(0.55f, duration);
            _pool[index].origin = PopupOriginAboveRider(index);
            _pool[index].text.text = message;
            _pool[index].text.color = color;
            _pool[index].group.alpha = 1f;
            _pool[index].rect.anchoredPosition = _pool[index].origin;
            _pool[index].rect.localScale = new Vector3(0.42f, 0.42f, 1f);
        }

        private Vector2 PopupOriginAboveRider(int index)
        {
            Vector2 fallback = new Vector2(0f, 150f - index * 10f);
            if (player == null) return fallback;
            Camera cam = Camera.main;
            if (cam == null) return fallback;
            Vector3 world = player.transform.position + Vector3.up * 2.35f;
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0.1f) return fallback;
            RectTransform canvasRect = transform as RectTransform;
            Vector2 local;
            if (canvasRect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local))
            {
                return fallback;
            }
            local.y += 36f - index * 8f;
            return local;
        }

        private static string FormatCallout(string trickName, int pts)
        {
            string label = trickName ?? "TRICK";
            string upper = label.ToUpperInvariant();
            if (upper.Contains("SHOVE")) label = "SHOVE KO!";
            else if (upper.Contains("GRIND")) label = "RAIL GRIND!";
            else if (upper.StartsWith("UBER")) label = "UBER " + ShortUberName(label.Substring(5).Trim());
            else if (upper.Contains("GRAB") && !upper.Contains(" ")) label = upper;
            return label + "  +" + pts.ToString("N0");
        }

        private static string ShortUberName(string trickName)
        {
            if (string.IsNullOrEmpty(trickName)) return "SUPERMAN";
            string upper = trickName.ToUpperInvariant();
            if (upper.Contains("SUPERMAN")) return "SUPERMAN";
            if (upper.Contains("HELICOPTER")) return "HELICOPTER";
            if (upper.Contains("METEOR")) return "METEOR";
            if (upper.Contains("SKY")) return "SKY-WALKER";
            return upper;
        }

        private static Color ColorForTrick(string trickName)
        {
            string upper = (trickName ?? string.Empty).ToUpperInvariant();
            if (upper.Contains("UBER")) return new Color(0.98f, 0.38f, 0.95f);
            if (upper.Contains("SHOVE")) return new Color(1f, 0.38f, 0.18f);
            if (upper.Contains("GRIND")) return new Color(1f, 0.62f, 0.12f);
            if (upper.Contains("FLIP") || upper.Contains("BACKFLIP")) return new Color(0.55f, 1f, 0.42f);
            return new Color(0.25f, 0.95f, 1f);
        }

        private void BuildPool()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = new GameObject("TrickPopup_" + i);
                go.transform.SetParent(transform, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(1100f, 92f);
                rt.anchoredPosition = new Vector2(-80f, 36f);

                CanvasGroup group = go.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.alpha = 0f;

                Text text = go.AddComponent<Text>();
                text.font = _font;
                text.fontSize = 58;
                text.fontStyle = FontStyle.BoldAndItalic;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;
                text.color = Color.white;
                text.text = string.Empty;

                Outline outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                outline.effectDistance = new Vector2(3f, -3f);

                _pool[i] = new PopupSlot
                {
                    rect = rt,
                    text = text,
                    group = group,
                    origin = new Vector2(-80f, 36f)
                };
            }

            GameObject comboObj = new GameObject("ComboCallout");
            comboObj.transform.SetParent(transform, false);
            _comboRect = comboObj.AddComponent<RectTransform>();
            _comboRect.anchorMin = _comboRect.anchorMax = _comboRect.pivot = new Vector2(0.5f, 0.5f);
            _comboRect.sizeDelta = new Vector2(520f, 54f);
            _comboRect.anchoredPosition = new Vector2(-80f, -8f);
            _comboText = comboObj.AddComponent<Text>();
            _comboText.font = _font;
            _comboText.fontSize = 34;
            _comboText.fontStyle = FontStyle.BoldAndItalic;
            _comboText.alignment = TextAnchor.MiddleCenter;
            _comboText.raycastTarget = false;
            _comboText.color = new Color(1f, 0.82f, 0.2f, 0f);
            Outline comboOutline = comboObj.AddComponent<Outline>();
            comboOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            comboOutline.effectDistance = new Vector2(2f, -2f);
        }
    }
}
