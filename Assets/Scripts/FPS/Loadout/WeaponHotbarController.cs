using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FPS.Systems
{
    /// <summary>
    /// Zarządza paskiem szybkiego dostępu 1–5 (wyłącznie bronie i wyposażenie),
    /// odblokowywaniem slotów (na start tylko pistolet na slocie 2)
    /// oraz otwieraniem/zamykaniem okna ekwipunku/craftingu klawiszem TAB.
    /// </summary>
    public class WeaponHotbarController : MonoBehaviour
    {
        public const int HotbarSize = 5;

        [Header("Sloty 1–5 (wyłącznie bronie / wyposażenie)")]
        [SerializeField] private WeaponSlotData[] slots = new WeaponSlotData[HotbarSize];

        [Header("Domyślny slot startowy (2 = Pałka na klawiszu 3)")]
        [Range(0, HotbarSize - 1)]
        [SerializeField] private int startingSlotIndex = 2;

        [Header("Punkt podpięcia modelu broni w kamerze")]
        [SerializeField] private Transform weaponHolder;
        [Tooltip("Opcjonalny prefab dłoni / przedramienia FPP podpinany automatycznie do aktywnej broni i pałki.")]
        [SerializeField] private GameObject fppArmPrefab;
        [Tooltip("Model FPP Katany (Weapon_Katana.fbx) używany gdy gracz wybierze Katanę jako broń początkową.")]
        public GameObject katanaViewModelPrefab;
        [Tooltip("Definicja slotu dla Strzelby bojowej (styl Nova z CS2).")]
        public WeaponSlotData novaShotgunSlotData;
        [Tooltip("Definicja slotu dla Obrzyna (Sawed-Off).")]
        public WeaponSlotData sawedOffSlotData;
        [Tooltip("Definicja slotu dla 6-strzałowego Rewolweru.")]
        public WeaponSlotData revolverSlotData;

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private PlayerStats playerStats;

        private readonly bool[] _unlockedSlots = new bool[HotbarSize];
        private GameObject _currentViewModel;
        private int _activeSlotIndex = 1;
        private GunsmithWeaponId _equippedMeleeWeaponId = GunsmithWeaponId.Bat;

        public int ActiveSlotIndex => _activeSlotIndex;
        public WeaponSlotData ActiveWeapon => GetSlot(_activeSlotIndex);
        public GameObject CurrentViewModel => _currentViewModel;
        public Transform CurrentMuzzlePoint { get; private set; }
        public Transform WeaponHolder => weaponHolder;
        public GameObject FppArmPrefab => fppArmPrefab;
        public bool IsInventoryMenuOpen { get; private set; }
        public bool IsRifleUnlocked => IsSlotUnlocked((int)HotbarSlotType.PrimaryWeapon);
        public bool IsPistolUnlocked => IsSlotUnlocked((int)HotbarSlotType.SecondaryWeapon);
        public bool HasAnyFirearmUnlocked => IsRifleUnlocked || IsPistolUnlocked;
        public bool IsKatanaSelected => _equippedMeleeWeaponId == GunsmithWeaponId.Katana;

        public event Action<int, WeaponSlotData> OnActiveSlotChanged;
        public event Action<int> OnSlotUnlocked;
        public event Action<bool> OnInventoryMenuToggled;

        private void Awake()
        {
            if (slots == null || slots.Length != HotbarSize)
            {
                Array.Resize(ref slots, HotbarSize);
            }

            if (playerStats == null)
                playerStats = FindAnyObjectByType<PlayerStats>();

            for (int i = 0; i < HotbarSize; i++)
            {
                _unlockedSlots[i] = slots[i] != null && slots[i].unlockedByDefault;
            }

            // Gwarantujemy, że slot broni białej (slot 3) jest zawsze dostępny,
            // oraz stosujemy wybór broni początkowej z Rusznikarza (Pałka / Katana / Pistolet / Karabin)
            if (startingSlotIndex >= 0 && startingSlotIndex < HotbarSize && slots[startingSlotIndex] != null)
            {
                _unlockedSlots[startingSlotIndex] = true;
            }

            // W trybie Duża Arena / Roguelike Arena gracz ZAWSZE zaczyna wyłącznie z bazową Pałką!
            GunsmithWeaponId startWep = RoguelikeArenaManager.IsRoguelikeMode
                ? GunsmithWeaponId.Bat
                : GunsmithProgression.StartingWeapon;
            _equippedMeleeWeaponId = (!RoguelikeArenaManager.IsRoguelikeMode && startWep == GunsmithWeaponId.Katana)
                ? GunsmithWeaponId.Katana
                : GunsmithWeaponId.Bat;
            if (startWep == GunsmithWeaponId.Pistol)
            {
                int pistolIdx = (int)HotbarSlotType.SecondaryWeapon;
                if (slots[pistolIdx] != null) _unlockedSlots[pistolIdx] = true;
            }
            else if (startWep == GunsmithWeaponId.Rifle)
            {
                int rifleIdx = (int)HotbarSlotType.PrimaryWeapon;
                if (slots[rifleIdx] != null) _unlockedSlots[rifleIdx] = true;
            }
            else if (startWep == GunsmithWeaponId.NovaShotgun && novaShotgunSlotData != null)
            {
                int priIdx = (int)HotbarSlotType.PrimaryWeapon;
                slots[priIdx] = novaShotgunSlotData;
                _unlockedSlots[priIdx] = true;
            }
            else if (startWep == GunsmithWeaponId.SawedOff && sawedOffSlotData != null)
            {
                int secIdx = (int)HotbarSlotType.SecondaryWeapon;
                slots[secIdx] = sawedOffSlotData;
                _unlockedSlots[secIdx] = true;
            }
            else if (startWep == GunsmithWeaponId.Revolver && revolverSlotData != null)
            {
                int secIdx = (int)HotbarSlotType.SecondaryWeapon;
                slots[secIdx] = revolverSlotData;
                _unlockedSlots[secIdx] = true;
            }
        }

        private void Start()
        {
            GunsmithWeaponId startWep = RoguelikeArenaManager.IsRoguelikeMode
                ? GunsmithWeaponId.Bat
                : GunsmithProgression.StartingWeapon;
            int initialSlot = startingSlotIndex;
            AmmoPool ammoPool = FindAnyObjectByType<AmmoPool>();

            if (startWep == GunsmithWeaponId.Pistol && IsSlotUnlocked((int)HotbarSlotType.SecondaryWeapon))
            {
                initialSlot = (int)HotbarSlotType.SecondaryWeapon;
                if (ammoPool != null && ammoPool.GetAmmo(AmmoType.Pistol) < 21)
                    ammoPool.AddAmmo(AmmoType.Pistol, 21 - ammoPool.GetAmmo(AmmoType.Pistol));
            }
            else if (startWep == GunsmithWeaponId.Rifle && IsSlotUnlocked((int)HotbarSlotType.PrimaryWeapon))
            {
                initialSlot = (int)HotbarSlotType.PrimaryWeapon;
                if (ammoPool != null && ammoPool.GetAmmo(AmmoType.Rifle) < 60)
                    ammoPool.AddAmmo(AmmoType.Rifle, 60 - ammoPool.GetAmmo(AmmoType.Rifle));
            }
            else if (startWep == GunsmithWeaponId.NovaShotgun && IsSlotUnlocked((int)HotbarSlotType.PrimaryWeapon))
            {
                initialSlot = (int)HotbarSlotType.PrimaryWeapon;
                if (ammoPool != null && ammoPool.GetAmmo(AmmoType.Shotgun) < 24)
                    ammoPool.AddAmmo(AmmoType.Shotgun, 24 - ammoPool.GetAmmo(AmmoType.Shotgun));
            }
            else if (startWep == GunsmithWeaponId.SawedOff && IsSlotUnlocked((int)HotbarSlotType.SecondaryWeapon))
            {
                initialSlot = (int)HotbarSlotType.SecondaryWeapon;
                if (ammoPool != null && ammoPool.GetAmmo(AmmoType.Shotgun) < 16)
                    ammoPool.AddAmmo(AmmoType.Shotgun, 16 - ammoPool.GetAmmo(AmmoType.Shotgun));
            }
            else if (startWep == GunsmithWeaponId.Revolver && IsSlotUnlocked((int)HotbarSlotType.SecondaryWeapon))
            {
                initialSlot = (int)HotbarSlotType.SecondaryWeapon;
                if (ammoPool != null && ammoPool.GetAmmo(AmmoType.Pistol) < 18)
                    ammoPool.AddAmmo(AmmoType.Pistol, 18 - ammoPool.GetAmmo(AmmoType.Pistol));
            }
            else if (!IsSlotUnlocked(initialSlot))
            {
                initialSlot = FindFirstUnlockedSlot();
            }

            if (initialSlot >= 0)
            {
                SelectSlot(initialSlot);
            }

            SetInventoryMenuOpen(false);
        }

        private void Update()
        {
            if (playerStats != null && playerStats.IsDead)
                return;

            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            // Klawisz TAB: otwieranie / zamykanie ekwipunku (zablokowane podczas ekranu wyboru ulepszenia)
            if (kb.tabKey.wasPressedThisFrame)
            {
                if (!IsInventoryMenuOpen && UpgradeManager.IsUpgradeScreenOpen)
                    return;
                ToggleInventoryMenu();
                return;
            }

            if (IsInventoryMenuOpen)
                return;

            if (kb.digit1Key.wasPressedThisFrame) SelectSlot(0);
            else if (kb.digit2Key.wasPressedThisFrame) SelectSlot(1);
            else if (kb.digit3Key.wasPressedThisFrame) SelectSlot(2);
            else if (kb.digit4Key.wasPressedThisFrame) SelectSlot(3);
            // Slot 5 (digit5Key) jest obsługiwany dedykowanie przez PlayerMedkitController (Apteczka)
        }

        public WeaponSlotData GetSlot(int index)
        {
            if (index < 0 || index >= HotbarSize)
                return null;

            return slots[index];
        }

        public bool EquipShotgunWeapon(GunsmithWeaponId shotgunId, bool switchImmediately = true)
        {
            if (shotgunId == GunsmithWeaponId.NovaShotgun && novaShotgunSlotData != null)
            {
                int idx = (int)HotbarSlotType.PrimaryWeapon;
                slots[idx] = novaShotgunSlotData;
                _unlockedSlots[idx] = true;
                OnSlotUnlocked?.Invoke(idx);
                if (switchImmediately) SelectSlot(idx);
                return true;
            }
            if (shotgunId == GunsmithWeaponId.SawedOff && sawedOffSlotData != null)
            {
                int idx = (int)HotbarSlotType.SecondaryWeapon;
                slots[idx] = sawedOffSlotData;
                _unlockedSlots[idx] = true;
                OnSlotUnlocked?.Invoke(idx);
                if (switchImmediately) SelectSlot(idx);
                return true;
            }
            if (shotgunId == GunsmithWeaponId.Revolver && revolverSlotData != null)
            {
                int idx = (int)HotbarSlotType.SecondaryWeapon;
                slots[idx] = revolverSlotData;
                _unlockedSlots[idx] = true;
                OnSlotUnlocked?.Invoke(idx);
                if (switchImmediately) SelectSlot(idx);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Zamienia broń białą w slocie [3] (np. Pałka -> Katana lub Katana -> Pałka) i natychmiast odświeża model FPP/TPS oraz HUD.
        /// </summary>
        public bool EquipMeleeWeapon(GunsmithWeaponId meleeId, bool switchImmediately = true)
        {
            int idx = (int)HotbarSlotType.MeleeWeapon;
            if (idx < 0 || idx >= HotbarSize || slots[idx] == null)
                return false;

            _equippedMeleeWeaponId = (meleeId == GunsmithWeaponId.Katana)
                ? GunsmithWeaponId.Katana
                : GunsmithWeaponId.Bat;
            _unlockedSlots[idx] = true;
            OnSlotUnlocked?.Invoke(idx);

            if (switchImmediately || _activeSlotIndex == idx)
                SelectSlot(idx);

            return true;
        }

        public bool IsSlotUnlocked(int index)
        {
            if (index < 0 || index >= HotbarSize)
                return false;

            return _unlockedSlots[index];
        }

        public void UnlockSlot(int index, bool equipImmediately = false)
        {
            if (index < 0 || index >= HotbarSize || slots[index] == null)
                return;

            if (!_unlockedSlots[index])
            {
                _unlockedSlots[index] = true;
                OnSlotUnlocked?.Invoke(index);
            }

            if (equipImmediately)
            {
                SelectSlot(index);
            }
        }

        public bool SelectSlot(int index)
        {
            if (index < 0 || index >= HotbarSize)
                return false;

            // Zablokowanego slotu (np. niezdobytego karabinu na slocie 1) nie można wybrać
            if (!_unlockedSlots[index])
                return false;

            _activeSlotIndex = index;
            WeaponSlotData data = slots[index];

            SpawnViewModel(data);
            OnActiveSlotChanged?.Invoke(_activeSlotIndex, data);
            return true;
        }

        public void ToggleInventoryMenu()
        {
            SetInventoryMenuOpen(!IsInventoryMenuOpen);
        }

        public void SetInventoryMenuOpen(bool open)
        {
            // Blokada otwierania ekwipunku podczas aktywnego okna wyboru ulepszeń (Level Up)
            if (open && UpgradeManager.IsUpgradeScreenOpen)
                return;

            IsInventoryMenuOpen = open;

            if (playerStats != null)
            {
                // Przy otwartym ekwipunku nie wyłączamy grawitacji (FirstPersonController) ani trwającego przeładowania (WeaponController)
                playerStats.SetPlayerControlState(!open, allowGravityAndReloadInMenu: open);
            }
            else
            {
                Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = open;
            }

            OnInventoryMenuToggled?.Invoke(IsInventoryMenuOpen);
        }

        private int FindFirstUnlockedSlot()
        {
            for (int i = 0; i < HotbarSize; i++)
            {
                if (_unlockedSlots[i])
                    return i;
            }
            return -1;
        }

        private void SpawnViewModel(WeaponSlotData data)
        {
            if (_currentViewModel != null)
            {
                Destroy(_currentViewModel);
                _currentViewModel = null;
            }
            CurrentMuzzlePoint = null;

            GameObject prefabToSpawn = data != null ? data.viewModelPrefab : null;
            bool spawnKatana = data != null && data.slotType == HotbarSlotType.MeleeWeapon && IsKatanaSelected && katanaViewModelPrefab != null;
            if (spawnKatana)
                prefabToSpawn = katanaViewModelPrefab;

            if (data != null && prefabToSpawn != null && weaponHolder != null)
            {
                _currentViewModel = Instantiate(prefabToSpawn, weaponHolder);
                _currentViewModel.transform.localPosition = Vector3.zero;
                _currentViewModel.transform.localRotation = Quaternion.identity;

                // Stosujemy dodatki 3D na widoku FPP (w Roguelike: z wylosowanej instancji broni, w klasycznym: z Rusznikarza)
                WeaponAttachmentVisuals attVis = _currentViewModel.GetComponent<WeaponAttachmentVisuals>();
                if (attVis == null) attVis = _currentViewModel.AddComponent<WeaponAttachmentVisuals>();
                if (data.ammoType == AmmoType.Shotgun)
                {
                    attVis.weaponId = data.displayName.IndexOf("Obrzyn", StringComparison.OrdinalIgnoreCase) >= 0
                        ? GunsmithWeaponId.SawedOff
                        : GunsmithWeaponId.NovaShotgun;
                }
                else if (data.ammoType == AmmoType.Pistol
                    && !string.IsNullOrEmpty(data.displayName)
                    && data.displayName.IndexOf("Rewolwer", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    attVis.weaponId = GunsmithWeaponId.Revolver;
                }
                else
                {
                    attVis.weaponId = data.slotType == HotbarSlotType.PrimaryWeapon
                        ? GunsmithWeaponId.Rifle
                        : (data.slotType == HotbarSlotType.SecondaryWeapon
                            ? GunsmithWeaponId.Pistol
                            : (spawnKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat));
                }

                if (RoguelikeArenaManager.IsRoguelikeMode)
                {
                    RoguelikeWeaponInstance rInst = RoguelikeArenaManager.Instance.GetEquippedInstance(_activeSlotIndex);
                    attVis.ApplyActiveAttachmentIds(rInst != null ? rInst.rolledAttachmentIds : null);
                }
                else
                {
                    attVis.ApplyFromProgression();
                }

                // Podpinamy widoczną dłoń i przedramię FPP zsynchronizowane z ruchem broni/pałki
                if (fppArmPrefab != null)
                {
                    GameObject arm = Instantiate(fppArmPrefab, _currentViewModel.transform);
                    arm.name = "Player_FPP_Arm_Instance";
                    if (data.slotType == HotbarSlotType.MeleeWeapon)
                    {
                        arm.transform.localPosition = new Vector3(0.01f, 0.02f, -0.01f);
                        arm.transform.localRotation = Quaternion.Euler(14f, 0f, -6f);
                    }
                    else
                    {
                        arm.transform.localPosition = Vector3.zero;
                        arm.transform.localRotation = Quaternion.identity;
                    }
                    arm.transform.localScale = Vector3.one;

                    foreach (Collider col in arm.GetComponentsInChildren<Collider>(true))
                        Destroy(col);

                    // Nakładamy wybrane rękawiczki z Customizacji na prawą dłoń FPP
                    PlayerCustomizationVisuals.ApplyGlovesToFppArm(arm);

                    // Dla Karabinu podpinamy drugą (lewą) dłoń i przedramię na chwycie przednim / łożu (chwyt dwuręczny FPP)
                    if (data.slotType == HotbarSlotType.PrimaryWeapon)
                    {
                        GameObject leftArm = Instantiate(fppArmPrefab, _currentViewModel.transform);
                        leftArm.name = "Player_FPP_LeftArm_Instance";
                        leftArm.transform.localPosition = new Vector3(-0.075f, -0.028f, 0.245f);
                        leftArm.transform.localRotation = Quaternion.Euler(8f, 34f, 14f);
                        leftArm.transform.localScale = new Vector3(-1f, 1f, 1f);

                        foreach (Collider col in leftArm.GetComponentsInChildren<Collider>(true))
                            Destroy(col);

                        PlayerCustomizationVisuals.ApplyGlovesToFppArm(leftArm);
                    }
                }

                foreach (Transform t in _currentViewModel.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "MuzzlePoint")
                    {
                        CurrentMuzzlePoint = t;
                        break;
                    }
                }

                // Wyłączamy rzucanie cieni przez broń i dłoń FPP — jedyny cień na podłodze rzuca model TPP (Player_Survivor)
                foreach (Renderer r in _currentViewModel.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }
    }
}
