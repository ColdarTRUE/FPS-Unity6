using System;
using FPS.Systems;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Zarządza zdrowiem gracza (HP), punktami doświadczenia (XP), poziomem postaci
/// oraz ekranem końca gry (Game Over). Podpinany pod obiekt PlayerCapsule.
/// </summary>
public class PlayerStats : MonoBehaviour
{
    [Header("Statystyki Zdrowia (HP)")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    [Tooltip("Niezniszczalność (przełączana klawiszem B).")]
    public bool isGodmode = false;

    [Header("Poziom i Doświadczenie (XP / PD)")]
    public int level = 1;
    public float currentXP = 0f;
    public float baseXpToNextLevel = 50f;
    public float xpToNextLevel = 50f;
    [Tooltip("Współczynnik krzywej rosnącego PD na każdy kolejny poziom (baseXP * growth^(level-1)).")]
    public float xpGrowthMultiplier = 1.45f;

    [Header("Referencje Systemowe (auto-wyszukiwane jeśli puste)")]
    public UpgradeManager upgradeManager;
    public WeaponController weaponController;
    public FirstPersonController firstPersonController;
    public StarterAssetsInputs starterInputs;
    public PlayerInput playerInput;

    [Header("Interfejs HUD i Game Over")]
    public Slider hpSlider;
    public TMP_Text hpText;
    public Slider xpSlider;
    public TMP_Text xpText;
    public TMP_Text levelText;
    public TMP_Text godmodeIndicatorText;
    public GameObject crosshairUI;
    public GameObject gameOverPanel;
    public Button restartButton;
    public Button mainMenuButton;

    public bool IsDead { get; private set; }
    public event Action OnPlayerDied;
    private float _healFlashUntil;
    private float _customDamageReduction;
    private float _customXpMultiplier = 1f;

    private void Awake()
    {
        if (firstPersonController == null)
            firstPersonController = GetComponent<FirstPersonController>();

        if (starterInputs == null)
            starterInputs = GetComponent<StarterAssetsInputs>();

        if (playerInput == null)
            playerInput = GetComponent<PlayerInput>();

        if (weaponController == null)
            weaponController = FindAnyObjectByType<WeaponController>();

        if (upgradeManager == null)
            upgradeManager = FindAnyObjectByType<UpgradeManager>();
    }

    private void OnEnable()
    {
        PlayerProgression.OnCheatsChanged += HandleCheatsChanged;
    }

    private void OnDisable()
    {
        PlayerProgression.OnCheatsChanged -= HandleCheatsChanged;
    }

    private void HandleCheatsChanged()
    {
        isGodmode = PlayerProgression.CheatGodMode;
        UpdateUI();
    }

    private void Start()
    {
        IsDead = false;
        isGodmode = PlayerProgression.CheatGodMode;
        CustomizationComputedBonuses customBonuses = CharacterCustomizationProgression.ComputeActiveBonuses();
        _customDamageReduction = customBonuses.damageReductionPct;
        _customXpMultiplier = customBonuses.xpMultiplier;

        maxHealth += PlayerProgression.GetBonusMaxHealth() + customBonuses.bonusMaxHp;
        currentHealth = maxHealth;

        if (firstPersonController != null)
        {
            float spdMult = PlayerProgression.GetMoveSpeedMultiplier() * customBonuses.moveSpeedMultiplier;
            firstPersonController.MoveSpeed *= spdMult;
            firstPersonController.SprintSpeed *= spdMult;
            firstPersonController.JumpHeight *= customBonuses.jumpHeightMultiplier;
        }

        PlayerStaminaAndDodge staminaComp = GetComponent<PlayerStaminaAndDodge>();
        if (staminaComp != null)
            staminaComp.MultiplyStaminaDrain(PlayerProgression.GetStaminaCostMultiplier() * customBonuses.staminaCostMultiplier);

        xpToNextLevel = PlayerProgression.CalculateXpForLevel(level, baseXpToNextLevel, xpGrowthMultiplier);
        PlayerProgression.RecordLevelReached(level);
        PlayerProgression.ApplySavedSettings();

        // Upewniamy się, że po starcie lub restarcie sceny gra działa płynnie, a kursor jest zablokowany
        Time.timeScale = 1f;
        SetPlayerControlState(true);

        _displayedHealth = currentHealth;
        _displayedXP = currentXP;
        _displayedSkillPoints = PlayerProgression.SkillPoints;
        _hudDisplayInitialized = true;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(RestartScene);
            restartButton.onClick.AddListener(RestartScene);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        UpdateUI();
    }

    private float _displayedHealth;
    private float _displayedXP;
    private float _displayedSkillPoints;
    private bool _hudDisplayInitialized;

    public float DisplayedHealth => _displayedHealth;
    public float DisplayedXP => _displayedXP;
    public float DisplayedSkillPoints => _displayedSkillPoints;

    private void Update()
    {
        UpdateSmoothHudVisuals();

        if (IsDead)
            return;

        // Klawisz B: szybki przełącznik God Mode (aktywuje też Tryb debugowania)
        if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame)
        {
            ToggleGodmode();
        }

        if (hpText != null && _healFlashUntil > 0f && Time.time >= _healFlashUntil)
        {
            _healFlashUntil = 0f;
            hpText.color = Color.white;
        }
    }

