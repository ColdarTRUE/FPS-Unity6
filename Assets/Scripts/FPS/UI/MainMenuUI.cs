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
        [Header("Scena areny (Singleplayer)")]
        [SerializeField] private string arenaSceneName = "SampleScene";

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

        private void Awake()
        {
            if (playButton != null) playButton.onClick.AddListener(ShowPlayModePanel);
            if (skillTreeButton != null) skillTreeButton.onClick.AddListener(ShowSkillTreePanel);
            if (gunsmithButton != null) gunsmithButton.onClick.AddListener(ShowGunsmithPanel);
            if (optionsButton != null) optionsButton.onClick.AddListener(ShowOptionsPanel);

            if (singleplayerButton != null) singleplayerButton.onClick.AddListener(StartSingleplayer);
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
            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(PlayerProgression.MasterVolume);
            UpdateVolumeLabel(PlayerProgression.MasterVolume);
            SetPanels(main: false, playMode: false, skillTree: false, gunsmith: false, options: true);
        }

        public void StartSingleplayer()
        {
            Time.timeScale = 1f;
            PlayerProgression.ApplySavedSettings();
            SceneManager.LoadScene(arenaSceneName);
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

        private void RefreshSkillTreeUI()
        {
            int points = PlayerProgression.SkillPoints;
            int highestLevel = PlayerProgression.HighestLevelReached;
            bool infinityUnlocked = PlayerProgression.IsInfinityUnlocked;

            if (skillPointsText != null)
                skillPointsText.text = $"Punkty umiejętności: {points}  |  Najwyższy poziom: {highestLevel}";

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

        private void SetPanels(bool main, bool playMode, bool skillTree, bool gunsmith, bool options)
        {
            if (mainPanel != null) mainPanel.SetActive(main);
            if (playModePanel != null) playModePanel.SetActive(playMode);
            if (skillTreePanel != null) skillTreePanel.SetActive(skillTree);
            if (gunsmithPanel != null) gunsmithPanel.SetActive(gunsmith);
            if (optionsPanel != null) optionsPanel.SetActive(options);
        }
    }
}
