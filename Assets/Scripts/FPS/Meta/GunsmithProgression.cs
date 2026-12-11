using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FPS.Systems
{
    public enum GunsmithWeaponId
    {
        Bat = 0,
        Pistol = 1,
        Rifle = 2,
        Katana = 3,
        NovaShotgun = 4,
        SawedOff = 5,
        Revolver = 6
    }

    public enum AttachmentSlotType
    {
        BatHead = 0,
        BatGrip = 1,
        Muzzle = 2,
        Magazine = 3,
        Optic = 4,
        KatanaBlade = 5,
        KatanaGrip = 6
    }

    [Serializable]
    public class GunsmithAttachmentDef
    {
        public string id;
        public GunsmithWeaponId weapon;
        public AttachmentSlotType slot;
        public string displayName;
        public string shortBonusText;
        public int skillPointCost;
        public bool isDefaultBase;

        // Modyfikatory statystyk
        public float damageBonus;
        public float attackSpeedBonusPct;    // np. +15% szybkości zamachu / szybkostrzelności
        public int magazineBonus;            // np. +5 / +15 nabojów
        public float reloadTimeBonusPct;     // ujemny = szybsze przeładowanie, dodatni = wolniejsze
        public float recoilBonusPct;         // ujemny = mniejszy odrzut (lepsza kontrola)
        public float spreadBonusPct;         // ujemny = mniejszy rozrzut
        public float knockbackBonusPct;      // dodatkowy odrzut pałki
        public float meleeStunBonus;         // np. 0.10 = +10% ogłuszenia
        public bool isSuppressed;            // wyciszony strzał + mniejszy błysk
    }

    public struct GunsmithWeaponComputedStats
    {
        public float damage;
        public int pelletCount;
        public float attackSpeedOrFireRate;
        public int magazineCapacity;
        public float reloadTime;
        public float recoilMultiplier;
        public float spreadMultiplier;
        public float baseSpreadDegrees;
        public float effectiveSpreadDegrees;
        public float knockbackMultiplier;
        public float meleeStunBonus;
        public bool isSuppressed;

        public float TotalCloseRangeDamage => damage * Mathf.Max(1, pelletCount);
    }

    /// <summary>
    /// Trwały system progresji i konfiguracji Rusznikarza (Gunsmith / Workshop).
    /// Współdzieli pulę punktów umiejętności z PlayerProgression.SkillPoints i zapisuje stan odblokowania
    /// oraz zamontowanych dodatków w JSON (Application.persistentDataPath/gunsmith_loadout.json) + PlayerPrefs.
    /// </summary>
    public static class GunsmithProgression
    {
        [Serializable]
        private class SaveModel
        {
            public List<string> unlockedIds = new List<string>();
            public List<EquippedEntry> equipped = new List<EquippedEntry>();
        }

        [Serializable]
        private class EquippedEntry
        {
            public int weapon;
            public int slot;
            public string attachmentId;
        }

        private const string FallbackPrefsKey = "FPS_Gunsmith_SaveJson_v1";
        private const string StartingWeaponPrefsKey = "FPS_Gunsmith_StartingWeapon_v1";
        private static string SaveFilePath => Path.Combine(Application.persistentDataPath, "gunsmith_loadout.json");

        public static GunsmithWeaponId StartingWeapon
        {
            get
            {
                int val = PlayerPrefs.GetInt(StartingWeaponPrefsKey, (int)GunsmithWeaponId.Bat);
                if (val < 0 || val > (int)GunsmithWeaponId.Revolver)
                    return GunsmithWeaponId.Bat;
                return (GunsmithWeaponId)val;
            }
        }

        public static void SetStartingWeapon(GunsmithWeaponId weapon)
        {
            PlayerPrefs.SetInt(StartingWeaponPrefsKey, (int)weapon);
            PlayerPrefs.Save();
            OnGunsmithChanged?.Invoke();
        }

        public static bool HasSharpBatAttachment()
        {
            string headId = GetEquippedAttachmentId(GunsmithWeaponId.Bat, AttachmentSlotType.BatHead);
            return headId == "bat_head_spikes" || headId == "bat_head_barbed";
        }

        private static readonly List<GunsmithAttachmentDef> s_catalog = new List<GunsmithAttachmentDef>();
        private static readonly HashSet<string> s_unlocked = new HashSet<string>();
        private static readonly Dictionary<(GunsmithWeaponId, AttachmentSlotType), string> s_equipped = new Dictionary<(GunsmithWeaponId, AttachmentSlotType), string>();
        private static bool s_initialized;

        public static event Action OnGunsmithChanged;

        private static void EnsureInitialized()
        {
            if (s_initialized)
                return;

            s_initialized = true;
            BuildCatalog();
            Load();
        }

        private static void BuildCatalog()
        {
            s_catalog.Clear();

            // ==================== PAŁKA ====================
            // Głowica / obuch
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_head_none", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatHead,
                displayName = "Bez dodatków (baza)", shortBonusText = "Czysty drewniany kij",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_head_spikes", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatHead,
                displayName = "Kolce", shortBonusText = "+10 DMG  |  +30% odrzutu",
                skillPointCost = 2, damageBonus = 10f, knockbackBonusPct = 30f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_head_barbed", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatHead,
                displayName = "Kolczuga / drut kolczasty", shortBonusText = "+14 DMG  |  +10% ogłuszenia",
                skillPointCost = 3, damageBonus = 14f, meleeStunBonus = 0.10f
            });

            // Uchwyt pałki
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_grip_none", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatGrip,
                displayName = "Standardowy (baza)", shortBonusText = "Podstawowy uchwyt",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_grip_sport", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatGrip,
                displayName = "Owijka sportowa", shortBonusText = "+14% szybkości zamachu",
                skillPointCost = 1, attackSpeedBonusPct = 14f, recoilBonusPct = -10f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "bat_grip_tactical", weapon = GunsmithWeaponId.Bat, slot = AttachmentSlotType.BatGrip,
                displayName = "Wyważony chwyt taktyczny", shortBonusText = "+24% szybkości zamachu  |  -20% odrzutu",
                skillPointCost = 2, attackSpeedBonusPct = 24f, recoilBonusPct = -20f
            });

            // ==================== PISTOLET ====================
            // Lufa / wylot
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_muzzle_none", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Muzzle,
                displayName = "Brak (baza)", shortBonusText = "Standardowa lufa",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_muzzle_suppressor", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Muzzle,
                displayName = "Tłumik", shortBonusText = "Wycisza strzał  |  -25% odrzutu  |  -25% rozrzutu",
                skillPointCost = 2, recoilBonusPct = -25f, spreadBonusPct = -25f, isSuppressed = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_muzzle_comp", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Muzzle,
                displayName = "Kompensator", shortBonusText = "-40% odrzutu  |  -15% rozrzutu  |  +4 DMG",
                skillPointCost = 2, damageBonus = 4f, recoilBonusPct = -40f, spreadBonusPct = -15f
            });

            // Magazynek pistoletu
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_mag_none", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Magazine,
                displayName = "Standardowy (baza)", shortBonusText = "Podstawowy magazynek",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_mag_extended", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Magazine,
                displayName = "Powiększony magazynek", shortBonusText = "+5 nabojów  |  +15% czasu przeładowania",
                skillPointCost = 2, magazineBonus = 5, reloadTimeBonusPct = 15f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_mag_fast", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Magazine,
                displayName = "Szybki magazynek", shortBonusText = "-28% czasu przeładowania  |  -10% odrzutu",
                skillPointCost = 2, reloadTimeBonusPct = -28f, recoilBonusPct = -10f
            });

            // Celownik pistoletu
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_optic_none", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Optic,
                displayName = "Muszka i szczerbinka", shortBonusText = "Celownik mechaniczny",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_optic_reddot", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Optic,
                displayName = "Kolimator (Red Dot)", shortBonusText = "+6 DMG  |  -20% rozrzutu  |  -10% odrzutu",
                skillPointCost = 1, damageBonus = 6f, spreadBonusPct = -20f, recoilBonusPct = -10f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "pistol_optic_laser", weapon = GunsmithWeaponId.Pistol, slot = AttachmentSlotType.Optic,
                displayName = "Celownik laserowy", shortBonusText = "+12% szybkostrzelności  |  -32% rozrzutu",
                skillPointCost = 2, attackSpeedBonusPct = 12f, spreadBonusPct = -32f
            });

            // ==================== KARABIN ====================
            // Lufa / wylot
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_muzzle_none", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Muzzle,
                displayName = "Brak (baza)", shortBonusText = "Standardowa lufa",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_muzzle_suppressor", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Muzzle,
                displayName = "Tłumik", shortBonusText = "Wycisza strzał i błysk  |  -22% odrzutu  |  -20% rozrzutu",
                skillPointCost = 3, recoilBonusPct = -22f, spreadBonusPct = -20f, isSuppressed = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_muzzle_brake", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Muzzle,
                displayName = "Hamulec wylotowy", shortBonusText = "-42% odrzutu  |  -18% rozrzutu  |  +5 DMG",
                skillPointCost = 2, damageBonus = 5f, recoilBonusPct = -42f, spreadBonusPct = -18f
            });

            // Magazynek karabinu
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_mag_none", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Magazine,
                displayName = "Standardowy (baza)", shortBonusText = "Podstawowy magazynek",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_mag_drum", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Magazine,
                displayName = "Magazynek bębnowy", shortBonusText = "+15 nabojów  |  +18% czasu przeładowania",
                skillPointCost = 3, magazineBonus = 15, reloadTimeBonusPct = 18f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_mag_tactical", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Magazine,
                displayName = "Magazynek taktyczny", shortBonusText = "-28% czasu przeładowania  |  -12% odrzutu",
                skillPointCost = 2, reloadTimeBonusPct = -28f, recoilBonusPct = -12f
            });

            // Celownik karabinu
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_optic_none", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Optic,
                displayName = "Mechaniczny (baza)", shortBonusText = "Celownik standardowy",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_optic_holo", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Optic,
                displayName = "Kolimator holograficzny", shortBonusText = "+7 DMG  |  -18% odrzutu  |  -20% rozrzutu",
                skillPointCost = 2, damageBonus = 7f, recoilBonusPct = -18f, spreadBonusPct = -20f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "rifle_optic_scope", weapon = GunsmithWeaponId.Rifle, slot = AttachmentSlotType.Optic,
                displayName = "Luneta 2x/4x", shortBonusText = "+12 DMG  |  -35% rozrzutu  |  -15% odrzutu",
                skillPointCost = 3, damageBonus = 12f, spreadBonusPct = -35f, recoilBonusPct = -15f
            });

            // ==================== KATANA ====================
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_blade_none", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaBlade,
                displayName = "Klasyczna stal (baza)", shortBonusText = "Ostre, wyważone ostrze katany",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_blade_serrated", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaBlade,
                displayName = "Ząbkowany grzbiet", shortBonusText = "+10 DMG  |  +25% odrzutu",
                skillPointCost = 2, damageBonus = 10f, knockbackBonusPct = 25f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_blade_crimson", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaBlade,
                displayName = "Hartowane szkarłatne ostrze", shortBonusText = "+16 DMG  |  +12% ogłuszenia",
                skillPointCost = 3, damageBonus = 16f, meleeStunBonus = 0.12f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_grip_none", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaGrip,
                displayName = "Standardowa tsuka (baza)", shortBonusText = "Klasyczna rękojeść",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_grip_silk", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaGrip,
                displayName = "Jedwabny oplot tsuka", shortBonusText = "+16% szybkości cięcia",
                skillPointCost = 1, attackSpeedBonusPct = 16f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "katana_grip_carbon", weapon = GunsmithWeaponId.Katana, slot = AttachmentSlotType.KatanaGrip,
                displayName = "Karbonowy chwyt taktyczny", shortBonusText = "+26% szybkości cięcia  |  +6 DMG",
                skillPointCost = 2, attackSpeedBonusPct = 26f, damageBonus = 6f
            });

            // ==================== STRZELBA BOJOWA (NOVA) ====================
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_muzzle_none", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Muzzle,
                displayName = "Standardowa lufa (baza)", shortBonusText = "Klasyczna pompa Nova",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_muzzle_choke", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Muzzle,
                displayName = "Czok precyzyjny", shortBonusText = "-22% rozrzutu śrutu",
                skillPointCost = 2, spreadBonusPct = -22f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_muzzle_brake", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Muzzle,
                displayName = "Hamulec wylotowy", shortBonusText = "+3 DMG/śrut  |  -18% odrzutu",
                skillPointCost = 3, damageBonus = 3f, recoilBonusPct = -18f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_mag_none", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Magazine,
                displayName = "Tuba standardowa (8 nab.)", shortBonusText = "Ładowanie po 1 naboju",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_mag_extended", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Magazine,
                displayName = "Powiększona tuba (+2 nab.)", shortBonusText = "+2 naboje w tubie (10 nab.)",
                skillPointCost = 2, magazineBonus = 2
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_mag_fastloader", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Magazine,
                displayName = "Szybki podajnik sportowy", shortBonusText = "-24% czasu ładowania naboju",
                skillPointCost = 3, reloadTimeBonusPct = -24f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_optic_none", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Optic,
                displayName = "Muszka światłowodowa (baza)", shortBonusText = "Standardowe przyrządy",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_optic_reddot", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Optic,
                displayName = "Kolimator taktyczny", shortBonusText = "-15% rozrzutu  |  -10% odrzutu",
                skillPointCost = 2, spreadBonusPct = -15f, recoilBonusPct = -10f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "nova_optic_holo", weapon = GunsmithWeaponId.NovaShotgun, slot = AttachmentSlotType.Optic,
                displayName = "Celownik holograficzny", shortBonusText = "+2 DMG/śrut  |  -20% rozrzutu  |  -14% odrzutu",
                skillPointCost = 3, damageBonus = 2f, spreadBonusPct = -20f, recoilBonusPct = -14f
            });

            // ==================== OBRZYN (SAWED-OFF) ====================
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_muzzle_none", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Muzzle,
                displayName = "Ucięta lufa (baza)", shortBonusText = "Brutalny cios na bliski dystans",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_muzzle_breacher", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Muzzle,
                displayName = "Korona szturmowa", shortBonusText = "+4 DMG/śrut  |  -10% rozrzutu",
                skillPointCost = 2, damageBonus = 4f, spreadBonusPct = -10f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_muzzle_comp", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Muzzle,
                displayName = "Kompensator ciężki", shortBonusText = "-25% odrzutu  |  +2 DMG/śrut",
                skillPointCost = 3, recoilBonusPct = -25f, damageBonus = 2f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_mag_none", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Magazine,
                displayName = "Krótka tuba (5 nab.)", shortBonusText = "Ładowanie po 1 naboju (0.8s)",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_mag_shells", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Magazine,
                displayName = "Ładownica boczna", shortBonusText = "-28% czasu ładowania naboju",
                skillPointCost = 2, reloadTimeBonusPct = -28f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_mag_extended", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Magazine,
                displayName = "Przedłużona tuba (+2 nab.)", shortBonusText = "+2 naboje (7)  |  -10% ładowania",
                skillPointCost = 3, magazineBonus = 2, reloadTimeBonusPct = -10f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_optic_none", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Optic,
                displayName = "Ucięty chwyt (baza)", shortBonusText = "Maksymalna poręczność",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_optic_grip", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Optic,
                displayName = "Chwyt taktyczny + muszka", shortBonusText = "-22% odrzutu  |  -14% rozrzutu",
                skillPointCost = 2, recoilBonusPct = -22f, spreadBonusPct = -14f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "sawed_optic_laser", weapon = GunsmithWeaponId.SawedOff, slot = AttachmentSlotType.Optic,
                displayName = "Moduł laserowy CQB", shortBonusText = "+14% szybkostrzelności  |  -22% rozrzutu  |  -12% odrzutu",
                skillPointCost = 3, attackSpeedBonusPct = 14f, spreadBonusPct = -22f, recoilBonusPct = -12f
            });

            // ==================== REWOLWER (6 NABOJÓW) ====================
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_muzzle_none", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Muzzle,
                displayName = "Standardowa lufa (baza)", shortBonusText = "Klasyczny rewolwer 6-strzałowy",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_muzzle_longbarrel", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Muzzle,
                displayName = "Długa lufa precyzyjna", shortBonusText = "+12 DMG  |  -24% rozrzutu",
                skillPointCost = 2, damageBonus = 12f, spreadBonusPct = -24f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_muzzle_comp", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Muzzle,
                displayName = "Kompensator ciężki", shortBonusText = "-38% odrzutu  |  +6 DMG",
                skillPointCost = 3, damageBonus = 6f, recoilBonusPct = -38f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_mag_none", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Magazine,
                displayName = "Bębenek 6-strzałowy (baza)", shortBonusText = "Dokładnie 6 nabojów w bębenku",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_mag_speedloader", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Magazine,
                displayName = "Szybkoładowacz (Speedloader)", shortBonusText = "-32% czasu przeładowania (6 nab.)",
                skillPointCost = 2, reloadTimeBonusPct = -32f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_mag_heavy", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Magazine,
                displayName = "Wzmocnione komory .44", shortBonusText = "+10 DMG  |  -12% odrzutu (6 nab.)",
                skillPointCost = 3, damageBonus = 10f, recoilBonusPct = -12f
            });

            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_optic_none", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Optic,
                displayName = "Muszka rampowa (baza)", shortBonusText = "Klasyczne przyrządy mechaniczne",
                skillPointCost = 0, isDefaultBase = true
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_optic_reflex", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Optic,
                displayName = "Celownik refleksyjny", shortBonusText = "+8 DMG  |  -26% rozrzutu",
                skillPointCost = 2, damageBonus = 8f, spreadBonusPct = -26f
            });
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = "revolver_optic_scope", weapon = GunsmithWeaponId.Revolver, slot = AttachmentSlotType.Optic,
                displayName = "Luneta rewolwerowa 2x", shortBonusText = "+10 DMG  |  -30% rozrzutu  |  -15% odrzutu",
                skillPointCost = 3, damageBonus = 10f, spreadBonusPct = -30f, recoilBonusPct = -15f
            });

            AddExtraAttachmentsBatch();
        }

        private static void AddExtra(GunsmithWeaponId weapon, AttachmentSlotType slot, string id, string name, string text, int cost,
            float dmg = 0f, float atkSpd = 0f, int mag = 0, float reload = 0f, float recoil = 0f, float spread = 0f, float knock = 0f, float stun = 0f)
        {
            s_catalog.Add(new GunsmithAttachmentDef
            {
                id = id, weapon = weapon, slot = slot, displayName = name, shortBonusText = text, skillPointCost = cost,
                damageBonus = dmg, attackSpeedBonusPct = atkSpd, magazineBonus = mag, reloadTimeBonusPct = reload,
                recoilBonusPct = recoil, spreadBonusPct = spread, knockbackBonusPct = knock, meleeStunBonus = stun
            });
        }

        /// <summary>Dodatkowe 2 dodatki w KAŻDEJ zakładce każdej z 7 broni (wizualizacja 3D: AttachmentProceduralVisuals).</summary>
        private static void AddExtraAttachmentsBatch()
        {
            const GunsmithWeaponId Bat = GunsmithWeaponId.Bat, Kat = GunsmithWeaponId.Katana, Pis = GunsmithWeaponId.Pistol,
                Rif = GunsmithWeaponId.Rifle, Nov = GunsmithWeaponId.NovaShotgun, Saw = GunsmithWeaponId.SawedOff, Rev = GunsmithWeaponId.Revolver;

            // Pałka
            AddExtra(Bat, AttachmentSlotType.BatHead, "bat_head_nails", "Gwoździe ciesielskie", "+7 DMG  |  +15% odrzutu", 2, dmg: 7f, knock: 15f);
            AddExtra(Bat, AttachmentSlotType.BatHead, "bat_head_steelcap", "Stalowa nasadka", "+12 DMG  |  +6% ogłuszenia  |  -8% szybkości", 3, dmg: 12f, atkSpd: -8f, stun: 0.06f);
            AddExtra(Bat, AttachmentSlotType.BatGrip, "bat_grip_leather", "Skórzana owijka", "+10% szybkości zamachu  |  +4 DMG", 1, dmg: 4f, atkSpd: 10f);
            AddExtra(Bat, AttachmentSlotType.BatGrip, "bat_grip_weighted", "Obciążony koniec", "+8 DMG  |  +20% odrzutu  |  -6% szybkości", 2, dmg: 8f, atkSpd: -6f, knock: 20f);

            // Katana
            AddExtra(Kat, AttachmentSlotType.KatanaBlade, "katana_blade_dual", "Podwójnie hartowane ostrze", "+12 DMG  |  +8% szybkości cięcia", 3, dmg: 12f, atkSpd: 8f);
            AddExtra(Kat, AttachmentSlotType.KatanaBlade, "katana_blade_frost", "Lodowa stal", "+9 DMG  |  +15% ogłuszenia", 3, dmg: 9f, stun: 0.15f);
            AddExtra(Kat, AttachmentSlotType.KatanaGrip, "katana_grip_leather", "Skórzany oplot", "+12% szybkości cięcia  |  +3 DMG", 1, dmg: 3f, atkSpd: 12f);
            AddExtra(Kat, AttachmentSlotType.KatanaGrip, "katana_grip_pommel", "Stalowa głowica tsuka", "+7 DMG  |  +20% odrzutu", 2, dmg: 7f, knock: 20f);

            // Pistolet
            AddExtra(Pis, AttachmentSlotType.Muzzle, "pistol_muzzle_flashhider", "Płomieniochron", "-18% odrzutu  |  -10% rozrzutu", 1, recoil: -18f, spread: -10f);
            AddExtra(Pis, AttachmentSlotType.Muzzle, "pistol_muzzle_ported", "Lufa z portami", "-30% odrzutu  |  +2 DMG", 2, dmg: 2f, recoil: -30f);
            AddExtra(Pis, AttachmentSlotType.Magazine, "pistol_mag_double", "Magazynek dwurzędowy", "+3 naboje  |  +8% czasu przeładowania", 2, mag: 3, reload: 8f);
            AddExtra(Pis, AttachmentSlotType.Magazine, "pistol_mag_quickdraw", "Magazynek Quickdraw", "-18% czasu przeładowania  |  +2 naboje", 2, mag: 2, reload: -18f);
            AddExtra(Pis, AttachmentSlotType.Optic, "pistol_optic_irons", "Wysokie szczerbinki", "-14% rozrzutu", 1, spread: -14f);
            AddExtra(Pis, AttachmentSlotType.Optic, "pistol_optic_micro", "Mikro kolimator", "+4 DMG  |  -18% rozrzutu  |  +6% szybkostrzelności", 2, dmg: 4f, atkSpd: 6f, spread: -18f);

            // Karabin
            AddExtra(Rif, AttachmentSlotType.Muzzle, "rifle_muzzle_flashhider", "Płomieniochron karabinowy", "-20% odrzutu  |  -10% rozrzutu", 2, recoil: -20f, spread: -10f);
            AddExtra(Rif, AttachmentSlotType.Muzzle, "rifle_muzzle_slotted", "Nasadka szczelinowa", "-35% odrzutu  |  +3 DMG", 3, dmg: 3f, recoil: -35f);
            AddExtra(Rif, AttachmentSlotType.Magazine, "rifle_mag_extended", "Powiększony magazynek (+10)", "+10 nabojów  |  +10% czasu przeładowania", 2, mag: 10, reload: 10f);
            AddExtra(Rif, AttachmentSlotType.Magazine, "rifle_mag_quickpull", "Magazynek z pętlą", "-20% czasu przeładowania  |  +2 naboje", 2, mag: 2, reload: -20f);
            AddExtra(Rif, AttachmentSlotType.Optic, "rifle_optic_reddot", "Kolimator Red Dot", "+4 DMG  |  -14% rozrzutu  |  -8% odrzutu", 1, dmg: 4f, recoil: -8f, spread: -14f);
            AddExtra(Rif, AttachmentSlotType.Optic, "rifle_optic_acog", "Celownik ACOG 4x", "+9 DMG  |  -30% rozrzutu", 3, dmg: 9f, spread: -30f);

            // Strzelba Nova
            AddExtra(Nov, AttachmentSlotType.Muzzle, "nova_muzzle_wide", "Rozproszony czok", "+4 DMG/śrut  |  +18% rozrzutu", 2, dmg: 4f, spread: 18f);
            AddExtra(Nov, AttachmentSlotType.Muzzle, "nova_muzzle_shroud", "Osłona lufy", "-12% odrzutu  |  -8% rozrzutu", 1, recoil: -12f, spread: -8f);
            AddExtra(Nov, AttachmentSlotType.Magazine, "nova_mag_sidesaddle", "Sidesaddle (nabojnica boczna)", "-12% czasu ładowania  |  +1 nabój", 2, mag: 1, reload: -12f);
            AddExtra(Nov, AttachmentSlotType.Magazine, "nova_mag_tube10", "Tuba 12-nabojowa", "+4 naboje  |  +10% czasu ładowania", 3, mag: 4, reload: 10f);
            AddExtra(Nov, AttachmentSlotType.Optic, "nova_optic_ghost", "Ghost ring", "-18% rozrzutu", 1, spread: -18f);
            AddExtra(Nov, AttachmentSlotType.Optic, "nova_optic_laser", "Laser celowniczy", "-16% rozrzutu  |  +8% szybkostrzelności", 2, atkSpd: 8f, spread: -16f);

            // Obrzyn
            AddExtra(Saw, AttachmentSlotType.Muzzle, "sawed_muzzle_flare", "Nasadka błyskowa", "+3 DMG/śrut  |  -12% odrzutu", 2, dmg: 3f, recoil: -12f);
            AddExtra(Saw, AttachmentSlotType.Muzzle, "sawed_muzzle_spread", "Rozpraszacz śrutu", "+5 DMG/śrut  |  +18% rozrzutu", 2, dmg: 5f, spread: 18f);
            AddExtra(Saw, AttachmentSlotType.Magazine, "sawed_mag_bandolier", "Pas na naboje", "-20% czasu ładowania  |  +1 nabój", 2, mag: 1, reload: -20f);
            AddExtra(Saw, AttachmentSlotType.Magazine, "sawed_mag_speedcarrier", "Karuzelowy podajnik", "-34% czasu ładowania", 3, reload: -34f);
            AddExtra(Saw, AttachmentSlotType.Optic, "sawed_optic_bead", "Mosiężna muszka", "-12% rozrzutu", 1, spread: -12f);
            AddExtra(Saw, AttachmentSlotType.Optic, "sawed_optic_flashlight", "Latarka taktyczna", "-10% rozrzutu  |  +6% szybkostrzelności", 2, atkSpd: 6f, spread: -10f);

            // Rewolwer
            AddExtra(Rev, AttachmentSlotType.Muzzle, "revolver_muzzle_snub", "Krótka lufa szybkiego dobycia", "+14% szybkostrzelności  |  +10% rozrzutu", 2, atkSpd: 14f, spread: 10f);
            AddExtra(Rev, AttachmentSlotType.Muzzle, "revolver_muzzle_ported", "Lufa z portami", "-30% odrzutu  |  +3 DMG", 2, dmg: 3f, recoil: -30f);
            AddExtra(Rev, AttachmentSlotType.Magazine, "revolver_mag_moonclip", "Moon clip", "-24% czasu przeładowania", 2, reload: -24f);
            AddExtra(Rev, AttachmentSlotType.Magazine, "revolver_mag_match", "Komory dopasowane (Match)", "+6 DMG  |  -10% rozrzutu", 3, dmg: 6f, spread: -10f);
            AddExtra(Rev, AttachmentSlotType.Optic, "revolver_optic_laser", "Laser rewolwerowy", "-20% rozrzutu  |  +8% szybkostrzelności", 2, atkSpd: 8f, spread: -20f);
            AddExtra(Rev, AttachmentSlotType.Optic, "revolver_optic_irons", "Regulowane szczerbinki", "-15% rozrzutu  |  +3 DMG", 1, dmg: 3f, spread: -15f);
        }

        public static AttachmentSlotType[] GetSlotsForWeapon(GunsmithWeaponId weapon)
        {
            if (weapon == GunsmithWeaponId.Bat)
                return new[] { AttachmentSlotType.BatHead, AttachmentSlotType.BatGrip };
            if (weapon == GunsmithWeaponId.Katana)
                return new[] { AttachmentSlotType.KatanaBlade, AttachmentSlotType.KatanaGrip };

            return new[] { AttachmentSlotType.Muzzle, AttachmentSlotType.Magazine, AttachmentSlotType.Optic };
        }

        public static string GetSlotDisplayName(AttachmentSlotType slot)
        {
            switch (slot)
            {
                case AttachmentSlotType.BatHead:     return "GŁOWICA / OBUCH";
                case AttachmentSlotType.BatGrip:     return "UCHWYT";
                case AttachmentSlotType.KatanaBlade: return "OSTRZE";
                case AttachmentSlotType.KatanaGrip:  return "RĘKOJEŚĆ (TSUKA)";
                case AttachmentSlotType.Muzzle:      return "LUFA / WYLOT";
                case AttachmentSlotType.Magazine:    return "MAGAZYNEK";
                case AttachmentSlotType.Optic:       return "CELOWNIK";
                default:                             return slot.ToString();
            }
        }

        public static List<GunsmithAttachmentDef> GetAttachments(GunsmithWeaponId weapon, AttachmentSlotType slot)
        {
            EnsureInitialized();
            List<GunsmithAttachmentDef> result = new List<GunsmithAttachmentDef>();
            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].weapon == weapon && s_catalog[i].slot == slot)
                    result.Add(s_catalog[i]);
            }
            return result;
        }

        public static GunsmithAttachmentDef FindById(string id)
        {
            EnsureInitialized();
            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].id == id)
                    return s_catalog[i];
            }
            return null;
        }

        public static bool IsUnlocked(string attachmentId)
        {
            EnsureInitialized();
            GunsmithAttachmentDef def = FindById(attachmentId);
            if (def == null) return false;
            return def.isDefaultBase || s_unlocked.Contains(attachmentId);
        }

        public static string GetEquippedAttachmentId(GunsmithWeaponId weapon, AttachmentSlotType slot)
        {
            EnsureInitialized();
            if (s_equipped.TryGetValue((weapon, slot), out string id) && !string.IsNullOrEmpty(id))
                return id;

            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].weapon == weapon && s_catalog[i].slot == slot && s_catalog[i].isDefaultBase)
                    return s_catalog[i].id;
            }
            return string.Empty;
        }

        public static bool IsEquipped(string attachmentId)
        {
            EnsureInitialized();
            GunsmithAttachmentDef def = FindById(attachmentId);
            if (def == null) return false;
            return GetEquippedAttachmentId(def.weapon, def.slot) == attachmentId;
        }

        public static bool TryUnlockAttachment(string attachmentId)
        {
            EnsureInitialized();
            GunsmithAttachmentDef def = FindById(attachmentId);
            if (def == null || IsUnlocked(attachmentId))
                return false;

            if (!PlayerProgression.TrySpendSkillPoints(def.skillPointCost))
                return false;

            s_unlocked.Add(attachmentId);
            s_equipped[(def.weapon, def.slot)] = attachmentId; // Automatycznie montujemy nowo odblokowaną część
            Save();
            OnGunsmithChanged?.Invoke();
            return true;
        }

        public static bool TryEquipAttachment(string attachmentId)
        {
            EnsureInitialized();
            GunsmithAttachmentDef def = FindById(attachmentId);
            if (def == null || !IsUnlocked(attachmentId))
                return false;

            s_equipped[(def.weapon, def.slot)] = attachmentId;
            Save();
            OnGunsmithChanged?.Invoke();
            return true;
        }

        public static HashSet<string> GetEquippedIdsForWeapon(GunsmithWeaponId weapon, string previewOverrideId = null)
        {
            EnsureInitialized();
            HashSet<string> ids = new HashSet<string>();
            AttachmentSlotType[] slots = GetSlotsForWeapon(weapon);
            GunsmithAttachmentDef overrideDef = !string.IsNullOrEmpty(previewOverrideId) ? FindById(previewOverrideId) : null;

            for (int i = 0; i < slots.Length; i++)
            {
                if (overrideDef != null && overrideDef.weapon == weapon && overrideDef.slot == slots[i])
                    ids.Add(overrideDef.id);
                else
                    ids.Add(GetEquippedAttachmentId(weapon, slots[i]));
            }
            return ids;
        }

        public static GunsmithWeaponComputedStats ComputeWeaponStats(
            GunsmithWeaponId weapon,
            string previewOverrideId = null,
            bool includeSkillTree = false,
            bool ignoreGunsmithAttachments = false,
            HashSet<string> customAttachmentIdsOverride = null)
        {
            EnsureInitialized();
            GunsmithWeaponComputedStats stats = GetBaseStats(weapon);

            HashSet<string> activeIds = customAttachmentIdsOverride != null
                ? customAttachmentIdsOverride
                : (ignoreGunsmithAttachments ? null : GetEquippedIdsForWeapon(weapon, previewOverrideId));
            float speedBonusPct = 0f;
            float reloadBonusPct = 0f;
            float recoilBonusPct = 0f;
            float spreadBonusPct = 0f;
            float knockbackBonusPct = 0f;

            if (activeIds != null)
            {
                foreach (string id in activeIds)
                {
                    GunsmithAttachmentDef def = FindById(id);
                    if (def == null) continue;

                    stats.damage += def.damageBonus;
                    stats.magazineCapacity += def.magazineBonus;
                    speedBonusPct += def.attackSpeedBonusPct;
                    reloadBonusPct += def.reloadTimeBonusPct;
                    recoilBonusPct += def.recoilBonusPct;
                    spreadBonusPct += def.spreadBonusPct;
                    knockbackBonusPct += def.knockbackBonusPct;
                    stats.meleeStunBonus += def.meleeStunBonus;
                    if (def.isSuppressed) stats.isSuppressed = true;
                }
            }

            stats.attackSpeedOrFireRate *= (1f + speedBonusPct / 100f);
            float minReload = (weapon == GunsmithWeaponId.NovaShotgun || weapon == GunsmithWeaponId.SawedOff) ? 0.22f : 0.35f;
            stats.reloadTime = Mathf.Max(minReload, stats.reloadTime * (1f + reloadBonusPct / 100f));
            stats.recoilMultiplier = Mathf.Clamp(1f + recoilBonusPct / 100f, 0.25f, 1.5f);
            stats.spreadMultiplier = Mathf.Clamp(1f + spreadBonusPct / 100f, 0.25f, 1.5f);
            stats.knockbackMultiplier = Mathf.Clamp(1f + knockbackBonusPct / 100f, 0.5f, 2.2f);

            if (includeSkillTree)
            {
                CustomizationComputedBonuses custom = CharacterCustomizationProgression.ComputeActiveBonuses();
                if (weapon == GunsmithWeaponId.Bat || weapon == GunsmithWeaponId.Katana)
                {
                    stats.damage += PlayerProgression.GetMeleeDamageSkillBonus() + PlayerProgression.GetInfinityMeleeDamageBonus() + custom.meleeDamageBonus;
                    stats.attackSpeedOrFireRate *= PlayerProgression.GetMeleeSpeedSkillMultiplier() * custom.meleeSpeedMultiplier;
                    stats.meleeStunBonus += PlayerProgression.GetMeleeStunChanceBonus();
                }
                else if (weapon == GunsmithWeaponId.Rifle || weapon == GunsmithWeaponId.NovaShotgun)
                {
                    stats.damage *= PlayerProgression.GetRifleDamageSkillMultiplier();
                    if (weapon == GunsmithWeaponId.Rifle)
                        stats.magazineCapacity += PlayerProgression.GetRifleMagSkillBonus();
                    stats.reloadTime = Mathf.Max(minReload, stats.reloadTime * PlayerProgression.GetRifleReloadSkillMultiplier() * custom.reloadTimeMultiplier);
                    stats.recoilMultiplier = Mathf.Clamp(stats.recoilMultiplier * PlayerProgression.GetRifleRecoilSkillMultiplier() * custom.recoilMultiplier, 0.20f, 1.5f);
                    stats.spreadMultiplier = Mathf.Clamp(stats.spreadMultiplier * PlayerProgression.GetRifleSpreadSkillMultiplier() * custom.spreadMultiplier, 0.20f, 1.5f);
                }
                else // Pistol, Revolver, SawedOff
                {
                    stats.damage *= PlayerProgression.GetPistolDamageSkillMultiplier();
                    if (weapon == GunsmithWeaponId.Pistol)
                        stats.magazineCapacity += PlayerProgression.GetPistolMagSkillBonus();
                    stats.reloadTime = Mathf.Max(minReload, stats.reloadTime * PlayerProgression.GetPistolReloadSkillMultiplier() * custom.reloadTimeMultiplier);
                    stats.recoilMultiplier = Mathf.Clamp(stats.recoilMultiplier * PlayerProgression.GetPistolRecoilSkillMultiplier() * custom.recoilMultiplier, 0.20f, 1.5f);
                    stats.spreadMultiplier = Mathf.Clamp(stats.spreadMultiplier * PlayerProgression.GetPistolSpreadSkillMultiplier() * custom.spreadMultiplier, 0.20f, 1.5f);
                }
            }

            stats.effectiveSpreadDegrees = stats.baseSpreadDegrees * stats.spreadMultiplier;
            return stats;
        }

        public static GunsmithWeaponComputedStats GetBaseStats(GunsmithWeaponId weapon)
        {
            switch (weapon)
            {
                case GunsmithWeaponId.Bat:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 32f,
                        pelletCount = 1,
                        attackSpeedOrFireRate = 1.82f, // ~1 / 0.55s
                        magazineCapacity = 0,
                        reloadTime = 0f,
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 0f,
                        effectiveSpreadDegrees = 0f,
                        knockbackMultiplier = 1f
                    };

                case GunsmithWeaponId.Katana:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 38f,
                        pelletCount = 1,
                        attackSpeedOrFireRate = 2.05f,
                        magazineCapacity = 0,
                        reloadTime = 0f,
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 0f,
                        effectiveSpreadDegrees = 0f,
                        knockbackMultiplier = 0.78f
                    };

                case GunsmithWeaponId.Pistol:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 25f,
                        pelletCount = 1,
                        attackSpeedOrFireRate = 3.3f,
                        magazineCapacity = 7,
                        reloadTime = 2.50f,
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 0.95f,
                        effectiveSpreadDegrees = 0.95f,
                        knockbackMultiplier = 1f
                    };

                case GunsmithWeaponId.NovaShotgun:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 16f, // x6 śrucin = 96 DMG z bliska
                        pelletCount = 6,
                        attackSpeedOrFireRate = 1.15f,
                        magazineCapacity = 8,
                        reloadTime = 0.80f, // czas ładowania 1 naboju
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 4.2f,
                        effectiveSpreadDegrees = 4.2f,
                        knockbackMultiplier = 1.35f
                    };

                case GunsmithWeaponId.SawedOff:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 21f, // x7 śrucin = 147 DMG z bardzo bliska
                        pelletCount = 7,
                        attackSpeedOrFireRate = 1.35f,
                        magazineCapacity = 5,
                        reloadTime = 0.80f, // czas ładowania 1 naboju
                        recoilMultiplier = 1.25f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 7.2f,
                        effectiveSpreadDegrees = 7.2f,
                        knockbackMultiplier = 1.55f
                    };

                case GunsmithWeaponId.Revolver:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 54f,
                        pelletCount = 1,
                        attackSpeedOrFireRate = 1.95f,
                        magazineCapacity = 6, // klasyczny bębenek na 6 nabojów
                        reloadTime = 2.40f,
                        recoilMultiplier = 1.15f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 0.65f,
                        effectiveSpreadDegrees = 0.65f,
                        knockbackMultiplier = 1.35f
                    };

                default: // Rifle
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 30f,
                        pelletCount = 1,
                        attackSpeedOrFireRate = 8.6f,
                        magazineCapacity = 24,
                        reloadTime = 3.00f,
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 1.20f,
                        effectiveSpreadDegrees = 1.20f,
                        knockbackMultiplier = 1f
                    };
            }
        }

        private static void Load()
        {
            s_unlocked.Clear();
            s_equipped.Clear();

            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].isDefaultBase)
                {
                    s_unlocked.Add(s_catalog[i].id);
                    s_equipped[(s_catalog[i].weapon, s_catalog[i].slot)] = s_catalog[i].id;
                }
            }

            string json = null;
            try
            {
                if (File.Exists(SaveFilePath))
                    json = File.ReadAllText(SaveFilePath);
            }
            catch { }

            if (string.IsNullOrEmpty(json) && PlayerPrefs.HasKey(FallbackPrefsKey))
                json = PlayerPrefs.GetString(FallbackPrefsKey, string.Empty);

            if (string.IsNullOrEmpty(json))
                return;

            try
            {
                SaveModel model = JsonUtility.FromJson<SaveModel>(json);
                if (model != null)
                {
                    if (model.unlockedIds != null)
                    {
                        for (int i = 0; i < model.unlockedIds.Count; i++)
                        {
                            if (FindById(model.unlockedIds[i]) != null)
                                s_unlocked.Add(model.unlockedIds[i]);
                        }
                    }

                    if (model.equipped != null)
                    {
                        for (int i = 0; i < model.equipped.Count; i++)
                        {
                            EquippedEntry e = model.equipped[i];
                            if (!string.IsNullOrEmpty(e.attachmentId) && IsUnlocked(e.attachmentId))
                                s_equipped[((GunsmithWeaponId)e.weapon, (AttachmentSlotType)e.slot)] = e.attachmentId;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GunsmithProgression] Nie udało się wczytać zapisu Rusznikarza: {ex.Message}");
            }
        }

        private static void Save()
        {
            SaveModel model = new SaveModel();
            foreach (string id in s_unlocked)
                model.unlockedIds.Add(id);

            foreach (var kv in s_equipped)
            {
                model.equipped.Add(new EquippedEntry
                {
                    weapon = (int)kv.Key.Item1,
                    slot = (int)kv.Key.Item2,
                    attachmentId = kv.Value
                });
            }

            string json = JsonUtility.ToJson(model, true);
            PlayerPrefs.SetString(FallbackPrefsKey, json);
            PlayerPrefs.Save();

            try
            {
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GunsmithProgression] Błąd zapisu pliku JSON: {ex.Message}");
            }
        }

        /// <summary>
        /// Zeruje wszystkie odblokowane i zamontowane dodatki Rusznikarza do konfiguracji bazowej
        /// oraz usuwa zapisany plik JSON i wpis w PlayerPrefs.
        /// </summary>
        public static void ResetAllProgress()
        {
            EnsureInitialized();
            s_unlocked.Clear();
            s_equipped.Clear();

            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].isDefaultBase)
                {
                    s_unlocked.Add(s_catalog[i].id);
                    s_equipped[(s_catalog[i].weapon, s_catalog[i].slot)] = s_catalog[i].id;
                }
            }

            PlayerPrefs.DeleteKey(FallbackPrefsKey);
            PlayerPrefs.DeleteKey(StartingWeaponPrefsKey);
            PlayerPrefs.Save();

            try
            {
                if (File.Exists(SaveFilePath))
                    File.Delete(SaveFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GunsmithProgression] Nie udało się usunąć pliku zapisu Rusznikarza: {ex.Message}");
            }

            OnGunsmithChanged?.Invoke();
        }
    }
}
