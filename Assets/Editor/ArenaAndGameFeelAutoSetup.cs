using FPS.Systems;
using FPS.Systems.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje w Unity 6 URP:
    /// 1) Arena_Environment.fbx (materiały URP Lit + Emission dla lamp, indywidualne collidery osłon taktycznych),
    /// 2) Klimat survival FPS na SampleScene (oświetlenie kierunkowe + 4 latarnie + delikatna mgła ExponentialSquared),
    /// 3) Game Feel UI & komponenty: HitmarkerUI (sfx_hitmarker.wav), LowHealthVignetteUI (<30% HP),
    ///    WeaponSwayAndBob, limit BulletImpactMark (25 / 8s), sfx_level_up.wav w UpgradeManager oraz sfx_trap_zap.wav na Trap_ElectricWall.
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaAndGameFeelAutoSetup
    {
        private const string DonePrefKey = "FPS_ArenaAndGameFeelAutoSetup_v1_Done";

        static ArenaAndGameFeelAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Arena Environment, Fog, Hitmarker, Vignette & SFX")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Environment");

            // 1. Materiały URP dla Arena_Environment.fbx
            Material mConc = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvConcrete.mat", new Color(0.32f, 0.34f, 0.37f), 0.10f);
            Material mMetal = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvDarkMetal.mat", new Color(0.15f, 0.17f, 0.20f), 0.55f, null, 0.78f);
            Material mWood = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvWood.mat", new Color(0.47f, 0.29f, 0.14f), 0.15f);
            Material mRust = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvRust.mat", new Color(0.55f, 0.21f, 0.13f), 0.32f, null, 0.35f);
            Material mHazard = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvHazard.mat", new Color(0.88f, 0.64f, 0.12f), 0.38f);
            Material mLamp = GetOrCreateUrpMaterial("Assets/Materials/FPS/Environment/Mat_EnvLampGlow.mat", new Color(1.0f, 0.88f, 0.58f), 0.90f, new Color(1.0f, 0.85f, 0.50f) * 2.8f);

            string envFbxPath = "Assets/Models/Arena_Environment.fbx";
            AssetDatabase.ImportAsset(envFbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(envFbxPath) as ModelImporter;
            if (importer != null)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvConcrete"), mConc);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvDarkMetal"), mMetal);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvWood"), mWood);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvRust"), mRust);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvHazard"), mHazard);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_EnvLampGlow"), mLamp);
                importer.SaveAndReimport();
            }

            // 2. Import nowych SFX
            AudioClip sfxHitmarker = LoadSfx("Assets/Sounds/sfx_hitmarker.wav");
            AudioClip sfxTrapZap = LoadSfx("Assets/Sounds/sfx_trap_zap.wav");
            AudioClip sfxLevelUp = LoadSfx("Assets/Sounds/sfx_level_up.wav");
            AudioClip sfxBatSwing = LoadSfx("Assets/Sounds/sfx_bat_swing.wav");
            AudioClip sfxPickup = LoadSfx("Assets/Sounds/sfx_pickup.wav");

            // 3. Trap_ElectricWall.prefab -> sfx_trap_zap.wav
            string elecPath = "Assets/Prefabs/FPS/Trap_ElectricWall.prefab";
            GameObject elecContents = PrefabUtility.LoadPrefabContents(elecPath);
            if (elecContents != null)
            {
                ElectricWallTrap ewt = elecContents.GetComponent<ElectricWallTrap>();
                if (ewt != null && sfxTrapZap != null)
                {
                    ewt.electricZapClip = sfxTrapZap;
                    EditorUtility.SetDirty(ewt);
                }
                PrefabUtility.SaveAsPrefabAsset(elecContents, elecPath);
                PrefabUtility.UnloadPrefabContents(elecContents);
            }

            // 4. Konfiguracja SampleScene.unity
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            // 4a. Arena_Environment pod Arena + indywidualne collidery osłon + 4 latarnie
            GameObject arenaObj = GameObject.Find("Arena");
            GameObject envFbx = AssetDatabase.LoadAssetAtPath<GameObject>(envFbxPath);
            if (arenaObj != null && envFbx != null)
            {
                string[] oldContainers = { "ArenaArchitecture_LowPoly", "Arena_Environment" };
                for (int i = 0; i < oldContainers.Length; i++)
                {
                    Transform oldT = arenaObj.transform.Find(oldContainers[i]);
                    if (oldT != null) Object.DestroyImmediate(oldT.gameObject);
                }

                GameObject envRoot = (GameObject)PrefabUtility.InstantiatePrefab(envFbx, arenaObj.transform);
                envRoot.name = "Arena_Environment";
                envRoot.transform.localPosition = Vector3.zero;
                envRoot.transform.localRotation = Quaternion.identity;
                envRoot.transform.localScale = Vector3.one;

                // Dodajemy dopasowane BoxCollidery do osłon taktycznych wewnątrz areny (bez blokowania ścian)
                foreach (Transform child in envRoot.transform)
                {
                    if (child.name.StartsWith("Env_CoverWall") || child.name.StartsWith("Env_Barrels") || child.name.StartsWith("Env_Crates"))
                    {
                        if (child.GetComponent<Collider>() == null)
                            child.gameObject.AddComponent<BoxCollider>();
                    }
                }

                Vector3[] lampLightPos =
                {
                    new Vector3(-16.4f, 4.65f, -16.4f),
                    new Vector3( 16.4f, 4.65f, -16.4f),
                    new Vector3(-16.4f, 4.65f,  16.4f),
                    new Vector3( 16.4f, 4.65f,  16.4f)
                };
                for (int i = 0; i < lampLightPos.Length; i++)
                {
                    GameObject lGo = new GameObject("FloodlightPoint_" + (i + 1));
                    lGo.transform.SetParent(envRoot.transform, false);
                    lGo.transform.position = lampLightPos[i];
                    Light pt = lGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.86f, 0.56f);
                    pt.range = 17f;
                    pt.intensity = 6.0f;
                    pt.shadows = LightShadows.None;
                }
            }

            // 4b. Klimatyczne oświetlenie kierunkowe i mgła survivalowa (Fog)
            GameObject dirLightGo = GameObject.Find("Directional Light");
            if (dirLightGo != null)
            {
                Light dl = dirLightGo.GetComponent<Light>();
                if (dl != null)
                {
                    dl.color = new Color(0.86f, 0.90f, 0.98f);
                    dl.intensity = 1.05f;
                }
                dirLightGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.11f, 0.15f, 1f);
            RenderSettings.fogDensity = 0.013f;

            // 4c. GameCanvas: LowHealthVignette + Hitmarker
            GameObject gameCanvas = GameObject.Find("GameCanvas");
            if (gameCanvas != null)
            {
                Transform oldVig = gameCanvas.transform.Find("LowHealthVignette");
                if (oldVig != null) Object.DestroyImmediate(oldVig.gameObject);

                GameObject vigGo = new GameObject("LowHealthVignette", typeof(RectTransform), typeof(RawImage), typeof(LowHealthVignetteUI));
                vigGo.layer = 5;
                vigGo.transform.SetParent(gameCanvas.transform, false);
                vigGo.transform.SetAsFirstSibling();
                RectTransform vrt = vigGo.GetComponent<RectTransform>();
                vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one;
                vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

                Transform oldHm = gameCanvas.transform.Find("Hitmarker");
                if (oldHm != null) Object.DestroyImmediate(oldHm.gameObject);

                GameObject hmGo = new GameObject("Hitmarker", typeof(RectTransform), typeof(CanvasGroup), typeof(HitmarkerUI));
                hmGo.layer = 5;
                hmGo.transform.SetParent(gameCanvas.transform, false);
                RectTransform hrt = hmGo.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.5f, 0.5f); hrt.anchorMax = new Vector2(0.5f, 0.5f);
                hrt.anchoredPosition = Vector2.zero;
                hrt.sizeDelta = new Vector2(36f, 36f);

                Vector2[] tickPos = { new Vector2(-9, 9), new Vector2(9, 9), new Vector2(-9, -9), new Vector2(9, -9) };
                float[] tickRot = { -45f, 45f, 45f, -45f };
                for (int i = 0; i < 4; i++)
                {
                    GameObject t = new GameObject("Tick_" + (i + 1), typeof(RectTransform), typeof(Image));
                    t.layer = 5; t.transform.SetParent(hmGo.transform, false);
                    RectTransform trt = t.GetComponent<RectTransform>();
                    trt.anchorMin = new Vector2(0.5f, 0.5f); trt.anchorMax = new Vector2(0.5f, 0.5f);
                    trt.anchoredPosition = tickPos[i];
                    trt.sizeDelta = new Vector2(12f, 2.5f);
                    trt.localRotation = Quaternion.Euler(0f, 0f, tickRot[i]);
                    Image img = t.GetComponent<Image>();
                    img.color = Color.white;
                    img.raycastTarget = false;
                }

                HitmarkerUI hmComp = hmGo.GetComponent<HitmarkerUI>();
                if (hmComp != null && sfxHitmarker != null)
                {
                    hmComp.hitmarkerClip = sfxHitmarker;
                    EditorUtility.SetDirty(hmComp);
                }
            }

            // 4d. PlayerRig_FirstPerson + GameSystems wiring
            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");
            if (playerRig != null)
            {
                if (playerRig.GetComponent<WeaponSwayAndBob>() == null)
                    playerRig.AddComponent<WeaponSwayAndBob>();

                Transform camT = playerRig.transform.Find("MainCamera");
                WeaponController wc = camT != null ? camT.GetComponent<WeaponController>() : null;
                if (wc != null)
                {
                    wc.maxImpactMarksPool = 25;
                    wc.impactMarkLifetime = 8.0f;
                    if (wc.meleeSwingClip == null && sfxBatSwing != null) wc.meleeSwingClip = sfxBatSwing;
                    EditorUtility.SetDirty(wc);
                }

                PlayerInteractor interactor = playerRig.GetComponent<PlayerInteractor>();
                if (interactor != null && interactor.pickupClip == null && sfxPickup != null)
                {
                    interactor.pickupClip = sfxPickup;
                    EditorUtility.SetDirty(interactor);
                }
            }

            GameObject gameSystems = GameObject.Find("GameSystems");
            if (gameSystems != null)
            {
                UpgradeManager um = gameSystems.GetComponent<UpgradeManager>();
                if (um != null && sfxLevelUp != null)
                {
                    um.levelUpClip = sfxLevelUp;
                    EditorUtility.SetDirty(um);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[ArenaAndGameFeelAutoSetup] Zastosowano Arena_Environment.fbx, mgłę survivalową, HitmarkerUI, LowHealthVignetteUI, WeaponSwayAndBob oraz nowe SFX.");
            return true;
        }

        private static AudioClip LoadSfx(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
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
