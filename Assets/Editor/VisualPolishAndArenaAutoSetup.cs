using System.IO;
using FPS.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje:
    /// 1) Prefaby ViewModel_Pistol i ViewModel_Rifle z dokładnymi punktami MuzzlePoint na końcu lufy,
    /// 2) Materiały URP i nowe modele FBX dla Pickup_Deska (Pickup_Planks), Pickup_Zlom (Pickup_Scrap) i Pickup_AmunicjaPistolet (Pickup_Ammo),
    /// 3) Spójne ikony 2D (Sprite) w Assets/Textures/UI/ przypisane do ItemData i przepisów Craftingu,
    /// 4) Detale przetrwania Low Poly na arenie (Arena/ArenaDecor_LowPoly) bez blokowania przejść i pułapek.
    /// </summary>
    [InitializeOnLoad]
    public static class VisualPolishAndArenaAutoSetup
    {
        private const string DonePrefKey = "FPS_VisualPolishAndArenaAutoSetup_v1_Done";

        static VisualPolishAndArenaAutoSetup()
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

        [MenuItem("Tools/FPS/Apply MuzzlePoints, Pickups, UI Icons & Arena Polish")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Pickups");
            EnsureFolder("Assets/Materials/FPS/Arena");
            EnsureFolder("Assets/Textures/UI");

            // 1. Materiały URP dla pickupów i detali areny
            Material mPlankLight = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_PlankLight.mat", new Color(0.62f, 0.40f, 0.20f), 0.16f);
            Material mPlankDark = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_PlankDark.mat", new Color(0.45f, 0.27f, 0.12f), 0.14f);
            Material mPlankStrap = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_PlankStrap.mat", new Color(0.18f, 0.14f, 0.11f), 0.10f);

            Material mScrapSteel = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_ScrapSteel.mat", new Color(0.28f, 0.31f, 0.35f), 0.58f, null, 0.80f);
            Material mScrapRust = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_ScrapRust.mat", new Color(0.46f, 0.22f, 0.11f), 0.12f, null, 0.25f);
            Material mScrapBright = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_ScrapBright.mat", new Color(0.62f, 0.65f, 0.70f), 0.72f, null, 0.90f);

            Material mAmmoBox = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_AmmoBox.mat", new Color(0.22f, 0.30f, 0.18f), 0.35f, null, 0.25f);
            Material mAmmoLatch = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_AmmoLatch.mat", new Color(0.16f, 0.17f, 0.19f), 0.58f, null, 0.75f);
            Material mAmmoBrass = GetOrCreateUrpMaterial("Assets/Materials/FPS/Pickups/Mat_AmmoBrass.mat", new Color(0.92f, 0.72f, 0.18f), 0.72f, new Color(0.85f, 0.62f, 0.10f) * 0.7f, 0.85f);

            Material mArenaConc = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaConcrete.mat", new Color(0.36f, 0.37f, 0.39f), 0.08f);
            Material mArenaSteel = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaSteel.mat", new Color(0.20f, 0.22f, 0.25f), 0.55f, null, 0.75f);
            Material mArenaHazard = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaHazard.mat", new Color(0.88f, 0.64f, 0.12f), 0.35f);
            Material mFloorAccent = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_FloorAccent.mat", new Color(0.22f, 0.24f, 0.27f), 0.15f);

            // 2. Remapowanie materiałów URP na nowych plikach FBX
            RemapFbx("Assets/Models/Pickup_Planks.fbx", new (string, Material)[]
            {
                ("Mat_PlankLight", mPlankLight),
                ("Mat_PlankDark", mPlankDark),
                ("Mat_PlankStrap", mPlankStrap)
            });

            RemapFbx("Assets/Models/Pickup_Scrap.fbx", new (string, Material)[]
            {
                ("Mat_ScrapSteel", mScrapSteel),
                ("Mat_ScrapRust", mScrapRust),
                ("Mat_ScrapBright", mScrapBright)
            });

            RemapFbx("Assets/Models/Pickup_Ammo.fbx", new (string, Material)[]
            {
                ("Mat_AmmoBox", mAmmoBox),
                ("Mat_AmmoLatch", mAmmoLatch),
                ("Mat_AmmoBrass", mAmmoBrass)
            });

            RemapFbx("Assets/Models/Arena_Barrier.fbx", new (string, Material)[]
            {
                ("Mat_ArenaConcrete", mArenaConc),
                ("Mat_ArenaSteel", mArenaSteel),
                ("Mat_ArenaHazard", mArenaHazard)
            });

            // 3. Prefaby ViewModel_Pistol i ViewModel_Rifle z MuzzlePoint dokładnie na końcu lufy
            GameObject pistolVm = CreateFirearmViewModelWithMuzzle(
                "Assets/Models/Weapon_Pistol.fbx",
                "Assets/Prefabs/FPS/ViewModel_Pistol.prefab",
                "ViewModel_Pistol",
                new Vector3(0f, 0.086f, 0.23f));

            GameObject rifleVm = CreateFirearmViewModelWithMuzzle(
                "Assets/Models/Weapon_Rifle.fbx",
                "Assets/Prefabs/FPS/ViewModel_Rifle.prefab",
                "ViewModel_Rifle",
                new Vector3(0f, 0.085f, 0.63f));

            WeaponSlotData wPistol = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_2_Pistolet.asset");
            if (wPistol != null && pistolVm != null) { wPistol.viewModelPrefab = pistolVm; EditorUtility.SetDirty(wPistol); }

            WeaponSlotData wRifle = AssetDatabase.LoadAssetAtPath<WeaponSlotData>("Assets/Data/FPS/Weapons/Weapon_1_Karabin.asset");
            if (wRifle != null && rifleVm != null) { wRifle.viewModelPrefab = rifleVm; EditorUtility.SetDirty(wRifle); }

            // 4. Podmiana modeli w prefabach pickupów (Deska, Złom, Amunicja Pistoletowa)
            ReplacePickupVisual("Assets/Prefabs/FPS/Pickup_Deska.prefab", "Assets/Models/Pickup_Planks.fbx", new Vector3(0f, 0.07f, 0f), new Vector3(0.88f, 0.16f, 0.42f));
            ReplacePickupVisual("Assets/Prefabs/FPS/Pickup_Zlom.prefab", "Assets/Models/Pickup_Scrap.fbx", new Vector3(0f, 0.07f, 0f), new Vector3(0.48f, 0.16f, 0.40f));
            ReplacePickupVisual("Assets/Prefabs/FPS/Pickup_AmunicjaPistolet.prefab", "Assets/Models/Pickup_Ammo.fbx", new Vector3(0f, 0.15f, 0f), new Vector3(0.42f, 0.30f, 0.30f));

            // 5. Generacja spójnych ikon UI (Sprite) dla Deski, Złomu i Amunicji
            Sprite iconDeska = CreatePlanksIcon("Assets/Textures/UI/Icon_Deska.png");
            Sprite iconZlom = CreateScrapIcon("Assets/Textures/UI/Icon_Zlom.png");
            Sprite iconAmmo = CreateAmmoIcon("Assets/Textures/UI/Icon_Amunicja.png");

            ItemData itemDeska = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/FPS/Items/Item_Deska.asset");
            if (itemDeska != null && iconDeska != null) { itemDeska.icon = iconDeska; EditorUtility.SetDirty(itemDeska); }

            ItemData itemZlom = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/FPS/Items/Item_Zlom.asset");
            if (itemZlom != null && iconZlom != null) { itemZlom.icon = iconZlom; EditorUtility.SetDirty(itemZlom); }

            CraftingRecipeData recPistol = AssetDatabase.LoadAssetAtPath<CraftingRecipeData>("Assets/Data/FPS/Recipes/Recipe_AmunicjaPistolet.asset");
            if (recPistol != null && iconAmmo != null) { recPistol.icon = iconAmmo; EditorUtility.SetDirty(recPistol); }

            CraftingRecipeData recRifle = AssetDatabase.LoadAssetAtPath<CraftingRecipeData>("Assets/Data/FPS/Recipes/Recipe_AmunicjaKarabin.asset");
            if (recRifle != null && iconAmmo != null) { recRifle.icon = iconAmmo; EditorUtility.SetDirty(recRifle); }

            // 6. Upiększenie areny na SampleScene (narożne bariery i oznaczenie strefy centralnej — bez blokowania przejść ani pułapek)
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject arenaObj = GameObject.Find("Arena");
            GameObject barrierFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Arena_Barrier.fbx");
            if (arenaObj != null && barrierFbx != null)
            {
                Transform oldDecor = arenaObj.transform.Find("ArenaDecor_LowPoly");
                if (oldDecor != null) Object.DestroyImmediate(oldDecor.gameObject);

                GameObject decorRoot = new GameObject("ArenaDecor_LowPoly");
                decorRoot.transform.SetParent(arenaObj.transform, false);

                // 4 narożne osłony przetrwania ustawione po skosie (z dala od środka i ścian montażowych)
                Vector3[] cornerPositions =
                {
                    new Vector3(-15.5f, 0f, -15.5f),
                    new Vector3( 15.5f, 0f, -15.5f),
                    new Vector3(-15.5f, 0f,  15.5f),
                    new Vector3( 15.5f, 0f,  15.5f)
                };
                float[] cornerYaws = { 45f, -45f, 135f, -135f };

                for (int i = 0; i < cornerPositions.Length; i++)
                {
                    GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(barrierFbx, decorRoot.transform);
                    b.name = "CornerBarrier_" + (i + 1);
                    b.transform.position = cornerPositions[i];
                    b.transform.rotation = Quaternion.Euler(0f, cornerYaws[i], 0f);
                    BoxCollider bc = b.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.48f, 0f);
                    bc.size = new Vector3(2.4f, 0.96f, 0.68f);
                }

                // Delikatna płaska ramka na podłodze wyznaczająca strefę centralną (skrzynia 5. fali), bez collidera
                Vector3[] stripPos =
                {
                    new Vector3( 0f, 0.008f, -2.2f),
                    new Vector3( 0f, 0.008f,  2.2f),
                    new Vector3(-2.2f, 0.008f, 0f),
                    new Vector3( 2.2f, 0.008f, 0f)
                };
                Vector3[] stripScale =
                {
                    new Vector3(4.6f, 0.01f, 0.18f),
                    new Vector3(4.6f, 0.01f, 0.18f),
                    new Vector3(0.18f, 0.01f, 4.2f),
                    new Vector3(0.18f, 0.01f, 4.2f)
                };
                for (int i = 0; i < stripPos.Length; i++)
                {
                    GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    strip.name = "CenterZoneTrim_" + (i + 1);
                    strip.transform.SetParent(decorRoot.transform, false);
                    strip.transform.position = stripPos[i];
                    strip.transform.localScale = stripScale[i];
                    Object.DestroyImmediate(strip.GetComponent<Collider>());
                    Renderer r = strip.GetComponent<Renderer>();
                    if (r != null) r.sharedMaterial = i < 2 ? mArenaHazard : mFloorAccent;
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[VisualPolishAndArenaAutoSetup] Skonfigurowano MuzzlePoint na pistolecie/karabinie, nowe modele pickupów (Deski, Złom, Amunicja), ikony UI oraz detale areny.");
            return true;
        }

        private static GameObject CreateFirearmViewModelWithMuzzle(string fbxPath, string prefabPath, string name, Vector3 muzzleLocalPos)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;

            GameObject root = new GameObject(name);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            GameObject muzzle = new GameObject("MuzzlePoint");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = muzzleLocalPos;
            muzzle.transform.localRotation = Quaternion.identity;

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void ReplacePickupVisual(string prefabPath, string fbxPath, Vector3 colliderCenter, Vector3 colliderSize)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return;

            for (int i = contents.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);

            MeshRenderer mr = contents.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            MeshFilter mf = contents.GetComponent<MeshFilter>();
            if (mf != null) Object.DestroyImmediate(mf);

            contents.transform.localScale = Vector3.one;

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, contents.transform);
            model.name = "VisualModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            BoxCollider bc = contents.GetComponent<BoxCollider>();
            if (bc == null) bc = contents.AddComponent<BoxCollider>();
            bc.center = colliderCenter;
            bc.size = colliderSize;

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static Sprite CreatePlanksIcon(string assetPath)
        {
            Texture2D tex = NewIconTex(new Color(0.14f, 0.16f, 0.20f, 1f));
            FillRect(tex, 8, 14, 48, 12, new Color(0.62f, 0.40f, 0.20f));
            FillRect(tex, 10, 28, 44, 12, new Color(0.48f, 0.29f, 0.13f));
            FillRect(tex, 8, 42, 48, 10, new Color(0.66f, 0.44f, 0.22f));
            // Dark binding straps
            FillRect(tex, 18, 12, 5, 42, new Color(0.18f, 0.14f, 0.11f));
            FillRect(tex, 41, 12, 5, 42, new Color(0.18f, 0.14f, 0.11f));
            return SaveTextureAsSprite(tex, assetPath);
        }

        private static Sprite CreateScrapIcon(string assetPath)
        {
            Texture2D tex = NewIconTex(new Color(0.14f, 0.16f, 0.20f, 1f));
            FillRect(tex, 10, 14, 42, 24, new Color(0.46f, 0.22f, 0.11f));
            FillRect(tex, 20, 26, 26, 22, new Color(0.32f, 0.36f, 0.42f));
            FillRect(tex, 28, 32, 10, 10, new Color(0.14f, 0.16f, 0.20f));
            FillRect(tex, 14, 40, 12, 12, new Color(0.65f, 0.68f, 0.72f));
            FillRect(tex, 42, 12, 10, 10, new Color(0.65f, 0.68f, 0.72f));
            return SaveTextureAsSprite(tex, assetPath);
        }

        private static Sprite CreateAmmoIcon(string assetPath)
        {
            Texture2D tex = NewIconTex(new Color(0.14f, 0.16f, 0.20f, 1f));
            FillRect(tex, 10, 12, 44, 34, new Color(0.22f, 0.32f, 0.18f));
            FillRect(tex, 8, 44, 48, 8, new Color(0.18f, 0.26f, 0.15f));
            // 3 brass bullet icons
            for (int i = 0; i < 3; i++)
            {
                int x = 18 + i * 11;
                FillRect(tex, x, 18, 6, 16, new Color(0.92f, 0.72f, 0.18f));
                FillRect(tex, x + 1, 34, 4, 5, new Color(0.96f, 0.84f, 0.35f));
            }
            return SaveTextureAsSprite(tex, assetPath);
        }

        private static Texture2D NewIconTex(Color bg)
        {
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            tex.SetPixels(pixels);
            return tex;
        }

        private static void FillRect(Texture2D tex, int x, int y, int w, int h, Color col)
        {
            for (int py = Mathf.Max(0, y); py < Mathf.Min(tex.height, y + h); py++)
                for (int px = Mathf.Max(0, x); px < Mathf.Min(tex.width, x + w); px++)
                    tex.SetPixel(px, py, col);
        }

        private static Sprite SaveTextureAsSprite(Texture2D tex, string assetPath)
        {
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, png);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.filterMode = FilterMode.Point;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), remaps[i].matName), remaps[i].mat);
            }
            importer.SaveAndReimport();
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
