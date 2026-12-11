using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FPS.Systems
{
    public enum RoguelikeRarity
    {
        Common = 0,     // Szara (Pospolita): 0-1 modyfikator
        Uncommon = 1,   // Zielona (Niepospolita): 1-2 modyfikatory
        Rare = 2,       // Niebieska (Rzadka): 2-3 modyfikatory
        Epic = 3,       // Fioletowa (Epicka): 3-4 modyfikatory
        Legendary = 4   // Czerwona (Mityczna/Legendarna): 4-5 modyfikatorów
    }

    public enum RoguelikeAffixType
    {
        CritChance,
        CritDamage,
        MagazineBonus,
        ReloadSpeed,
        FreezeChance,
        ExplosiveRounds,
        RicochetRounds,
        FireRateBonus,
        BaseDamageBonus,
        KillLifesteal
    }

    [Serializable]
    public struct RoguelikeAffix
    {
        public RoguelikeAffixType type;
        public float value;
        public string displayText;
    }

    /// <summary>
    /// Instancja wylosowanej broni w trybie Duża Arena / Roguelike Arena:
    /// posiada rzadkość (Szara -> Czerwona), losowe wizualne i mechaniczne dodatki z katalogu broni
    /// (niezależnie od postępu u Rusznikarza) oraz unikalne modyfikatory bojowe (Crit, Freeze, AoE, Rykoszet, Lifesteal itp.).
    /// </summary>
    [Serializable]
    public class RoguelikeWeaponInstance
    {
        public GunsmithWeaponId weaponId;
        public RoguelikeRarity rarity;
        public string weaponDisplayName;

        // Losowe dodatki 3D + mechaniczne (niezależne od Rusznikarza)
        public HashSet<string> rolledAttachmentIds = new HashSet<string>();
        public List<string> rolledAttachmentNames = new List<string>();
        public List<RoguelikeAffix> affixes = new List<RoguelikeAffix>();

        // Końcowe wyliczone statystyki bazowe + dodatki + afiksy
        public float damage;
        public int pelletCount = 1;
        public float fireRate;
        public int magazineCapacity;
        public float reloadTime;
        public float recoilMultiplier = 1f;
        public float spreadMultiplier = 1f;
        public float baseSpreadDegrees = 1f;
        public float knockbackMultiplier = 1f;
        public bool isSuppressed;

        // Efekty specjalne z afiksów
        public float critChance;                // 0..1
        public float critDamageMultiplier = 1.5f;
        public float freezeChance;              // 0..1
        public float explosiveRadius;           // >0 = wybuchowe pociski AoE
        public float explosiveDamageRatio;      // np. 0.55 = 55% DMG w promieniu AoE
        public int ricochetBounces;             // >0 = rykoszet od ścian w stronę wrogów
        public float lifestealOnKill;           // +HP przy zabójstwie

        public float TotalCloseRangeDamage => damage * Mathf.Max(1, pelletCount);
        public bool IsMelee => weaponId == GunsmithWeaponId.Bat || weaponId == GunsmithWeaponId.Katana;

        public static Color GetRarityColor(RoguelikeRarity r)
        {
            switch (r)
            {
                case RoguelikeRarity.Uncommon:  return new Color(0.29f, 0.87f, 0.50f, 1f);
                case RoguelikeRarity.Rare:      return new Color(0.22f, 0.74f, 0.97f, 1f);
                case RoguelikeRarity.Epic:      return new Color(0.75f, 0.52f, 0.99f, 1f);
                case RoguelikeRarity.Legendary: return new Color(1.00f, 0.30f, 0.31f, 1f);
                default:                        return new Color(0.78f, 0.82f, 0.88f, 1f);
            }
        }

        public static string GetRarityHex(RoguelikeRarity r)
        {
            switch (r)
            {
                case RoguelikeRarity.Uncommon:  return "#4ADE80";
                case RoguelikeRarity.Rare:      return "#38BDF8";
                case RoguelikeRarity.Epic:      return "#C084FC";
                case RoguelikeRarity.Legendary: return "#FF4D4F";
                default:                        return "#CBD5E1";
            }
        }

        public static string GetRarityLabel(RoguelikeRarity r)
        {
            switch (r)
            {
                case RoguelikeRarity.Uncommon:  return "NIEPOSPOLITA";
                case RoguelikeRarity.Rare:      return "RZADKA";
                case RoguelikeRarity.Epic:      return "EPICKA";
                case RoguelikeRarity.Legendary: return "MITYCZNA";
                default:                        return "POSPOLITA";
            }
        }

        public static string GetWeaponLabel(GunsmithWeaponId id)
        {
            switch (id)
            {
                case GunsmithWeaponId.Bat:         return "Pałka";
                case GunsmithWeaponId.Katana:      return "Katana";
                case GunsmithWeaponId.Pistol:      return "Pistolet";
                case GunsmithWeaponId.Revolver:    return "Rewolwer";
                case GunsmithWeaponId.Rifle:       return "Karabin";
                case GunsmithWeaponId.NovaShotgun: return "Strzelba Nova";
                case GunsmithWeaponId.SawedOff:    return "Obrzyn";
                default:                           return id.ToString();
            }
        }

        public static RoguelikeRarity RollRarity(int waveNumber = 2)
        {
            // Delikatny bonus szczęścia w późniejszych falach
            float luck = Mathf.Clamp((waveNumber - 2) * 2.5f, 0f, 20f);
            float roll = UnityEngine.Random.value * 100f;
            if (roll < 36f - luck * 0.8f) return RoguelikeRarity.Common;
            if (roll < 64f - luck * 0.4f) return RoguelikeRarity.Uncommon;
            if (roll < 84f - luck * 0.1f) return RoguelikeRarity.Rare;
            if (roll < 95f - luck * 0.05f) return RoguelikeRarity.Epic;
            return RoguelikeRarity.Legendary;
        }

        public static RoguelikeWeaponInstance RollRandom(int waveNumber = 2, GunsmithWeaponId? forcedWeapon = null, RoguelikeRarity? forcedRarity = null)
        {
            GunsmithWeaponId[] pool =
            {
                GunsmithWeaponId.Pistol,
                GunsmithWeaponId.Revolver,
                GunsmithWeaponId.Rifle,
                GunsmithWeaponId.NovaShotgun,
                GunsmithWeaponId.SawedOff,
                GunsmithWeaponId.Katana
            };

            GunsmithWeaponId chosenWeapon = forcedWeapon ?? pool[UnityEngine.Random.Range(0, pool.Length)];
            RoguelikeRarity chosenRarity = forcedRarity ?? RollRarity(waveNumber);

            RoguelikeWeaponInstance inst = new RoguelikeWeaponInstance
            {
                weaponId = chosenWeapon,
                rarity = chosenRarity,
                weaponDisplayName = GetWeaponLabel(chosenWeapon)
            };

            // 1. Niezależnie od rzadkości (od Szarej po Czerwoną!) losujemy wizualne i mechaniczne dodatki z katalogu tej broni
            AttachmentSlotType[] slots = GunsmithProgression.GetSlotsForWeapon(chosenWeapon);
            bool anyNonDefaultPicked = false;
            for (int s = 0; s < slots.Length; s++)
            {
                List<GunsmithAttachmentDef> slotAtts = GunsmithProgression.GetAttachments(chosenWeapon, slots[s]);
                if (slotAtts == null || slotAtts.Count == 0) continue;

                // 68% szans na wylosowanie dodatku innego niż baza w danym slocie
                GunsmithAttachmentDef pick;
                if (slotAtts.Count > 1 && UnityEngine.Random.value < 0.68f)
                    pick = slotAtts[UnityEngine.Random.Range(1, slotAtts.Count)];
                else
                    pick = slotAtts[0];

                inst.rolledAttachmentIds.Add(pick.id);
                if (!pick.isDefaultBase)
                {
                    anyNonDefaultPicked = true;
                    inst.rolledAttachmentNames.Add(pick.displayName);
                }
            }
            // Gwarantujemy co najmniej 1 losowy dodatek wizualny/mechaniczny na wylosowanej broni
            if (!anyNonDefaultPicked && slots.Length > 0)
            {
                AttachmentSlotType rndSlot = slots[UnityEngine.Random.Range(0, slots.Length)];
                List<GunsmithAttachmentDef> slotAtts = GunsmithProgression.GetAttachments(chosenWeapon, rndSlot);
                if (slotAtts != null && slotAtts.Count > 1)
                {
                    GunsmithAttachmentDef bonusPick = slotAtts[UnityEngine.Random.Range(1, slotAtts.Count)];
                    inst.rolledAttachmentIds.RemoveWhere(id =>
                    {
                        var d = GunsmithProgression.FindById(id);
                        return d != null && d.slot == rndSlot;
                    });
                    inst.rolledAttachmentIds.Add(bonusPick.id);
                    inst.rolledAttachmentNames.Add(bonusPick.displayName);
                }
            }

            // 2. Wyliczamy bazę + wylosowane dodatki (BEZ dodatków Rusznikarza gracza!)
            GunsmithWeaponComputedStats stats = GunsmithProgression.ComputeWeaponStats(
                chosenWeapon,
                previewOverrideId: null,
                includeSkillTree: false,
                ignoreGunsmithAttachments: true,
                customAttachmentIdsOverride: inst.rolledAttachmentIds);

            inst.damage = stats.damage;
            inst.pelletCount = Mathf.Max(1, stats.pelletCount);
            inst.fireRate = stats.attackSpeedOrFireRate;
            inst.magazineCapacity = stats.magazineCapacity;
            inst.reloadTime = stats.reloadTime;
            inst.recoilMultiplier = stats.recoilMultiplier;
            inst.spreadMultiplier = stats.spreadMultiplier;
            inst.baseSpreadDegrees = stats.baseSpreadDegrees;
            inst.knockbackMultiplier = stats.knockbackMultiplier;
            inst.isSuppressed = stats.isSuppressed;

            // 3. Liczba unikalnych modyfikatorów zgodnie z rzadkością:
            // Szara: 0-1 | Zielona: 1-2 | Niebieska: 2-3 | Fioletowa: 3-4 | Czerwona: 4-5
            int minAffix = (int)chosenRarity;
            int maxAffix = minAffix + 1;
            int affixCount = UnityEngine.Random.Range(minAffix, maxAffix + 1);

            List<RoguelikeAffixType> available = inst.IsMelee
                ? new List<RoguelikeAffixType>
                {
                    RoguelikeAffixType.CritChance,
                    RoguelikeAffixType.CritDamage,
                    RoguelikeAffixType.FreezeChance,
                    RoguelikeAffixType.FireRateBonus,
                    RoguelikeAffixType.BaseDamageBonus,
                    RoguelikeAffixType.KillLifesteal
                }
                : new List<RoguelikeAffixType>
                {
                    RoguelikeAffixType.CritChance,
                    RoguelikeAffixType.CritDamage,
                    RoguelikeAffixType.MagazineBonus,
                    RoguelikeAffixType.ReloadSpeed,
                    RoguelikeAffixType.FreezeChance,
                    RoguelikeAffixType.ExplosiveRounds,
                    RoguelikeAffixType.RicochetRounds,
                    RoguelikeAffixType.FireRateBonus,
                    RoguelikeAffixType.BaseDamageBonus,
                    RoguelikeAffixType.KillLifesteal
                };

            float tierScale = 1f + (int)chosenRarity * 0.18f;
            for (int i = 0; i < affixCount && available.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, available.Count);
                RoguelikeAffixType type = available[idx];
                available.RemoveAt(idx);
                ApplyRolledAffix(inst, type, tierScale);
            }

            return inst;
        }

        private static void ApplyRolledAffix(RoguelikeWeaponInstance inst, RoguelikeAffixType type, float tierScale)
        {
            switch (type)
            {
                case RoguelikeAffixType.CritChance:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(10f, 20f) * tierScale), 10, 40);
                    inst.critChance = Mathf.Clamp01(inst.critChance + pct / 100f);
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = $"+{pct}% Szansy na trafienie krytyczne" });
                    break;
                }
                case RoguelikeAffixType.CritDamage:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(35f, 65f) * tierScale), 35, 120);
                    inst.critDamageMultiplier += pct / 100f;
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = $"+{pct}% Obrażeń krytycznych" });
                    break;
                }
                case RoguelikeAffixType.MagazineBonus:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(20f, 40f) * tierScale), 20, 75);
                    int add = Mathf.Max(1, Mathf.RoundToInt(inst.magazineCapacity * (pct / 100f)));
                    inst.magazineCapacity += add;
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = add, displayText = $"+{add} nab. w magazynku (+{pct}%)" });
                    break;
                }
                case RoguelikeAffixType.ReloadSpeed:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(15f, 28f) * tierScale), 15, 48);
                    inst.reloadTime = Mathf.Max(0.22f, inst.reloadTime * (1f - pct / 100f));
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = $"+{pct}% Szybkości przeładowania" });
                    break;
                }
                case RoguelikeAffixType.FreezeChance:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(15f, 30f) * tierScale), 15, 55);
                    inst.freezeChance = Mathf.Clamp01(inst.freezeChance + pct / 100f);
                    string freezeLabel = inst.IsMelee
                        ? $"+{pct}% Szansy na zamrożenie przy ciosie"
                        : $"+{pct}% Szansy na zamrożenie celu";
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = freezeLabel });
                    break;
                }
                case RoguelikeAffixType.ExplosiveRounds:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(42f, 60f) * tierScale), 42, 85);
                    inst.explosiveRadius = 3.2f;
                    inst.explosiveDamageRatio = pct / 100f;
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = $"Wybuchowe pociski AoE ({pct}% DMG, 3.2m)" });
                    break;
                }
                case RoguelikeAffixType.RicochetRounds:
                {
                    int bounces = inst.rarity >= RoguelikeRarity.Epic ? 2 : 1;
                    inst.ricochetBounces = Mathf.Max(inst.ricochetBounces, bounces);
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = bounces, displayText = $"Rykoszetujące pociski ({bounces}× odbicie)" });
                    break;
                }
                case RoguelikeAffixType.FireRateBonus:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(12f, 22f) * tierScale), 12, 42);
                    inst.fireRate *= (1f + pct / 100f);
                    string speedLabel = inst.IsMelee
                        ? $"+{pct}% Szybkości ataku"
                        : $"+{pct}% Szybkostrzelności";
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = speedLabel });
                    break;
                }
                case RoguelikeAffixType.BaseDamageBonus:
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(12f, 25f) * tierScale), 12, 45);
                    inst.damage *= (1f + pct / 100f);
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = pct, displayText = $"+{pct}% Obrażeń bazowych" });
                    break;
                }
                case RoguelikeAffixType.KillLifesteal:
                {
                    int hp = Mathf.Clamp(Mathf.RoundToInt(UnityEngine.Random.Range(2f, 4f) * tierScale), 2, 7);
                    inst.lifestealOnKill += hp;
                    inst.affixes.Add(new RoguelikeAffix { type = type, value = hp, displayText = $"+{hp} HP kradzieży życia przy zabójstwie" });
                    break;
                }
            }
        }

        public string BuildTooltipRichText()
        {
            string hex = GetRarityHex(rarity);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"<size=80%><color={hex}><b>[{GetRarityLabel(rarity)}]</b></color></size>");
            sb.AppendLine($"<size=120%><color={hex}><b>{weaponDisplayName.ToUpperInvariant()}</b></color></size>");

            if (IsMelee)
            {
                sb.AppendLine($"<color=#F8FAFC>Obrażenia: <b>{damage:0} DMG</b>   |   Szybkość: <b>{fireRate:0.0}/s</b></color>");
            }
            else
            {
                string dmgStr = pelletCount > 1 ? $"{pelletCount}×{damage:0} ({TotalCloseRangeDamage:0} DMG)" : $"{damage:0} DMG";
                string relSuffix = (weaponId == GunsmithWeaponId.NovaShotgun || weaponId == GunsmithWeaponId.SawedOff) ? "s/nab." : "s";
                sb.AppendLine($"<color=#F8FAFC>Obrażenia: <b>{dmgStr}</b>   |   Szybk.: <b>{fireRate:0.0}/s</b></color>");
                sb.AppendLine($"<color=#CBD5E1>Magazynek: <b>{magazineCapacity} nab.</b>   |   Przeład.: <b>{reloadTime:0.00} {relSuffix}</b></color>");
            }

            if (rolledAttachmentNames.Count > 0)
                sb.AppendLine($"<color=#93C5FD><b>Dodatki:</b> {string.Join(", ", rolledAttachmentNames)}</color>");
            else
                sb.AppendLine("<color=#94A3B8><b>Dodatki:</b> Wersja bazowa</color>");

            if (affixes.Count > 0)
            {
                sb.AppendLine("<color=#FDE047><b>Modyfikatory:</b></color>");
                for (int i = 0; i < affixes.Count; i++)
                    sb.AppendLine($"  • <color=#E2E8F0>{affixes[i].displayText}</color>");
            }
            else
            {
                sb.AppendLine("<color=#94A3B8>Brak dodatkowych modyfikatorów</color>");
            }

            sb.Append("<color=#4ADE80><b>[E] Podnieś / Zamień broń</b></color>");
            return sb.ToString();
        }
    }
}
