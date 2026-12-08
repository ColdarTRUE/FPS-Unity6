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
        Boots = 3
    }

    [Serializable]
    public class CustomizationItemDef
    {
        public string id;
        public CustomizationSlot slot;
        public string displayName;
        public string bonusDescription;
        public bool isDefault;

        // Bonusy do rozgrywki
        public float bonusMaxHp;
        public float damageReductionPct;   // np. 0.12 = -12% otrzymywanych obrażeń
        public float moveSpeedBonusPct;    // np. 0.10 = +10% prędkości ruchu
        public float jumpHeightBonusPct;   // np. 0.22 = +22% wysokości skoku
        public float staminaCostBonusPct;  // np. -0.15 = -15% kosztu kondycji
        public float xpBonusPct;           // np. 0.08 = +8% zdobywanego XP
        public float recoilBonusPct;       // np. -0.10 = -10% odrzutu
        public float spreadBonusPct;       // np. -0.08 = -8% rozrzutu
        public float ammoFindBonusPct;     // np. 0.15 = +15% znajdowanej amunicji
        public int bonusMedkitCapacity;    // np. +1 maks. apteczka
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
        public float ammoFindMultiplier;
        public int bonusMedkitCapacity;
    }

    /// <summary>
    /// Trwały system Customizacji Postaci (Czapki, Tułów, Spodnie, Buty — po 3 warianty na kategorię).
    /// Zapisuje wybrane elementy w PlayerPrefs i dostarcza zagregowane bonusy na arenę SampleScene.
    /// </summary>
    public static class CharacterCustomizationProgression
    {
        private const string HatKey = "FPS_Custom_Hat_v1";
        private const string TorsoKey = "FPS_Custom_Torso_v1";
        private const string PantsKey = "FPS_Custom_Pants_v1";
        private const string BootsKey = "FPS_Custom_Boots_v1";

        private static readonly List<CustomizationItemDef> s_catalog = new List<CustomizationItemDef>();
        private static bool s_initialized;

        public static event Action OnCustomizationChanged;

        private static void EnsureInitialized()
        {
            if (s_initialized) return;
            s_initialized = true;
            BuildCatalog();
        }

        private static void BuildCatalog()
        {
            s_catalog.Clear();

            // ==================== CZAPKI (3 warianty) ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_default", slot = CustomizationSlot.Hat, isDefault = true,
                displayName = "Brak (Baza)",
                bonusDescription = "Domyślny wygląd postaci — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_cap", slot = CustomizationSlot.Hat,
                displayName = "Czapka taktyczna",
                bonusDescription = "+8% zdobywanego XP  |  -8% rozrzutu broni palnej.",
                xpBonusPct = 0.08f, spreadBonusPct = -0.08f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "hat_helmet", slot = CustomizationSlot.Hat,
                displayName = "Hełm bojowy",
                bonusDescription = "-12% otrzymywanych obrażeń  |  -10% odrzutu broni.",
                damageReductionPct = 0.12f, recoilBonusPct = -0.10f
            });

            // ==================== TUŁÓW (3 warianty) ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_default", slot = CustomizationSlot.Torso, isDefault = true,
                displayName = "Kurtka bazowa",
                bonusDescription = "Domyślny strój ocalałego — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_vest", slot = CustomizationSlot.Torso,
                displayName = "Kamizelka taktyczna",
                bonusDescription = "+25 Maksymalnego HP na start rundy.",
                bonusMaxHp = 25f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "torso_armor", slot = CustomizationSlot.Torso,
                displayName = "Pancerz płytowy",
                bonusDescription = "+15 Maksymalnego HP  |  -15% otrzymywanych obrażeń.",
                bonusMaxHp = 15f, damageReductionPct = 0.15f
            });

            // ==================== SPODNIE (3 warianty) ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_default", slot = CustomizationSlot.Pants, isDefault = true,
                displayName = "Spodnie bazowe",
                bonusDescription = "Domyślne spodnie robocze — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_cargo", slot = CustomizationSlot.Pants,
                displayName = "Bojówki cargo",
                bonusDescription = "+1 maks. apteczka w slocie  |  +15% znajdowanej amunicji.",
                bonusMedkitCapacity = 1, ammoFindBonusPct = 0.15f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "pants_runner", slot = CustomizationSlot.Pants,
                displayName = "Spodnie sportowe",
                bonusDescription = "+10% prędkości ruchu i sprintu  |  -12% kosztu kondycji.",
                moveSpeedBonusPct = 0.10f, staminaCostBonusPct = -0.12f
            });

            // ==================== BUTY (3 warianty) ====================
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_default", slot = CustomizationSlot.Boots, isDefault = true,
                displayName = "Buty bazowe",
                bonusDescription = "Domyślne obuwie terenowe — brak dodatkowego bonusu."
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_tactical", slot = CustomizationSlot.Boots,
                displayName = "Buty taktyczne",
                bonusDescription = "+8% prędkości ruchu  |  -15% kosztu kondycji.",
                moveSpeedBonusPct = 0.08f, staminaCostBonusPct = -0.15f
            });
            s_catalog.Add(new CustomizationItemDef
            {
                id = "boots_spring", slot = CustomizationSlot.Boots,
                displayName = "Buty sprężynowe",
                bonusDescription = "+22% wyższy skok  |  +6% prędkości ruchu.",
                jumpHeightBonusPct = 0.22f, moveSpeedBonusPct = 0.06f
            });
        }

        private static string GetPrefsKey(CustomizationSlot slot)
        {
            switch (slot)
            {
                case CustomizationSlot.Hat:   return HatKey;
                case CustomizationSlot.Torso: return TorsoKey;
                case CustomizationSlot.Pants: return PantsKey;
                default:                      return BootsKey;
            }
        }

        public static string GetSlotDisplayName(CustomizationSlot slot)
        {
            switch (slot)
            {
                case CustomizationSlot.Hat:   return "CZAPKI";
                case CustomizationSlot.Torso: return "TUŁÓW";
                case CustomizationSlot.Pants: return "SPODNIE";
                default:                      return "BUTY";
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

        public static string GetEquippedId(CustomizationSlot slot)
        {
            EnsureInitialized();
            string saved = PlayerPrefs.GetString(GetPrefsKey(slot), string.Empty);
            if (!string.IsNullOrEmpty(saved) && FindById(saved) != null)
                return saved;

            for (int i = 0; i < s_catalog.Count; i++)
            {
                if (s_catalog[i].slot == slot && s_catalog[i].isDefault)
                    return s_catalog[i].id;
            }
            return string.Empty;
        }

        public static void EquipItem(string itemId)
        {
            EnsureInitialized();
            CustomizationItemDef def = FindById(itemId);
            if (def == null)
                return;

            PlayerPrefs.SetString(GetPrefsKey(def.slot), def.id);
            PlayerPrefs.Save();
            OnCustomizationChanged?.Invoke();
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
                b.ammoFindMultiplier += def.ammoFindBonusPct;
                b.bonusMedkitCapacity += def.bonusMedkitCapacity;
            }

            b.damageReductionPct = Mathf.Clamp(b.damageReductionPct, 0f, 0.50f);
            b.staminaCostMultiplier = Mathf.Clamp(b.staminaCostMultiplier, 0.55f, 1.5f);
            b.recoilMultiplier = Mathf.Clamp(b.recoilMultiplier, 0.55f, 1.5f);
            b.spreadMultiplier = Mathf.Clamp(b.spreadMultiplier, 0.55f, 1.5f);
            return b;
        }

        public static void ResetToDefaults()
        {
            PlayerPrefs.DeleteKey(HatKey);
            PlayerPrefs.DeleteKey(TorsoKey);
            PlayerPrefs.DeleteKey(PantsKey);
            PlayerPrefs.DeleteKey(BootsKey);
            PlayerPrefs.Save();
            OnCustomizationChanged?.Invoke();
        }
    }
}
