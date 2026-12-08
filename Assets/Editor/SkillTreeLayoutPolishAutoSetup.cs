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
        private const string DonePrefKey = "FPS_SkillTreeLayoutPolish_v3_Done";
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

                // 2. Wyraźny, w pełni odsłonięty górny pasek nagłówka (0.89..0.975, wysokość ~60 px):
                //    [DRZEWKO UMIEJĘTNOŚCI]  [UMIEJĘTNOŚCI]  [INFINITY]  [Punkty]  [POWRÓT]
                //    Wszystkie przyciski są bezpośrednimi dziećmi SkillTreePanel na wierzchu (SetAsLastSibling),
                //    a panel gałęzi zaczyna się wyraźnie poniżej (0.025..0.855) z raycastTarget = false na tle!
                if (skillTreePanel != null)
                {
                    foreach (TMP_Text t in skillTreePanel.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if (t.transform.parent != skillTreePanel.transform) continue;
                        if (t == skillPointsTxt) continue;
                        if (t.name.ToLowerInvariant().Contains("title") || t.text.ToUpperInvariant().Contains("DRZEWKO"))
                        {
                            RectTransform trt = t.GetComponent<RectTransform>();
                            if (trt != null)
                            {
                                trt.anchorMin = new Vector2(0.02f, 0.895f);
                                trt.anchorMax = new Vector2(0.28f, 0.975f);
                                trt.offsetMin = Vector2.zero;
                                trt.offsetMax = Vector2.zero;
                            }
                            t.fontSize = 24;
                            t.alignment = TextAlignmentOptions.Left;
                            t.textWrappingMode = TextWrappingModes.NoWrap;
                            EditorUtility.SetDirty(t);
                        }
                    }
                }

                // Przenosimy UMIEJĘTNOŚCI, INFINITY i POWRÓT bezpośrednio do górnego paska SkillTreePanel (pełna wysokość >= 50 px)
                PlaceHeaderButton(skillsTabBtn, skillTreePanel != null ? skillTreePanel.transform : null, new Vector2(0.29f, 0.895f), new Vector2(0.46f, 0.975f), 19);
                PlaceHeaderButton(infinityTabBtn, skillTreePanel != null ? skillTreePanel.transform : null, new Vector2(0.475f, 0.895f), new Vector2(0.655f, 0.975f), 19);

                if (skillPointsTxt != null)
                {
                    if (skillTreePanel != null && skillPointsTxt.transform.parent != skillTreePanel.transform)
                        skillPointsTxt.transform.SetParent(skillTreePanel.transform, false);

                    RectTransform rt = skillPointsTxt.GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(0.665f, 0.895f);
                        rt.anchorMax = new Vector2(0.855f, 0.975f);
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;
                    }
                    skillPointsTxt.fontSize = 21;
                    skillPointsTxt.alignment = TextAlignmentOptions.Center;
                    skillPointsTxt.textWrappingMode = TextWrappingModes.NoWrap;
                    skillPointsTxt.color = new Color(1f, 0.86f, 0.30f);
                    skillPointsTxt.transform.SetAsLastSibling();
                    EditorUtility.SetDirty(skillPointsTxt);
                }

                PlaceHeaderButton(backBtn, skillTreePanel != null ? skillTreePanel.transform : null, new Vector2(0.865f, 0.895f), new Vector2(0.98f, 0.975f), 19);

                // 3. Obszar gałęzi (skillsSubPanel) i Infinity (infinitySubPanel) poniżej paska nagłówka (0.025..0.865)
                ExpandSubPanel(skillsSub);
                ExpandSubPanel(infinitySub);

                // Upewniamy się, że przyciski górnego paska renderują się ZAWSZE nad subpanelami
                if (skillsTabBtn != null) skillsTabBtn.transform.SetAsLastSibling();
                if (infinityTabBtn != null) infinityTabBtn.transform.SetAsLastSibling();
                if (backBtn != null) backBtn.transform.SetAsLastSibling();
            }

            EditorSceneManager.SaveScene(menuScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != MainMenuPath && System.IO.File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            AssetDatabase.SaveAssets();
            Debug.Log("[SkillTreeLayoutPolishAutoSetup] Powiększono okno Drzewka Umiejętności, naprawiono pasek 4 sektorów i zwiększono czytelność czcionek.");
            return true;
        }

        private static void PlaceHeaderButton(Button btn, Transform targetParent, Vector2 anchorMin, Vector2 anchorMax, float fontSize)
        {
            if (btn == null) return;
            if (targetParent != null && btn.transform.parent != targetParent)
                btn.transform.SetParent(targetParent, false);

            btn.transition = Selectable.Transition.None;
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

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
            EditorUtility.SetDirty(btn);
        }

        private static void ExpandSubPanel(GameObject panel)
        {
            if (panel == null) return;

            foreach (LayoutGroup lg in panel.GetComponents<LayoutGroup>())
                lg.enabled = false;

            Image bg = panel.GetComponent<Image>();
            if (bg != null)
            {
                bg.raycastTarget = false;
                EditorUtility.SetDirty(bg);
            }

            RectTransform rt = panel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.015f, 0.025f);
                rt.anchorMax = new Vector2(0.985f, 0.865f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(rt);
            }
        }
    }
}
