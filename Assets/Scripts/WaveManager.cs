using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Zarządza falami (rundami) zombie, skalowaniem trudności (liczba, HP, obrażenia),
/// 3-sekundowymi przerwami między rundami oraz odblokowywaniem nowych typów wrogów w kolejnych rundach.
/// </summary>
public class WaveManager : MonoBehaviour
{
    [Serializable]
    public class ZombieTypeEntry
    {
        public string typeName;
        [Tooltip("Prefab zombie posiadający skrypt ZombieEnemy oraz NavMeshAgent.")]
        public ZombieEnemy prefab;
        [Tooltip("Minimalny numer rundy, od której ten typ może się pojawiać.")]
        public int minRound = 1;
        [Tooltip("Waga losowania (im wyższa, tym częściej ten typ pojawia się w fali).")]
        public float spawnWeight = 1f;
    }

    [Header("Punkty Spawnu na Krawędziach Areny")]
    [Tooltip("Puste obiekty (Transform) rozmieszczone na obrzeżach podłogi z wypieczonym NavMeshem.")]
    public Transform[] spawnPoints;
    [Tooltip("Jeśli lista spawnPoints jest pusta, zombie będą spawnować się na okręgu o tym promieniu wokół środka (0,0,0).")]
    public float fallbackArenaRadius = 18f;

    [Header("Konfiguracja Fal i Skalowania")]
    [Tooltip("Standardowa przerwa między kolejnymi falami (domyślnie 10s).")]
    public float timeBetweenWaves = 10f;
    public float spawnInterval = 0.45f;
    public int baseZombiesPerWave = 6;
    public int extraZombiesPerWave = 4;
    [Tooltip("Dodatkowy procent HP za każdą kolejną rundę (np. 0.22 = +22% HP na rundę).")]
    public float hpScalingPerWave = 0.22f;
    [Tooltip("Dodatkowy procent obrażeń za każdą kolejną rundę (np. 0.12 = +12% obrażeń na rundę).")]
    public float damageScalingPerWave = 0.12f;

    [Header("Przerwa przed 5. falą i Skrzynka z bronią")]
    [Tooltip("Przed tą falą uruchamia się wydłużona przerwa (15s) i pojawia się skrzynka na środku areny.")]
    public int crateWaveNumber = 5;
    [Tooltip("Jeśli true (np. Duża Arena Roguelike), skrzynka pojawia się od crateWaveNumber (np. 2. fali) cyklicznie co crateWaveInterval fal (np. 2, 6, 10, 14...).")]
    public bool spawnCrateEveryWaveFromMin = false;
    [Min(1)]
    [Tooltip("Co ile fal pojawia się kolejna centralna skrzynka w trybie cyklicznym (np. 4 => fale 2, 6, 10, 14...).")]
    public int crateWaveInterval = 4;
    public float crateWaveBreakDuration = 15f;
    public GameObject weaponCratePrefab;
    public Vector3 crateSpawnPosition = new Vector3(0f, 0.5f, 0f);

    [Header("Tryb Otwartego Świata (OpenWorldScene)")]
    [Tooltip("Gdy włączone, zombie spawnowane są w pierścieniu wokół gracza z limitem aktywnych wrogów, a skrzynie pojawiają się w wielu punktach mapy.")]
    public bool openWorldMode = false;
    public float openWorldMinSpawnRadius = 22f;
    public float openWorldMaxSpawnRadius = 56f;
    public int openWorldMaxActiveZombies = 28;
    public Transform[] openWorldCratePoints;
    public int openWorldInitialCrates = 5;

    [Header("Rodzaje Zombie (odblokowywane z rundami)")]
    public List<ZombieTypeEntry> zombieTypes = new List<ZombieTypeEntry>();

    [Header("Interfejs HUD Fali")]
    public TMP_Text roundText;
    public TMP_Text zombiesRemainingText;
    [Tooltip("Opcjonalny dodatkowy napis na środku/górze ekranu informujący o przerwie między rundami.")]
    public TMP_Text waveAnnouncementText;

