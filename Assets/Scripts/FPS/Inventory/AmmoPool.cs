using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Przechowuje zapasową amunicję gracza z podziałem na typy (Rifle, Pistol, Shotgun)
    /// oraz mnożniki ulepszeń z Level Up (znajdowanie i crafting amunicji).
    /// </summary>
    public class AmmoPool : MonoBehaviour
    {
        [Serializable]
        public struct StartingAmmo
        {
            public AmmoType ammoType;
            [Min(0)] public int amount;
        }

        [Header("Amunicja startowa (zapas poza magazynkiem)")]
        [SerializeField] private List<StartingAmmo> startingAmmo = new List<StartingAmmo>
        {
            new StartingAmmo { ammoType = AmmoType.Rifle, amount = 0 },
            new StartingAmmo { ammoType = AmmoType.Pistol, amount = 14 },
            new StartingAmmo { ammoType = AmmoType.Shotgun, amount = 0 }
        };

        [Header("Mnożniki ulepszeń (Level Up)")]
        [Tooltip("Mnożnik ilości amunicji podnoszonej z ziemi i z zombie.")]
        public float pickupAmmoMultiplier = 1f;

        [Tooltip("Mnożnik ilości amunicji otrzymywanej z craftingu.")]
        public float craftedAmmoMultiplier = 1f;

        private readonly Dictionary<AmmoType, int> _ammoCounts = new Dictionary<AmmoType, int>();

        public event Action<AmmoType, int> OnAmmoChanged;

        private void Awake()
        {
            foreach (AmmoType type in Enum.GetValues(typeof(AmmoType)))
            {
                _ammoCounts[type] = 0;
            }

            foreach (StartingAmmo entry in startingAmmo)
            {
                _ammoCounts[entry.ammoType] = Mathf.Max(0, entry.amount);
            }
        }

        public int GetAmmo(AmmoType type)
        {
            return _ammoCounts.TryGetValue(type, out int count) ? count : 0;
        }

        public int GetAdjustedPickupAmount(int baseAmount)
        {
            if (baseAmount <= 0)
                return 0;

            float customMult = CharacterCustomizationProgression.ComputeActiveBonuses().ammoFindMultiplier;
            return Mathf.Max(1, Mathf.RoundToInt(baseAmount * Mathf.Max(0.1f, pickupAmmoMultiplier * customMult)));
        }

        public int GetAdjustedCraftAmount(int baseAmount)
        {
            if (baseAmount <= 0)
                return 0;

            return Mathf.Max(1, Mathf.RoundToInt(baseAmount * Mathf.Max(0.1f, craftedAmmoMultiplier)));
        }

        public void AddAmmo(AmmoType type, int amount)
        {
            if (amount <= 0)
                return;

            _ammoCounts[type] = GetAmmo(type) + amount;
            OnAmmoChanged?.Invoke(type, _ammoCounts[type]);
        }

        public int AddFoundAmmo(AmmoType type, int baseAmount)
        {
            int adjusted = GetAdjustedPickupAmount(baseAmount);
            AddAmmo(type, adjusted);
            return adjusted;
        }

        public int AddCraftedAmmo(AmmoType type, int baseAmount)
        {
            int adjusted = GetAdjustedCraftAmount(baseAmount);
            AddAmmo(type, adjusted);
            return adjusted;
        }

        public int ConsumeAmmo(AmmoType type, int requestedAmount)
        {
            if (requestedAmount <= 0)
                return 0;

            int current = GetAmmo(type);
            int taken = Mathf.Min(current, requestedAmount);

            if (taken > 0)
            {
                _ammoCounts[type] = current - taken;
                OnAmmoChanged?.Invoke(type, _ammoCounts[type]);
            }

            return taken;
        }
    }
}
