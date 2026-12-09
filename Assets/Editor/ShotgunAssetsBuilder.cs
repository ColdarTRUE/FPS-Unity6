using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FPS.Systems;
using FPS.Systems.UI;

namespace FPS.EditorTools
{
    /// <summary>
    /// Buduje i zapisuje prefaby low-poly URP dla Strzelby bojowej (styl Nova CS2), Obrzyna (Sawed-Off)
    /// oraz skrzyneczki amunicji do strzelb (Pickup_ShotgunAmmo_Drop), a także ich WeaponSlotData
    /// i podpina je w MainMenu, SampleScene, OpenWorldScene i prefabach zombie.
    /// </summary>
    public static class ShotgunAssetsBuilder
    {
        private const string MatDir = "Assets/Materials/Weapons";
        private const string WeaponPrefabDir = "Assets/Prefabs/Weapons";
        private const string PickupPrefabDir = "Assets/Prefabs/Pickups";
        private const string SoDir = "Assets/ScriptableObjects";

        [MenuItem("Tools/FPS/Build Shotguns & Ammo Assets")]
        public static void BuildAll()
        {
            EnsureDir(MatDir);
            EnsureDir(WeaponPrefabDir);
            EnsureDir(PickupPrefabDir);
            EnsureDir(SoDir);

            Material steelDark = GetOrCreateMat("SG_SteelDark", new Color(0.14f, 0.16f, 0.19f), 0.45f, 0.78f);
            Material steelGun = GetOrCreateMat("SG_SteelGun", new Color(0.24f, 0.27f, 0.31f), 0.38f, 0.65f);
            Material polymer = GetOrCreateMat("SG_Polymer", new Color(0.11f, 0.12f, 0.13f), 0.22f, 0.05f);
            Material woodDark = GetOrCreateMat("SG_WoodDark", new Color(0.38f, 0.21f, 0.11f), 0.18f, 0.0f);
            Material brass = GetOrCreateMat("SG_Brass", new Color(0.84f, 0.66f, 0.22f), 0.55f, 0.80f);
            Material redShell = GetOrCreateMat("SG_RedShell", new Color(0.76f, 0.14f, 0.14f), 0.28f, 0.05f);

            // 1. Strzelba bojowa (styl Nova CS2)
            GameObject novaPrefab = BuildNovaPrefab(steelDark, steelGun, polymer, brass);

            // 2. Obrzyn (Sawed-Off)
            GameObject sawedPrefab = BuildSawedOffPrefab(steelDark, steelGun, woodDark, brass);

            // 3. Skrzyneczka amunicji do strzelb (Pickup_ShotgunAmmo_Drop)
            GameObject ammoPrefab = BuildShotgunAmmoPickupPrefab(redShell, polymer, brass);

            // 4. WeaponSlotData dla obu strzelb
            WeaponSlotData novaSlot = CreateOrUpdateSlotSO(SoDir + "/Slot_NovaShotgun.asset", "Strzelba Nova", HotbarSlotType.PrimaryWeapon, novaPrefab, 8, 0.44f);
            WeaponSlotData sawedSlot = CreateOrUpdateSlotSO(SoDir + "/Slot_SawedOff.asset", "Obrzyn", HotbarSlotType.SecondaryWeapon, sawedPrefab, 4, 0.38f);

            // 5. Podpięcie w prefabach zombie (drop amunicji do strzelb)
            string[] zombiePaths =
            {
                "Assets/Prefabs/Zombies/Zombie_Normal.prefab",
                "Assets/Prefabs/Zombies/Zombie_Runner.prefab",
                "Assets/Prefabs/Zombies/Zombie_Tank.prefab",
                "Assets/Prefabs/Zombies/Zombie_Exploder.prefab",
                "Assets/Prefabs/Zombies/Zombie_Shield.prefab"
            };
            foreach (string zp in zombiePaths)
            {
                GameObject zPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(zp);
                if (zPrefab == null) continue;
                ZombieEnemy ze = zPrefab.GetComponent<ZombieEnemy>();
                if (ze != null)
                {
                    ze.shotgunAmmoDropPrefab = ammoPrefab;
                    ze.shotgunAmmoDropChance = 0.12f;
                    EditorUtility.SetDirty(zPrefab);
                }
            }

            // 6. Podpięcie w MainMenu (GunsmithWorkshopUI)
            var mm = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var gsUi = Object.FindFirstObjectByType<GunsmithWorkshopUI>(FindObjectsInactive.Include);
            if (gsUi != null)
            {
                gsUi.novaPreviewPrefab = novaPrefab;
                gsUi.sawedOffPreviewPrefab = sawedPrefab;
                EditorUtility.SetDirty(gsUi);
            }
            EditorSceneManager.MarkSceneDirty(mm);
            EditorSceneManager.SaveScene(mm);

            // 7. Podpięcie w SampleScene i OpenWorldScene (WeaponHotbarController)
            string[] playScenes = { "Assets/Scenes/OpenWorldScene.unity", "Assets/Scenes/SampleScene.unity" };
            foreach (string sp in playScenes)
            {
                var sc = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                var hb = Object.FindFirstObjectByType<WeaponHotbarController>();
                if (hb != null)
                {
                    hb.novaShotgunSlotData = novaSlot;
                    hb.sawedOffSlotData = sawedSlot;
                    EditorUtility.SetDirty(hb);
                }
                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }

            // 8. Podpięcie skrzynki amunicji w prefabie Crate_WeaponSupply (jeśli istnieje)
            string[] crateGuids = AssetDatabase.FindAssets("Crate_WeaponSupply t:Prefab");
            for (int i = 0; i < crateGuids.Length; i++)
            {
                string cp = AssetDatabase.GUIDToAssetPath(crateGuids[i]);
                GameObject cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cp);
                var wsc = cratePrefab != null ? cratePrefab.GetComponent<WeaponSupplyCrate>() : null;
                if (wsc != null)
                {
                    wsc.shotgunAmmoBoxPrefab = ammoPrefab;
                    EditorUtility.SetDirty(cratePrefab);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ShotgunAssetsBuilder] Zbudowano Nova, Obrzyn i Pickup_ShotgunAmmo_Drop oraz podpięto w scenach i prefabach!");
        }

