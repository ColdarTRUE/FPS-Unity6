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
    /// Automatycznie wykonuje:
    /// 1) Włączenie Read/Write (isReadable = true) na modelach zombie FBX (usuwa błąd vertices z Console),
    /// 2) Reimport nowych surowych dźwięków survivalowych .wav w Assets/Sounds/,
    /// 3) Uporządkowanie i wyrównanie HUD-u na GameCanvas w SampleScene (HP/Stamina/XP, WaveHUD, Hotbar, AmmoHUD, LowHealthVignette).
    /// </summary>
    [InitializeOnLoad]
    public static class ReadableMeshAndHudPolishAutoSetup
    {
        private const string DonePrefKey = "FPS_ReadableMeshAndHudPolishAutoSetup_v1_Done";

        static ReadableMeshAndHudPolishAutoSetup()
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

        [MenuItem("Tools/FPS/Fix FBX Read/Write, Reimport SFX & Polish HUD")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            // 1. Włączamy Read/Write na wszystkich modelach zombie FBX, aby wgniecenia mesha działały bez błędu isReadable
            string[] readableFbxPaths =
            {
                "Assets/Models/Zombie_LowPoly.fbx",
                "Assets/Models/Zombie_Runner.fbx",
                "Assets/Models/Zombie_Tank.fbx"
            };
            for (int i = 0; i < readableFbxPaths.Length; i++)
            {
                ModelImporter mi = AssetImporter.GetAtPath(readableFbxPaths[i]) as ModelImporter;
                if (mi != null && !mi.isReadable)
                {
                    mi.isReadable = true;
                    mi.SaveAndReimport();
                }
            }

            // 2. Odświeżamy przebudowane surowe pliki SFX .wav
            string[] sfxPaths =
            {
                "Assets/Sounds/sfx_pickup.wav",
                "Assets/Sounds/sfx_bat_swing.wav",
                "Assets/Sounds/sfx_bat_hit.wav",
                "Assets/Sounds/sfx_hitmarker.wav",
                "Assets/Sounds/sfx_rifle_shot.wav",
                "Assets/Sounds/sfx_trap_zap.wav",
                "Assets/Sounds/sfx_trap_trigger.wav",
                "Assets/Sounds/sfx_level_up.wav",
                "Assets/Sounds/sfx_skill_upgrade.wav"
            };
            for (int i = 0; i < sfxPaths.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<Object>(sfxPaths[i]) != null)
                    AssetDatabase.ImportAsset(sfxPaths[i], ImportAssetOptions.ForceUpdate);
            }

            // 3. Porządkowanie i wyrównanie HUD-u na GameCanvas w SampleScene
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            GameObject gameCanvas = GameObject.Find("GameCanvas");
            if (gameCanvas != null)
            {
                // Upewniamy się, że LowHealthVignette jest na spodzie (nie zasłania czytelności HUD-u)
                Transform vigT = gameCanvas.transform.Find("LowHealthVignette");
                if (vigT != null)
                    vigT.SetAsFirstSibling();

                // Wyrównanie lewego górnego HUD-u (HP / Kondycja / XP) z ciemnym tłem dla kontrastu
                Transform leftHud = gameCanvas.transform.Find("PlayerHUD_TopLeft");
                if (leftHud != null)
                {
                    Image bg = leftHud.GetComponent<Image>();
                    if (bg == null) bg = leftHud.gameObject.AddComponent<Image>();
                    bg.color = new Color(0.06f, 0.08f, 0.11f, 0.72f);
                    bg.raycastTarget = false;

                    RectTransform lrt = leftHud.GetComponent<RectTransform>();
                    lrt.anchorMin = new Vector2(0f, 1f);
                    lrt.anchorMax = new Vector2(0f, 1f);
                    lrt.pivot = new Vector2(0f, 1f);
                    lrt.anchoredPosition = new Vector2(20f, -20f);
                    lrt.sizeDelta = new Vector2(340f, 118f);

                    AlignBar(leftHud.Find("HP_Bar"), new Vector2(14f, -12f), new Vector2(312f, 30f), 15);
                    AlignBar(leftHud.Find("Stamina_Bar"), new Vector2(14f, -48f), new Vector2(312f, 24f), 13);
                    AlignBar(leftHud.Find("XP_Bar"), new Vector2(14f, -78f), new Vector2(312f, 26f), 13);
                }

                Transform godT = gameCanvas.transform.Find("GodmodeIndicator");
                if (godT != null)
                {
                    RectTransform grt = godT.GetComponent<RectTransform>();
                    grt.anchorMin = new Vector2(0f, 1f);
                    grt.anchorMax = new Vector2(0f, 1f);
                    grt.pivot = new Vector2(0f, 1f);
                    grt.anchoredPosition = new Vector2(24f, -148f);
                }

                // Wyrównanie prawego górnego HUD-u (Runda / Pozostało zombie) z ciemną kartą
                Transform waveHud = gameCanvas.transform.Find("WaveHUD_TopRight");
                if (waveHud != null)
                {
                    Image wbg = waveHud.GetComponent<Image>();
                    if (wbg == null) wbg = waveHud.gameObject.AddComponent<Image>();
                    wbg.color = new Color(0.06f, 0.08f, 0.11f, 0.72f);
                    wbg.raycastTarget = false;

                    RectTransform wrt = waveHud.GetComponent<RectTransform>();
                    wrt.anchorMin = new Vector2(1f, 1f);
                    wrt.anchorMax = new Vector2(1f, 1f);
                    wrt.pivot = new Vector2(1f, 1f);
                    wrt.anchoredPosition = new Vector2(-20f, -20f);
                    wrt.sizeDelta = new Vector2(276f, 84f);

                    TMP_Text[] texts = waveHud.GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        texts[i].fontStyle = FontStyles.Bold;
                        texts[i].color = i == 0 ? new Color(1f, 0.86f, 0.35f) : Color.white;
                    }
                }

                // Jednolita linia bazowa dolnego HUD-u: WeaponHotbar_Bottom + AmmoHUD_BottomRight
                Transform hotbarT = gameCanvas.transform.Find("WeaponHotbar_Bottom");
                if (hotbarT != null)
                {
                    RectTransform hrt = hotbarT.GetComponent<RectTransform>();
                    hrt.anchoredPosition = new Vector2(0f, 22f);
                    hrt.sizeDelta = new Vector2(580f, 82f);
                }

                Transform ammoT = gameCanvas.transform.Find("AmmoHUD_BottomRight");
                if (ammoT != null)
                {
                    RectTransform art = ammoT.GetComponent<RectTransform>();
                    art.anchoredPosition = new Vector2(-20f, 22f);
                    art.sizeDelta = new Vector2(290f, 82f);
                    Image abg = ammoT.GetComponent<Image>();
                    if (abg != null) abg.color = new Color(0.06f, 0.08f, 0.11f, 0.80f);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[ReadableMeshAndHudPolishAutoSetup] Włączono Read/Write na modelach zombie FBX, odświeżono surowe dźwięki SFX i wyrównano HUD na GameCanvas.");
            return true;
        }

        private static void AlignBar(Transform barT, Vector2 topLeftPos, Vector2 size, float fontSize)
        {
            if (barT == null) return;
            RectTransform rt = barT.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = topLeftPos;
                rt.sizeDelta = size;
            }

            foreach (TMP_Text t in barT.GetComponentsInChildren<TMP_Text>(true))
            {
                t.fontSize = fontSize;
                t.fontStyle = FontStyles.Bold;
            }
        }
    }
}
