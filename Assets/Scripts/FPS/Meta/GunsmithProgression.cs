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
        Katana = 3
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
                if (val < 0 || val > (int)GunsmithWeaponId.Katana)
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

        public static GunsmithWeaponComputedStats ComputeWeaponStats(GunsmithWeaponId weapon, string previewOverrideId = null, bool includeSkillTree = false)
        {
            EnsureInitialized();
            GunsmithWeaponComputedStats stats = GetBaseStats(weapon);

            HashSet<string> activeIds = GetEquippedIdsForWeapon(weapon, previewOverrideId);
            float speedBonusPct = 0f;
            float reloadBonusPct = 0f;
            float recoilBonusPct = 0f;
            float spreadBonusPct = 0f;
            float knockbackBonusPct = 0f;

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

            stats.attackSpeedOrFireRate *= (1f + speedBonusPct / 100f);
            stats.reloadTime = Mathf.Max(0.35f, stats.reloadTime * (1f + reloadBonusPct / 100f));
            stats.recoilMultiplier = Mathf.Clamp(1f + recoilBonusPct / 100f, 0.25f, 1.5f);
            stats.spreadMultiplier = Mathf.Clamp(1f + spreadBonusPct / 100f, 0.25f, 1.5f);
            stats.knockbackMultiplier = Mathf.Clamp(1f + knockbackBonusPct / 100f, 0.5f, 2.2f);

            if (includeSkillTree)
            {
                if (weapon == GunsmithWeaponId.Bat || weapon == GunsmithWeaponId.Katana)
                {
                    stats.damage += PlayerProgression.GetMeleeDamageSkillBonus() + PlayerProgression.GetInfinityMeleeDamageBonus();
                    stats.attackSpeedOrFireRate *= PlayerProgression.GetMeleeSpeedSkillMultiplier();
                    stats.meleeStunBonus += PlayerProgression.GetMeleeStunChanceBonus();
                }
                else if (weapon == GunsmithWeaponId.Pistol)
                {
                    stats.damage *= PlayerProgression.GetPistolDamageSkillMultiplier();
                    stats.magazineCapacity += PlayerProgression.GetPistolMagSkillBonus();
                    stats.reloadTime = Mathf.Max(0.25f, stats.reloadTime * PlayerProgression.GetPistolReloadSkillMultiplier());
                    stats.recoilMultiplier = Mathf.Clamp(stats.recoilMultiplier * PlayerProgression.GetPistolRecoilSkillMultiplier(), 0.20f, 1.5f);
                    stats.spreadMultiplier = Mathf.Clamp(stats.spreadMultiplier * PlayerProgression.GetPistolSpreadSkillMultiplier(), 0.20f, 1.5f);
                }
                else if (weapon == GunsmithWeaponId.Rifle)
                {
                    stats.damage *= PlayerProgression.GetRifleDamageSkillMultiplier();
                    stats.magazineCapacity += PlayerProgression.GetRifleMagSkillBonus();
                    stats.reloadTime = Mathf.Max(0.25f, stats.reloadTime * PlayerProgression.GetRifleReloadSkillMultiplier());
                    stats.recoilMultiplier = Mathf.Clamp(stats.recoilMultiplier * PlayerProgression.GetRifleRecoilSkillMultiplier(), 0.20f, 1.5f);
                    stats.spreadMultiplier = Mathf.Clamp(stats.spreadMultiplier * PlayerProgression.GetRifleSpreadSkillMultiplier(), 0.20f, 1.5f);
                }
            }

            stats.effectiveSpreadDegrees = stats.baseSpreadDegrees * stats.spreadMultiplier;
            return stats;
        }

        private static GunsmithWeaponComputedStats GetBaseStats(GunsmithWeaponId weapon)
        {
            switch (weapon)
            {
                case GunsmithWeaponId.Bat:
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 32f,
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
                        attackSpeedOrFireRate = 4.0f,
                        magazineCapacity = 7,
                        reloadTime = 1.5f,
                        recoilMultiplier = 1f,
                        spreadMultiplier = 1f,
                        baseSpreadDegrees = 0.95f,
                        effectiveSpreadDegrees = 0.95f,
                        knockbackMultiplier = 1f
                    };

                default: // Rifle
                    return new GunsmithWeaponComputedStats
                    {
                        damage = 30f,
                        attackSpeedOrFireRate = 7.5f,
                        magazineCapacity = 24,
                        reloadTime = 2.0f,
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
