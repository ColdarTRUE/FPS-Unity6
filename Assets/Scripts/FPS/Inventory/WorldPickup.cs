using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Komponent dla surowca / przedmiotu leżącego w świecie (np. Low Poly Deska).
    /// Wymaga Collidera (do raycastu podnoszenia) oraz opcjonalnie Rigidbody (do fizyki upuszczania).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WorldPickup : MonoBehaviour
    {
        [Header("Dane przedmiotu")]
        public ItemData itemData;
        [Min(1)]
        public int amount = 1;

        public string GetPromptText()
        {
            if (itemData == null)
                return "Podnieś przedmiot";

            return amount > 1
                ? $"[E] Podnieś: {itemData.displayName} x{amount}"
                : $"[E] Podnieś: {itemData.displayName}";
        }
    }
}
