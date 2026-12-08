using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Definicja wyposażenia przypisanego wyłącznie do paska szybkiego dostępu 1–5.
    /// </summary>
    [CreateAssetMenu(fileName = "NewWeaponSlotData", menuName = "FPS/Loadout/Weapon Slot Data")]
    public class WeaponSlotData : ScriptableObject
    {
        public string displayName = "Karabin";
        public HotbarSlotType slotType = HotbarSlotType.PrimaryWeapon;
        public Sprite icon;
        public GameObject viewModelPrefab;

        [Header("Dostępność na start")]
        [Tooltip("Czy ten slot jest odblokowany od początku gry (np. tylko Pistolet na slocie 2).")]
        public bool unlockedByDefault = false;

        [Header("Amunicja i magazynek")]
        public bool usesAmmo = true;
        public AmmoType ammoType = AmmoType.Rifle;
        [Min(1)]
        public int magazineCapacity = 7;
        [Min(0.2f)]
        public float reloadTime = 1.5f;
    }
}
