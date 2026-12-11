using System;
using System.Collections.Generic;
using FPS.Systems;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// System ulepszeń roguelike wywoływany przy awansie na kolejny poziom.
/// Pauzuje grę, odblokowuje kursor, wyłącza kontroler First Person, losuje 3 unikalne karty
/// i po wyborze aplikuje ulepszenie oraz przywraca rozgrywkę.
/// </summary>
public class UpgradeManager : MonoBehaviour
{
    public enum UpgradeType
    {
        DamagePercent,
        FireRatePercent,
        MoveSpeedPercent,
        MaxHealthAndHeal,
        Multishot,
        Lifesteal,
        Piercing,
        LargerMagazine,
        FasterReload,
        MoreFoundAmmo,
        EfficientAmmoCrafting,
        TrapDurability,
        TrapDamage,
        ElectricTrapDurability,
        ElectricTrapDamage,
        StaminaEfficiency,
        BurnBullets,
        FreezeBullets,
        PoisonFloorTrap,
        MeleeDamage,
        MeleeRange,
        MeleeCleave,
        MeleeSpeedAndKnockback,
        PickupRadius,
        MeleeStun
    }

    public enum UpgradeRarity
    {
        Common,     // Szara (powszechna)
        Uncommon,   // Zielona (niepospolita)
        Rare,       // Niebieska (rzadka)
        Epic,       // Fioletowa (epicka)
        Legendary   // Czerwona (legendarna)
    }

    [Serializable]
    public class UpgradeCardData
    {
        public string title;
        [TextArea(2, 3)]
        public string description;
        public UpgradeType type;
        public float value;
        public UpgradeRarity rarity = UpgradeRarity.Common;
    }

    public class AcquiredRunUpgrade
    {
        public UpgradeType type;
        public string title;
        public string description;
        public int stacks;
    }

    [Header("Interfejs Kart Ulepszeń (Level-Up UI)")]
    public GameObject upgradePanel;
    [Tooltip("3 przyciski kart na panelu ulepszeń.")]
    public Button[] cardButtons = new Button[3];
    [Tooltip("Teksty na 3 kartach (jeśli puste, zostaną pobrane automatycznie z dzieci przycisków).")]
    public TMP_Text[] cardTexts = new TMP_Text[3];
    [Tooltip("Przycisk Reroll ulepszeń (odblokowywany w Drzewku Umiejętności 0/2 -> 2/2).")]
    public Button rerollButton;
    public TMP_Text rerollButtonText;

    [Header("Dźwięk awansu poziomu (Level Up)")]
    public AudioClip levelUpClip;
    [SerializeField] private AudioSource levelUpAudioSource;

    [Header("Referencje Gracza i Broni (auto-wyszukiwane jeśli puste)")]
    public PlayerStats playerStats;
    public WeaponController weaponController;
    public FirstPersonController firstPersonController;
    public AmmoPool ammoPool;
    public TrapUpgradeStats trapUpgradeStats;
    public PlayerStaminaAndDodge staminaAndDodge;
    public WeaponHotbarController hotbarController;
    public PlayerInteractor playerInteractor;

    [Header("Pula Kart Ulepszeń")]
    public List<UpgradeCardData> upgradePool = new List<UpgradeCardData>();

    public const int MaxMultishotStacks = 2;
    public const int MaxStandardUpgradeLevel = 5;

    public static int GetMaxLevelForUpgrade(UpgradeType type)
    {
        return type == UpgradeType.Multishot ? MaxMultishotStacks : MaxStandardUpgradeLevel;
    }

    public static UpgradeRarity GetMinRarityForUpgrade(UpgradeType type)
    {
        switch (type)
        {
            // Wyłącznie Czerwona (Legendarna)
            case UpgradeType.Multishot:
            case UpgradeType.DamagePercent:
            case UpgradeType.FireRatePercent:
            case UpgradeType.Piercing:
            case UpgradeType.BurnBullets:
            case UpgradeType.FreezeBullets:
            case UpgradeType.Lifesteal:
                return UpgradeRarity.Legendary;

            // Wyłącznie Fioletowa (Epicka)
            case UpgradeType.MaxHealthAndHeal:
            case UpgradeType.MeleeDamage:
            case UpgradeType.MeleeCleave:
            case UpgradeType.MeleeStun:
            case UpgradeType.TrapDamage:
            case UpgradeType.ElectricTrapDamage:
            case UpgradeType.PoisonFloorTrap:
                return UpgradeRarity.Epic;

            // Wyłącznie Niebieska (Rzadka)
            case UpgradeType.LargerMagazine:
            case UpgradeType.FasterReload:
            case UpgradeType.MoveSpeedPercent:
            case UpgradeType.MeleeRange:
            case UpgradeType.MeleeSpeedAndKnockback:
            case UpgradeType.TrapDurability:
            case UpgradeType.ElectricTrapDurability:
                return UpgradeRarity.Rare;

            // Szara / Zielona (ekonomiczne i pomocnicze)
            default:
                return UpgradeRarity.Common;
        }
    }

