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

    [Serializable]
    public class UpgradeCardData
    {
        public string title;
        [TextArea(2, 3)]
        public string description;
        public UpgradeType type;
        public float value;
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
            case UpgradeType.Multishot:
            case UpgradeType.Piercing:
            case UpgradeType.LargerMagazine:
            case UpgradeType.FasterReload:
            case UpgradeType.MoreFoundAmmo:
            case UpgradeType.EfficientAmmoCrafting:
            case UpgradeType.BurnBullets:
            case UpgradeType.FreezeBullets:
                return hasFirearm;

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
            int randomIndex = UnityEngine.Random.Range(i, poolCopy.Count);
            (poolCopy[i], poolCopy[randomIndex]) = (poolCopy[randomIndex], poolCopy[i]);

            UpgradeCardData card = poolCopy[i];
            _currentOfferedCards[i] = card;

            if (cardButtons[i] != null)
                cardButtons[i].gameObject.SetActive(true);

            if (cardTexts[i] != null)
                cardTexts[i].text = $"<b>{card.title}</b>\n<size=75%>{card.description}</size>";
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
                    weaponController.pelletCount += Mathf.RoundToInt(card.value);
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
                description = "Kolejne stawiane pułapki zyskują +20 maksymalnych użyć (nie zmienia już stojących na arenie).",
                type = UpgradeType.TrapDurability,
                value = 20f
            },
            new UpgradeCardData
            {
                title = "Obrażenia pułapki (+5 DMG)",
                description = "Kolejne stawiane pułapki zadają +5 DMG na każdy tick (nie zmienia już stojących na arenie).",
                type = UpgradeType.TrapDamage,
                value = 5f
            },
            new UpgradeCardData
            {
                title = "Wytrzymałość pułapki prądowej (+15 użyć)",
                description = "Kolejne stawiane pułapki ścienne prądowe zyskują +15 użyć (nie zmienia już stojących).",
                type = UpgradeType.ElectricTrapDurability,
                value = 15f
            },
            new UpgradeCardData
            {
                title = "Obrażenia pułapki prądowej (+6 DMG)",
                description = "Kolejne stawiane pułapki ścienne prądowe zadają +6 DMG na każdy impuls (nie zmienia już stojących).",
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
                description = "Kolejne stawiane pułapki podłogowe nakładają Zatrucie (+5 DMG co 0.5s przez 4s; nie zmienia już stojących).",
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
