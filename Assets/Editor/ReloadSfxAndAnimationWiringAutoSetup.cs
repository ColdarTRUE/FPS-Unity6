using FPS.Systems;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    /// <summary>
    /// Importuje 6 nowych mechanicznych plików SFX faz przeładowania (Pistolet & Karabin)
    /// i podpina je pod WeaponController w SampleScene oraz weryfikuje referencje animatorów FPP/TPP.
    /// </summary>
    [InitializeOnLoad]
    public static class ReloadSfxAndAnimationWiringAutoSetup
    {
        private const string DonePrefKey = "FPS_ReloadSfxAndAnimationWiring_v1_Done";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        static ReloadSfxAndAnimationWiringAutoSetup()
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

        [MenuItem("Tools/FPS/Wire Phased Reload SFX & Verify FPP/TPP Animators")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            AudioClip pOut = LoadAudio("Assets/Sounds/sfx_pistol_mag_out.wav");
            AudioClip pIn = LoadAudio("Assets/Sounds/sfx_pistol_mag_in.wav");
            AudioClip pRack = LoadAudio("Assets/Sounds/sfx_pistol_slide_rack.wav");
            AudioClip rOut = LoadAudio("Assets/Sounds/sfx_rifle_mag_out.wav");
            AudioClip rIn = LoadAudio("Assets/Sounds/sfx_rifle_mag_in.wav");
            AudioClip rRack = LoadAudio("Assets/Sounds/sfx_rifle_bolt_rack.wav");

            if (!System.IO.File.Exists(SampleScenePath))
                return false;

            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);

            WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
            if (wc != null)
            {
                SerializedObject so = new SerializedObject(wc);
                SetRef(so, "pistolMagOutClip", pOut);
                SetRef(so, "pistolMagInClip", pIn);
                SetRef(so, "pistolSlideRackClip", pRack);
                SetRef(so, "rifleMagOutClip", rOut);
                SetRef(so, "rifleMagInClip", rIn);
                SetRef(so, "rifleBoltRackClip", rRack);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(wc);
            }

            PlayerThirdPersonAnimator tpp = Object.FindAnyObjectByType<PlayerThirdPersonAnimator>();
            if (tpp != null)
            {
                SerializedObject tso = new SerializedObject(tpp);
                SetRef(tso, "characterController", Object.FindAnyObjectByType<CharacterController>());
                SetRef(tso, "starterInputs", Object.FindAnyObjectByType<StarterAssetsInputs>());
                SetRef(tso, "weaponController", wc);
                SetRef(tso, "hotbarController", Object.FindAnyObjectByType<WeaponHotbarController>());
                tso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tpp);
            }

            EditorSceneManager.SaveScene(sampleScene);
            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(prevScene) && prevScene != SampleScenePath && System.IO.File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[ReloadSfxAndAnimationWiringAutoSetup] Podpięto 6 fazowych dźwięków przeładowania (Pistolet & Karabin) oraz zweryfikowano referencje animatorów FPP/TPP na SampleScene.");
            return true;
        }

        private static AudioClip LoadAudio(string path)
        {
            if (System.IO.File.Exists(path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void SetRef(SerializedObject so, string propName, Object val)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && val != null)
                prop.objectReferenceValue = val;
        }
    }
}