    [Header("Referencje (auto-wyszukiwane jeśli puste)")]
    public PlayerStats playerStats;

    public int CurrentRound { get; private set; } = 0;
    public int ZombiesRemaining { get; private set; } = 0;
    private bool _crateOpenedThisBreak;
    private int _activeZombiesAlive = 0;

    public void NotifyWeaponCrateOpened()
    {
        _crateOpenedThisBreak = true;
    }

    private void Reset()
    {
        PopulateDefaultZombieTypes();
    }

    private void Awake()
    {
        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        if (zombieTypes == null || zombieTypes.Count == 0)
            PopulateDefaultZombieTypes();
    }

    private void Start()
    {
        UpdateHUD();
        if (openWorldMode)
            SpawnOpenWorldInitialCrates();
        StartCoroutine(WaveLoopRoutine());
    }

    public bool ShouldSpawnCrateBeforeRound(int nextRound)
    {
        if (nextRound < crateWaveNumber)
            return false;

        if (!spawnCrateEveryWaveFromMin)
            return nextRound == crateWaveNumber;

        int interval = Mathf.Max(1, crateWaveInterval);
        return (nextRound - crateWaveNumber) % interval == 0;
    }

    private IEnumerator WaveLoopRoutine()
    {
        while (playerStats == null || !playerStats.IsDead)
        {
            int nextRound = CurrentRound + 1;

            bool isCrateBreak = ShouldSpawnCrateBeforeRound(nextRound);
            float timer = isCrateBreak ? crateWaveBreakDuration : timeBetweenWaves;

            if (isCrateBreak && weaponCratePrefab != null)
            {
                _crateOpenedThisBreak = false;
                SpawnWeaponCrateAtCenter();
            }

            // Przerwa przed rozpoczęciem kolejnej rundy (30s przed 5. falą, standardowo 3s)
            while (timer > 0f)
            {
                string countdownMsg;
                if (isCrateBreak)
                {
                    countdownMsg = _crateOpenedThisBreak
                        ? $"Następna fala za: {Mathf.CeilToInt(timer)}s"
                        : $"Następna fala za: {Mathf.CeilToInt(timer)}s\n<size=68%>Skrzynka z bronią pojawiła się na środku areny!</size>";
                }
                else
                {
                    countdownMsg = $"Runda {nextRound} za {timer:F1}s...";
                }

                if (waveAnnouncementText != null)
                {
                    waveAnnouncementText.gameObject.SetActive(true);
                    waveAnnouncementText.text = countdownMsg;
                }

                if (roundText != null)
                    roundText.text = CurrentRound == 0 ? "Przygotuj się!" : $"Runda: {CurrentRound}";

                // W prawym górnym rogu pokazujemy tylko zwięzły, jednoliniowy status (bez duplikowania pełnego komunikatu)
                if (zombiesRemainingText != null)
                    zombiesRemainingText.text = $"Przerwa: {Mathf.CeilToInt(timer)}s";

                timer -= Time.deltaTime;
                yield return null;
            }

            if (waveAnnouncementText != null)
                waveAnnouncementText.gameObject.SetActive(false);

            // Rozpoczęcie nowej rundy
            CurrentRound = nextRound;
            FPS.Systems.Audio.ArenaAnnouncer.NotifyWaveStarted(CurrentRound);
            if (FPS.Systems.Waves.RoundModifierManager.Instance != null)
                FPS.Systems.Waves.RoundModifierManager.Instance.OnRoundStarted(CurrentRound);
            int totalToSpawn = baseZombiesPerWave + (CurrentRound - 1) * extraZombiesPerWave;
            float hpMultiplier = 1f + (CurrentRound - 1) * hpScalingPerWave;
            float damageMultiplier = 1f + (CurrentRound - 1) * damageScalingPerWave;

            List<ZombieTypeEntry> unlockedTypes = GetUnlockedZombieTypes(CurrentRound);
            if (unlockedTypes.Count == 0)
            {
                Debug.LogWarning("[WaveManager] Brak przypisanych prefabów Zombie w liście zombieTypes dla Rundy " + CurrentRound + "!");
                yield break;
            }

            ZombiesRemaining = totalToSpawn;
            UpdateHUD();

            // Spawnowanie przeciwników w bieżącej rundzie
            for (int i = 0; i < totalToSpawn; i++)
            {
                if (playerStats != null && playerStats.IsDead)
                    yield break;

                // W otwartym świecie pilnujemy limitu jednocześnie aktywnych zombie dla wysokiej płynności FPS
                if (openWorldMode && openWorldMaxActiveZombies > 0)
                {
                    while (_activeZombiesAlive >= openWorldMaxActiveZombies)
                    {
                        if (playerStats != null && playerStats.IsDead)
                            yield break;
                        yield return new WaitForSeconds(0.35f);
                    }
                }

                ZombieEnemy chosenPrefab = PickWeightedRandomPrefab(unlockedTypes);
                SpawnSingleZombie(chosenPrefab, hpMultiplier, damageMultiplier);

                if (spawnInterval > 0f && i < totalToSpawn - 1)
                    yield return new WaitForSeconds(spawnInterval);
            }

            // Czekamy, aż wszystkie zombie z tej rundy zostaną pokonane
            while (ZombiesRemaining > 0)
            {
                if (playerStats != null && playerStats.IsDead)
                    yield break;

                yield return null;
            }

            if (playerStats == null || !playerStats.IsDead)
                FPS.Systems.Audio.ArenaAnnouncer.NotifyWaveCleared();
        }
    }

