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

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private PlayerStats playerStats;

        private readonly bool[] _unlockedSlots = new bool[HotbarSize];
        private GameObject _currentViewModel;
        private int _activeSlotIndex = 1;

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

            // Gwarantujemy, że slot startowy (domyślnie pistolet na slocie 2) jest odblokowany
            if (startingSlotIndex >= 0 && startingSlotIndex < HotbarSize && slots[startingSlotIndex] != null)
            {
                _unlockedSlots[startingSlotIndex] = true;
            }
        }

        private void Start()
        {
            int initialSlot = IsSlotUnlocked(startingSlotIndex) ? startingSlotIndex : FindFirstUnlockedSlot();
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

            // Klawisz TAB: otwieranie / zamykanie ekwipunku (surowce + podzakładka Crafting)
            if (kb.tabKey.wasPressedThisFrame)
            {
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
            IsInventoryMenuOpen = open;

            if (playerStats != null)
            {
                playerStats.SetPlayerControlState(!open);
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

            if (data != null && data.viewModelPrefab != null && weaponHolder != null)
            {
                _currentViewModel = Instantiate(data.viewModelPrefab, weaponHolder);
                _currentViewModel.transform.localPosition = Vector3.zero;
                _currentViewModel.transform.localRotation = Quaternion.identity;

                // Stosujemy zamontowane u Rusznikarza dodatki 3D na widoku FPP
                WeaponAttachmentVisuals attVis = _currentViewModel.GetComponent<WeaponAttachmentVisuals>();
                if (attVis == null) attVis = _currentViewModel.AddComponent<WeaponAttachmentVisuals>();
                attVis.weaponId = data.slotType == HotbarSlotType.PrimaryWeapon
                    ? GunsmithWeaponId.Rifle
                    : (data.slotType == HotbarSlotType.SecondaryWeapon ? GunsmithWeaponId.Pistol : GunsmithWeaponId.Bat);
                attVis.ApplyFromProgression();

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
