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

    private readonly UpgradeCardData[] _currentOfferedCards = new UpgradeCardData[3];
    private readonly List<AcquiredRunUpgrade> _acquiredUpgrades = new List<AcquiredRunUpgrade>();
    private int _pendingLevelUps = 0;
    private bool _isPanelOpen = false;
    private int _remainingRerolls = 0;
    private int _maxRerollsThisRun = 0;

    public static bool IsUpgradeScreenOpen { get; private set; }
    public IReadOnlyList<AcquiredRunUpgrade> AcquiredUpgrades => _acquiredUpgrades;
    public event Action OnUpgradesChanged;
    public event Action<bool> OnUpgradeScreenToggled;

    private void Reset()
    {
        PopulateDefaultUpgrades();
    }

    private void Awake()
    {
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

        IsUpgradeScreenOpen = false;
    }

    private void OnDestroy()
    {
        IsUpgradeScreenOpen = false;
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
        _isPanelOpen = true;
        IsUpgradeScreenOpen = true;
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

        bool hasFirearm = hotbarController != null && hotbarController.HasAnyFirearmUnlocked;

        switch (card.type)
        {
            // Ulepszenia broni palnej i amunicji pojawiają się dopiero po zdobyciu Pistoletu lub Karabinu
            case UpgradeType.DamagePercent:
            case UpgradeType.FireRatePercent:
            case UpgradeType.Piercing:
            case UpgradeType.LargerMagazine:
            case UpgradeType.FasterReload:
            case UpgradeType.MoreFoundAmmo:
            case UpgradeType.EfficientAmmoCrafting:
            case UpgradeType.BurnBullets:
            case UpgradeType.FreezeBullets:
                return hasFirearm;

            // Wielostrzał: wymaga broni palnej i ma twardy limit 2 wybrania (max +2 dodatkowe strzały)
            case UpgradeType.Multishot:
                return hasFirearm && GetAcquiredStacks(UpgradeType.Multishot) < MaxMultishotStacks;

            case UpgradeType.MeleeStun:
                return GetAcquiredStacks(UpgradeType.MeleeStun) < 5;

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

            // Wybieramy kartę z pozostałej puli: Wielostrzał może pojawić się WYŁĄCZNIE w rzadkości czerwonej (Legendary)
            int chosenIndex = -1;
            int randomStart = UnityEngine.Random.Range(i, poolCopy.Count);
            for (int offset = 0; offset < poolCopy.Count - i; offset++)
            {
                int candidateIdx = i + ((randomStart - i + offset) % (poolCopy.Count - i));
                UpgradeCardData candidate = poolCopy[candidateIdx];
                if (candidate.type == UpgradeType.Multishot && rolledRarity != UpgradeRarity.Legendary)
                    continue;
                chosenIndex = candidateIdx;
                break;
            }
            if (chosenIndex < 0)
            {
                chosenIndex = i;
                if (poolCopy[chosenIndex].type == UpgradeType.Multishot)
                    rolledRarity = UpgradeRarity.Legendary;
            }

            (poolCopy[i], poolCopy[chosenIndex]) = (poolCopy[chosenIndex], poolCopy[i]);

            UpgradeCardData offered = CreateScaledOfferedCard(poolCopy[i], rolledRarity);
            _currentOfferedCards[i] = offered;

            if (cardButtons[i] != null)
            {
                cardButtons[i].gameObject.SetActive(true);
                ApplyRarityVisualToCardButton(cardButtons[i], rolledRarity);
            }

            if (cardTexts[i] != null)
            {
                string rarityLabel = GetRarityDisplayName(rolledRarity);
                string rarityHex = GetRarityHexColor(rolledRarity);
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
                    weaponController.fireRate *= (1f + card.value / 100f);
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
                    weaponController.lifesteal += card.value;
                break;

            case UpgradeType.Piercing:
                if (weaponController != null)
                    weaponController.piercingCount += Mathf.RoundToInt(card.value);
                break;

            case UpgradeType.LargerMagazine:
                if (weaponController != null)
                    weaponController.IncreaseMagazineCapacity(Mathf.RoundToInt(card.value));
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
                    weaponController.meleeMaxTargets += Mathf.RoundToInt(card.value);
                break;

            case UpgradeType.MeleeSpeedAndKnockback:
                if (weaponController != null)
                {
                    weaponController.meleeSwingCooldown = Mathf.Max(0.2f, weaponController.meleeSwingCooldown * (1f - Mathf.Clamp(card.value, 5f, 50f) / 100f));
                    weaponController.meleeKnockback += 0.2f;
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
        // Wagi losowania: Szara 42%, Zielona 28%, Niebieska 16%, Fioletowa 10%, Czerwona 4%
        float roll = UnityEngine.Random.value * 100f;
        if (roll < 42f) return UpgradeRarity.Common;
        if (roll < 70f) return UpgradeRarity.Uncommon;
        if (roll < 86f) return UpgradeRarity.Rare;
        if (roll < 96f) return UpgradeRarity.Epic;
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
        float mult = GetRarityMultiplier(rarity);
        float scaled = baseCard.value * mult;
        string title = baseCard.title;
        string desc = baseCard.description;

        switch (baseCard.type)
        {
            case UpgradeType.DamagePercent:
                scaled = Mathf.Round(scaled);
                title = $"+{scaled:0}% Obrażeń";
                desc = $"Zwiększa obrażenia zadawane przez każdy pocisk o {scaled:0}%.";
                break;

            case UpgradeType.FireRatePercent:
                scaled = Mathf.Round(scaled);
                title = $"+{scaled:0}% Szybkostrzelności";
                desc = $"Zwiększa szybkostrzelność broni palnej o {scaled:0}%.";
                break;

            case UpgradeType.MoveSpeedPercent:
                scaled = Mathf.Round(scaled);
                title = $"+{scaled:0}% Prędkości ruchu";
                desc = $"Zwiększa prędkość chodzenia oraz sprintu o {scaled:0}%.";
                break;

            case UpgradeType.MaxHealthAndHeal:
                scaled = Mathf.Round(scaled / 5f) * 5f;
                title = $"+{scaled:0} Max HP i uleczenie";
                desc = $"Zwiększa maksymalne zdrowie o {scaled:0} pkt i natychmiast leczy {scaled:0} HP.";
                break;

            case UpgradeType.Multishot:
                scaled = 1f;
                int nextStack = Mathf.Min(MaxMultishotStacks, GetAcquiredStacks(UpgradeType.Multishot) + 1);
                title = $"Wielostrzał +1 ({nextStack}/{MaxMultishotStacks})";
                desc = "Broń wystrzeliwuje +1 dodatkowy pocisk naraz w lekkim wachlarzu (wyłącznie legendarna).";
                break;

            case UpgradeType.Lifesteal:
                scaled = Mathf.Round(scaled);
                title = $"Wampiryzm +{scaled:0} HP";
                desc = $"Każde zabójstwo zombie leczy gracza o +{scaled:0} HP.";
                break;

            case UpgradeType.Piercing:
                scaled = rarity >= UpgradeRarity.Legendary ? 3f : (rarity >= UpgradeRarity.Rare ? 2f : 1f);
                title = $"Przebicie +{scaled:0}";
                desc = $"Pociski przebijają +{scaled:0} dodatkowych wrogów na linii strzału.";
                break;

            case UpgradeType.LargerMagazine:
                scaled = Mathf.Max(2f, Mathf.Round(scaled));
                title = $"Większy magazynek (+{scaled:0})";
                desc = $"Zwiększa pojemność magazynka broni palnej o +{scaled:0} pocisków.";
                break;

            case UpgradeType.FasterReload:
                scaled = Mathf.Clamp(Mathf.Round(scaled), 12f, 48f);
                title = $"Szybsze przeładowanie (-{scaled:0}%)";
                desc = $"Skraca czas przeładowania broni o {scaled:0}%.";
                break;

            case UpgradeType.MoreFoundAmmo:
                scaled = Mathf.Round(scaled / 5f) * 5f;
                title = $"Więcej amunicji (+{scaled:0}%)";
                desc = $"Zwiększa ilość amunicji znajdowanej na arenie i z zombie o {scaled:0}%.";
                break;

            case UpgradeType.EfficientAmmoCrafting:
                scaled = Mathf.Round(scaled / 5f) * 5f;
                title = $"Crafting amunicji (+{scaled:0}%)";
                desc = $"Zwiększa ilość amunicji otrzymywanej z jednego craftingu o {scaled:0}%.";
                break;

            case UpgradeType.TrapDurability:
                scaled = Mathf.Round(scaled / 5f) * 5f;
                title = $"Wytrzymałość pułapki (+{scaled:0})";
                desc = $"Wszystkie pułapki podłogowe (istniejące i nowe) zyskują +{scaled:0} użyć.";
                break;

            case UpgradeType.TrapDamage:
                scaled = Mathf.Round(scaled);
                title = $"Obrażenia pułapki (+{scaled:0} DMG)";
                desc = $"Wszystkie pułapki podłogowe (istniejące i nowe) zadają +{scaled:0} DMG na tick.";
                break;

            case UpgradeType.ElectricTrapDurability:
                scaled = Mathf.Round(scaled / 5f) * 5f;
                title = $"Wytrzymałość prądowej (+{scaled:0})";
                desc = $"Wszystkie pułapki prądowe (istniejące i nowe) zyskują +{scaled:0} użyć.";
                break;

            case UpgradeType.ElectricTrapDamage:
                scaled = Mathf.Round(scaled);
                title = $"Obrażenia prądowej (+{scaled:0} DMG)";
                desc = $"Wszystkie pułapki prądowe (istniejące i nowe) zadają +{scaled:0} DMG na impuls.";
                break;

            case UpgradeType.StaminaEfficiency:
                scaled = Mathf.Clamp(Mathf.Round(scaled), 15f, 45f);
                title = $"Lepsza kondycja (-{scaled:0}%)";
                desc = $"Zmniejsza zużycie kondycji podczas sprintu i uniku o {scaled:0}%.";
                break;

            case UpgradeType.BurnBullets:
                scaled = Mathf.Clamp(Mathf.Round(scaled / 5f) * 5f, 20f, 100f);
                title = $"Podpalające pociski (+{scaled:0}%)";
                desc = $"Trafienie z broni palnej daje +{scaled:0}% szansy na Podpalenie.";
                break;

            case UpgradeType.FreezeBullets:
                scaled = Mathf.Clamp(Mathf.Round(scaled / 5f) * 5f, 20f, 100f);
                title = $"Mrożące pociski (+{scaled:0}%)";
                desc = $"Trafienie z broni palnej daje +{scaled:0}% szansy na Zamrożenie.";
                break;

            case UpgradeType.PoisonFloorTrap:
                scaled = Mathf.Round(scaled);
                title = $"Zatruta pułapka (+{scaled:0} Trucizny)";
                desc = $"Wszystkie pułapki podłogowe (istniejące i nowe) nakładają Zatrucie (+{scaled:0} DMG/tick).";
                break;

            case UpgradeType.MeleeDamage:
                scaled = Mathf.Round(scaled);
                title = $"Mocniejsza pałka (+{scaled:0} DMG)";
                desc = $"Zwiększa bazowe obrażenia uderzenia pałką o +{scaled:0} DMG.";
                break;

            case UpgradeType.MeleeRange:
                scaled = Mathf.Round(scaled * 10f) / 10f;
                title = $"Zasięg pałki (+{scaled:0.0} m)";
                desc = $"Wydłuża zasięg uderzenia pałką przed graczem o +{scaled:0.0} m.";
                break;

            case UpgradeType.MeleeCleave:
                scaled = rarity >= UpgradeRarity.Legendary ? 4f : (rarity >= UpgradeRarity.Epic ? 3f : (rarity >= UpgradeRarity.Uncommon ? 2f : 1f));
                title = $"Zamach obszarowy (+{scaled:0} cele)";
                desc = $"Jednym zamachem pałki trafiasz +{scaled:0} dodatkowych zombie.";
                break;

            case UpgradeType.MeleeSpeedAndKnockback:
                scaled = Mathf.Clamp(Mathf.Round(scaled), 10f, 38f);
                title = $"Szybszy zamach (-{scaled:0}%)";
                desc = $"Skraca czas między ciosami pałką o {scaled:0}% i wzmacnia odrzut.";
                break;

            case UpgradeType.PickupRadius:
                scaled = Mathf.Round(scaled * 10f) / 10f;
                title = $"Zasięg zbierania (+{scaled:0.0} m)";
                desc = $"Zwiększa promień automatycznego zbierania przedmiotów o +{scaled:0.0} m.";
                break;

            case UpgradeType.MeleeStun:
                scaled = Mathf.Round(scaled);
                title = $"Ogłuszanie pałką (+{scaled:0}%)";
                desc = $"Dodaje +{scaled:0}% szansy na ogłuszenie zombie na 1 s przy ciosie pałką.";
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
        IsUpgradeScreenOpen = false;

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
        bool wasOpen = _isPanelOpen || IsUpgradeScreenOpen;
        _isPanelOpen = false;
        IsUpgradeScreenOpen = false;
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
            new UpgradeCardData
            {
                title = "+25% Obrażeń",
                description = "Zwiększa obrażenia zadawane przez każdy pocisk o 25%.",
                type = UpgradeType.DamagePercent,
                value = 25f
            },
            new UpgradeCardData
            {
                title = "+20% Szybkostrzelności",
                description = "Zwiększa szybkostrzelność broni o 20%.",
                type = UpgradeType.FireRatePercent,
                value = 20f
            },
            new UpgradeCardData
            {
                title = "+15% Prędkości ruchu",
                description = "Zwiększa prędkość chodzenia oraz sprintu o 15%.",
                type = UpgradeType.MoveSpeedPercent,
                value = 15f
            },
            new UpgradeCardData
            {
                title = "+30 Max HP i uleczenie",
                description = "Zwiększa maksymalne zdrowie o 30 pkt i natychmiast leczy 30 HP.",
                type = UpgradeType.MaxHealthAndHeal,
                value = 30f
            },
            new UpgradeCardData
            {
                title = "Wielostrzał +1",
                description = "Broń wystrzeliwuje +1 dodatkowy pocisk naraz z lekkim rozrzutem.",
                type = UpgradeType.Multishot,
                value = 1f
            },
            new UpgradeCardData
            {
                title = "Wampiryzm +3 HP",
                description = "Każde zabójstwo zombie leczy gracza o +3 HP.",
                type = UpgradeType.Lifesteal,
                value = 3f
            },
            new UpgradeCardData
            {
                title = "Przebicie +1",
                description = "Pociski przebijają +1 dodatkowego wroga na linii strzału.",
                type = UpgradeType.Piercing,
                value = 1f
            },
            new UpgradeCardData
            {
                title = "Większy magazynek (+3)",
                description = "Zwiększa pojemność magazynka pistoletu o +3 pociski.",
                type = UpgradeType.LargerMagazine,
                value = 3f
            },
            new UpgradeCardData
            {
                title = "Szybsze przeładowanie (-20%)",
                description = "Skraca czas przeładowania broni o 20%.",
                type = UpgradeType.FasterReload,
                value = 20f
            },
            new UpgradeCardData
            {
                title = "Więcej znajdowanej amunicji (+35%)",
                description = "Zwiększa ilość amunicji pistoletowej podnoszonej z ziemi i pokonanych zombie o 35%.",
                type = UpgradeType.MoreFoundAmmo,
                value = 35f
            },
            new UpgradeCardData
            {
                title = "Wydajniejszy crafting amunicji (+50%)",
                description = "Zwiększa liczbę sztuk amunicji pistoletowej otrzymywanej z jednego craftingu o 50%.",
                type = UpgradeType.EfficientAmmoCrafting,
                value = 50f
            },
            new UpgradeCardData
            {
                title = "Wytrzymałość pułapki (+20 użyć)",
                description = "Wszystkie pułapki podłogowe (już stojące i nowo stawiane) zyskują +20 maksymalnych użyć.",
                type = UpgradeType.TrapDurability,
                value = 20f
            },
            new UpgradeCardData
            {
                title = "Obrażenia pułapki (+5 DMG)",
                description = "Wszystkie pułapki podłogowe (już stojące i nowo stawiane) zadają +5 DMG na każdy tick.",
                type = UpgradeType.TrapDamage,
                value = 5f
            },
            new UpgradeCardData
            {
                title = "Wytrzymałość pułapki prądowej (+15 użyć)",
                description = "Wszystkie pułapki ścienne prądowe (już stojące i nowo stawiane) zyskują +15 użyć.",
                type = UpgradeType.ElectricTrapDurability,
                value = 15f
            },
            new UpgradeCardData
            {
                title = "Obrażenia pułapki prądowej (+6 DMG)",
                description = "Wszystkie pułapki ścienne prądowe (już stojące i nowo stawiane) zadają +6 DMG na każdy impuls.",
                type = UpgradeType.ElectricTrapDamage,
                value = 6f
            },
            new UpgradeCardData
            {
                title = "Lepsza kondycja (-20% zużycia)",
                description = "Zmniejsza zużycie kondycji podczas biegania oraz odskoku (Lewy Alt) o 20%.",
                type = UpgradeType.StaminaEfficiency,
                value = 20f
            },
            new UpgradeCardData
            {
                title = "Podpalające pociski (+40% szansy)",
                description = "Trafienie z pistoletu ma +40% szansy na Podpalenie (6 DMG co 0.5s przez 3.5s).",
                type = UpgradeType.BurnBullets,
                value = 40f
            },
            new UpgradeCardData
            {
                title = "Mrożące pociski (+40% szansy)",
                description = "Trafienie z pistoletu ma +40% szansy na Zamrożenie (spowalnia ruch i atak zombie o 45% na 3s).",
                type = UpgradeType.FreezeBullets,
                value = 40f
            },
            new UpgradeCardData
            {
                title = "Zatruta pułapka podłogowa (+5 Trucizny)",
                description = "Wszystkie pułapki podłogowe (już stojące i nowo stawiane) nakładają Zatrucie (+5 DMG co 0.5s przez 4s).",
                type = UpgradeType.PoisonFloorTrap,
                value = 5f
            },
            new UpgradeCardData
            {
                title = "Mocniejsze uderzenie pałką (+12 DMG)",
                description = "Zwiększa bazowe obrażenia uderzenia pałką do walki wręcz o +12 DMG.",
                type = UpgradeType.MeleeDamage,
                value = 12f
            },
            new UpgradeCardData
            {
                title = "Dłuższy zasięg pałki (+0.6 m)",
                description = "Wydłuża zasięg uderzenia pałką przed graczem o +0.6 metra.",
                type = UpgradeType.MeleeRange,
                value = 0.6f
            },
            new UpgradeCardData
            {
                title = "Zamach obszarowy pałką (+2 cele)",
                description = "Pozwala trafiać jednym zamachem pałką kolejnych +2 zombie znajdujących się przed graczem.",
                type = UpgradeType.MeleeCleave,
                value = 2f
            },
            new UpgradeCardData
            {
                title = "Szybszy zamach i odrzut pałką (-15%)",
                description = "Skraca czas między uderzeniami pałką o 15% oraz zwiększa odrzut trafionych wrogów.",
                type = UpgradeType.MeleeSpeedAndKnockback,
                value = 15f
            },
            new UpgradeCardData
            {
                title = "Zasięg zbierania (+1.2 m)",
                description = "Zwiększa promień automatycznego przyciągania i zbierania surowców oraz amunicji o +1.2 m.",
                type = UpgradeType.PickupRadius,
                value = 1.2f
            },
            new UpgradeCardData
            {
                title = "Ogłuszanie pałką (+4% szansy)",
                description = "Dodaje +4% szansy na ogłuszenie zombie na 1 s przy uderzeniu pałką (maks. 5 poziomów = +20%).",
                type = UpgradeType.MeleeStun,
                value = 4f
            }
        };
    }
}
