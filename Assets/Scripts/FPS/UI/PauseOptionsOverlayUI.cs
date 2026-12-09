using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Menu pauzy / Opcji (klawisz ESC) na scenie SampleScene z suwakiem głośności
    /// oraz sekcją CHEATY (God Mode zsynchronizowany z klawiszem B + Odblokuj INFINITY).
    /// </summary>
    public class PauseOptionsOverlayUI : MonoBehaviour
    {
        public static bool IsPauseOpen { get; private set; }

        private PlayerStats _playerStats;
        private WeaponHotbarController _hotbarController;
        private PlayerInteractor _playerInteractor;

        private GameObject _panelRoot;
        private Slider _volumeSlider;
        private TMP_Text _volumeLabel;
        private Slider _announcerVolumeSlider;
        private TMP_Text _announcerVolumeLabel;
        private Button _godModeBtn;
        private TMP_Text _godModeLabel;
        private Button _infinityBtn;
        private TMP_Text _infinityLabel;
        private Button _subtitlesToggleBtn;
        private TMP_Text _subtitlesToggleLabel;
        private Button _subtitleBgBtn;
        private TMP_Text _subtitleBgLabel;
        private Button _subtitleSizeBtn;
        private TMP_Text _subtitleSizeLabel;

        private void Awake()
        {
            _playerStats = FindAnyObjectByType<PlayerStats>();
            _hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            _playerInteractor = FindAnyObjectByType<PlayerInteractor>();
            IsPauseOpen = false;
            BuildPauseUI();
        }

        private void OnEnable()
        {
            PlayerProgression.OnCheatsChanged += RefreshCheatsUI;
            PlayerProgression.OnSubtitleSettingsChanged += RefreshSubtitlesUI;
        }

        private void OnDisable()
        {
            PlayerProgression.OnCheatsChanged -= RefreshCheatsUI;
            PlayerProgression.OnSubtitleSettingsChanged -= RefreshSubtitlesUI;
            if (IsPauseOpen)
                SetPauseOpen(false);
        }

        private void OnDestroy()
        {
            IsPauseOpen = false;
        }

        private void Update()
        {
            if (_playerStats != null && _playerStats.IsDead)
            {
                if (IsPauseOpen) SetPauseOpen(false);
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame)
                return;

            // Nie otwieramy pauzy, gdy aktywny jest podgląd pułapki, TAB, panel debugowania (F1) lub ekran ulepszeń
            if (!IsPauseOpen)
            {
                if (DebugModeOverlayUI.IsMenuOpen) return;
                if (UpgradeManager.IsUpgradeScreenOpen) return;
                if (_hotbarController != null && _hotbarController.IsInventoryMenuOpen) return;
                if (_playerInteractor != null && _playerInteractor.IsPlacementPreviewActive) return;
            }

            SetPauseOpen(!IsPauseOpen);
        }

        public void SetPauseOpen(bool open)
        {
            IsPauseOpen = open;
            if (_panelRoot != null)
            {
                _panelRoot.transform.SetAsLastSibling();
                _panelRoot.SetActive(open);
            }

            Time.timeScale = open ? 0f : 1f;
            FPS.Systems.Audio.ArenaAnnouncer.SetGamePaused(open);
            if (_playerStats != null)
                _playerStats.SetPlayerControlState(!open);
            else
            {
                Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = open;
            }

            if (open)
            {
                if (_volumeSlider != null)
                    _volumeSlider.SetValueWithoutNotify(PlayerProgression.MasterVolume);
                UpdateVolumeText(PlayerProgression.MasterVolume);
                if (_announcerVolumeSlider != null)
                    _announcerVolumeSlider.SetValueWithoutNotify(PlayerProgression.AnnouncerVolume);
                UpdateAnnouncerVolumeText(PlayerProgression.AnnouncerVolume);
                RefreshSubtitlesUI();
                RefreshCheatsUI();
            }
        }

        private void RefreshCheatsUI()
        {
            if (_godModeBtn != null)
            {
                bool on = PlayerProgression.DebugModeEnabled;
                Image img = _godModeBtn.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.16f, 0.56f, 0.30f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_godModeLabel != null)
                    _godModeLabel.text = $"Tryb debugowania (F1): {(on ? "WŁĄCZONY" : "WYŁĄCZONY")}";
            }

            if (_infinityBtn != null)
            {
                bool on = PlayerProgression.CheatUnlockInfinity;
                Image img = _infinityBtn.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.46f, 0.22f, 0.68f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_infinityLabel != null)
                    _infinityLabel.text = $"Odblokuj INFINITY: {(on ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }
        }

        private void RefreshSubtitlesUI()
        {
            if (_subtitlesToggleBtn != null)
            {
                bool on = PlayerProgression.SubtitlesEnabled;
                Image img = _subtitlesToggleBtn.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.16f, 0.50f, 0.32f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_subtitlesToggleLabel != null)
                    _subtitlesToggleLabel.text = $"Napisy: {(on ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }

            if (_subtitleBgBtn != null)
            {
                bool bgOn = PlayerProgression.SubtitleBackgroundEnabled;
                Image img = _subtitleBgBtn.GetComponent<Image>();
                if (img != null) img.color = bgOn ? new Color(0.18f, 0.40f, 0.56f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_subtitleBgLabel != null)
                    _subtitleBgLabel.text = $"Tło: {(bgOn ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }

            if (_subtitleSizeLabel != null)
                _subtitleSizeLabel.text = $"Rozmiar napisów: {PlayerProgression.GetSubtitleSizeLabel()}";
        }

        private void UpdateVolumeText(float v)
        {
            if (_volumeLabel != null)
                _volumeLabel.text = $"Głośność: {Mathf.RoundToInt(Mathf.Clamp01(v) * 100f)}%";
        }

        private void UpdateAnnouncerVolumeText(float v)
        {
            if (_announcerVolumeLabel != null)
                _announcerVolumeLabel.text = $"Głośność komentatora: {Mathf.RoundToInt(Mathf.Clamp01(v) * 100f)}%";
        }

        private void BuildPauseUI()
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            _panelRoot = new GameObject("PauseOptionsOverlay", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(transform, false);
            RectTransform rootRt = _panelRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = new Color(0.03f, 0.04f, 0.07f, 0.80f);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_panelRoot.transform, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(500f, 640f);
            card.GetComponent<Image>().color = new Color(0.09f, 0.11f, 0.16f, 0.97f);

            CreateLabel(card.transform, "Title", "PAUZA / OPCJE", 26f, FontStyles.Bold, Color.white, new Vector2(0f, 280f), new Vector2(420f, 38f), font);

            _volumeLabel = CreateLabel(card.transform, "VolumeLabel", "Głośność: 100%", 17f, FontStyles.Normal, Color.white, new Vector2(0f, 232f), new Vector2(380f, 26f), font);
            _volumeSlider = CreateSimpleSlider(card.transform, new Vector2(0f, 200f), new Vector2(380f, 24f));
            _volumeSlider.SetValueWithoutNotify(PlayerProgression.MasterVolume);
            _volumeSlider.onValueChanged.AddListener(val =>
            {
                PlayerProgression.MasterVolume = val;
                UpdateVolumeText(val);
            });

            _announcerVolumeLabel = CreateLabel(card.transform, "AnnouncerVolumeLabel", "Głośność komentatora: 100%", 17f, FontStyles.Normal, Color.white, new Vector2(0f, 158f), new Vector2(380f, 26f), font);
            _announcerVolumeSlider = CreateSimpleSlider(card.transform, new Vector2(0f, 126f), new Vector2(380f, 24f));
            _announcerVolumeSlider.SetValueWithoutNotify(PlayerProgression.AnnouncerVolume);
            _announcerVolumeSlider.onValueChanged.AddListener(val =>
            {
                PlayerProgression.AnnouncerVolume = val;
                UpdateAnnouncerVolumeText(val);
            });
            UpdateAnnouncerVolumeText(PlayerProgression.AnnouncerVolume);

            CreateLabel(card.transform, "SubtitlesHeader", "— NAPISY KOMENTATORA —", 17f, FontStyles.Bold, new Color(0.62f, 0.86f, 1f, 1f), new Vector2(0f, 80f), new Vector2(400f, 24f), font);

            _subtitlesToggleBtn = CreateButton(card.transform, "SubtitlesToggleBtn", "Napisy: WŁĄCZONE", new Vector2(-104f, 38f), new Vector2(196f, 38f), new Color(0.16f, 0.50f, 0.32f, 1f), font, out _subtitlesToggleLabel);
            _subtitlesToggleBtn.onClick.AddListener(() =>
            {
                PlayerProgression.SubtitlesEnabled = !PlayerProgression.SubtitlesEnabled;
                RefreshSubtitlesUI();
            });

            _subtitleBgBtn = CreateButton(card.transform, "SubtitleBgBtn", "Tło: WŁĄCZONE", new Vector2(104f, 38f), new Vector2(196f, 38f), new Color(0.18f, 0.40f, 0.56f, 1f), font, out _subtitleBgLabel);
            _subtitleBgBtn.onClick.AddListener(() =>
            {
                PlayerProgression.SubtitleBackgroundEnabled = !PlayerProgression.SubtitleBackgroundEnabled;
                RefreshSubtitlesUI();
            });

            _subtitleSizeBtn = CreateButton(card.transform, "SubtitleSizeBtn", "Rozmiar napisów: ŚREDNIE", new Vector2(0f, -10f), new Vector2(404f, 38f), new Color(0.24f, 0.28f, 0.36f, 1f), font, out _subtitleSizeLabel);
            _subtitleSizeBtn.onClick.AddListener(() =>
            {
                PlayerProgression.SubtitleSizePreset = (PlayerProgression.SubtitleSizePreset + 1) % 3;
                RefreshSubtitlesUI();
            });

            CreateLabel(card.transform, "CheatsHeader", "— CHEATY —", 17f, FontStyles.Bold, new Color(1f, 0.80f, 0.30f, 1f), new Vector2(0f, -58f), new Vector2(400f, 24f), font);

            _godModeBtn = CreateButton(card.transform, "GodModeBtn", "Tryb debugowania (F1): WYŁĄCZONY", new Vector2(0f, -100f), new Vector2(404f, 40f), new Color(0.22f, 0.25f, 0.32f, 1f), font, out _godModeLabel);
            _godModeBtn.onClick.AddListener(() =>
            {
                PlayerProgression.DebugModeEnabled = !PlayerProgression.DebugModeEnabled;
                RefreshCheatsUI();
            });

            _infinityBtn = CreateButton(card.transform, "InfinityBtn", "Odblokuj INFINITY: WYŁĄCZONE", new Vector2(0f, -150f), new Vector2(404f, 40f), new Color(0.22f, 0.25f, 0.32f, 1f), font, out _infinityLabel);
            _infinityBtn.onClick.AddListener(() =>
            {
                PlayerProgression.CheatUnlockInfinity = !PlayerProgression.CheatUnlockInfinity;
                RefreshCheatsUI();
            });

            Button resumeBtn = CreateButton(card.transform, "ResumeBtn", "WZNÓW GRĘ", new Vector2(-102f, -246f), new Vector2(190f, 46f), new Color(0.16f, 0.48f, 0.28f, 1f), font, out _);
            resumeBtn.onClick.AddListener(() => SetPauseOpen(false));

            Button menuBtn = CreateButton(card.transform, "MainMenuBtn", "MENU GŁÓWNE", new Vector2(102f, -246f), new Vector2(190f, 46f), new Color(0.42f, 0.18f, 0.18f, 1f), font, out _);
            menuBtn.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                IsPauseOpen = false;
                FPS.Systems.Audio.ArenaAnnouncer.StopAndClearAll();
                SceneManager.LoadScene("MainMenu");
            });

            _panelRoot.SetActive(false);
        }

        private static TMP_Text CreateLabel(Transform parent, string name, string text, float size, FontStyles style, Color col, Vector2 pos, Vector2 sizeDelta, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            TMP_Text t = go.GetComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            return t;
        }

        private static Button CreateButton(Transform parent, string name, string text, Vector2 pos, Vector2 sizeDelta, Color bg, TMP_FontAsset font, out TMP_Text label)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bg;
            Button btn = go.GetComponent<Button>();
            label = CreateLabel(go.transform, "Label", text, 17f, FontStyles.Bold, Color.white, Vector2.zero, sizeDelta, font);
            return btn;
        }

        private static Slider CreateSimpleSlider(Transform parent, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject("VolumeSlider", typeof(RectTransform), typeof(Image), typeof(Slider));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = new Color(0.18f, 0.22f, 0.28f, 1f);

            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
            faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = new Color(0.28f, 0.72f, 0.96f, 1f);

            Slider s = go.GetComponent<Slider>();
            s.minValue = 0f;
            s.maxValue = 1f;
            s.fillRect = fRt;
            s.targetGraphic = go.GetComponent<Image>();
            return s;
        }
    }
}
