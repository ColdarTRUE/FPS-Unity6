using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Główny kontroler UI spinający:
    /// 1) Pasek broni 1–5 w HUD (zawsze widoczny, z oznaczeniem zablokowanych slotów),
    /// 2) Licznik amunicji (magazynek / zapas, np. 7 / 14) oraz stan przeładowania,
    /// 3) Panel pod TAB z zakładkami: Ekwipunek (surowce) oraz podzakładką CRAFTING.
    /// </summary>
    public class HudAndMenuUI : MonoBehaviour
    {
        [Header("Referencje systemów gracza")]
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private ResourceInventory resourceInventory;
        [SerializeField] private CraftingSystem craftingSystem;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private AmmoPool ammoPool;
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private TrapUpgradeStats trapUpgradeStats;
        [SerializeField] private PlayerStats playerStats;

        [Header("HUD: Pasek broni 1–5, Amunicja, Inspekcja pułapki i prompt podnoszenia")]
        [SerializeField] private HotbarWeaponSlotUI[] weaponSlotUIs = new HotbarWeaponSlotUI[WeaponHotbarController.HotbarSize];
        [SerializeField] private TMP_Text interactPromptText;
        [SerializeField] private TMP_Text ammoStatusText;
        [SerializeField] private GameObject trapInspectPanel;
        [SerializeField] private TMP_Text trapInspectText;

        [Header("Elementy głównego HUD ukrywane podczas ekranu ulepszeń / rerollu")]
        [SerializeField] private GameObject[] mainHudElementsToHideOnUpgrade;

        [Header("Menu TAB: Panel główny i zakładki")]
        [SerializeField] private GameObject tabMenuRoot;
        [SerializeField] private GameObject inventoryTabPanel;
        [SerializeField] private GameObject craftingTabPanel;
        [SerializeField] private GameObject upgradesTabPanel;
        [SerializeField] private Button inventoryTabButton;
        [SerializeField] private Button craftingTabButton;
        [SerializeField] private Button upgradesTabButton;
        [SerializeField] private TMP_Text upgradesSummaryText;
        [SerializeField] private TMP_Text upgradesListText;

        [Header("Kontenery i prefaby UI")]
        [SerializeField] private Transform inventorySlotsContainer;
        [SerializeField] private InventorySlotUI inventorySlotPrefab;
        [SerializeField] private Transform craftingRowsContainer;
        [SerializeField] private CraftingRecipeRowUI craftingRowPrefab;

        private readonly List<InventorySlotUI> _spawnedInventorySlots = new List<InventorySlotUI>();
        private readonly List<CraftingRecipeRowUI> _spawnedCraftingRows = new List<CraftingRecipeRowUI>();
        private bool[] _hudActiveStateBeforeUpgrade;
        private bool _isMainHudHiddenByUpgrade;
        private float _dryFireFlashUntil;

        private void Awake()
        {
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (resourceInventory == null) resourceInventory = FindAnyObjectByType<ResourceInventory>();
            if (craftingSystem == null) craftingSystem = FindAnyObjectByType<CraftingSystem>();
            if (playerInteractor == null) playerInteractor = FindAnyObjectByType<PlayerInteractor>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (ammoPool == null) ammoPool = FindAnyObjectByType<AmmoPool>();
            if (upgradeManager == null) upgradeManager = FindAnyObjectByType<UpgradeManager>();
            if (trapUpgradeStats == null) trapUpgradeStats = FindAnyObjectByType<TrapUpgradeStats>();
            if (playerStats == null) playerStats = FindAnyObjectByType<PlayerStats>();

            if (inventoryTabButton != null)
                inventoryTabButton.onClick.AddListener(ShowInventoryTab);

            if (craftingTabButton != null)
                craftingTabButton.onClick.AddListener(ShowCraftingTab);

            if (upgradesTabButton != null)
                upgradesTabButton.onClick.AddListener(ShowUpgradesTab);
        }

        private void OnEnable()
        {
            if (hotbarController != null)
            {
                hotbarController.OnActiveSlotChanged += HandleActiveWeaponChanged;
                hotbarController.OnSlotUnlocked += HandleSlotUnlocked;
                hotbarController.OnInventoryMenuToggled += HandleMenuToggled;
            }

            if (resourceInventory != null)
                resourceInventory.OnInventoryChanged += RefreshInventoryAndCraftingUI;

            if (craftingSystem != null)
                craftingSystem.OnCrafted += HandleCrafted;

            if (playerInteractor != null)
            {
                playerInteractor.OnInteractPromptChanged += HandleInteractPromptChanged;
                playerInteractor.OnTrapInspectChanged += HandleTrapInspectChanged;
            }

            if (weaponController != null)
            {
                weaponController.OnAmmoStateChanged += HandleAmmoStateChanged;
                weaponController.OnDryFire += HandleDryFire;
            }

            if (upgradeManager != null)
            {
                upgradeManager.OnUpgradesChanged += RefreshUpgradesTabUI;
                upgradeManager.OnUpgradeScreenToggled += HandleUpgradeScreenToggled;
            }

            if (playerStats != null)
                playerStats.OnPlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            if (hotbarController != null)
            {
                hotbarController.OnActiveSlotChanged -= HandleActiveWeaponChanged;
                hotbarController.OnSlotUnlocked -= HandleSlotUnlocked;
                hotbarController.OnInventoryMenuToggled -= HandleMenuToggled;
            }

            if (resourceInventory != null)
                resourceInventory.OnInventoryChanged -= RefreshInventoryAndCraftingUI;

            if (craftingSystem != null)
                craftingSystem.OnCrafted -= HandleCrafted;

            if (playerInteractor != null)
            {
                playerInteractor.OnInteractPromptChanged -= HandleInteractPromptChanged;
                playerInteractor.OnTrapInspectChanged -= HandleTrapInspectChanged;
            }

            if (weaponController != null)
            {
                weaponController.OnAmmoStateChanged -= HandleAmmoStateChanged;
                weaponController.OnDryFire -= HandleDryFire;
            }

            if (upgradeManager != null)
            {
                upgradeManager.OnUpgradesChanged -= RefreshUpgradesTabUI;
                upgradeManager.OnUpgradeScreenToggled -= HandleUpgradeScreenToggled;
            }

            if (playerStats != null)
                playerStats.OnPlayerDied -= HandlePlayerDied;
        }

        private void Start()
        {
            BuildDynamicUI();
            RefreshHotbarUI();
            RefreshInventoryAndCraftingUI();
            HandleInteractPromptChanged(string.Empty);
            HandleTrapInspectChanged(string.Empty);

            if (weaponController != null)
            {
                HandleAmmoStateChanged(
                    weaponController.CurrentAmmoInMag,
                    weaponController.magazineCapacity,
                    weaponController.ReserveAmmo,
                    weaponController.IsReloading,
                    weaponController.ReloadProgress
                );
            }

            if (tabMenuRoot != null)
                tabMenuRoot.SetActive(false);

            ShowInventoryTab();
        }

        public void ShowInventoryTab()
        {
            if (inventoryTabPanel != null) inventoryTabPanel.SetActive(true);
            if (craftingTabPanel != null) craftingTabPanel.SetActive(false);
            if (upgradesTabPanel != null) upgradesTabPanel.SetActive(false);
            RefreshInventoryAndCraftingUI();
        }

        public void ShowCraftingTab()
        {
            if (inventoryTabPanel != null) inventoryTabPanel.SetActive(false);
            if (craftingTabPanel != null) craftingTabPanel.SetActive(true);
            if (upgradesTabPanel != null) upgradesTabPanel.SetActive(false);
            RefreshInventoryAndCraftingUI();
        }

        public void ShowUpgradesTab()
        {
            if (inventoryTabPanel != null) inventoryTabPanel.SetActive(false);
            if (craftingTabPanel != null) craftingTabPanel.SetActive(false);
            if (upgradesTabPanel != null) upgradesTabPanel.SetActive(true);
            RefreshUpgradesTabUI();
        }

        private void HandleActiveWeaponChanged(int activeIndex, WeaponSlotData _)
        {
            RefreshHotbarUI();
            if (weaponController != null)
                weaponController.NotifyAmmoStateChanged();
        }

        private void HandleSlotUnlocked(int _)
        {
            RefreshHotbarUI();
        }

        private void HandleMenuToggled(bool isOpen)
        {
            if (tabMenuRoot != null)
                tabMenuRoot.SetActive(isOpen);

            if (isOpen)
            {
                if (interactPromptText != null)
                    interactPromptText.gameObject.SetActive(false);
                if (trapInspectPanel != null)
                    trapInspectPanel.SetActive(false);

                RefreshInventoryAndCraftingUI();
                RefreshUpgradesTabUI();
            }
        }

        private void HandlePlayerDied()
        {
            if (interactPromptText != null)
                interactPromptText.gameObject.SetActive(false);

            if (trapInspectPanel != null)
                trapInspectPanel.SetActive(false);

            if (tabMenuRoot != null)
                tabMenuRoot.SetActive(false);

            if (mainHudElementsToHideOnUpgrade != null)
            {
                for (int i = 0; i < mainHudElementsToHideOnUpgrade.Length; i++)
                {
                    if (mainHudElementsToHideOnUpgrade[i] != null)
                        mainHudElementsToHideOnUpgrade[i].SetActive(false);
                }
            }

            // Ukrywamy także ewentualne dodatkowe elementy HUD na głównym Canvasie (poza GameOverPanel)
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null)
            {
                Transform canvasT = parentCanvas.transform;
                for (int i = 0; i < canvasT.childCount; i++)
                {
                    GameObject child = canvasT.GetChild(i).gameObject;
                    if (playerStats != null && playerStats.gameOverPanel != null && child == playerStats.gameOverPanel)
                        continue;
                    if (child.name == "GameOverPanel")
                        continue;

                    child.SetActive(false);
                }
            }
        }

        private void HandleUpgradeScreenToggled(bool isOpen)
        {
            if (playerStats != null && playerStats.IsDead)
                return;
            if (isOpen)
            {
                if (interactPromptText != null)
                    interactPromptText.gameObject.SetActive(false);
                if (trapInspectPanel != null)
                    trapInspectPanel.SetActive(false);

                if (mainHudElementsToHideOnUpgrade != null && mainHudElementsToHideOnUpgrade.Length > 0 && !_isMainHudHiddenByUpgrade)
                {
                    if (_hudActiveStateBeforeUpgrade == null || _hudActiveStateBeforeUpgrade.Length != mainHudElementsToHideOnUpgrade.Length)
                        _hudActiveStateBeforeUpgrade = new bool[mainHudElementsToHideOnUpgrade.Length];

                    for (int i = 0; i < mainHudElementsToHideOnUpgrade.Length; i++)
                    {
                        GameObject go = mainHudElementsToHideOnUpgrade[i];
                        if (go != null)
                        {
                            _hudActiveStateBeforeUpgrade[i] = go.activeSelf;
                            go.SetActive(false);
                        }
                        else
                        {
                            _hudActiveStateBeforeUpgrade[i] = false;
                        }
                    }

                    _isMainHudHiddenByUpgrade = true;
                }
            }
            else if (_isMainHudHiddenByUpgrade)
            {
                if (mainHudElementsToHideOnUpgrade != null && _hudActiveStateBeforeUpgrade != null)
                {
                    int count = Mathf.Min(mainHudElementsToHideOnUpgrade.Length, _hudActiveStateBeforeUpgrade.Length);
                    for (int i = 0; i < count; i++)
                    {
                        GameObject go = mainHudElementsToHideOnUpgrade[i];
                        if (go != null)
                            go.SetActive(_hudActiveStateBeforeUpgrade[i]);
                    }
                }

                _isMainHudHiddenByUpgrade = false;
            }
        }

        public void RefreshUpgradesTabUI()
        {
            if (upgradesSummaryText != null)
            {
                float batRange = weaponController != null ? weaponController.meleeRange : (3.1f + PlayerProgression.GetTotalPermanentMeleeRangeBonus());
                float batDmg = weaponController != null ? weaponController.meleeDamage : (32f + PlayerProgression.GetInfinityMeleeDamageBonus());
                int stunPct = weaponController != null ? Mathf.RoundToInt(weaponController.meleeStunChance * 100f) : Mathf.RoundToInt(PlayerProgression.GetMeleeStunChanceBonus() * 100f);
                float pickupRad = playerInteractor != null ? playerInteractor.autoPickupRadius : 2.0f;
                int floorHp = trapUpgradeStats != null ? trapUpgradeStats.EffectiveNewFloorTrapDurability : (TrapUpgradeStats.BaseTrapDurability + PlayerProgression.GetTrapDurabilityBonus());
                int scalePct = Mathf.RoundToInt(PlayerProgression.GetFloorTrapScaleMultiplier() * 100f);

                upgradesSummaryText.text =
                    $"<b>PAŁKA:</b> <color=#FFD95A>{batDmg:0} DMG</color> | <color=#FFD95A>{batRange:0.0} m</color> | Ogłuszenie: <color=#FFE65A>{stunPct}%</color>   " +
                    $"<b>PUŁAPKI:</b> <color=#7BFF8A>{floorHp} użyć</color> ({scalePct}%)   <b>ZBIERANIE:</b> <color=#5CE1FF>{pickupRad:0.0} m</color>";
            }

            if (upgradesListText == null)
                return;

            StringBuilder sb = new StringBuilder();

            // Sekcja 1: Stałe ulepszenia z Drzewka Umiejętności i Infinity
            sb.AppendLine("<color=#5CE1FF><b>STAŁE ULEPSZENIA (Drzewko Umiejętności & Infinity)</b></color>");
            bool anyPermanent = false;

            if (PlayerProgression.IsDodgeUnlocked)
            {
                sb.AppendLine("• <b>Uniki / Odskok (Lewy Alt)</b> [1/1] — odblokowany szybki odskok.");
                anyPermanent = true;
            }
            if (PlayerProgression.MeleeRangeLevel > 0)
            {
                sb.AppendLine($"• <b>Zasięg pałki</b> [{PlayerProgression.MeleeRangeLevel}/{PlayerProgression.MaxMeleeRangeLevel}] — +{PlayerProgression.GetMeleeRangeBonus():0.0} m zasięgu.");
                anyPermanent = true;
            }
            if (PlayerProgression.TrapDurabilityLevel > 0)
            {
                sb.AppendLine($"• <b>Wytrzymałość pułapek</b> [{PlayerProgression.TrapDurabilityLevel}/{PlayerProgression.MaxTrapDurabilityLevel}] — +{PlayerProgression.GetTrapDurabilityBonus()} użyć dla nowych pułapek.");
                anyPermanent = true;
            }
            if (PlayerProgression.FloorTrapSizeLevel > 0)
            {
                int bonusPct = PlayerProgression.FloorTrapSizeLevel * 20;
                sb.AppendLine($"• <b>Rozmiar pułapki podłogowej</b> [{PlayerProgression.FloorTrapSizeLevel}/{PlayerProgression.MaxFloorTrapSizeLevel}] — +{bonusPct}% rozmiaru i strefy rażenia.");
                anyPermanent = true;
            }
            if (PlayerProgression.RerollLevel > 0)
            {
                sb.AppendLine($"• <b>Reroll ulepszeń</b> [{PlayerProgression.RerollLevel}/{PlayerProgression.MaxRerollLevel}] — {PlayerProgression.GetMaxRerollsPerRun()} przelosowania na rundę.");
                anyPermanent = true;
            }
            if (PlayerProgression.MeleeStunLevel > 0)
            {
                sb.AppendLine($"• <b>Ogłuszanie pałką</b> [{PlayerProgression.MeleeStunLevel}/{PlayerProgression.MaxMeleeStunLevel}] — +{Mathf.RoundToInt(PlayerProgression.GetMeleeStunChanceBonus() * 100f)}% szansy na ogłuszenie (1s).");
                anyPermanent = true;
            }
            if (PlayerProgression.VampirismLevel > 0)
            {
                sb.AppendLine($"• <b>Wampiryzm</b> [{PlayerProgression.VampirismLevel}/{PlayerProgression.MaxVampirismLevel}] — +{PlayerProgression.GetVampirismHealBonus():0.#} HP za zabójstwo.");
                anyPermanent = true;
            }
            if (PlayerProgression.SkillSlowLevel > 0)
            {
                sb.AppendLine($"• <b>Spowolnienie</b> [{PlayerProgression.SkillSlowLevel}/{PlayerProgression.MaxSkillSlowLevel}] — spowalnia trafionych wrogów o {Mathf.RoundToInt(PlayerProgression.GetSkillSlowPercent() * 100f)}%.");
                anyPermanent = true;
            }
            if (PlayerProgression.InfinityMeleeRangePurchases > 0)
            {
                sb.AppendLine($"• <b>[Infinity] Zasięg pałki</b> [x{PlayerProgression.InfinityMeleeRangePurchases}] — +{PlayerProgression.GetInfinityMeleeRangeBonus():0.1} m.");
                anyPermanent = true;
            }
            if (PlayerProgression.InfinityMeleeDamagePurchases > 0)
            {
                sb.AppendLine($"• <b>[Infinity] Obrażenia pałki</b> [x{PlayerProgression.InfinityMeleeDamagePurchases}] — +{PlayerProgression.GetInfinityMeleeDamageBonus():0} DMG.");
                anyPermanent = true;
            }
            if (!anyPermanent)
            {
                sb.AppendLine("<color=#9AA5B4>Brak odblokowanych stałych umiejętności (odblokuj w Menu Głównym).</color>");
            }

            sb.AppendLine();

            // Sekcja 2: Ulepszenia z bieżącej rundy (Level Up)
            sb.AppendLine("<color=#FFD95A><b>ULEPSZENIA Z RUNDY (Level Up)</b></color>");
            if (upgradeManager != null && upgradeManager.AcquiredUpgrades != null && upgradeManager.AcquiredUpgrades.Count > 0)
            {
                for (int i = 0; i < upgradeManager.AcquiredUpgrades.Count; i++)
                {
                    UpgradeManager.AcquiredRunUpgrade upg = upgradeManager.AcquiredUpgrades[i];
                    sb.AppendLine($"• <b>{upg.title}</b> <color=#FFD95A>[x{upg.stacks}]</color> — <color=#CFD8E3>{upg.description}</color>");
                }
            }
            else
            {
                sb.AppendLine("<color=#9AA5B4>Brak wybranych kart Level Up w tej rundzie.</color>");
            }

            upgradesListText.text = sb.ToString();
        }

        private void HandleCrafted(CraftingRecipeData _)
        {
            RefreshInventoryAndCraftingUI();
        }

        private void HandleInteractPromptChanged(string prompt)
        {
            if (interactPromptText == null)
                return;

            bool blockedByMenu = UpgradeManager.IsUpgradeScreenOpen
                || (playerStats != null && playerStats.IsDead)
                || (hotbarController != null && hotbarController.IsInventoryMenuOpen);
            bool hasText = !blockedByMenu && !string.IsNullOrEmpty(prompt);
            interactPromptText.gameObject.SetActive(hasText);
            interactPromptText.text = hasText ? prompt : string.Empty;
        }

        private void HandleTrapInspectChanged(string inspectInfo)
        {
            bool blockedByMenu = UpgradeManager.IsUpgradeScreenOpen
                || (playerStats != null && playerStats.IsDead)
                || (hotbarController != null && hotbarController.IsInventoryMenuOpen);
            bool hasInfo = !blockedByMenu && !string.IsNullOrEmpty(inspectInfo);
            if (trapInspectPanel != null)
                trapInspectPanel.SetActive(hasInfo);

            if (trapInspectText != null)
                trapInspectText.text = hasInfo ? inspectInfo : string.Empty;
        }

        private void HandleDryFire()
        {
            _dryFireFlashUntil = Time.unscaledTime + 0.8f;
        }

        private void HandleAmmoStateChanged(int inMag, int magCap, int reserve, bool isReloading, float reloadProgress)
        {
            if (ammoStatusText == null)
                return;

            WeaponSlotData activeWeapon = hotbarController != null ? hotbarController.ActiveWeapon : null;
            if (activeWeapon != null && !activeWeapon.usesAmmo)
            {
                if (activeWeapon.slotType == HotbarSlotType.MeleeWeapon)
                    ammoStatusText.text = $"{activeWeapon.displayName.ToUpperInvariant()}\n<size=65%>Walka wręcz (LPM)</size>";
                else
                    ammoStatusText.text = activeWeapon.displayName.ToUpperInvariant();
                ammoStatusText.color = Color.white;
                return;
            }

            string weaponLabel = activeWeapon != null ? activeWeapon.displayName.ToUpperInvariant() : "PISTOLET";

            if (isReloading)
            {
                int pct = Mathf.RoundToInt(reloadProgress * 100f);
                ammoStatusText.text = $"{weaponLabel}  {inMag} / {reserve}\n<size=70%>PRZEŁADOWANIE... {pct}%</size>";
                ammoStatusText.color = new Color(1f, 0.82f, 0.25f);
            }
            else if (inMag == 0 && reserve == 0 && Time.unscaledTime < _dryFireFlashUntil)
            {
                ammoStatusText.text = $"{weaponLabel}  0 / 0\n<size=70%>BRAK AMUNICJI! (Zdobądź lub wytwórz)</size>";
                ammoStatusText.color = new Color(1f, 0.3f, 0.25f);
            }
            else if (inMag == 0 && reserve > 0)
            {
                ammoStatusText.text = $"{weaponLabel}  0 / {reserve}\n<size=70%>[R] Przeładuj</size>";
                ammoStatusText.color = new Color(1f, 0.55f, 0.2f);
            }
            else
            {
                ammoStatusText.text = $"{weaponLabel}  {inMag} / {reserve}";
                ammoStatusText.color = Color.white;
            }
        }

        private void BuildDynamicUI()
        {
            if (resourceInventory != null && inventorySlotsContainer != null && inventorySlotPrefab != null)
            {
                for (int i = 0; i < resourceInventory.SlotCount; i++)
                {
                    InventorySlotUI slotUI = Instantiate(inventorySlotPrefab, inventorySlotsContainer);
                    _spawnedInventorySlots.Add(slotUI);
                }
            }

            if (craftingSystem != null && craftingRowsContainer != null && craftingRowPrefab != null)
            {
                for (int i = 0; i < craftingSystem.Recipes.Count; i++)
                {
                    CraftingRecipeRowUI rowUI = Instantiate(craftingRowPrefab, craftingRowsContainer);
                    _spawnedCraftingRows.Add(rowUI);
                }
            }
        }

        private void RefreshHotbarUI()
        {
            if (hotbarController == null || weaponSlotUIs == null)
                return;

            for (int i = 0; i < weaponSlotUIs.Length && i < WeaponHotbarController.HotbarSize; i++)
            {
                if (weaponSlotUIs[i] == null)
                    continue;

                bool isActive = i == hotbarController.ActiveSlotIndex;
                bool isUnlocked = hotbarController.IsSlotUnlocked(i);
                weaponSlotUIs[i].Bind(i, hotbarController.GetSlot(i), isActive, isUnlocked);
            }
        }

        private void RefreshInventoryAndCraftingUI()
        {
            if (resourceInventory != null)
            {
                for (int i = 0; i < _spawnedInventorySlots.Count && i < resourceInventory.SlotCount; i++)
                {
                    _spawnedInventorySlots[i].Bind(
                        i,
                        resourceInventory.Slots[i],
                        HandleDropSlotClicked,
                        HandlePlaceTrapFromSlotClicked
                    );
                }
            }

            if (craftingSystem != null)
            {
                for (int i = 0; i < _spawnedCraftingRows.Count && i < craftingSystem.Recipes.Count; i++)
                {
                    CraftingRecipeData recipe = craftingSystem.Recipes[i];
                    bool canCraft = craftingSystem.CanCraft(recipe);
                    _spawnedCraftingRows[i].Bind(recipe, resourceInventory, ammoPool, canCraft, HandleCraftRecipeClicked);
                }
            }
        }

        private void HandleDropSlotClicked(int slotIndex)
        {
            if (resourceInventory != null)
                resourceInventory.DropFromSlot(slotIndex, false);
        }

        private void HandlePlaceTrapFromSlotClicked(int slotIndex)
        {
            if (playerInteractor == null || hotbarController == null)
                return;

            // Zamykamy menu TAB i wyposażamy wybraną pułapkę (stawianie pod klawiszem F)
            hotbarController.SetInventoryMenuOpen(false);
            playerInteractor.EquipTrapFromSlot(slotIndex);
        }

        private void HandleCraftRecipeClicked(CraftingRecipeData recipe)
        {
            if (craftingSystem != null)
                craftingSystem.TryCraft(recipe);
        }
    }
}
