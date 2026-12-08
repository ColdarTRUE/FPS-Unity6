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
    public float timeBetweenWaves = 3f;
    public float spawnInterval = 0.45f;
    public int baseZombiesPerWave = 6;
    public int extraZombiesPerWave = 4;
    [Tooltip("Dodatkowy procent HP za każdą kolejną rundę (np. 0.22 = +22% HP na rundę).")]
    public float hpScalingPerWave = 0.22f;
    [Tooltip("Dodatkowy procent obrażeń za każdą kolejną rundę (np. 0.12 = +12% obrażeń na rundę).")]
    public float damageScalingPerWave = 0.12f;

    [Header("Przerwa przed 5. falą i Skrzynka z bronią")]
    [Tooltip("Przed tą falą uruchamia się długa przerwa (30s) i pojawia się skrzynka na środku areny.")]
    public int crateWaveNumber = 5;
    public float crateWaveBreakDuration = 30f;
    public GameObject weaponCratePrefab;
    public Vector3 crateSpawnPosition = new Vector3(0f, 0.5f, 0f);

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
        StartCoroutine(WaveLoopRoutine());
    }

    private IEnumerator WaveLoopRoutine()
    {
        while (playerStats == null || !playerStats.IsDead)
        {
            int nextRound = CurrentRound + 1;

            bool isCrateBreak = (nextRound == crateWaveNumber);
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
        }
    }

    private void SpawnWeaponCrateAtCenter()
    {
        if (weaponCratePrefab == null)
            return;

        Vector3 pos = crateSpawnPosition;
        if (NavMesh.SamplePosition(pos, out NavMeshHit navHit, 6f, NavMesh.AllAreas))
        {
            // Pivot SupplyCrate.fbx znajduje się dokładnie na spodzie (Y = 0), więc stawiamy bezpośrednio na podłożu
            pos = navHit.position;
        }

        Instantiate(weaponCratePrefab, pos, Quaternion.identity);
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
        if (NavMesh.SamplePosition(targetSpawnPos, out NavMeshHit navHit, 8f, NavMesh.AllAreas))
        {
            targetSpawnPos = navHit.position;
        }

        ZombieEnemy instance = Instantiate(prefab, targetSpawnPos, Quaternion.identity);
        instance.InitializeForWave(hpMultiplier, damageMultiplier, this, playerStats);
    }

    private Vector3 GetRandomSpawnPosition()
    {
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
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        return new Vector3(Mathf.Cos(angle) * fallbackArenaRadius, 0f, Mathf.Sin(angle) * fallbackArenaRadius);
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
        ZombiesRemaining = Mathf.Max(0, ZombiesRemaining - 1);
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
