using System.Collections.Generic;
using FPS.Systems.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// 1) Ustawia MainMenu.unity jako scenę startową w Build Settings (index 0) oraz jako EditorSceneManager.playModeStartScene,
    ///    dzięki czemu gra i tryb Play zawsze startują od MainMenu (bez psucia ręcznego otwierania SampleScene w edytorze).
    /// 2) Podpina nowe 4-sektorowe drzewko umiejętności z gałęziami (SkillTreeBranchesUI) na skillsSubPanel w MainMenu.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class MainMenuStartAndBranchedSkillTreeAutoSetup
    {
        private const string DonePrefKey = "FPS_MainMenuStartAndBranchedSkillTree_v1_Done";
        private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        static MainMenuStartAndBranchedSkillTreeAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                EnsurePlayModeStartsAtMainMenu();

                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    return;

                if (EditorPrefs.GetBool(DonePrefKey, false))
                    return;

                if (ApplySetupInternal())
                    EditorPrefs.SetBool(DonePrefKey, true);
            };
        }

        [MenuItem("Tools/FPS/Configure MainMenu Start & 4-Sector Branched Skill Tree")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static void EnsurePlayModeStartsAtMainMenu()
        {
            SceneAsset menuAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath);
            if (menuAsset != null && EditorSceneManager.playModeStartScene != menuAsset)
            {
                EditorSceneManager.playModeStartScene = menuAsset;
            }
        }

        private static bool ApplySetupInternal()
        {
            // 1. Build Settings: MainMenu = index 0, SampleScene = index 1
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            if (System.IO.File.Exists(MainMenuPath))
                scenes.Add(new EditorBuildSettingsScene(MainMenuPath, true));
            if (System.IO.File.Exists(SampleScenePath))
                scenes.Add(new EditorBuildSettingsScene(SampleScenePath, true));

            if (scenes.Count > 0)
                EditorBuildSettings.scenes = scenes.ToArray();

            EnsurePlayModeStartsAtMainMenu();

            // 2. Podpięcie SkillTreeBranchesUI na skillsSubPanel w MainMenu.unity
            if (System.IO.File.Exists(MainMenuPath))
            {
                string prevScene = SceneManager.GetActiveScene().path;
                Scene menuScene = EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);

                MainMenuUI menuUI = Object.FindAnyObjectByType<MainMenuUI>();
                if (menuUI != null)
                {
                    SerializedObject so = new SerializedObject(menuUI);
                    GameObject skillsSub = so.FindProperty("skillsSubPanel")?.objectReferenceValue as GameObject;
                    if (skillsSub != null)
                    {
                        SkillTreeBranchesUI branchesUI = skillsSub.GetComponent<SkillTreeBranchesUI>();
                        if (branchesUI == null)
                            branchesUI = skillsSub.AddComponent<SkillTreeBranchesUI>();

                        if (menuUI.skillUpgradeClip != null)
                            branchesUI.skillUpgradeClip = menuUI.skillUpgradeClip;

                        EditorUtility.SetDirty(branchesUI);
                    }
                }

                EditorSceneManager.SaveScene(menuScene);

                if (!string.IsNullOrEmpty(prevScene) && prevScene != MainMenuPath && System.IO.File.Exists(prevScene))
                    EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[MainMenuStartAndBranchedSkillTreeAutoSetup] Ustawiono start gry/Play Mode od MainMenu.unity oraz podpięto 4-sektorowe drzewko umiejętności z gałęziami.");
            return true;
        }
    }
}
