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
    /// Konfiguruje kompletny system Rusznikarza (Gunsmith / Workshop):
    /// 1) Reimportuje nowe modele broni z modułami Att_* (czysta Pałka + dodatki, Pistolet, Karabin) z materiałami URP Lit,
    /// 2) Importuje dźwięki mechaniczne Rusznikarza oraz wyciszone strzały z tłumika,
    /// 3) Dodaje przycisk RUSZNIKARZ i panel GunsmithPanel (GunsmithWorkshopUI) w scenie MainMenu.unity,
    /// 4) Podpina warianty wyciszonych strzałów w WeaponController na scenie SampleScene.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class GunsmithWorkshopAutoSetup
    {
        private const string DonePrefKey = "FPS_GunsmithWorkshopAutoSetup_v1_Done";

        static GunsmithWorkshopAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Gunsmith Workshop, Attachments & Suppressed SFX Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            // 1. Reimport i remap materiałów URP Lit na przebudowanych broniach z modułami Att_*
            Material mBatWood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_BatWood.mat");
            Material mBatGrip = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_BatGrip.mat");
            Material mMetal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_WeaponMetal.mat");
            Material mSlide = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_WeaponSlide.mat");
            Material mGrip = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_WeaponGrip.mat");
            Material mAccent = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_WeaponAccent.mat");

            RemapWeaponFbx("Assets/Models/Weapon_Bat.fbx", new (string, Material)[]
            {
                ("Mat_BatWood", mBatWood),
                ("Mat_BatGrip", mBatGrip),
                ("Mat_WeaponMetal", mMetal),
                ("Mat_WeaponAccent", mAccent)
            });

            RemapWeaponFbx("Assets/Models/Weapon_Pistol.fbx", new (string, Material)[]
            {
                ("Mat_WeaponMetal", mMetal),
                ("Mat_WeaponSlide", mSlide),
                ("Mat_WeaponGrip", mGrip),
                ("Mat_WeaponAccent", mAccent)
            });

            RemapWeaponFbx("Assets/Models/Weapon_Rifle.fbx", new (string, Material)[]
            {
                ("Mat_WeaponMetal", mMetal),
                ("Mat_WeaponSlide", mSlide),
                ("Mat_WeaponGrip", mGrip),
                ("Mat_WeaponAccent", mAccent)
            });

            GameObject batFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Bat.fbx");
            GameObject pistolFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Pistol.fbx");
            GameObject rifleFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Rifle.fbx");

            // 2. Import nowych dźwięków Rusznikarza i tłumików
            AudioClip attachClip = LoadClip("Assets/Sounds/sfx_gunsmith_attach.wav");
            AudioClip unlockClip = LoadClip("Assets/Sounds/sfx_gunsmith_unlock.wav");
            AudioClip[] pistolSuppressed = LoadClipSeries("Assets/Sounds/sfx_pistol_suppressed_", 3);
            AudioClip[] rifleSuppressed = LoadClipSeries("Assets/Sounds/sfx_rifle_suppressed_", 3);

            string prevScene = SceneManager.GetActiveScene().path;

            // 3. Konfiguracja sceny MainMenu.unity (przycisk RUSZNIKARZ + panel GunsmithPanel)
            if (System.IO.File.Exists("Assets/Scenes/MainMenu.unity"))
            {
                Scene menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
                SetupMainMenuGunsmith(batFbx, pistolFbx, rifleFbx, attachClip, unlockClip);
                EditorSceneManager.SaveScene(menuScene);
            }

            // 4. Konfiguracja sceny SampleScene.unity (wyciszone strzały w WeaponController)
            if (System.IO.File.Exists("Assets/Scenes/SampleScene.unity"))
            {
                Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
                WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
                if (wc != null)
                {
                    if (pistolSuppressed.Length > 0) wc.pistolSuppressedClipVariants = pistolSuppressed;
                    if (rifleSuppressed.Length > 0) wc.rifleSuppressedClipVariants = rifleSuppressed;
                    EditorUtility.SetDirty(wc);
                }
                EditorSceneManager.SaveScene(sampleScene);
            }

            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(prevScene) && System.IO.File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[GunsmithWorkshopAutoSetup] Zbudowano i podpięto kompletny system Rusznikarza w MainMenu oraz zsynchronizowano dodatki 3D i tłumiki w SampleScene.");
            return true;
        }

        private static void SetupMainMenuGunsmith(GameObject batFbx, GameObject pistolFbx, GameObject rifleFbx, AudioClip attachClip, AudioClip unlockClip)
        {
            MainMenuUI menuUI = Object.FindAnyObjectByType<MainMenuUI>();
            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (menuUI == null || canvas == null)
                return;

            SerializedObject menuSO = new SerializedObject(menuUI);
            GameObject mainPanel = menuSO.FindProperty("mainPanel")?.objectReferenceValue as GameObject;
            Button skillTreeBtn = menuSO.FindProperty("skillTreeButton")?.objectReferenceValue as Button;
            Button optionsBtn = menuSO.FindProperty("optionsButton")?.objectReferenceValue as Button;

            // Tworzymy przycisk RUSZNIKARZ na MainPanel (klonując styl przycisku Drzewka Umiejętności)
            Button gunsmithBtn = null;
            if (mainPanel != null)
            {
                Transform existingBtn = mainPanel.transform.Find("GunsmithButton");
                if (existingBtn != null)
                {
                    gunsmithBtn = existingBtn.GetComponent<Button>();
                }
                else if (skillTreeBtn != null)
                {
                    GameObject btnGo = Object.Instantiate(skillTreeBtn.gameObject, mainPanel.transform);
                    btnGo.name = "GunsmithButton";
                    gunsmithBtn = btnGo.GetComponent<Button>();
                    gunsmithBtn.onClick = new Button.ButtonClickedEvent();

                    TMP_Text lbl = btnGo.GetComponentInChildren<TMP_Text>(true);
                    if (lbl != null) lbl.text = "RUSZNIKARZ";

                    Image img = btnGo.GetComponent<Image>();
                    if (img != null) img.color = new Color(0.58f, 0.36f, 0.12f, 1f);

                    // Ustawiamy przycisk elegancko między Drzewkiem a Opcjami (lub przesuwamy Opcje lekko w dół)
                    RectTransform stRt = skillTreeBtn.GetComponent<RectTransform>();
                    RectTransform gRt = btnGo.GetComponent<RectTransform>();
                    if (stRt != null && gRt != null)
                    {
                        gRt.anchorMin = stRt.anchorMin;
                        gRt.anchorMax = stRt.anchorMax;
                        gRt.pivot = stRt.pivot;
                        gRt.sizeDelta = stRt.sizeDelta;
                        gRt.anchoredPosition = stRt.anchoredPosition + new Vector2(0f, -74f);
                    }

                    if (optionsBtn != null && stRt != null)
                    {
                        RectTransform optRt = optionsBtn.GetComponent<RectTransform>();
                        if (optRt != null)
                            optRt.anchoredPosition = stRt.anchoredPosition + new Vector2(0f, -148f);
                    }
                }
            }

            // Tworzymy pełnoekranowy panel GunsmithPanel w Canvasie
            Transform existingPanel = canvas.transform.Find("GunsmithPanel");
            GameObject gunsmithPanelGo = existingPanel != null ? existingPanel.gameObject : new GameObject("GunsmithPanel", typeof(RectTransform));
            gunsmithPanelGo.transform.SetParent(canvas.transform, false);
            RectTransform gpRt = gunsmithPanelGo.GetComponent<RectTransform>();
            gpRt.anchorMin = Vector2.zero;
            gpRt.anchorMax = Vector2.one;
            gpRt.offsetMin = Vector2.zero;
            gpRt.offsetMax = Vector2.zero;

            GunsmithWorkshopUI workshopUI = gunsmithPanelGo.GetComponent<GunsmithWorkshopUI>();
            if (workshopUI == null)
                workshopUI = gunsmithPanelGo.AddComponent<GunsmithWorkshopUI>();

            workshopUI.batPreviewPrefab = batFbx;
            workshopUI.pistolPreviewPrefab = pistolFbx;
            workshopUI.riflePreviewPrefab = rifleFbx;
            workshopUI.attachClip = attachClip;
            workshopUI.unlockClip = unlockClip;
            workshopUI.mainMenuUI = menuUI;
            EditorUtility.SetDirty(workshopUI);

            gunsmithPanelGo.SetActive(false);

            SerializedProperty gpProp = menuSO.FindProperty("gunsmithPanel");
            if (gpProp != null) gpProp.objectReferenceValue = gunsmithPanelGo;

            SerializedProperty gbProp = menuSO.FindProperty("gunsmithButton");
            if (gbProp != null && gunsmithBtn != null) gbProp.objectReferenceValue = gunsmithBtn;

            menuSO.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menuUI);
        }

        private static void RemapWeaponFbx(string fbxPath, (string matName, Material mat)[] remaps)
        {
            if (!System.IO.File.Exists(fbxPath))
                return;

            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
                return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            for (int i = 0; i < remaps.Length; i++)
            {
                if (remaps[i].mat != null)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), remaps[i].matName), remaps[i].mat);
            }
            importer.SaveAndReimport();
        }

        private static AudioClip LoadClip(string path)
        {
            if (System.IO.File.Exists(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static AudioClip[] LoadClipSeries(string prefix, int count)
        {
            List<AudioClip> list = new List<AudioClip>(count);
            for (int i = 1; i <= count; i++)
            {
                AudioClip c = LoadClip($"{prefix}{i}.wav");
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }
    }
}
