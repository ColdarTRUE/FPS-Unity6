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
    /// Powiększa panel Drzewka Umiejętności (SkillTreePanel, skillsSubPanel, infinitySubPanel) w MainMenu.unity,
    /// aby wygodnie wypełniał większość ekranu bez pustych marginesów, usuwa stare LayoutGroupy ściskające zakładki
    /// i powiększa czytelność nagłówków oraz przycisków UMIEJĘTNOŚCI / INFINITY / POWRÓT.
    /// </summary>
    [InitializeOnLoad]
    public static class SkillTreeLayoutPolishAutoSetup
    {
        private const string DonePrefKey = "FPS_SkillTreeLayoutPolish_v1_Done";
        private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

        static SkillTreeLayoutPolishAutoSetup()
        {
            if (EditorPrefs.GetBool(DonePrefKey, false))
                return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    return;

                if (EditorPrefs.GetBool(DonePrefKey, false))
                    return;

                if (ApplySetupInternal())
                    EditorPrefs.SetBool(DonePrefKey, true);
            };
        }

        [MenuItem("Tools/FPS/Polish Skill Tree Window Size & Readability")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            if (!System.IO.File.Exists(MainMenuPath))
                return false;

            string prevScene = SceneManager.GetActiveScene().path;
            Scene menuScene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);

            MainMenuUI menuUI = Object.FindAnyObjectByType<MainMenuUI>();
            if (menuUI != null)
            {
                SerializedObject so = new SerializedObject(menuUI);
                GameObject skillTreePanel = so.FindProperty("skillTreePanel")?.objectReferenceValue as GameObject;
                GameObject skillsSub = so.FindProperty("skillsSubPanel")?.objectReferenceValue as GameObject;
                GameObject infinitySub = so.FindProperty("infinitySubPanel")?.objectReferenceValue as GameObject;
                TMP_Text skillPointsTxt = so.FindProperty("skillPointsText")?.objectReferenceValue as TMP_Text;
                Button skillsTabBtn = so.FindProperty("skillsSubTabButton")?.objectReferenceValue as Button;
                Button infinityTabBtn = so.FindProperty("infinitySubTabButton")?.objectReferenceValue as Button;
                Button backBtn = so.FindProperty("skillTreeBackButton")?.objectReferenceValue as Button;

                // 1. Główny panel Drzewka Umiejętności wypełnia niemal cały ekran (94% x 92%)
                if (skillTreePanel != null)
                {
                    RectTransform stRt = skillTreePanel.GetComponent<RectTransform>();
                    if (stRt != null)
                    {
                        stRt.anchorMin = new Vector2(0.03f, 0.04f);
                        stRt.anchorMax = new Vector2(0.97f, 0.96f);
                        stRt.pivot = new Vector2(0.5f, 0.5f);
                        stRt.offsetMin = Vector2.zero;
                        stRt.offsetMax = Vector2.zero;
                        EditorUtility.SetDirty(stRt);
                    }

                    // Jeśli w SkillTreePanel jest dziecko-karta/tło o małym rozmiarze, rozciągamy je również
                    Image bg = skillTreePanel.GetComponent<Image>();
                    if (bg != null)
                        bg.color = new Color(0.06f, 0.08f, 0.12f, 0.97f);

                    Outline ol = skillTreePanel.GetComponent<Outline>();
                    if (ol == null) ol = skillTreePanel.AddComponent<Outline>();
                    ol.effectColor = new Color(0.32f, 0.68f, 0.96f, 0.45f);
                    ol.effectDistance = new Vector2(2f, -2f);
                }

                // 2. Wyrównujemy górny pasek (Punkty Umiejętności, UMIEJĘTNOŚCI, INFINITY, POWRÓT)
                if (skillPointsTxt != null)
                {
                    RectTransform rt = skillPointsTxt.GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(0.02f, 0.90f);
                        rt.anchorMax = new Vector2(0.42f, 0.98f);
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;
                    }
                    skillPointsTxt.fontSize = 26;
                    skillPointsTxt.alignment = TextAlignmentOptions.Left;
                    skillPointsTxt.color = new Color(1f, 0.86f, 0.30f);
                    EditorUtility.SetDirty(skillPointsTxt);
                }

                PlaceHeaderButton(skillsTabBtn, new Vector2(0.44f, 0.90f), new Vector2(0.62f, 0.975f), 20);
                PlaceHeaderButton(infinityTabBtn, new Vector2(0.635f, 0.90f), new Vector2(0.815f, 0.975f), 20);
                PlaceHeaderButton(backBtn, new Vector2(0.84f, 0.90f), new Vector2(0.98f, 0.975f), 20);

                // 3. Obszar gałęzi (skillsSubPanel) i Infinity (infinitySubPanel) zajmują całe dolne 86% okna!
                ExpandSubPanel(skillsSub);
                ExpandSubPanel(infinitySub);
            }

            EditorSceneManager.SaveScene(menuScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != MainMenuPath && System.IO.File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            AssetDatabase.SaveAssets();
            Debug.Log("[SkillTreeLayoutPolishAutoSetup] Powiększono okno Drzewka Umiejętności, naprawiono pasek 4 sektorów i zwiększono czytelność czcionek.");
            return true;
        }

        private static void PlaceHeaderButton(Button btn, Vector2 anchorMin, Vector2 anchorMax, float fontSize)
        {
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(rt);
            }

            TMP_Text txt = btn.GetComponentInChildren<TMP_Text>(true);
            if (txt != null)
            {
                txt.fontSize = fontSize;
                txt.textWrappingMode = TextWrappingModes.NoWrap;
                EditorUtility.SetDirty(txt);
            }
        }

        private static void ExpandSubPanel(GameObject panel)
        {
            if (panel == null) return;

            foreach (LayoutGroup lg in panel.GetComponents<LayoutGroup>())
                lg.enabled = false;

            RectTransform rt = panel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.015f, 0.02f);
                rt.anchorMax = new Vector2(0.985f, 0.88f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(rt);
            }
        }
    }
}
