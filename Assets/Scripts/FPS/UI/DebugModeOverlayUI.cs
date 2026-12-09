using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Rozbudowany Tryb debugowania (Debug Menu / Console Overlay) otwierany klawiszem F1.
    /// Zastępuje prosty przełącznik God Mode pełnym zestawem narzędzi testowych:
    /// - God Mode (skrót B), Noclip (skrót N, swobodny lot 3D bez kolizji z bezpiecznym wyjściem),
    /// - Respienie broni (Karabin, Pistolet, Strzelba Nova, Obrzyn, Skrzynia z bronią),
    /// - Respienie pułapek (podłogowa, prądowa do ekwipunku lub postawienie przed graczem),
    /// - Respienie materiałów i zasobów (Deski, Złom, Apteczki, +5 PKT UM., Level Up),
    /// - Respienie amunicji (Karabin, Pistolet, Strzelba, uzupełnienie aktywnej broni).
    /// </summary>
    public class DebugModeOverlayUI : MonoBehaviour
    {
        public static DebugModeOverlayUI Instance { get; private set; }
        public static bool IsMenuOpen { get; private set; }
        public static bool IsNoclipActive { get; private set; }

        [Header("Referencje zasobów do respienia (auto-uzupełniane w scenach)")]
        public ItemData woodItemData;
        public ItemData scrapItemData;
        public ItemData floorTrapItemData;
        public ItemData electricTrapItemData;
        public GameObject supplyCratePrefab;
        public GameObject floorTrapPrefab;

        [Header("Parametry Noclip")]
        [SerializeField] private float noclipSpeed = 12f;
        [SerializeField] private float noclipSprintMultiplier = 2.4f;
        [SerializeField] private float noclipLookSensitivity = 0.16f;

        private PlayerStats _playerStats;
        private FirstPersonController _fpc;
        private CharacterController _charController;
        private WeaponController _weaponController;
        private WeaponHotbarController _hotbarController;
        private AmmoPool _ammoPool;
        private ResourceInventory _resourceInventory;
        private PlayerMedkitController _medkitController;
        private TrapUpgradeStats _trapUpgradeStats;
        private Camera _mainCam;

        private GameObject _menuRoot;
        private GameObject _hudBadgeRoot;
        private TMP_Text _hudBadgeText;
        private TMP_Text _statusText;
        private Button _godModeBtn;
        private TMP_Text _godModeLabel;
        private Button _noclipBtn;
        private TMP_Text _noclipLabel;

        private float _noclipYaw;
        private float _noclipPitch;

        private void Awake()
        {
            Instance = this;
            IsMenuOpen = false;
            IsNoclipActive = false;

            CacheSceneReferences();
            BuildDebugUI();
            RefreshBadgesAndButtons();
        }

        private void OnEnable()
        {
            PlayerProgression.OnCheatsChanged += HandleCheatsChanged;
            RefreshBadgesAndButtons();
        }

        private void OnDisable()
        {
            PlayerProgression.OnCheatsChanged -= HandleCheatsChanged;
            if (IsNoclipActive)
                SetNoclip(false);
            if (IsMenuOpen)
                SetMenuOpen(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            IsMenuOpen = false;
            IsNoclipActive = false;
        }

        private void CacheSceneReferences()
        {
            _playerStats = FindAnyObjectByType<PlayerStats>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _charController = _fpc != null ? _fpc.GetComponent<CharacterController>() : FindAnyObjectByType<CharacterController>();
            _weaponController = FindAnyObjectByType<WeaponController>();
            _hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            _ammoPool = FindAnyObjectByType<AmmoPool>();
            _resourceInventory = FindAnyObjectByType<ResourceInventory>();
            _medkitController = FindAnyObjectByType<PlayerMedkitController>();
            _trapUpgradeStats = FindAnyObjectByType<TrapUpgradeStats>();
            _mainCam = Camera.main;

            if (supplyCratePrefab == null)
            {
                WaveManager wm = FindAnyObjectByType<WaveManager>();
                if (wm != null)
                {
                    var field = typeof(WaveManager).GetField("weaponSupplyCratePrefab", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (field != null)
                        supplyCratePrefab = field.GetValue(wm) as GameObject;
                }
            }
        }

        private void HandleCheatsChanged()
        {
            if (!PlayerProgression.DebugModeEnabled)
            {
                if (IsNoclipActive) SetNoclip(false);
                if (IsMenuOpen) SetMenuOpen(false);
            }
            RefreshBadgesAndButtons();
        }

        private void Update()
        {
            if (_playerStats != null && _playerStats.IsDead)
            {
                if (IsNoclipActive) SetNoclip(false);
                if (IsMenuOpen) SetMenuOpen(false);
                RefreshBadgesAndButtons();
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                // F1: otwiera/zamyka Tryb debugowania (w Editorze/Dev Build zawsze dostępny, w Release gdy DebugModeEnabled)
                bool canUseDebug = Debug.isDebugBuild || Application.isEditor || PlayerProgression.DebugModeEnabled;
                if (canUseDebug && kb.f1Key.wasPressedThisFrame)
                {
                    if (!IsMenuOpen)
                    {
                        if (!PauseOptionsOverlayUI.IsPauseOpen && !UpgradeManager.IsUpgradeScreenOpen)
                        {
                            if (!PlayerProgression.DebugModeEnabled)
                                PlayerProgression.DebugModeEnabled = true;
                            SetMenuOpen(true);
                        }
                    }
                    else
                    {
                        SetMenuOpen(false);
                    }
                }
                else if (IsMenuOpen && kb.escapeKey.wasPressedThisFrame)
                {
                    SetMenuOpen(false);
                    return;
                }

                // N: szybki przełącznik Noclip gdy Tryb debugowania jest aktywny i nie otwarto żadnego menu
                if (PlayerProgression.DebugModeEnabled
                    && !IsMenuOpen
                    && !PauseOptionsOverlayUI.IsPauseOpen
                    && !UpgradeManager.IsUpgradeScreenOpen
                    && (_hotbarController == null || !_hotbarController.IsInventoryMenuOpen)
                    && kb.nKey.wasPressedThisFrame)
                {
                    SetNoclip(!IsNoclipActive);
                }
            }

            if (IsNoclipActive && !IsMenuOpen && !PauseOptionsOverlayUI.IsPauseOpen && !UpgradeManager.IsUpgradeScreenOpen && Time.timeScale > 0f)
            {
                UpdateNoclipMovement();
            }
        }

        public void SetMenuOpen(bool open)
        {
            if (open && (_playerStats != null && _playerStats.IsDead))
                return;

            IsMenuOpen = open;
            if (_menuRoot != null)
            {
                _menuRoot.transform.SetAsLastSibling();
                _menuRoot.SetActive(open);
            }

            if (_playerStats != null)
            {
                if (open)
                {
                    _playerStats.SetPlayerControlState(false);
                }
                else
                {
                    _playerStats.SetPlayerControlState(true);
                    // Jeśli Noclip nadal jest włączony, utrzymujemy wyłączony FirstPersonController i CharacterController
                    if (IsNoclipActive)
                    {
                        if (_fpc != null) _fpc.enabled = false;
                        if (_charController != null) _charController.enabled = false;
                    }
                }
            }
            else
            {
                Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = open;
            }

            RefreshBadgesAndButtons();
        }

        public void SetNoclip(bool enabled)
        {
            if (IsNoclipActive == enabled)
                return;

            if (_fpc == null) _fpc = FindAnyObjectByType<FirstPersonController>();
            if (_charController == null && _fpc != null) _charController = _fpc.GetComponent<CharacterController>();
            if (_mainCam == null) _mainCam = Camera.main;

            if (enabled)
            {
                if (!PlayerProgression.DebugModeEnabled)
                    PlayerProgression.DebugModeEnabled = true;

                IsNoclipActive = true;
                if (_fpc != null)
                {
                    _noclipYaw = _fpc.transform.eulerAngles.y;
                    _fpc.enabled = false;
                }
                if (_mainCam != null)
                {
                    float pitch = _mainCam.transform.eulerAngles.x;
                    if (pitch > 180f) pitch -= 360f;
                    _noclipPitch = Mathf.Clamp(pitch, -85f, 85f);
                }
                if (_charController != null)
                {
                    _charController.detectCollisions = false;
                    _charController.enabled = false;
                }
                SetStatus("Noclip: WŁĄCZONY (WASD + Spacja/Ctrl, Shift = szybciej, N = wyłącz)");
            }
            else
            {
                IsNoclipActive = false;
                if (_fpc != null && _charController != null)
                {
                    // Bezpieczne wyjście z geometrii — wysuwamy gracza w górę jeśli koliduje ze ścianą/podłogą
                    EnsureSafeExitPosition(_fpc.transform, _charController);
                    _charController.enabled = true;
                    _charController.detectCollisions = true;
                }
                if (_fpc != null && !IsMenuOpen && !PauseOptionsOverlayUI.IsPauseOpen && !UpgradeManager.IsUpgradeScreenOpen)
                {
                    _fpc.enabled = true;
                }
                SetStatus("Noclip: WYŁĄCZONY (przywrócono kolizje i grawitację)");
            }

            RefreshBadgesAndButtons();
        }

        private static void EnsureSafeExitPosition(Transform playerTr, CharacterController cc)
        {
            float r = Mathf.Max(0.25f, cc.radius * 0.9f);
            float h = Mathf.Max(r * 2f + 0.1f, cc.height);
            Vector3 centerOffset = cc.center;

            for (int step = 0; step <= 10; step++)
            {
                Vector3 candidatePos = playerTr.position + Vector3.up * (step * 0.35f);
                Vector3 p1 = candidatePos + centerOffset + Vector3.up * (h * 0.5f - r);
                Vector3 p2 = candidatePos + centerOffset - Vector3.up * (h * 0.5f - r);
                if (!Physics.CheckCapsule(p1, p2, r, ~0, QueryTriggerInteraction.Ignore))
                {
                    playerTr.position = candidatePos;
                    return;
                }
            }
        }

        private void UpdateNoclipMovement()
        {
            if (_fpc == null)
                return;

            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _noclipYaw += delta.x * noclipLookSensitivity;
                _noclipPitch = Mathf.Clamp(_noclipPitch - delta.y * noclipLookSensitivity, -85f, 85f);

                _fpc.transform.rotation = Quaternion.Euler(0f, _noclipYaw, 0f);
                if (_fpc.CinemachineCameraTarget != null)
                    _fpc.CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_noclipPitch, 0f, 0f);
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            float fwd = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
            float right = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
            float up = (kb.spaceKey.isPressed ? 1f : 0f) - ((kb.leftCtrlKey.isPressed || kb.cKey.isPressed) ? 1f : 0f);

            Transform basis = _mainCam != null ? _mainCam.transform : _fpc.transform;
            Vector3 moveDir = basis.forward * fwd + basis.right * right + Vector3.up * up;
            if (moveDir.sqrMagnitude > 1f)
                moveDir.Normalize();

            float spd = noclipSpeed * (kb.leftShiftKey.isPressed ? noclipSprintMultiplier : 1f);
            _fpc.transform.position += moveDir * (spd * Time.unscaledDeltaTime);
        }

        // ==================== AKCJE RESPIENIA (PUBLICZNE DO TESTÓW I PRZYCISKÓW UI) ====================

        public bool DebugGiveWeapon(GunsmithWeaponId weaponId)
        {
            if (_hotbarController == null) _hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (_ammoPool == null) _ammoPool = FindAnyObjectByType<AmmoPool>();
            if (_hotbarController == null) return false;

            switch (weaponId)
            {
                case GunsmithWeaponId.Rifle:
                    _hotbarController.UnlockSlot((int)HotbarSlotType.PrimaryWeapon, equipImmediately: true);
                    if (_ammoPool != null) _ammoPool.AddAmmo(AmmoType.Rifle, 60);
                    SetStatus("Wyposażono: Karabin (+60 nab. karabinowych)");
                    return true;

                case GunsmithWeaponId.Pistol:
                    _hotbarController.UnlockSlot((int)HotbarSlotType.SecondaryWeapon, equipImmediately: true);
                    if (_ammoPool != null) _ammoPool.AddAmmo(AmmoType.Pistol, 30);
                    SetStatus("Wyposażono: Pistolet (+30 nab. pistoletowych)");
                    return true;

                case GunsmithWeaponId.NovaShotgun:
                    _hotbarController.EquipShotgunWeapon(GunsmithWeaponId.NovaShotgun, switchImmediately: true);
                    if (_ammoPool != null) _ammoPool.AddAmmo(AmmoType.Shotgun, 24);
                    SetStatus("Wyposażono: Strzelba Nova (+24 nab. strzelbowych)");
                    return true;

                case GunsmithWeaponId.SawedOff:
                    _hotbarController.EquipShotgunWeapon(GunsmithWeaponId.SawedOff, switchImmediately: true);
                    if (_ammoPool != null) _ammoPool.AddAmmo(AmmoType.Shotgun, 24);
                    SetStatus("Wyposażono: Obrzyn (+24 nab. strzelbowych)");
                    return true;

                case GunsmithWeaponId.Revolver:
                    _hotbarController.EquipShotgunWeapon(GunsmithWeaponId.Revolver, switchImmediately: true);
                    if (_ammoPool != null) _ammoPool.AddAmmo(AmmoType.Pistol, 18);
                    SetStatus("Wyposażono: Rewolwer 6-strzałowy (+18 nab. pistoletowych)");
                    return true;

                default:
                    _hotbarController.SelectSlot((int)HotbarSlotType.MeleeWeapon);
                    SetStatus("Wyposażono: Broń biała");
                    return true;
            }
        }

        public bool DebugGiveAmmo(AmmoType ammoType, int amount)
        {
            if (_ammoPool == null) _ammoPool = FindAnyObjectByType<AmmoPool>();
            if (_ammoPool == null || amount <= 0) return false;
            _ammoPool.AddAmmo(ammoType, amount);
            SetStatus($"Dodano amunicję: +{amount} ({ammoType})");
            return true;
        }

        public bool DebugGiveMaterial(bool isWood, int amount = 10)
        {
            if (_resourceInventory == null) _resourceInventory = FindAnyObjectByType<ResourceInventory>();
            ItemData item = isWood ? woodItemData : scrapItemData;
            if (_resourceInventory == null || item == null) return false;
            bool ok = _resourceInventory.TryAddItem(item, amount);
            SetStatus(ok ? $"Dodano materiał: +{amount} {item.displayName}" : $"Brak miejsca w ekwipunku na {item.displayName}!");
            return ok;
        }

        public bool DebugGiveTrap(bool isElectric, int amount = 3)
        {
            if (_resourceInventory == null) _resourceInventory = FindAnyObjectByType<ResourceInventory>();
            ItemData item = isElectric ? electricTrapItemData : floorTrapItemData;
            if (_resourceInventory == null || item == null) return false;
            bool ok = _resourceInventory.TryAddItem(item, amount);
            SetStatus(ok ? $"Dodano pułapki: +{amount} {item.displayName} (klawisz F aby postawić)" : $"Brak miejsca w ekwipunku na {item.displayName}!");
            return ok;
        }

        public bool DebugSpawnFloorTrapAhead()
        {
            if (floorTrapPrefab == null || _fpc == null) return false;
            Vector3 origin = _fpc.transform.position + _fpc.transform.forward * 2.6f + Vector3.up * 1.2f;
            Vector3 spawnPos = _fpc.transform.position + _fpc.transform.forward * 2.6f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                spawnPos = hit.point + Vector3.up * 0.02f;

            GameObject trapObj = Instantiate(floorTrapPrefab, spawnPos, Quaternion.Euler(0f, _fpc.transform.eulerAngles.y, 0f));
            WoodenFloorTrap ft = trapObj.GetComponent<WoodenFloorTrap>();
            if (ft != null && _trapUpgradeStats != null)
            {
                ft.ApplyUpgrades(
                    _trapUpgradeStats.bonusMaxHits + PlayerProgression.GetTrapDurabilityBonus(),
                    _trapUpgradeStats.bonusDamagePerTick + PlayerProgression.GetTrapDamageBonus(),
                    _trapUpgradeStats.floorTrapPoisonDamage,
                    _trapUpgradeStats.floorTrapPoisonDuration);
            }
            SetStatus("Postawiono pułapkę podłogową przed graczem");
            return true;
        }

        public bool DebugSpawnSupplyCrateAhead()
        {
            if (supplyCratePrefab == null || _fpc == null) return false;
            Vector3 origin = _fpc.transform.position + _fpc.transform.forward * 3.0f + Vector3.up * 1.5f;
            Vector3 spawnPos = _fpc.transform.position + _fpc.transform.forward * 3.0f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                spawnPos = hit.point;

            Instantiate(supplyCratePrefab, spawnPos, Quaternion.Euler(0f, _fpc.transform.eulerAngles.y + 180f, 0f));
            SetStatus("Zrespiono Skrzynię z bronią przed graczem [E]");
            return true;
        }

        public void DebugToggleGodMode()
        {
            bool next = !PlayerProgression.CheatGodMode;
            if (next && !PlayerProgression.DebugModeEnabled)
                PlayerProgression.DebugModeEnabled = true;

            if (_playerStats != null)
                _playerStats.SetGodmode(next);
            else
                PlayerProgression.CheatGodMode = next;

            SetStatus(next ? "God Mode: WŁĄCZONY" : "God Mode: WYŁĄCZONY");
            RefreshBadgesAndButtons();
        }

        private void SetStatus(string msg)
        {
            if (_statusText != null)
                _statusText.text = msg;
        }

        private void RefreshBadgesAndButtons()
        {
            bool debugOn = PlayerProgression.DebugModeEnabled;
            bool godOn = PlayerProgression.CheatGodMode;
            bool noclipOn = IsNoclipActive;
            bool dead = _playerStats != null && _playerStats.IsDead;

            if (_hudBadgeRoot != null)
            {
                bool showBadge = !dead && (debugOn || godOn || noclipOn);
                _hudBadgeRoot.SetActive(showBadge);
                if (showBadge && _hudBadgeText != null)
                {
                    string txt = "DEBUG MODE [F1]";
                    if (godOn) txt += "  |  <color=#4ADE80>GOD</color>";
                    if (noclipOn) txt += "  |  <color=#38BDF8>NOCLIP</color>";
                    _hudBadgeText.text = txt;
                }
            }

            if (_godModeBtn != null)
            {
                Image img = _godModeBtn.GetComponent<Image>();
                if (img != null) img.color = godOn ? new Color(0.16f, 0.56f, 0.30f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_godModeLabel != null)
                    _godModeLabel.text = $"God Mode [B]: {(godOn ? "WŁĄCZONY" : "WYŁĄCZONY")}";
            }

            if (_noclipBtn != null)
            {
                Image img = _noclipBtn.GetComponent<Image>();
                if (img != null) img.color = noclipOn ? new Color(0.16f, 0.46f, 0.72f, 0.96f) : new Color(0.22f, 0.25f, 0.32f, 0.96f);
                if (_noclipLabel != null)
                    _noclipLabel.text = $"Noclip [N]: {(noclipOn ? "WŁĄCZONY" : "WYŁĄCZONY")}";
            }
        }

        // ==================== BUDOWA LEKKIEGO UI ====================

        private void BuildDebugUI()
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            // 1. Subtelny znacznik DEBUG MODE w górnym środku HUD-a (widoczny TYLKO gdy aktywny)
            _hudBadgeRoot = new GameObject("DebugModeHudBadge", typeof(RectTransform), typeof(Image));
            _hudBadgeRoot.transform.SetParent(transform, false);
            RectTransform badgeRt = _hudBadgeRoot.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.5f, 1f);
            badgeRt.anchorMax = new Vector2(0.5f, 1f);
            badgeRt.pivot = new Vector2(0.5f, 1f);
            badgeRt.anchoredPosition = new Vector2(0f, -10f);
            badgeRt.sizeDelta = new Vector2(380f, 28f);
            Image badgeImg = _hudBadgeRoot.GetComponent<Image>();
            badgeImg.color = new Color(0.06f, 0.08f, 0.12f, 0.78f);
            badgeImg.raycastTarget = false;
            _hudBadgeText = CreateLabel(_hudBadgeRoot.transform, "BadgeText", "DEBUG MODE [F1]", 14f, FontStyles.Bold, new Color(1f, 0.82f, 0.32f, 1f), Vector2.zero, new Vector2(370f, 26f), font);
            _hudBadgeRoot.SetActive(false);

            // 2. Panel Trybu debugowania (otwierany na F1)
            _menuRoot = new GameObject("DebugModeMenuOverlay", typeof(RectTransform), typeof(Image));
            _menuRoot.transform.SetParent(transform, false);
            RectTransform rootRt = _menuRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _menuRoot.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.72f);

            GameObject card = new GameObject("DebugCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_menuRoot.transform, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(780f, 560f);
            card.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.15f, 0.97f);
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = new Color(0.95f, 0.72f, 0.22f, 0.55f);
            ol.effectDistance = new Vector2(2f, -2f);

            CreateLabel(card.transform, "Header", "TRYB DEBUGOWANIA  <size=70%><color=#94A3B8>(F1: otwórz/zamknij  |  B: God Mode  |  N: Noclip)</color></size>",
                22f, FontStyles.Bold, new Color(1f, 0.85f, 0.34f, 1f), new Vector2(0f, 246f), new Vector2(740f, 34f), font);

            // Wiersz 1: God Mode, Noclip, Ulecz, +5 PKT UM.
            _godModeBtn = CreateBtn(card.transform, "GodModeBtn", "God Mode [B]: WYŁĄCZONY", new Vector2(-190f, 194f), new Vector2(356f, 40f), new Color(0.22f, 0.25f, 0.32f, 1f), font, out _godModeLabel);
            _godModeBtn.onClick.AddListener(DebugToggleGodMode);

            _noclipBtn = CreateBtn(card.transform, "NoclipBtn", "Noclip [N]: WYŁĄCZONY", new Vector2(190f, 194f), new Vector2(356f, 40f), new Color(0.22f, 0.25f, 0.32f, 1f), font, out _noclipLabel);
            _noclipBtn.onClick.AddListener(() => SetNoclip(!IsNoclipActive));

            // Sekcja: BROŃ
            CreateLabel(card.transform, "SecWeapons", "— RESPIENIE BRONI (WYPOSAŻ + AMUNICJA) —", 15f, FontStyles.Bold, new Color(0.55f, 0.82f, 1f, 1f), new Vector2(0f, 146f), new Vector2(740f, 22f), font);
            CreateBtn(card.transform, "WepRifle", "Karabin", new Vector2(-296f, 110f), new Vector2(140f, 36f), new Color(0.18f, 0.30f, 0.44f, 1f), font, out _).onClick.AddListener(() => DebugGiveWeapon(GunsmithWeaponId.Rifle));
            CreateBtn(card.transform, "WepPistol", "Pistolet", new Vector2(-148f, 110f), new Vector2(140f, 36f), new Color(0.18f, 0.30f, 0.44f, 1f), font, out _).onClick.AddListener(() => DebugGiveWeapon(GunsmithWeaponId.Pistol));
            CreateBtn(card.transform, "WepNova", "Strzelba Nova", new Vector2(0f, 110f), new Vector2(140f, 36f), new Color(0.22f, 0.36f, 0.48f, 1f), font, out _).onClick.AddListener(() => DebugGiveWeapon(GunsmithWeaponId.NovaShotgun));
            CreateBtn(card.transform, "WepSawed", "Obrzyn", new Vector2(148f, 110f), new Vector2(140f, 36f), new Color(0.22f, 0.36f, 0.48f, 1f), font, out _).onClick.AddListener(() => DebugGiveWeapon(GunsmithWeaponId.SawedOff));
            CreateBtn(card.transform, "WepCrate", "Skrzynia [E]", new Vector2(296f, 110f), new Vector2(140f, 36f), new Color(0.52f, 0.38f, 0.14f, 1f), font, out _).onClick.AddListener(() => DebugSpawnSupplyCrateAhead());

            // Sekcja: AMUNICJA I APTECZKI
            CreateLabel(card.transform, "SecAmmo", "— AMUNICJA I LECZENIE —", 15f, FontStyles.Bold, new Color(0.55f, 0.82f, 1f, 1f), new Vector2(0f, 64f), new Vector2(740f, 22f), font);
            CreateBtn(card.transform, "AmmoRifle", "+60 Karabin", new Vector2(-278f, 28f), new Vector2(174f, 36f), new Color(0.24f, 0.32f, 0.22f, 1f), font, out _).onClick.AddListener(() => DebugGiveAmmo(AmmoType.Rifle, 60));
            CreateBtn(card.transform, "AmmoPistol", "+30 Pistolet", new Vector2(-93f, 28f), new Vector2(174f, 36f), new Color(0.24f, 0.32f, 0.22f, 1f), font, out _).onClick.AddListener(() => DebugGiveAmmo(AmmoType.Pistol, 30));
            CreateBtn(card.transform, "AmmoShotgun", "+24 Strzelba", new Vector2(93f, 28f), new Vector2(174f, 36f), new Color(0.24f, 0.32f, 0.22f, 1f), font, out _).onClick.AddListener(() => DebugGiveAmmo(AmmoType.Shotgun, 24));
            CreateBtn(card.transform, "GiveMedkit", "+2 Apteczki / 100% HP", new Vector2(278f, 28f), new Vector2(174f, 36f), new Color(0.16f, 0.44f, 0.28f, 1f), font, out _).onClick.AddListener(() =>
            {
                if (_medkitController == null) _medkitController = FindAnyObjectByType<PlayerMedkitController>();
                if (_medkitController != null) _medkitController.AddMedkits(2);
                if (_playerStats != null) _playerStats.Heal(_playerStats.maxHealth);
                SetStatus("Dodano +2 Apteczki i uleczono do 100% HP");
            });

            // Sekcja: PUŁAPKI
            CreateLabel(card.transform, "SecTraps", "— PUŁAPKI —", 15f, FontStyles.Bold, new Color(0.55f, 0.82f, 1f, 1f), new Vector2(0f, -18f), new Vector2(740f, 22f), font);
            CreateBtn(card.transform, "TrapFloorInv", "+3 Pułapka podłogowa", new Vector2(-246f, -54f), new Vector2(236f, 36f), new Color(0.38f, 0.26f, 0.16f, 1f), font, out _).onClick.AddListener(() => DebugGiveTrap(false, 3));
            CreateBtn(card.transform, "TrapElecInv", "+3 Pułapka prądowa", new Vector2(0f, -54f), new Vector2(236f, 36f), new Color(0.18f, 0.32f, 0.48f, 1f), font, out _).onClick.AddListener(() => DebugGiveTrap(true, 3));
            CreateBtn(card.transform, "TrapFloorSpawn", "Postaw podłogową przed sobą", new Vector2(246f, -54f), new Vector2(236f, 36f), new Color(0.46f, 0.32f, 0.16f, 1f), font, out _).onClick.AddListener(() => DebugSpawnFloorTrapAhead());

            // Sekcja: MATERIAŁY I PROGRESJA
            CreateLabel(card.transform, "SecMats", "— MATERIAŁY I PROGRESJA —", 15f, FontStyles.Bold, new Color(0.55f, 0.82f, 1f, 1f), new Vector2(0f, -100f), new Vector2(740f, 22f), font);
            CreateBtn(card.transform, "MatWood", "+10 Desek", new Vector2(-278f, -136f), new Vector2(174f, 36f), new Color(0.36f, 0.26f, 0.18f, 1f), font, out _).onClick.AddListener(() => DebugGiveMaterial(true, 10));
            CreateBtn(card.transform, "MatScrap", "+10 Złomu", new Vector2(-93f, -136f), new Vector2(174f, 36f), new Color(0.28f, 0.30f, 0.36f, 1f), font, out _).onClick.AddListener(() => DebugGiveMaterial(false, 10));
            CreateBtn(card.transform, "AddSkillPts", "+5 PKT UM.", new Vector2(93f, -136f), new Vector2(174f, 36f), new Color(0.46f, 0.24f, 0.56f, 1f), font, out _).onClick.AddListener(() =>
            {
                PlayerProgression.AddSkillPoints(5);
                if (_playerStats != null) _playerStats.UpdateUI();
                SetStatus($"Dodano +5 PKT UM. (łącznie: {PlayerProgression.SkillPoints})");
            });
            CreateBtn(card.transform, "ForceLevelUp", "+1 Poziom (Karty)", new Vector2(278f, -136f), new Vector2(174f, 36f), new Color(0.54f, 0.36f, 0.14f, 1f), font, out _).onClick.AddListener(() =>
            {
                SetMenuOpen(false);
                if (_playerStats != null) _playerStats.AddXP(_playerStats.xpToNextLevel);
            });

            // Status ostatniej akcji + przyciski dolne
            _statusText = CreateLabel(card.transform, "StatusText", "Gotowy — wybierz akcję debugowania.", 15f, FontStyles.Italic, new Color(0.82f, 0.90f, 0.98f, 1f), new Vector2(0f, -190f), new Vector2(740f, 28f), font);

            CreateBtn(card.transform, "DisableDebugBtn", "WYŁĄCZ TRYB DEBUG", new Vector2(-140f, -240f), new Vector2(240f, 42f), new Color(0.48f, 0.18f, 0.18f, 1f), font, out _).onClick.AddListener(() =>
            {
                SetNoclip(false);
                SetMenuOpen(false);
                PlayerProgression.DebugModeEnabled = false;
                if (_playerStats != null) _playerStats.SetGodmode(false);
            });

            CreateBtn(card.transform, "CloseBtn", "ZAMKNIJ [F1]", new Vector2(140f, -240f), new Vector2(240f, 42f), new Color(0.18f, 0.44f, 0.28f, 1f), font, out _).onClick.AddListener(() => SetMenuOpen(false));

            _menuRoot.SetActive(false);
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
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }

        private static Button CreateBtn(Transform parent, string name, string text, Vector2 pos, Vector2 sizeDelta, Color bg, TMP_FontAsset font, out TMP_Text label)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bg;
            Button btn = go.GetComponent<Button>();
            label = CreateLabel(go.transform, "Label", text, 15f, FontStyles.Bold, Color.white, Vector2.zero, sizeDelta, font);
            return btn;
        }
    }
}
