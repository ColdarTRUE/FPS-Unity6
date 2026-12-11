using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje interakcję ze światem (podnoszenie surowców i amunicji klawiszem E),
    /// inspekcję postawionych pułapek (podłogowych i ściennych prądowych) przy celowaniu,
    /// oraz tryb podglądu i stawiania pułapek pod klawiszem F (zielony = OK, czerwony = blokada, rolka/Q = zmiana typu pułapki).
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("Automatyczne zbieranie przedmiotów (przechodzenie po nich)")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform playerBodyTransform;
        [Min(0.5f)]
        public float autoPickupRadius = 2.0f;
        [SerializeField] private float pickupCollectDistance = 1.05f;
        [SerializeField] private float pickupMagnetSpeed = 9.5f;
        [SerializeField] private float interactDistance = 3.2f;
        [SerializeField] private LayerMask interactLayers = ~0;
        public AudioClip pickupClip;
        public AudioClip[] pickupClipVariants;
        [SerializeField] private AudioSource pickupAudioSource;

        [Header("Podgląd i stawianie pułapek (F)")]
        [SerializeField] private float trapPlaceDistance = 5.0f;
        [SerializeField] private LayerMask groundLayers = ~0;
        [SerializeField] private float trapSurfaceOffset = 0.02f;
        [SerializeField] private float trapGridSize = 0.5f;
        [SerializeField] private float floorYawSnapDegrees = 90f;
        [SerializeField] private Vector3 floorClearanceHalfExtents = new Vector3(0.58f, 0.22f, 0.58f);
        [SerializeField] private Vector3 wallClearanceHalfExtents = new Vector3(0.45f, 0.45f, 0.16f);
        [SerializeField] private Color validPreviewColor = new Color(0.15f, 0.95f, 0.25f, 0.48f);
        [SerializeField] private Color invalidPreviewColor = new Color(0.95f, 0.18f, 0.18f, 0.48f);

        [Header("Inspekcja postawionej pułapki")]
        [SerializeField] private float trapInspectDistance = 6.0f;

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private ResourceInventory resourceInventory;
        [SerializeField] private AmmoPool ammoPool;
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private TrapUpgradeStats trapUpgradeStats;

        private PlayerStats _playerStats;
        private WorldPickup _focusedPickup;
        private AmmoPickup _focusedAmmoPickup;
        private WeaponSupplyCrate _focusedCrate;
        private CrateLootPickup _focusedCrateLoot;
        private string _lastTrapInspectText = string.Empty;

        private bool _isPlacementPreviewActive;
        private ItemData _equippedTrapItem;
        private int _previewTrapSlotIndex = -1;
        private GameObject _previewInstance;
        private Renderer[] _previewRenderers;
        private Material _previewMaterial;
        private bool _canPlaceAtPreview;
        private Vector3 _previewTargetPos;
        private Quaternion _previewTargetRot;
        private string _lastPromptText = string.Empty;
        private string _transientPromptText = string.Empty;
        private float _transientPromptUntil;

        public WorldPickup FocusedPickup => _focusedPickup;
        public AmmoPickup FocusedAmmoPickup => _focusedAmmoPickup;
        public bool IsPlacementPreviewActive => _isPlacementPreviewActive;
        public ItemData EquippedTrapItem => _equippedTrapItem;
        public event Action<string> OnInteractPromptChanged;
        public event Action<string> OnTrapInspectChanged;

        private void Awake()
        {
            if (playerCamera == null)
                playerCamera = Camera.main;

            if (playerBodyTransform == null)
            {
                _playerStats = FindAnyObjectByType<PlayerStats>();
                playerBodyTransform = _playerStats != null ? _playerStats.transform : transform;
            }
            else
            {
                _playerStats = FindAnyObjectByType<PlayerStats>();
            }

            if (resourceInventory == null)
                resourceInventory = FindAnyObjectByType<ResourceInventory>();

            if (ammoPool == null)
                ammoPool = FindAnyObjectByType<AmmoPool>();

            if (hotbarController == null)
                hotbarController = GetComponent<WeaponHotbarController>();

            if (trapUpgradeStats == null)
                trapUpgradeStats = FindAnyObjectByType<TrapUpgradeStats>();

            if (pickupAudioSource == null)
            {
                pickupAudioSource = gameObject.AddComponent<AudioSource>();
                pickupAudioSource.playOnAwake = false;
                pickupAudioSource.spatialBlend = 0f;
            }

            groundLayers &= ~(1 << 2);
            groundLayers &= ~(1 << 8);
        }

        private void OnDisable()
        {
            CancelTrapPlacementPreview();
        }

        private void OnDestroy()
        {
            CancelTrapPlacementPreview();
            if (_previewMaterial != null)
                Destroy(_previewMaterial);
        }

        private void Update()
        {
            bool menuBlocking = (hotbarController != null && hotbarController.IsInventoryMenuOpen)
                || UpgradeManager.IsUpgradeScreenOpen
                || (_playerStats != null && _playerStats.IsDead);

            if (menuBlocking)
            {
                if (_isPlacementPreviewActive)
                    CancelTrapPlacementPreview();

                _transientPromptText = string.Empty;
                _transientPromptUntil = 0f;
                SetFocusedTarget(null, null, null);
                EmitPrompt(string.Empty);
                UpdateTrapInspectState(null);
                return;
            }

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (_isPlacementPreviewActive)
            {
                UpdateTrapInspectState(null);

                // Klawisz Q lub rolka myszy: przełączenie na inny typ pułapki w ekwipunku
                bool cycleNext = (kb != null && kb.qKey.wasPressedThisFrame)
                    || (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.1f);
                if (cycleNext)
                {
                    CyclePreviewTrapSlot();
                }

                UpdateTrapPlacementPreview();

                bool cancelPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame)
                    || (kb != null && kb.escapeKey.wasPressedThisFrame);

                if (cancelPressed)
                {
                    CancelTrapPlacementPreview();
                    return;
                }

                if (kb != null && kb.fKey.wasPressedThisFrame)
                {
                    if (_canPlaceAtPreview)
                        ConfirmTrapPlacement();
                    else
                        CancelTrapPlacementPreview();
                }

                return;
            }

            UpdateAutoPickupMagnet();
            UpdateCrateFocus();
            UpdateTrapInspectionFocus();

            if (_focusedCrate == null && Time.time >= _transientPromptUntil && !string.IsNullOrEmpty(_transientPromptText))
            {
                _transientPromptText = string.Empty;
                EmitPrompt(string.Empty);
            }

            if (kb == null)
                return;

            // Klawisz E: otwieranie skrzynki lub podnoszenie/zamiana broni Roguelike (z podglądem statystyk)
            if (kb.eKey.wasPressedThisFrame)
            {
                if (_focusedCrate != null)
                {
                    TryOpenFocusedCrate();
                }
                else if (_focusedCrateLoot != null && _focusedCrateLoot.roguelikeWeapon != null && _focusedCrateLoot.CanBePickedUp)
                {
                    if (CollectCrateLoot(_focusedCrateLoot))
                    {
                        Destroy(_focusedCrateLoot.gameObject);
                        _focusedCrateLoot = null;
                        FPS.Systems.UI.RoguelikeLootTooltipUI.HideTooltip();
                        PlayPickupSound();
                    }
                }
            }

            if (kb.fKey.wasPressedThisFrame)
            {
                TryStartEquippedTrapPreview();
            }
        }

        /// <summary>
        /// Wyposaża wybraną pułapkę z ekwipunku (TAB) do aktywnego użycia pod klawiszem F oraz odblokowuje slot 4.
        /// </summary>
        public bool EquipTrapFromSlot(int slotIndex)
        {
            if (resourceInventory == null || slotIndex < 0 || slotIndex >= resourceInventory.SlotCount)
                return false;

            InventorySlot slot = resourceInventory.Slots[slotIndex];
            if (slot.IsEmpty || !slot.item.isPlaceableTrap || slot.item.trapPrefab == null)
                return false;

            _equippedTrapItem = slot.item;

            if (hotbarController != null)
            {
                hotbarController.UnlockSlot((int)HotbarSlotType.Equipment, equipImmediately: true);
            }

            ShowTransientPrompt($"Wyposażono: {_equippedTrapItem.displayName} — naciśnij [F], aby postawić", 2.5f);
            return true;
        }

        public bool TryStartEquippedTrapPreview()
        {
            if (resourceInventory == null)
                return false;

            if (_equippedTrapItem == null)
            {
                ShowTransientPrompt("Najpierw wyposaż pułapkę z ekwipunku [TAB]", 2.0f);
                return false;
            }

            int slotIndex = FindSlotForItem(_equippedTrapItem);
            if (slotIndex < 0)
            {
                _equippedTrapItem = null;
                ShowTransientPrompt("Brak wyposażonej pułapki — wybierz inną w ekwipunku [TAB]", 2.0f);
                return false;
            }

            return StartTrapPlacementFromSlot(slotIndex);
        }

        private int FindSlotForItem(ItemData targetItem)
        {
            if (resourceInventory == null || targetItem == null)
                return -1;

            for (int i = 0; i < resourceInventory.SlotCount; i++)
            {
                InventorySlot slot = resourceInventory.Slots[i];
                if (!slot.IsEmpty && slot.item == targetItem)
                    return i;
            }
            return -1;
        }

        private void ShowTransientPrompt(string message, float duration)
        {
            if (UpgradeManager.IsUpgradeScreenOpen)
                return;

            _transientPromptText = message;
            _transientPromptUntil = Time.time + duration;
            EmitPrompt(message);
        }

        public bool StartTrapPlacementFromSlot(int slotIndex)
        {
            if (resourceInventory == null || slotIndex < 0 || slotIndex >= resourceInventory.SlotCount)
                return false;

            InventorySlot slot = resourceInventory.Slots[slotIndex];
            if (slot.IsEmpty || !slot.item.isPlaceableTrap || slot.item.trapPrefab == null)
                return false;

            CancelTrapPlacementPreview();

            _previewTrapSlotIndex = slotIndex;
            _isPlacementPreviewActive = true;
            _focusedPickup = null;
            _focusedAmmoPickup = null;

            CreatePreviewGhost(slot.item.trapPrefab);
            UpdateTrapPlacementPreview();
            return true;
        }

        public void CancelTrapPlacementPreview()
        {
            _isPlacementPreviewActive = false;
            _previewTrapSlotIndex = -1;
            _canPlaceAtPreview = false;

            if (_previewInstance != null)
            {
                Destroy(_previewInstance);
                _previewInstance = null;
                _previewRenderers = null;
            }

            EmitPrompt(string.Empty);
        }

        private void CyclePreviewTrapSlot()
        {
            if (resourceInventory == null || resourceInventory.SlotCount <= 1)
                return;

            for (int offset = 1; offset < resourceInventory.SlotCount; offset++)
            {
                int candidate = (_previewTrapSlotIndex + offset) % resourceInventory.SlotCount;
                InventorySlot slot = resourceInventory.Slots[candidate];
                if (!slot.IsEmpty && slot.item.isPlaceableTrap && slot.item.trapPrefab != null)
                {
                    StartTrapPlacementFromSlot(candidate);
                    return;
                }
            }
        }

        private void CreatePreviewGhost(GameObject trapPrefab)
        {
            _previewInstance = Instantiate(trapPrefab);
            _previewInstance.name = "TrapPlacementPreviewGhost";

            foreach (WoodenFloorTrap t in _previewInstance.GetComponentsInChildren<WoodenFloorTrap>(true))
                Destroy(t);
            foreach (ElectricWallTrap t in _previewInstance.GetComponentsInChildren<ElectricWallTrap>(true))
                Destroy(t);
            foreach (AudioSource a in _previewInstance.GetComponentsInChildren<AudioSource>(true))
                Destroy(a);
            foreach (TrapInspectTarget it in _previewInstance.GetComponentsInChildren<TrapInspectTarget>(true))
                Destroy(it);
            foreach (Rigidbody rb in _previewInstance.GetComponentsInChildren<Rigidbody>(true))
                Destroy(rb);
            foreach (Collider col in _previewInstance.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            EnsurePreviewMaterial();

            _previewRenderers = _previewInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _previewRenderers.Length; i++)
            {
                _previewRenderers[i].sharedMaterial = _previewMaterial;
                _previewRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _previewRenderers[i].receiveShadows = false;
            }
        }

        private void EnsurePreviewMaterial()
        {
            if (_previewMaterial != null)
                return;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit");

            _previewMaterial = new Material(shader);
            _previewMaterial.color = validPreviewColor;
        }

        private void UpdateTrapPlacementPreview()
        {
            if (_previewInstance == null || playerCamera == null || resourceInventory == null)
            {
                CancelTrapPlacementPreview();
                return;
            }

            if (_previewTrapSlotIndex < 0 || _previewTrapSlotIndex >= resourceInventory.SlotCount
                || resourceInventory.Slots[_previewTrapSlotIndex].IsEmpty)
            {
                CancelTrapPlacementPreview();
                return;
            }

            ItemData trapItem = resourceInventory.Slots[_previewTrapSlotIndex].item;
            bool isWallTrap = trapItem.trapPlacementSurface == TrapPlacementSurface.Wall;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            bool hitSurface = Physics.Raycast(ray, out RaycastHit hit, trapPlaceDistance, groundLayers, QueryTriggerInteraction.Ignore);

            float snappedYaw = floorYawSnapDegrees > 0.1f
                ? Mathf.Round(playerCamera.transform.eulerAngles.y / floorYawSnapDegrees) * floorYawSnapDegrees
                : playerCamera.transform.eulerAngles.y;
            Quaternion yawOnly = Quaternion.Euler(0f, snappedYaw, 0f);
            _canPlaceAtPreview = false;

            if (hitSurface)
            {
                float upDot = Vector3.Dot(hit.normal, Vector3.up);

                if (isWallTrap)
                {
                    Vector3 wallNormal = hit.normal.normalized;
                    Vector3 snappedPoint = hit.point;
                    Vector3 wallRight = Vector3.Cross(Vector3.up, wallNormal);
                    if (trapGridSize > 0.01f && wallRight.sqrMagnitude > 0.001f)
                    {
                        wallRight.Normalize();
                        Vector3 wallUp = Vector3.Cross(wallNormal, wallRight).normalized;
                        float planeDist = Vector3.Dot(hit.point, wallNormal);
                        float u = Mathf.Round(Vector3.Dot(hit.point, wallRight) / trapGridSize) * trapGridSize;
                        float v = Mathf.Round(Vector3.Dot(hit.point, wallUp) / trapGridSize) * trapGridSize;
                        snappedPoint = wallNormal * planeDist + wallRight * u + wallUp * v;
                    }

                    // Weryfikacja, czy przyciągnięty punkt siatki nadal przylega do ściany
                    bool snappedOnWall = Physics.Raycast(
                        snappedPoint + wallNormal * 0.18f,
                        -wallNormal,
                        out RaycastHit wallCheckHit,
                        0.42f,
                        groundLayers,
                        QueryTriggerInteraction.Ignore
                    );

                    Collider surfaceCol = snappedOnWall ? wallCheckHit.collider : hit.collider;
                    Vector3 finalNormal = snappedOnWall ? wallCheckHit.normal : wallNormal;
                    if (snappedOnWall)
                        snappedPoint = wallCheckHit.point;

                    _previewTargetPos = snappedPoint + finalNormal * trapSurfaceOffset;
                    _previewTargetRot = Quaternion.LookRotation(finalNormal, Vector3.up);
                    bool verticalWall = snappedOnWall && Mathf.Abs(Vector3.Dot(finalNormal, Vector3.up)) <= 0.3f;
                    bool clear = !HasPlacementObstruction(_previewTargetPos, _previewTargetRot, surfaceCol, true, finalNormal);
                    _canPlaceAtPreview = verticalWall && clear;
                }
                else
                {
                    Vector3 snappedPoint = hit.point;
                    if (trapGridSize > 0.01f)
                    {
                        snappedPoint.x = Mathf.Round(hit.point.x / trapGridSize) * trapGridSize;
                        snappedPoint.z = Mathf.Round(hit.point.z / trapGridSize) * trapGridSize;
                    }

                    // Weryfikacja, czy przyciągnięty punkt siatki leży na podłodze
                    bool snappedOnFloor = Physics.Raycast(
                        snappedPoint + Vector3.up * 0.35f,
                        Vector3.down,
                        out RaycastHit floorCheckHit,
                        0.75f,
                        groundLayers,
                        QueryTriggerInteraction.Ignore
                    );

                    Collider surfaceCol = snappedOnFloor ? floorCheckHit.collider : hit.collider;
                    Vector3 finalNormal = snappedOnFloor ? floorCheckHit.normal : hit.normal;
                    if (snappedOnFloor)
                        snappedPoint = floorCheckHit.point;

                    _previewTargetPos = snappedPoint + finalNormal * trapSurfaceOffset;
                    _previewTargetRot = Quaternion.FromToRotation(Vector3.up, finalNormal) * yawOnly;
                    bool flatFloor = snappedOnFloor && Vector3.Dot(finalNormal, Vector3.up) >= 0.75f;
                    bool clear = !HasPlacementObstruction(_previewTargetPos, _previewTargetRot, surfaceCol, false, finalNormal);
                    _canPlaceAtPreview = flatFloor && clear;
                }
            }
            else
            {
                _previewTargetPos = playerCamera.transform.position + playerCamera.transform.forward * trapPlaceDistance;
                _previewTargetRot = isWallTrap ? Quaternion.LookRotation(-playerCamera.transform.forward, Vector3.up) : yawOnly;
                _canPlaceAtPreview = false;
            }

            _previewInstance.transform.SetPositionAndRotation(_previewTargetPos, _previewTargetRot);
            if (!isWallTrap)
            {
                float floorScale = PlayerProgression.GetFloorTrapScaleMultiplier();
                _previewInstance.transform.localScale = new Vector3(floorScale, 1f, floorScale);
            }
            else
            {
                _previewInstance.transform.localScale = Vector3.one;
            }

            if (_previewMaterial != null)
            {
                _previewMaterial.color = _canPlaceAtPreview ? validPreviewColor : invalidPreviewColor;
            }

            string surfaceHint = isWallTrap ? "ścianie" : "podłodze";
            EmitPrompt(_canPlaceAtPreview
                ? $"[F] Postaw: {trapItem.displayName}  |  [Q] Zmień  |  [PPM/ESC] Anuluj"
                : $"Wyceluj w wolne miejsce na {surfaceHint} ({trapItem.displayName})  |  [PPM/ESC] Anuluj");
        }

        private bool HasPlacementObstruction(Vector3 placePos, Quaternion placeRot, Collider surfaceCollider, bool isWallTrap, Vector3 surfaceNormal)
        {
            Vector3 halfExtents = isWallTrap ? wallClearanceHalfExtents : floorClearanceHalfExtents;
            if (!isWallTrap)
            {
                float floorScale = PlayerProgression.GetFloorTrapScaleMultiplier();
                halfExtents = new Vector3(halfExtents.x * floorScale, halfExtents.y, halfExtents.z * floorScale);
            }
            float normalPush = isWallTrap ? (halfExtents.z + 0.06f) : (halfExtents.y + 0.08f);
            Vector3 checkCenter = placePos + surfaceNormal * normalPush;

            Collider[] overlaps = Physics.OverlapBox(
                checkCenter,
                halfExtents,
                placeRot,
                ~0,
                QueryTriggerInteraction.Collide
            );

            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider col = overlaps[i];
                if (col == null || col == surfaceCollider)
                    continue;

                if (isWallTrap)
                {
                    // Pułapka ścienna: ignorujemy pułapki podłogowe oraz ich triggery;
                    // blokujemy tylko inną pułapkę ścienną w tym samym miejscu lub solidną przeszkodę
                    ElectricWallTrap otherWallTrap = col.GetComponentInParent<ElectricWallTrap>();
                    if (otherWallTrap != null)
                    {
                        if (Vector3.Distance(otherWallTrap.transform.position, placePos) < 0.85f)
                            return true;
                        continue;
                    }

                    if (col.GetComponentInParent<WoodenFloorTrap>() != null)
                        continue;

                    if (!col.isTrigger)
                        return true;
                }
                else
                {
                    // Pułapka podłogowa: ignorujemy strefę rażenia/trigger pułapki prądowej na ścianie;
                    // blokujemy tylko inną pułapkę podłogową lub solidną bryłę przeszkody
                    if (col.GetComponentInParent<ElectricWallTrap>() != null)
                        continue;

                    if (col.GetComponentInParent<WoodenFloorTrap>() != null)
                        return true;

                    if (!col.isTrigger)
                        return true;
                }
            }

            return false;
        }

        private void ConfirmTrapPlacement()
        {
            if (!_canPlaceAtPreview || resourceInventory == null)
                return;

            InventorySlot slot = resourceInventory.Slots[_previewTrapSlotIndex];
            if (slot.IsEmpty || !slot.item.isPlaceableTrap || slot.item.trapPrefab == null)
            {
                CancelTrapPlacementPreview();
                return;
            }

            GameObject placedObj = Instantiate(slot.item.trapPrefab, _previewTargetPos, _previewTargetRot);
            WoodenFloorTrap floorTrap = placedObj.GetComponentInChildren<WoodenFloorTrap>(true);
            if (floorTrap != null)
            {
                if (trapUpgradeStats != null)
                    trapUpgradeStats.ApplyToNewTrap(floorTrap);
                FPS.Systems.Audio.ArenaAnnouncer.NotifyFloorTrapPlaced();
            }

            ElectricWallTrap wallTrap = placedObj.GetComponentInChildren<ElectricWallTrap>(true);
            if (wallTrap != null)
            {
                if (trapUpgradeStats != null)
                    trapUpgradeStats.ApplyToNewElectricTrap(wallTrap);
                FPS.Systems.Audio.ArenaAnnouncer.NotifyWallTrapPlaced();
            }

            resourceInventory.ConsumeOneFromSlot(_previewTrapSlotIndex);

            // Jeśli zużyto ostatnią sztukę wyposażonej pułapki, czyścimy stan wyposażenia
            if (_equippedTrapItem != null && FindSlotForItem(_equippedTrapItem) < 0)
            {
                _equippedTrapItem = null;
            }

            CancelTrapPlacementPreview();
        }

        public void IncreasePickupRadius(float bonusMeters)
        {
            if (bonusMeters <= 0f)
                return;

            autoPickupRadius += bonusMeters;
        }

        private void UpdateAutoPickupMagnet()
        {
            Transform body = playerBodyTransform != null ? playerBodyTransform : transform;
            Vector3 center = body.position + Vector3.up * 0.6f;

            Collider[] hits = Physics.OverlapSphere(center, autoPickupRadius, ~0, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0)
                return;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null)
                    continue;

                CrateLootPickup crateLoot = col.GetComponentInParent<CrateLootPickup>();
                if (crateLoot != null && crateLoot.CanBePickedUp)
                {
                    // Bronie Roguelike z kartą statystyk wymagają świadomego podniesienia klawiszem [E] po obejrzeniu tooltipa
                    if (crateLoot.roguelikeWeapon != null)
                        continue;

                    if (PullOrCollect(crateLoot.transform, center))
                    {
                        if (CollectCrateLoot(crateLoot))
                        {
                            Destroy(crateLoot.gameObject);
                            PlayPickupSound();
                        }
                    }
                    continue;
                }

                AmmoPickup ammoPickup = col.GetComponentInParent<AmmoPickup>();
                if (ammoPickup != null && ammoPool != null)
                {
                    if (PullOrCollect(ammoPickup.transform, center))
                    {
                        int gained = ammoPool.AddFoundAmmo(ammoPickup.ammoType, ammoPickup.baseAmount);
                        Destroy(ammoPickup.gameObject);
                        PlayPickupSound();
                        ShowTransientPrompt($"+{gained} {ammoPickup.displayName}", 1.3f);
                    }
                    continue;
                }

                WorldPickup worldPickup = col.GetComponentInParent<WorldPickup>();
                if (worldPickup != null && resourceInventory != null && worldPickup.itemData != null)
                {
                    if (PullOrCollect(worldPickup.transform, center))
                    {
                        if (resourceInventory.TryAddItem(worldPickup.itemData, worldPickup.amount, out int remaining))
                        {
                            string itemName = worldPickup.itemData.displayName;
                            int collected = worldPickup.amount - remaining;
                            if (remaining <= 0)
                            {
                                Destroy(worldPickup.gameObject);
                            }
                            else
                            {
                                worldPickup.amount = remaining;
                            }
                            PlayPickupSound();
                            ShowTransientPrompt($"Zebrano: {itemName} x{collected}", 1.3f);
                        }
                    }
                }
            }
        }

        private bool CollectCrateLoot(CrateLootPickup loot)
        {
            if (loot == null)
                return false;

            switch (loot.lootKind)
            {
                case CrateLootKind.FirearmWeapon:
                    if (hotbarController != null)
                    {
                        // Jeśli to wylosowana broń Roguelike, zapisujemy jej instancję (rzadkość, dodatki, afiksy) dla danego slotu przed wyposażeniem!
                        if (loot.roguelikeWeapon != null && RoguelikeArenaManager.IsRoguelikeMode)
                        {
                            int targetSlot = loot.weaponSlotIndex >= 0 ? loot.weaponSlotIndex : (int)HotbarSlotType.PrimaryWeapon;
                            RoguelikeArenaManager.Instance.SetEquippedInstance(targetSlot, loot.roguelikeWeapon);
                        }

                        if (loot.gunsmithWeaponId == GunsmithWeaponId.Katana
                            || loot.gunsmithWeaponId == GunsmithWeaponId.Bat)
                        {
                            hotbarController.EquipMeleeWeapon(loot.gunsmithWeaponId, switchImmediately: true);
                            ShowTransientPrompt($"ZDOBYTO BROŃ: {loot.displayName}!", 3.2f);
                            return true;
                        }
                        if (loot.gunsmithWeaponId == GunsmithWeaponId.NovaShotgun
                            || loot.gunsmithWeaponId == GunsmithWeaponId.SawedOff
                            || loot.gunsmithWeaponId == GunsmithWeaponId.Revolver)
                        {
                            hotbarController.EquipShotgunWeapon(loot.gunsmithWeaponId, switchImmediately: true);
                            ShowTransientPrompt($"ZDOBYTO BROŃ: {loot.displayName}!", 3.2f);
                            return true;
                        }
                        if (loot.weaponSlotIndex >= 0)
                        {
                            hotbarController.UnlockSlot(loot.weaponSlotIndex, equipImmediately: true);
                            ShowTransientPrompt($"ZDOBYTO BROŃ: {loot.displayName}!", 3.2f);
                            return true;
                        }
                    }
                    return false;

                case CrateLootKind.Medkit:
                    PlayerMedkitController medkitCtrl = FindAnyObjectByType<PlayerMedkitController>();
                    if (medkitCtrl != null)
                    {
                        int added = medkitCtrl.AddMedkits(loot.amount);
                        if (added > 0)
                        {
                            ShowTransientPrompt($"Zebrano: Apteczka x{added} ([5] lub [H] aby użyć)", 2.4f);
                            return true;
                        }
                        ShowTransientPrompt("Limit apteczek jest pełny!", 1.5f);
                        return false;
                    }
                    return false;

                case CrateLootKind.Ammo:
                    if (ammoPool != null)
                    {
                        ammoPool.AddAmmo(loot.ammoType, loot.amount);
                        ShowTransientPrompt($"+{loot.amount} {loot.displayName}", 1.8f);
                        return true;
                    }
                    return false;
            }

            return false;
        }

        private void PlayPickupSound()
        {
            AudioClip clip = pickupClip;
            if (pickupClipVariants != null && pickupClipVariants.Length > 0)
            {
                AudioClip picked = pickupClipVariants[UnityEngine.Random.Range(0, pickupClipVariants.Length)];
                if (picked != null)
                    clip = picked;
            }

            if (clip != null && pickupAudioSource != null)
            {
                pickupAudioSource.pitch = UnityEngine.Random.Range(0.94f, 1.08f);
                pickupAudioSource.PlayOneShot(clip, 0.72f);
            }
        }

        private bool PullOrCollect(Transform pickupTransform, Vector3 targetPos)
        {
            float dist = Vector3.Distance(pickupTransform.position, targetPos);
            if (dist <= pickupCollectDistance)
                return true;

            // Płynne przyciąganie przedmiotu w stronę gracza
            pickupTransform.position = Vector3.MoveTowards(pickupTransform.position, targetPos, pickupMagnetSpeed * Time.deltaTime);
            return Vector3.Distance(pickupTransform.position, targetPos) <= pickupCollectDistance;
        }

        private void UpdateCrateFocus()
        {
            Transform body = playerBodyTransform != null ? playerBodyTransform : transform;
            Vector3 playerPos = body.position + Vector3.up * 0.9f;
            float checkRadius = Mathf.Max(interactDistance, 3.5f);

            // 1. Niezawodne wykrywanie skrzyni wokół pozycji gracza (działa identycznie w FPP i TPS bez blokowania przez kamerę)
            WeaponSupplyCrate bestCrate = null;
            float bestScore = float.MaxValue;
            Vector3 lookFwd = playerCamera != null ? playerCamera.transform.forward : body.forward;
            lookFwd.y = 0f;
            if (lookFwd.sqrMagnitude > 0.001f) lookFwd.Normalize();

            Collider[] nearCols = Physics.OverlapSphere(playerPos, checkRadius, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < nearCols.Length; i++)
            {
                if (nearCols[i] == null) continue;
                WeaponSupplyCrate crate = nearCols[i].GetComponentInParent<WeaponSupplyCrate>();
                if (crate == null || crate.IsOpened) continue;

                Vector3 toCrate = crate.transform.position - body.position;
                toCrate.y = 0f;
                float dist = toCrate.magnitude;
                float angle = dist > 0.1f ? Vector3.Angle(lookFwd, toCrate / dist) : 0f;

                // Akceptujemy skrzynię, gdy gracz jest bardzo blisko (<= 2.2m) lub patrzy w jej stronę (<= 80°)
                if (dist <= 2.2f || angle <= 80f)
                {
                    float score = dist + angle * 0.02f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestCrate = crate;
                    }
                }
            }

            // 2. Dodatkowy fallback: raycast z kamery ignorujący kolizje gracza (z wydłużonym zasięgiem w TPS)
            if (bestCrate == null && playerCamera != null)
            {
                float camDist = CameraViewModeController.IsThirdPersonActive ? (checkRadius + 4.5f) : checkRadius;
                Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                RaycastHit[] hits = Physics.RaycastAll(ray, camDist, interactLayers, QueryTriggerInteraction.Collide);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    Collider c = hits[i].collider;
                    if (c == null || c.CompareTag("Player") || c.GetComponentInParent<PlayerStats>() != null)
                        continue;

                    WeaponSupplyCrate crate = c.GetComponentInParent<WeaponSupplyCrate>();
                    if (crate != null && !crate.IsOpened && Vector3.Distance(body.position, crate.transform.position) <= checkRadius + 0.8f)
                    {
                        bestCrate = crate;
                        break;
                    }

                    if (!c.isTrigger)
                        break;
                }
            }

            // 3. Gdy nie celujemy w skrzynię, sprawdzamy czy gracz patrzy na leżący na podłodze drop (etykieta bez zaśmiecania ekranu)
            CrateLootPickup aimedLoot = null;
            if (bestCrate == null && playerCamera != null)
            {
                float lootCheckDist = CameraViewModeController.IsThirdPersonActive ? 8.5f : 5.8f;
                Ray lootRay = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                RaycastHit[] lootHits = Physics.RaycastAll(lootRay, lootCheckDist, ~0, QueryTriggerInteraction.Collide);
                Array.Sort(lootHits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < lootHits.Length; i++)
                {
                    Collider lc = lootHits[i].collider;
                    if (lc == null || lc.CompareTag("Player") || lc.GetComponentInParent<PlayerStats>() != null)
                        continue;

                    CrateLootPickup lp = lc.GetComponentInParent<CrateLootPickup>();
                    if (lp != null && lp.CanBePickedUp)
                    {
                        aimedLoot = lp;
                        break;
                    }

                    if (!lc.isTrigger)
                        break;
                }
            }

            // Gdy nie celujemy bezpośrednio promieniem, ale stoimy tuż obok broni Roguelike (<= 2.8m), też pokazujemy tooltip!
            if (aimedLoot == null && bestCrate == null && RoguelikeArenaManager.IsRoguelikeMode)
            {
                Collider[] nearLootCols = Physics.OverlapSphere(body.position, 2.8f, ~0, QueryTriggerInteraction.Collide);
                float bestDist = float.MaxValue;
                for (int i = 0; i < nearLootCols.Length; i++)
                {
                    CrateLootPickup lp = nearLootCols[i].GetComponentInParent<CrateLootPickup>();
                    if (lp != null && lp.CanBePickedUp && lp.roguelikeWeapon != null)
                    {
                        float d = Vector3.Distance(body.position, lp.transform.position);
                        if (d < bestDist) { bestDist = d; aimedLoot = lp; }
                    }
                }
            }

            _focusedCrateLoot = aimedLoot;
            if (_focusedCrateLoot != null && _focusedCrateLoot.roguelikeWeapon != null)
                FPS.Systems.UI.RoguelikeLootTooltipUI.ShowForLoot(_focusedCrateLoot.roguelikeWeapon);
            else
                FPS.Systems.UI.RoguelikeLootTooltipUI.HideTooltip();

            SetFocusedTarget(null, null, bestCrate);
        }

        private void SetFocusedTarget(WorldPickup pickup, AmmoPickup ammoPickup, WeaponSupplyCrate crate)
        {
            bool lootChanged = _focusedCrate == crate && _focusedPickup == pickup && _focusedAmmoPickup == ammoPickup;
            if (lootChanged && _focusedCrateLoot == null && Time.time < _transientPromptUntil)
                return;

            _focusedPickup = pickup;
            _focusedAmmoPickup = ammoPickup;
            _focusedCrate = crate;

            if (_focusedCrate != null)
                EmitPrompt(_focusedCrate.GetPromptText());
            else if (_focusedCrateLoot != null)
            {
                if (_focusedCrateLoot.roguelikeWeapon != null)
                    EmitPrompt($"[E] Podnieś / Zamień: {_focusedCrateLoot.displayName}");
                else
                {
                    string qty = _focusedCrateLoot.lootKind == CrateLootKind.Ammo ? $" x{_focusedCrateLoot.amount}" : string.Empty;
                    EmitPrompt($"{_focusedCrateLoot.displayName}{qty} — Podejdź, aby podnieść");
                }
            }
            else if (_focusedAmmoPickup != null)
                EmitPrompt(_focusedAmmoPickup.GetPromptText(ammoPool));
            else if (_focusedPickup != null)
                EmitPrompt(_focusedPickup.GetPromptText());
            else if (Time.time < _transientPromptUntil)
                EmitPrompt(_transientPromptText);
            else
                EmitPrompt(string.Empty);
        }

        private void TryOpenFocusedCrate()
        {
            if (_focusedCrate == null)
                return;

            string msg = _focusedCrate.OpenCrate(hotbarController, ammoPool);
            _focusedCrate = null;
            if (!string.IsNullOrEmpty(msg))
            {
                ShowTransientPrompt(msg, 3.8f);
            }
        }

        private void EmitPrompt(string text)
        {
            if (_lastPromptText == text)
                return;

            _lastPromptText = text;
            OnInteractPromptChanged?.Invoke(text);
        }

        private void UpdateTrapInspectionFocus()
        {
            if (playerCamera == null)
                return;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, trapInspectDistance, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            IInspectableTrap targetTrap = null;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null)
                    continue;

                if (hit.collider.CompareTag("Player") || hit.collider.GetComponentInParent<PlayerStats>() != null)
                    continue;

                // Dopasowujemy wyłącznie ścisły hitbox modelu pułapki (TrapInspectTarget),
                // ignorując rozległą strefę rażenia (trigger) pułapki prądowej w pustej przestrzeni
                TrapInspectTarget inspectTarget = hit.collider.GetComponent<TrapInspectTarget>();
                if (inspectTarget != null)
                {
                    targetTrap = inspectTarget.GetTrap();
                    break;
                }

                // Solidna ściana lub przeszkoda zasłania pułapki za nią
                if (!hit.collider.isTrigger)
                    break;
            }

            UpdateTrapInspectState(targetTrap);
        }

        private void UpdateTrapInspectState(IInspectableTrap trap)
        {
            string nextText = trap != null ? trap.GetInspectText() : string.Empty;

            if (_lastTrapInspectText == nextText)
                return;

            _lastTrapInspectText = nextText;
            OnTrapInspectChanged?.Invoke(nextText);
        }

        private void TryPickupFocusedAmmo()
        {
            if (_focusedAmmoPickup == null || ammoPool == null)
                return;

            ammoPool.AddFoundAmmo(_focusedAmmoPickup.ammoType, _focusedAmmoPickup.baseAmount);
            Destroy(_focusedAmmoPickup.gameObject);
            SetFocusedTarget(null, null, null);
        }

        private void TryPickupFocused()
        {
            if (_focusedPickup == null || resourceInventory == null || _focusedPickup.itemData == null)
                return;

            if (resourceInventory.TryAddItem(_focusedPickup.itemData, _focusedPickup.amount, out int remaining))
            {
                if (remaining <= 0)
                {
                    Destroy(_focusedPickup.gameObject);
                    SetFocusedTarget(null, null, null);
                }
                else
                {
                    _focusedPickup.amount = remaining;
                    EmitPrompt(_focusedPickup.GetPromptText());
                }
            }
        }

        public bool TryPlaceTrapFromSlot(int slotIndex)
        {
            return EquipTrapFromSlot(slotIndex);
        }
    }
}
