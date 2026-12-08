using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Przechowuje skumulowane bonusy z ulepszeń Level Up dla pułapek podłogowych oraz ściennych prądowych
    /// i łączy je ze stałymi bonusami z Drzewka Umiejętności (PlayerProgression).
    /// Bonusy są aplikowane wyłącznie do NOWYCH pułapek w momencie ich postawienia.
    /// </summary>
    public class TrapUpgradeStats : MonoBehaviour
    {
        public const int BaseTrapDurability = 10;

        [Header("Bonusy z rundy dla kolejnych drewnianych pułapek podłogowych")]
        public int bonusMaxHits = 0;
        public float bonusDamagePerTick = 0f;
        public float floorTrapPoisonDamage = 0f;
        public float floorTrapPoisonDuration = 4.0f;

        [Header("Bonusy z rundy dla kolejnych ściennych pułapek prądowych")]
        public int electricBonusMaxHits = 0;
        public float electricBonusDamagePerTick = 0f;

        public int EffectiveNewFloorTrapDurability => BaseTrapDurability + PlayerProgression.GetTrapDurabilityBonus() + bonusMaxHits;
        public int EffectiveNewElectricTrapDurability => BaseTrapDurability + PlayerProgression.GetElectricTrapDurabilityBonus() + electricBonusMaxHits;
        public float EffectiveFloorTrapScale => PlayerProgression.GetFloorTrapScaleMultiplier();

        public void AddBonusDurability(int extraHits)
        {
            if (extraHits > 0) bonusMaxHits += extraHits;
        }

        public void AddBonusDamage(float extraDamage)
        {
            if (extraDamage > 0f) bonusDamagePerTick += extraDamage;
        }

        public void AddFloorTrapPoison(float extraPoisonDamage)
        {
            if (extraPoisonDamage > 0f) floorTrapPoisonDamage += extraPoisonDamage;
        }

        public void AddElectricBonusDurability(int extraHits)
        {
            if (extraHits > 0) electricBonusMaxHits += extraHits;
        }

        public void AddElectricBonusDamage(float extraDamage)
        {
            if (extraDamage > 0f) electricBonusDamagePerTick += extraDamage;
        }

        public void ApplyToNewTrap(WoodenFloorTrap trap)
        {
            if (trap == null)
                return;

            int totalBonusHits = PlayerProgression.GetTrapDurabilityBonus() + bonusMaxHits;
            float totalBonusDamage = PlayerProgression.GetTrapDamageBonus() + bonusDamagePerTick;
            if (totalBonusHits > 0 || totalBonusDamage > 0f || floorTrapPoisonDamage > 0f)
                trap.ApplyUpgrades(totalBonusHits, totalBonusDamage, floorTrapPoisonDamage, floorTrapPoisonDuration);

            float scaleMult = PlayerProgression.GetFloorTrapScaleMultiplier();
            if (scaleMult > 1.001f)
                trap.ApplyScaleMultiplier(scaleMult);
        }

        public void ApplyToNewElectricTrap(ElectricWallTrap trap)
        {
            if (trap == null)
                return;

            int totalBonusHits = PlayerProgression.GetElectricTrapDurabilityBonus() + electricBonusMaxHits;
            float totalBonusDamage = PlayerProgression.GetElectricTrapDamageBonus() + electricBonusDamagePerTick;
            if (totalBonusHits > 0 || totalBonusDamage > 0f)
                trap.ApplyUpgrades(totalBonusHits, totalBonusDamage);
        }
    }
}