    private void UpdateSmoothHudVisuals()
    {
        if (!_hudDisplayInitialized)
            return;

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f)
            return;

        float factor = 1f - Mathf.Exp(-9f * dt);

        if (Mathf.Abs(_displayedHealth - currentHealth) > 0.02f)
            _displayedHealth = Mathf.MoveTowards(Mathf.Lerp(_displayedHealth, currentHealth, factor), currentHealth, 28f * dt);
        else
            _displayedHealth = currentHealth;

        if (Mathf.Abs(_displayedXP - currentXP) > 0.02f)
            _displayedXP = Mathf.MoveTowards(Mathf.Lerp(_displayedXP, currentXP, factor), currentXP, Mathf.Max(25f, xpToNextLevel * 0.5f) * dt);
        else
            _displayedXP = currentXP;

        float targetSkillPts = PlayerProgression.SkillPoints;
        if (Mathf.Abs(_displayedSkillPoints - targetSkillPts) > 0.01f)
            _displayedSkillPoints = Mathf.MoveTowards(Mathf.Lerp(_displayedSkillPoints, targetSkillPts, 1f - Mathf.Exp(-10f * dt)), targetSkillPts, 10f * dt);
        else
            _displayedSkillPoints = targetSkillPts;

        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHealth;
            hpSlider.value = _displayedHealth;
        }

        if (hpText != null)
            hpText.text = $"HP: {Mathf.CeilToInt(_displayedHealth)} / {Mathf.CeilToInt(maxHealth)}";

        if (xpSlider != null)
        {
            xpSlider.maxValue = xpToNextLevel;
            xpSlider.value = _displayedXP;
        }

        if (xpText != null)
            xpText.text = $"PD: {Mathf.FloorToInt(_displayedXP)} / {Mathf.CeilToInt(xpToNextLevel)}";

        if (levelText != null)
            levelText.text = $"POZIOM {level}  |  PKT UM.: {Mathf.RoundToInt(_displayedSkillPoints)}";
    }

    public void ToggleGodmode()
    {
        SetGodmode(!isGodmode);
    }

    public void SetGodmode(bool enabled)
    {
        isGodmode = enabled;
        if (enabled && !PlayerProgression.DebugModeEnabled)
            PlayerProgression.DebugModeEnabled = true;
        if (PlayerProgression.CheatGodMode != enabled)
            PlayerProgression.CheatGodMode = enabled;
        UpdateUI();
    }

    /// <summary>
    /// Dodaje punkty doświadczenia. Po przekroczeniu progu zwiększa poziom,
    /// skaluje wymagane XP i wywołuje ekran wyboru ulepszeń.
    /// </summary>
    public void AddXP(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        currentXP += amount * _customXpMultiplier;

        while (currentXP >= xpToNextLevel)
        {
            currentXP -= xpToNextLevel;
            level++;
            xpToNextLevel = PlayerProgression.CalculateXpForLevel(level, baseXpToNextLevel, xpGrowthMultiplier);

            // Za każdy zdobyty poziom gracz otrzymuje 1 trwały punkt umiejętności do drzewka
            PlayerProgression.RecordLevelReached(level);
            PlayerProgression.AddSkillPoints(1);

            if (upgradeManager != null)
                upgradeManager.TriggerLevelUp();
        }

        UpdateUI();
    }

    /// <summary>
    /// Zadaje obrażenia graczowi. Przy spadku HP do 0 uruchamia ekran Game Over.
    /// </summary>
    public void TakeDamage(float amount)
    {
        if (IsDead || isGodmode || amount <= 0f)
            return;

        float reducedDamage = amount * (1f - Mathf.Clamp(_customDamageReduction, 0f, 0.50f));
        currentHealth = Mathf.Max(0f, currentHealth - reducedDamage);
        UpdateUI();

        if (currentHealth <= 0f)
            Die();
        else if (maxHealth > 0f)
            FPS.Systems.Audio.ArenaAnnouncer.NotifyLowHealth(currentHealth / maxHealth);
    }

    /// <summary>
    /// Leczy gracza o podaną wartość (np. z wampiryzmu lub karty ulepszenia), nie przekraczając maxHealth.
    /// </summary>
    public void Heal(float amount)
    {
        HealAndReturnAmount(amount);
    }

    /// <summary>
    /// Leczy gracza nie przekraczając maxHealth, zwraca faktycznie odzyskaną liczbę HP i uruchamia krótki zielony błysk HUD.
    /// </summary>
    public float HealAndReturnAmount(float amount)
    {
        if (IsDead || amount <= 0f)
            return 0f;

        float before = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        float gained = currentHealth - before;

        if (gained > 0.01f && hpText != null)
        {
            hpText.color = new Color(0.3f, 1f, 0.5f, 1f);
            _healFlashUntil = Time.time + 0.35f;
        }

        UpdateUI();
        return gained;
    }

    /// <summary>
    /// Zwiększa maksymalne HP i jednocześnie leczy gracza.
    /// </summary>
    public void IncreaseMaxHealth(float bonusMaxHP, float healAmount)
    {
        if (IsDead)
            return;

        maxHealth += bonusMaxHP;
        currentHealth = Mathf.Min(maxHealth, currentHealth + healAmount);
        UpdateUI();
    }

    /// <summary>
    /// Włącza lub wyłącza sterowanie postacią, kamerą i bronią z pakietu Starter Assets.
    /// Gdy allowGravityAndReloadInMenu == true (np. otwarty ekwipunek TAB), zachowuje działanie grawitacji i przeładowania w tle.
    /// </summary>
    public void SetPlayerControlState(bool active, bool allowGravityAndReloadInMenu = false)
    {
        if (starterInputs != null)
        {
            starterInputs.cursorLocked = active;
            starterInputs.cursorInputForLook = active;

            if (!active)
            {
                starterInputs.move = Vector2.zero;
                starterInputs.look = Vector2.zero;
                starterInputs.jump = false;
                starterInputs.sprint = false;
            }
        }

        if (firstPersonController != null)
            firstPersonController.enabled = active || allowGravityAndReloadInMenu;

        if (playerInput != null)
            playerInput.enabled = active;

        if (weaponController != null)
            weaponController.enabled = active || allowGravityAndReloadInMenu;

        if (crosshairUI != null)
            crosshairUI.SetActive(active);

        Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !active;
    }

    private void Die()
    {
        IsDead = true;
        Time.timeScale = 0f;

        SetPlayerControlState(false);

        if (upgradeManager != null)
            upgradeManager.ForceCloseOnDeath();

        if (godmodeIndicatorText != null)
            godmodeIndicatorText.gameObject.SetActive(false);

        OnPlayerDied?.Invoke();

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
        }
    }

    /// <summary>
    /// Metoda podpinana pod przycisk Restart na ekranie Game Over.
    /// </summary>
    public void RestartScene()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("MainMenu");
    }

    public void UpdateUI()
    {
        if (!_hudDisplayInitialized)
        {
            _displayedHealth = currentHealth;
            _displayedXP = currentXP;
            _displayedSkillPoints = PlayerProgression.SkillPoints;
            _hudDisplayInitialized = true;
        }

        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHealth;
            hpSlider.value = _displayedHealth;
        }

        if (hpText != null)
            hpText.text = $"HP: {Mathf.CeilToInt(_displayedHealth)} / {Mathf.CeilToInt(maxHealth)}";

        if (xpSlider != null)
        {
            xpSlider.maxValue = xpToNextLevel;
            xpSlider.value = _displayedXP;
        }

        if (xpText != null)
            xpText.text = $"PD: {Mathf.FloorToInt(_displayedXP)} / {Mathf.CeilToInt(xpToNextLevel)}";

        if (levelText != null)
            levelText.text = $"POZIOM {level}  |  PKT UM.: {Mathf.RoundToInt(_displayedSkillPoints)}";

        if (godmodeIndicatorText != null)
        {
            // Gdy aktywny jest zunifikowany znacznik DebugModeOverlayUI, nie dublujemy napisu na HUD-zie
            bool handledByDebugOverlay = FPS.Systems.UI.DebugModeOverlayUI.Instance != null;
            bool showGod = isGodmode && !IsDead && !handledByDebugOverlay;
            godmodeIndicatorText.gameObject.SetActive(showGod);
            if (showGod)
                godmodeIndicatorText.text = "GODMODE: ON";
        }
    }
}