    public static UpgradeRarity GetMaxRarityForUpgrade(UpgradeType type)
    {
        switch (type)
        {
            // Wyłącznie Czerwona (Legendarna)
            case UpgradeType.Multishot:
            case UpgradeType.DamagePercent:
            case UpgradeType.FireRatePercent:
            case UpgradeType.Piercing:
            case UpgradeType.BurnBullets:
            case UpgradeType.FreezeBullets:
            case UpgradeType.Lifesteal:
                return UpgradeRarity.Legendary;

            // Wyłącznie Fioletowa (Epicka)
            case UpgradeType.MaxHealthAndHeal:
            case UpgradeType.MeleeDamage:
            case UpgradeType.MeleeCleave:
            case UpgradeType.MeleeStun:
            case UpgradeType.TrapDamage:
            case UpgradeType.ElectricTrapDamage:
            case UpgradeType.PoisonFloorTrap:
                return UpgradeRarity.Epic;

            // Wyłącznie Niebieska (Rzadka)
            case UpgradeType.LargerMagazine:
            case UpgradeType.FasterReload:
            case UpgradeType.MoveSpeedPercent:
            case UpgradeType.MeleeRange:
            case UpgradeType.MeleeSpeedAndKnockback:
            case UpgradeType.TrapDurability:
            case UpgradeType.ElectricTrapDurability:
                return UpgradeRarity.Rare;

            // Szara / Zielona (nigdy niebieska, fioletowa ani czerwona)
            default:
                return UpgradeRarity.Uncommon;
        }
    }

    public static bool IsRarityAllowedForUpgrade(UpgradeType type, UpgradeRarity rarity)
    {
        return rarity >= GetMinRarityForUpgrade(type) && rarity <= GetMaxRarityForUpgrade(type);
    }

    public static UpgradeRarity ClampRarityForUpgrade(UpgradeType type, UpgradeRarity rarity)
    {
        UpgradeRarity minR = GetMinRarityForUpgrade(type);
        UpgradeRarity maxR = GetMaxRarityForUpgrade(type);
        if (rarity < minR) return minR;
        if (rarity > maxR) return maxR;
        return rarity;
    }

    private readonly UpgradeCardData[] _currentOfferedCards = new UpgradeCardData[3];
    private readonly List<AcquiredRunUpgrade> _acquiredUpgrades = new List<AcquiredRunUpgrade>();
    private int _pendingLevelUps = 0;
    private static UpgradeManager _activeInstance;
    private bool _isPanelOpen = false;
    private int _remainingRerolls = 0;
    private int _maxRerollsThisRun = 0;

    public static bool IsUpgradeScreenOpen =>
        _activeInstance != null
        && _activeInstance._isPanelOpen
        && _activeInstance.upgradePanel != null
        && _activeInstance.upgradePanel.activeInHierarchy;
    public IReadOnlyList<AcquiredRunUpgrade> AcquiredUpgrades => _acquiredUpgrades;
    public event Action OnUpgradesChanged;
    public event Action<bool> OnUpgradeScreenToggled;

    private void Reset()
    {
        PopulateDefaultUpgrades();
    }

    private void Awake()
    {
        _activeInstance = this;
        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        if (weaponController == null)
            weaponController = FindAnyObjectByType<WeaponController>();

        if (firstPersonController == null)
            firstPersonController = FindAnyObjectByType<FirstPersonController>();

        if (ammoPool == null)
            ammoPool = FindAnyObjectByType<AmmoPool>();

        if (trapUpgradeStats == null)
            trapUpgradeStats = FindAnyObjectByType<TrapUpgradeStats>();

        if (staminaAndDodge == null)
            staminaAndDodge = FindAnyObjectByType<PlayerStaminaAndDodge>();

        if (hotbarController == null)
            hotbarController = FindAnyObjectByType<WeaponHotbarController>();

        if (playerInteractor == null)
            playerInteractor = FindAnyObjectByType<PlayerInteractor>();

        if (levelUpAudioSource == null)
        {
            levelUpAudioSource = gameObject.AddComponent<AudioSource>();
            levelUpAudioSource.playOnAwake = false;
            levelUpAudioSource.spatialBlend = 0f;
        }

        _maxRerollsThisRun = PlayerProgression.GetMaxRerollsPerRun();
        _remainingRerolls = _maxRerollsThisRun;

        if (upgradePool == null || upgradePool.Count < 3)
            PopulateDefaultUpgrades();

        SetupButtons();

        if (upgradePanel != null)
            upgradePanel.SetActive(false);

        _isPanelOpen = false;
    }

    private void OnDestroy()
    {
        if (_activeInstance == this)
            _activeInstance = null;
        _isPanelOpen = false;
    }

    private void SetupButtons()
    {
        if (cardTexts == null || cardTexts.Length < cardButtons.Length)
            cardTexts = new TMP_Text[cardButtons.Length];

        for (int i = 0; i < cardButtons.Length; i++)
        {
            Button btn = cardButtons[i];
            if (btn == null)
                continue;

            if (cardTexts[i] == null)
                cardTexts[i] = btn.GetComponentInChildren<TMP_Text>(true);

            int slotIndex = i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => SelectCard(slotIndex));
        }

