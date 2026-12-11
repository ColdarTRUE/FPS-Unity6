using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    public enum CustomizationSlot
    {
        Hat = 0,
        Torso = 1,
        Pants = 2,
        Boots = 3,
        Gloves = 4
    }

    [Serializable]
    public class CustomizationItemDef
    {
        public string id;
        public CustomizationSlot slot;
        public string displayName;
        public string bonusDescription;
        public int skillPointCost;
        public bool isDefault;

        // Bonusy do rozgrywki
        public float bonusMaxHp;
        public float damageReductionPct;    // np. 0.12 = -12% otrzymywanych obrażeń
        public float moveSpeedBonusPct;     // np. 0.10 = +10% prędkości ruchu
        public float jumpHeightBonusPct;    // np. 0.22 = +22% wysokości skoku
        public float staminaCostBonusPct;   // np. -0.15 = -15% kosztu kondycji
        public float xpBonusPct;            // np. 0.08 = +8% zdobywanego XP
        public float recoilBonusPct;        // np. -0.10 = -10% odrzutu
        public float spreadBonusPct;        // np. -0.08 = -8% rozrzutu
        public float reloadTimeBonusPct;    // np. -0.14 = -14% czasu przeładowania
        public float meleeDamageBonus;      // np. +8 DMG broni białej
        public float meleeSpeedBonusPct;    // np. +12% szybkości zamachu
        public float ammoFindBonusPct;      // np. 0.15 = +15% znajdowanej amunicji
        public int bonusMedkitCapacity;     // np. +1 maks. apteczka
    }

    public struct CustomizationComputedBonuses
    {
        public float bonusMaxHp;
        public float damageReductionPct;
        public float moveSpeedMultiplier;
        public float jumpHeightMultiplier;
        public float staminaCostMultiplier;
        public float xpMultiplier;
        public float recoilMultiplier;
        public float spreadMultiplier;
        public float reloadTimeMultiplier;
        public float meleeDamageBonus;
        public float meleeSpeedMultiplier;
        public float ammoFindMultiplier;
        public int bonusMedkitCapacity;
    }

    /// <summary>
    /// Trwały system Customizacji Postaci (5 kategorii: Czapki, Tułów, Spodnie, Buty, Rękawiczki — po 3 warianty).
    /// Warianty bazowe są odblokowane od startu; warianty 2 i 3 odblokowuje się za Punkty Umiejętności (PlayerProgression.SkillPoints).
    /// </summary>
    public static class CharacterCustomizationProgression
    {
        private const string HatKey = "FPS_Custom_Hat_v1";
        private const string TorsoKey = "FPS_Custom_Torso_v1";
        private const string PantsKey = "FPS_Custom_Pants_v1";
        private const string BootsKey = "FPS_Custom_Boots_v1";
        private const string GlovesKey = "FPS_Custom_Gloves_v1";
        private const string UnlockedListKey = "FPS_Custom_UnlockedIds_v1";

        private static readonly List<CustomizationItemDef> s_catalog = new List<CustomizationItemDef>();
        private static readonly HashSet<string> s_unlocked = new HashSet<string>();
        private static bool s_initialized;

        public static event Action OnCustomizationChanged;

        private static void EnsureInitialized()
        {
            if (s_initialized) return;
            s_initialized = true;
            BuildCatalog();
            LoadUnlocked();
        }

        private static void BuildCatalog()
        {
            s_catalog.Clear();

            // ==================== 1. CZAPKI ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_default", slot = CustomizationSlot.Hat, isDefault = true, skillPointCost = 0,
                displayName = "Brak (Baza)",
                bonusDescription = "Domyślny wygląd postaci — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_cap", slot = CustomizationSlot.Hat, skillPointCost = 5,
                displayName = "Czapka taktyczna",
                bonusDescription = "+8% zdobywanego XP  |  -8% rozrzutu broni palnej.",
                xpBonusPct = 0.08f, spreadBonusPct = -0.08f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_helmet", slot = CustomizationSlot.Hat, skillPointCost = 5,
                displayName = "Hełm bojowy",
                bonusDescription = "-12% otrzymywanych obrażeń  |  -10% odrzutu broni.",
                damageReductionPct = 0.12f, recoilBonusPct = -0.10f
            });

            // ==================== 2. TUŁÓW ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_default", slot = CustomizationSlot.Torso, isDefault = true, skillPointCost = 0,
                displayName = "Kurtka bazowa",
                bonusDescription = "Czysta kurtka ocalałego — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_vest", slot = CustomizationSlot.Torso, skillPointCost = 5,
                displayName = "Kamizelka taktyczna",
                bonusDescription = "+25 Maksymalnego HP na start rundy.",
                bonusMaxHp = 25f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_armor", slot = CustomizationSlot.Torso, skillPointCost = 5,
                displayName = "Pancerz płytowy",
                bonusDescription = "+15 Maksymalnego HP  |  -15% otrzymywanych obrażeń.",
                bonusMaxHp = 15f, damageReductionPct = 0.15f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_premium_hoodie", slot = CustomizationSlot.Torso, skillPointCost = 5,
                displayName = "Bluza Premium",
                bonusDescription = "+10% zdobywanego XP  |  +10% prędkości ruchu  |  -10% zużycia kondycji.",
                xpBonusPct = 0.10f, moveSpeedBonusPct = 0.10f, staminaCostBonusPct = -0.10f
            });

            // ==================== 3. SPODNIE ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_default", slot = CustomizationSlot.Pants, isDefault = true, skillPointCost = 0,
                displayName = "Spodnie bazowe",
                bonusDescription = "Domyślne spodnie robocze — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_cargo", slot = CustomizationSlot.Pants, skillPointCost = 5,
                displayName = "Bojówki cargo",
                bonusDescription = "+1 maks. apteczka w slocie  |  +15% znajdowanej amunicji.",
                bonusMedkitCapacity = 1, ammoFindBonusPct = 0.15f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_runner", slot = CustomizationSlot.Pants, skillPointCost = 5,
                displayName = "Spodnie sportowe",
                bonusDescription = "+10% prędkości ruchu i sprintu  |  -12% kosztu kondycji.",
                moveSpeedBonusPct = 0.10f, staminaCostBonusPct = -0.12f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_premium", slot = CustomizationSlot.Pants, skillPointCost = 5,
                displayName = "Spodnie Premium",
                bonusDescription = "+10% prędkości ruchu  |  -10% zużycia kondycji (komplet Premium).",
                moveSpeedBonusPct = 0.10f, staminaCostBonusPct = -0.10f
            });

            // ==================== 4. BUTY ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_default", slot = CustomizationSlot.Boots, isDefault = true, skillPointCost = 0,
                displayName = "Buty bazowe",
                bonusDescription = "Domyślne obuwie terenowe — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_tactical", slot = CustomizationSlot.Boots, skillPointCost = 5,
                displayName = "Buty taktyczne",
                bonusDescription = "+8% prędkości ruchu  |  -15% kosztu kondycji.",
                moveSpeedBonusPct = 0.08f, staminaCostBonusPct = -0.15f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_spring", slot = CustomizationSlot.Boots, skillPointCost = 5,
                displayName = "Buty sprężynowe",
                bonusDescription = "+22% wyższy skok  |  +6% prędkości ruchu.",
                jumpHeightBonusPct = 0.22f, moveSpeedBonusPct = 0.06f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_premium", slot = CustomizationSlot.Boots, skillPointCost = 5,
                displayName = "Buty Premium",
                bonusDescription = "+10% prędkości ruchu  |  +15% wyższy skok  |  -10% zużycia kondycji.",
                moveSpeedBonusPct = 0.10f, jumpHeightBonusPct = 0.15f, staminaCostBonusPct = -0.10f
            });

            // ==================== 5. RĘKAWICZKI (FPP + TPS) ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "gloves_default", slot = CustomizationSlot.Gloves, isDefault = true, skillPointCost = 0,
                displayName = "Dłonie bazowe",
                bonusDescription = "Domyślne dłonie ocalałego — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "gloves_tactical", slot = CustomizationSlot.Gloves, skillPointCost = 5,
                displayName = "Rękawice taktyczne",
                bonusDescription = "-14% czasu przeładowania  |  -8% odrzutu broni (widoczne w FPP i TPS).",
                reloadTimeBonusPct = -0.14f, recoilBonusPct = -0.08f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "gloves_reinforced", slot = CustomizationSlot.Gloves, skillPointCost = 5,
                displayName = "Rękawice bojowe",
                bonusDescription = "+8 DMG broni białej (Pałka/Katana)  |  +12% szybkości zamachu (FPP i TPS).",
                meleeDamageBonus = 8f, meleeSpeedBonusPct = 0.12f
            });
        }

        private static void LoadUnlocked()
        {
            s_unlocked.Clear();
            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].isDefault)
                    s_unlocked.Add(s_catalog[i].id);
            }

            string raw = PlayerPrefs.GetString(UnlockedListKey, string.Empty);
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i]) && FindById(parts[i]) != null)
                        s_unlocked.Add(parts[i]);
                }
            }
        }

        private static void SaveUnlocked()
        {
            PlayerPrefs.SetString(UnlockedListKey, string.Join(";", s_unlocked));
            PlayerPrefs.Save();
        }

        private static string GetPrefsKey(CustomizationSlot slot)
        {
            switch (slot)
            {
                case CustomizationSlot.Hat:    return HatKey;
                case CustomizationSlot.Torso:  return TorsoKey;
                case CustomizationSlot.Pants:  return PantsKey;
                case CustomizationSlot.Boots:  return BootsKey;
                default:                       return GlovesKey;
            }
        }

        public static string GetSlotDisplayName(CustomizationSlot slot)
        {
            switch (slot)
            {
                case CustomizationSlot.Hat:    return "CZAPKI";
                case CustomizationSlot.Torso:  return "TUŁÓW";
                case CustomizationSlot.Pants:  return "SPODNIE";
                case CustomizationSlot.Boots:  return "BUTY";
                default:                       return "RĘKAWICZKI";
            }
        }

        public static List<CustomizationItemDef> GetItemsForSlot(CustomizationSlot slot)
        {
            EnsureInitialized();
            List<CustomizationItemDef> list = new List<CustomizationItemDef>();
            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].slot == slot)
                    list.Add(s_catalog[i]);
            }
            return list;
        }

        public static CustomizationItemDef FindById(string id)
        {
            EnsureInitialized();
            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].id == id)
                    return s_catalog[i];
            }
            return null;
        }

        public static bool IsUnlocked(string itemId)
        {
            EnsureInitialized();
            CustomizationItemDef def = FindById(itemId);
            if (def == null) return false;
            return def.isDefault || s_unlocked.Contains(itemId);
        }

        public static string GetEquippedId(CustomizationSlot slot)
        {
            EnsureInitialized();
            string saved = PlayerPrefs.GetString(GetPrefsKey(slot), string.Empty);
            if (!string.IsNullOrEmpty(saved) && IsUnlocked(saved))
                return saved;

            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].slot == slot && s_catalog[i].isDefault)
                    return s_catalog[i].id;
            }
            return string.Empty;
        }

        public static bool TryUnlockItem(string itemId)
        {
            EnsureInitialized();
            CustomizationItemDef def = FindById(itemId);
            if (def == null || IsUnlocked(itemId))
                return false;

            if (!PlayerProgression.TrySpendSkillPoints(def.skillPointCost))
                return false;

            s_unlocked.Add(def.id);
            SaveUnlocked();
            PlayerPrefs.SetString(GetPrefsKey(def.slot), def.id);
            PlayerPrefs.Save();
            OnCustomizationChanged?.Invoke();
            return true;
        }

        public static bool EquipItem(string itemId)
        {
            EnsureInitialized();
            CustomizationItemDef def = FindById(itemId);
            if (def == null || !IsUnlocked(itemId))
                return false;

            PlayerPrefs.SetString(GetPrefsKey(def.slot), def.id);
            PlayerPrefs.Save();
            OnCustomizationChanged?.Invoke();
            return true;
        }

        public static CustomizationComputedBonuses ComputeActiveBonuses()
        {
            EnsureInitialized();
            CustomizationComputedBonuses b = new CustomizationComputedBonuses
            {
                moveSpeedMultiplier = 1f,
                jumpHeightMultiplier = 1f,
                staminaCostMultiplier = 1f,
                xpMultiplier = 1f,
                recoilMultiplier = 1f,
                spreadMultiplier = 1f,
                reloadTimeMultiplier = 1f,
                meleeSpeedMultiplier = 1f,
                ammoFindMultiplier = 1f
            };

            foreach (CustomizationSlot slot in Enum.GetValues(typeof(CustomizationSlot)))
            {
                CustomizationItemDef def = FindById(GetEquippedId(slot));
                if (def == null) continue;

                b.bonusMaxHp += def.bonusMaxHp;
                b.damageReductionPct += def.damageReductionPct;
                b.moveSpeedMultiplier += def.moveSpeedBonusPct;
                b.jumpHeightMultiplier += def.jumpHeightBonusPct;
                b.staminaCostMultiplier += def.staminaCostBonusPct;
                b.xpMultiplier += def.xpBonusPct;
                b.recoilMultiplier += def.recoilBonusPct;
                b.spreadMultiplier += def.spreadBonusPct;
                b.reloadTimeMultiplier += def.reloadTimeBonusPct;
                b.meleeDamageBonus += def.meleeDamageBonus;
                b.meleeSpeedMultiplier += def.meleeSpeedBonusPct;
                b.ammoFindMultiplier += def.ammoFindBonusPct;
                b.bonusMedkitCapacity += def.bonusMedkitCapacity;
            }

            b.damageReductionPct = Mathf.Clamp(b.damageReductionPct, 0f, 0.50f);
            b.staminaCostMultiplier = Mathf.Clamp(b.staminaCostMultiplier, 0.55f, 1.5f);
            b.recoilMultiplier = Mathf.Clamp(b.recoilMultiplier, 0.55f, 1.5f);
            b.spreadMultiplier = Mathf.Clamp(b.spreadMultiplier, 0.55f, 1.5f);
            b.reloadTimeMultiplier = Mathf.Clamp(b.reloadTimeMultiplier, 0.60f, 1.5f);
            b.meleeSpeedMultiplier = Mathf.Clamp(b.meleeSpeedMultiplier, 0.75f, 1.6f);
            return b;
        }

        public static void ResetToDefaults()
        {
            EnsureInitialized();
            PlayerPrefs.DeleteKey(HatKey);
            PlayerPrefs.DeleteKey(TorsoKey);
            PlayerPrefs.DeleteKey(PantsKey);
            PlayerPrefs.DeleteKey(BootsKey);
            PlayerPrefs.DeleteKey(GlovesKey);
            PlayerPrefs.DeleteKey(UnlockedListKey);
            PlayerPrefs.Save();
            LoadUnlocked();
            OnCustomizationChanged?.Invoke();
        }
    }
}
