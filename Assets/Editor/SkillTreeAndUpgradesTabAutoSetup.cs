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
    /// Automatycznie aktualizuje:
    /// 1) Prefaby pułapek (bazowa wytrzymałość = 10 na Trap_WoodenFloor i Trap_ElectricWall),
    /// 2) Scenę SampleScene (meleeRange = 3.1 m oraz 3. zakładka ULEPSZENIA w menu TAB),
    /// 3) Scenę MainMenu (4 węzły w Drzewku Umiejętności: Uniki 0/1, Zasięg pałki 0/5, Wytrzymałość pułapek 0/4, Rozmiar pułapki podłogowej 0/5).
    /// Uruchamia się raz automatycznie po kompilacji w Edit Mode lub ręcznie z menu Tools -> FPS.
    /// </summary>
    [InitializeOnLoad]
    public static class SkillTreeAndUpgradesTabAutoSetup
    {
        private const string DonePrefKey = "FPS_SkillTreeAndUpgradesTabAutoSetup_v1_Done";

        static SkillTreeAndUpgradesTabAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Skill Tree, Base Stats & TAB Upgrades Setup")]
        public static void ApplySetupMenu()
        {
            ApplySetupInternal();
            EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static void ApplySetupInternal()
        {
            // 1. Bazowa wytrzymałość = 10 na obu prefabach pułapek
            UpdateTrapBaseDurability("Assets/Prefabs/FPS/Trap_WoodenFloor.prefab", typeof(WoodenFloorTrap), 10);
            UpdateTrapBaseDurability("Assets/Prefabs/FPS/Trap_ElectricWall.prefab", typeof(ElectricWallTrap), 10);

            string originalScenePath = SceneManager.GetActiveScene().path;

            // 2. Aktualizacja SampleScene (bazowy zasięg pałki 3.1m + zakładka ULEPSZENIA w TAB)
            UpdateSampleScene();

            // 3. Aktualizacja MainMenu (4 węzły w Drzewku Umiejętności)
            UpdateMainMenuScene();

            AssetDatabase.SaveAssets();

            // Przywracamy scenę, która była otwarta przed uruchomieniem skryptu
            if (!string.IsNullOrEmpty(originalScenePath) && SceneManager.GetActiveScene().path != originalScenePath)
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[SkillTreeAndUpgradesTabAutoSetup] Zaktualizowano wytrzymałość pułapek (=10), zasięg pałki (3.1m), zakładkę ULEPSZENIA w TAB (SampleScene) oraz 4 węzły Drzewka Umiejętności (MainMenu).");
        }

        private static void UpdateTrapBaseDurability(string prefabPath, System.Type trapType, int baseHits)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
                return;

            Component comp = contents.GetComponent(trapType);
            if (comp != null)
            {
                SerializedObject so = new SerializedObject(comp);
                SerializedProperty prop = so.FindProperty("maxDamageHits");
                if (prop != null)
                {
                    prop.intValue = baseHits;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void UpdateSampleScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");
            GameObject gameSystems = GameObject.Find("GameSystems");
            GameObject gameCanvas = GameObject.Find("GameCanvas");

            if (playerRig != null)
            {
                Transform camT = playerRig.transform.Find("MainCamera");
                WeaponController wc = camT != null ? camT.GetComponent<WeaponController>() : null;
                if (wc != null)
                {
                    wc.meleeRange = 3.1f;
                    EditorUtility.SetDirty(wc);
                }
            }

            if (gameCanvas != null)
            {
                Transform tabRoot = gameCanvas.transform.Find("TabMenuRoot");
                if (tabRoot != null)
                {
                    RectTransform trRt = tabRoot.GetComponent<RectTransform>();
                    if (trRt != null)
                        trRt.sizeDelta = new Vector2(760f, 520f);

                    Transform header = tabRoot.Find("TabHeader");
                    Button upgradesTabBtn = null;
                    if (header != null)
                    {
                        Transform oldBtn = header.Find("UpgradesTabButton");
                        if (oldBtn != null) Object.DestroyImmediate(oldBtn.gameObject);

                        GameObject bGo = new GameObject("UpgradesTabButton", typeof(RectTransform), typeof(Image), typeof(Button));
                        bGo.layer = 5;
                        bGo.transform.SetParent(header, false);
                        bGo.GetComponent<Image>().color = new Color(0.24f, 0.52f, 0.34f);

                        GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                        tGo.layer = 5;
                        tGo.transform.SetParent(bGo.transform, false);
                        RectTransform trt = tGo.GetComponent<RectTransform>();
                        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                        TextMeshProUGUI tmp = tGo.GetComponent<TextMeshProUGUI>();
                        tmp.text = "ULEPSZENIA";
                        tmp.fontSize = 20;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.color = Color.white;

                        upgradesTabBtn = bGo.GetComponent<Button>();
                    }

                    // UpgradesTabPanel
                    Transform oldPanel = tabRoot.Find("UpgradesTabPanel");
                    if (oldPanel != null) Object.DestroyImmediate(oldPanel.gameObject);

                    GameObject upgPanel = new GameObject("UpgradesTabPanel", typeof(RectTransform));
                    upgPanel.layer = 5;
                    upgPanel.transform.SetParent(tabRoot, false);
                    RectTransform upRt = upgPanel.GetComponent<RectTransform>();
                    upRt.anchorMin = Vector2.zero; upRt.anchorMax = Vector2.one;
                    upRt.offsetMin = new Vector2(16f, 16f); upRt.offsetMax = new Vector2(-16f, -72f);

                    // Top summary banner
                    GameObject sumBg = new GameObject("UpgradesSummaryBg", typeof(RectTransform), typeof(Image));
                    sumBg.layer = 5; sumBg.transform.SetParent(upgPanel.transform, false);
                    RectTransform sbRt = sumBg.GetComponent<RectTransform>();
                    sbRt.anchorMin = new Vector2(0f, 1f); sbRt.anchorMax = new Vector2(1f, 1f);
                    sbRt.pivot = new Vector2(0.5f, 1f);
                    sbRt.anchoredPosition = Vector2.zero;
                    sbRt.sizeDelta = new Vector2(0f, 54f);
                    sumBg.GetComponent<Image>().color = new Color(0.14f, 0.17f, 0.23f, 0.95f);

                    GameObject sumTxtGo = new GameObject("UpgradesSummaryText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    sumTxtGo.layer = 5; sumTxtGo.transform.SetParent(sumBg.transform, false);
                    RectTransform stRt = sumTxtGo.GetComponent<RectTransform>();
                    stRt.anchorMin = Vector2.zero; stRt.anchorMax = Vector2.one;
                    stRt.offsetMin = new Vector2(10f, 4f); stRt.offsetMax = new Vector2(-10f, -4f);
                    TextMeshProUGUI sumTmp = sumTxtGo.GetComponent<TextMeshProUGUI>();
                    sumTmp.text = "AKTYWNE STATYSTYKI";
                    sumTmp.fontSize = 14;
                    sumTmp.alignment = TextAlignmentOptions.Center;
                    sumTmp.color = Color.white;

                    // List box
                    GameObject listBg = new GameObject("UpgradesListBg", typeof(RectTransform), typeof(Image));
                    listBg.layer = 5; listBg.transform.SetParent(upgPanel.transform, false);
                    RectTransform lbRt = listBg.GetComponent<RectTransform>();
                    lbRt.anchorMin = Vector2.zero; lbRt.anchorMax = Vector2.one;
                    lbRt.offsetMin = new Vector2(0f, 0f); lbRt.offsetMax = new Vector2(0f, -64f);
                    listBg.GetComponent<Image>().color = new Color(0.11f, 0.13f, 0.17f, 0.9f);

                    GameObject listTxtGo = new GameObject("UpgradesListText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    listTxtGo.layer = 5; listTxtGo.transform.SetParent(listBg.transform, false);
                    RectTransform ltRt = listTxtGo.GetComponent<RectTransform>();
                    ltRt.anchorMin = Vector2.zero; ltRt.anchorMax = Vector2.one;
                    ltRt.offsetMin = new Vector2(14f, 12f); ltRt.offsetMax = new Vector2(-14f, -12f);
                    TextMeshProUGUI listTmp = listTxtGo.GetComponent<TextMeshProUGUI>();
                    listTmp.text = "Brak ulepszeń.";
                    listTmp.fontSize = 15;
                    listTmp.alignment = TextAlignmentOptions.TopLeft;
                    listTmp.color = Color.white;

                    upgPanel.SetActive(false);

                    // Wire HudAndMenuUI
                    HudAndMenuUI hud = gameCanvas.GetComponent<HudAndMenuUI>();
                    if (hud != null)
                    {
                        SerializedObject soHud = new SerializedObject(hud);
                        if (gameSystems != null)
                        {
                            soHud.FindProperty("upgradeManager").objectReferenceValue = gameSystems.GetComponent<UpgradeManager>();
                            soHud.FindProperty("trapUpgradeStats").objectReferenceValue = gameSystems.GetComponent<TrapUpgradeStats>();
                        }
                        soHud.FindProperty("upgradesTabPanel").objectReferenceValue = upgPanel;
                        soHud.FindProperty("upgradesTabButton").objectReferenceValue = upgradesTabBtn;
                        soHud.FindProperty("upgradesSummaryText").objectReferenceValue = sumTmp;
                        soHud.FindProperty("upgradesListText").objectReferenceValue = listTmp;
                        soHud.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static void UpdateMainMenuScene()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            GameObject canvasGo = GameObject.Find("MainMenuCanvas");
            if (canvasGo == null)
                return;

            MainMenuUI menuUI = canvasGo.GetComponent<MainMenuUI>();
            Transform skillPanelT = canvasGo.transform.Find("SkillTreePanel");
            if (menuUI == null || skillPanelT == null)
                return;

            // Rozszerzamy SkillTreePanel pod siatkę 2x2 węzłów
            RectTransform spRt = skillPanelT.GetComponent<RectTransform>();
            spRt.sizeDelta = new Vector2(960f, 680f);

            // Usuwamy stare węzły
            string[] oldNodes = { "DodgeSkillNode", "MeleeRangeSkillNode", "TrapDurabilitySkillNode", "FloorTrapSizeSkillNode", "SkillNodesGrid" };
            for (int i = 0; i < oldNodes.Length; i++)
            {
                Transform old = skillPanelT.Find(oldNodes[i]);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // Dopasowujemy pozycje nagłówka, licznika punktów i przycisku Powrót
            Transform hdr = skillPanelT.Find("HeaderText");
            if (hdr != null) hdr.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 285f);

            Transform pts = skillPanelT.Find("SkillPointsText");
            if (pts != null) pts.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 232f);

            Transform backBtn = skillPanelT.Find("BackButton");
            if (backBtn != null) backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -285f);

            // Siatka 2x2 na 4 węzły umiejętności
            GameObject gridGo = new GameObject("SkillNodesGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.layer = 5;
            gridGo.transform.SetParent(skillPanelT, false);
            RectTransform gRt = gridGo.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0.5f, 0.5f); gRt.anchorMax = new Vector2(0.5f, 0.5f);
            gRt.anchoredPosition = new Vector2(0f, -15f);
            gRt.sizeDelta = new Vector2(880f, 440f);

            GridLayoutGroup grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(420f, 205f);
            grid.spacing = new Vector2(24f, 20f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.MiddleCenter;

            CreateSkillNodeCard(gridGo.transform, "DodgeSkillNode",
                "UNIKI / ODSKOK (Lewy Alt)",
                "Odblokowuje szybki odskok w kierunku ruchu z użyciem kondycji.",
                "Poziom: 0/1",
                out Image dodgeBg, out Button dodgeBtn, out TextMeshProUGUI dodgeStatus, out _);

            CreateSkillNodeCard(gridGo.transform, "MeleeRangeSkillNode",
                "ZASIĘG PAŁKI (+0.2 m / poz.)",
                "Zwiększa zasięg uderzenia pałką o +0.2 m na poziom (maks. +1.0 m).",
                "Poziom: 0/5 (+0.0 m)",
                out Image rangeBg, out Button rangeBtn, out TextMeshProUGUI rangeStatus, out TextMeshProUGUI rangeLevel);

            CreateSkillNodeCard(gridGo.transform, "TrapDurabilitySkillNode",
                "WYTRZYMAŁOŚĆ PUŁAPEK (+10 / poz.)",
                "Zwiększa wytrzymałość kolejnych pułapek o +10 użyć (maks. +40).",
                "Poziom: 0/4 (+0 użyć)",
                out Image durBg, out Button durBtn, out TextMeshProUGUI durStatus, out TextMeshProUGUI durLevel);

            CreateSkillNodeCard(gridGo.transform, "FloorTrapSizeSkillNode",
                "ROZMIAR PUŁAPKI PODŁOGOWEJ (+20%)",
                "Zwiększa rozmiar i strefę rażenia pułapki podłogowej do 2x (5/5).",
                "Poziom: 0/5 (+0%)",
                out Image sizeBg, out Button sizeBtn, out TextMeshProUGUI sizeStatus, out TextMeshProUGUI sizeLevel);

            SerializedObject soMenu = new SerializedObject(menuUI);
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
            soMenu.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
        }

        private static void CreateSkillNodeCard(
            Transform parent, string name, string title, string desc, string levelInit,
            out Image bgImg, out Button btn, out TextMeshProUGUI statusTxt, out TextMeshProUGUI levelTxt)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
            card.layer = 5;
            card.transform.SetParent(parent, false);
            bgImg = card.GetComponent<Image>();
            bgImg.color = new Color(0.18f, 0.20f, 0.26f, 0.95f);

            CreateCardText(card.transform, "Title", title, 19f, FontStyles.Bold, Color.white, new Vector2(0f, 70f), new Vector2(390f, 34f));
            levelTxt = CreateCardText(card.transform, "LevelText", levelInit, 16f, FontStyles.Bold, new Color(0.45f, 0.9f, 1f), new Vector2(0f, 38f), new Vector2(390f, 28f));
            CreateCardText(card.transform, "Desc", desc, 14f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.94f), new Vector2(0f, -6f), new Vector2(385f, 48f));

            GameObject bGo = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button));
            bGo.layer = 5;
            bGo.transform.SetParent(card.transform, false);
            RectTransform brt = bGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f); brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, -64f);
            brt.sizeDelta = new Vector2(280f, 46f);
            bGo.GetComponent<Image>().color = new Color(0.82f, 0.54f, 0.14f);

            GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.layer = 5; tGo.transform.SetParent(bGo.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            statusTxt = tGo.GetComponent<TextMeshProUGUI>();
            statusTxt.text = "ULEPSZ (1 pkt)";
            statusTxt.fontSize = 17;
            statusTxt.fontStyle = FontStyles.Bold;
            statusTxt.alignment = TextAlignmentOptions.Center;
            statusTxt.color = Color.white;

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
    }
}