        if (rerollButton != null)
        {
            if (rerollButtonText == null)
                rerollButtonText = rerollButton.GetComponentInChildren<TMP_Text>(true);

            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(TryRerollCards);
        }
    }

    public void TryRerollCards()
    {
        if (!_isPanelOpen || _remainingRerolls <= 0)
            return;

        _remainingRerolls--;
        DrawThreeUniqueCards();
        UpdateRerollButtonUI();
    }

    private void UpdateRerollButtonUI()
    {
        if (rerollButton == null)
            return;

        bool hasRerollSkill = _maxRerollsThisRun > 0;
        rerollButton.gameObject.SetActive(hasRerollSkill);
        rerollButton.interactable = hasRerollSkill && _remainingRerolls > 0;

        if (rerollButtonText != null)
            rerollButtonText.text = $"REROLL ({_remainingRerolls}/{_maxRerollsThisRun})";
    }

    /// <summary>
    /// Wywoływane przez PlayerStats przy każdym wbiciu poziomu.
    /// Obsługuje kolejkowanie, jeśli gracz zdobędzie kilka poziomów naraz.
    /// </summary>
    public void TriggerLevelUp()
    {
        if (playerStats != null && playerStats.IsDead)
            return;

        _pendingLevelUps++;

        if (!_isPanelOpen)
            OpenUpgradeScreen();
    }

    private void OpenUpgradeScreen()
    {
        _activeInstance = this;
        _isPanelOpen = true;
        if (upgradePanel != null)
            upgradePanel.SetActive(true);
        OnUpgradeScreenToggled?.Invoke(true);

        // Pauzujemy czas gry i wyłączamy sterowanie ruchem/kamerą/bronią oraz odblokowujemy kursor
        Time.timeScale = 0f;

        if (playerStats != null)
        {
            playerStats.SetPlayerControlState(false);
        }
        else
        {
            if (firstPersonController != null)
                firstPersonController.enabled = false;

            if (weaponController != null)
                weaponController.enabled = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        DrawThreeUniqueCards();
        UpdateRerollButtonUI();

        if (levelUpClip != null && levelUpAudioSource != null)
        {
            levelUpAudioSource.PlayOneShot(levelUpClip, 0.85f);
        }

        if (upgradePanel != null)
            upgradePanel.SetActive(true);
    }

    private bool IsUpgradeEligible(UpgradeCardData card)
    {
        if (card == null)
            return false;

        // Twardy limit poziomu: 5/5 dla standardowych kart, 2/2 dla Wielostrzału (po osiągnięciu limitu znika z puli)
        if (GetAcquiredStacks(card.type) >= GetMaxLevelForUpgrade(card.type))
            return false;

        bool hasFirearm = hotbarController != null && hotbarController.HasAnyFirearmUnlocked;

        switch (card.type)
        {
            case UpgradeType.DamagePercent:
            case UpgradeType.FireRatePercent:
            case UpgradeType.Multishot:
            case UpgradeType.Piercing:
            case UpgradeType.LargerMagazine:
            case UpgradeType.FasterReload:
            case UpgradeType.MoreFoundAmmo:
            case UpgradeType.EfficientAmmoCrafting:
            case UpgradeType.BurnBullets:
            case UpgradeType.FreezeBullets:
                return hasFirearm;

            default:
                return true;
        }
    }

    public int GetAcquiredStacks(UpgradeType type)
    {
        for (int i = 0; i < _acquiredUpgrades.Count; i++)
        {
            if (_acquiredUpgrades[i].type == type)
                return _acquiredUpgrades[i].stacks;
        }
        return 0;
    }

    private void DrawThreeUniqueCards()
    {
        // Filtrujemy pulę (np. ukrywamy karty broni palnej dopóki gracz nie zdobędzie pistoletu/karabinu)
        List<UpgradeCardData> poolCopy = new List<UpgradeCardData>();
        for (int i = 0; i < upgradePool.Count; i++)
        {
            if (IsUpgradeEligible(upgradePool[i]))
                poolCopy.Add(upgradePool[i]);
        }

        int cardsToDraw = Mathf.Min(cardButtons.Length, poolCopy.Count);

        for (int i = 0; i < cardsToDraw; i++)
        {
            UpgradeRarity rolledRarity = RollUpgradeRarity();

            // Wybieramy kartę z pozostałej puli zgodną z wylosowaną rzadkością
            // (np. Wielostrzał wyłącznie Czerwona, Zasięg zbierania nigdy Czerwona/Fioletowa)
            int chosenIndex = -1;
            int randomStart = UnityEngine.Random.Range(i, poolCopy.Count);
            for (int offset = 0; offset < poolCopy.Count - i; offset++)
            {
                int candidateIdx = i + ((randomStart - i + offset) % (poolCopy.Count - i));
                UpgradeCardData candidate = poolCopy[candidateIdx];
                if (!IsRarityAllowedForUpgrade(candidate.type, rolledRarity))
                    continue;
                chosenIndex = candidateIdx;
                break;
            }
            if (chosenIndex < 0)
            {
                chosenIndex = i;
                rolledRarity = ClampRarityForUpgrade(poolCopy[chosenIndex].type, rolledRarity);
            }

            (poolCopy[i], poolCopy[chosenIndex]) = (poolCopy[chosenIndex], poolCopy[i]);

            UpgradeRarity finalRarity = ClampRarityForUpgrade(poolCopy[i].type, rolledRarity);
            UpgradeCardData offered = CreateScaledOfferedCard(poolCopy[i], finalRarity);
            _currentOfferedCards[i] = offered;

            if (cardButtons[i] != null)
            {
                cardButtons[i].gameObject.SetActive(true);
                ApplyRarityVisualToCardButton(cardButtons[i], offered.rarity);
            }

            if (cardTexts[i] != null)
            {
                string rarityLabel = GetRarityDisplayName(offered.rarity);
                string rarityHex = GetRarityHexColor(offered.rarity);
                cardTexts[i].color = Color.white;
                cardTexts[i].text =
                    $"<size=72%><color={rarityHex}><b>[{rarityLabel}]</b></color></size>\n" +
                    $"<b>{offered.title}</b>\n" +
                    $"<size=72%><color=#E2E8F0>{offered.description}</color></size>";
            }
        }

        for (int i = cardsToDraw; i < cardButtons.Length; i++)
        {
            if (cardButtons[i] != null)
                cardButtons[i].gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Aplikuje wybraną kartę ulepszenia po kliknięciu przycisku UI.
    /// </summary>
    public void SelectCard(int slotIndex)
    {
        if (!_isPanelOpen || slotIndex < 0 || slotIndex >= _currentOfferedCards.Length)
            return;

        UpgradeCardData chosen = _currentOfferedCards[slotIndex];
        if (chosen != null)
            ApplyUpgrade(chosen);

        _pendingLevelUps = Mathf.Max(0, _pendingLevelUps - 1);

        // Jeśli w kolejce czeka jeszcze jeden poziom, losujemy kolejne 3 karty; w przeciwnym razie wznawiamy grę
        if (_pendingLevelUps > 0 && (playerStats == null || !playerStats.IsDead))
        {
            DrawThreeUniqueCards();
        }
        else
        {
            CloseUpgradeScreen();
            FPS.Systems.Audio.ArenaAnnouncer.NotifyUpgradePicked();
        }
    }

    private void ApplyUpgrade(UpgradeCardData card)
    {
        RecordAcquiredUpgrade(card);

        switch (card.type)
        {
            case UpgradeType.DamagePercent:
                if (weaponController != null)
                    weaponController.damage *= (1f + card.value / 100f);
                break;

            case UpgradeType.FireRatePercent:
                if (weaponController != null)
                    weaponController.fireRate = Mathf.Min(18f, weaponController.fireRate * (1f + card.value / 100f));
                break;

            case UpgradeType.MoveSpeedPercent:
                if (firstPersonController != null)
                {
                    float multiplier = 1f + card.value / 100f;
                    firstPersonController.MoveSpeed *= multiplier;
                    firstPersonController.SprintSpeed *= multiplier;
                }
                break;

            case UpgradeType.MaxHealthAndHeal:
                if (playerStats != null)
                    playerStats.IncreaseMaxHealth(card.value, card.value);
                break;

            case UpgradeType.Multishot:
                if (weaponController != null)
                    weaponController.pelletCount = Mathf.Min(1 + MaxMultishotStacks, weaponController.pelletCount + 1);
                break;

            case UpgradeType.Lifesteal:
                if (weaponController != null)
                    weaponController.lifesteal = Mathf.Min(5f, weaponController.lifesteal + card.value);
                break;

            case UpgradeType.Piercing:
                if (weaponController != null)
                {
                    int lvl = GetAcquiredStacks(UpgradeType.Piercing);
                    // Progi przebicia: +1 na 1/5, +2 na 3/5, +3 na 5/5 (łącznie +3 na 5/5)
                    int targetPierce = lvl >= 5 ? 3 : (lvl >= 3 ? 2 : 1);
                    if (weaponController.piercingCount < targetPierce)
                        weaponController.piercingCount = targetPierce;
                    else
                        weaponController.damage *= 1.04f; // drobny bonus penetracji na progach pośrednich 2/5 i 4/5
                }
                break;

            case UpgradeType.LargerMagazine:
                if (weaponController != null)
                {
                    int addRounds = Mathf.Max(1, Mathf.RoundToInt(weaponController.magazineCapacity * (card.value / 100f)));
                    weaponController.IncreaseMagazineCapacity(addRounds);
                }
                break;

            case UpgradeType.FasterReload:
                if (weaponController != null)
                    weaponController.MultiplyReloadDuration(1f - Mathf.Clamp(card.value, 1f, 80f) / 100f);
                break;

            case UpgradeType.MoreFoundAmmo:
                if (ammoPool != null)
                    ammoPool.pickupAmmoMultiplier += card.value / 100f;
                break;

            case UpgradeType.EfficientAmmoCrafting:
                if (ammoPool != null)
                    ammoPool.craftedAmmoMultiplier += card.value / 100f;
                break;

            case UpgradeType.TrapDurability:
                if (trapUpgradeStats != null)
                    trapUpgradeStats.AddBonusDurability(Mathf.RoundToInt(card.value));
                break;

            case UpgradeType.TrapDamage:
                if (trapUpgradeStats != null)
                    trapUpgradeStats.AddBonusDamage(card.value);
                break;

            case UpgradeType.ElectricTrapDurability:
                if (trapUpgradeStats != null)
                    trapUpgradeStats.AddElectricBonusDurability(Mathf.RoundToInt(card.value));
                break;

            case UpgradeType.ElectricTrapDamage:
                if (trapUpgradeStats != null)
                    trapUpgradeStats.AddElectricBonusDamage(card.value);
                break;

            case UpgradeType.StaminaEfficiency:
                if (staminaAndDodge != null)
                    staminaAndDodge.MultiplyStaminaDrain(1f - Mathf.Clamp(card.value, 5f, 70f) / 100f);
                break;

            case UpgradeType.BurnBullets:
                if (weaponController != null)
                    weaponController.burnChance = Mathf.Clamp01(weaponController.burnChance + card.value / 100f);
                break;

            case UpgradeType.FreezeBullets:
                if (weaponController != null)
                    weaponController.freezeChance = Mathf.Clamp01(weaponController.freezeChance + card.value / 100f);
                break;

            case UpgradeType.PoisonFloorTrap:
                if (trapUpgradeStats != null)
                    trapUpgradeStats.AddFloorTrapPoison(card.value);
                break;

            case UpgradeType.MeleeDamage:
                if (weaponController != null)
                    weaponController.meleeDamage += card.value;
                break;

            case UpgradeType.MeleeRange:
                if (weaponController != null)
                    weaponController.meleeRange += card.value;
                break;

            case UpgradeType.MeleeCleave:
                if (weaponController != null)
                {
                    int lvl = GetAcquiredStacks(UpgradeType.MeleeCleave);
                    // Progi obszarowe: +1 cel na 1/5, 3/5, 5/5 (łącznie +3 cele na 5/5)
                    int bonusTargets = lvl >= 5 ? 3 : (lvl >= 3 ? 2 : 1);
                    weaponController.meleeMaxTargets = Mathf.Max(weaponController.meleeMaxTargets, 1 + bonusTargets);
                    if (lvl == 2 || lvl == 4)
                        weaponController.meleeDamage += 3f;
                }
                break;

            case UpgradeType.MeleeSpeedAndKnockback:
                if (weaponController != null)
                {
                    weaponController.meleeSwingCooldown = Mathf.Max(0.22f, weaponController.meleeSwingCooldown * (1f - Mathf.Clamp(card.value, 1f, 30f) / 100f));
                    weaponController.meleeKnockback *= 1.08f;
                }
                break;

            case UpgradeType.PickupRadius:
                if (playerInteractor != null)
                    playerInteractor.IncreasePickupRadius(card.value);
                break;

            case UpgradeType.MeleeStun:
                if (weaponController != null)
                    weaponController.meleeStunChance = Mathf.Clamp01(weaponController.meleeStunChance + card.value / 100f);
                break;
        }

        OnUpgradesChanged?.Invoke();
    }

    private static UpgradeRarity RollUpgradeRarity()
    {
        // Wagi losowania dopasowane do twardych progów rzadkości kart:
        // Szara 18%, Zielona 18%, Niebieska 28%, Fioletowa 22%, Czerwona 14%
        float roll = UnityEngine.Random.value * 100f;
        if (roll < 18f) return UpgradeRarity.Common;
        if (roll < 36f) return UpgradeRarity.Uncommon;
        if (roll < 64f) return UpgradeRarity.Rare;
        if (roll < 86f) return UpgradeRarity.Epic;
        return UpgradeRarity.Legendary;
    }

    private static float GetRarityMultiplier(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Uncommon:  return 1.30f;
            case UpgradeRarity.Rare:      return 1.65f;
            case UpgradeRarity.Epic:      return 2.10f;
            case UpgradeRarity.Legendary: return 2.70f;
            default:                      return 1.00f;
        }
    }

    private static string GetRarityDisplayName(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Uncommon:  return "NIEPOSPOLITA";
            case UpgradeRarity.Rare:      return "RZADKA";
            case UpgradeRarity.Epic:      return "EPICKA";
            case UpgradeRarity.Legendary: return "LEGENDARNA";
            default:                      return "POWSZECHNA";
        }
    }

    private static string GetRarityHexColor(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Uncommon:  return "#4ADE80"; // Zielona
            case UpgradeRarity.Rare:      return "#38BDF8"; // Niebieska
            case UpgradeRarity.Epic:      return "#C084FC"; // Fioletowa
            case UpgradeRarity.Legendary: return "#FF4D4F"; // Czerwona
            default:                      return "#CBD5E1"; // Szara
        }
    }

    private static Color GetRarityBorderColor(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Uncommon:  return new Color(0.29f, 0.87f, 0.50f, 0.95f);
            case UpgradeRarity.Rare:      return new Color(0.22f, 0.74f, 0.97f, 0.95f);
            case UpgradeRarity.Epic:      return new Color(0.75f, 0.52f, 0.99f, 0.95f);
            case UpgradeRarity.Legendary: return new Color(1.00f, 0.30f, 0.31f, 0.98f);
            default:                      return new Color(0.68f, 0.74f, 0.80f, 0.88f);
        }
    }

    private static Color GetRarityBackgroundColor(UpgradeRarity rarity)
    {
        switch (rarity)
        {
            case UpgradeRarity.Uncommon:  return new Color(0.08f, 0.21f, 0.13f, 0.96f);
            case UpgradeRarity.Rare:      return new Color(0.07f, 0.16f, 0.26f, 0.96f);
            case UpgradeRarity.Epic:      return new Color(0.18f, 0.09f, 0.26f, 0.96f);
            case UpgradeRarity.Legendary: return new Color(0.27f, 0.07f, 0.08f, 0.97f);
            default:                      return new Color(0.14f, 0.16f, 0.19f, 0.95f);
        }
    }

    private static void ApplyRarityVisualToCardButton(Button btn, UpgradeRarity rarity)
    {
        if (btn == null)
            return;

        Color bg = GetRarityBackgroundColor(rarity);
        Color border = GetRarityBorderColor(rarity);

        Image img = btn.GetComponent<Image>();
        if (img != null)
            img.color = bg;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cb.selectedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        btn.colors = cb;

        Outline outline = btn.GetComponent<Outline>();
        if (outline == null)
            outline = btn.gameObject.AddComponent<Outline>();

        outline.effectColor = border;
        outline.effectDistance = new Vector2(3f, -3f);
        outline.useGraphicAlpha = false;
    }

    private UpgradeCardData CreateScaledOfferedCard(UpgradeCardData baseCard, UpgradeRarity rarity)
    {
        int maxLvl = GetMaxLevelForUpgrade(baseCard.type);
        int nextLvl = Mathf.Min(maxLvl, GetAcquiredStacks(baseCard.type) + 1);
        float scaled = baseCard.value;
        string title = baseCard.title;
        string desc = baseCard.description;

        switch (baseCard.type)
        {
            case UpgradeType.DamagePercent:
                scaled = 8f;
                title = $"+8% Obrażeń ({nextLvl}/{maxLvl})";
                desc = "Zwiększa obrażenia pocisków o +8% (łącznie +40% na 5/5).";
                break;

            case UpgradeType.FireRatePercent:
                scaled = 6f;
                title = $"+6% Szybkostrzelności ({nextLvl}/{maxLvl})";
                desc = "Zwiększa szybkostrzelność broni palnej o +6% (łącznie +30% na 5/5).";
                break;

            case UpgradeType.MoveSpeedPercent:
                scaled = 4f;
                title = $"+4% Prędkości ruchu ({nextLvl}/{maxLvl})";
                desc = "Zwiększa prędkość chodu i sprintu o +4% (łącznie +20% na 5/5).";
                break;

            case UpgradeType.MaxHealthAndHeal:
                scaled = 15f;
                title = $"+15 Max HP i leczenie ({nextLvl}/{maxLvl})";
                desc = "Zwiększa Max HP o +15 i natychmiast leczy +15 HP (łącznie +75 na 5/5).";
                break;

            case UpgradeType.Multishot:
                scaled = 1f;
                title = $"Wielostrzał +1 ({nextLvl}/{MaxMultishotStacks})";
                desc = "Broń wystrzeliwuje +1 dodatkowy pocisk naraz w lekkim wachlarzu (wyłącznie czerwona, max +2).";
                break;

            case UpgradeType.Lifesteal:
                scaled = 1f;
                title = $"Wampiryzm +1 HP ({nextLvl}/{maxLvl})";
                desc = "Każde zabójstwo zombie leczy +1 HP (łącznie +5 HP/zabójstwo na 5/5).";
                break;

            case UpgradeType.Piercing:
                scaled = 1f;
                title = $"Przebicie ({nextLvl}/{maxLvl})";
                desc = (nextLvl == 1 || nextLvl == 3 || nextLvl == 5)
                    ? "Pociski przebijają +1 dodatkowego wroga (+1 na 1/5, +2 na 3/5, +3 na 5/5)."
                    : "Wzmacnia penetrację pocisków (+4% DMG; kolejny próg przebicia na następnym poziomie).";
                break;

            case UpgradeType.LargerMagazine:
                scaled = 15f;
                title = $"Większy magazynek +15% ({nextLvl}/{maxLvl})";
                desc = "Zwiększa pojemność magazynka / tuby strzelby o +15% (łącznie +75% na 5/5).";
                break;

            case UpgradeType.FasterReload:
                scaled = 6f;
                title = $"Szybsze przeładowanie -6% ({nextLvl}/{maxLvl})";
                desc = "Skraca czas przeładowania (i ładowania naboju) o -6% (łącznie -30% na 5/5).";
                break;

            case UpgradeType.MoreFoundAmmo:
                scaled = 10f;
                title = $"Więcej amunicji +10% ({nextLvl}/{maxLvl})";
                desc = "Zwiększa ilość znajdowanej amunicji o +10% (łącznie +50% na 5/5).";
                break;

            case UpgradeType.EfficientAmmoCrafting:
                scaled = 10f;
                title = $"Crafting amunicji +10% ({nextLvl}/{maxLvl})";
                desc = "Zwiększa ilość amunicji z craftingu o +10% (łącznie +50% na 5/5).";
                break;

            case UpgradeType.TrapDurability:
                scaled = 20f;
                title = $"Wytrzymałość pułapki +20 ({nextLvl}/{maxLvl})";
                desc = "Wszystkie pułapki podłogowe zyskują +20 użyć (łącznie +100 użyć na 5/5).";
                break;

            case UpgradeType.TrapDamage:
                scaled = 3f;
                title = $"Obrażenia pułapki +3 DMG ({nextLvl}/{maxLvl})";
                desc = "Wszystkie pułapki podłogowe zadają +3 DMG/tick (łącznie +15 DMG na 5/5).";
                break;

            case UpgradeType.ElectricTrapDurability:
                scaled = 20f;
                title = $"Wytrzymałość prądowej +20 ({nextLvl}/{maxLvl})";
                desc = "Wszystkie pułapki ścienne zyskują +20 użyć (łącznie +100 użyć na 5/5).";
                break;

            case UpgradeType.ElectricTrapDamage:
                scaled = 3f;
                title = $"Obrażenia prądowej +3 DMG ({nextLvl}/{maxLvl})";
                desc = "Wszystkie pułapki ścienne zadają +3 DMG/impuls (łącznie +15 DMG na 5/5).";
                break;

            case UpgradeType.StaminaEfficiency:
                scaled = 7f;
                title = $"Lepsza kondycja -7% ({nextLvl}/{maxLvl})";
                desc = "Zmniejsza zużycie kondycji podczas sprintu i uniku o -7% (łącznie -35% na 5/5).";
                break;

            case UpgradeType.BurnBullets:
                scaled = 12f;
                title = $"Podpalające pociski +12% ({nextLvl}/{maxLvl})";
                desc = "Trafienie z broni palnej daje +12% szansy na Podpalenie (łącznie 60% na 5/5).";
                break;

            case UpgradeType.FreezeBullets:
                scaled = 12f;
                title = $"Mrożące pociski +12% ({nextLvl}/{maxLvl})";
                desc = "Trafienie z broni palnej daje +12% szansy na Zamrożenie (łącznie 60% na 5/5).";
                break;

            case UpgradeType.PoisonFloorTrap:
                scaled = 3f;
                title = $"Zatruta pułapka +3 ({nextLvl}/{maxLvl})";
                desc = "Pułapki podłogowe nakładają +3 Trucizny/tick (łącznie +15 na 5/5).";
                break;

            case UpgradeType.MeleeDamage:
                scaled = 6f;
                title = $"Mocniejsza broń biała +6 DMG ({nextLvl}/{maxLvl})";
                desc = "Zwiększa bazowe obrażenia wszystkich broni białych (Pałka, Katana) o +6 DMG (łącznie +30 na 5/5).";
                break;

            case UpgradeType.MeleeRange:
                scaled = 0.2f;
                title = $"Zasięg broni białej +0.2 m ({nextLvl}/{maxLvl})";
                desc = "Wydłuża zasięg ciosu wszystkich broni białych o +0.2 m (łącznie +1.0 m na 5/5).";
                break;

            case UpgradeType.MeleeCleave:
                scaled = 1f;
                title = $"Zamach obszarowy ({nextLvl}/{maxLvl})";
                desc = (nextLvl == 1 || nextLvl == 3 || nextLvl == 5)
                    ? "Jednym zamachem trafiasz +1 dodatkowego zombie (+1 na 1/5, +2 na 3/5, +3 na 5/5)."
                    : "Wzmacnia siłę zamachu obszarowego (+3 DMG; kolejny cel na następnym poziomie).";
                break;

            case UpgradeType.MeleeSpeedAndKnockback:
                scaled = 6f;
                title = $"Szybszy zamach -6% ({nextLvl}/{maxLvl})";
                desc = "Skraca czas zamachu o -6% i zwiększa odrzut o +8% (łącznie -30% / +40% na 5/5).";
                break;

            case UpgradeType.PickupRadius:
                scaled = 0.4f;
                title = $"Zasięg zbierania +0.4 m ({nextLvl}/{maxLvl})";
                desc = "Zwiększa promień zbierania surowców i amunicji o +0.4 m (łącznie +2.0 m na 5/5).";
                break;

            case UpgradeType.MeleeStun:
                scaled = 4f;
                title = $"Ogłuszanie bronią białą +4% ({nextLvl}/{maxLvl})";
                desc = "Dodaje +4% szansy na ogłuszenie zombie każdą bronią białą na 1 s (łącznie +20% na 5/5).";
                break;
        }

        return new UpgradeCardData
        {
            title = title,
            description = desc,
            type = baseCard.type,
            value = scaled,
            rarity = rarity
        };
    }

    private void RecordAcquiredUpgrade(UpgradeCardData card)
    {
        if (card == null)
            return;

        for (int i = 0; i < _acquiredUpgrades.Count; i++)
        {
            if (_acquiredUpgrades[i].type == card.type)
            {
                _acquiredUpgrades[i].stacks++;
                return;
            }
        }

        _acquiredUpgrades.Add(new AcquiredRunUpgrade
        {
            type = card.type,
            title = card.title,
            description = card.description,
            stacks = 1
        });
    }

    private void CloseUpgradeScreen()
    {
        _isPanelOpen = false;

        if (upgradePanel != null)
            upgradePanel.SetActive(false);

        OnUpgradeScreenToggled?.Invoke(false);

        Time.timeScale = 1f;

        if (playerStats != null)
        {
            playerStats.SetPlayerControlState(true);
        }
        else
        {
            if (firstPersonController != null)
                firstPersonController.enabled = true;

            if (weaponController != null)
                weaponController.enabled = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void ForceCloseOnDeath()
    {
        bool wasOpen = _isPanelOpen;
        _isPanelOpen = false;
        _pendingLevelUps = 0;

        if (upgradePanel != null)
            upgradePanel.SetActive(false);

        if (wasOpen)
            OnUpgradeScreenToggled?.Invoke(false);
    }

    private void PopulateDefaultUpgrades()
    {
        upgradePool = new List<UpgradeCardData>
        {
            new UpgradeCardData { title = "+8% Obrażeń", description = "Zwiększa obrażenia pocisków o +8% (+40% na 5/5).", type = UpgradeType.DamagePercent, value = 8f },
            new UpgradeCardData { title = "+6% Szybkostrzelności", description = "Zwiększa szybkostrzelność broni o +6% (+30% na 5/5).", type = UpgradeType.FireRatePercent, value = 6f },
            new UpgradeCardData { title = "+4% Prędkości ruchu", description = "Zwiększa prędkość chodu i sprintu o +4% (+20% na 5/5).", type = UpgradeType.MoveSpeedPercent, value = 4f },
            new UpgradeCardData { title = "+15 Max HP i leczenie", description = "Zwiększa Max HP o +15 i leczy +15 HP (+75 na 5/5).", type = UpgradeType.MaxHealthAndHeal, value = 15f },
            new UpgradeCardData { title = "Wielostrzał +1", description = "Broń wystrzeliwuje +1 dodatkowy pocisk naraz (wyłącznie czerwona, max +2).", type = UpgradeType.Multishot, value = 1f },
            new UpgradeCardData { title = "Wampiryzm +1 HP", description = "Każde zabójstwo zombie leczy +1 HP (+5 HP/zabójstwo na 5/5).", type = UpgradeType.Lifesteal, value = 1f },
            new UpgradeCardData { title = "Przebicie", description = "Pociski przebijają wrogów (+1 na 1/5, +2 na 3/5, +3 na 5/5).", type = UpgradeType.Piercing, value = 1f },
            new UpgradeCardData { title = "Większy magazynek (+15%)", description = "Zwiększa pojemność magazynka / tuby o +15% (+75% na 5/5).", type = UpgradeType.LargerMagazine, value = 15f },
            new UpgradeCardData { title = "Szybsze przeładowanie (-6%)", description = "Skraca czas przeładowania o -6% (-30% na 5/5).", type = UpgradeType.FasterReload, value = 6f },
            new UpgradeCardData { title = "Więcej amunicji (+10%)", description = "Zwiększa ilość znajdowanej amunicji o +10% (+50% na 5/5).", type = UpgradeType.MoreFoundAmmo, value = 10f },
            new UpgradeCardData { title = "Crafting amunicji (+10%)", description = "Zwiększa uzysk amunicji z craftingu o +10% (+50% na 5/5).", type = UpgradeType.EfficientAmmoCrafting, value = 10f },
            new UpgradeCardData { title = "Wytrzymałość pułapki (+20)", description = "Pułapki podłogowe zyskują +20 użyć (+100 na 5/5).", type = UpgradeType.TrapDurability, value = 20f },
            new UpgradeCardData { title = "Obrażenia pułapki (+3 DMG)", description = "Pułapki podłogowe zadają +3 DMG/tick (+15 na 5/5).", type = UpgradeType.TrapDamage, value = 3f },
            new UpgradeCardData { title = "Wytrzymałość prądowej (+20)", description = "Pułapki ścienne zyskują +20 użyć (+100 na 5/5).", type = UpgradeType.ElectricTrapDurability, value = 20f },
            new UpgradeCardData { title = "Obrażenia prądowej (+3 DMG)", description = "Pułapki ścienne zadają +3 DMG/impuls (+15 na 5/5).", type = UpgradeType.ElectricTrapDamage, value = 3f },
            new UpgradeCardData { title = "Lepsza kondycja (-7%)", description = "Zmniejsza zużycie kondycji o -7% (-35% na 5/5).", type = UpgradeType.StaminaEfficiency, value = 7f },
            new UpgradeCardData { title = "Podpalające pociski (+12%)", description = "Trafienie z broni palnej daje +12% szansy na Podpalenie (60% na 5/5).", type = UpgradeType.BurnBullets, value = 12f },
            new UpgradeCardData { title = "Mrożące pociski (+12%)", description = "Trafienie z broni palnej daje +12% szansy na Zamrożenie (60% na 5/5).", type = UpgradeType.FreezeBullets, value = 12f },
            new UpgradeCardData { title = "Zatruta pułapka (+3)", description = "Pułapki podłogowe nakładają +3 Trucizny/tick (+15 na 5/5).", type = UpgradeType.PoisonFloorTrap, value = 3f },
            new UpgradeCardData { title = "Mocniejsza broń biała (+6 DMG)", description = "Zwiększa obrażenia wszystkich broni białych o +6 DMG (+30 na 5/5).", type = UpgradeType.MeleeDamage, value = 6f },
            new UpgradeCardData { title = "Zasięg broni białej (+0.2 m)", description = "Wydłuża zasięg ciosu wszystkich broni białych o +0.2 m (+1.0 m na 5/5).", type = UpgradeType.MeleeRange, value = 0.2f },
            new UpgradeCardData { title = "Zamach obszarowy", description = "Trafiasz dodatkowych zombie bronią białą (+1 na 1/5, +2 na 3/5, +3 na 5/5).", type = UpgradeType.MeleeCleave, value = 1f },
            new UpgradeCardData { title = "Szybszy zamach (-6% / +8%)", description = "Skraca czas zamachu broni białej o -6% i wzmacnia odrzut o +8% (-30% / +40% na 5/5).", type = UpgradeType.MeleeSpeedAndKnockback, value = 6f },
            new UpgradeCardData { title = "Zasięg zbierania (+0.4 m)", description = "Zwiększa promień zbierania o +0.4 m (+2.0 m na 5/5).", type = UpgradeType.PickupRadius, value = 0.4f },
            new UpgradeCardData { title = "Ogłuszanie bronią białą (+4%)", description = "Dodaje +4% szansy na ogłuszenie 1 s każdą bronią białą (+20% na 5/5).", type = UpgradeType.MeleeStun, value = 4f }
        };
    }
}