        private static GameObject BuildNovaPrefab(Material steelDark, Material steelGun, Material polymer, Material brass)
        {
            GameObject root = new GameObject("Weapon_NovaShotgun");
            // Korpus zamkowy (Receiver)
            AddPart(root.transform, "Receiver", new Vector3(0f, 0.02f, 0.02f), new Vector3(0.068f, 0.088f, 0.24f), steelGun);
            // Długa lufa taktyczna (Nova CS2)
            AddPart(root.transform, "Barrel", new Vector3(0f, 0.045f, 0.36f), new Vector3(0.032f, 0.032f, 0.50f), steelDark);
            // Dolna tuba magazynka
            AddPart(root.transform, "MagTube", new Vector3(0f, 0.008f, 0.32f), new Vector3(0.030f, 0.030f, 0.42f), steelDark);
            // Żebrowane czółenko pompki
            AddPart(root.transform, "PumpForend", new Vector3(0f, 0.002f, 0.28f), new Vector3(0.056f, 0.056f, 0.19f), polymer);
            // Kolba taktyczna (lekko opadająca)
            GameObject stock = AddPart(root.transform, "Stock", new Vector3(0f, -0.025f, -0.22f), new Vector3(0.056f, 0.095f, 0.27f), polymer);
            stock.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
            // Chwyt pistoletowy / szyjka kolby
            GameObject grip = AddPart(root.transform, "Grip", new Vector3(0f, -0.065f, -0.09f), new Vector3(0.048f, 0.11f, 0.065f), polymer);
            grip.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            // Muszka światłowodowa na końcu lufy
            AddPart(root.transform, "FrontSight", new Vector3(0f, 0.068f, 0.59f), new Vector3(0.014f, 0.018f, 0.022f), brass);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.045f, 0.62f);

