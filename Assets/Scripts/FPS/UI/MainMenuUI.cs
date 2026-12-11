using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Kontroler Menu Głównego (scena MainMenu):
    /// - Graj -> wybór trybu (Singleplayer ładuje SampleScene, Multiplayer klikalny bez logiki sieciowej)
    /// - Drzewko umiejętności -> zakładka UMIEJĘTNOŚCI (6 węzłów: Uniki 0/1, Zasięg pałki 0/5, Wytrzymałość pułapek 0/4,
    ///   Rozmiar pułapki podłogowej 0/5, Reroll 0/2, Ogłuszanie pałką 0/5) oraz zakładka INFINITY (od 20. poziomu)
    /// - Opcje -> suwak Głośności + "Autor: Coldar"
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Sceny Singleplayer (Arena / Duża Arena Roguelike / Otwarty Świat)")]
        [SerializeField] private string arenaSceneName = "SampleScene";
        [SerializeField] private string roguelikeArenaSceneName = "RoguelikeArenaScene";
        [SerializeField] private string openWorldSceneName = "OpenWorldScene";

        [Header("Panele Menu")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject playModePanel;
        [SerializeField] private GameObject skillTreePanel;
        [SerializeField] private GameObject gunsmithPanel;
        [SerializeField] private GameObject optionsPanel;

        [Header("Przyciski Menu Głównego")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button skillTreeButton;
        [SerializeField] private Button gunsmithButton;
        [SerializeField] private Button customizationButton;
        [SerializeField] private Button optionsButton;

        [Header("Panel Wyboru Trybu (Graj)")]
        [SerializeField] private Button singleplayerButton;
        [SerializeField] private Button multiplayerButton;
        [SerializeField] private Button playModeBackButton;

        [Header("Panel Drzewka Umiejętności + Podzakładka Infinity")]
        [SerializeField] private TMP_Text skillPointsText;
        [SerializeField] private Button skillTreeBackButton;
        [SerializeField] private Button skillsSubTabButton;
        [SerializeField] private Button infinitySubTabButton;
        [SerializeField] private TMP_Text infinityTabButtonText;
        [SerializeField] private GameObject skillsSubPanel;
        [SerializeField] private GameObject infinitySubPanel;
        [SerializeField] private Color lockedNodeColor = new Color(0.18f, 0.20f, 0.26f, 0.95f);
        [SerializeField] private Color partialNodeColor = new Color(0.18f, 0.34f, 0.50f, 0.95f);
        [SerializeField] private Color unlockedNodeColor = new Color(0.16f, 0.48f, 0.28f, 0.95f);

        [Header("Węzeł 1: Uniki / Odskok (0/1)")]
        [SerializeField] private Button unlockDodgeButton;
        [SerializeField] private TMP_Text dodgeStatusText;
        [SerializeField] private Image dodgeNodeBackground;

        [Header("Węzeł 2: Zasięg pałki (0/5, +0.2m / poz.)")]
        [SerializeField] private Button upgradeMeleeRangeButton;
        [SerializeField] private TMP_Text meleeRangeStatusText;
        [SerializeField] private TMP_Text meleeRangeLevelText;
        [SerializeField] private Image meleeRangeNodeBackground;

        [Header("Węzeł 3: Wytrzymałość pułapek (0/4, +10 / poz.)")]
        [SerializeField] private Button upgradeTrapDurabilityButton;
        [SerializeField] private TMP_Text trapDurabilityStatusText;
        [SerializeField] private TMP_Text trapDurabilityLevelText;
        [SerializeField] private Image trapDurabilityNodeBackground;

        [Header("Węzeł 4: Rozmiar pułapki podłogowej (0/5, +20% / poz.)")]
        [SerializeField] private Button upgradeFloorTrapSizeButton;
        [SerializeField] private TMP_Text floorTrapSizeStatusText;
        [SerializeField] private TMP_Text floorTrapSizeLevelText;
        [SerializeField] private Image floorTrapSizeNodeBackground;

        [Header("Węzeł 5: Reroll ulepszeń (0/2 -> 2/2)")]
        [SerializeField] private Button upgradeRerollButton;
        [SerializeField] private TMP_Text rerollStatusText;
        [SerializeField] private TMP_Text rerollLevelText;
        [SerializeField] private Image rerollNodeBackground;

        [Header("Węzeł 6: Ogłuszanie pałką (0/5, do 20% na 1s)")]
        [SerializeField] private Button upgradeMeleeStunButton;
        [SerializeField] private TMP_Text meleeStunStatusText;
        [SerializeField] private TMP_Text meleeStunLevelText;
        [SerializeField] private Image meleeStunNodeBackground;

        [Header("Węzeł 7: Wampiryzm (0/5, do 3 HP)")]
        [SerializeField] private Button upgradeVampirismButton;
        [SerializeField] private TMP_Text vampirismStatusText;
        [SerializeField] private TMP_Text vampirismLevelText;
        [SerializeField] private Image vampirismNodeBackground;

        [Header("Węzeł 8: Spowolnienie (0/5, do 25%)")]
        [SerializeField] private Button upgradeSkillSlowButton;
        [SerializeField] private TMP_Text skillSlowStatusText;
        [SerializeField] private TMP_Text skillSlowLevelText;
        [SerializeField] private Image skillSlowNodeBackground;

        [Header("Sekcja Infinity (od 20. poziomu — nieskończone ulepszenia)")]
        [SerializeField] private TMP_Text infinityHeaderInfoText;
        [SerializeField] private Button infinityMeleeRangeButton;
        [SerializeField] private TMP_Text infinityMeleeRangeLevelText;
        [SerializeField] private TMP_Text infinityMeleeRangeStatusText;
        [SerializeField] private Button infinityMeleeDamageButton;
        [SerializeField] private TMP_Text infinityMeleeDamageLevelText;
        [SerializeField] private TMP_Text infinityMeleeDamageStatusText;

        [Header("Panel Opcji")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueText;
        [SerializeField] private TMP_Text authorText;
        [SerializeField] private Button optionsBackButton;

        [Header("Dźwięki Menu")]
        public AudioClip skillUpgradeClip;
        [SerializeField] private AudioSource menuAudioSource;
        [Header("Podgląd 3D postaci (Customizacja)")]
        public GameObject playerPreviewPrefab;

        private GameObject _customizationPanel;
        private Button _customizationButton;
        private GameObject _singleplayerModePanel;

        private Button _resetProgressButton;
        private TMP_Text _resetStatusText;
        private GameObject _resetConfirmModal;
        private Button _cheatGodModeButton;
        private TMP_Text _cheatGodModeLabel;
        private Button _cheatInfinityButton;
        private TMP_Text _cheatInfinityLabel;
        private Button _subtitlesToggleButton;
        private TMP_Text _subtitlesToggleLabel;
        private Button _subtitleSizeButton;
        private TMP_Text _subtitleSizeLabel;
        private Button _subtitleBgButton;
        private TMP_Text _subtitleBgLabel;
        private Slider _announcerVolumeSlider;
        private TMP_Text _announcerVolumeLabel;
        private Button _infinityMedkitHealButton;
        private TMP_Text _infinityMedkitHealLevelText;
        private TMP_Text _infinityMedkitHealStatusText;

        private void Awake()
        {
            if (playButton != null) playButton.onClick.AddListener(ShowPlayModePanel);
            if (skillTreeButton != null) skillTreeButton.onClick.AddListener(ShowSkillTreePanel);
            if (gunsmithButton != null) gunsmithButton.onClick.AddListener(ShowGunsmithPanel);
            if (optionsButton != null) optionsButton.onClick.AddListener(ShowOptionsPanel);

            if (singleplayerButton != null) singleplayerButton.onClick.AddListener(ShowSingleplayerModePanel);
            if (multiplayerButton != null) multiplayerButton.onClick.AddListener(OnMultiplayerClicked);
            if (playModeBackButton != null) playModeBackButton.onClick.AddListener(ShowMainPanel);

            if (skillsSubTabButton != null) skillsSubTabButton.onClick.AddListener(ShowSkillsSubTab);
            if (infinitySubTabButton != null) infinitySubTabButton.onClick.AddListener(ShowInfinitySubTab);

            if (unlockDodgeButton != null) unlockDodgeButton.onClick.AddListener(OnUnlockDodgeClicked);
            if (upgradeMeleeRangeButton != null) upgradeMeleeRangeButton.onClick.AddListener(OnUpgradeMeleeRangeClicked);
            if (upgradeTrapDurabilityButton != null) upgradeTrapDurabilityButton.onClick.AddListener(OnUpgradeTrapDurabilityClicked);
            if (upgradeFloorTrapSizeButton != null) upgradeFloorTrapSizeButton.onClick.AddListener(OnUpgradeFloorTrapSizeClicked);
            if (upgradeRerollButton != null) upgradeRerollButton.onClick.AddListener(OnUpgradeRerollClicked);
            if (upgradeMeleeStunButton != null) upgradeMeleeStunButton.onClick.AddListener(OnUpgradeMeleeStunClicked);
            if (upgradeVampirismButton != null) upgradeVampirismButton.onClick.AddListener(OnUpgradeVampirismClicked);
            if (upgradeSkillSlowButton != null) upgradeSkillSlowButton.onClick.AddListener(OnUpgradeSkillSlowClicked);

            if (infinityMeleeRangeButton != null) infinityMeleeRangeButton.onClick.AddListener(OnBuyInfinityRangeClicked);
            if (infinityMeleeDamageButton != null) infinityMeleeDamageButton.onClick.AddListener(OnBuyInfinityDamageClicked);

            if (skillTreeBackButton != null) skillTreeBackButton.onClick.AddListener(ShowMainPanel);

            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);
            if (optionsBackButton != null) optionsBackButton.onClick.AddListener(ShowMainPanel);

            if (menuAudioSource == null)
            {
                menuAudioSource = gameObject.AddComponent<AudioSource>();
                menuAudioSource.playOnAwake = false;
                menuAudioSource.spatialBlend = 0f;
            }
        }

        private void OnEnable()
        {
            PlayerProgression.OnProgressionChanged += RefreshSkillTreeUI;
        }

        private void OnDisable()
        {
            PlayerProgression.OnProgressionChanged -= RefreshSkillTreeUI;
        }

        private float _displayedSkillPoints;
        private bool _skillPointsInitialized;

        private void Update()
        {
            if (skillPointsText == null || skillTreePanel == null || !skillTreePanel.activeInHierarchy)
                return;

            float targetPts = PlayerProgression.SkillPoints;
            if (!_skillPointsInitialized)
            {
                _displayedSkillPoints = targetPts;
                _skillPointsInitialized = true;
            }
            else if (Mathf.Abs(_displayedSkillPoints - targetPts) > 0.01f)
            {
                float dt = Time.unscaledDeltaTime;
                _displayedSkillPoints = Mathf.MoveTowards(
                    Mathf.Lerp(_displayedSkillPoints, targetPts, 1f - Mathf.Exp(-10f * dt)),
                    targetPts,
                    12f * dt);
                skillPointsText.text = $"Punkty umiejętności: {Mathf.RoundToInt(_displayedSkillPoints)}  |  Najwyższy poziom: {PlayerProgression.HighestLevelReached}";
            }
            else
            {
                _displayedSkillPoints = targetPts;
            }
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            PlayerProgression.ApplySavedSettings();

            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                volumeSlider.SetValueWithoutNotify(PlayerProgression.MasterVolume);
            }
            UpdateVolumeLabel(PlayerProgression.MasterVolume);

            if (authorText != null)
                authorText.text = "Autor: Coldar";

            EnsureResetProgressUI();
            EnsureInfinityMedkitNodeUI();
            EnsureCustomizationUI();
            EnsureSingleplayerModeUI();

            RefreshSkillTreeUI();
            ShowSkillsSubTab();
            ShowMainPanel();
        }

        public void ShowMainPanel()
        {
            SetPanels(main: true, playMode: false, skillTree: false, gunsmith: false, options: false);
        }

        public void ShowPlayModePanel()
        {
            SetPanels(main: false, playMode: true, skillTree: false, gunsmith: false, options: false);
        }

        public void ShowSkillTreePanel()
        {
            RefreshSkillTreeUI();
            ShowSkillsSubTab();
            SetPanels(main: false, playMode: false, skillTree: true, gunsmith: false, options: false);
        }

        public void ShowGunsmithPanel()
        {
            SetPanels(main: false, playMode: false, skillTree: false, gunsmith: true, options: false);
        }

        public void ShowCustomizationPanel()
        {
            EnsureCustomizationUI();
            SetPanels(main: false, playMode: false, skillTree: false, gunsmith: false, options: false, customization: true);
        }

        public void ShowSkillsSubTab()
        {
            ClearUiSelection();
            if (skillsSubPanel != null)
            {
                skillsSubPanel.SetActive(true);
                SkillTreeBranchesUI branches = skillsSubPanel.GetComponent<SkillTreeBranchesUI>();
                if (branches != null) branches.ClearTemporaryHighlightsAndSelection();
            }
            if (infinitySubPanel != null) infinitySubPanel.SetActive(false);
            RefreshSkillTreeUI();
        }

        public void ShowInfinitySubTab()
        {
            if (!PlayerProgression.IsInfinityUnlocked)
                return;

            ClearUiSelection();
            if (skillsSubPanel != null)
            {
                SkillTreeBranchesUI branches = skillsSubPanel.GetComponent<SkillTreeBranchesUI>();
                if (branches != null) branches.ClearTemporaryHighlightsAndSelection();
                skillsSubPanel.SetActive(false);
            }
            if (infinitySubPanel != null) infinitySubPanel.SetActive(true);
            RefreshSkillTreeUI();
        }

        private static void ClearUiSelection()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        public void ShowOptionsPanel()
        {
            EnsureResetProgressUI();
            RefreshCheatsUI();
            RefreshSubtitlesOptionsUI();
            if (_resetConfirmModal != null) _resetConfirmModal.SetActive(false);
            if (_resetStatusText != null) _resetStatusText.text = string.Empty;
            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(PlayerProgression.MasterVolume);
            UpdateVolumeLabel(PlayerProgression.MasterVolume);
            if (_announcerVolumeSlider != null)
                _announcerVolumeSlider.SetValueWithoutNotify(PlayerProgression.AnnouncerVolume);
            UpdateAnnouncerVolumeLabel(PlayerProgression.AnnouncerVolume);
            SetPanels(main: false, playMode: false, skillTree: false, gunsmith: false, options: true);
        }

        public void ShowSingleplayerModePanel()
        {
            EnsureSingleplayerModeUI();
            ClearUiSelection();
            SetPanels(main: false, playMode: false, skillTree: false, gunsmith: false, options: false, customization: false, singleplayerMode: true);
        }

        public void StartSingleplayer()
        {
            StartArenaMode();
        }

        public void StartArenaMode()
        {
            Time.timeScale = 1f;
            PlayerProgression.ApplySavedSettings();
            SceneManager.LoadScene(arenaSceneName);
        }

        public void StartRoguelikeArenaMode()
        {
            Time.timeScale = 1f;
            PlayerProgression.ApplySavedSettings();
            SceneManager.LoadScene(roguelikeArenaSceneName);
        }

        public void StartOpenWorldMode()
        {
            Time.timeScale = 1f;
            PlayerProgression.ApplySavedSettings();
            SceneManager.LoadScene(openWorldSceneName);
        }

        public void OnMultiplayerClicked()
        {
            // Celowo puste — przycisk klikalny, na ten moment bez logiki sieciowej
        }

        private void PlaySkillUpgradeSound()
        {
            if (skillUpgradeClip != null && menuAudioSource != null)
                menuAudioSource.PlayOneShot(skillUpgradeClip, 0.8f);
        }

        private void OnUnlockDodgeClicked() { if (PlayerProgression.TryUnlockDodge(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeMeleeRangeClicked() { if (PlayerProgression.TryUpgradeMeleeRange(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeTrapDurabilityClicked() { if (PlayerProgression.TryUpgradeTrapDurability(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeFloorTrapSizeClicked() { if (PlayerProgression.TryUpgradeFloorTrapSize(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeRerollClicked() { if (PlayerProgression.TryUpgradeReroll(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeMeleeStunClicked() { if (PlayerProgression.TryUpgradeMeleeStun(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeVampirismClicked() { if (PlayerProgression.TryUpgradeVampirism(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnUpgradeSkillSlowClicked() { if (PlayerProgression.TryUpgradeSkillSlow(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnBuyInfinityRangeClicked() { if (PlayerProgression.TryBuyInfinityMeleeRange(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }
        private void OnBuyInfinityDamageClicked() { if (PlayerProgression.TryBuyInfinityMeleeDamage(1)) { PlaySkillUpgradeSound(); RefreshSkillTreeUI(); } }

        private void OnVolumeSliderChanged(float value)
        {
            PlayerProgression.MasterVolume = value;
            UpdateVolumeLabel(value);
        }

        private void UpdateVolumeLabel(float value)
        {
            if (volumeValueText != null)
                volumeValueText.text = $"Głośność: {Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
        }

        private void UpdateAnnouncerVolumeLabel(float value)
        {
            if (_announcerVolumeLabel != null)
                _announcerVolumeLabel.text = $"Głośność komentatora: {Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
        }

        private void RefreshSkillTreeUI()
        {
            int points = PlayerProgression.SkillPoints;
            int highestLevel = PlayerProgression.HighestLevelReached;
            bool infinityUnlocked = PlayerProgression.IsInfinityUnlocked;

            if (skillPointsText != null)
            {
                if (!_skillPointsInitialized)
                {
                    _displayedSkillPoints = points;
                    _skillPointsInitialized = true;
                }
                skillPointsText.text = $"Punkty umiejętności: {Mathf.RoundToInt(_displayedSkillPoints)}  |  Najwyższy poziom: {highestLevel}";
            }

            if (infinitySubTabButton != null)
                infinitySubTabButton.interactable = infinityUnlocked;

            if (infinityTabButtonText != null)
            {
                infinityTabButtonText.text = infinityUnlocked
                    ? "INFINITY (ODBLOKOWANE)"
                    : $"INFINITY (Od {PlayerProgression.InfinityUnlockLevel} poz. | {highestLevel}/{PlayerProgression.InfinityUnlockLevel})";
            }

            // 1. Uniki (0/1)
            bool dodgeUnlocked = PlayerProgression.IsDodgeUnlocked;
            if (dodgeNodeBackground != null) dodgeNodeBackground.color = dodgeUnlocked ? unlockedNodeColor : lockedNodeColor;
            if (dodgeStatusText != null) dodgeStatusText.text = dodgeUnlocked ? "ODBLOKOWANO (1/1)" : (points >= 1 ? "ODBLOKUJ (1 pkt)" : "KOSZT: 1 PKT");
            if (unlockDodgeButton != null) unlockDodgeButton.interactable = !dodgeUnlocked && points >= 1;

            // 2. Zasięg pałki (0/5)
            BindTieredNode(
                PlayerProgression.MeleeRangeLevel, PlayerProgression.MaxMeleeRangeLevel, points,
                upgradeMeleeRangeButton, meleeRangeStatusText, meleeRangeLevelText, meleeRangeNodeBackground,
                $"+{PlayerProgression.GetMeleeRangeBonus():0.0} m"
            );

            // 3. Wytrzymałość pułapek (0/4)
            BindTieredNode(
                PlayerProgression.TrapDurabilityLevel, PlayerProgression.MaxTrapDurabilityLevel, points,
                upgradeTrapDurabilityButton, trapDurabilityStatusText, trapDurabilityLevelText, trapDurabilityNodeBackground,
                $"+{PlayerProgression.GetTrapDurabilityBonus()} użyć"
            );

            // 4. Rozmiar pułapki podłogowej (0/5)
            BindTieredNode(
                PlayerProgression.FloorTrapSizeLevel, PlayerProgression.MaxFloorTrapSizeLevel, points,
                upgradeFloorTrapSizeButton, floorTrapSizeStatusText, floorTrapSizeLevelText, floorTrapSizeNodeBackground,
                $"+{PlayerProgression.FloorTrapSizeLevel * 20}%"
            );

            // 5. Reroll ulepszeń (0/2)
            BindTieredNode(
                PlayerProgression.RerollLevel, PlayerProgression.MaxRerollLevel, points,
                upgradeRerollButton, rerollStatusText, rerollLevelText, rerollNodeBackground,
                $"{PlayerProgression.GetMaxRerollsPerRun()} rerolle"
            );

            // 6. Ogłuszanie pałką (0/5 -> 20% na 1s)
            BindTieredNode(
                PlayerProgression.MeleeStunLevel, PlayerProgression.MaxMeleeStunLevel, points,
                upgradeMeleeStunButton, meleeStunStatusText, meleeStunLevelText, meleeStunNodeBackground,
                $"{Mathf.RoundToInt(PlayerProgression.GetMeleeStunChanceBonus() * 100f)}% (1s)"
            );

            // 7. Wampiryzm (0/5 -> do 3.0 HP)
            BindTieredNode(
                PlayerProgression.VampirismLevel, PlayerProgression.MaxVampirismLevel, points,
                upgradeVampirismButton, vampirismStatusText, vampirismLevelText, vampirismNodeBackground,
                $"+{PlayerProgression.GetVampirismHealBonus():0.#} HP"
            );

            // 8. Spowolnienie (0/5 -> do 25%)
            BindTieredNode(
                PlayerProgression.SkillSlowLevel, PlayerProgression.MaxSkillSlowLevel, points,
                upgradeSkillSlowButton, skillSlowStatusText, skillSlowLevelText, skillSlowNodeBackground,
                $"-{Mathf.RoundToInt(PlayerProgression.GetSkillSlowPercent() * 100f)}% prędkości"
            );

            // Sekcja Infinity (bez limitu stacków)
            if (infinityHeaderInfoText != null)
            {
                infinityHeaderInfoText.text = infinityUnlocked
                    ? "Nieskończone stałe ulepszenia za Punkty Umiejętności (bez limitu poziomów):"
                    : $"Osiągnij {PlayerProgression.InfinityUnlockLevel}. poziom na arenie, aby odblokować sekcję Infinity.";
            }

            if (infinityMeleeRangeLevelText != null)
                infinityMeleeRangeLevelText.text = $"Zakupiono: {PlayerProgression.InfinityMeleeRangePurchases}  (+{PlayerProgression.GetInfinityMeleeRangeBonus():0.1} m)";
            if (infinityMeleeRangeStatusText != null)
                infinityMeleeRangeStatusText.text = points >= 1 ? "KUP +0.1 m (1 pkt)" : "KOSZT: 1 PKT";
            if (infinityMeleeRangeButton != null)
                infinityMeleeRangeButton.interactable = infinityUnlocked && points >= 1;

            if (infinityMeleeDamageLevelText != null)
                infinityMeleeDamageLevelText.text = $"Zakupiono: {PlayerProgression.InfinityMeleeDamagePurchases}  (+{PlayerProgression.GetInfinityMeleeDamageBonus():0} DMG)";
            if (infinityMeleeDamageStatusText != null)
                infinityMeleeDamageStatusText.text = points >= 1 ? "KUP +1 DMG (1 pkt)" : "KOSZT: 1 PKT";
            if (infinityMeleeDamageButton != null)
                infinityMeleeDamageButton.interactable = infinityUnlocked && points >= 1;

            EnsureInfinityMedkitNodeUI();
            if (_infinityMedkitHealLevelText != null)
                _infinityMedkitHealLevelText.text = $"Zakupiono: {PlayerProgression.InfinityMedkitHealPurchases}  (+{PlayerProgression.GetInfinityMedkitHealBonus():0} HP apteczki)";
            if (_infinityMedkitHealStatusText != null)
                _infinityMedkitHealStatusText.text = points >= 1 ? "KUP +5 HP (1 pkt)" : "KOSZT: 1 PKT";
            if (_infinityMedkitHealButton != null)
                _infinityMedkitHealButton.interactable = infinityUnlocked && points >= 1;

            RefreshCheatsUI();
        }

        private void RefreshCheatsUI()
        {
            if (_cheatGodModeButton != null)
            {
                bool on = PlayerProgression.DebugModeEnabled;
                Image img = _cheatGodModeButton.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.16f, 0.56f, 0.30f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_cheatGodModeLabel != null)
                    _cheatGodModeLabel.text = $"Tryb debugowania (F1): {(on ? "WŁĄCZONY" : "WYŁĄCZONY")}";
            }

            if (_cheatInfinityButton != null)
            {
                bool on = PlayerProgression.CheatUnlockInfinity;
                Image img = _cheatInfinityButton.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.46f, 0.22f, 0.68f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_cheatInfinityLabel != null)
                    _cheatInfinityLabel.text = $"Odblokuj INFINITY: {(on ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }
        }

        private void RefreshSubtitlesOptionsUI()
        {
            if (_subtitlesToggleButton != null)
            {
                bool on = PlayerProgression.SubtitlesEnabled;
                Image img = _subtitlesToggleButton.GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.16f, 0.50f, 0.32f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_subtitlesToggleLabel != null)
                    _subtitlesToggleLabel.text = $"Napisy: {(on ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }

            if (_subtitleBgButton != null)
            {
                bool bgOn = PlayerProgression.SubtitleBackgroundEnabled;
                Image img = _subtitleBgButton.GetComponent<Image>();
                if (img != null) img.color = bgOn ? new Color(0.18f, 0.40f, 0.56f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_subtitleBgLabel != null)
                    _subtitleBgLabel.text = $"Tło: {(bgOn ? "WŁĄCZONE" : "WYŁĄCZONE")}";
            }

            if (_subtitleSizeButton != null && _subtitleSizeLabel != null)
            {
                _subtitleSizeLabel.text = $"Rozmiar napisów: {PlayerProgression.GetSubtitleSizeLabel()}";
            }
        }

        private void EnsureInfinityMedkitNodeUI()
        {
            if (infinitySubPanel == null || _infinityMedkitHealButton != null)
                return;

            Transform existing = infinitySubPanel.transform.Find("InfinityMedkitHealCard");
            if (existing != null)
            {
                _infinityMedkitHealButton = existing.GetComponentInChildren<Button>(true);
                return;
            }

            if (infinityMeleeDamageButton == null)
                return;

            // Klonujemy istniejącą kartę Infinity (np. InfinityMeleeDamage) dla 100% spójnego stylu i czcionek
            Transform sourceCard = infinityMeleeDamageButton.transform.parent;
            if (sourceCard == null || sourceCard == infinitySubPanel.transform)
                return;

            GameObject clonedCard = Instantiate(sourceCard.gameObject, sourceCard.parent);
            clonedCard.name = "InfinityMedkitHealCard";

            RectTransform srcRt = sourceCard as RectTransform;
            RectTransform dstRt = clonedCard.GetComponent<RectTransform>();
            if (srcRt != null && dstRt != null)
            {
                // Ustawiamy poniżej karty obrażeń, jeśli kontener nie ma LayoutGroup
                if (sourceCard.parent.GetComponent<LayoutGroup>() == null)
                {
                    dstRt.anchoredPosition = srcRt.anchoredPosition + new Vector2(0f, -(srcRt.sizeDelta.y + 18f));
                }
            }

            _infinityMedkitHealButton = clonedCard.GetComponentInChildren<Button>(true);
            if (_infinityMedkitHealButton != null)
            {
                _infinityMedkitHealButton.onClick.RemoveAllListeners();
                _infinityMedkitHealButton.onClick.AddListener(OnBuyInfinityMedkitHealClicked);
                _infinityMedkitHealStatusText = _infinityMedkitHealButton.GetComponentInChildren<TMP_Text>(true);
            }

            TMP_Text[] allTexts = clonedCard.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                TMP_Text t = allTexts[i];
                if (t == _infinityMedkitHealStatusText)
                    continue;

                if (t.text.Contains("Zakupiono") || t.name.ToLowerInvariant().Contains("level"))
                {
                    _infinityMedkitHealLevelText = t;
                }
                else if (t.fontSize >= 18f || t.name.ToLowerInvariant().Contains("title") || t.name.ToLowerInvariant().Contains("name"))
                {
                    t.text = "INFINITY: Leczenie apteczki (+5 HP)";
                }
                else
                {
                    t.text = "Trwale zwiększa leczenie każdej apteczki o +5 HP bez limitu poziomów.";
                }
            }
        }

        private void OnBuyInfinityMedkitHealClicked()
        {
            if (PlayerProgression.TryBuyInfinityMedkitHeal(1))
            {
                PlaySkillUpgradeSound();
                RefreshSkillTreeUI();
            }
        }

        private void BindTieredNode(int level, int maxLevel, int points, Button btn, TMP_Text statusTxt, TMP_Text levelTxt, Image bg, string currentBonus)
        {
            bool isMax = level >= maxLevel;

            if (levelTxt != null)
                levelTxt.text = $"Poziom: {level}/{maxLevel}  ({currentBonus})";

            if (bg != null)
                bg.color = isMax ? unlockedNodeColor : (level > 0 ? partialNodeColor : lockedNodeColor);

            if (statusTxt != null)
                statusTxt.text = isMax ? "MAKS. POZIOM" : (points >= 1 ? "ULEPSZ (1 pkt)" : "KOSZT: 1 PKT");

            if (btn != null)
                btn.interactable = !isMax && points >= 1;
        }

        private void SetPanels(bool main, bool playMode, bool skillTree, bool gunsmith, bool options, bool customization = false, bool singleplayerMode = false)
        {
            if (mainPanel != null) mainPanel.SetActive(main);
            if (playModePanel != null) playModePanel.SetActive(playMode);
            if (skillTreePanel != null) skillTreePanel.SetActive(skillTree);
            if (gunsmithPanel != null) gunsmithPanel.SetActive(gunsmith);
            if (optionsPanel != null) optionsPanel.SetActive(options);
            if (_customizationPanel != null) _customizationPanel.SetActive(customization);
            if (_singleplayerModePanel != null) _singleplayerModePanel.SetActive(singleplayerMode);
            if (!options && _resetConfirmModal != null) _resetConfirmModal.SetActive(false);

            // Lobby 3D w lesie jest widoczne za ekranem głównym / wyborem trybu / opcjami i ukryte pod pełnoekranowym Rusznikarzem/Customizacją/Drzewkiem
            bool showLobby = main || playMode || options || singleplayerMode;
            MainMenuLobby3D.SetLobbyVisible(showLobby);
        }

        private void EnsureSingleplayerModeUI()
        {
            if (mainPanel == null || _singleplayerModePanel != null)
                return;

            Transform canvasParent = mainPanel.transform.parent != null ? mainPanel.transform.parent : transform;
            Transform existing = canvasParent.Find("SingleplayerModePanel");
            if (existing != null)
            {
                _singleplayerModePanel = existing.gameObject;
                _singleplayerModePanel.SetActive(false);
                return;
            }

            TMP_FontAsset sharedFont = authorText != null ? authorText.font : TMP_Settings.defaultFontAsset;

            _singleplayerModePanel = new GameObject("SingleplayerModePanel", typeof(RectTransform), typeof(Image));
            _singleplayerModePanel.transform.SetParent(canvasParent, false);
            RectTransform panelRt = _singleplayerModePanel.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            _singleplayerModePanel.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.09f, 0.92f);

            // Centralne okno wyboru trybu
            GameObject box = new GameObject("ModePickerBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(_singleplayerModePanel.transform, false);
            RectTransform boxRt = box.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0.5f, 0.5f);
            boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            boxRt.pivot = new Vector2(0.5f, 0.5f);
            boxRt.sizeDelta = new Vector2(1260f, 540f);
            boxRt.anchoredPosition = Vector2.zero;
            box.GetComponent<Image>().color = new Color(0.09f, 0.11f, 0.16f, 0.98f);

            // Nagłówek
            GameObject headerObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(box.transform, false);
            RectTransform hRt = headerObj.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(960f, 58f);
            hRt.anchoredPosition = new Vector2(0f, -22f);
            TMP_Text headerTxt = headerObj.GetComponent<TextMeshProUGUI>();
            headerTxt.font = sharedFont;
            headerTxt.text = "WYBIERZ TRYB SINGLE PLAYER";
            headerTxt.fontSize = 32f;
            headerTxt.fontStyle = FontStyles.Bold;
            headerTxt.color = new Color(0.95f, 0.96f, 0.98f, 1f);
            headerTxt.alignment = TextAlignmentOptions.Center;

            // Karta 1: ARENA
            CreateModeCard(
                box.transform,
                "ArenaCard",
                new Vector2(-400f, 12f),
                new Vector2(374f, 320f),
                new Color(0.14f, 0.22f, 0.34f, 0.98f),
                new Color(0.24f, 0.56f, 0.88f, 1f),
                "ARENA",
                "Klasyczna arena bojowa (50 × 50 m)\n\n• Fale zombie i skrzynka na 5. fali\n• Szybka akcja i zwarty teren\n• Twoje dodatki z Rusznikarza i drzewko",
                "ZAGRAJ: ARENA",
                sharedFont,
                StartArenaMode
            );

            // Karta 2: DUŻA ARENA (ROGUELIKE)
            CreateModeCard(
                box.transform,
                "RoguelikeArenaCard",
                new Vector2(0f, 12f),
                new Vector2(374f, 320f),
                new Color(0.26f, 0.14f, 0.34f, 0.98f),
                new Color(0.76f, 0.38f, 0.96f, 1f),
                "DUŻA ARENA (ROGUELIKE)",
                "2× większa arena (72 × 72 m)\n\n• Start wyłącznie z bazową Pałką\n• Skrzynka na środku od 2. fali co rundę\n• 5 rzadkości broni, losowe dodatki i afiksy!",
                "ZAGRAJ: ROGUELIKE",
                sharedFont,
                StartRoguelikeArenaMode
            );

            // Karta 3: OTWARTY ŚWIAT
            CreateModeCard(
                box.transform,
                "OpenWorldCard",
                new Vector2(400f, 12f),
                new Vector2(374f, 320f),
                new Color(0.14f, 0.28f, 0.22f, 0.98f),
                new Color(0.22f, 0.68f, 0.44f, 1f),
                "OTWARTY ŚWIAT",
                "Rozległa strefa (~20× większa od areny)\n\n• Wzgórza, doliny, ulice i budynki z dachami\n• Fale wokół gracza i skrzynie w całym świecie\n• Pełne wyposażenie, customizacja i pułapki",
                "ZAGRAJ: OTWARTY ŚWIAT",
                sharedFont,
                StartOpenWorldMode
            );

            // Przycisk Wstecz
            Button backBtn = CreateModalButton(
                box.transform,
                "SingleplayerModeBackButton",
                "WSTECZ",
                new Vector2(0f, -206f),
                new Vector2(260f, 52f),
                new Color(0.24f, 0.28f, 0.36f, 1f),
                sharedFont
            );
            backBtn.onClick.AddListener(ShowPlayModePanel);

            _singleplayerModePanel.SetActive(false);
        }

        private static void CreateModeCard(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            Color cardBg,
            Color accentColor,
            string title,
            string description,
            string buttonLabel,
            TMP_FontAsset font,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(parent, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            card.GetComponent<Image>().color = cardBg;

            // Górny pasek akcentu
            GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(card.transform, false);
            RectTransform barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.sizeDelta = new Vector2(0f, 8f);
            barRt.anchoredPosition = Vector2.zero;
            bar.GetComponent<Image>().color = accentColor;

            // Tytuł karty
            GameObject titleObj = new GameObject("CardTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(card.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.sizeDelta = new Vector2(-32f, 44f);
            tRt.anchoredPosition = new Vector2(0f, -20f);
            TMP_Text tTxt = titleObj.GetComponent<TextMeshProUGUI>();
            tTxt.font = font;
            tTxt.text = title;
            tTxt.fontSize = 26f;
            tTxt.fontStyle = FontStyles.Bold;
            tTxt.color = Color.white;
            tTxt.alignment = TextAlignmentOptions.Center;

            // Opis karty
            GameObject descObj = new GameObject("CardDesc", typeof(RectTransform), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(card.transform, false);
            RectTransform dRt = descObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0.5f);
            dRt.anchorMax = new Vector2(1f, 0.5f);
            dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.sizeDelta = new Vector2(-36f, 150f);
            dRt.anchoredPosition = new Vector2(0f, 6f);
            TMP_Text dTxt = descObj.GetComponent<TextMeshProUGUI>();
            dTxt.font = font;
            dTxt.text = description;
            dTxt.fontSize = 16.5f;
            dTxt.color = new Color(0.86f, 0.90f, 0.95f, 1f);
            dTxt.alignment = TextAlignmentOptions.TopLeft;
            dTxt.textWrappingMode = TextWrappingModes.Normal;

            // Przycisk wyboru
            Button btn = CreateModalButton(
                card.transform,
                name + "_Button",
                buttonLabel,
                new Vector2(0f, -112f),
                new Vector2(size.x - 44f, 54f),
                accentColor,
                font
            );
            btn.onClick.AddListener(onClick);
        }

        private void EnsureCustomizationUI()
        {
            if (mainPanel == null || _customizationPanel != null)
                return;

            // 1. Podpinamy przycisk CUSTOMIZACJA w MainPanel (preferując przycisk już istniejący w scenie w Edit Mode)
            if (_customizationButton == null && customizationButton != null)
                _customizationButton = customizationButton;

            Transform sourceBtnT = gunsmithButton != null ? gunsmithButton.transform : (optionsButton != null ? optionsButton.transform : null);
            if (sourceBtnT != null && _customizationButton == null)
            {
                Transform existingBtn = sourceBtnT.parent.Find("CustomizationButton");
                if (existingBtn != null)
                {
                    _customizationButton = existingBtn.GetComponent<Button>();
                }
                else
                {
                    GameObject cloned = Instantiate(sourceBtnT.gameObject, sourceBtnT.parent);
                    cloned.name = "CustomizationButton";
                    // Wstawiamy tuż po Rusznikarzu (przed Opcjami)
                    cloned.transform.SetSiblingIndex(sourceBtnT.GetSiblingIndex() + 1);

                    _customizationButton = cloned.GetComponent<Button>();
                    TMP_Text lbl = cloned.GetComponentInChildren<TMP_Text>(true);
                    if (lbl != null) lbl.text = "CUSTOMIZACJA";
                }
            }

            if (_customizationButton != null)
            {
                _customizationButton.gameObject.SetActive(true);
                _customizationButton.onClick.RemoveAllListeners();
                _customizationButton.onClick.AddListener(ShowCustomizationPanel);
            }

            // Równe wyrównanie wszystkich 5 przycisków w MainPanel (bez nakładania CUSTOMIZACJA na OPCJE)
            LayoutMainMenuButtons();

            // 2. Tworzymy pełnoekranowy panel CharacterCustomizationPanel na Canvasie
            Transform canvasParent = mainPanel.transform.parent != null ? mainPanel.transform.parent : transform;
            Transform existingPanel = canvasParent.Find("CharacterCustomizationPanel");
            if (existingPanel != null)
            {
                _customizationPanel = existingPanel.gameObject;
                _customizationPanel.SetActive(false);
                return;
            }

            _customizationPanel = new GameObject("CharacterCustomizationPanel", typeof(RectTransform));
            _customizationPanel.SetActive(false);
            _customizationPanel.transform.SetParent(canvasParent, false);
            CharacterCustomizationUI ui = _customizationPanel.AddComponent<CharacterCustomizationUI>();
            ui.mainMenuUI = this;
            ui.playerPreviewPrefab = playerPreviewPrefab;
        }

        private void LayoutMainMenuButtons()
        {
            if (mainPanel == null)
                return;

            RectTransform panelRt = mainPanel.GetComponent<RectTransform>();
            if (panelRt != null)
                panelRt.sizeDelta = new Vector2(520f, 580f);

            Transform titleT = mainPanel.transform.Find("TitleText");
            if (titleT is RectTransform titleRt)
            {
                titleRt.anchoredPosition = new Vector2(0f, 228f);
                titleRt.sizeDelta = new Vector2(460f, 66f);
            }

            Button[] ordered = { playButton, skillTreeButton, gunsmithButton, _customizationButton, optionsButton };
            float startY = 134f;
            float stepY = 76f;
            Vector2 btnSize = new Vector2(380f, 62f);

            for (int i = 0; i < ordered.Length; i++)
            {
                if (ordered[i] == null) continue;
                RectTransform rt = ordered[i].GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = btnSize;
                    rt.anchoredPosition = new Vector2(0f, startY - i * stepY);
                }
            }
        }

        private void LayoutOptionsPanel()
        {
            if (optionsPanel == null)
                return;

            RectTransform optRt = optionsPanel.GetComponent<RectTransform>();
            if (optRt != null)
                optRt.sizeDelta = new Vector2(680f, 810f);

            Transform headerT = optionsPanel.transform.Find("HeaderText");
            if (headerT is RectTransform headerRt)
            {
                headerRt.anchoredPosition = new Vector2(0f, 360f);
                headerRt.sizeDelta = new Vector2(560f, 46f);
            }

            if (volumeValueText != null && volumeValueText.transform is RectTransform volLblRt)
            {
                volLblRt.anchoredPosition = new Vector2(0f, 302f);
                volLblRt.sizeDelta = new Vector2(480f, 28f);
            }

            if (volumeSlider != null && volumeSlider.transform is RectTransform sliderRt)
            {
                sliderRt.anchoredPosition = new Vector2(0f, 268f);
                sliderRt.sizeDelta = new Vector2(460f, 28f);
            }

            if (authorText != null && authorText.transform is RectTransform authorRt)
            {
                authorRt.anchoredPosition = new Vector2(0f, -152f);
                authorRt.sizeDelta = new Vector2(480f, 28f);
            }

            if (optionsBackButton != null && optionsBackButton.transform is RectTransform backRt)
            {
                backRt.anchoredPosition = new Vector2(0f, -324f);
                backRt.sizeDelta = new Vector2(260f, 50f);
            }
        }

        private void EnsureResetProgressUI()
        {
            if (optionsPanel == null)
                return;

            // Zawsze pilnujemy przestronnego, czytelnego układu panelu OPCJE bez nachodzenia elementów
            LayoutOptionsPanel();

            if (_resetProgressButton != null)
                return;

            TMP_FontAsset sharedFont = authorText != null ? authorText.font
                : (volumeValueText != null ? volumeValueText.font : TMP_Settings.defaultFontAsset);

            // Przycisk ostrzegawczy "RESETUJ CAŁKOWITY POSTĘP" w panelu Opcji
            Transform existingBtn = optionsPanel.transform.Find("ResetProgressButton");
            if (existingBtn != null)
            {
                _resetProgressButton = existingBtn.GetComponent<Button>();
            }
            else
            {
                GameObject btnObj = new GameObject("ResetProgressButton", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(optionsPanel.transform, false);
                RectTransform rt = btnObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(434f, 46f);
                rt.anchoredPosition = new Vector2(0f, -232f);

                Image img = btnObj.GetComponent<Image>();
                img.color = new Color(0.68f, 0.14f, 0.14f, 0.96f);

                _resetProgressButton = btnObj.GetComponent<Button>();
                ColorBlock cb = _resetProgressButton.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.18f, 0.92f, 0.92f, 1f);
                cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
                cb.selectedColor = Color.white;
                _resetProgressButton.colors = cb;

                GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(btnObj.transform, false);
                RectTransform trt = txtObj.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(12f, 4f);
                trt.offsetMax = new Vector2(-12f, -4f);

                TMP_Text label = txtObj.GetComponent<TextMeshProUGUI>();
                label.font = sharedFont;
                label.text = "RESETUJ CAŁKOWITY POSTĘP";
                label.fontSize = 20f;
                label.fontStyle = FontStyles.Bold;
                label.color = Color.white;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;

                // Krótki komunikat potwierdzający po zresetowaniu (nad przyciskiem resetu)
                GameObject statusObj = new GameObject("ResetStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
                statusObj.transform.SetParent(optionsPanel.transform, false);
                RectTransform srt = statusObj.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(520f, 24f);
                srt.anchoredPosition = new Vector2(0f, -188f);

                _resetStatusText = statusObj.GetComponent<TextMeshProUGUI>();
                _resetStatusText.font = sharedFont;
                _resetStatusText.text = string.Empty;
                _resetStatusText.fontSize = 18f;
                _resetStatusText.color = new Color(0.45f, 0.95f, 0.55f, 1f);
                _resetStatusText.alignment = TextAlignmentOptions.Center;
                _resetStatusText.raycastTarget = false;

                // Suwak Głośność komentatora (sklonowany wizualnie ze standardowego suwaka głośności)
                GameObject annLblObj = new GameObject("AnnouncerVolumeLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                annLblObj.transform.SetParent(optionsPanel.transform, false);
                RectTransform alRt = annLblObj.GetComponent<RectTransform>();
                alRt.anchorMin = new Vector2(0.5f, 0.5f);
                alRt.anchorMax = new Vector2(0.5f, 0.5f);
                alRt.pivot = new Vector2(0.5f, 0.5f);
                alRt.sizeDelta = new Vector2(480f, 28f);
                alRt.anchoredPosition = new Vector2(0f, 224f);
                _announcerVolumeLabel = annLblObj.GetComponent<TextMeshProUGUI>();
                _announcerVolumeLabel.font = sharedFont;
                _announcerVolumeLabel.fontSize = volumeValueText != null ? volumeValueText.fontSize : 20f;
                _announcerVolumeLabel.color = Color.white;
                _announcerVolumeLabel.alignment = TextAlignmentOptions.Center;
                _announcerVolumeLabel.raycastTarget = false;

                if (volumeSlider != null)
                {
                    GameObject clonedSlider = Instantiate(volumeSlider.gameObject, optionsPanel.transform);
                    clonedSlider.name = "AnnouncerVolumeSlider";
                    RectTransform asRt = clonedSlider.GetComponent<RectTransform>();
                    asRt.anchorMin = new Vector2(0.5f, 0.5f);
                    asRt.anchorMax = new Vector2(0.5f, 0.5f);
                    asRt.pivot = new Vector2(0.5f, 0.5f);
                    asRt.sizeDelta = new Vector2(460f, 28f);
                    asRt.anchoredPosition = new Vector2(0f, 190f);

                    _announcerVolumeSlider = clonedSlider.GetComponent<Slider>();
                    _announcerVolumeSlider.onValueChanged.RemoveAllListeners();
                    _announcerVolumeSlider.minValue = 0f;
                    _announcerVolumeSlider.maxValue = 1f;
                    _announcerVolumeSlider.SetValueWithoutNotify(PlayerProgression.AnnouncerVolume);
                    _announcerVolumeSlider.onValueChanged.AddListener(val =>
                    {
                        PlayerProgression.AnnouncerVolume = val;
                        UpdateAnnouncerVolumeLabel(val);
                    });
                }
                UpdateAnnouncerVolumeLabel(PlayerProgression.AnnouncerVolume);

                // Sekcja NAPISY KOMENTATORA (pod suwakiem głośności komentatora, nad sekcją CHEATY)
                GameObject subHeader = new GameObject("SubtitlesHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
                subHeader.transform.SetParent(optionsPanel.transform, false);
                RectTransform shRt = subHeader.GetComponent<RectTransform>();
                shRt.anchorMin = new Vector2(0.5f, 0.5f);
                shRt.anchorMax = new Vector2(0.5f, 0.5f);
                shRt.pivot = new Vector2(0.5f, 0.5f);
                shRt.sizeDelta = new Vector2(460f, 24f);
                shRt.anchoredPosition = new Vector2(0f, 140f);
                TMP_Text shTxt = subHeader.GetComponent<TextMeshProUGUI>();
                shTxt.font = sharedFont;
                shTxt.text = "— NAPISY KOMENTATORA —";
                shTxt.fontSize = 18f;
                shTxt.fontStyle = FontStyles.Bold;
                shTxt.color = new Color(0.62f, 0.86f, 1f, 1f);
                shTxt.alignment = TextAlignmentOptions.Center;
                shTxt.raycastTarget = false;

                _subtitlesToggleButton = CreateModalButton(
                    optionsPanel.transform, "SubtitlesToggleButton", "Napisy: WŁĄCZONE",
                    new Vector2(-112f, 96f), new Vector2(210f, 40f),
                    new Color(0.16f, 0.50f, 0.32f, 0.96f), sharedFont);
                _subtitlesToggleLabel = _subtitlesToggleButton.GetComponentInChildren<TMP_Text>(true);
                if (_subtitlesToggleLabel != null) _subtitlesToggleLabel.fontSize = 16.5f;
                _subtitlesToggleButton.onClick.AddListener(() =>
                {
                    PlayerProgression.SubtitlesEnabled = !PlayerProgression.SubtitlesEnabled;
                    RefreshSubtitlesOptionsUI();
                    ClearUiSelection();
                });

                _subtitleBgButton = CreateModalButton(
                    optionsPanel.transform, "SubtitleBackgroundButton", "Tło: WŁĄCZONE",
                    new Vector2(112f, 96f), new Vector2(210f, 40f),
                    new Color(0.18f, 0.40f, 0.56f, 0.96f), sharedFont);
                _subtitleBgLabel = _subtitleBgButton.GetComponentInChildren<TMP_Text>(true);
                if (_subtitleBgLabel != null) _subtitleBgLabel.fontSize = 16.5f;
                _subtitleBgButton.onClick.AddListener(() =>
                {
                    PlayerProgression.SubtitleBackgroundEnabled = !PlayerProgression.SubtitleBackgroundEnabled;
                    RefreshSubtitlesOptionsUI();
                    ClearUiSelection();
                });

                _subtitleSizeButton = CreateModalButton(
                    optionsPanel.transform, "SubtitleSizeButton", "Rozmiar napisów: ŚREDNIE",
                    new Vector2(0f, 46f), new Vector2(434f, 40f),
                    new Color(0.24f, 0.28f, 0.36f, 0.96f), sharedFont);
                _subtitleSizeLabel = _subtitleSizeButton.GetComponentInChildren<TMP_Text>(true);
                if (_subtitleSizeLabel != null) _subtitleSizeLabel.fontSize = 17f;
                _subtitleSizeButton.onClick.AddListener(() =>
                {
                    PlayerProgression.SubtitleSizePreset = (PlayerProgression.SubtitleSizePreset + 1) % 3;
                    RefreshSubtitlesOptionsUI();
                    ClearUiSelection();
                });

                // Sekcja CHEATY (wyraźnie pod napisami, nad informacją o autorze)
                GameObject cheatHeader = new GameObject("CheatsHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
                cheatHeader.transform.SetParent(optionsPanel.transform, false);
                RectTransform chRt = cheatHeader.GetComponent<RectTransform>();
                chRt.anchorMin = new Vector2(0.5f, 0.5f);
                chRt.anchorMax = new Vector2(0.5f, 0.5f);
                chRt.pivot = new Vector2(0.5f, 0.5f);
                chRt.sizeDelta = new Vector2(460f, 24f);
                chRt.anchoredPosition = new Vector2(0f, -6f);
                TMP_Text chTxt = cheatHeader.GetComponent<TextMeshProUGUI>();
                chTxt.font = sharedFont;
                chTxt.text = "— CHEATY —";
                chTxt.fontSize = 18f;
                chTxt.fontStyle = FontStyles.Bold;
                chTxt.color = new Color(1f, 0.80f, 0.30f, 1f);
                chTxt.alignment = TextAlignmentOptions.Center;
                chTxt.raycastTarget = false;

                _cheatGodModeButton = CreateModalButton(
                    optionsPanel.transform, "CheatGodModeButton", "Tryb debugowania (F1): WYŁĄCZONY",
                    new Vector2(0f, -50f), new Vector2(434f, 40f),
                    new Color(0.22f, 0.25f, 0.32f, 0.96f), sharedFont);
                _cheatGodModeLabel = _cheatGodModeButton.GetComponentInChildren<TMP_Text>(true);
                if (_cheatGodModeLabel != null) _cheatGodModeLabel.fontSize = 17f;
                _cheatGodModeButton.onClick.AddListener(() =>
                {
                    PlayerProgression.DebugModeEnabled = !PlayerProgression.DebugModeEnabled;
                    RefreshCheatsUI();
                    ClearUiSelection();
                });

                _cheatInfinityButton = CreateModalButton(
                    optionsPanel.transform, "CheatUnlockInfinityButton", "Odblokuj INFINITY: WYŁĄCZONE",
                    new Vector2(0f, -100f), new Vector2(434f, 40f),
                    new Color(0.22f, 0.25f, 0.32f, 0.96f), sharedFont);
                _cheatInfinityLabel = _cheatInfinityButton.GetComponentInChildren<TMP_Text>(true);
                if (_cheatInfinityLabel != null) _cheatInfinityLabel.fontSize = 17f;
                _cheatInfinityButton.onClick.AddListener(() =>
                {
                    PlayerProgression.CheatUnlockInfinity = !PlayerProgression.CheatUnlockInfinity;
                    RefreshSkillTreeUI();
                    RefreshCheatsUI();
                    ClearUiSelection();
                });

                RefreshSubtitlesOptionsUI();
                RefreshCheatsUI();
            }

            if (_resetProgressButton != null)
            {
                _resetProgressButton.onClick.RemoveAllListeners();
                _resetProgressButton.onClick.AddListener(OpenResetConfirmModal);
            }

            // Okno potwierdzenia (modal) na cały ekran w obrębie Canvas
            Transform modalParent = optionsPanel.transform.parent != null ? optionsPanel.transform.parent : optionsPanel.transform;
            Transform existingModal = modalParent.Find("ResetProgressConfirmModal");
            if (existingModal != null)
            {
                _resetConfirmModal = existingModal.gameObject;
                _resetConfirmModal.SetActive(false);
                return;
            }

            _resetConfirmModal = new GameObject("ResetProgressConfirmModal", typeof(RectTransform), typeof(Image));
            _resetConfirmModal.transform.SetParent(modalParent, false);
            RectTransform modalRt = _resetConfirmModal.GetComponent<RectTransform>();
            modalRt.anchorMin = Vector2.zero;
            modalRt.anchorMax = Vector2.one;
            modalRt.offsetMin = Vector2.zero;
            modalRt.offsetMax = Vector2.zero;
            Image backdrop = _resetConfirmModal.GetComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.07f, 0.84f);
            backdrop.raycastTarget = true;

            // Karta dialogowa
            GameObject card = new GameObject("DialogCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_resetConfirmModal.transform, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(680f, 320f);
            Image cardImg = card.GetComponent<Image>();
            cardImg.color = new Color(0.11f, 0.13f, 0.18f, 0.98f);

            // Czerwony pasek nagłówka
            GameObject topBar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(card.transform, false);
            RectTransform barRt = topBar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.sizeDelta = new Vector2(0f, 8f);
            barRt.anchoredPosition = Vector2.zero;
            Image barImg = topBar.GetComponent<Image>();
            barImg.color = new Color(0.85f, 0.22f, 0.22f, 1f);
            barImg.raycastTarget = false;

            // Tytuł
            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(card.transform, false);
            RectTransform titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(-48f, 48f);
            titleRt.anchoredPosition = new Vector2(0f, -24f);
            TMP_Text titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
            titleTxt.font = sharedFont;
            titleTxt.text = "RESET CAŁKOWITEGO POSTĘPU";
            titleTxt.fontSize = 26f;
            titleTxt.fontStyle = FontStyles.Bold;
            titleTxt.color = new Color(1f, 0.42f, 0.38f, 1f);
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.raycastTarget = false;

            // Treść ostrzeżenia
            GameObject bodyObj = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            bodyObj.transform.SetParent(card.transform, false);
            RectTransform bodyRt = bodyObj.GetComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0f, 0.5f);
            bodyRt.anchorMax = new Vector2(1f, 0.5f);
            bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.sizeDelta = new Vector2(-64f, 120f);
            bodyRt.anchoredPosition = new Vector2(0f, 10f);
            TMP_Text bodyTxt = bodyObj.GetComponent<TextMeshProUGUI>();
            bodyTxt.font = sharedFont;
            bodyTxt.text = "Czy na pewno chcesz zresetować cały postęp?\nWszystkie punkty umiejętności, ulepszenia drzewka, odblokowane dodatki u Rusznikarza oraz rekordy zostaną wyzerowane.";
            bodyTxt.fontSize = 20f;
            bodyTxt.color = new Color(0.92f, 0.94f, 0.97f, 1f);
            bodyTxt.alignment = TextAlignmentOptions.Center;
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            bodyTxt.raycastTarget = false;

            // Przycisk TAK, RESETUJ
            Button confirmBtn = CreateModalButton(
                card.transform, "ConfirmResetButton", "TAK, RESETUJ",
                new Vector2(-140f, -108f), new Vector2(240f, 52f),
                new Color(0.76f, 0.16f, 0.16f, 1f), sharedFont);
            confirmBtn.onClick.AddListener(ConfirmFullProgressReset);

            // Przycisk ANULUJ
            Button cancelBtn = CreateModalButton(
                card.transform, "CancelResetButton", "ANULUJ",
                new Vector2(140f, -108f), new Vector2(240f, 52f),
                new Color(0.24f, 0.28f, 0.36f, 1f), sharedFont);
            cancelBtn.onClick.AddListener(CloseResetConfirmModal);

            _resetConfirmModal.SetActive(false);
        }

        private static Button CreateModalButton(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, Color bgColor, TMP_FontAsset font)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = obj.GetComponent<Image>();
            img.color = bgColor;

            Button btn = obj.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;

            GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(obj.transform, false);
            RectTransform trt = txtObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 4f);
            trt.offsetMax = new Vector2(-8f, -4f);

            TMP_Text txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.text = labelText;
            txt.fontSize = 20f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            return btn;
        }

        private void OpenResetConfirmModal()
        {
            EnsureResetProgressUI();
            if (_resetConfirmModal != null)
            {
                _resetConfirmModal.transform.SetAsLastSibling();
                _resetConfirmModal.SetActive(true);
            }
            ClearUiSelection();
        }

        private void CloseResetConfirmModal()
        {
            if (_resetConfirmModal != null)
                _resetConfirmModal.SetActive(false);
            ClearUiSelection();
        }

        private void ConfirmFullProgressReset()
        {
            PlayerProgression.ResetAllProgress();
            GunsmithProgression.ResetAllProgress();
            RefreshSkillTreeUI();
            CloseResetConfirmModal();

            if (_resetStatusText != null)
                _resetStatusText.text = "Całkowity postęp został zresetowany.";
        }
    }
}
