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
        // Nowe węzły dla 4-sektorowego drzewka umiejętności (Gracz / Pułapki / Pałka / Broń palna)
        private const string PlayerMaxHpLevelKey = "FPS_Skill_PlayerMaxHp";
        private const string PlayerMoveSpeedLevelKey = "FPS_Skill_PlayerMoveSpeed";
        private const string PlayerStaminaLevelKey = "FPS_Skill_PlayerStamina";
        private const string TrapDamageLevelKey = "FPS_Skill_TrapDamage";
        private const string ElectricTrapDurabilityLevelKey = "FPS_Skill_ElectricTrapDurability";
        private const string ElectricTrapDamageLevelKey = "FPS_Skill_ElectricTrapDamage";
        private const string MeleeDamageSkillLevelKey = "FPS_Skill_MeleeDamage";
        private const string MeleeSpeedSkillLevelKey = "FPS_Skill_MeleeSpeed";
        private const string FirearmDamageSkillLevelKey = "FPS_Skill_FirearmDamage";
        private const string FirearmRecoilSkillLevelKey = "FPS_Skill_FirearmRecoil";
        private const string FirearmReloadSkillLevelKey = "FPS_Skill_FirearmReload";
        private const string FirearmMagSkillLevelKey = "FPS_Skill_FirearmMag";
        // Rozdzielone węzły dla Pistoletu i Karabinu w zakładce Broń palna
        private const string PistolDamageSkillLevelKey = "FPS_Skill_PistolDamage";
        private const string PistolReloadSkillLevelKey = "FPS_Skill_PistolReload";
        private const string PistolMagRecoilSkillLevelKey = "FPS_Skill_PistolMagRecoil";
        private const string RifleDamageSkillLevelKey = "FPS_Skill_RifleDamage";
        private const string RifleRecoilSkillLevelKey = "FPS_Skill_RifleRecoil";
        private const string RifleMagReloadSkillLevelKey = "FPS_Skill_RifleMagReload";
        private const string HeadshotMasteryLevelKey = "FPS_Skill_HeadshotMastery";
        private const string InfinityMeleeRangeKey = "FPS_Infinity_MeleeRange";
        private const string InfinityMeleeDamageKey = "FPS_Infinity_MeleeDamage";
        private const string InfinityMedkitHealKey = "FPS_Infinity_MedkitHeal";
        private const string MedkitHealLevelKey = "FPS_Skill_MedkitHeal";
        private const string MedkitSpeedLevelKey = "FPS_Skill_MedkitSpeed";
        private const string MedkitCapacityDropLevelKey = "FPS_Skill_MedkitCapDrop";
        private const string CheatGodModeKey = "FPS_Cheat_GodMode";
        private const string CheatDebugModeKey = "FPS_Cheat_DebugMode";
        private const string CheatUnlockInfinityKey = "FPS_Cheat_UnlockInfinity";
        private const string MasterVolumeKey = "FPS_MasterVolume";
        private const string AnnouncerVolumeKey = "FPS_AnnouncerVolume";
        private const string SubtitlesEnabledKey = "FPS_SubtitlesEnabled";
        private const string SubtitleSizePresetKey = "FPS_SubtitleSizePreset";
        private const string SubtitleBackgroundEnabledKey = "FPS_SubtitleBackgroundEnabled";

        public const int MaxMeleeRangeLevel = 5;       // +0.2 m na poziom (maks. +1.0 m)
        public const int MaxTrapDurabilityLevel = 4;   // +10 użyć na poziom (maks. +40 użyć)
        public const int MaxFloorTrapSizeLevel = 5;    // +20% rozmiaru na poziom (maks. +100% / 2.0x)
        public const int MaxRerollLevel = 2;           // do 2 rerolli ulepszeń na rundę (0/2 -> 2/2)
        public const int MaxMeleeStunLevel = 5;        // +4% szansy na ogłuszenie 1s na poziom (maks. 20% z drzewka)
        public const int MaxVampirismLevel = 5;        // +0.6 HP na poziom (maks. 3.0 HP przy 5/5)
        public const int MaxSkillSlowLevel = 5;        // +5% spowolnienia na poziom (maks. 25% przy 5/5)
        public const int MaxSectorTierLevel = 5;       // Standardowy limit 5 poziomów dla nowych węzłów w 4 sektorach
        public const int MaxHeadshotMasteryLevel = 5;  // 0/5 = brak bonusu (1.0x), 1/5 = 1.10x .. 5/5 = 1.50x
        public const int MaxMedkitCapacityDropLevel = 4; // +1 maks. pojemności i +20% szansy na dodatkową apteczkę ze skrzynki
        public const int InfinityUnlockLevel = 20;     // Odblokowanie zakładki Infinity po 20. poziomie

        public static event Action OnProgressionChanged;
        public static event Action OnCheatsChanged;
        public static event Action OnSubtitleSettingsChanged;
        public static event Action OnAnnouncerVolumeChanged;

        /// <summary>Mnożnik głośności komentatora (0..1, domyślnie 1.0 = 100%) względem MasterVolume.</summary>
        public static float AnnouncerVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(AnnouncerVolumeKey, 1f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(AnnouncerVolume, clamped)) return;
                PlayerPrefs.SetFloat(AnnouncerVolumeKey, clamped);
                PlayerPrefs.Save();
                OnAnnouncerVolumeChanged?.Invoke();
            }
        }

        public static bool SubtitlesEnabled
        {
            get => PlayerPrefs.GetInt(SubtitlesEnabledKey, 1) == 1;
            set
            {
                if (SubtitlesEnabled == value) return;
                PlayerPrefs.SetInt(SubtitlesEnabledKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnSubtitleSettingsChanged?.Invoke();
            }
        }

        /// <summary>0 = Małe (20 pt), 1 = Średnie (26 pt), 2 = Duże (34 pt).</summary>
        public static int SubtitleSizePreset
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SubtitleSizePresetKey, 1), 0, 2);
            set
            {
                int clamped = Mathf.Clamp(value, 0, 2);
                if (SubtitleSizePreset == clamped) return;
                PlayerPrefs.SetInt(SubtitleSizePresetKey, clamped);
                PlayerPrefs.Save();
                OnSubtitleSettingsChanged?.Invoke();
            }
        }

        public static bool SubtitleBackgroundEnabled
        {
            get => PlayerPrefs.GetInt(SubtitleBackgroundEnabledKey, 1) == 1;
            set
            {
                if (SubtitleBackgroundEnabled == value) return;
                PlayerPrefs.SetInt(SubtitleBackgroundEnabledKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnSubtitleSettingsChanged?.Invoke();
            }
        }

        public static float GetSubtitleFontSize()
        {
            switch (SubtitleSizePreset)
            {
                case 0: return 20f;
                case 2: return 34f;
                default: return 26f;
            }
        }

        public static string GetSubtitleSizeLabel()
        {
            switch (SubtitleSizePreset)
            {
                case 0: return "MAŁE";
                case 2: return "DUŻE";
                default: return "ŚREDNIE";
            }
        }

        public static bool DebugModeEnabled
        {
            get => PlayerPrefs.GetInt(CheatDebugModeKey, 0) == 1;
            set
            {
                bool current = DebugModeEnabled;
                if (current == value) return;
                PlayerPrefs.SetInt(CheatDebugModeKey, value ? 1 : 0);
                if (!value && CheatGodMode)
                    PlayerPrefs.SetInt(CheatGodModeKey, 0);
                PlayerPrefs.Save();
                OnCheatsChanged?.Invoke();
                OnProgressionChanged?.Invoke();
            }
        }

        public static bool CheatGodMode
        {
            get => PlayerPrefs.GetInt(CheatGodModeKey, 0) == 1;
            set
            {
                bool current = CheatGodMode;
                if (current == value) return;
                PlayerPrefs.SetInt(CheatGodModeKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnCheatsChanged?.Invoke();
                OnProgressionChanged?.Invoke();
            }
        }

        public static bool CheatUnlockInfinity
        {
            get => PlayerPrefs.GetInt(CheatUnlockInfinityKey, 0) == 1;
            set
            {
                bool current = CheatUnlockInfinity;
                if (current == value) return;
                PlayerPrefs.SetInt(CheatUnlockInfinityKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnCheatsChanged?.Invoke();
                OnProgressionChanged?.Invoke();
            }
        }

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
        public static bool IsInfinityUnlocked => HighestLevelReached >= InfinityUnlockLevel || CheatUnlockInfinity;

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
        public static int PlayerMaxHpLevel => Mathf.Clamp(PlayerPrefs.GetInt(PlayerMaxHpLevelKey, 0), 0, MaxSectorTierLevel);
        public static int PlayerMoveSpeedLevel => Mathf.Clamp(PlayerPrefs.GetInt(PlayerMoveSpeedLevelKey, 0), 0, MaxSectorTierLevel);
        public static int PlayerStaminaLevel => Mathf.Clamp(PlayerPrefs.GetInt(PlayerStaminaLevelKey, 0), 0, MaxSectorTierLevel);
        public static int TrapDamageLevel => Mathf.Clamp(PlayerPrefs.GetInt(TrapDamageLevelKey, 0), 0, MaxSectorTierLevel);
        public static int ElectricTrapDurabilityLevel => Mathf.Clamp(PlayerPrefs.GetInt(ElectricTrapDurabilityLevelKey, 0), 0, MaxTrapDurabilityLevel);
        public static int ElectricTrapDamageLevel => Mathf.Clamp(PlayerPrefs.GetInt(ElectricTrapDamageLevelKey, 0), 0, MaxSectorTierLevel);
        public static int MeleeDamageSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(MeleeDamageSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int MeleeSpeedSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(MeleeSpeedSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int FirearmDamageSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(FirearmDamageSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int FirearmRecoilSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(FirearmRecoilSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int HeadshotMasteryLevel => Mathf.Clamp(PlayerPrefs.GetInt(HeadshotMasteryLevelKey, 0), 0, MaxHeadshotMasteryLevel);
        public static bool IsHeadshotUnlocked => HeadshotMasteryLevel > 0;

        /// <summary>
        /// Mnożnik obrażeń za trafienie w głowę:
        /// 0/5 = 1.00x (brak bonusu przed odblokowaniem), 1/5 = 1.10x, 2/5 = 1.20x, 3/5 = 1.30x, 4/5 = 1.40x, 5/5 = 1.50x.
        /// </summary>
        public static float GetHeadshotMultiplier()
        {
            int lvl = HeadshotMasteryLevel;
            if (lvl <= 0) return 1.00f;
            return 1.00f + lvl * 0.10f;
        }

        public static bool TryUpgradeHeadshotMastery(int cost = 1)
        {
            int current = HeadshotMasteryLevel;
            if (current >= MaxHeadshotMasteryLevel || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(HeadshotMasteryLevelKey, current + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }
        public static int FirearmReloadSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(FirearmReloadSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int FirearmMagSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(FirearmMagSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int PistolDamageSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(PistolDamageSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int PistolReloadSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(PistolReloadSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int PistolMagRecoilSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(PistolMagRecoilSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int RifleDamageSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(RifleDamageSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int RifleRecoilSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(RifleRecoilSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int RifleMagReloadSkillLevel => Mathf.Clamp(PlayerPrefs.GetInt(RifleMagReloadSkillLevelKey, 0), 0, MaxSectorTierLevel);
        public static int MedkitHealLevel => Mathf.Clamp(PlayerPrefs.GetInt(MedkitHealLevelKey, 0), 0, MaxSectorTierLevel);
        public static int MedkitSpeedLevel => Mathf.Clamp(PlayerPrefs.GetInt(MedkitSpeedLevelKey, 0), 0, MaxSectorTierLevel);
        public static int MedkitCapacityDropLevel => Mathf.Clamp(PlayerPrefs.GetInt(MedkitCapacityDropLevelKey, 0), 0, MaxMedkitCapacityDropLevel);

        // Nieskończone ulepszenia w sekcji Infinity (bez limitu stacków)
        public static int InfinityMeleeRangePurchases => Mathf.Max(0, PlayerPrefs.GetInt(InfinityMeleeRangeKey, 0));
        public static int InfinityMeleeDamagePurchases => Mathf.Max(0, PlayerPrefs.GetInt(InfinityMeleeDamageKey, 0));
        public static int InfinityMedkitHealPurchases => Mathf.Max(0, PlayerPrefs.GetInt(InfinityMedkitHealKey, 0));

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
        public static float GetBonusMaxHealth() => PlayerMaxHpLevel * 10f;       // 5/5 = +50 HP
        public static float GetMoveSpeedMultiplier() => 1f + PlayerMoveSpeedLevel * 0.04f; // 5/5 = +20%
        public static float GetStaminaCostMultiplier() => Mathf.Max(0.55f, 1f - PlayerStaminaLevel * 0.08f); // 5/5 = -40%
        public static float GetTrapDamageBonus() => TrapDamageLevel * 3f;        // Pułapka podłogowa: 5/5 = +15 DMG
        public static int GetElectricTrapDurabilityBonus() => ElectricTrapDurabilityLevel * 8; // Pułapka ścienna: 4/4 = +32 użyć
        public static float GetElectricTrapDamageBonus() => ElectricTrapDamageLevel * 4f;      // Pułapka ścienna: 5/5 = +20 DMG
        public static float GetMeleeDamageSkillBonus() => MeleeDamageSkillLevel * 4f; // 5/5 = +20 DMG
        public static float GetMeleeSpeedSkillMultiplier() => 1f + MeleeSpeedSkillLevel * 0.05f; // 5/5 = +25%
        public static float GetFirearmDamageSkillMultiplier() => 1f + FirearmDamageSkillLevel * 0.05f;
        public static float GetFirearmRecoilSkillMultiplier() => Mathf.Max(0.65f, 1f - FirearmRecoilSkillLevel * 0.06f);
        public static float GetFirearmReloadSkillMultiplier() => Mathf.Max(0.65f, 1f - FirearmReloadSkillLevel * 0.06f);
        public static int GetFirearmMagSkillBonus() => FirearmMagSkillLevel;
        // Osobne bonusy Pistoletu i Karabinu (łączone z ewentualnym legacy kluczem, żeby nie tracić wcześniejszego progresu)
        public static float GetPistolDamageSkillMultiplier() => 1f + (PistolDamageSkillLevel * 0.06f) + (FirearmDamageSkillLevel * 0.05f);
        public static float GetPistolReloadSkillMultiplier() => Mathf.Max(0.55f, 1f - (PistolReloadSkillLevel * 0.07f) - (FirearmReloadSkillLevel * 0.06f));
        public static float GetPistolRecoilSkillMultiplier() => Mathf.Max(0.55f, 1f - (PistolMagRecoilSkillLevel * 0.06f) - (FirearmRecoilSkillLevel * 0.06f));
        public static float GetPistolSpreadSkillMultiplier() => Mathf.Max(0.55f, 1f - (PistolMagRecoilSkillLevel * 0.06f) - (FirearmRecoilSkillLevel * 0.05f));
        public static int GetPistolMagSkillBonus() => PistolMagRecoilSkillLevel + FirearmMagSkillLevel;
        public static float GetRifleDamageSkillMultiplier() => 1f + (RifleDamageSkillLevel * 0.06f) + (FirearmDamageSkillLevel * 0.05f);
        public static float GetRifleRecoilSkillMultiplier() => Mathf.Max(0.50f, 1f - (RifleRecoilSkillLevel * 0.07f) - (FirearmRecoilSkillLevel * 0.06f));
        public static float GetRifleSpreadSkillMultiplier() => Mathf.Max(0.50f, 1f - (RifleRecoilSkillLevel * 0.07f) - (FirearmRecoilSkillLevel * 0.05f));
        public static float GetRifleReloadSkillMultiplier() => Mathf.Max(0.60f, 1f - (RifleMagReloadSkillLevel * 0.05f) - (FirearmReloadSkillLevel * 0.06f));
        public static int GetRifleMagSkillBonus() => (RifleMagReloadSkillLevel * 2) + FirearmMagSkillLevel;
        // Bonusy apteczki (Drzewko Umiejętności + Infinity)
        public static float GetMedkitHealBonus() => MedkitHealLevel * 10f;                    // 5/5 = +50 HP
        public static float GetInfinityMedkitHealBonus() => InfinityMedkitHealPurchases * 5f; // +5 HP za zakup Infinity
        public static float GetTotalPermanentMedkitHealBonus() => GetMedkitHealBonus() + GetInfinityMedkitHealBonus();
        public static float GetMedkitUseSpeedMultiplier() => Mathf.Max(0.50f, 1f - MedkitSpeedLevel * 0.10f); // 5/5 = -50% czasu użycia
        public static int GetMedkitMaxCapacityBonus() => MedkitCapacityDropLevel;             // 4/4 = +4 maks. apteczek
        public static float GetMedkitBonusDropChance() => MedkitCapacityDropLevel * 0.20f;    // 4/4 = +80% szansy na drugą apteczkę ze skrzynki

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

        public static bool TryUpgradeSkillSlow(int cost = 1) => TryUpgradeTiered(SkillSlowLevelKey, SkillSlowLevel, MaxSkillSlowLevel, cost);
        public static bool TryUpgradePlayerMaxHp(int cost = 1) => TryUpgradeTiered(PlayerMaxHpLevelKey, PlayerMaxHpLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradePlayerMoveSpeed(int cost = 1) => TryUpgradeTiered(PlayerMoveSpeedLevelKey, PlayerMoveSpeedLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradePlayerStamina(int cost = 1) => TryUpgradeTiered(PlayerStaminaLevelKey, PlayerStaminaLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeTrapDamage(int cost = 1) => TryUpgradeTiered(TrapDamageLevelKey, TrapDamageLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeElectricTrapDurability(int cost = 1) => TryUpgradeTiered(ElectricTrapDurabilityLevelKey, ElectricTrapDurabilityLevel, MaxTrapDurabilityLevel, cost);
        public static bool TryUpgradeElectricTrapDamage(int cost = 1) => TryUpgradeTiered(ElectricTrapDamageLevelKey, ElectricTrapDamageLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeMeleeDamageSkill(int cost = 1) => TryUpgradeTiered(MeleeDamageSkillLevelKey, MeleeDamageSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeMeleeSpeedSkill(int cost = 1) => TryUpgradeTiered(MeleeSpeedSkillLevelKey, MeleeSpeedSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeFirearmDamageSkill(int cost = 1) => TryUpgradeTiered(FirearmDamageSkillLevelKey, FirearmDamageSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeFirearmRecoilSkill(int cost = 1) => TryUpgradeTiered(FirearmRecoilSkillLevelKey, FirearmRecoilSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeFirearmReloadSkill(int cost = 1) => TryUpgradeTiered(FirearmReloadSkillLevelKey, FirearmReloadSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeFirearmMagSkill(int cost = 1) => TryUpgradeTiered(FirearmMagSkillLevelKey, FirearmMagSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradePistolDamageSkill(int cost = 1) => TryUpgradeTiered(PistolDamageSkillLevelKey, PistolDamageSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradePistolReloadSkill(int cost = 1) => TryUpgradeTiered(PistolReloadSkillLevelKey, PistolReloadSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradePistolMagRecoilSkill(int cost = 1) => TryUpgradeTiered(PistolMagRecoilSkillLevelKey, PistolMagRecoilSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeRifleDamageSkill(int cost = 1) => TryUpgradeTiered(RifleDamageSkillLevelKey, RifleDamageSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeRifleRecoilSkill(int cost = 1) => TryUpgradeTiered(RifleRecoilSkillLevelKey, RifleRecoilSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeRifleMagReloadSkill(int cost = 1) => TryUpgradeTiered(RifleMagReloadSkillLevelKey, RifleMagReloadSkillLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeMedkitHeal(int cost = 1) => TryUpgradeTiered(MedkitHealLevelKey, MedkitHealLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeMedkitSpeed(int cost = 1) => TryUpgradeTiered(MedkitSpeedLevelKey, MedkitSpeedLevel, MaxSectorTierLevel, cost);
        public static bool TryUpgradeMedkitCapacityDrop(int cost = 1) => TryUpgradeTiered(MedkitCapacityDropLevelKey, MedkitCapacityDropLevel, MaxMedkitCapacityDropLevel, cost);

        private static bool TryUpgradeTiered(string key, int current, int max, int cost)
        {
            if (current >= max || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(key, current + 1);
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

        public static bool TryBuyInfinityMedkitHeal(int cost = 1)
        {
            if (!IsInfinityUnlocked || cost < 0 || SkillPoints < cost)
                return false;

            PlayerPrefs.SetInt(SkillPointsKey, Mathf.Max(0, SkillPoints - cost));
            PlayerPrefs.SetInt(InfinityMedkitHealKey, InfinityMedkitHealPurchases + 1);
            PlayerPrefs.Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Zeruje cały zapisany postęp gracza (punkty umiejętności, rekord poziomu, drzewko umiejętności i Infinity),
        /// zachowując ustawienie głośności (MasterVolume).
        /// </summary>
        public static void ResetAllProgress()
        {
            string[] keysToDelete =
            {
                SkillPointsKey,
                HighestLevelKey,
                DodgeUnlockedKey,
                MeleeRangeLevelKey,
                TrapDurabilityLevelKey,
                FloorTrapSizeLevelKey,
                RerollLevelKey,
                MeleeStunLevelKey,
                VampirismLevelKey,
                SkillSlowLevelKey,
                PlayerMaxHpLevelKey,
                PlayerMoveSpeedLevelKey,
                PlayerStaminaLevelKey,
                TrapDamageLevelKey,
                ElectricTrapDurabilityLevelKey,
                ElectricTrapDamageLevelKey,
                MeleeDamageSkillLevelKey,
                MeleeSpeedSkillLevelKey,
                FirearmDamageSkillLevelKey,
                FirearmRecoilSkillLevelKey,
                FirearmReloadSkillLevelKey,
                FirearmMagSkillLevelKey,
                PistolDamageSkillLevelKey,
                PistolReloadSkillLevelKey,
                PistolMagRecoilSkillLevelKey,
                RifleDamageSkillLevelKey,
                RifleRecoilSkillLevelKey,
                RifleMagReloadSkillLevelKey,
                HeadshotMasteryLevelKey,
                InfinityMeleeRangeKey,
                InfinityMeleeDamageKey,
                InfinityMedkitHealKey,
                MedkitHealLevelKey,
                MedkitSpeedLevelKey,
                MedkitCapacityDropLevelKey,
                CheatGodModeKey,
                CheatDebugModeKey,
                CheatUnlockInfinityKey
            };

            for (int i = 0; i < keysToDelete.Length; i++)
                PlayerPrefs.DeleteKey(keysToDelete[i]);

            PlayerPrefs.Save();
            CharacterCustomizationProgression.ResetToDefaults();
            OnCheatsChanged?.Invoke();
            OnProgressionChanged?.Invoke();
        }
    }
}
