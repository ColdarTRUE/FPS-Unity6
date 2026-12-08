using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    public enum SkillSectorId
    {
        Player = 0,
        Traps = 1,
        Bat = 2,
        Firearms = 3
    }

    /// <summary>
    /// 4-sektorowe drzewko umiejętności (Gracz, Pułapki, Pałka, Broń palna) z widocznymi gałęziami,
    /// liniami/strzałkami połączeń oraz warunkami odblokowania (węzeł 2 wymaga min. 1 poziomu na węźle 1).
    /// Współdzieli pulę punktów umiejętności z Rusznikarzem i zachowuje zakładkę Infinity od 20. poziomu.
    /// </summary>
    public class SkillTreeBranchesUI : MonoBehaviour
    {
        public AudioClip skillUpgradeClip;

        private class SkillNodeDef
        {
            public string id;
            public string title;
            public string description;
            public string requiredPrevId;
            public string requiredPrevTitle;
            public Func<int> getLevel;
            public int maxLevel;
            public Func<string> getBonusText;
            public Func<bool> tryUpgrade;
        }

        private class SkillBranchDef
        {
            public string branchName;
            public List<SkillNodeDef> nodes = new List<SkillNodeDef>();
        }

        private SkillSectorId _activeSector = SkillSectorId.Player;
        private readonly Dictionary<SkillSectorId, List<SkillBranchDef>> _sectors = new Dictionary<SkillSectorId, List<SkillBranchDef>>();
        private readonly Dictionary<SkillSectorId, Button> _sectorButtons = new Dictionary<SkillSectorId, Button>();
        private readonly List<GameObject> _spawnedBranchObjects = new List<GameObject>();

        private Transform _sectorTabsBar;
        private Transform _branchesContainer;
        private AudioSource _audioSource;
        private bool _built;

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            BuildDefinitions();
        }

        private void OnEnable()
        {
            EnsureBuilt();
            PlayerProgression.OnProgressionChanged += RefreshCurrentSector;
            RefreshCurrentSector();
        }

        private void OnDisable()
        {
            PlayerProgression.OnProgressionChanged -= RefreshCurrentSector;
        }

        private void BuildDefinitions()
        {
            _sectors.Clear();

            // ==================== SEKTOR 1: GRACZ ====================
            _sectors[SkillSectorId.Player] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ MOBILNOŚCI",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "dodge", title = "Uniki / Odskok", description = "Odblokowuje szybki odskok (Lewy Alt).",
                            getLevel = () => PlayerProgression.IsDodgeUnlocked ? 1 : 0, maxLevel = 1,
                            getBonusText = () => PlayerProgression.IsDodgeUnlocked ? "Odblokowane" : "Zablokowane",
                            tryUpgrade = () => PlayerProgression.TryUnlockDodge(1)
                        },
                        new SkillNodeDef
                        {
                            id = "move_speed", title = "Szybkość ruchu", description = "+4% prędkości chodu i sprintu na poziom.",
                            requiredPrevId = "dodge", requiredPrevTitle = "Uniki / Odskok",
                            getLevel = () => PlayerProgression.PlayerMoveSpeedLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.PlayerMoveSpeedLevel * 4}% prędkości",
                            tryUpgrade = () => PlayerProgression.TryUpgradePlayerMoveSpeed(1)
                        },
                        new SkillNodeDef
                        {
                            id = "reroll", title = "Reroll ulepszeń", description = "Dodaje przelosowanie kart Level-Up na rundę.",
                            requiredPrevId = "move_speed", requiredPrevTitle = "Szybkość ruchu",
                            getLevel = () => PlayerProgression.RerollLevel, maxLevel = PlayerProgression.MaxRerollLevel,
                            getBonusText = () => $"{PlayerProgression.GetMaxRerollsPerRun()} rerolle / grę",
                            tryUpgrade = () => PlayerProgression.TryUpgradeReroll(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ PRZETRWANIA",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "max_hp", title = "Maksymalne HP", description = "+10 maksymalnego zdrowia na start (+50 maks.).",
                            getLevel = () => PlayerProgression.PlayerMaxHpLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetBonusMaxHealth():0} Max HP",
                            tryUpgrade = () => PlayerProgression.TryUpgradePlayerMaxHp(1)
                        },
                        new SkillNodeDef
                        {
                            id = "vampirism", title = "Wampiryzm", description = "Leczy do +3 HP za każde zabójstwo zombie.",
                            requiredPrevId = "max_hp", requiredPrevTitle = "Maksymalne HP",
                            getLevel = () => PlayerProgression.VampirismLevel, maxLevel = PlayerProgression.MaxVampirismLevel,
                            getBonusText = () => $"+{PlayerProgression.GetVampirismHealBonus():0.#} HP / kill",
                            tryUpgrade = () => PlayerProgression.TryUpgradeVampirism(1)
                        },
                        new SkillNodeDef
                        {
                            id = "stamina", title = "Kondycja i odporność", description = "-8% zużycia kondycji przy sprincie i uniku.",
                            requiredPrevId = "vampirism", requiredPrevTitle = "Wampiryzm",
                            getLevel = () => PlayerProgression.PlayerStaminaLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.PlayerStaminaLevel * 8}% kosztu kondycji",
                            tryUpgrade = () => PlayerProgression.TryUpgradePlayerStamina(1)
                        }
                    }
                }
            };

            // ==================== SEKTOR 2: PUŁAPKI ====================
            _sectors[SkillSectorId.Traps] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ KONSTRUKCJI PUŁAPEK",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "trap_dur", title = "Wytrzymałość pułapek", description = "+10 użyć dla nowo stawianych pułapek.",
                            getLevel = () => PlayerProgression.TrapDurabilityLevel, maxLevel = PlayerProgression.MaxTrapDurabilityLevel,
                            getBonusText = () => $"+{PlayerProgression.GetTrapDurabilityBonus()} użyć",
                            tryUpgrade = () => PlayerProgression.TryUpgradeTrapDurability(1)
                        },
                        new SkillNodeDef
                        {
                            id = "trap_size", title = "Rozmiar pułapki podłogowej", description = "+20% rozmiaru i zasięgu pułapki podłogowej.",
                            requiredPrevId = "trap_dur", requiredPrevTitle = "Wytrzymałość pułapek",
                            getLevel = () => PlayerProgression.FloorTrapSizeLevel, maxLevel = PlayerProgression.MaxFloorTrapSizeLevel,
                            getBonusText = () => $"+{PlayerProgression.FloorTrapSizeLevel * 20}% rozmiaru",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFloorTrapSize(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ SKUTECZNOŚCI I KONTROLI",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "trap_dmg", title = "Obrażenia pułapek", description = "+3 DMG na tick dla pułapek podłogowych i ściennych.",
                            getLevel = () => PlayerProgression.TrapDamageLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetTrapDamageBonus():0} DMG",
                            tryUpgrade = () => PlayerProgression.TryUpgradeTrapDamage(1)
                        },
                        new SkillNodeDef
                        {
                            id = "skill_slow", title = "Spowolnienie wrogów", description = "Spowalnia trafionych wrogów do 25% (5/5).",
                            requiredPrevId = "trap_dmg", requiredPrevTitle = "Obrażenia pułapek",
                            getLevel = () => PlayerProgression.SkillSlowLevel, maxLevel = PlayerProgression.MaxSkillSlowLevel,
                            getBonusText = () => $"-{Mathf.RoundToInt(PlayerProgression.GetSkillSlowPercent() * 100f)}% prędkości",
                            tryUpgrade = () => PlayerProgression.TryUpgradeSkillSlow(1)
                        }
                    }
                }
            };

            // ==================== SEKTOR 3: PAŁKA ====================
            _sectors[SkillSectorId.Bat] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ ZASIĘGU I SIŁY",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "bat_range", title = "Zasięg pałki", description = "+0.2 m zasięgu uderzenia wręcz na poziom.",
                            getLevel = () => PlayerProgression.MeleeRangeLevel, maxLevel = PlayerProgression.MaxMeleeRangeLevel,
                            getBonusText = () => $"+{PlayerProgression.GetMeleeRangeBonus():0.0} m zasięgu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMeleeRange(1)
                        },
                        new SkillNodeDef
                        {
                            id = "bat_dmg", title = "Obrażenia pałki", description = "+4 bazowych obrażeń ciosu pałką na poziom.",
                            requiredPrevId = "bat_range", requiredPrevTitle = "Zasięg pałki",
                            getLevel = () => PlayerProgression.MeleeDamageSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetMeleeDamageSkillBonus():0} DMG",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMeleeDamageSkill(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ SZYBKOŚCI I OGŁUSZENIA",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "bat_spd", title = "Szybkość zamachu", description = "+5% szybkości ataków pałką na poziom.",
                            getLevel = () => PlayerProgression.MeleeSpeedSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.MeleeSpeedSkillLevel * 5}% szybkości",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMeleeSpeedSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "bat_stun", title = "Ogłuszanie pałką", description = "+4% szansy na ogłuszenie zombie na 1 s (do 20%).",
                            requiredPrevId = "bat_spd", requiredPrevTitle = "Szybkość zamachu",
                            getLevel = () => PlayerProgression.MeleeStunLevel, maxLevel = PlayerProgression.MaxMeleeStunLevel,
                            getBonusText = () => $"{Mathf.RoundToInt(PlayerProgression.GetMeleeStunChanceBonus() * 100f)}% ogłuszenia",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMeleeStun(1)
                        }
                    }
                }
            };

            // ==================== SEKTOR 4: BROŃ PALNA ====================
            _sectors[SkillSectorId.Firearms] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ SIŁY OGNIA",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "gun_dmg", title = "Obrażenia broni palnej", description = "+5% obrażeń pistoletu i karabinu na poziom.",
                            getLevel = () => PlayerProgression.FirearmDamageSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.FirearmDamageSkillLevel * 5}% DMG",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFirearmDamageSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "gun_recoil", title = "Kontrola odrzutu", description = "-6% odrzutu przy strzelaniu na poziom.",
                            requiredPrevId = "gun_dmg", requiredPrevTitle = "Obrażenia broni palnej",
                            getLevel = () => PlayerProgression.FirearmRecoilSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.FirearmRecoilSkillLevel * 6}% odrzutu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFirearmRecoilSkill(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ OBSŁUGI I MAGAZYNKA",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "gun_reload", title = "Szybkość przeładowania", description = "-6% czasu przeładowania pistoletu i karabinu.",
                            getLevel = () => PlayerProgression.FirearmReloadSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.FirearmReloadSkillLevel * 6}% czasu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFirearmReloadSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "gun_mag", title = "Pojemność magazynka", description = "+1 dodatkowy nabój w magazynku na poziom.",
                            requiredPrevId = "gun_reload", requiredPrevTitle = "Szybkość przeładowania",
                            getLevel = () => PlayerProgression.FirearmMagSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetFirearmMagSkillBonus()} nabojów",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFirearmMagSkill(1)
                        }
                    }
                }
            };
        }

        private void EnsureBuilt()
        {
            if (_built)
                return;

            _built = true;

            // Wyłączamy wszelkie stare LayoutGroupy na skillsSubPanel, aby nie ściskały paska sektorów w wąską kolumnę
            foreach (LayoutGroup lg in GetComponents<LayoutGroup>())
                lg.enabled = false;

            // Ukrywamy stare płaskie kafelki (jeśli były dziećmi skillsSubPanel)
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(false);

            // Szeroki, poziomy pasek 4 sektorów u góry planszy drzewka (pełne, niełamiące się etykiety)
            GameObject tabBar = CreateRect("SectorTabsBar", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-24f, 64f));
            HorizontalLayoutGroup hlg = tabBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.padding = new RectOffset(6, 6, 4, 4);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            _sectorTabsBar = tabBar.transform;

            CreateSectorTab(SkillSectorId.Player, "GRACZ");
            CreateSectorTab(SkillSectorId.Traps, "PUŁAPKI");
            CreateSectorTab(SkillSectorId.Bat, "PAŁKA");
            CreateSectorTab(SkillSectorId.Firearms, "BROŃ PALNA");

            // Przestronny kontener na 2 duże, czytelne gałęzie drzewka z wyraźnymi połączeniami
            GameObject box = CreateRect("BranchesBoard", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(12f, 12f);
            rt.offsetMax = new Vector2(-12f, -84f);
            VerticalLayoutGroup vlg = box.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 24f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;
            _branchesContainer = box.transform;
        }

        private void CreateSectorTab(SkillSectorId sector, string label)
        {
            GameObject go = new GameObject("SectorTab_" + sector, typeof(RectTransform));
            go.transform.SetParent(_sectorTabsBar, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = 180f;
            le.preferredHeight = 58f;

            Image img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.18f, 0.25f, 1f);
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(1f, 1f, 1f, 0.28f);
            ol.effectDistance = new Vector2(2f, -2f);
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => SelectSector(sector));

            TMP_Text txt = CreateText("Label", go.transform, $"<b>{label}</b>", 22, TextAlignmentOptions.Center);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.color = Color.white;
            _sectorButtons[sector] = btn;
        }

        public void SelectSector(SkillSectorId sector)
        {
            _activeSector = sector;
            RefreshCurrentSector();
        }

        public void RefreshCurrentSector()
        {
            if (!_built)
                return;

            foreach (var kv in _sectorButtons)
            {
                bool active = kv.Key == _activeSector;
                Image img = kv.Value.GetComponent<Image>();
                if (img != null)
                    img.color = active ? new Color(0.86f, 0.56f, 0.14f, 1f) : new Color(0.13f, 0.17f, 0.24f, 1f);

                Outline ol = kv.Value.GetComponent<Outline>();
                if (ol != null)
                    ol.effectColor = active ? new Color(1f, 0.90f, 0.45f, 0.95f) : new Color(0.45f, 0.55f, 0.68f, 0.35f);
            }

            for (int i = 0; i < _spawnedBranchObjects.Count; i++)
                Destroy(_spawnedBranchObjects[i]);
            _spawnedBranchObjects.Clear();

            if (!_sectors.TryGetValue(_activeSector, out List<SkillBranchDef> branches))
                return;

            int points = PlayerProgression.SkillPoints;

            for (int b = 0; b < branches.Count; b++)
            {
                SkillBranchDef branch = branches[b];
                GameObject row = new GameObject("BranchRow_" + b, typeof(RectTransform));
                row.transform.SetParent(_branchesContainer, false);
                Image rowBg = row.AddComponent<Image>();
                rowBg.color = new Color(0.07f, 0.09f, 0.13f, 0.88f);
                Outline rowOl = row.AddComponent<Outline>();
                rowOl.effectColor = new Color(0.32f, 0.62f, 0.90f, 0.25f);
                rowOl.effectDistance = new Vector2(1.2f, -1.2f);
                _spawnedBranchObjects.Add(row);

                // Etykieta gałęzi w lewym górnym rogu wiersza (duża, wyraźna czcionka)
                GameObject hdrGo = CreateRect("BranchTitle", row.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-32f, 34f));
                TextMeshProUGUI hdrTmp = hdrGo.AddComponent<TextMeshProUGUI>();
                hdrTmp.text = $"<color=#FBBF24><b>{branch.branchName}</b></color>";
                hdrTmp.fontSize = 20;
                hdrTmp.alignment = TextAlignmentOptions.Left;
                hdrTmp.raycastTarget = false;

                // Poziomy układ: Węzeł 1 ═══► Węzeł 2 ═══► (Węzeł 3)
                GameObject chain = CreateRect("NodeChain", row.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                RectTransform chainRt = chain.GetComponent<RectTransform>();
                chainRt.offsetMin = new Vector2(18f, 16f);
                chainRt.offsetMax = new Vector2(-18f, -48f);

                HorizontalLayoutGroup chHlg = chain.AddComponent<HorizontalLayoutGroup>();
                chHlg.spacing = 0f;
                chHlg.childAlignment = TextAnchor.MiddleCenter;
                chHlg.childControlWidth = true;
                chHlg.childControlHeight = true;
                chHlg.childForceExpandWidth = false;
                chHlg.childForceExpandHeight = true;

                for (int n = 0; n < branch.nodes.Count; n++)
                {
                    SkillNodeDef node = branch.nodes[n];
                    bool prevUnlocked = true;
                    if (n > 0)
                    {
                        SkillNodeDef prevNode = branch.nodes[n - 1];
                        prevUnlocked = prevNode.getLevel() >= 1;

                        // Graficzne połączenie (linia + grot strzałki) między węzłem poprzednim a obecnym
                        BuildConnector(chain.transform, prevUnlocked);
                    }

                    BuildNodeCard(chain.transform, node, prevUnlocked, points);
                }
            }
        }

        private static void BuildConnector(Transform parent, bool unlocked)
        {
            GameObject conn = new GameObject("BranchConnector", typeof(RectTransform));
            conn.transform.SetParent(parent, false);
            LayoutElement le = conn.AddComponent<LayoutElement>();
            le.preferredWidth = 84f;
            le.minWidth = 64f;
            le.flexibleWidth = 0f;

            // Gruba, kontrastowa linia łącząca (odblokowana = jasny cyjan/złoto, zablokowana = ciemnoszary)
            GameObject line = CreateRect("Line", conn.transform, new Vector2(0f, 0.5f), new Vector2(0.76f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 10f));
            Image lineImg = line.AddComponent<Image>();
            lineImg.color = unlocked ? new Color(0.24f, 0.84f, 1.0f, 1f) : new Color(0.26f, 0.29f, 0.36f, 0.72f);

            // Duży, wyraźny grot strzałki ►
            GameObject arrow = CreateRect("Arrow", conn.transform, new Vector2(0.68f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 36f));
            TextMeshProUGUI arrowTxt = arrow.AddComponent<TextMeshProUGUI>();
            arrowTxt.text = "►";
            arrowTxt.fontSize = 34;
            arrowTxt.alignment = TextAlignmentOptions.Center;
            arrowTxt.color = unlocked ? new Color(0.24f, 0.84f, 1.0f, 1f) : new Color(0.32f, 0.35f, 0.42f, 0.80f);
            arrowTxt.raycastTarget = false;
        }

        private void BuildNodeCard(Transform parent, SkillNodeDef node, bool reqMet, int points)
        {
            int level = node.getLevel();
            bool isMax = level >= node.maxLevel;

            GameObject card = new GameObject("Node_" + node.id, typeof(RectTransform));
            card.transform.SetParent(parent, false);
            LayoutElement le = card.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 220f;

            Color bgCol;
            Color borderCol;
            if (!reqMet)
            {
                bgCol = new Color(0.09f, 0.10f, 0.13f, 0.86f);
                borderCol = new Color(0.35f, 0.37f, 0.43f, 0.50f);
            }
            else if (isMax)
            {
                bgCol = new Color(0.10f, 0.28f, 0.17f, 0.96f);
                borderCol = new Color(0.28f, 0.90f, 0.50f, 0.95f);
            }
            else if (level > 0)
            {
                bgCol = new Color(0.11f, 0.22f, 0.34f, 0.96f);
                borderCol = new Color(0.25f, 0.74f, 0.98f, 0.95f);
            }
            else
            {
                bgCol = new Color(0.14f, 0.17f, 0.24f, 0.96f);
                borderCol = new Color(0.95f, 0.72f, 0.24f, 0.75f);
            }

            Image bg = card.AddComponent<Image>();
            bg.color = bgCol;
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = borderCol;
            ol.effectDistance = new Vector2(2f, -2f);
            ol.useGraphicAlpha = false;

            string levelBadge = isMax
                ? $"<color=#4ADE80><b>[{level}/{node.maxLevel} MAKS]</b></color>"
                : (reqMet ? $"<color=#38BDF8><b>[{level}/{node.maxLevel}]</b></color>" : "<color=#94A3B8><b>[ZABLOKOWANE]</b></color>");

            string bodyText = $"{levelBadge}  <b>{node.title}</b>\n" +
                              $"<size=86%><color=#E2E8F0>{node.description}</color></size>\n" +
                              $"<size=90%><color=#FDE047><b>{node.getBonusText()}</b></color></size>";

            if (!reqMet && !string.IsNullOrEmpty(node.requiredPrevTitle))
                bodyText += $"\n<size=84%><color=#F87171><b>Wymaga: {node.requiredPrevTitle} (poz. 1+)</b></color></size>";

            GameObject textGo = CreateRect("Info", card.transform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = bodyText;
            tmp.fontSize = 20;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.margin = new Vector4(16f, 12f, 16f, 6f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = reqMet ? Color.white : new Color(0.72f, 0.76f, 0.82f, 0.92f);
            tmp.raycastTarget = false;

            // Duży, czytelny przycisk ulepszenia u dołu węzła
            GameObject btnGo = CreateRect("UpgradeBtn", card.transform, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.26f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            Image btnImg = btnGo.AddComponent<Image>();
            Button btn = btnGo.AddComponent<Button>();

            bool canBuy = reqMet && !isMax && points >= 1;
            btn.interactable = canBuy;
            btnImg.color = isMax
                ? new Color(0.16f, 0.48f, 0.26f, 0.95f)
                : (canBuy ? new Color(0.86f, 0.56f, 0.14f, 1f) : new Color(0.20f, 0.22f, 0.26f, 0.88f));

            string btnLabel = !reqMet ? "ZABLOKOWANE" : (isMax ? "MAKS. POZIOM" : (points >= 1 ? "ULEPSZ (1 PKT)" : "BRAK PKT (1 PKT)"));
            TMP_Text btnTxt = CreateText("BtnLabel", btnGo.transform, $"<b>{btnLabel}</b>", 18, TextAlignmentOptions.Center);
            btnTxt.textWrappingMode = TextWrappingModes.NoWrap;
            btnTxt.color = canBuy || isMax ? Color.white : new Color(0.75f, 0.78f, 0.84f, 0.9f);

            btn.onClick.AddListener(() =>
            {
                if (node.tryUpgrade != null && node.tryUpgrade())
                {
                    if (skillUpgradeClip != null && _audioSource != null)
                        _audioSource.PlayOneShot(skillUpgradeClip, 0.82f);
                    RefreshCurrentSector();
                }
            });
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align)
        {
            GameObject go = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
