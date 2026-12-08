using System;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Trwały zapis progresji gracza (punkty umiejętności, rekord poziomu, węzły drzewka umiejętności,
    /// sekcja Infinity od 20. poziomu oraz głośność) w PlayerPrefs, współdzielony między MainMenu a SampleScene.
    /// </summary>
    public static class PlayerProgression
    {
        private const string SkillPointsKey = "FPS_SkillPoints";
        private const string HighestLevelKey = "FPS_HighestLevelReached";
        private const string DodgeUnlockedKey = "FPS_Skill_DodgeUnlocked";
        private const string MeleeRangeLevelKey = "FPS_Skill_MeleeRangeLevel";
        private const string TrapDurabilityLevelKey = "FPS_Skill_TrapDurabilityLevel";
        private const string FloorTrapSizeLevelKey = "FPS_Skill_FloorTrapSizeLevel";
        private const string RerollLevelKey = "FPS_Skill_RerollLevel";
        private const string MeleeStunLevelKey = "FPS_Skill_MeleeStunLevel";
        private const string VampirismLevelKey = "FPS_Skill_VampirismLevel";
        private const string SkillSlowLevelKey = "FPS_Skill_SlowLevel";
        private const string InfinityMeleeRangeKey = "FPS_Infinity_MeleeRange";
        private const string InfinityMeleeDamageKey = "FPS_Infinity_MeleeDamage";
        private const string MasterVolumeKey = "FPS_MasterVolume";

        public const int MaxMeleeRangeLevel = 5;       // +0.2 m na poziom (maks. +1.0 m)
        public const int MaxTrapDurabilityLevel = 4;   // +10 użyć na poziom (maks. +40 użyć)
        public const int MaxFloorTrapSizeLevel = 5;    // +20% rozmiaru na poziom (maks. +100% / 2.0x)
        public const int MaxRerollLevel = 2;           // do 2 rerolli ulepszeń na rundę (0/2 -> 2/2)
        public const int MaxMeleeStunLevel = 5;        // +4% szansy na ogłuszenie 1s na poziom (maks. 20% z drzewka)
        public const int MaxVampirismLevel = 5;        // +0.6 HP na poziom (maks. 3.0 HP przy 5/5)
        public const int MaxSkillSlowLevel = 5;        // +5% spowolnienia na poziom (maks. 25% przy 5/5)
        public const int InfinityUnlockLevel = 20;     // Odblokowanie zakładki Infinity po 20. poziomie

        public static event Action OnProgressionChanged;

        public static int SkillPoints
        {
            get => PlayerPrefs.GetInt(SkillPointsKey, 0);
            private set
            {
                PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, value));
                PlayerPrefs.Save();
                OnProgressionChanged?.Invoke();
            }
        }

        public static int HighestLevelReached => Mathf.Max(1, PlayerPrefs.GetInt(HighestLevelKey, 1));
        public static bool IsInfinityUnlocked => HighestLevelReached >= InfinityUnlockLevel;

        public static bool IsDodgeUnlocked
        {
            get => PlayerPrefs.GetInt(DodgeUnlockedKey, 0) == 1;
            private set
            {
                PlayerPrefs.SetInt(DodgeUnlockedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnProgressionChanged?.Invoke();
            }
        }

        public static int MeleeRangeLevel => Mathf.Clamp(PlayerPrefs.GetInt(MeleeRangeLevelKey, 0), 0, MaxMeleeRangeLevel);
        public static int TrapDurabilityLevel => Mathf.Clamp(PlayerPrefs.GetInt(TrapDurabilityLevelKey, 0), 0, MaxTrapDurabilityLevel);
        public static int FloorTrapSizeLevel => Mathf.Clamp(PlayerPrefs.GetInt(FloorTrapSizeLevelKey, 0), 0, MaxFloorTrapSizeLevel);
        public static int RerollLevel => Mathf.Clamp(PlayerPrefs.GetInt(RerollLevelKey, 0), 0, MaxRerollLevel);
        public static int MeleeStunLevel => Mathf.Clamp(PlayerPrefs.GetInt(MeleeStunLevelKey, 0), 0, MaxMeleeStunLevel);
        public static int VampirismLevel => Mathf.Clamp(PlayerPrefs.GetInt(VampirismLevelKey, 0), 0, MaxVampirismLevel);
        public static int SkillSlowLevel => Mathf.Clamp(PlayerPrefs.GetInt(SkillSlowLevelKey, 0), 0, MaxSkillSlowLevel);

        // Nieskończone ulepszenia w sekcji Infinity (bez limitu stacków)
        public static int InfinityMeleeRangePurchases => Mathf.Max(0, PlayerPrefs.GetInt(InfinityMeleeRangeKey, 0));
        public static int InfinityMeleeDamagePurchases => Mathf.Max(0, PlayerPrefs.GetInt(InfinityMeleeDamageKey, 0));

        public static float GetMeleeRangeBonus() => MeleeRangeLevel * 0.2f;
        public static float GetInfinityMeleeRangeBonus() => InfinityMeleeRangePurchases * 0.1f;
        public static float GetTotalPermanentMeleeRangeBonus() => GetMeleeRangeBonus() + GetInfinityMeleeRangeBonus();

        public static float GetInfinityMeleeDamageBonus() => InfinityMeleeDamagePurchases * 1f;
        public static int GetTrapDurabilityBonus() => TrapDurabilityLevel * 10;
        public static float GetFloorTrapScaleMultiplier() => 1f + FloorTrapSizeLevel * 0.2f;
        public static int GetMaxRerollsPerRun() => RerollLevel;
        public static float GetMeleeStunChanceBonus() => MeleeStunLevel * 0.04f; // 5/5 = 20% (0.20f)
        public static float GetVampirismHealBonus() => VampirismLevel * 0.6f;    // 5/5 = 3.0 HP
        public static float GetSkillSlowPercent() => SkillSlowLevel * 0.05f;     // 5/5 = 25% (0.25f)

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MasterVolumeKey, clamped);
                PlayerPrefs.Save();
                AudioListener.volume = clamped;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void ApplySavedSettings()
        {
            AudioListener.volume = MasterVolume;
        }

        public static float CalculateXpForLevel(int level, float baseXp = 50f, float growthFactor = 1.45f)
        {
            int safeLevel = Mathf.Max(1, level);
            return Mathf.Round(baseXp * Mathf.Pow(Mathf.Max(1.05f, growthFactor), safeLevel - 1));
        }

        public static void RecordLevelReached(int level)
        {
            if (level > HighestLevelReached)
            {
                PlayerPrefs.SetInt(HighestLevelKey, level);
                PlayerPrefs.Save();
                OnProgressionChanged?.Invoke();
            }
        }

        public static void AddSkillPoints(int amount)
        {
            if (amount <= 0)
                return;

            SkillPoints = SkillPoints + amount;
        }

        public static bool TrySpendSkillPoints(int cost)
        {
            if (cost <= 0)
                return true;

            if (SkillPoints < cost)
                return false;

            SkillPoints = SkillPoints - cost;
            return true;
        }

        public static bool TryUnlockDodge(int cost = 1)
        {
            if (IsDodgeUnlocked || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(DodgeUnlockedKey, 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeMeleeRange(int cost = 1)
        {
            int current = MeleeRangeLevel;
            if (current >= MaxMeleeRangeLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(MeleeRangeLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeTrapDurability(int cost = 1)
        {
            int current = TrapDurabilityLevel;
            if (current >= MaxTrapDurabilityLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(TrapDurabilityLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeFloorTrapSize(int cost = 1)
        {
            int current = FloorTrapSizeLevel;
            if (current >= MaxFloorTrapSizeLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(FloorTrapSizeLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeReroll(int cost = 1)
        {
            int current = RerollLevel;
            if (current >= MaxRerollLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(RerollLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeMeleeStun(int cost = 1)
        {
            int current = MeleeStunLevel;
            if (current >= MaxMeleeStunLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(MeleeStunLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeVampirism(int cost = 1)
        {
            int current = VampirismLevel;
            if (current >= MaxVampirismLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(VampirismLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryUpgradeSkillSlow(int cost = 1)
        {
            int current = SkillSlowLevel;
            if (current >= MaxSkillSlowLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(SkillSlowLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryBuyInfinityMeleeRange(int cost = 1)
        {
            if (!IsInfinityUnlocked || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(InfinityMeleeRangeKey, InfinityMeleeRangePurchases + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public static bool TryBuyInfinityMeleeDamage(int cost = 1)
        {
            if (!IsInfinityUnlocked || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(InfinityMeleeDamageKey, InfinityMeleeDamagePurchases + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }
    }
}
