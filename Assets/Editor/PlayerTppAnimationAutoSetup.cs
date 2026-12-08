using FPS.Systems;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Konfiguruje artykułowany model gracza Player_Survivor.fbx (7 segmentów: Pelvis, Torso, Head, LeftArm, RightArm, LeftLeg, RightLeg),
    /// tworzy prefab multiplayer-ready Assets/Prefabs/FPS/Player_Survivor_TPP.prefab z PlayerThirdPersonAnimator,
    /// oraz podpina animowany model TPP w SampleScene pod cień lokalnego gracza (ShadowsOnly, bez zasłaniania kamery FPP).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayerTppAnimationAutoSetup
    {
        private const string DonePrefKey = "FPS_PlayerTppAnimationAutoSetup_v3_Done";

        static PlayerTppAnimationAutoSetup()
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

        [MenuItem("Tools/FPS/Apply Articulated Player TPP Model & Animations")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            // 1. Reimport i remap materiałów URP Lit na artykułowanym Player_Survivor.fbx
            Material mSkin = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_PlayerSkin.mat");
            Material mJacket = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_PlayerJacket.mat");
            Material mPants = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_PlayerPants.mat");
            Material mGear = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FPS/Models/Mat_PlayerGear.mat");

            const string playerFbxPath = "Assets/Models/Player_Survivor.fbx";
            if (System.IO.File.Exists(playerFbxPath))
            {
                AssetDatabase.ImportAsset(playerFbxPath, ImportAssetOptions.ForceUpdate);
                ModelImporter importer = AssetImporter.GetAtPath(playerFbxPath) as ModelImporter;
                if (importer != null)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    if (mSkin != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_PlayerSkin"), mSkin);
                    if (mJacket != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_PlayerJacket"), mJacket);
                    if (mPants != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_PlayerPants"), mPants);
                    if (mGear != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_PlayerGear"), mGear);
                    importer.SaveAndReimport();
                }
            }

            GameObject playerFbx = AssetDatabase.LoadAssetAtPath<GameObject>(playerFbxPath);
            GameObject batFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Bat.fbx");
            GameObject pistolFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Pistol.fbx");
            GameObject rifleFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Weapon_Rifle.fbx");

            if (playerFbx == null)
            {
                Debug.LogWarning("[PlayerTppAnimationAutoSetup] Nie znaleziono Assets/Models/Player_Survivor.fbx.");
                return false;
            }

            // 2. Zapisujemy gotowy prefab TPP pod przyszły multiplayer: Assets/Prefabs/FPS/Player_Survivor_TPP.prefab
            //    W Unity spinamy płaskie części z FBX w czystą hierarchię stawów (worldPositionStays = true),
            //    dzięki czemu żadna kość nie ma błędnych offsetów z FBX bake_space_transform!
            const string tppPrefabPath = "Assets/Prefabs/FPS/Player_Survivor_TPP.prefab";
            GameObject tempRoot = Object.Instantiate(playerFbx);
            tempRoot.name = "Player_Survivor_TPP";
            foreach (Collider c in tempRoot.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            AssembleTppBoneHierarchy(tempRoot.transform);

            PlayerThirdPersonAnimator prefabAnim = tempRoot.AddComponent<PlayerThirdPersonAnimator>();
            prefabAnim.isLocalFirstPersonShadowOnly = false;
            WireTppWeaponPrefabs(prefabAnim, batFbx, pistolFbx, rifleFbx);
            PrefabUtility.SaveAsPrefabAsset(tempRoot, tppPrefabPath);
            Object.DestroyImmediate(tempRoot);

            GameObject tppPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(tppPrefabPath);

            // 3. Aktualizacja SampleScene: podmiana PlayerModel_LowPoly na artykułowany prefab z PlayerThirdPersonAnimator
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            PlayerStats playerStats = Object.FindAnyObjectByType<PlayerStats>();
            if (playerStats != null && tppPrefabAsset != null)
            {
                Transform playerRoot = playerStats.transform;

                // Upewniamy się, że stara kapsuła jest wyłączona i nie rzuca cienia
                Transform oldCap = playerRoot.Find("Capsule");
                if (oldCap != null)
                {
                    foreach (MeshRenderer mr in oldCap.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.enabled = false;
                        EditorUtility.SetDirty(mr);
                    }
                }

                Transform existingModel = playerRoot.Find("PlayerModel_LowPoly");
                if (existingModel != null)
                    Object.DestroyImmediate(existingModel.gameObject);

                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(tppPrefabAsset, playerRoot);
                modelInst.name = "PlayerModel_LowPoly";
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.identity;
                modelInst.transform.localScale = Vector3.one;

                // Lokalny gracz FPP: model TPP rzuca pełny animowany cień na podłodze, ale nie zasłania kamery FPP
                foreach (Renderer r in modelInst.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = true;
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }

                PlayerThirdPersonAnimator tppAnim = modelInst.GetComponent<PlayerThirdPersonAnimator>();
                if (tppAnim == null)
                    tppAnim = modelInst.AddComponent<PlayerThirdPersonAnimator>();

                tppAnim.isLocalFirstPersonShadowOnly = true;

                SerializedObject so = new SerializedObject(tppAnim);
                SetObjRef(so, "characterController", playerRoot.GetComponent<CharacterController>());
                SetObjRef(so, "starterInputs", playerRoot.GetComponent<StarterAssetsInputs>());
                SetObjRef(so, "weaponController", Object.FindAnyObjectByType<WeaponController>());
                SetObjRef(so, "hotbarController", Object.FindAnyObjectByType<WeaponHotbarController>());
                SetObjRef(so, "tppBatPrefab", batFbx);
                SetObjRef(so, "tppPistolPrefab", pistolFbx);
                SetObjRef(so, "tppRiflePrefab", rifleFbx);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tppAnim);

                // Podpinamy przełącznik kamery FPP <-> TPS (klawisz V lub F5)
                CameraViewModeController viewSwitch = playerRoot.GetComponent<CameraViewModeController>();
                if (viewSwitch == null)
                    viewSwitch = playerRoot.gameObject.AddComponent<CameraViewModeController>();

                SerializedObject vso = new SerializedObject(viewSwitch);
                SetObjRef(vso, "thirdPersonFollow", Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineThirdPersonFollow>());
                SetObjRef(vso, "cameraPivotTarget", playerRoot.Find("PlayerCameraRoot"));
                SetObjRef(vso, "tppAnimator", tppAnim);
                SetObjRef(vso, "hotbarController", Object.FindAnyObjectByType<WeaponHotbarController>());
                SetObjRef(vso, "playerStats", playerStats);
                vso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(viewSwitch);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[PlayerTppAnimationAutoSetup] Podpięto artykułowany model TPP gracza (Player_Survivor_TPP) z animacjami Idle/Walk/Sprint/Jump/Reload/Attack i cieniem na SampleScene.");
            return true;
        }

        private static void AssembleTppBoneHierarchy(Transform root)
        {
            Transform pelvis = FindDeepChild(root, "Pelvis");
            Transform torso = FindDeepChild(root, "Torso");
            Transform head = FindDeepChild(root, "Head");
            Transform leftArm = FindDeepChild(root, "LeftArm");
            Transform rightArm = FindDeepChild(root, "RightArm");
            Transform leftLeg = FindDeepChild(root, "LeftLeg");
            Transform rightLeg = FindDeepChild(root, "RightLeg");
            Transform handSocket = FindDeepChild(root, "RightHandWeaponSocket");

            if (pelvis != null)
            {
                if (torso != null) torso.SetParent(pelvis, true);
                if (leftLeg != null) leftLeg.SetParent(pelvis, true);
                if (rightLeg != null) rightLeg.SetParent(pelvis, true);
            }

            if (torso != null)
            {
                if (head != null) head.SetParent(torso, true);
                if (leftArm != null) leftArm.SetParent(torso, true);
                if (rightArm != null) rightArm.SetParent(torso, true);
            }

            if (rightArm != null && handSocket != null)
            {
                handSocket.SetParent(rightArm, true);
            }
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName)
                    return t;
            }
            return null;
        }

        private static void WireTppWeaponPrefabs(PlayerThirdPersonAnimator anim, GameObject bat, GameObject pistol, GameObject rifle)
        {
            SerializedObject so = new SerializedObject(anim);
            SetObjRef(so, "tppBatPrefab", bat);
            SetObjRef(so, "tppPistolPrefab", pistol);
            SetObjRef(so, "tppRiflePrefab", rifle);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjRef(SerializedObject so, string propName, Object val)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && val != null)
                prop.objectReferenceValue = val;
        }
    }
}
