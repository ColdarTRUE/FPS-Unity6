using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FPS.Systems.Audio;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Czytelny panel napisów komentatora (subtitles) w dolnej części ekranu (nad hotbarem, poniżej celownika).
    /// Synchronizuje się z ArenaAnnouncer i natychmiast reaguje na zmiany ustawień w Opcjach
    /// (włącz/wyłącz, rozmiar Małe/Średnie/Duże, półprzezroczyste tło + obrys tekstu).
    /// </summary>
    public class AnnouncerSubtitlesUI : MonoBehaviour
    {
        [Header("Pozycja i animacja")]
        [SerializeField] private float bottomOffsetY = 148f;
        [SerializeField] private float maxBoxWidth = 880f;
        [SerializeField] private float fadeSpeed = 8f;

        private RectTransform _containerRt;
        private CanvasGroup _canvasGroup;
        private Image _backgroundImage;
        private Image _accentBarImage;
        private TMP_Text _subtitleText;
        private LayoutElement _textLayoutElement;

        private string _activeText = string.Empty;
        private float _hideAtUnscaledTime = -1f;
        private bool _isShowing;

        private void Awake()
        {
            BuildSubtitleUI();
            ApplySubtitleSettings();
        }

        private void OnEnable()
        {
            ArenaAnnouncer.OnSubtitleTriggered += HandleSubtitleTriggered;
            ArenaAnnouncer.OnSubtitleCleared += HandleSubtitleCleared;
            PlayerProgression.OnSubtitleSettingsChanged += ApplySubtitleSettings;
            ApplySubtitleSettings();
        }

        private void OnDisable()
        {
            ArenaAnnouncer.OnSubtitleTriggered -= HandleSubtitleTriggered;
            ArenaAnnouncer.OnSubtitleCleared -= HandleSubtitleCleared;
            PlayerProgression.OnSubtitleSettingsChanged -= ApplySubtitleSettings;
        }

        private void Update()
        {
            bool announcerPaused = PauseOptionsOverlayUI.IsPauseOpen
                || (ArenaAnnouncer.Instance != null && ArenaAnnouncer.Instance.IsPausedByMenu);

            if (announcerPaused)
            {
                if (_isShowing && _hideAtUnscaledTime > 0f)
                    _hideAtUnscaledTime += Time.unscaledDeltaTime;
            }
            else if (_isShowing && _hideAtUnscaledTime > 0f && Time.unscaledTime >= _hideAtUnscaledTime)
            {
                _isShowing = false;
            }

            float targetAlpha = (_isShowing && PlayerProgression.SubtitlesEnabled && !string.IsNullOrEmpty(_activeText)) ? 1f : 0f;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * fadeSpeed);
            }
        }

        private void HandleSubtitleTriggered(string text, float durationSeconds)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                HandleSubtitleCleared();
                return;
            }

            _activeText = text;
            if (_subtitleText != null)
                _subtitleText.text = text;

            _hideAtUnscaledTime = Time.unscaledTime + Mathf.Max(1.6f, durationSeconds + 0.35f);
            _isShowing = true;

            ApplySubtitleSettings();
            if (_containerRt != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(_containerRt);
        }

        private void HandleSubtitleCleared()
        {
            _isShowing = false;
            _hideAtUnscaledTime = -1f;
        }

        public void ApplySubtitleSettings()
        {
            bool enabled = PlayerProgression.SubtitlesEnabled;
            bool bgEnabled = PlayerProgression.SubtitleBackgroundEnabled;
            float fontSize = PlayerProgression.GetSubtitleFontSize();

            if (_subtitleText != null)
            {
                _subtitleText.fontSize = fontSize;
                // Gdy tło jest wyłączone, wzmacniamy ciemny obrys tekstu dla zachowania wysokiej czytelności
                _subtitleText.outlineWidth = bgEnabled ? 0.14f : 0.28f;
                _subtitleText.outlineColor = new Color32(0, 0, 0, 235);
            }

            if (_backgroundImage != null)
            {
                _backgroundImage.color = bgEnabled
                    ? new Color(0.04f, 0.05f, 0.08f, 0.78f)
                    : new Color(0f, 0f, 0f, 0f);
            }

            if (_accentBarImage != null)
            {
                _accentBarImage.gameObject.SetActive(bgEnabled);
            }

            if (_textLayoutElement != null)
            {
                float widthLimit = PlayerProgression.SubtitleSizePreset == 2 ? maxBoxWidth + 140f : maxBoxWidth;
                _textLayoutElement.preferredWidth = -1f;
                if (_subtitleText != null)
                {
                    float pref = _subtitleText.GetPreferredValues(_activeText, widthLimit, 200f).x;
                    _textLayoutElement.preferredWidth = Mathf.Min(Mathf.Max(220f, pref + 10f), widthLimit);
                }
            }

            if (!enabled && _canvasGroup != null)
                _canvasGroup.alpha = 0f;

            if (_containerRt != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(_containerRt);
        }

        private void BuildSubtitleUI()
        {
            if (_containerRt != null)
                return;

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            GameObject box = new GameObject("AnnouncerSubtitlesBox", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            box.transform.SetParent(transform, false);

            _containerRt = box.GetComponent<RectTransform>();
            _containerRt.anchorMin = new Vector2(0.5f, 0f);
            _containerRt.anchorMax = new Vector2(0.5f, 0f);
            _containerRt.pivot = new Vector2(0.5f, 0f);
            _containerRt.anchoredPosition = new Vector2(0f, bottomOffsetY);

            _canvasGroup = box.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            _backgroundImage = box.GetComponent<Image>();
            _backgroundImage.color = new Color(0.04f, 0.05f, 0.08f, 0.78f);
            _backgroundImage.raycastTarget = false;

            HorizontalLayoutGroup hlg = box.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 24, 12, 12);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = box.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Złoty pasek akcentu komentatora areny po lewej stronie
            GameObject accent = new GameObject("AccentBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            accent.transform.SetParent(box.transform, false);
            _accentBarImage = accent.GetComponent<Image>();
            _accentBarImage.color = new Color(1.0f, 0.78f, 0.25f, 0.92f);
            _accentBarImage.raycastTarget = false;
            LayoutElement accentLe = accent.GetComponent<LayoutElement>();
            accentLe.minWidth = 5f;
            accentLe.preferredWidth = 5f;
            accentLe.minHeight = 28f;
            accentLe.flexibleHeight = 1f;

            // Tekst napisu
            GameObject textObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            textObj.transform.SetParent(box.transform, false);
            _subtitleText = textObj.GetComponent<TextMeshProUGUI>();
            _subtitleText.font = font;
            _subtitleText.text = string.Empty;
            _subtitleText.fontSize = PlayerProgression.GetSubtitleFontSize();
            _subtitleText.fontStyle = FontStyles.Bold;
            _subtitleText.color = new Color(0.98f, 0.97f, 0.92f, 1f);
            _subtitleText.alignment = TextAlignmentOptions.Center;
            _subtitleText.textWrappingMode = TextWrappingModes.Normal;
            _subtitleText.raycastTarget = false;

            _textLayoutElement = textObj.GetComponent<LayoutElement>();
            _textLayoutElement.minWidth = 220f;
            _textLayoutElement.preferredWidth = 640f;
        }

        // Pomocnicze właściwości do weryfikacji w testach
        public string ActiveText => _activeText;
        public bool IsShowing => _isShowing;
        public float CurrentFontSize => _subtitleText != null ? _subtitleText.fontSize : 0f;
        public float CurrentBackgroundAlpha => _backgroundImage != null ? _backgroundImage.color.a : 0f;
    }
}
