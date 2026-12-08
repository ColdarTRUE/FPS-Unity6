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
    /// Automatycznie konfiguruje:
    /// 1) Nowy model low-poly Zombie_Exploder.fbx (materiały URP z emisją, Read/Write, collider, ZombieProceduralAnimator, SFX lontu i eksplozji),
    /// 2) Zaktualizowany wyższy model Zombie_Tank.fbx (~2.57 m, Read/Write, dopasowany CapsuleCollider),
    /// 3) Nowy naturalny dźwięk drewnianej pułapki podłogowej (sfx_wooden_trap.wav) na Trap_WoodenFloor.prefab,
    /// 4) Dopracowanie wizualne HUD-u (GameCanvas) oraz podpięcie ukrywania głównego HUD-u podczas ekranu ulepszeń / rerollu.
    /// </summary>
    [InitializeOnLoad]
    public static class ExploderReloadHudAutoSetup
    {
        private const string DonePrefKey = "FPS_ExploderReloadHudAutoSetup_v1_Done";

        static ExploderReloadHudAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Exploder, Taller Tank, Trap SFX & HUD Hide Setup")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            EnsureFolder("Assets/Materials/FPS/Models");

            // 1. Reimport nowych plików SFX .wav
            string[] newSfxPaths =
            {
                "Assets/Sounds/sfx_wooden_trap.wav",
                "Assets/Sounds/sfx_exploder_fuse.wav",
                "Assets/Sounds/sfx_explosion.wav"
            };
            for (int i = 0; i < newSfxPaths.Length; i++)
            {
                if (System.IO.File.Exists(newSfxPaths[i]))
                    AssetDatabase.ImportAsset(newSfxPaths[i], ImportAssetOptions.ForceUpdate);
            }

            AudioClip woodenTrapClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sfx_wooden_trap.wav");
            AudioClip exploderFuseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sfx_exploder_fuse.wav");
            AudioClip explosionClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/sfx_explosion.wav");

            // 2. Materiały URP Lit dla Zombie_Exploder (w tym świecące narośla i oczy z HDR Emission)
            Material mExploderSkin = GetOrCreateUrpMaterial(
                "Assets/Materials/FPS/Models/Mat_ExploderSkin.mat",
                new Color(0.30f, 0.35f, 0.25f),
                0.15f
            );
            Material mExploderCloth = GetOrCreateUrpMaterial(
                "Assets/Materials/FPS/Models/Mat_ExploderCloth.mat",
                new Color(0.15f, 0.12f, 0.12f),
                0.10f
            );
            Material mExploderGlow = GetOrCreateUrpMaterial(
                "Assets/Materials/FPS/Models/Mat_ExploderGlow.mat",
                new Color(1.0f, 0.34f, 0.08f),
                0.78f,
                new Color(1.0f, 0.32f, 0.05f) * 2.6f
            );
            Material mExploderEyes = GetOrCreateUrpMaterial(
                "Assets/Materials/FPS/Models/Mat_ExploderEyes.mat",
                new Color(1.0f, 0.85f, 0.18f),
                0.85f,
                new Color(1.0f, 0.80f, 0.12f) * 2.2f
            );

            // 3. Import & remap Zombie_Exploder.fbx oraz upewnienie się co do isReadable na Zombie_Tank.fbx
            RemapAndEnableReadable("Assets/Models/Zombie_Exploder.fbx", new (string, Material)[]
            {
                ("Mat_ExploderSkin", mExploderSkin),
                ("Mat_ExploderCloth", mExploderCloth),
                ("Mat_ExploderGlow", mExploderGlow),
                ("Mat_ExploderEyes", mExploderEyes)
            });

            EnableReadableOnFbx("Assets/Models/Zombie_Tank.fbx");

            // 4. Aktualizacja prefaba Zombie_Tank (dopasowanie CapsuleCollidera do nowej wysokości ~2.57 m)
            UpdateTankPrefab("Assets/Prefabs/Zombies/Zombie_Tank.prefab", 2.57f, 0.58f);

            // 5. Aktualizacja prefaba Zombie_Exploder (podmiana modelu, collider, animator, dźwięki lontu i eksplozji)
            UpdateExploderPrefab(
                "Assets/Prefabs/Zombies/Zombie_Exploder.prefab",
                "Assets/Models/Zombie_Exploder.fbx",
                1.84f,
                0.44f,
                exploderFuseClip,
                explosionClip
            );

            // 6. Podpięcie nowego naturalnego dźwięku pułapki podłogowej
            UpdateWoodenFloorTrapSfx("Assets/Prefabs/FPS/Trap_WoodenFloor.prefab", woodenTrapClip);

            // 7. Dopracowanie HUD-u i podpięcie ukrywania HUD-u podczas ekranu ulepszeń / rerollu na SampleScene
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            PolishHudAndWireUpgradeHiding();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[ExploderReloadHudAutoSetup] Zaktualizowano Zombie_Exploder, wyższego Zombie_Tank (~2.57 m), dźwięk Trap_WoodenFloor oraz dopracowano i podpięto ukrywanie HUD-u na ekranie ulepszeń.");
            return true;
        }

        private static void RemapAndEnableReadable(string fbxPath, (string matName, Material mat)[] remaps)
        {
            if (!System.IO.File.Exists(fbxPath))
                return;

            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
                return;

            importer.isReadable = true;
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

        private static void EnableReadableOnFbx(string fbxPath)
        {
            if (!System.IO.File.Exists(fbxPath))
                return;

            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
                return;

            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }

        private static void UpdateTankPrefab(string prefabPath, float height, float radius)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
                return;

            CapsuleCollider cap = contents.GetComponent<CapsuleCollider>();
            if (cap == null)
                cap = contents.AddComponent<CapsuleCollider>();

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

        private static void UpdateExploderPrefab(
            string prefabPath,
            string fbxPath,
            float height,
            float radius,
            AudioClip fuseClip,
            AudioClip boomClip)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
                return;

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
            if (cap == null)
                cap = contents.AddComponent<CapsuleCollider>();

            cap.center = new Vector3(0f, height * 0.5f, 0f);
            cap.radius = radius;
            cap.height = height;
            cap.direction = 1;
            cap.isTrigger = false;

            if (contents.GetComponent<ZombieProceduralAnimator>() == null)
                contents.AddComponent<ZombieProceduralAnimator>();

            ZombieEnemy enemy = contents.GetComponent<ZombieEnemy>();
            if (enemy != null)
            {
                enemy.isExploder = true;
                if (fuseClip != null) enemy.exploderFuseClip = fuseClip;
                if (boomClip != null) enemy.explosionClip = boomClip;
                EditorUtility.SetDirty(enemy);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void UpdateWoodenFloorTrapSfx(string prefabPath, AudioClip trapClip)
        {
            if (trapClip == null)
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null)
                return;

            WoodenFloorTrap trap = contents.GetComponent<WoodenFloorTrap>();
            if (trap != null)
            {
                trap.trapHitClip = trapClip;
                EditorUtility.SetDirty(trap);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void PolishHudAndWireUpgradeHiding()
        {
            GameObject gameCanvas = GameObject.Find("GameCanvas");
            if (gameCanvas == null)
                return;

            Transform leftHud = gameCanvas.transform.Find("PlayerHUD_TopLeft");
            Transform waveHud = gameCanvas.transform.Find("WaveHUD_TopRight");
            Transform hotbarT = gameCanvas.transform.Find("WeaponHotbar_Bottom");
            Transform ammoT = gameCanvas.transform.Find("AmmoHUD_BottomRight");
            Transform godT = gameCanvas.transform.Find("GodmodeIndicator");
            Transform crosshairT = gameCanvas.transform.Find("Crosshair");
            Transform upgradePanelT = gameCanvas.transform.Find("UpgradePanel");

            // Subtelne obramowania i kontrast na kartach HUD
            StyleHudCard(leftHud, new Color(0.05f, 0.07f, 0.11f, 0.80f), new Color(0.32f, 0.68f, 0.96f, 0.42f));
            StyleHudCard(waveHud, new Color(0.05f, 0.07f, 0.11f, 0.80f), new Color(1.0f, 0.80f, 0.30f, 0.42f));
            StyleHudCard(hotbarT, new Color(0.05f, 0.07f, 0.11f, 0.78f), new Color(0.75f, 0.82f, 0.92f, 0.28f));
            StyleHudCard(ammoT, new Color(0.05f, 0.07f, 0.11f, 0.84f), new Color(1.0f, 0.72f, 0.26f, 0.38f));

            // Upewniamy się, że UpgradePanel jest nad głównym HUD-em
            if (upgradePanelT != null)
                upgradePanelT.SetAsLastSibling();

            // Podpinamy listę elementów głównego HUD do ukrywania na ekranie ulepszeń / rerollu
            HudAndMenuUI hudUI = Object.FindAnyObjectByType<HudAndMenuUI>();
            if (hudUI != null)
            {
                List<GameObject> toHide = new List<GameObject>();
                if (leftHud != null) toHide.Add(leftHud.gameObject);
                if (waveHud != null) toHide.Add(waveHud.gameObject);
                if (hotbarT != null) toHide.Add(hotbarT.gameObject);
                if (ammoT != null) toHide.Add(ammoT.gameObject);
                if (godT != null) toHide.Add(godT.gameObject);
                if (crosshairT != null) toHide.Add(crosshairT.gameObject);

                SerializedObject so = new SerializedObject(hudUI);
                SerializedProperty prop = so.FindProperty("mainHudElementsToHideOnUpgrade");
                if (prop != null)
                {
                    prop.arraySize = toHide.Count;
                    for (int i = 0; i < toHide.Count; i++)
                    {
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = toHide[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(hudUI);
                }
            }
        }

        private static void StyleHudCard(Transform cardT, Color bgColor, Color borderColor)
        {
            if (cardT == null)
                return;

            Image img = cardT.GetComponent<Image>();
            if (img == null)
                img = cardT.gameObject.AddComponent<Image>();

            img.color = bgColor;
            img.raycastTarget = false;

            Outline outline = cardT.GetComponent<Outline>();
            if (outline == null)
                outline = cardT.gameObject.AddComponent<Outline>();

            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.useGraphicAlpha = false;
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
