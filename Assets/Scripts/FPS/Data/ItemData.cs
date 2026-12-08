using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Definicja surowca lub przedmiotu użytkowego przechowywanego w ekwipunku pod TAB (np. Deska, Złom, Pułapka).
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemData", menuName = "FPS/Items/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Podstawowe informacje")]
        public string itemId = "wood_plank";
        public string displayName = "Deska";
        public Sprite icon;

        [Header("Ekwipunek i świat")]
        [Min(1)]
        public int maxStack = 10;
        [Tooltip("Prefab 3D (Low Poly) wyrzucany na ziemię po upuszczeniu z ekwipunku.")]
        public GameObject worldPickupPrefab;

        [Header("Pułapka (opcjonalnie)")]
        [Tooltip("Zaznacz, jeśli ten przedmiot to pułapka możliwa do postawienia.")]
        public bool isPlaceableTrap = false;
        [Tooltip("Powierzchnia montażu pułapki: Floor (podłoga) lub Wall (ściana).")]
        public TrapPlacementSurface trapPlacementSurface = TrapPlacementSurface.Floor;
        [Tooltip("Prefab stawianej pułapki (np. WoodenFloorTrap lub ElectricWallTrap).")]
        public GameObject trapPrefab;
    }
}
