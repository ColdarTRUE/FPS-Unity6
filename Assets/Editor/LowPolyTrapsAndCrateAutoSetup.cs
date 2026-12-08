using FPS.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje materiały URP (w tym Emission dla pułapki prądowej) i import 3 modeli FBX:
    /// - Trap_WoodenFloor.fbx -> Assets/Prefabs/FPS/Trap_WoodenFloor.prefab (zachowana logika i brak odrzutu)
    /// - Trap_ElectricWall.fbx -> Assets/Prefabs/FPS/Trap_ElectricWall.prefab (ścisły TrapInspectHitbox)
    /// - SupplyCrate.fbx -> Assets/Prefabs/FPS/Crate_WeaponSupply.prefab (skrzynia na 5. falę)
    /// </summary>
    [InitializeOnLoad]
    public static class LowPolyTrapsAndCrateAutoSetup
    {
        private const string DonePrefKey = "FPS_LowPolyTrapsAndCrateAutoSetup_v1_Done";

        static LowPolyTrapsAndCrateAutoSetup()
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

        [MenuItem("Tools/FPS/Apply LowPoly Traps & SupplyCrate Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Props");

            // 1. Materiały URP Lit + Emission
            Material mTrapWood = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_TrapWood.mat", new Color(0.50f, 0.30f, 0.14f), 0.18f);
            Material mTrapMetal = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_TrapMetal.mat", new Color(0.28f, 0.30f, 0.34f), 0.58f, null, 0.78f);
            Material mTrapSpikes = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_TrapSpikes.mat", new Color(0.62f, 0.64f, 0.68f), 0.70f, null, 0.88f);

            Material mElecHousing = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_ElectricHousing.mat", new Color(0.15f, 0.20f, 0.27f), 0.50f, null, 0.45f);
            Material mElecGlow = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_ElectricGlow.mat", new Color(0.20f, 0.88f, 1.0f), 0.88f, new Color(0.18f, 0.88f, 1.0f) * 2.4f, 0.1f);

            Material mCrateWood = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_CrateWood.mat", new Color(0.46f, 0.29f, 0.14f), 0.16f);
            Material mCrateMetal = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_CrateMetal.mat", new Color(0.22f, 0.24f, 0.27f), 0.60f, null, 0.80f);
            Material mCrateAccent = GetOrCreateUrpMaterial("Assets/Materials/FPS/Props/Mat_CrateAccent.mat", new Color(0.90f, 0.68f, 0.16f), 0.72f, new Color(0.85f, 0.62f, 0.10f) * 0.8f, 0.65f);

            // 2. Remapowanie materiałów URP na 3 plikach FBX
            RemapFbx("Assets/Models/Trap_WoodenFloor.fbx", new (string, Material)[]
            {
                ("Mat_TrapWood", mTrapWood),
                ("Mat_TrapMetal", mTrapMetal),
                ("Mat_TrapSpikes", mTrapSpikes)
            });

            RemapFbx("Assets/Models/Trap_ElectricWall.fbx", new (string, Material)[]
            {
                ("Mat_ElectricHousing", mElecHousing),
                ("Mat_TrapMetal", mTrapMetal),
                ("Mat_ElectricGlow", mElecGlow)
            });

            RemapFbx("Assets/Models/SupplyCrate.fbx", new (string, Material)[]
            {
                ("Mat_CrateWood", mCrateWood),
                ("Mat_CrateMetal", mCrateMetal),
                ("Mat_CrateAccent", mCrateAccent)
            });

            // 3. Podmiana wizualiów w Trap_WoodenFloor.prefab (zachowana logika, brak odrzutu, ścisły hitbox inspekcji)
            ReplacePrefabVisual("Assets/Prefabs/FPS/Trap_WoodenFloor.prefab", "Assets/Models/Trap_WoodenFloor.fbx", "TrapModel",
                preserveChildName: "TrapInspectHitbox",
                inspectCenter: new Vector3(0f, 0.14f, 0f),
                inspectSize: new Vector3(1.34f, 0.28f, 1.34f));

            // 4. Podmiana wizualiów w Trap_ElectricWall.prefab (ścisły hitbox inspekcji dopasowany do skrzynki 0.94 x 0.94 x 0.33)
            ReplacePrefabVisual("Assets/Prefabs/FPS/Trap_ElectricWall.prefab", "Assets/Models/Trap_ElectricWall.fbx", "TrapModel",
                preserveChildName: "TrapInspectHitbox",
                inspectCenter: new Vector3(0f, 0f, 0.165f),
                inspectSize: new Vector3(0.94f, 0.94f, 0.33f));

            // 5. Podmiana wizualiów w Crate_WeaponSupply.prefab (dopasowanie BoxCollidera do 1.04 x 0.87 x 1.09)
            string cratePrefabPath = "Assets/Prefabs/FPS/Crate_WeaponSupply.prefab";
            GameObject crateFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/SupplyCrate.fbx");
            if (crateFbx != null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(cratePrefabPath);
                if (contents != null)
                {
                    for (int i = contents.transform.childCount - 1; i >= 0; i--)
                        Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);

                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(crateFbx, contents.transform);
                    model.name = "SupplyCrateModel";
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one;

                    BoxCollider bc = contents.GetComponent<BoxCollider>();
                    if (bc == null) bc = contents.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.44f, 0f);
                    bc.size = new Vector3(1.06f, 0.88f, 1.10f);

                    PrefabUtility.SaveAsPrefabAsset(contents, cratePrefabPath);
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            // 6. Upewniamy się, że WaveManager na SampleScene ma crateSpawnPosition na Y = 0 i podpięty prefab skrzynki
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject gameSystems = GameObject.Find("GameSystems");
            if (gameSystems != null)
            {
                WaveManager wm = gameSystems.GetComponent<WaveManager>();
                if (wm != null)
                {
                    wm.crateSpawnPosition = new Vector3(0f, 0f, 0f);
                    wm.weaponCratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cratePrefabPath);
                    EditorUtility.SetDirty(wm);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[LowPolyTrapsAndCrateAutoSetup] Podpięto modele Low Poly FBX: Trap_WoodenFloor, Trap_ElectricWall (z URP Emission i ścisłym hitboxem inspekcji) oraz SupplyCrate.");
            return true;
        }

        private static void ReplacePrefabVisual(string prefabPath, string fbxPath, string modelObjName, string preserveChildName, Vector3 inspectCenter, Vector3 inspectSize)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return;

            for (int i = contents.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = contents.transform.GetChild(i);
                if (child.name == preserveChildName)
                    continue;
                Object.DestroyImmediate(child.gameObject);
            }

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, contents.transform);
            model.name = modelObjName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // Usuwamy ewentualne niepotrzebne collidery z modelu, zostawiając główny trigger + ścisły TrapInspectHitbox
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);

            Transform inspectT = contents.transform.Find(preserveChildName);
            if (inspectT == null)
            {
                GameObject hb = new GameObject(preserveChildName);
                hb.transform.SetParent(contents.transform, false);
                hb.AddComponent<BoxCollider>();
                hb.AddComponent<TrapInspectTarget>();
                inspectT = hb.transform;
            }

            BoxCollider inspectCol = inspectT.GetComponent<BoxCollider>();
            if (inspectCol != null)
            {
                inspectCol.isTrigger = true;
                inspectCol.center = inspectCenter;
                inspectCol.size = inspectSize;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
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
