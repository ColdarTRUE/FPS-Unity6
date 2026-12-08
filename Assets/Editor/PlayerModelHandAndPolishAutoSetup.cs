using FPS.Systems;
using FPS.Systems.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje:
    /// 1) Reimport przebudowanych, gardłowych dźwięków zombie (głosy i ataki),
    /// 2) Materiały URP Lit oraz import modeli Player_Survivor.fbx (~1.80 m jak Zombie_Normal) i Player_FPP_Arm.fbx,
    /// 3) Podmianę kapsuły gracza na model low-poly Player_Survivor, dopasowanie CharacterController i wysokości kamery FPP,
    /// 4) Podpięcie widocznej dłoni/przedramienia FPP (Player_FPP_Arm) pod WeaponHotbarController,
    /// 5) Podpięcie referencji PlayerStats w HudAndMenuUI pod ukrywanie całego HUD-u na ekranie KONIEC GRY.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayerModelHandAndPolishAutoSetup
    {
        private const string DonePrefKey = "FPS_PlayerModelHandAndPolishAutoSetup_v2_Done";

        static PlayerModelHandAndPolishAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Player Model, FPP Arm, Zombie SFX & Death HUD Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Models");

            // 1. Reimport przebudowanych dźwięków zombie (głosy + ataki)
            for (int i = 1; i <= 4; i++)
            {
                string vp = $"Assets/Sounds/sfx_zombie_voice_{i}.wav";
                string ap = $"Assets/Sounds/sfx_zombie_attack_{i}.wav";
                if (System.IO.File.Exists(vp)) AssetDatabase.ImportAsset(vp, ImportAssetOptions.ForceUpdate);
                if (System.IO.File.Exists(ap)) AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
            }

            // 2. Materiały URP Lit dla modelu gracza i dłoni FPP
            Material mSkin = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_PlayerSkin.mat", new Color(0.82f, 0.64f, 0.50f), 0.18f);
            Material mJacket = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_PlayerJacket.mat", new Color(0.20f, 0.28f, 0.22f), 0.14f);
            Material mPants = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_PlayerPants.mat", new Color(0.16f, 0.17f, 0.21f), 0.12f);
            Material mGear = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_PlayerGear.mat", new Color(0.12f, 0.12f, 0.14f), 0.24f);

            (string, Material)[] playerRemaps =
            {
                ("Mat_PlayerSkin", mSkin),
                ("Mat_PlayerJacket", mJacket),
                ("Mat_PlayerPants", mPants),
                ("Mat_PlayerGear", mGear)
            };

            RemapFbx("Assets/Models/Player_Survivor.fbx", playerRemaps);
            RemapFbx("Assets/Models/Player_FPP_Arm.fbx", playerRemaps);

            GameObject playerModelFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Player_Survivor.fbx");
            GameObject fppArmFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Player_FPP_Arm.fbx");

            // 3. Aktualizacja SampleScene
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            PlayerStats playerStats = Object.FindAnyObjectByType<PlayerStats>();
            if (playerStats != null)
            {
                Transform playerRoot = playerStats.transform;

                // Skala i CharacterController dokładnie na poziomie zwykłego zombie (~1.80 m)
                CharacterController cc = playerRoot.GetComponent<CharacterController>();
                if (cc != null)
                {
                    cc.height = 1.80f;
                    cc.radius = 0.35f;
                    cc.center = new Vector3(0f, 0.90f, 0f);
                    EditorUtility.SetDirty(cc);
                }

                // Kamera FPP na wygodnej wysokości oczu dla postaci 1.80 m (Y = 1.60)
                Transform camRoot = playerRoot.Find("PlayerCameraRoot");
                if (camRoot != null)
                {
                    camRoot.localPosition = new Vector3(0f, 1.60f, 0f);
                    EditorUtility.SetDirty(camRoot);
                }

                // Wyłączamy starą bryłę kapsuły na graczu (w tym dziecko "Capsule" i "Geometry"), aby NIE rzucała cienia kapsuły
                MeshRenderer capsuleMr = playerRoot.GetComponent<MeshRenderer>();
                if (capsuleMr != null)
                {
                    capsuleMr.shadowCastingMode = ShadowCastingMode.Off;
                    capsuleMr.enabled = false;
                    EditorUtility.SetDirty(capsuleMr);
                }

                string[] legacyVisualNames = { "Capsule", "Geometry" };
                for (int n = 0; n < legacyVisualNames.Length; n++)
                {
                    Transform legacyChild = playerRoot.Find(legacyVisualNames[n]);
                    if (legacyChild != null)
                    {
                        foreach (MeshRenderer mr in legacyChild.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            mr.enabled = false;
                            EditorUtility.SetDirty(mr);
                        }
                    }
                }

                // Wstawiamy spójny model low-poly gracza (Player_Survivor.fbx)
                if (playerModelFbx != null)
                {
                    Transform existingModel = playerRoot.Find("PlayerModel_LowPoly");
                    if (existingModel != null)
                        Object.DestroyImmediate(existingModel.gameObject);

                    GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(playerModelFbx, playerRoot);
                    modelInst.name = "PlayerModel_LowPoly";
                    modelInst.transform.localPosition = Vector3.zero;
                    modelInst.transform.localRotation = Quaternion.identity;
                    modelInst.transform.localScale = Vector3.one;

                    // W FPP model ciała rzuca realistyczny cień gracza, a jednocześnie nie zasłania widoku kamery
                    foreach (Renderer r in modelInst.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                    foreach (Collider col in modelInst.GetComponentsInChildren<Collider>(true))
                    {
                        Object.DestroyImmediate(col);
                    }
                }
            }

            // 4. Podpięcie widocznej dłoni / przedramienia FPP pod WeaponHotbarController
            WeaponHotbarController hotbar = Object.FindAnyObjectByType<WeaponHotbarController>();
            if (hotbar != null && fppArmFbx != null)
            {
                SerializedObject so = new SerializedObject(hotbar);
                SerializedProperty armProp = so.FindProperty("fppArmPrefab");
                if (armProp != null)
                {
                    armProp.objectReferenceValue = fppArmFbx;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hotbar);
                }
            }

            // 5. Upewnienie się, że HudAndMenuUI ma referencję do PlayerStats, a GameOverPanel jest na wierzchu
            HudAndMenuUI hudUI = Object.FindAnyObjectByType<HudAndMenuUI>();
            if (hudUI != null && playerStats != null)
            {
                SerializedObject so = new SerializedObject(hudUI);
                SerializedProperty psProp = so.FindProperty("playerStats");
                if (psProp != null)
                {
                    psProp.objectReferenceValue = playerStats;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hudUI);
                }

                if (playerStats.gameOverPanel != null)
                    playerStats.gameOverPanel.transform.SetAsLastSibling();
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[PlayerModelHandAndPolishAutoSetup] Zastosowano model gracza Player_Survivor (~1.80 m), dłoń FPP Player_FPP_Arm, nowe dźwięki zombie i ukrywanie HUD-u przy śmierci.");
            return true;
        }

        private static void RemapFbx(string fbxPath, (string matName, Material mat)[] remaps)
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

        private static Material GetOrCreateUrpMaterial(string path, Color baseColor, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
