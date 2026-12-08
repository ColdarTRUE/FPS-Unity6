using FPS.Systems;
using UnityEditor;
using UnityEngine;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje import modelu Assets/Models/Zombie_LowPoly.fbx pod URP (bez różowych materiałów)
    /// oraz podmienia bryłę w Assets/Prefabs/Zombies/Zombie_Normal.prefab na nowy model Low Poly Zombie
    /// z dopasowanym CapsuleColliderem (wysokość 1.8 m, pivot na Y = 0) i animacją proceduralną.
    /// </summary>
    [InitializeOnLoad]
    public static class LowPolyZombieAutoSetup
    {
        private const string DonePrefKey = "FPS_LowPolyZombieAutoSetup_v1_Done";
        private const string FbxPath = "Assets/Models/Zombie_LowPoly.fbx";
        private const string NormalPrefabPath = "Assets/Prefabs/Zombies/Zombie_Normal.prefab";

        static LowPolyZombieAutoSetup()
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

        [MenuItem("Tools/FPS/Replace Zombie_Normal With LowPoly FBX")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[LowPolyZombieAutoSetup] Nie znaleziono pliku FBX: " + FbxPath);
                return false;
            }

            EnsureFolder("Assets/Materials/FPS/Zombie");

            // 1. Spójne materiały URP Lit dla wszystkich segmentów zombie
            Material matSkin = GetOrCreateUrpMaterial("Assets/Materials/FPS/Zombie/Mat_ZombieSkin.mat", new Color(0.36f, 0.49f, 0.30f), 0.15f);
            Material matShirt = GetOrCreateUrpMaterial("Assets/Materials/FPS/Zombie/Mat_ZombieShirt.mat", new Color(0.20f, 0.22f, 0.24f), 0.08f);
            Material matPants = GetOrCreateUrpMaterial("Assets/Materials/FPS/Zombie/Mat_ZombiePants.mat", new Color(0.13f, 0.16f, 0.22f), 0.08f);
            Material matBoots = GetOrCreateUrpMaterial("Assets/Materials/FPS/Zombie/Mat_ZombieBoots.mat", new Color(0.11f, 0.08f, 0.06f), 0.12f);
            Material matEyes = GetOrCreateUrpMaterial("Assets/Materials/FPS/Zombie/Mat_ZombieEyes.mat", new Color(0.95f, 0.82f, 0.20f), 0.85f, new Color(0.95f, 0.78f, 0.15f) * 1.8f);

            // 2. Remapowanie materiałów FBX bezpośrednio na materiały URP (zero różowych shaderów)
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_ZombieSkin"), matSkin);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_ZombieShirt"), matShirt);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_ZombiePants"), matPants);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_ZombieBoots"), matBoots);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_ZombieEyes"), matEyes);
            importer.SaveAndReimport();

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
            {
                Debug.LogWarning("[LowPolyZombieAutoSetup] Nie udało się załadować modelu FBX po reimporcie.");
                return false;
            }

            // 3. Podmiana bryły w Zombie_Normal.prefab
            GameObject prefabContents = PrefabUtility.LoadPrefabContents(NormalPrefabPath);
            if (prefabContents == null)
            {
                Debug.LogWarning("[LowPolyZombieAutoSetup] Nie znaleziono prefaba: " + NormalPrefabPath);
                return false;
            }

            // Usuwamy stare bryły/dzieci wizualne oraz stare collidery na dzieciach
            for (int i = prefabContents.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(prefabContents.transform.GetChild(i).gameObject);
            }

            // Jeśli na roocie był MeshRenderer / MeshFilter ze starej kapsuły, usuwamy go
            MeshRenderer rootMr = prefabContents.GetComponent<MeshRenderer>();
            if (rootMr != null) Object.DestroyImmediate(rootMr);
            MeshFilter rootMf = prefabContents.GetComponent<MeshFilter>();
            if (rootMf != null) Object.DestroyImmediate(rootMf);

            // Wstawiamy nowy model Low Poly Zombie z pivotem dokładnie na spodzie stóp (Y = 0)
            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, prefabContents.transform);
            modelInstance.name = "Zombie_LowPoly_Model";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Dopasowujemy CapsuleCollider na roocie do sylwetki 1.8 m (górne ~32% = strefa celnego trafienia w głowę)
            CapsuleCollider cap = prefabContents.GetComponent<CapsuleCollider>();
            if (cap == null) cap = prefabContents.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.90f, 0f);
            cap.radius = 0.36f;
            cap.height = 1.80f;
            cap.direction = 1; // oś Y
            cap.isTrigger = false;

            // Dodajemy lekką animację proceduralną kończyn
            if (prefabContents.GetComponent<ZombieProceduralAnimator>() == null)
                prefabContents.AddComponent<ZombieProceduralAnimator>();

            PrefabUtility.SaveAsPrefabAsset(prefabContents, NormalPrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabContents);

            AssetDatabase.SaveAssets();
            Debug.Log("[LowPolyZombieAutoSetup] Podmieniono model w Zombie_Normal.prefab na Zombie_LowPoly.fbx z materiałami URP, dopasowanym CapsuleColliderem (1.8 m) i animacją proceduralną.");
            return true;
        }

        private static Material GetOrCreateUrpMaterial(string path, Color baseColor, float smoothness, Color? emission = null)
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
