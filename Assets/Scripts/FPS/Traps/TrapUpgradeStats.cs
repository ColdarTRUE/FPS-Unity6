using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Przechowuje skumulowane bonusy z ulepszeń Level Up dla pułapek podłogowych oraz ściennych prądowych
    /// i łączy je ze stałymi bonusami z Drzewka Umiejętności (PlayerProgression).
    /// Bonusy są natychmiast aplikowane zarówno do już postawionych pułapek na arenie, jak i do nowo stawianych.
    /// </summary>
    public class TrapUpgradeStats : MonoBehaviour
    {
        public const int BaseTrapDurability = 10;

        [Header("Bonusy z rundy dla drewnianych pułapek podłogowych")]
        public int bonusMaxHits = 0;
        public float bonusDamagePerTick = 0f;
        public float floorTrapPoisonDamage = 0f;
        public float floorTrapPoisonDuration = 4.0f;

        [Header("Bonusy z rundy dla ściennych pułapek prądowych")]
        public int electricBonusMaxHits = 0;
        public float electricBonusDamagePerTick = 0f;

        private int _lastSkillFloorDur;
        private float _lastSkillFloorDmg;
        private float _lastSkillFloorScale = 1f;
        private int _lastSkillElectricDur;
        private float _lastSkillElectricDmg;

        public int EffectiveNewFloorTrapDurability => BaseTrapDurability + PlayerProgression.GetTrapDurabilityBonus() + bonusMaxHits;
        public int EffectiveNewElectricTrapDurability => BaseTrapDurability + PlayerProgression.GetElectricTrapDurabilityBonus() + electricBonusMaxHits;
        public float EffectiveFloorTrapScale => PlayerProgression.GetFloorTrapScaleMultiplier();

        private void Awake()
        {
            CacheSkillTreeTrapValues();
        }

        private void OnEnable()
        {
            CacheSkillTreeTrapValues();
            PlayerProgression.OnProgressionChanged += HandleSkillTreeProgressionChanged;
        }

        private void OnDisable()
        {
            PlayerProgression.OnProgressionChanged -= HandleSkillTreeProgressionChanged;
        }

        private void CacheSkillTreeTrapValues()
        {
            _lastSkillFloorDur = PlayerProgression.GetTrapDurabilityBonus();
            _lastSkillFloorDmg = PlayerProgression.GetTrapDamageBonus();
            _lastSkillFloorScale = PlayerProgression.GetFloorTrapScaleMultiplier();
            _lastSkillElectricDur = PlayerProgression.GetElectricTrapDurabilityBonus();
            _lastSkillElectricDmg = PlayerProgression.GetElectricTrapDamageBonus();
        }

        private void HandleSkillTreeProgressionChanged()
        {
            int curFloorDur = PlayerProgression.GetTrapDurabilityBonus();
            float curFloorDmg = PlayerProgression.GetTrapDamageBonus();
            float curFloorScale = PlayerProgression.GetFloorTrapScaleMultiplier();
            int curElecDur = PlayerProgression.GetElectricTrapDurabilityBonus();
            float curElecDmg = PlayerProgression.GetElectricTrapDamageBonus();

            int dFloorDur = Mathf.Max(0, curFloorDur - _lastSkillFloorDur);
            float dFloorDmg = Mathf.Max(0f, curFloorDmg - _lastSkillFloorDmg);
            bool scaleChanged = Mathf.Abs(curFloorScale - _lastSkillFloorScale) > 0.001f;

            int dElecDur = Mathf.Max(0, curElecDur - _lastSkillElectricDur);
            float dElecDmg = Mathf.Max(0f, curElecDmg - _lastSkillElectricDmg);

            _lastSkillFloorDur = curFloorDur;
            _lastSkillFloorDmg = curFloorDmg;
            _lastSkillFloorScale = curFloorScale;
            _lastSkillElectricDur = curElecDur;
            _lastSkillElectricDmg = curElecDmg;

            if (dFloorDur > 0 || dFloorDmg > 0f || scaleChanged)
                ApplyDeltaToExistingFloorTraps(dFloorDur, dFloorDmg, 0f, scaleChanged ? curFloorScale : -1f);

            if (dElecDur > 0 || dElecDmg > 0f)
                ApplyDeltaToExistingElectricTraps(dElecDur, dElecDmg);
        }

        public void AddBonusDurability(int extraHits)
        {
            if (extraHits <= 0)
                return;

            bonusMaxHits += extraHits;
            ApplyDeltaToExistingFloorTraps(extraHits, 0f, 0f, -1f);
        }

        public void AddBonusDamage(float extraDamage)
        {
            if (extraDamage <= 0f)
                return;

            bonusDamagePerTick += extraDamage;
            ApplyDeltaToExistingFloorTraps(0, extraDamage, 0f, -1f);
        }

        public void AddFloorTrapPoison(float extraPoisonDamage)
        {
            if (extraPoisonDamage <= 0f)
                return;

            floorTrapPoisonDamage += extraPoisonDamage;
            ApplyDeltaToExistingFloorTraps(0, 0f, extraPoisonDamage, -1f);
        }

        public void AddElectricBonusDurability(int extraHits)
        {
            if (extraHits <= 0)
                return;

            electricBonusMaxHits += extraHits;
            ApplyDeltaToExistingElectricTraps(extraHits, 0f);
        }

        public void AddElectricBonusDamage(float extraDamage)
        {
            if (extraDamage <= 0f)
                return;

            electricBonusDamagePerTick += extraDamage;
            ApplyDeltaToExistingElectricTraps(0, extraDamage);
        }

        private void ApplyDeltaToExistingFloorTraps(int extraHits, float extraDamage, float extraPoison, float targetScaleMultiplier)
        {
            WoodenFloorTrap[] traps = FindObjectsByType<WoodenFloorTrap>();
            for (int i = 0; i < traps.Length; i++)
            {
                if (traps[i] != null)
                    traps[i].ApplyLiveUpgradeDelta(extraHits, extraDamage, extraPoison, floorTrapPoisonDuration, targetScaleMultiplier);
            }
        }

        private void ApplyDeltaToExistingElectricTraps(int extraHits, float extraDamage)
        {
            ElectricWallTrap[] traps = FindObjectsByType<ElectricWallTrap>();
            for (int i = 0; i < traps.Length; i++)
            {
                if (traps[i] != null)
                    traps[i].ApplyLiveUpgradeDelta(extraHits, extraDamage);
            }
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
