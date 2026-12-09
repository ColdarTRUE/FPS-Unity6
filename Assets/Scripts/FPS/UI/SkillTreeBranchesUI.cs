using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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

        // Krótki feedback wizualny wyłącznie dla pojedynczego klikniętego węzła
        private string _lastUpgradedNodeId;
        private float _lastUpgradedFlashUntil;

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
            ClearTemporaryHighlightsAndSelection();
            PlayerProgression.OnProgressionChanged += RefreshCurrentSector;
            RefreshCurrentSector();
        }

        private void OnDisable()
        {
            PlayerProgression.OnProgressionChanged -= RefreshCurrentSector;
            ClearTemporaryHighlightsAndSelection();
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(_lastUpgradedNodeId) && Time.unscaledTime >= _lastUpgradedFlashUntil)
            {
                _lastUpgradedNodeId = null;
                _lastUpgradedFlashUntil = 0f;
                RefreshCurrentSector();
            }
        }

        public void ClearTemporaryHighlightsAndSelection()
        {
            _lastUpgradedNodeId = null;
            _lastUpgradedFlashUntil = 0f;

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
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
                },
                new SkillBranchDef
                {
                    branchName = "GAŁĄŹ MEDYCZNA (APTECZKA)",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "medkit_heal", title = "Leczenie apteczki", description = "+10 HP przywracanego zdrowia z apteczki na poziom (baza 35 HP).",
                            getLevel = () => PlayerProgression.MedkitHealLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetMedkitHealBonus():0} HP ({35 + PlayerProgression.GetMedkitHealBonus():0} HP)",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMedkitHeal(1)
                        },
                        new SkillNodeDef
                        {
                            id = "medkit_speed", title = "Szybka aplikacja", description = "-10% czasu użycia apteczki na poziom (maks. -50%).",
                            requiredPrevId = "medkit_heal", requiredPrevTitle = "Leczenie apteczki",
                            getLevel = () => PlayerProgression.MedkitSpeedLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.MedkitSpeedLevel * 10}% czasu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMedkitSpeed(1)
                        },
                        new SkillNodeDef
                        {
                            id = "medkit_cap_drop", title = "Zapas i drop apteczek", description = "+1 maks. apteczka w slocie oraz +20% szansy na dodatkową apteczkę ze skrzynki.",
                            requiredPrevId = "medkit_speed", requiredPrevTitle = "Szybka aplikacja",
                            getLevel = () => PlayerProgression.MedkitCapacityDropLevel, maxLevel = PlayerProgression.MaxMedkitCapacityDropLevel,
                            getBonusText = () => $"Maks. {3 + PlayerProgression.GetMedkitMaxCapacityBonus()} szt. | +{Mathf.RoundToInt(PlayerProgression.GetMedkitBonusDropChance() * 100f)}% drop",
                            tryUpgrade = () => PlayerProgression.TryUpgradeMedkitCapacityDrop(1)
                        }
                    }
                }
            };

            // ==================== SEKTOR 2: PUŁAPKI (Osobno: Podłogowa i Ścienna prądowa) ====================
            _sectors[SkillSectorId.Traps] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "PUŁAPKA PODŁOGOWA (DREWNIANA)",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "floor_trap_dur", title = "Wytrzymałość podłogowej", description = "+10 użyć dla wszystkich pułapek podłogowych (istniejących i nowych).",
                            getLevel = () => PlayerProgression.TrapDurabilityLevel, maxLevel = PlayerProgression.MaxTrapDurabilityLevel,
                            getBonusText = () => $"+{PlayerProgression.GetTrapDurabilityBonus()} użyć",
                            tryUpgrade = () => PlayerProgression.TryUpgradeTrapDurability(1)
                        },
                        new SkillNodeDef
                        {
                            id = "floor_trap_size", title = "Rozmiar podłogowej", description = "+20% rozmiaru i strefy rażenia pułapki podłogowej.",
                            requiredPrevId = "floor_trap_dur", requiredPrevTitle = "Wytrzymałość podłogowej",
                            getLevel = () => PlayerProgression.FloorTrapSizeLevel, maxLevel = PlayerProgression.MaxFloorTrapSizeLevel,
                            getBonusText = () => $"+{PlayerProgression.FloorTrapSizeLevel * 20}% rozmiaru",
                            tryUpgrade = () => PlayerProgression.TryUpgradeFloorTrapSize(1)
                        },
                        new SkillNodeDef
                        {
                            id = "floor_trap_dmg", title = "Obrażenia podłogowej", description = "+3 DMG na każdy tick pułapki podłogowej.",
                            requiredPrevId = "floor_trap_size", requiredPrevTitle = "Rozmiar podłogowej",
                            getLevel = () => PlayerProgression.TrapDamageLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetTrapDamageBonus():0} DMG",
                            tryUpgrade = () => PlayerProgression.TryUpgradeTrapDamage(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "PUŁAPKA ŚCIENNA (PRĄDOWA)",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "wall_trap_dur", title = "Wytrzymałość ściennej", description = "+8 użyć dla wszystkich pułapek prądowych (istniejących i nowych).",
                            getLevel = () => PlayerProgression.ElectricTrapDurabilityLevel, maxLevel = PlayerProgression.MaxTrapDurabilityLevel,
                            getBonusText = () => $"+{PlayerProgression.GetElectricTrapDurabilityBonus()} użyć",
                            tryUpgrade = () => PlayerProgression.TryUpgradeElectricTrapDurability(1)
                        },
                        new SkillNodeDef
                        {
                            id = "wall_trap_dmg", title = "Obrażenia ściennej", description = "+4 DMG na każdy impuls pułapki prądowej.",
                            requiredPrevId = "wall_trap_dur", requiredPrevTitle = "Wytrzymałość ściennej",
                            getLevel = () => PlayerProgression.ElectricTrapDamageLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.GetElectricTrapDamageBonus():0} DMG",
                            tryUpgrade = () => PlayerProgression.TryUpgradeElectricTrapDamage(1)
                        },
                        new SkillNodeDef
                        {
                            id = "skill_slow", title = "Spowolnienie wrogów", description = "Spowalnia trafionych wrogów do 25% (5/5).",
                            requiredPrevId = "wall_trap_dmg", requiredPrevTitle = "Obrażenia ściennej",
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

            // ==================== SEKTOR 4: BROŃ PALNA (Osobno: Pistolet i Karabin) ====================
            _sectors[SkillSectorId.Firearms] = new List<SkillBranchDef>
            {
                new SkillBranchDef
                {
                    branchName = "PISTOLET",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "pistol_dmg", title = "Obrażenia pistoletu", description = "+6% obrażeń każdego strzału z pistoletu.",
                            getLevel = () => PlayerProgression.PistolDamageSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.PistolDamageSkillLevel * 6}% DMG pistoletu",
                            tryUpgrade = () => PlayerProgression.TryUpgradePistolDamageSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "pistol_reload", title = "Przeładowanie pistoletu", description = "-7% czasu przeładowania pistoletu na poziom.",
                            requiredPrevId = "pistol_dmg", requiredPrevTitle = "Obrażenia pistoletu",
                            getLevel = () => PlayerProgression.PistolReloadSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.PistolReloadSkillLevel * 7}% czasu",
                            tryUpgrade = () => PlayerProgression.TryUpgradePistolReloadSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "pistol_mag_recoil", title = "Magazynek, odrzut i celność pistoletu", description = "+1 nabój, -6% odrzutu oraz -6% rozrzutu pistoletu na poziom.",
                            requiredPrevId = "pistol_reload", requiredPrevTitle = "Przeładowanie pistoletu",
                            getLevel = () => PlayerProgression.PistolMagRecoilSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.PistolMagRecoilSkillLevel} nab. | -{PlayerProgression.PistolMagRecoilSkillLevel * 6}% odrz. i rozrz.",
                            tryUpgrade = () => PlayerProgression.TryUpgradePistolMagRecoilSkill(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "KARABIN",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "rifle_dmg", title = "Obrażenia karabinu", description = "+6% obrażeń każdego strzału z karabinu.",
                            getLevel = () => PlayerProgression.RifleDamageSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.RifleDamageSkillLevel * 6}% DMG karabinu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeRifleDamageSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "rifle_recoil", title = "Kontrola odrzutu i celność karabinu", description = "-7% odrzutu oraz -7% rozrzutu karabinu przy ogniu ciągłym.",
                            requiredPrevId = "rifle_dmg", requiredPrevTitle = "Obrażenia karabinu",
                            getLevel = () => PlayerProgression.RifleRecoilSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"-{PlayerProgression.RifleRecoilSkillLevel * 7}% odrzutu i rozrzutu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeRifleRecoilSkill(1)
                        },
                        new SkillNodeDef
                        {
                            id = "rifle_mag_reload", title = "Magazynek i przeładowanie karabinu", description = "+2 naboje w magazynku oraz -5% czasu przeładowania.",
                            requiredPrevId = "rifle_recoil", requiredPrevTitle = "Kontrola odrzutu karabinu",
                            getLevel = () => PlayerProgression.RifleMagReloadSkillLevel, maxLevel = PlayerProgression.MaxSectorTierLevel,
                            getBonusText = () => $"+{PlayerProgression.RifleMagReloadSkillLevel * 2} nab. | -{PlayerProgression.RifleMagReloadSkillLevel * 5}% czasu",
                            tryUpgrade = () => PlayerProgression.TryUpgradeRifleMagReloadSkill(1)
                        }
                    }
                },
                new SkillBranchDef
                {
                    branchName = "PRECYZJA / HEADSHOTY",
                    nodes =
                    {
                        new SkillNodeDef
                        {
                            id = "headshot_mastery", title = "Headshoty (Trafienia w głowę)",
                            description = "Odblokowuje bonus obrażeń za trafienie w głowę: 1/5 = 1.10x, 2/5 = 1.20x, 3/5 = 1.30x, 4/5 = 1.40x, 5/5 = 1.50x.",
                            getLevel = () => PlayerProgression.HeadshotMasteryLevel, maxLevel = PlayerProgression.MaxHeadshotMasteryLevel,
                            getBonusText = () => PlayerProgression.IsHeadshotUnlocked
                                ? $"Mnożnik: {PlayerProgression.GetHeadshotMultiplier():0.00}x"
                                : "Zablokowane (1.00x)",
                            tryUpgrade = () => PlayerProgression.TryUpgradeHeadshotMastery(1)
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

            // Wyłączamy raycastTarget na dekoracyjnym tle samego skillsSubPanel, aby nie blokował żadnych przycisków
            Image subBg = GetComponent<Image>();
            if (subBg != null) subBg.raycastTarget = false;

            // Wyłączamy wszelkie stare LayoutGroupy na skillsSubPanel, aby nie ściskały paska sektorów w wąską kolumnę
            foreach (LayoutGroup lg in GetComponents<LayoutGroup>())
                lg.enabled = false;

            // Ukrywamy stare płaskie kafelki (jeśli były dziećmi skillsSubPanel)
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(false);

            // Szeroki, poziomy pasek 4 sektorów u góry planszy drzewka (pełne, niełamiące się etykiety)
            GameObject tabBar = CreateRect("SectorTabsBar", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(-24f, 50f));
            HorizontalLayoutGroup hlg = tabBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.padding = new RectOffset(6, 6, 3, 3);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            _sectorTabsBar = tabBar.transform;

            CreateSectorTab(SkillSectorId.Player, "GRACZ");
            CreateSectorTab(SkillSectorId.Traps, "PUŁAPKI");
            CreateSectorTab(SkillSectorId.Bat, "PAŁKA");
            CreateSectorTab(SkillSectorId.Firearms, "BROŃ PALNA");

            // Kompaktowy, wyśrodkowany kontener na 2 czytelne gałęzie drzewka (bez rozciągania na siłę)
            GameObject box = CreateRect("BranchesBoard", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.offsetMin = new Vector2(16f, 14f);
            rt.offsetMax = new Vector2(-16f, -64f);
            VerticalLayoutGroup vlg = box.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 20f;
            vlg.padding = new RectOffset(8, 8, 10, 10);
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _branchesContainer = box.transform;
        }

        private void CreateSectorTab(SkillSectorId sector, string label)
        {
            GameObject go = new GameObject("SectorTab_" + sector, typeof(RectTransform));
            go.transform.SetParent(_sectorTabsBar, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minWidth = 160f;
            le.preferredHeight = 44f;

            Image img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.18f, 0.25f, 1f);
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(1f, 1f, 1f, 0.25f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            Button btn = go.AddComponent<Button>();
            ConfigureCleanButtonColors(btn);
            btn.onClick.AddListener(() => SelectSector(sector));

            TMP_Text txt = CreateText("Label", go.transform, $"<b>{label}</b>", 18, TextAlignmentOptions.Center);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.color = Color.white;
            _sectorButtons[sector] = btn;
        }

        public void SelectSector(SkillSectorId sector)
        {
            _activeSector = sector;
            ClearTemporaryHighlightsAndSelection();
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
                LayoutElement rowLe = row.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 225f;
                rowLe.minHeight = 200f;

                Image rowBg = row.AddComponent<Image>();
                rowBg.color = new Color(0.07f, 0.09f, 0.13f, 0.88f);
                rowBg.raycastTarget = false;
                Outline rowOl = row.AddComponent<Outline>();
                rowOl.effectColor = new Color(0.32f, 0.62f, 0.90f, 0.26f);
                rowOl.effectDistance = new Vector2(1.2f, -1.2f);
                _spawnedBranchObjects.Add(row);

                // Etykieta gałęzi w lewym górnym rogu wiersza
                GameObject hdrGo = CreateRect("BranchTitle", row.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-28f, 28f));
                TextMeshProUGUI hdrTmp = hdrGo.AddComponent<TextMeshProUGUI>();
                hdrTmp.text = $"<color=#FBBF24><b>{branch.branchName}</b></color>";
                hdrTmp.fontSize = 17;
                hdrTmp.alignment = TextAlignmentOptions.Left;
                hdrTmp.raycastTarget = false;

                // Poziomy układ wyśrodkowanych, kompaktowych węzłów: Węzeł 1 ══► Węzeł 2 ══► (Węzeł 3)
                GameObject chain = CreateRect("NodeChain", row.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                RectTransform chainRt = chain.GetComponent<RectTransform>();
                chainRt.offsetMin = new Vector2(16f, 12f);
                chainRt.offsetMax = new Vector2(-16f, -38f);

                HorizontalLayoutGroup chHlg = chain.AddComponent<HorizontalLayoutGroup>();
                chHlg.spacing = 0f;
                chHlg.childAlignment = TextAnchor.MiddleCenter;
                chHlg.childControlWidth = true;
                chHlg.childControlHeight = false;
                chHlg.childForceExpandWidth = false;
                chHlg.childForceExpandHeight = false;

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
            le.preferredWidth = 66f;
            le.minWidth = 52f;
            le.preferredHeight = 40f;
            le.flexibleWidth = 0f;

            // Wyraźna linia łącząca (odblokowana = cyjan, zablokowana = ciemnoszary)
            GameObject line = CreateRect("Line", conn.transform, new Vector2(0f, 0.5f), new Vector2(0.76f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 7f));
            Image lineImg = line.AddComponent<Image>();
            lineImg.color = unlocked ? new Color(0.24f, 0.84f, 1.0f, 1f) : new Color(0.28f, 0.31f, 0.38f, 0.72f);

            // Grot strzałki ►
            GameObject arrow = CreateRect("Arrow", conn.transform, new Vector2(0.68f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 28f));
            TextMeshProUGUI arrowTxt = arrow.AddComponent<TextMeshProUGUI>();
            arrowTxt.text = "►";
            arrowTxt.fontSize = 26;
            arrowTxt.alignment = TextAlignmentOptions.Center;
            arrowTxt.color = unlocked ? new Color(0.24f, 0.84f, 1.0f, 1f) : new Color(0.34f, 0.37f, 0.44f, 0.80f);
            arrowTxt.raycastTarget = false;
        }

        private void BuildNodeCard(Transform parent, SkillNodeDef node, bool reqMet, int points)
        {
            int level = node.getLevel();
            bool isMax = level >= node.maxLevel;
            bool isJustUpgraded = !string.IsNullOrEmpty(_lastUpgradedNodeId)
                && _lastUpgradedNodeId == node.id
                && Time.unscaledTime < _lastUpgradedFlashUntil;

            GameObject card = new GameObject("Node_" + node.id, typeof(RectTransform));
            card.transform.SetParent(parent, false);
            LayoutElement le = card.AddComponent<LayoutElement>();
            le.preferredWidth = 315f;
            le.minWidth = 250f;
            le.preferredHeight = 166f;
            le.flexibleWidth = 0f;

            Color bgCol;
            Color borderCol;
            if (isJustUpgraded)
            {
                bgCol = new Color(0.12f, 0.32f, 0.20f, 0.98f);
                borderCol = new Color(0.32f, 0.96f, 0.54f, 1f);
            }
            else if (!reqMet)
            {
                bgCol = new Color(0.09f, 0.10f, 0.13f, 0.88f);
                borderCol = new Color(0.34f, 0.36f, 0.42f, 0.50f);
            }
            else if (isMax)
            {
                bgCol = new Color(0.10f, 0.25f, 0.16f, 0.96f);
                borderCol = new Color(0.28f, 0.86f, 0.48f, 0.92f);
            }
            else if (level > 0)
            {
                bgCol = new Color(0.11f, 0.20f, 0.30f, 0.96f);
                borderCol = new Color(0.28f, 0.72f, 0.96f, 0.88f);
            }
            else
            {
                bgCol = new Color(0.13f, 0.16f, 0.22f, 0.96f);
                borderCol = new Color(0.42f, 0.52f, 0.66f, 0.65f);
            }

            Image bg = card.AddComponent<Image>();
            bg.color = bgCol;
            bg.raycastTarget = false;
            Outline ol = card.AddComponent<Outline>();
            ol.effectColor = borderCol;
            ol.effectDistance = new Vector2(1.8f, -1.8f);
            ol.useGraphicAlpha = false;

            string levelBadge = isMax
                ? $"<color=#4ADE80><b>[{level}/{node.maxLevel} MAKS]</b></color>"
                : (reqMet ? $"<color=#38BDF8><b>[{level}/{node.maxLevel}]</b></color>" : "<color=#94A3B8><b>[ZABLOKOWANE]</b></color>");

            string bodyText = $"{levelBadge}  <b>{node.title}</b>\n" +
                              $"<size=84%><color=#CBD5E1>{node.description}</color></size>\n" +
                              $"<size=88%><color=#FDE047><b>{node.getBonusText()}</b></color></size>";

            if (!reqMet && !string.IsNullOrEmpty(node.requiredPrevTitle))
                bodyText += $"\n<size=80%><color=#F87171><b>Wymaga: {node.requiredPrevTitle} (poz. 1+)</b></color></size>";

            GameObject textGo = CreateRect("Info", card.transform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = bodyText;
            tmp.fontSize = 16;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.margin = new Vector4(12f, 8f, 12f, 4f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = reqMet ? Color.white : new Color(0.70f, 0.74f, 0.80f, 0.92f);
            tmp.raycastTarget = false;

            // Przycisk ulepszenia: stonowany niebieski w spoczynku, podświetlenie TYLKO dla klikniętego węzła
            GameObject btnGo = CreateRect("UpgradeBtn", card.transform, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.27f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            Image btnImg = btnGo.AddComponent<Image>();
            Button btn = btnGo.AddComponent<Button>();
            ConfigureCleanButtonColors(btn);

            bool canBuy = reqMet && !isMax && points >= 1;
            btn.interactable = canBuy;

            if (isJustUpgraded)
                btnImg.color = new Color(0.24f, 0.78f, 0.42f, 1f);
            else if (isMax)
                btnImg.color = new Color(0.16f, 0.42f, 0.24f, 0.95f);
            else if (canBuy)
                btnImg.color = new Color(0.18f, 0.38f, 0.58f, 1f);
            else
                btnImg.color = new Color(0.19f, 0.21f, 0.26f, 0.88f);

            // Natychmiastowy reset koloru bez animacji przejścia (eliminuje rozbłysk przy zmianie zakładki)
            btnImg.CrossFadeColor(Color.white, 0f, true, true);

            string btnLabel = isJustUpgraded
                ? "ULEPSZONO!"
                : (!reqMet ? "ZABLOKOWANE" : (isMax ? "MAKS. POZIOM" : (points >= 1 ? "ULEPSZ (1 PKT)" : "BRAK PKT (1 PKT)")));

            TMP_Text btnTxt = CreateText("BtnLabel", btnGo.transform, $"<b>{btnLabel}</b>", 15, TextAlignmentOptions.Center);
            btnTxt.textWrappingMode = TextWrappingModes.NoWrap;
            btnTxt.color = canBuy || isMax || isJustUpgraded ? Color.white : new Color(0.72f, 0.76f, 0.82f, 0.88f);

            string capturedNodeId = node.id;
            btn.onClick.AddListener(() =>
            {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);

                if (node.tryUpgrade != null && node.tryUpgrade())
                {
                    _lastUpgradedNodeId = capturedNodeId;
                    _lastUpgradedFlashUntil = Time.unscaledTime + 0.45f;
                    if (skillUpgradeClip != null && _audioSource != null)
                        _audioSource.PlayOneShot(skillUpgradeClip, 0.82f);
                    RefreshCurrentSector();
                }
            });
        }

        private static void ConfigureCleanButtonColors(Button btn)
        {
            if (btn == null) return;
            // Wyłączamy ColorTint transition: eliminuje 100% rozbłysku / "świecenia" przycisków przy przełączaniu zakładek
            btn.transition = Selectable.Transition.None;

            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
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
