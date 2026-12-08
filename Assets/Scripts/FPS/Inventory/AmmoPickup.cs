using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Znajdźka amunicji leżąca w świecie (np. Pickup_AmunicjaPistolet).
    /// Przy podniesieniu (E) dodaje amunicję do AmmoPool z uwzględnieniem ulepszenia "Więcej znajdowanej amunicji".
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class AmmoPickup : MonoBehaviour
    {
        [Header("Parametry paczki amunicji")]
        public AmmoType ammoType = AmmoType.Pistol;
        public string displayName = "Amunicja Pistoletowa";
        [Min(1)]
        public int baseAmount = 7;

        public string GetPromptText(AmmoPool ammoPool)
        {
            int effectiveAmount = ammoPool != null ? ammoPool.GetAdjustedPickupAmount(baseAmount) : baseAmount;
            return $"[E] Podnieś: {displayName} +{effectiveAmount}";
        }
    }
}
