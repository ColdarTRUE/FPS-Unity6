using System.Collections;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Skrzynka z bronią pojawiająca się na środku areny podczas 30-sekundowej przerwy przed 5. falą.
    /// Po otwarciu (E):
    /// 1) Otwiera wieko z płynną animacją,
    /// 2) Wypuszcza złote iskry URP ze środka,
    /// 3) Wyrzuca fizycznie broń palną (50/50 Pistolet lub Karabin), amunicję oraz apteczkę na ziemię wokół skrzyni,
    /// 4) Pozostaje otwarta na arenie przez kilka sekund, zanim łagodnie zniknie.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WeaponSupplyCrate : MonoBehaviour
    {
        [Header("Amunicja startowa po otwarciu skrzynki")]
        [SerializeField] private int pistolStarterAmmo = 21;
        [SerializeField] private int rifleStarterAmmo = 60;
        [SerializeField] private int shotgunStarterAmmo = 16;

        [Header("Wagi losowania broni ze skrzyni (Karabin / Pistolet / Strzelba Nova / Obrzyn)")]
        [SerializeField] private float rifleDropWeight = 28f;
        [SerializeField] private float pistolDropWeight = 26f;
        [SerializeField] private float novaDropWeight = 24f;
        [SerializeField] private float sawedOffDropWeight = 22f;
        [SerializeField] private float revolverDropWeight = 20f;

        [Header("Animacja otwarcia i czas pozostania skrzyni")]
        [SerializeField] private float lidOpenDuration = 0.55f;
        [SerializeField] private float lidOpenAngle = -108f;
        [SerializeField] private float remainOpenSeconds = 5.5f;

        [Header("Opcjonalny dźwięk otwarcia i modele 3D paczek amunicji")]
        public AudioClip openClip;
        public GameObject rifleAmmoBoxPrefab;
        public GameObject pistolAmmoBoxPrefab;
        public GameObject shotgunAmmoBoxPrefab;

        private bool _isOpened;
        private Transform _lidPivot;
        private Quaternion _lidClosedRot;

        public bool IsOpened => _isOpened;

        private void Awake()
        {
            _lidPivot = FindChildByName(transform, "Crate_Lid") ?? FindChildByName(transform, "Crate_LidPivot");
            if (_lidPivot != null)
            {
                _lidClosedRot = _lidPivot.localRotation;
                _lidPivot.localRotation = _lidClosedRot;
            }
        }

        public string GetPromptText()
        {
            return _isOpened ? string.Empty : "[E] Otwórz skrzynię z bronią";
        }

        public string OpenCrate(WeaponHotbarController hotbar, AmmoPool ammoPool)
        {
            if (_isOpened || hotbar == null)
                return string.Empty;

            _isOpened = true;

            WaveManager wm = FindAnyObjectByType<WaveManager>();
            if (wm != null)
                wm.NotifyWeaponCrateOpened();

            FPS.Systems.Audio.ArenaAnnouncer.NotifyCrateOpened();

            // Nie odtwarzamy dźwięków przeładowania przy otwieraniu skrzyni
            if (openClip != null && !openClip.name.ToLowerInvariant().Contains("reload"))
            {
                AudioSource.PlayClipAtPoint(openClip, transform.position, 0.9f);
            }

            StartCoroutine(OpenAndDropLootRoutine(hotbar));
            return "Otwarto skrzynię! Zbierz broń, amunicję i apteczkę z ziemi.";
        }

        private IEnumerator OpenAndDropLootRoutine(WeaponHotbarController hotbar)
        {
            // 1. Złote iskry i ciepły złoty błysk ze skrzyni
            ParticleSystem sparks = SpawnGoldenSparks();
            Light glowLight = SpawnGoldenGlowLight();

            // 2. Losowanie broni palnej ze skrzyni (w trybie Roguelike: instancja z rzadkością, losowymi dodatkami i afiksami!)
            RoguelikeWeaponInstance rolledRoguelike = null;
            GunsmithWeaponId rolledWeapon;
            if (RoguelikeArenaManager.IsRoguelikeMode)
            {
                WaveManager wmRef = FindAnyObjectByType<WaveManager>();
                int curWave = wmRef != null ? Mathf.Max(2, wmRef.CurrentRound) : 2;
                rolledRoguelike = RoguelikeWeaponInstance.RollRandom(curWave);
                rolledWeapon = rolledRoguelike.weaponId;
            }
            else
            {
                rolledWeapon = RollCrateWeapon(hotbar);
            }

            int chosenSlot;
            string weaponName;
            AmmoType ammoType;
            int ammoAmount;
            switch (rolledWeapon)
            {
                case GunsmithWeaponId.Katana:
                    chosenSlot = (int)HotbarSlotType.MeleeWeapon;
                    weaponName = "KATANA";
                    ammoType = AmmoType.Pistol;
                    ammoAmount = pistolStarterAmmo;
                    break;
                case GunsmithWeaponId.NovaShotgun:
                    chosenSlot = (int)HotbarSlotType.PrimaryWeapon;
                    weaponName = "STRZELBA NOVA";
                    ammoType = AmmoType.Shotgun;
                    ammoAmount = shotgunStarterAmmo;
                    break;
                case GunsmithWeaponId.SawedOff:
                    chosenSlot = (int)HotbarSlotType.SecondaryWeapon;
                    weaponName = "OBRZYN";
                    ammoType = AmmoType.Shotgun;
                    ammoAmount = shotgunStarterAmmo;
                    break;
                case GunsmithWeaponId.Rifle:
                    chosenSlot = (int)HotbarSlotType.PrimaryWeapon;
                    weaponName = "KARABIN";
                    ammoType = AmmoType.Rifle;
                    ammoAmount = rifleStarterAmmo;
                    break;
                case GunsmithWeaponId.Revolver:
                    chosenSlot = (int)HotbarSlotType.SecondaryWeapon;
                    weaponName = "REWOLWER";
                    ammoType = AmmoType.Pistol;
                    ammoAmount = 18;
                    break;
                default:
                    chosenSlot = (int)HotbarSlotType.SecondaryWeapon;
                    weaponName = "PISTOLET";
                    ammoType = AmmoType.Pistol;
                    ammoAmount = pistolStarterAmmo;
                    break;
            }

            if (rolledRoguelike != null)
                weaponName = $"[{RoguelikeWeaponInstance.GetRarityLabel(rolledRoguelike.rarity)}] {rolledRoguelike.weaponDisplayName.ToUpperInvariant()}";

            int medkitsToDrop = 1;
            float bonusChance = PlayerProgression.GetMedkitBonusDropChance();
            if (bonusChance > 0f && Random.value < bonusChance)
                medkitsToDrop++;

            // 3. Płynne otwarcie wieka skrzyni + wyrzut przedmiotów w połowie otwarcia
            bool lootSpawned = false;
            float elapsed = 0f;
            while (elapsed < lidOpenDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, lidOpenDuration));
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float overshoot = Mathf.Sin(t * Mathf.PI) * 0.06f;

                if (_lidPivot != null)
                {
                    _lidPivot.localRotation = _lidClosedRot * Quaternion.Euler(lidOpenAngle * (ease + overshoot), 0f, 0f);
                }

                if (!lootSpawned && t >= 0.42f)
                {
                    lootSpawned = true;
                    SpawnPhysicalCrateLoot(hotbar, rolledWeapon, chosenSlot, weaponName, ammoType, ammoAmount, medkitsToDrop, rolledRoguelike);
                }

                yield return null;
            }

            if (_lidPivot != null)
                _lidPivot.localRotation = _lidClosedRot * Quaternion.Euler(lidOpenAngle, 0f, 0f);

            if (!lootSpawned)
                SpawnPhysicalCrateLoot(hotbar, rolledWeapon, chosenSlot, weaponName, ammoType, ammoAmount, medkitsToDrop, rolledRoguelike);

            // 4. Skrzynia pozostaje otwarta na arenie przez kilka sekund ze złotymi iskrami
            float stayElapsed = 0f;
            while (stayElapsed < remainOpenSeconds)
            {
                stayElapsed += Time.deltaTime;
                if (glowLight != null)
                {
                    float fade = 1f - Mathf.Clamp01(stayElapsed / remainOpenSeconds);
                    glowLight.intensity = 3.2f * fade * (0.85f + 0.15f * Mathf.Sin(stayElapsed * 9f));
                }
                yield return null;
            }

            if (sparks != null)
                sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            // 5. Płynne zniknięcie (skalowanie w dół) i usunięcie obiektu
            Vector3 startScale = transform.localScale;
            float fadeDur = 0.55f;
            float fElapsed = 0f;
            while (fElapsed < fadeDur)
            {
                fElapsed += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(fElapsed / fadeDur);
                transform.localScale = startScale * (k * k);
                yield return null;
            }

            Destroy(gameObject);
        }

        public GunsmithWeaponId RollCrateWeapon(WeaponHotbarController hotbar)
        {
            float wRifle = Mathf.Max(0f, rifleDropWeight);
            float wPistol = Mathf.Max(0f, pistolDropWeight);
            float wNova = (hotbar == null || hotbar.novaShotgunSlotData != null) ? Mathf.Max(0f, novaDropWeight) : 0f;
            float wSawed = (hotbar == null || hotbar.sawedOffSlotData != null) ? Mathf.Max(0f, sawedOffDropWeight) : 0f;
            float wRev = (hotbar == null || hotbar.revolverSlotData != null) ? Mathf.Max(0f, revolverDropWeight) : 0f;

            float total = wRifle + wPistol + wNova + wSawed + wRev;
            if (total <= 0.001f)
                return GunsmithWeaponId.Rifle;

            float roll = Random.value * total;
            if (roll < wRifle) return GunsmithWeaponId.Rifle;
            roll -= wRifle;
            if (roll < wPistol) return GunsmithWeaponId.Pistol;
            roll -= wPistol;
            if (roll < wNova) return GunsmithWeaponId.NovaShotgun;
            roll -= wNova;
            if (roll < wSawed) return GunsmithWeaponId.SawedOff;
            return GunsmithWeaponId.Revolver;
        }

        private void SpawnPhysicalCrateLoot(
            WeaponHotbarController hotbar,
            GunsmithWeaponId rolledWeapon,
            int chosenSlot,
            string weaponName,
            AmmoType ammoType,
            int ammoAmount,
            int medkitCount,
            RoguelikeWeaponInstance roguelikeInst = null)
        {
            Vector3 spawnOrigin = transform.position + Vector3.up * 0.48f;
            float groundY = transform.position.y + 0.22f;

            // 1) Broń na ziemię — w Roguelike z wylosowanymi dodatkami instancji, w klasycznym z aktywnymi dodatkami gracza
            WeaponSlotData slotData = null;
            GameObject visualPrefabOverride = null;
            if (hotbar != null)
            {
                if (rolledWeapon == GunsmithWeaponId.Katana)
                    visualPrefabOverride = hotbar.katanaViewModelPrefab;
                else if (rolledWeapon == GunsmithWeaponId.NovaShotgun && hotbar.novaShotgunSlotData != null)
                    slotData = hotbar.novaShotgunSlotData;
                else if (rolledWeapon == GunsmithWeaponId.SawedOff && hotbar.sawedOffSlotData != null)
                    slotData = hotbar.sawedOffSlotData;
                else if (rolledWeapon == GunsmithWeaponId.Revolver && hotbar.revolverSlotData != null)
                    slotData = hotbar.revolverSlotData;
                else
                    slotData = hotbar.GetSlot(chosenSlot);
            }
            GameObject weaponDrop = CreateLootObject(
                $"Drop_{weaponName}",
                spawnOrigin,
                visualPrefabOverride != null ? visualPrefabOverride : (slotData != null ? slotData.viewModelPrefab : null),
                roguelikeInst != null ? RoguelikeWeaponInstance.GetRarityColor(roguelikeInst.rarity) : new Color(1f, 0.80f, 0.24f, 1f),
                new Vector3(0.38f, 0.14f, 0.10f),
                1.15f
            );
            WeaponAttachmentVisuals dropAtt = weaponDrop.GetComponentInChildren<WeaponAttachmentVisuals>(true);
            if (dropAtt == null) dropAtt = weaponDrop.AddComponent<WeaponAttachmentVisuals>();
            dropAtt.weaponId = rolledWeapon;
            if (roguelikeInst != null)
                dropAtt.ApplyActiveAttachmentIds(roguelikeInst.rolledAttachmentIds);
            else
                dropAtt.ApplyFromProgression();

            CrateLootPickup wPickup = weaponDrop.AddComponent<CrateLootPickup>();
            Vector3 wDir = (transform.forward * 0.85f + transform.right * 0.55f).normalized;
            wPickup.InitializeAndLaunch(
                CrateLootKind.FirearmWeapon, weaponName, chosenSlot, ammoType, 1,
                wDir * 2.35f + Vector3.up * 4.4f, groundY + 0.08f, 0.55f, rolledWeapon, roguelikeInst
            );

            // 2) Apteczka(i) na ziemię (kierunek w przód-lewo)
            PlayerMedkitController medkitCtrl = FindAnyObjectByType<PlayerMedkitController>();
            GameObject medkitPrefab = medkitCtrl != null ? medkitCtrl.MedkitModelPrefab : null;
            for (int m = 0; m < medkitCount; m++)
            {
                GameObject medDrop = new GameObject($"Drop_Apteczka_{m + 1}");
                medDrop.transform.position = spawnOrigin;
                GameObject vis = PlayerMedkitController.CreateMedkitVisual(medkitPrefab, medDrop.transform, castShadows: true);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localScale = Vector3.one * 1.35f;

                CrateLootPickup mPickup = medDrop.AddComponent<CrateLootPickup>();
                float sideAngle = m == 0 ? -0.65f : -1.15f;
                Vector3 mDir = (transform.forward * 0.78f + transform.right * sideAngle).normalized;
                mPickup.InitializeAndLaunch(
                    CrateLootKind.Medkit, "Apteczka", -1, AmmoType.Pistol, 1,
                    mDir * (2.2f + m * 0.45f) + Vector3.up * (4.1f + m * 0.4f), groundY, 0.55f
                );
            }

            // 3) Paczka amunicji do wylosowanej broni (dedykowany model 3D dla karabinu, strzelb i pistoletu)
            GameObject ammoVisualPrefab = ammoType == AmmoType.Shotgun ? shotgunAmmoBoxPrefab
                : (ammoType == AmmoType.Rifle ? rifleAmmoBoxPrefab : pistolAmmoBoxPrefab);
            GameObject ammoDrop = CreateLootObject(
                $"Drop_Ammo_{ammoType}",
                spawnOrigin,
                ammoVisualPrefab,
                new Color(0.86f, 0.68f, 0.22f, 1f),
                new Vector3(0.24f, 0.15f, 0.16f),
                ammoVisualPrefab != null ? 1.20f : 1.0f
            );
            CrateLootPickup aPickup = ammoDrop.AddComponent<CrateLootPickup>();
            Vector3 aDir = (-transform.forward * 0.55f + transform.right * 0.85f).normalized;
            string ammoLabel = ammoType == AmmoType.Shotgun ? "Amunicja (Strzelba)"
                : (ammoType == AmmoType.Rifle ? "Amunicja (Karabin)" : "Amunicja (Pistolet)");
            float ammoRestY = ammoVisualPrefab != null ? (transform.position.y + 0.04f) : (groundY - 0.04f);
            aPickup.InitializeAndLaunch(
                CrateLootKind.Ammo, ammoLabel, -1, ammoType, ammoAmount,
                aDir * 2.15f + Vector3.up * 3.8f, ammoRestY, 0.55f
            );
        }

        private static GameObject CreateLootObject(
            string objName,
            Vector3 position,
            GameObject visualPrefab,
            Color fallbackColor,
            Vector3 fallbackSize,
            float visualScale)
        {
            GameObject root = new GameObject(objName);
            root.transform.position = position;

            if (visualPrefab != null)
            {
                GameObject vis = Instantiate(visualPrefab, root.transform);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                vis.transform.localScale = Vector3.one * visualScale;
                // Usuwamy ewentualne skrypty pickupów z klonowanego modelu wizualnego przed zdjęciem colliderów
                foreach (AmmoPickup apComp in vis.GetComponentsInChildren<AmmoPickup>(true))
                    Destroy(apComp);
                foreach (WorldPickup wpComp in vis.GetComponentsInChildren<WorldPickup>(true))
                    Destroy(wpComp);
                foreach (Collider c in vis.GetComponentsInChildren<Collider>(true))
                {
                    c.enabled = false;
                    Destroy(c);
                }
            }
            else
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(root.transform, false);
                box.transform.localScale = fallbackSize;
                Destroy(box.GetComponent<Collider>());

                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                Renderer r = box.GetComponent<Renderer>();
                if (r != null && urpLit != null)
                    r.sharedMaterial = new Material(urpLit) { color = fallbackColor };
            }

            return root;
        }

        private ParticleSystem SpawnGoldenSparks()
        {
            GameObject psObj = new GameObject("Crate_GoldenSparks");
            psObj.transform.SetParent(transform, false);
            psObj.transform.localPosition = new Vector3(0f, 0.42f, 0f);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = remainOpenSeconds;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.90f, 0.35f, 1f),
                new Color(1f, 0.62f, 0.12f, 1f)
            );
            main.gravityModifier = 0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 24f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.05f, 42),
                new ParticleSystem.Burst(0.28f, 26)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.85f, 0.08f, 0.45f);

            var velOverLife = ps.velocityOverLifetime;
            velOverLife.enabled = true;
            // Wszystkie 3 osie (X, Y, Z) muszą mieć ten sam tryb (TwoConstants), aby Unity nie zgłaszało błędu
            velOverLife.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            velOverLife.y = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            velOverLife.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                Material sparkMat = new Material(particleShader);
                sparkMat.color = new Color(1f, 0.85f, 0.25f, 1f);
                psr.sharedMaterial = sparkMat;
                psr.renderMode = ParticleSystemRenderMode.Billboard;
            }

            ps.Play();
            return ps;
        }

        private Light SpawnGoldenGlowLight()
        {
            GameObject lightObj = new GameObject("Crate_GoldenGlowLight");
            lightObj.transform.SetParent(transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.22f, 1f);
            l.range = 5.5f;
            l.intensity = 3.2f;
            return l;
        }

        private static Transform FindChildByName(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }
    }
}