    private void SpawnWeaponCrateAtCenter()
    {
        if (weaponCratePrefab == null)
            return;

        if (openWorldMode && openWorldCratePoints != null && openWorldCratePoints.Length > 0)
        {
            // W otwartym świecie wybieramy punkt najbliżej gracza (lub losowy z dostępnych)
            Transform chosen = PickOpenWorldCratePointNearPlayer();
            if (chosen != null)
            {
                Instantiate(weaponCratePrefab, chosen.position, chosen.rotation);
                return;
            }
        }

        Vector3 pos = crateSpawnPosition;
        if (NavMesh.SamplePosition(pos, out NavMeshHit navHit, 6f, NavMesh.AllAreas))
        {
            // Pivot SupplyCrate.fbx znajduje się dokładnie na spodzie (Y = 0), więc stawiamy bezpośrednio na podłożu
            pos = navHit.position;
        }

        // Usuwamy ewentualną starą nieotwartą skrzynkę w tym samym punkcie, aby nie dublować obiektów na podeście
        FPS.Systems.WeaponSupplyCrate[] existingCrates = FindObjectsByType<FPS.Systems.WeaponSupplyCrate>(FindObjectsSortMode.None);
        for (int i = 0; i < existingCrates.Length; i++)
        {
            if (existingCrates[i] != null && Vector3.Distance(existingCrates[i].transform.position, pos) < 2.2f)
                Destroy(existingCrates[i].gameObject);
        }

        Instantiate(weaponCratePrefab, pos, Quaternion.identity);
        StartCoroutine(SpawnCrateBeaconPulseRoutine(pos));
    }

    private IEnumerator SpawnCrateBeaconPulseRoutine(Vector3 pos)
    {
        GameObject lightGo = new GameObject("CrateSpawnBeaconLight");
        lightGo.transform.position = pos + Vector3.up * 1.4f;
        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.25f, 1f);
        l.range = 14f;
        l.intensity = 9f;

