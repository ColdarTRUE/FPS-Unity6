using System.Collections.Generic;
using FPS.Systems;
using FPS.Systems.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje:
    /// 1) Materiał URP Mat_ElectricArc.mat na prefabie Trap_ElectricWall.prefab (koniec różowego ElectricArcVFX),
    /// 2) Przycisk REROLL w oknie Level Up oraz nowe karty (Zasięg zbierania, Ogłuszanie pałką) na SampleScene,
    /// 3) Rozbudowane Drzewko Umiejętności (6 węzłów: w tym Reroll 0/2 i Ogłuszanie pałką 0/5) oraz zakładkę INFINITY (od 20. poziomu) w MainMenu.
    /// Uruchamia się raz automatycznie po kompilacji w Edit Mode lub ręcznie z menu Tools -> FPS.
    /// </summary>
    [InitializeOnLoad]
    public static class ElectricFixRerollInfinityAutoSetup
    {
        private const string DonePrefKey = "FPS_ElectricFixRerollInfinityAutoSetup_v1_Done";

        static ElectricFixRerollInfinityAutoSetup()
        {
            if (EditorPrefs.GetBool(DonePrefKey, false))
                return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    return;

                if (EditorPrefs.GetBool(DonePrefKey, false))
                    return;

                ApplySetupInternal();
                EditorPrefs.SetBool(DonePrefKey, true);
            };
        }

        [MenuItem("Tools/FPS/Apply ElectricArc Fix, Reroll, Stun & Infinity Setup")]
        public static void ApplySetupMenu()
        {
            ApplySetupInternal();
            EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static void ApplySetupInternal()
        {
            // 1. Trwały materiał URP dla ElectricArcVFX (nigdy nie zostanie usunięty przy buildzie ani nie będzie różowy)
            Material arcMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Mat_ElectricArc.mat");
            if (arcMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Lit");
                arcMat = new Material(sh);
                Color cyan = new Color(0.25f, 0.88f, 1f, 1f);
                if (arcMat.HasProperty("_BaseColor")) arcMat.SetColor("_BaseColor", cyan);
                else if (arcMat.HasProperty("_Color")) arcMat.SetColor("_Color", cyan);
                AssetDatabase.CreateAsset(arcMat, "Assets/Materials/FPS/Mat_ElectricArc.mat");
            }

            string wallTrapPath = "Assets/Prefabs/FPS/Trap_ElectricWall.prefab";
            GameObject trapContents = PrefabUtility.LoadPrefabContents(wallTrapPath);
            if (trapContents != null)
            {
                ElectricWallTrap ewt = trapContents.GetComponent<ElectricWallTrap>();
                if (ewt != null)
                {
                    SerializedObject so = new SerializedObject(ewt);
                    so.FindProperty("electricArcMaterial").objectReferenceValue = arcMat;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(trapContents, wallTrapPath);
                PrefabUtility.UnloadPrefabContents(trapContents);
            }

            string originalScenePath = SceneManager.GetActiveScene().path;

            UpdateSampleScene();
            UpdateMainMenuScene();

            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(originalScenePath) && SceneManager.GetActiveScene().path != originalScenePath)
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[ElectricFixRerollInfinityAutoSetup] Zastosowano materiał URP Mat_ElectricArc, dodano przycisk Reroll, karty Zasięg zbierania i Ogłuszanie pałką oraz zakładkę Infinity w MainMenu.");
        }

        private static void UpdateSampleScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            // Usuwamy ewentualne stare wiszące obiekty ElectricArcVFX ze sceny
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go != null && go.name == "ElectricArcVFX")
                    Object.DestroyImmediate(go);
            }

            GameObject gameSystems = GameObject.Find("GameSystems");
            GameObject gameCanvas = GameObject.Find("GameCanvas");
            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");

            PlayerInteractor interactor = playerRig != null ? playerRig.GetComponent<PlayerInteractor>() : null;

            Button rerollBtn = null;
            TextMeshProUGUI rerollTxt = null;

            if (gameCanvas != null)
            {
                Transform upgradePanel = gameCanvas.transform.Find("UpgradePanel");
                if (upgradePanel != null)
                {
                    Transform oldReroll = upgradePanel.Find("RerollButton");
                    if (oldReroll != null) Object.DestroyImmediate(oldReroll.gameObject);

                    GameObject bGo = new GameObject("RerollButton", typeof(RectTransform), typeof(Image), typeof(Button));
                    bGo.layer = 5;
                    bGo.transform.SetParent(upgradePanel, false);
                    RectTransform brt = bGo.GetComponent<RectTransform>();
                    brt.anchorMin = new Vector2(0.5f, 0f);
                    brt.anchorMax = new Vector2(0.5f, 0f);
                    brt.pivot = new Vector2(0.5f, 0f);
                    brt.anchoredPosition = new Vector2(0f, 32f);
                    brt.sizeDelta = new Vector2(260f, 52f);
                    bGo.GetComponent<Image>().color = new Color(0.22f, 0.48f, 0.72f, 1f);

                    GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tGo.layer = 5;
                    tGo.transform.SetParent(bGo.transform, false);
                    RectTransform trt = tGo.GetComponent<RectTransform>();
                    trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                    rerollTxt = tGo.GetComponent<TextMeshProUGUI>();
                    rerollTxt.text = "REROLL (2/2)";
                    rerollTxt.fontSize = 20;
                    rerollTxt.fontStyle = FontStyles.Bold;
                    rerollTxt.alignment = TextAlignmentOptions.Center;
                    rerollTxt.color = Color.white;

                    rerollBtn = bGo.GetComponent<Button>();
                }
            }

            if (gameSystems != null)
            {
                UpgradeManager um = gameSystems.GetComponent<UpgradeManager>();
                if (um != null)
                {
                    um.playerInteractor = interactor;
                    um.rerollButton = rerollBtn;
                    um.rerollButtonText = rerollTxt;

                    if (um.upgradePool == null)
                        um.upgradePool = new List<UpgradeManager.UpgradeCardData>();

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.PickupRadius,
                        "Zasięg zbierania (+1.2 m)",
                        "Zwiększa promień automatycznego przyciągania i zbierania surowców oraz amunicji o +1.2 m.", 1.2f);

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.MeleeStun,
                        "Ogłuszanie pałką (+4% szansy)",
                        "Dodaje +4% szansy na ogłuszenie zombie na 1 s przy uderzeniu pałką (maks. 5 poziomów = +20%).", 4f);

                    EditorUtility.SetDirty(um);
                }
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static void UpdateMainMenuScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            GameObject canvasGo = GameObject.Find("MainMenuCanvas");
            if (canvasGo == null) return;

            MainMenuUI menuUI = canvasGo.GetComponent<MainMenuUI>();
            Transform skillPanelT = canvasGo.transform.Find("SkillTreePanel");
            if (menuUI == null || skillPanelT == null) return;

            RectTransform spRt = skillPanelT.GetComponent<RectTransform>();
            spRt.sizeDelta = new Vector2(1080f, 760f);

            // Sprzątanie poprzednich kontenerów
            string[] toRemove = { "SkillNodesGrid", "SkillSubTabHeader", "SkillsSubPanel", "InfinitySubPanel", "DodgeSkillNode" };
            for (int i = 0; i < toRemove.Length; i++)
            {
                Transform t = skillPanelT.Find(toRemove[i]);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            Transform hdr = skillPanelT.Find("HeaderText");
            if (hdr != null) hdr.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 335f);

            Transform pts = skillPanelT.Find("SkillPointsText");
            if (pts != null) pts.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 290f);

            Transform backBtn = skillPanelT.Find("BackButton");
            if (backBtn != null) backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -335f);

            // Pasek podzakładek: UMIEJĘTNOŚCI | INFINITY (Od 20 poz.)
            GameObject tabHeader = new GameObject("SkillSubTabHeader", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabHeader.layer = 5; tabHeader.transform.SetParent(skillPanelT, false);
            RectTransform thRt = tabHeader.GetComponent<RectTransform>();
            thRt.anchorMin = new Vector2(0.5f, 0.5f); thRt.anchorMax = new Vector2(0.5f, 0.5f);
            thRt.anchoredPosition = new Vector2(0f, 232f);
            thRt.sizeDelta = new Vector2(760f, 48f);
            HorizontalLayoutGroup hlg = tabHeader.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f; hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            Button skillsTabBtn = CreateHeaderTabButton(tabHeader.transform, "SkillsSubTabButton", "UMIEJĘTNOŚCI", new Color(0.22f, 0.42f, 0.68f), out _);
            Button infinityTabBtn = CreateHeaderTabButton(tabHeader.transform, "InfinitySubTabButton", "INFINITY (Od 20 poz.)", new Color(0.58f, 0.24f, 0.68f), out TextMeshProUGUI infTabTxt);

            // --- Podpanel 1: SkillsSubPanel (siatka 3x2 z 6 węzłami) ---
            GameObject skillsSubPanel = new GameObject("SkillsSubPanel", typeof(RectTransform), typeof(GridLayoutGroup));
            skillsSubPanel.layer = 5; skillsSubPanel.transform.SetParent(skillPanelT, false);
            RectTransform ssRt = skillsSubPanel.GetComponent<RectTransform>();
            ssRt.anchorMin = new Vector2(0.5f, 0.5f); ssRt.anchorMax = new Vector2(0.5f, 0.5f);
            ssRt.anchoredPosition = new Vector2(0f, -40f);
            ssRt.sizeDelta = new Vector2(1020f, 460f);

            GridLayoutGroup grid = skillsSubPanel.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(320f, 210f);
            grid.spacing = new Vector2(20f, 20f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            CreateSkillNodeCard(skillsSubPanel.transform, "DodgeSkillNode",
                "UNIKI / ODSKOK", "Odblokowuje szybki odskok pod klawiszem Lewy Alt.", "Poziom: 0/1",
                out Image dodgeBg, out Button dodgeBtn, out TextMeshProUGUI dodgeStatus, out _);

            CreateSkillNodeCard(skillsSubPanel.transform, "MeleeRangeSkillNode",
                "ZASIĘG PAŁKI", "+0.2 m zasięgu na poziom (maks. +1.0 m).", "Poziom: 0/5 (+0.0 m)",
                out Image rangeBg, out Button rangeBtn, out TextMeshProUGUI rangeStatus, out TextMeshProUGUI rangeLevel);

            CreateSkillNodeCard(skillsSubPanel.transform, "TrapDurabilitySkillNode",
                "WYTRZYMAŁOŚĆ PUŁAPEK", "+10 użyć dla kolejnych pułapek (maks. +40).", "Poziom: 0/4 (+0 użyć)",
                out Image durBg, out Button durBtn, out TextMeshProUGUI durStatus, out TextMeshProUGUI durLevel);

            CreateSkillNodeCard(skillsSubPanel.transform, "FloorTrapSizeSkillNode",
                "ROZMIAR PUŁAPKI PODŁ.", "+20% rozmiaru na poziom (maks. 2x przy 5/5).", "Poziom: 0/5 (+0%)",
                out Image sizeBg, out Button sizeBtn, out TextMeshProUGUI sizeStatus, out TextMeshProUGUI sizeLevel);

            CreateSkillNodeCard(skillsSubPanel.transform, "RerollSkillNode",
                "REROLL ULEPSZEŃ", "Pozwala przelosować karty Level Up na arenie (do 2x).", "Poziom: 0/2 (0 rerolli)",
                out Image rerollBg, out Button rerollBtn, out TextMeshProUGUI rerollStatus, out TextMeshProUGUI rerollLevel);

            CreateSkillNodeCard(skillsSubPanel.transform, "MeleeStunSkillNode",
                "OGŁUSZANIE PAŁKĄ", "+4% szansy na ogłuszenie na 1s (5/5 = 20%).", "Poziom: 0/5 (0%)",
                out Image stunBg, out Button stunBtn, out TextMeshProUGUI stunStatus, out TextMeshProUGUI stunLevel);

            // --- Podpanel 2: InfinitySubPanel (od 20. poziomu — 2 nieskończone ulepszenia) ---
            GameObject infinitySubPanel = new GameObject("InfinitySubPanel", typeof(RectTransform));
            infinitySubPanel.layer = 5; infinitySubPanel.transform.SetParent(skillPanelT, false);
            RectTransform isRt = infinitySubPanel.GetComponent<RectTransform>();
            isRt.anchorMin = new Vector2(0.5f, 0.5f); isRt.anchorMax = new Vector2(0.5f, 0.5f);
            isRt.anchoredPosition = new Vector2(0f, -40f);
            isRt.sizeDelta = new Vector2(960f, 440f);

            TextMeshProUGUI infInfoTxt = CreateCardText(infinitySubPanel.transform, "InfinityHeaderInfo",
                "Nieskończone stałe ulepszenia za Punkty Umiejętności:", 20f, FontStyles.Bold, new Color(0.92f, 0.72f, 1f),
                new Vector2(0f, 165f), new Vector2(880f, 44f));

            GameObject infGridGo = new GameObject("InfinityCardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            infGridGo.layer = 5; infGridGo.transform.SetParent(infinitySubPanel.transform, false);
            RectTransform igRt = infGridGo.GetComponent<RectTransform>();
            igRt.anchorMin = new Vector2(0.5f, 0.5f); igRt.anchorMax = new Vector2(0.5f, 0.5f);
            igRt.anchoredPosition = new Vector2(0f, -10f);
            igRt.sizeDelta = new Vector2(820f, 250f);
            HorizontalLayoutGroup infHlg = infGridGo.GetComponent<HorizontalLayoutGroup>();
            infHlg.spacing = 36f; infHlg.childControlWidth = true; infHlg.childControlHeight = true;
            infHlg.childForceExpandWidth = true; infHlg.childForceExpandHeight = true;

            CreateSkillNodeCard(infGridGo.transform, "InfinityRangeCard",
                "INFINITY: ZASIĘG PAŁKI", "Stały bonus +0.1 m zasięgu pałki na każdy zakup (bez limitu).", "Zakupiono: 0 (+0.0 m)",
                out Image infRangeBg, out Button infRangeBtn, out TextMeshProUGUI infRangeStatus, out TextMeshProUGUI infRangeLvl);
            infRangeBg.color = new Color(0.26f, 0.16f, 0.34f, 0.95f);

            CreateSkillNodeCard(infGridGo.transform, "InfinityDamageCard",
                "INFINITY: OBRAŻENIA PAŁKI", "Stały bonus +1 DMG obrażeń pałki na każdy zakup (bez limitu).", "Zakupiono: 0 (+0 DMG)",
                out Image infDmgBg, out Button infDmgBtn, out TextMeshProUGUI infDmgStatus, out TextMeshProUGUI infDmgLvl);
            infDmgBg.color = new Color(0.32f, 0.16f, 0.24f, 0.95f);

            infinitySubPanel.SetActive(false);

            // Podpięcie wszystkich referencji do MainMenuUI
            SerializedObject soMenu = new SerializedObject(menuUI);
            soMenu.FindProperty("skillsSubTabButton").objectReferenceValue = skillsTabBtn;
            soMenu.FindProperty("infinitySubTabButton").objectReferenceValue = infinityTabBtn;
            soMenu.FindProperty("infinityTabButtonText").objectReferenceValue = infTabTxt;
            soMenu.FindProperty("skillsSubPanel").objectReferenceValue = skillsSubPanel;
            soMenu.FindProperty("infinitySubPanel").objectReferenceValue = infinitySubPanel;

            soMenu.FindProperty("unlockDodgeButton").objectReferenceValue = dodgeBtn;
            soMenu.FindProperty("dodgeStatusText").objectReferenceValue = dodgeStatus;
            soMenu.FindProperty("dodgeNodeBackground").objectReferenceValue = dodgeBg;

            soMenu.FindProperty("upgradeMeleeRangeButton").objectReferenceValue = rangeBtn;
            soMenu.FindProperty("meleeRangeStatusText").objectReferenceValue = rangeStatus;
            soMenu.FindProperty("meleeRangeLevelText").objectReferenceValue = rangeLevel;
            soMenu.FindProperty("meleeRangeNodeBackground").objectReferenceValue = rangeBg;

            soMenu.FindProperty("upgradeTrapDurabilityButton").objectReferenceValue = durBtn;
            soMenu.FindProperty("trapDurabilityStatusText").objectReferenceValue = durStatus;
            soMenu.FindProperty("trapDurabilityLevelText").objectReferenceValue = durLevel;
            soMenu.FindProperty("trapDurabilityNodeBackground").objectReferenceValue = durBg;

            soMenu.FindProperty("upgradeFloorTrapSizeButton").objectReferenceValue = sizeBtn;
            soMenu.FindProperty("floorTrapSizeStatusText").objectReferenceValue = sizeStatus;
            soMenu.FindProperty("floorTrapSizeLevelText").objectReferenceValue = sizeLevel;
            soMenu.FindProperty("floorTrapSizeNodeBackground").objectReferenceValue = sizeBg;

            soMenu.FindProperty("upgradeRerollButton").objectReferenceValue = rerollBtn;
            soMenu.FindProperty("rerollStatusText").objectReferenceValue = rerollStatus;
            soMenu.FindProperty("rerollLevelText").objectReferenceValue = rerollLevel;
            soMenu.FindProperty("rerollNodeBackground").objectReferenceValue = rerollBg;

            soMenu.FindProperty("upgradeMeleeStunButton").objectReferenceValue = stunBtn;
            soMenu.FindProperty("meleeStunStatusText").objectReferenceValue = stunStatus;
            soMenu.FindProperty("meleeStunLevelText").objectReferenceValue = stunLevel;
            soMenu.FindProperty("meleeStunNodeBackground").objectReferenceValue = stunBg;

            soMenu.FindProperty("infinityHeaderInfoText").objectReferenceValue = infInfoTxt;
            soMenu.FindProperty("infinityMeleeRangeButton").objectReferenceValue = infRangeBtn;
            soMenu.FindProperty("infinityMeleeRangeLevelText").objectReferenceValue = infRangeLvl;
            soMenu.FindProperty("infinityMeleeRangeStatusText").objectReferenceValue = infRangeStatus;
            soMenu.FindProperty("infinityMeleeDamageButton").objectReferenceValue = infDmgBtn;
            soMenu.FindProperty("infinityMeleeDamageLevelText").objectReferenceValue = infDmgLvl;
            soMenu.FindProperty("infinityMeleeDamageStatusText").objectReferenceValue = infDmgStatus;
            soMenu.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
        }

        private static Button CreateHeaderTabButton(Transform parent, string name, string label, Color color, out TextMeshProUGUI txt)
        {
            GameObject bGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            bGo.layer = 5; bGo.transform.SetParent(parent, false);
            bGo.GetComponent<Image>().color = color;

            GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.layer = 5; tGo.transform.SetParent(bGo.transform, false);
            RectTransform rt = tGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            txt = tGo.GetComponent<TextMeshProUGUI>();
            txt.text = label; txt.fontSize = 18; txt.fontStyle = FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.Center; txt.color = Color.white;
            return bGo.GetComponent<Button>();
        }

        private static void CreateSkillNodeCard(
            Transform parent, string name, string title, string desc, string levelInit,
            out Image bgImg, out Button btn, out TextMeshProUGUI statusTxt, out TextMeshProUGUI levelTxt)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
            card.layer = 5; card.transform.SetParent(parent, false);
            bgImg = card.GetComponent<Image>();
            bgImg.color = new Color(0.18f, 0.20f, 0.26f, 0.95f);

            CreateCardText(card.transform, "Title", title, 17f, FontStyles.Bold, Color.white, new Vector2(0f, 72f), new Vector2(300f, 32f));
            levelTxt = CreateCardText(card.transform, "LevelText", levelInit, 15f, FontStyles.Bold, new Color(0.45f, 0.9f, 1f), new Vector2(0f, 40f), new Vector2(300f, 26f));
            CreateCardText(card.transform, "Desc", desc, 13f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.94f), new Vector2(0f, -4f), new Vector2(296f, 46f));

            GameObject bGo = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button));
            bGo.layer = 5; bGo.transform.SetParent(card.transform, false);
            RectTransform brt = bGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f); brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, -66f);
            brt.sizeDelta = new Vector2(240f, 44f);
            bGo.GetComponent<Image>().color = new Color(0.82f, 0.54f, 0.14f);

            GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.layer = 5; tGo.transform.SetParent(bGo.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            statusTxt = tGo.GetComponent<TextMeshProUGUI>();
            statusTxt.text = "ULEPSZ (1 pkt)";
            statusTxt.fontSize = 16; statusTxt.fontStyle = FontStyles.Bold;
            statusTxt.alignment = TextAlignmentOptions.Center; statusTxt.color = Color.white;

            btn = bGo.GetComponent<Button>();
        }

        private static TextMeshProUGUI CreateCardText(Transform parent, string name, string text, float size, FontStyles style, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            g.layer = 5; g.transform.SetParent(parent, false);
            RectTransform rt = g.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            TextMeshProUGUI tmp = g.GetComponent<TextMeshProUGUI>();
            tmp.text = text; tmp.fontSize = size; tmp.fontStyle = style; tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            return tmp;
        }

        private static void EnsureCard(List<UpgradeManager.UpgradeCardData> pool, UpgradeManager.UpgradeType type, string title, string desc, float value)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].type == type)
                    return;
            }

            pool.Add(new UpgradeManager.UpgradeCardData
            {
                title = title,
                description = desc,
                type = type,
                value = value
            });
        }
    }
}
