using FPS.Systems;
using FPS.Systems.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Automatycznie konfiguruje:
    /// 1) Materiały URP (w tym Emission dla lamp) oraz import Arena_Details.fbx i Arena_Props.fbx,
    /// 2) Rozbudowaną architekturę i osłony taktyczne pod obiektem Arena na SampleScene (z colliderami i szerokimi przejściami),
    /// 3) Podpięcie 6 wygenerowanych plików .wav z Assets/Sounds/ (bez nadpisywania działających dźwięków pistoletu i drewnianej pułapki).
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaArchitectureAndSfxAutoSetup
    {
        private const string DonePrefKey = "FPS_ArenaArchitectureAndSfxAutoSetup_v1_Done";

        static ArenaArchitectureAndSfxAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Expanded Arena & Generated SFX Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Arena");

            // 1. Materiały URP dla rozbudowanej areny
            Material mConc = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaArchConcrete.mat", new Color(0.34f, 0.35f, 0.38f), 0.10f);
            Material mDarkMetal = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaDarkMetal.mat", new Color(0.16f, 0.18f, 0.21f), 0.55f, null, 0.78f);
            Material mWarn = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaWarnYellow.mat", new Color(0.88f, 0.64f, 0.12f), 0.35f);
            Material mLamp = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaLampGlow.mat", new Color(1.0f, 0.88f, 0.58f), 0.90f, new Color(1.0f, 0.84f, 0.48f) * 2.5f);
            Material mWood = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaWood.mat", new Color(0.48f, 0.30f, 0.15f), 0.15f);
            Material mBarrelRust = GetOrCreateUrpMaterial("Assets/Materials/FPS/Arena/Mat_ArenaBarrelRust.mat", new Color(0.56f, 0.22f, 0.14f), 0.32f, null, 0.35f);

            // 2. Remapowanie materiałów URP na Arena_Details.fbx i Arena_Props.fbx
            RemapFbx("Assets/Models/Arena_Details.fbx", new (string, Material)[]
            {
                ("Mat_ArenaArchConcrete", mConc),
                ("Mat_ArenaDarkMetal", mDarkMetal),
                ("Mat_ArenaWarnYellow", mWarn),
                ("Mat_ArenaLampGlow", mLamp)
            });

            RemapFbx("Assets/Models/Arena_Props.fbx", new (string, Material)[]
            {
                ("Mat_ArenaArchConcrete", mConc),
                ("Mat_ArenaDarkMetal", mDarkMetal),
                ("Mat_ArenaWood", mWood),
                ("Mat_ArenaBarrelRust", mBarrelRust),
                ("Mat_ArenaWarnYellow", mWarn)
            });

            // 3. Import i wczytanie 6 wygenerowanych plików WAV
            AudioClip sfxBatSwing = LoadSfx("Assets/Sounds/sfx_bat_swing.wav");
            AudioClip sfxBatHit = LoadSfx("Assets/Sounds/sfx_bat_hit.wav");
            AudioClip sfxRifleShot = LoadSfx("Assets/Sounds/sfx_rifle_shot.wav");
            AudioClip sfxPickup = LoadSfx("Assets/Sounds/sfx_pickup.wav");
            AudioClip sfxTrapTrigger = LoadSfx("Assets/Sounds/sfx_trap_trigger.wav");
            AudioClip sfxSkillUpgrade = LoadSfx("Assets/Sounds/sfx_skill_upgrade.wav");

            // 4. Podpięcie sfx_trap_trigger.wav na Trap_ElectricWall.prefab (nie nadpisujemy wooden_trap.mp3 na Trap_WoodenFloor!)
            string elecTrapPath = "Assets/Prefabs/FPS/Trap_ElectricWall.prefab";
            GameObject elecContents = PrefabUtility.LoadPrefabContents(elecTrapPath);
            if (elecContents != null)
            {
                ElectricWallTrap ewt = elecContents.GetComponent<ElectricWallTrap>();
                if (ewt != null && sfxTrapTrigger != null)
                {
                    ewt.electricZapClip = sfxTrapTrigger;
                    EditorUtility.SetDirty(ewt);
                }
                PrefabUtility.SaveAsPrefabAsset(elecContents, elecTrapPath);
                PrefabUtility.UnloadPrefabContents(elecContents);
            }

            string prevScene = SceneManager.GetActiveScene().path;

            // 5. Aktualizacja SampleScene: architektura areny, osłony taktyczne, lampy + SFX
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject arenaObj = GameObject.Find("Arena");
            GameObject detailsFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Arena_Details.fbx");
            GameObject propsFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Arena_Props.fbx");

            if (arenaObj != null)
            {
                Transform oldArch = arenaObj.transform.Find("ArenaArchitecture_LowPoly");
                if (oldArch != null) Object.DestroyImmediate(oldArch.gameObject);

                GameObject archRoot = new GameObject("ArenaArchitecture_LowPoly");
                archRoot.transform.SetParent(arenaObj.transform, false);

                if (detailsFbx != null)
                {
                    GameObject detailsInst = (GameObject)PrefabUtility.InstantiatePrefab(detailsFbx, archRoot.transform);
                    detailsInst.name = "Arena_PerimeterAndLamps";
                    detailsInst.transform.localPosition = Vector3.zero;
                    detailsInst.transform.localRotation = Quaternion.identity;
                    detailsInst.transform.localScale = Vector3.one;
                }

                // 4 subtelne ciepłe światła punktowe pod narożnymi latarniami
                Vector3[] lampLightPos =
                {
                    new Vector3(-16.5f, 4.6f, -16.5f),
                    new Vector3( 16.5f, 4.6f, -16.5f),
                    new Vector3(-16.5f, 4.6f,  16.5f),
                    new Vector3( 16.5f, 4.6f,  16.5f)
                };
                for (int i = 0; i < lampLightPos.Length; i++)
                {
                    GameObject lGo = new GameObject("CornerLampLight_" + (i + 1));
                    lGo.transform.SetParent(archRoot.transform, false);
                    lGo.transform.position = lampLightPos[i];
                    Light pt = lGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1f, 0.86f, 0.58f);
                    pt.range = 16f;
                    pt.intensity = 5.5f;
                    pt.shadows = LightShadows.None;
                }

                // Osłony taktyczne i rekwizyty wewnątrz areny (z szerokimi przejściami i czystymi ścianami na pułapki)
                if (propsFbx != null)
                {
                    Transform coverWallSrc = propsFbx.transform.Find("Prop_CoverWall");
                    Transform barrelsSrc = propsFbx.transform.Find("Prop_BarrelCluster");
                    Transform cratesSrc = propsFbx.transform.Find("Prop_CrateStack");

                    // 4 niskie murki osłonowe w pierścieniu środkowym (wystarczająco daleko od środka i ścian)
                    SpawnPropCopy(coverWallSrc, archRoot.transform, "TacticalCover_N", new Vector3(0f, 0f, 9.5f), 0f, new Vector3(0f, 0.56f, 0f), new Vector3(2.8f, 1.12f, 0.68f));
                    SpawnPropCopy(coverWallSrc, archRoot.transform, "TacticalCover_S", new Vector3(0f, 0f, -9.5f), 0f, new Vector3(0f, 0.56f, 0f), new Vector3(2.8f, 1.12f, 0.68f));
                    SpawnPropCopy(coverWallSrc, archRoot.transform, "TacticalCover_E", new Vector3(9.5f, 0f, 0f), 90f, new Vector3(0f, 0.56f, 0f), new Vector3(2.8f, 1.12f, 0.68f));
                    SpawnPropCopy(coverWallSrc, archRoot.transform, "TacticalCover_W", new Vector3(-9.5f, 0f, 0f), 90f, new Vector3(0f, 0.56f, 0f), new Vector3(2.8f, 1.12f, 0.68f));

                    // 2 grupy beczek + 2 stosy skrzyń w sektorach ukośnych
                    SpawnPropCopy(barrelsSrc, archRoot.transform, "BarrelCluster_NE", new Vector3(11.2f, 0f, 10.2f), 25f, new Vector3(0f, 0.48f, 0f), new Vector3(1.25f, 0.96f, 0.85f));
                    SpawnPropCopy(barrelsSrc, archRoot.transform, "BarrelCluster_SW", new Vector3(-11.2f, 0f, -10.2f), 205f, new Vector3(0f, 0.48f, 0f), new Vector3(1.25f, 0.96f, 0.85f));
                    SpawnPropCopy(cratesSrc, archRoot.transform, "CrateStack_NW", new Vector3(-11.0f, 0f, 10.5f), -30f, new Vector3(0.08f, 0.72f, 0f), new Vector3(1.45f, 1.44f, 1.05f));
                    SpawnPropCopy(cratesSrc, archRoot.transform, "CrateStack_SE", new Vector3(11.0f, 0f, -10.5f), 150f, new Vector3(0.08f, 0.72f, 0f), new Vector3(1.45f, 1.44f, 1.05f));
                }
            }

            // Podpięcie SFX w SampleScene (WeaponController + PlayerInteractor)
            GameObject playerRig = GameObject.Find("PlayerRig_FirstPerson");
            if (playerRig != null)
            {
                Transform camT = playerRig.transform.Find("MainCamera");
                WeaponController wc = camT != null ? camT.GetComponent<WeaponController>() : null;
                if (wc != null)
                {
                    if (sfxBatSwing != null) wc.meleeSwingClip = sfxBatSwing;
                    if (sfxBatHit != null) wc.meleeHitClip = sfxBatHit;
                    if (wc.rifleShootClip == null && sfxRifleShot != null) wc.rifleShootClip = sfxRifleShot;
                    wc.maxImpactMarksPool = 20;
                    wc.impactMarkLifetime = 6.0f;
                    EditorUtility.SetDirty(wc);
                }

                PlayerInteractor interactor = playerRig.GetComponent<PlayerInteractor>();
                if (interactor != null && sfxPickup != null)
                {
                    interactor.pickupClip = sfxPickup;
                    EditorUtility.SetDirty(interactor);
                }
            }

            EditorSceneManager.SaveScene(sampleScene);

            // 6. Podpięcie sfx_skill_upgrade.wav w MainMenu.unity
            Scene menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            MainMenuUI menuUI = Object.FindAnyObjectByType<MainMenuUI>();
            if (menuUI != null && sfxSkillUpgrade != null)
            {
                menuUI.skillUpgradeClip = sfxSkillUpgrade;
                EditorUtility.SetDirty(menuUI);
            }
            EditorSceneManager.SaveScene(menuScene);

            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(prevScene) && SceneManager.GetActiveScene().path != prevScene)
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[ArenaArchitectureAndSfxAutoSetup] Rozbudowano arenę (Arena_Details + Arena_Props + lampy), skonfigurowano limit/czas życia BulletImpactMark oraz podpięto 6 nowych SFX.");
            return true;
        }

        private static void SpawnPropCopy(Transform meshSource, Transform parent, string name, Vector3 worldPos, float yaw, Vector3 colCenter, Vector3 colSize)
        {
            if (meshSource == null) return;

            MeshFilter srcMf = meshSource.GetComponent<MeshFilter>();
            MeshRenderer srcMr = meshSource.GetComponent<MeshRenderer>();
            if (srcMf == null || srcMr == null) return;

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = srcMf.sharedMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = srcMr.sharedMaterials;

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = colCenter;
            bc.size = colSize;
        }

        private static AudioClip LoadSfx(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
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