        float dur = 1.6f;
        float elapsed = 0f;
        while (elapsed < dur && lightGo != null)
        {
            elapsed += Time.deltaTime;
            l.intensity = Mathf.Lerp(9f, 0f, elapsed / dur);
            yield return null;
        }
        if (lightGo != null)
            Destroy(lightGo);
    }

    private void SpawnOpenWorldInitialCrates()
    {
        if (weaponCratePrefab == null || openWorldCratePoints == null || openWorldCratePoints.Length == 0)
            return;

        List<Transform> pool = new List<Transform>();
        for (int i = 0; i < openWorldCratePoints.Length; i++)
        {
            if (openWorldCratePoints[i] != null)
                pool.Add(openWorldCratePoints[i]);
        }

        int count = Mathf.Clamp(openWorldInitialCrates, 0, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = UnityEngine.Random.Range(0, pool.Count);
            Transform pt = pool[idx];
            pool.RemoveAt(idx);
            Instantiate(weaponCratePrefab, pt.position, pt.rotation);
        }
    }

    private Transform PickOpenWorldCratePointNearPlayer()
    {
        if (openWorldCratePoints == null || openWorldCratePoints.Length == 0)
            return null;

        Vector3 refPos = playerStats != null ? playerStats.transform.position : Vector3.zero;
        Transform best = null;
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < openWorldCratePoints.Length; i++)
        {
            Transform pt = openWorldCratePoints[i];
            if (pt == null) continue;
            float dSq = (pt.position - refPos).sqrMagnitude;
            if (dSq < bestDistSq && dSq > 9f)
            {
                bestDistSq = dSq;
                best = pt;
            }
        }
        return best != null ? best : openWorldCratePoints[UnityEngine.Random.Range(0, openWorldCratePoints.Length)];
    }

    private void SpawnSingleZombie(ZombieEnemy prefab, float hpMultiplier, float damageMultiplier)
    {
        if (prefab == null)
        {
            NotifyZombieDied();
            return;
        }

        Vector3 targetSpawnPos = GetRandomSpawnPosition();

        // Dopasowanie punktu spawnu do wypieczonego NavMesha, aby agent nie zgłaszał błędu
        float sampleRadius = openWorldMode ? 18f : 8f;
        if (NavMesh.SamplePosition(targetSpawnPos, out NavMeshHit navHit, sampleRadius, NavMesh.AllAreas))
        {
            targetSpawnPos = navHit.position;
        }

        ZombieEnemy instance = Instantiate(prefab, targetSpawnPos, Quaternion.identity);
        _activeZombiesAlive++;
        instance.InitializeForWave(hpMultiplier, damageMultiplier, this, playerStats);

        if (prefab.name.IndexOf("Tank", StringComparison.OrdinalIgnoreCase) >= 0)
            FPS.Systems.Audio.ArenaAnnouncer.NotifyTankSpawned();
        else if (prefab.name.IndexOf("Explod", StringComparison.OrdinalIgnoreCase) >= 0 || prefab.name.IndexOf("Kamikaze", StringComparison.OrdinalIgnoreCase) >= 0)
            FPS.Systems.Audio.ArenaAnnouncer.NotifyExploderSpawned();
    }

    private Vector3 GetRandomSpawnPosition()
    {
        if (openWorldMode && playerStats != null)
        {
            Vector3 playerPos = playerStats.transform.position;
            float minSq = openWorldMinSpawnRadius * openWorldMinSpawnRadius;
            float maxSq = openWorldMaxSpawnRadius * openWorldMaxSpawnRadius;

            // 1. Preferujemy zdefiniowane punkty spawnu w sensownym pierścieniu wokół gracza
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                List<Transform> inRing = new List<Transform>();
                for (int i = 0; i < spawnPoints.Length; i++)
                {
                    Transform sp = spawnPoints[i];
                    if (sp == null) continue;
                    float dSq = (sp.position - playerPos).sqrMagnitude;
                    if (dSq >= minSq && dSq <= maxSq)
                        inRing.Add(sp);
                }

                if (inRing.Count > 0)
                {
                    Transform chosen = inRing[UnityEngine.Random.Range(0, inRing.Count)];
                    Vector2 jitter = UnityEngine.Random.insideUnitCircle * 2.5f;
                    return chosen.position + new Vector3(jitter.x, 0f, jitter.y);
                }
            }

            // 2. Losowy punkt na pierścieniu wokół gracza na wypieczonym NavMeshu
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(openWorldMinSpawnRadius, openWorldMaxSpawnRadius);
                Vector3 candidate = playerPos + new Vector3(Mathf.Cos(angle) * dist, 8f, Mathf.Sin(angle) * dist);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 18f, NavMesh.AllAreas))
                {
                    if ((hit.position - playerPos).sqrMagnitude >= minSq * 0.65f)
                        return hit.position;
                }
            }
        }

        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform point = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            if (point != null)
            {
                // Lekki losowy offset, żeby zombie nie pojawiały się idealnie w jednym punkcie
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * 1.25f;
                return point.position + new Vector3(jitter.x, 0f, jitter.y);
            }
        }

        // Tryb awaryjny, gdy nie przypisano spawnPoints: krawędź okręgu wokół środka areny
        float fallbackAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Cos(fallbackAngle) * fallbackArenaRadius, 0f, Mathf.Sin(fallbackAngle) * fallbackArenaRadius);
    }

    private List<ZombieTypeEntry> GetUnlockedZombieTypes(int round)
    {
        List<ZombieTypeEntry> available = new List<ZombieTypeEntry>();

        for (int i = 0; i < zombieTypes.Count; i++)
        {
            ZombieTypeEntry entry = zombieTypes[i];
            if (entry != null && entry.prefab != null && round >= entry.minRound && entry.spawnWeight > 0f)
            {
                available.Add(entry);
            }
        }

        return available;
    }

    private ZombieEnemy PickWeightedRandomPrefab(List<ZombieTypeEntry> available)
    {
        float totalWeight = 0f;
        for (int i = 0; i < available.Count; i++)
            totalWeight += available[i].spawnWeight;

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < available.Count; i++)
        {
            cumulative += available[i].spawnWeight;
            if (roll <= cumulative)
                return available[i].prefab;
        }

        return available[available.Count - 1].prefab;
    }

    /// <summary>
    /// Wywoływane przez ZombieEnemy w momencie śmierci lub autodestrukcji.
    /// </summary>
    public void NotifyZombieDied()
    {
        _activeZombiesAlive = Mathf.Max(0, _activeZombiesAlive - 1);
        ZombiesRemaining = Mathf.Max(0, ZombiesRemaining - 1);
        FPS.Systems.Audio.ArenaAnnouncer.NotifyZombieKilled();
        UpdateHUD();
    }

    private void UpdateHUD()
    {
        if (roundText != null)
            roundText.text = CurrentRound > 0 ? $"Runda: {CurrentRound}" : "Przygotuj się!";

        if (zombiesRemainingText != null)
            zombiesRemainingText.text = $"Pozostało zombie: {ZombiesRemaining}";
    }

    private void PopulateDefaultZombieTypes()
    {
        zombieTypes = new List<ZombieTypeEntry>
        {
            new ZombieTypeEntry
            {
                typeName = "Zwykły Zombie (Runda 1+)",
                minRound = 1,
                spawnWeight = 1.0f
            },
            new ZombieTypeEntry
            {
                typeName = "Biegacz (Runda 2+)",
                minRound = 2,
                spawnWeight = 0.75f
            },
            new ZombieTypeEntry
            {
                typeName = "Tank (Runda 4+)",
                minRound = 4,
                spawnWeight = 0.45f
            },
            new ZombieTypeEntry
            {
                typeName = "Wybuchowy (Runda 6+)",
                minRound = 6,
                spawnWeight = 0.40f
            }
        };
    }
}
