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
    /// 1) Trap_WoodenFloor.prefab (knockbackDistance = 0 — brak odrzutu z pułapek),
    /// 2) MainMenu.unity (rozbudowa SkillsSubPanel do siatki 4x2 z 8 węzłami, w tym Wampiryzm 0/5 i Spowolnienie 0/5).
    /// Uruchamia się raz automatycznie po kompilacji w Edit Mode lub ręcznie z menu Tools -> FPS.
    /// </summary>
    [InitializeOnLoad]
    public static class VampirismAndSlowAutoSetup
    {
        private const string DonePrefKey = "FPS_VampirismAndSlowAutoSetup_v1_Done";

        static VampirismAndSlowAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Vampirism, Skill Slow & No Trap Knockback Setup")]
        public static void ApplySetupMenu()
        {
            ApplySetupInternal();
            EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static void ApplySetupInternal()
        {
            // 1. Wyłączenie knockbacku na prefabie Trap_WoodenFloor.prefab
            string floorTrapPath = "Assets/Prefabs/FPS/Trap_WoodenFloor.prefab";
            GameObject trapContents = PrefabUtility.LoadPrefabContents(floorTrapPath);
            if (trapContents != null)
            {
                WoodenFloorTrap wft = trapContents.GetComponent<WoodenFloorTrap>();
                if (wft != null)
                {
                    SerializedObject so = new SerializedObject(wft);
                    SerializedProperty kbProp = so.FindProperty("knockbackDistance");
                    if (kbProp != null)
                    {
                        kbProp.floatValue = 0f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(trapContents, floorTrapPath);
                PrefabUtility.UnloadPrefabContents(trapContents);
            }

            // 2. Aktualizacja MainMenu.unity (dodanie węzłów Wampiryzm 0/5 i Spowolnienie 0/5 do siatki 4x2)
            string originalScenePath = SceneManager.GetActiveScene().path;
            UpdateMainMenuSkillTree();
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(originalScenePath) && SceneManager.GetActiveScene().path != originalScenePath)
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[VampirismAndSlowAutoSetup] Wyłączono odrzut na Trap_WoodenFloor.prefab oraz dodano węzły Wampiryzm (0/5) i Spowolnienie (0/5) w MainMenu.");
        }

        private static void UpdateMainMenuSkillTree()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            GameObject canvasGo = GameObject.Find("MainMenuCanvas");
            if (canvasGo == null) return;

            MainMenuUI menuUI = canvasGo.GetComponent<MainMenuUI>();
            Transform skillPanelT = canvasGo.transform.Find("SkillTreePanel");
            if (menuUI == null || skillPanelT == null) return;

            RectTransform spRt = skillPanelT.GetComponent<RectTransform>();
            spRt.sizeDelta = new Vector2(1260f, 780f);

            Transform skillsSubT = skillPanelT.Find("SkillsSubPanel");
            if (skillsSubT == null) return;

            RectTransform ssRt = skillsSubT.GetComponent<RectTransform>();
            ssRt.sizeDelta = new Vector2(1200f, 460f);

            GridLayoutGroup grid = skillsSubT.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.cellSize = new Vector2(282f, 210f);
                grid.spacing = new Vector2(16f, 20f);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 4;
            }

            // Usuwamy ewentualne stare duplikaty Wampiryzmu / Spowolnienia
            Transform oldVamp = skillsSubT.Find("VampirismSkillNode");
            if (oldVamp != null) Object.DestroyImmediate(oldVamp.gameObject);
            Transform oldSlow = skillsSubT.Find("SkillSlowNode");
            if (oldSlow != null) Object.DestroyImmediate(oldSlow.gameObject);

            CreateSkillNodeCard(skillsSubT, "VampirismSkillNode",
                "WAMPIRYZM", "Odzyskuje do +3 HP za zabójstwo (0.6 HP / poz.).", "Poziom: 0/5 (+0 HP)",
                out Image vampBg, out Button vampBtn, out TextMeshProUGUI vampStatus, out TextMeshProUGUI vampLevel);

            CreateSkillNodeCard(skillsSubT, "SkillSlowNode",
                "SPOWOLNIENIE", "Spowalnia trafionych wrogów do 25% przy 5/5.", "Poziom: 0/5 (-0%)",
                out Image slowBg, out Button slowBtn, out TextMeshProUGUI slowStatus, out TextMeshProUGUI slowLevel);

            SerializedObject soMenu = new SerializedObject(menuUI);
            soMenu.FindProperty("upgradeVampirismButton").objectReferenceValue = vampBtn;
            soMenu.FindProperty("vampirismStatusText").objectReferenceValue = vampStatus;
            soMenu.FindProperty("vampirismLevelText").objectReferenceValue = vampLevel;
            soMenu.FindProperty("vampirismNodeBackground").objectReferenceValue = vampBg;

            soMenu.FindProperty("upgradeSkillSlowButton").objectReferenceValue = slowBtn;
            soMenu.FindProperty("skillSlowStatusText").objectReferenceValue = slowStatus;
            soMenu.FindProperty("skillSlowLevelText").objectReferenceValue = slowLevel;
            soMenu.FindProperty("skillSlowNodeBackground").objectReferenceValue = slowBg;
            soMenu.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene);
        }

        private static void CreateSkillNodeCard(
            Transform parent, string name, string title, string desc, string levelInit,
            out Image bgImg, out Button btn, out TextMeshProUGUI statusTxt, out TextMeshProUGUI levelTxt)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
            card.layer = 5; card.transform.SetParent(parent, false);
            bgImg = card.GetComponent<Image>();
            bgImg.color = new Color(0.18f, 0.20f, 0.26f, 0.95f);

            CreateCardText(card.transform, "Title", title, 16f, FontStyles.Bold, Color.white, new Vector2(0f, 72f), new Vector2(264f, 30f));
            levelTxt = CreateCardText(card.transform, "LevelText", levelInit, 14f, FontStyles.Bold, new Color(0.45f, 0.9f, 1f), new Vector2(0f, 40f), new Vector2(264f, 26f));
            CreateCardText(card.transform, "Desc", desc, 13f, FontStyles.Normal, new Color(0.84f, 0.88f, 0.94f), new Vector2(0f, -4f), new Vector2(260f, 46f));

            GameObject bGo = new GameObject("ActionButton", typeof(RectTransform), typeof(Image), typeof(Button));
            bGo.layer = 5; bGo.transform.SetParent(card.transform, false);
            RectTransform brt = bGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f); brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0f, -66f);
            brt.sizeDelta = new Vector2(220f, 44f);
            bGo.GetComponent<Image>().color = new Color(0.82f, 0.54f, 0.14f);

            GameObject tGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.layer = 5; tGo.transform.SetParent(bGo.transform, false);
            RectTransform trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            statusTxt = tGo.GetComponent<TextMeshProUGUI>();
            statusTxt.text = "ULEPSZ (1 pkt)";
            statusTxt.fontSize = 15; statusTxt.fontStyle = FontStyles.Bold;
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
    }
}
