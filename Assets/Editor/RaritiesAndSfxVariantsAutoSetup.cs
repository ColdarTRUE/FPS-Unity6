using System.Collections.Generic;
using FPS.Systems;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.EditorTools
{
    /// <summary>
    /// Podpina wszystkie nowe naturalne warianty SFX (głosy i ataki zombie, wybuchy Explodera,
    /// warianty zamachu/uderzeń pałką, strzałów, pułapek i podnoszenia) do prefabów i SampleScene,
    /// oraz dopracowuje parametry tekstów na kartach ulepszeń (UpgradePanel) pod 5 kolorów rzadkości.
    /// </summary>
    [InitializeOnLoad]
    public static class RaritiesAndSfxVariantsAutoSetup
    {
        private const string DonePrefKey = "FPS_RaritiesAndSfxVariantsAutoSetup_v1_Done";

        static RaritiesAndSfxVariantsAutoSetup()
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

        [MenuItem("Tools/FPS/Wire Natural SFX Variants & Polish Rarity Cards")]
        public static void ApplySetupMenu()
        {
            if (ApplySetupInternal())
                EditorPrefs.SetBool(DonePrefKey, true);
        }

        private static bool ApplySetupInternal()
        {
            // 1. Wczytujemy i odświeżamy warianty SFX
            AudioClip[] zombieVoices = LoadClipSeries("Assets/Sounds/sfx_zombie_voice_", 4);
            AudioClip[] zombieAttacks = LoadClipSeries("Assets/Sounds/sfx_zombie_attack_", 4);
            AudioClip[] explosions = LoadClipSeries("Assets/Sounds/sfx_explosion_", 3);
            AudioClip[] batSwings = LoadClipSeries("Assets/Sounds/sfx_bat_swing_", 4);
            AudioClip[] batHits = LoadClipSeries("Assets/Sounds/sfx_bat_hit_", 4);
            AudioClip[] pistolShots = LoadClipSeries("Assets/Sounds/sfx_pistol_shot_", 3);
            AudioClip[] rifleShots = LoadClipSeries("Assets/Sounds/sfx_rifle_shot_", 4);
            AudioClip[] floorTraps = LoadClipSeries("Assets/Sounds/sfx_wooden_trap_", 3);
            AudioClip[] electricZaps = LoadClipSeries("Assets/Sounds/sfx_trap_zap_", 3);
            AudioClip[] pickups = LoadClipSeries("Assets/Sounds/sfx_pickup_", 3);

            // 2. Podpięcie głosów, ataków i wybuchów do wszystkich prefabów zombie
            string[] zombiePrefabs =
            {
                "Assets/Prefabs/Zombies/Zombie_Normal.prefab",
                "Assets/Prefabs/Zombies/Zombie_Runner.prefab",
                "Assets/Prefabs/Zombies/Zombie_Tank.prefab",
                "Assets/Prefabs/Zombies/Zombie_Exploder.prefab"
            };
            for (int i = 0; i < zombiePrefabs.Length; i++)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(zombiePrefabs[i]);
                if (contents == null) continue;

                ZombieEnemy enemy = contents.GetComponent<ZombieEnemy>();
                if (enemy != null)
                {
                    if (zombieVoices.Length > 0) enemy.voiceClips = zombieVoices;
                    if (zombieAttacks.Length > 0) enemy.attackClips = zombieAttacks;

                    if (enemy.isExploder && explosions.Length > 0)
                    {
                        enemy.explosionClip = explosions[0];
                        enemy.explosionClipVariants = explosions;
                    }

                    EditorUtility.SetDirty(enemy);
                }

                PrefabUtility.SaveAsPrefabAsset(contents, zombiePrefabs[i]);
                PrefabUtility.UnloadPrefabContents(contents);
            }

            // 3. Podpięcie wariantów SFX do pułapek
            WireFloorTrapPrefab("Assets/Prefabs/FPS/Trap_WoodenFloor.prefab", floorTraps);
            WireElectricTrapPrefab("Assets/Prefabs/FPS/Trap_ElectricWall.prefab", electricZaps);

            // 4. Aktualizacja SampleScene (WeaponController, PlayerInteractor, karty UpgradeManager)
            string prevScene = SceneManager.GetActiveScene().path;
            Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            WeaponController wc = Object.FindAnyObjectByType<WeaponController>();
            if (wc != null)
            {
                if (batSwings.Length > 0)
                {
                    wc.meleeSwingClip = batSwings[0];
                    wc.meleeSwingClipVariants = batSwings;
                }
                if (batHits.Length > 0)
                {
                    wc.meleeHitClip = batHits[0];
                    wc.meleeHitClipVariants = batHits;
                }
                if (pistolShots.Length > 0)
                {
                    wc.shootClip = pistolShots[0];
                    wc.shootClipVariants = pistolShots;
                }
                if (rifleShots.Length > 0)
                {
                    wc.rifleShootClip = rifleShots[0];
                    wc.rifleShootClipVariants = rifleShots;
                }
                EditorUtility.SetDirty(wc);
            }

            PlayerInteractor interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            if (interactor != null && pickups.Length > 0)
            {
                interactor.pickupClip = pickups[0];
                interactor.pickupClipVariants = pickups;
                EditorUtility.SetDirty(interactor);
            }

            UpgradeManager upgMgr = Object.FindAnyObjectByType<UpgradeManager>();
            if (upgMgr != null && upgMgr.cardButtons != null)
            {
                for (int i = 0; i < upgMgr.cardButtons.Length; i++)
                {
                    Button btn = upgMgr.cardButtons[i];
                    if (btn == null) continue;

                    TMP_Text txt = btn.GetComponentInChildren<TMP_Text>(true);
                    if (txt != null)
                    {
                        txt.richText = true;
                        txt.textWrappingMode = TextWrappingModes.Normal;
                        txt.margin = new Vector4(14f, 14f, 14f, 14f);
                        txt.color = Color.white;
                        EditorUtility.SetDirty(txt);
                    }
                }
                EditorUtility.SetDirty(upgMgr);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(sampleScene);

            if (!string.IsNullOrEmpty(prevScene) && prevScene != "Assets/Scenes/SampleScene.unity")
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            Debug.Log("[RaritiesAndSfxVariantsAutoSetup] Podpięto wszystkie warianty naturalnych SFX (zombie, ataki, wybuch, pałka, strzały, pułapki, pickup) i przygotowano karty rzadkości.");
            return true;
        }

        private static AudioClip[] LoadClipSeries(string prefix, int count)
        {
            List<AudioClip> list = new List<AudioClip>(count);
            for (int i = 1; i <= count; i++)
            {
                string path = $"{prefix}{i}.wav";
                if (System.IO.File.Exists(path))
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                    list.Add(clip);
            }
            return list.ToArray();
        }

        private static void WireFloorTrapPrefab(string prefabPath, AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return;

            WoodenFloorTrap trap = contents.GetComponent<WoodenFloorTrap>();
            if (trap != null)
            {
                trap.trapHitClip = clips[0];
                trap.trapHitClipVariants = clips;
                EditorUtility.SetDirty(trap);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }

        private static void WireElectricTrapPrefab(string prefabPath, AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            if (contents == null) return;

            ElectricWallTrap trap = contents.GetComponent<ElectricWallTrap>();
            if (trap != null)
            {
                trap.electricZapClip = clips[0];
                trap.electricZapClipVariants = clips;
                EditorUtility.SetDirty(trap);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
