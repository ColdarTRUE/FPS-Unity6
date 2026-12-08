using FPS.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje materiały URP i import 5 nowych modeli FBX z Blendera:
    /// - Zombie_Runner.fbx -> Assets/Prefabs/Zombies/Zombie_Runner.prefab
    /// - Zombie_Tank.fbx   -> Assets/Prefabs/Zombies/Zombie_Tank.prefab
    /// - Weapon_Bat.fbx    -> Assets/Data/FPS/Weapons/Weapon_3_Noz.asset (Pałka)
    /// - Weapon_Pistol.fbx -> Assets/Data/FPS/Weapons/Weapon_2_Pistolet.asset
    /// - Weapon_Rifle.fbx  -> Assets/Data/FPS/Weapons/Weapon_1_Karabin.asset
    /// oraz podpina WeaponHolder na MainCamera w SampleScene (wyłączając starą bryłę zastępczą).
    /// </summary>
    [InitializeOnLoad]
    public static class LowPolyModelsAutoSetup
    {
        private const string DonePrefKey = "FPS_LowPolyModelsAutoSetup_v1_Done";

        static LowPolyModelsAutoSetup()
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

        [MenuItem("Tools/FPS/Apply LowPoly Zombies & Weapons Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Models");

            // 1. Materiały URP Lit (zero różowych shaderów)
            Material mRunnerSkin = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_RunnerSkin.mat", new Color(0.42f, 0.50f, 0.32f), 0.15f);
            Material mRunnerShirt = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_RunnerShirt.mat", new Color(0.85f, 0.28f, 0.12f), 0.10f);
            Material mRunnerPants = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_RunnerPants.mat", new Color(0.14f, 0.14f, 0.17f), 0.10f);
            Material mRunnerBoots = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_RunnerBoots.mat", new Color(0.18f, 0.14f, 0.12f), 0.12f);
            Material mRunnerEyes = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_RunnerEyes.mat", new Color(1.0f, 0.35f, 0.15f), 0.85f, new Color(1.0f, 0.30f, 0.10f) * 1.8f);

            Material mTankSkin = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_TankSkin.mat", new Color(0.28f, 0.38f, 0.26f), 0.12f);
            Material mTankArmor = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_TankArmor.mat", new Color(0.14f, 0.15f, 0.18f), 0.45f, null, 0.35f);
            Material mTankCloth = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_TankCloth.mat", new Color(0.12f, 0.12f, 0.14f), 0.08f);
            Material mTankEyes = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_TankEyes.mat", new Color(1.0f, 0.22f, 0.12f), 0.85f, new Color(1.0f, 0.20f, 0.10f) * 1.8f);

            Material mBatWood = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_BatWood.mat", new Color(0.52f, 0.31f, 0.14f), 0.22f);
            Material mBatGrip = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_BatGrip.mat", new Color(0.11f, 0.11f, 0.13f), 0.10f);
            Material mWeaponMetal = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_WeaponMetal.mat", new Color(0.24f, 0.26f, 0.30f), 0.58f, null, 0.75f);
            Material mWeaponSlide = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_WeaponSlide.mat", new Color(0.38f, 0.41f, 0.45f), 0.65f, null, 0.80f);
            Material mWeaponGrip = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_WeaponGrip.mat", new Color(0.12f, 0.12f, 0.13f), 0.12f);
            Material mWeaponAccent = GetOrCreateUrpMaterial("Assets/Materials/FPS/Models/Mat_WeaponAccent.mat", new Color(0.25f, 0.85f, 1.0f), 0.85f, new Color(0.25f, 0.85f, 1.0f) * 1.6f);

            // 2. Remapowanie materiałów URP na wszystkich 5 plikach FBX
            RemapFbx("Assets/Models/Zombie_Runner.fbx", new (string, Material)[]
            {
                ("Mat_RunnerSkin", mRunnerSkin),
                ("Mat_RunnerShirt", mRunnerShirt),
                ("Mat_RunnerPants", mRunnerPants),
                ("Mat_RunnerBoots", mRunnerBoots),
                ("Mat_RunnerEyes", mRunnerEyes)
            });

            RemapFbx("Assets/Models/Zombie_Tank.fbx", new (string, Material)[]
            {
                ("Mat_TankSkin", mTankSkin),
                ("Mat_TankArmor", mTankArmor),
                ("Mat_TankCloth", mTankCloth),
                ("Mat_TankEyes", mTankEyes)
            });

            RemapFbx("Assets/Models/Weapon_Bat.fbx", new (string, Material)[]
            {
                ("Mat_BatWood", mBatWood),
                ("Mat_BatGrip", mBatGrip),
                ("Mat_WeaponMetal", mWeaponMetal)
            });

            RemapFbx("Assets/Models/Weapon_Pistol.fbx", new (string, Material)[]
            {
                ("Mat_WeaponMetal", mWeaponMetal),
                ("Mat_WeaponSlide", mWeaponSlide),
                ("Mat_WeaponGrip", mWeaponGrip),
                ("Mat_WeaponAccent", mWeaponAccent)
            });

            RemapFbx("Assets/Models/Weapon_Rifle.fbx", new (string, Material)[]
            {
                ("Mat_WeaponMetal", mWeaponMetal),
                ("Mat_WeaponSlide", mWeaponSlide),
                ("Mat_WeaponGrip", mWeaponGrip),
                ("Mat_WeaponAccent", mWeaponAccent)
            });

            // 3. Podmiana modeli w prefabach Zombie_Runner oraz Zombie_Tank
            ReplaceZombiePrefabModel("Assets/Prefabs/Zombies/Zombie_Runner.prefab", "Assets/Models/Zombie_Runner.fbx", 1.72f, 0.32f);
            ReplaceZombiePrefabModel("Assets/Prefabs/Zombies/Zombie_Tank.prefab", "Assets/Models/Zombie_Tank.fbx", 2.22f, 0.52f);

            // 4. Podpięcie modeli broni pod WeaponSlotData (Pałka, Pistolet, Karabin)
            GameObject batFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Bat.fbx");
            GameObject pistolFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Pistol.fbx");
            GameObject rifleFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Rifle.fbx");

            WeaponSlotData wBat = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_3_Noz.asset");
            if (wBat != null && batFbx != null) { wBat.viewModelPrefab = batFbx; EditorUtility.SetDirty(wBat); }

            WeaponSlotData wPistol = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_2_Pistolet.asset");
            if (wPistol != null && pistolFbx != null) { wPistol.viewModelPrefab = pistolFbx; EditorUtility.SetDirty(wPistol); }

            WeaponSlotData wRifle = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_1_Karabin.asset");
            if (wRifle != null && rifleFbx != null) { wRifle.viewModelPrefab = rifleFbx; EditorUtility.SetDirty(wRifle); }

            // 5. Aktualizacja SampleScene: wyłączamy starą kostkę broni na MainCamera i kierujemy odrzut na WeaponHolder
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");
            if (playerRig != null)
            {
                Transform camT = playerRig.transform.Find("MainCamera");
                if (camT != null)
                {
                    Transform weaponHolder = camT.Find("WeaponHolder");
                    WeaponController wc = camT.GetComponent<WeaponController>();

                    if (wc != null && wc.weaponModel != null && wc.weaponModel != weaponHolder)
                    {
                        wc.weaponModel.gameObject.SetActive(false);
                    }

                    if (wc != null && weaponHolder != null)
                    {
                        wc.weaponModel = weaponHolder;
                        EditorUtility.SetDirty(wc);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[LowPolyModelsAutoSetup] Zaimportowano i podpięto wszystkie 5 modeli Low Poly FBX (Zombie_Runner, Zombie_Tank, Weapon_Bat, Weapon_Pistol, Weapon_Rifle) z materiałami URP.");
            return true;
        }

        private static void RemapFbx(string fbxPath, (string matName, Material mat)[] remaps)
        {
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            for (int i = 0; i < remaps.Length; i++)
            {
                if (remaps[i].mat != null)
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), remaps[i].matName), remaps[i].mat);
                }
            }
            importer.SaveAndReimport();
        }

        private static void ReplaceZombiePrefabModel(string prefabPath, string fbxPath, float height, float radius)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return;

            for (int i = contents.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);

            MeshRenderer rootMr = contents.GetComponent<MeshRenderer>();
            if (rootMr != null) Object.DestroyImmediate(rootMr);
            MeshFilter rootMf = contents.GetComponent<MeshFilter>();
            if (rootMf != null) Object.DestroyImmediate(rootMf);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, contents.transform);
            model.name = "ZombieModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            CapsuleCollider cap = contents.GetComponent<CapsuleCollider>();
            if (cap == null) cap = contents.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, height * 0.5f, 0f);
            cap.radius = radius;
            cap.height = height;
            cap.direction = 1;
            cap.isTrigger = false;

            if (contents.GetComponent<ZombieProceduralAnimator>() == null)
                contents.AddComponent<ZombieProceduralAnimator>();

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static Material GetOrCreateUrpMaterial(string path, Color baseColor, float smoothness, Color? emission = null, float metallic = 0f)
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
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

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
