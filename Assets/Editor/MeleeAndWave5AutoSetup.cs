using System.Collections.Generic;
using FPS.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje start z pałką (Slot 3), prefaby Low Poly (ViewModel_Palka, Crate_WeaponSupply),
    /// 30-sekundową przerwę ze skrzynką przed 5. falą, 4 karty ulepszeń pałki w UpgradeManager
    /// oraz zaktualizowane dropy (deski + rzadsza amunicja) na wszystkich 4 prefabach zombie.
    /// Uruchamia się automatycznie raz po kompilacji w Edit Mode lub ręcznie z menu Tools -> FPS.
    /// </summary>
    [InitializeOnLoad]
    public static class MeleeAndWave5AutoSetup
    {
        private const string DonePrefKey = "FPS_MeleeAndWave5AutoSetup_v1_Done";

        static MeleeAndWave5AutoSetup()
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

        [MenuItem("Tools/FPS/Apply Melee Start & Wave 5 Crate Setup")]
        public static void ApplySetupMenu()
        {
            ApplySetupInternal();
            EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static void ApplySetupInternal()
        {
            // 1. Materiały Low Poly
            Material matWood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Mat_Wood.mat");
            Material matGrip = GetOrCreateMaterial("Assets/Materials/FPS/Mat_BatGrip.mat", new Color(0.14f, 0.14f, 0.16f));
            Material matCrateMetal = GetOrCreateMaterial("Assets/Materials/FPS/Mat_CrateMetal.mat", new Color(0.88f, 0.68f, 0.18f));
            AudioClip clipWood = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/wooden_trap.mp3");
            AudioClip clipCrateOpen = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/pistol_reload.mp3");

            // 2. Prefab Low Poly pałki (ViewModel_Palka.prefab)
            GameObject batRoot = new GameObject("ViewModel_Palka");

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "BatHandle";
            handle.transform.SetParent(batRoot.transform, false);
            handle.transform.localPosition = new Vector3(0f, -0.04f, 0.04f);
            handle.transform.localRotation = Quaternion.Euler(22f, 0f, 10f);
            handle.transform.localScale = new Vector3(0.045f, 0.16f, 0.045f);
            handle.GetComponent<Renderer>().sharedMaterial = matGrip;
            Object.DestroyImmediate(handle.GetComponent<Collider>());

            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "BatBarrel";
            barrel.transform.SetParent(batRoot.transform, false);
            barrel.transform.localPosition = new Vector3(-0.04f, 0.18f, 0.13f);
            barrel.transform.localRotation = Quaternion.Euler(22f, 0f, 10f);
            barrel.transform.localScale = new Vector3(0.078f, 0.24f, 0.078f);
            if (matWood != null) barrel.GetComponent<Renderer>().sharedMaterial = matWood;
            Object.DestroyImmediate(barrel.GetComponent<Collider>());

            GameObject prefabBat = PrefabUtility.SaveAsPrefabAsset(batRoot, "Assets/Prefabs/FPS/ViewModel_Palka.prefab");
            Object.DestroyImmediate(batRoot);

            // 3. Prefab Low Poly skrzynki z bronią (Crate_WeaponSupply.prefab)
            GameObject crateRoot = new GameObject("Crate_WeaponSupply");
            BoxCollider crateCol = crateRoot.AddComponent<BoxCollider>();
            crateCol.size = new Vector3(1.1f, 0.85f, 1.1f);
            crateCol.center = new Vector3(0f, 0.42f, 0f);

            WeaponSupplyCrate crateComp = crateRoot.AddComponent<WeaponSupplyCrate>();
            crateComp.openClip = clipCrateOpen;

            GameObject crateBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crateBody.name = "CrateBody";
            crateBody.transform.SetParent(crateRoot.transform, false);
            crateBody.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            crateBody.transform.localScale = new Vector3(1.0f, 0.78f, 1.0f);
            if (matWood != null) crateBody.GetComponent<Renderer>().sharedMaterial = matWood;
            Object.DestroyImmediate(crateBody.GetComponent<Collider>());

            GameObject crateBand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crateBand.name = "CrateGoldBand";
            crateBand.transform.SetParent(crateRoot.transform, false);
            crateBand.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            crateBand.transform.localScale = new Vector3(1.06f, 0.16f, 1.06f);
            crateBand.GetComponent<Renderer>().sharedMaterial = matCrateMetal;
            Object.DestroyImmediate(crateBand.GetComponent<Collider>());

            GameObject crateLid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crateLid.name = "CrateLid";
            crateLid.transform.SetParent(crateRoot.transform, false);
            crateLid.transform.localPosition = new Vector3(0f, 0.81f, 0f);
            crateLid.transform.localScale = new Vector3(1.04f, 0.08f, 1.04f);
            crateLid.GetComponent<Renderer>().sharedMaterial = matCrateMetal;
            Object.DestroyImmediate(crateLid.GetComponent<Collider>());

            GameObject prefabCrate = PrefabUtility.SaveAsPrefabAsset(crateRoot, "Assets/Prefabs/FPS/Crate_WeaponSupply.prefab");
            Object.DestroyImmediate(crateRoot);

            // 4. Konfiguracja assetów broni: na start TYLKO Pałka (Slot 3); Pistolet i Karabin zablokowane
            WeaponSlotData w1 = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_1_Karabin.asset");
            if (w1 != null)
            {
                w1.unlockedByDefault = false;
                EditorUtility.SetDirty(w1);
            }

            WeaponSlotData w2 = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_2_Pistolet.asset");
            if (w2 != null)
            {
                w2.unlockedByDefault = false;
                EditorUtility.SetDirty(w2);
            }

            WeaponSlotData w3 = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_3_Noz.asset");
            if (w3 != null)
            {
                w3.displayName = "Pałka";
                w3.slotType = HotbarSlotType.MeleeWeapon;
                w3.unlockedByDefault = true;
                w3.usesAmmo = false;
                w3.viewModelPrefab = prefabBat;
                EditorUtility.SetDirty(w3);
            }

            // 5. Aktualizacja dropów na wszystkich 4 prefabach zombie (rzadsza amunicja 12%, deski 28%, złom 22%)
            GameObject prefabDeska = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FPS/Pickup_Deska.prefab");
            GameObject prefabZlom = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FPS/Pickup_Zlom.prefab");
            GameObject prefabAmmo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/FPS/Pickup_AmunicjaPistolet.prefab");

            string[] zombiePrefabs =
            {
                "Assets/Prefabs/Zombies/Zombie_Normal.prefab",
                "Assets/Prefabs/Zombies/Zombie_Runner.prefab",
                "Assets/Prefabs/Zombies/Zombie_Tank.prefab",
                "Assets/Prefabs/Zombies/Zombie_Exploder.prefab"
            };

            for (int i = 0; i < zombiePrefabs.Length; i++)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(zombiePrefabs[i]);
                if (contents == null) continue;

                ZombieEnemy ze = contents.GetComponent<ZombieEnemy>();
                if (ze != null)
                {
                    ze.pistolAmmoDropPrefab = prefabAmmo;
                    ze.woodPlankDropPrefab = prefabDeska;
                    ze.scrapDropPrefab = prefabZlom;
                    ze.ammoDropChance = 0.12f;
                    ze.woodDropChance = 0.28f;
                    ze.scrapDropChance = 0.22f;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, zombiePrefabs[i]);
                PrefabUtility.UnloadPrefabContents(contents);
            }

            // 6. Konfiguracja sceny SampleScene (otwieramy jeśli nie jest aktywna, modyfikujemy i zapisujemy)
            string previousScenePath = SceneManager.GetActiveScene().path;
            bool openedSample = false;
            Scene sampleScene = SceneManager.GetActiveScene();

            if (sampleScene.path != "Assets/Scenes/SampleScene.unity")
            {
                sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
                openedSample = true;
            }

            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");
            GameObject gameSystems = GameObject.Find("GameSystems");

            WeaponHotbarController hotbarCtrl = playerRig != null ? playerRig.GetComponent<WeaponHotbarController>() : null;
            if (hotbarCtrl != null)
            {
                SerializedObject soHb = new SerializedObject(hotbarCtrl);
                soHb.FindProperty("startingSlotIndex").intValue = 2; // Slot 3 = Pałka
                soHb.ApplyModifiedPropertiesWithoutUndo();
            }

            if (playerRig != null)
            {
                Transform camT = playerRig.transform.Find("MainCamera");
                WeaponController wc = camT != null ? camT.GetComponent<WeaponController>() : null;
                if (wc != null)
                {
                    wc.meleeSwingClip = clipWood;
                    EditorUtility.SetDirty(wc);
                }
            }

            if (gameSystems != null)
            {
                WaveManager wm = gameSystems.GetComponent<WaveManager>();
                if (wm != null)
                {
                    wm.crateWaveNumber = 5;
                    wm.crateWaveBreakDuration = 30f;
                    wm.weaponCratePrefab = prefabCrate;
                    wm.crateSpawnPosition = new Vector3(0f, 0.5f, 0f);
                    EditorUtility.SetDirty(wm);
                }

                UpgradeManager um = gameSystems.GetComponent<UpgradeManager>();
                if (um != null)
                {
                    um.hotbarController = hotbarCtrl;
                    if (um.upgradePool == null)
                        um.upgradePool = new List<UpgradeManager.UpgradeCardData>();

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.MeleeDamage,
                        "Mocniejsze uderzenie pałką (+12 DMG)",
                        "Zwiększa bazowe obrażenia uderzenia pałką do walki wręcz o +12 DMG.", 12f);

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.MeleeRange,
                        "Dłuższy zasięg pałki (+0.6 m)",
                        "Wydłuża zasięg uderzenia pałką przed graczem o +0.6 metra.", 0.6f);

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.MeleeCleave,
                        "Zamach obszarowy pałką (+2 cele)",
                        "Pozwala trafiać jednym zamachem pałką kolejnych +2 zombie znajdujących się przed graczem.", 2f);

                    EnsureCard(um.upgradePool, UpgradeManager.UpgradeType.MeleeSpeedAndKnockback,
                        "Szybszy zamach i odrzut pałką (-15%)",
                        "Skraca czas między uderzeniami pałką o 15% oraz zwiększa odrzut trafionych wrogów.", 15f);

                    EditorUtility.SetDirty(um);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (openedSample && !string.IsNullOrEmpty(previousScenePath) && previousScenePath != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            Debug.Log("[MeleeAndWave5AutoSetup] Skonfigurowano start z pałką, prefaby ViewModel_Palka i Crate_WeaponSupply, 30s przerwę przed 5. falą, 4 karty pałki oraz dropy desek/amunicji na zombie.");
        }

        private static Material GetOrCreateMaterial(string path, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(sh);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else mat.color = color;
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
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