            string path = WeaponPrefabDir + "/Weapon_NovaShotgun.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildSawedOffPrefab(Material steelDark, Material steelGun, Material woodDark, Material brass)
        {
            GameObject root = new GameObject("Weapon_SawedOff");
            // Krótki masywny korpus
            AddPart(root.transform, "Receiver", new Vector3(0f, 0.015f, 0.01f), new Vector3(0.072f, 0.086f, 0.20f), steelGun);
            // Krótka ucięta lufa (Sawed-Off)
            AddPart(root.transform, "SawedBarrel", new Vector3(0f, 0.042f, 0.23f), new Vector3(0.036f, 0.036f, 0.27f), steelDark);
            // Krótka tuba magazynka
            AddPart(root.transform, "ShortTube", new Vector3(0f, 0.006f, 0.21f), new Vector3(0.032f, 0.032f, 0.23f), steelDark);
            // Drewniane czółenko
            AddPart(root.transform, "WoodForend", new Vector3(0f, 0.000f, 0.20f), new Vector3(0.058f, 0.054f, 0.15f), woodDark);
            // Ucięta drewniana kolba / rękojeść (charakterystyczny ścięty kąt obrzyna)
            GameObject grip = AddPart(root.transform, "SawedGrip", new Vector3(0f, -0.055f, -0.14f), new Vector3(0.054f, 0.076f, 0.17f), woodDark);
            grip.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            // Mosiężny pasek na końcu uciętej lufy
            AddPart(root.transform, "MuzzleBand", new Vector3(0f, 0.025f, 0.34f), new Vector3(0.042f, 0.068f, 0.022f), brass);

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.042f, 0.38f);

            string path = WeaponPrefabDir + "/Weapon_SawedOff.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildShotgunAmmoPickupPrefab(Material redShell, Material polymer, Material brass)
        {
            GameObject root = new GameObject("Pickup_ShotgunAmmo_Drop");
            // Główna czerwona skrzyneczka amunicji do strzelb (12 gauge)
            AddPart(root.transform, "AmmoBoxBody", new Vector3(0f, 0.11f, 0f), new Vector3(0.32f, 0.20f, 0.22f), redShell);
            // Czarna pokrywa z uchwytem
            AddPart(root.transform, "AmmoBoxLid", new Vector3(0f, 0.22f, 0f), new Vector3(0.34f, 0.04f, 0.24f), polymer);
            // Mosiężny pas / zatrzask
            AddPart(root.transform, "BrassStripe", new Vector3(0f, 0.11f, 0f), new Vector3(0.33f, 0.045f, 0.23f), brass);

            SphereCollider col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.65f;
            col.center = new Vector3(0f, 0.15f, 0f);

            AmmoPickup ap = root.AddComponent<AmmoPickup>();
            ap.ammoType = AmmoType.Shotgun;
            ap.displayName = "Amunicja do Strzelb";
            ap.baseAmount = 12;

            string path = PickupPrefabDir + "/Pickup_ShotgunAmmo_Drop.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static WeaponSlotData CreateOrUpdateSlotSO(string path, string displayName, HotbarSlotType slotType, GameObject prefab, int mag, float shellReload)
        {
            WeaponSlotData so = AssetDatabase.LoadAssetAtPath<WeaponSlotData>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<WeaponSlotData>();
                AssetDatabase.CreateAsset(so, path);
            }
            so.displayName = displayName;
            so.slotType = slotType;
            so.viewModelPrefab = prefab;
            so.unlockedByDefault = false;
            so.usesAmmo = true;
            so.ammoType = AmmoType.Shotgun;
            so.magazineCapacity = mag;
            so.reloadTime = shellReload;
            EditorUtility.SetDirty(so);
            return so;
        }

        private static GameObject AddPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Material GetOrCreateMat(string name, Color color, float smoothness, float metallic)
        {
            string path = MatDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = urpLit;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
