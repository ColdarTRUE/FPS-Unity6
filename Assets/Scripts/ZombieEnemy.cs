using System.Collections;
using FPS.Systems;
using FPS.Systems.UI;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Skrypt przeciwnika Zombie oparty o NavMeshAgent.
/// Obsługuje pościg za graczem, atak wręcz, wariant wybuchowy (AoE),
/// przyjmowanie obrażeń, nagrodę XP oraz powiadamianie WaveManagera o śmierci.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class ZombieEnemy : MonoBehaviour
{
    [Header("Bazowe Statystyki Zombie")]
    public float maxHealth = 60f;
    public float moveSpeed = 3.2f;
    public float damage = 12f;
    public float xpReward = 20f;

    [Header("Atak Wręcz")]
    public float attackRange = 1.8f;
    public float attackCooldown = 1.0f;

    [Header("Dźwięki Zombie (Głosy i Ataki)")]
    public AudioClip[] voiceClips;
    public AudioClip[] attackClips;
    [Range(0f, 1f)] public float voiceVolume = 0.55f;
    [Range(0f, 1f)] public float attackVolume = 0.78f;

    [Header("Wariant Wybuchowy (Runda 6+)")]
    [Tooltip("Zaznacz dla typu Wybuchowego – eksploduje po zbliżeniu się do gracza.")]
    public bool isExploder = false;
    [Tooltip("Dystans do gracza aktywujący samozniszczenie.")]
    public float explosionTriggerDistance = 2.4f;
    [Tooltip("Czas ostrzeżenia (pulsowanie/pęcznienie + dźwięk) przed detonacją.")]
    public float exploderFuseDuration = 0.65f;
    [Tooltip("Promień rażenia eksplozji obszarowej (AoE).")]
    public float explosionRadius = 4.8f;
    public Color explosionEffectColor = new Color(1f, 0.35f, 0.05f, 0.75f);
    public AudioClip exploderFuseClip;
    public AudioClip explosionClip;
    public AudioClip[] explosionClipVariants;

    [Header("Łupy po śmierci (Deski / Złom / Amunicja)")]
    public GameObject pistolAmmoDropPrefab;
    public GameObject rifleAmmoDropPrefab;
    public GameObject shotgunAmmoDropPrefab;
    public GameObject scrapDropPrefab;
    public GameObject woodPlankDropPrefab;
    [Range(0f, 1f)] public float ammoDropChance = 0.12f;
    [Range(0f, 1f)] public float rifleAmmoDropChance = 0.15f;
    [Range(0f, 1f)] public float shotgunAmmoDropChance = 0.12f;
    [Range(0f, 1f)] public float woodDropChance = 0.28f;
    [Range(0f, 1f)] public float scrapDropChance = 0.22f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    public bool IsDead { get; private set; }
    public bool IsBurning => Time.time < _burnUntilTime;
    public bool IsFrozen => Time.time < _freezeUntilTime;
    public bool IsPoisoned => Time.time < _poisonUntilTime;
    public bool IsStunned => Time.time < _stunUntilTime;
    public bool IsSkillSlowed => Time.time < _skillSlowUntilTime;

    private float _currentHealth;
    private float _currentArmor;
    private float _maxArmor;
    private float _helmetDurability;
    private bool _hasHelmet;
    private bool _hasHealingDeathNova;
    private GameObject _armorVestVisual;
    private GameObject _armorHelmetVisual;

    public float CurrentHealth => _currentHealth;
    public float CurrentArmor => _currentArmor;
    public bool IsHeadshotBlockedByHelmet => _hasHelmet && _helmetDurability > 0f;
    public bool HasHealingDeathNova => _hasHealingDeathNova;
    public GameObject ArmorHelmetVisual => _armorHelmetVisual;
    private float _nextAttackTime;
    private float _nextPathUpdateTime;
    private Vector3 _lastProgressPos;
    private float _stuckTimer;
    private float _bypassAvoidanceUntil;
    private float _slowUntilTime;
    private float _activeSlowMultiplier = 1f;
    private Vector3 _knockbackVelocity;
    private float _knockbackTimeRemaining;
    private Vector3 _lastHitDirection = Vector3.forward;
    private float _lastHitImpulse = 3.2f;

    // Statusy żywiołów (Burn, Freeze/Chill, Poison) i synergie
    private float _burnUntilTime;
    private float _burnDamagePerTick;
    private float _nextBurnTickTime;

    private float _freezeUntilTime;
    private float _freezeSlowMultiplier = 1f;

    private float _poisonUntilTime;
    private float _poisonDamagePerTick;
    private float _nextPoisonTickTime;

    private float _nextBurnPoisonSynergyTime;
    private float _stunUntilTime;
    private bool _wasStunned;
    private float _skillSlowUntilTime;
    private float _skillSlowPercent;
    private bool _isHitFlashing;

    private NavMeshAgent _agent;
    private PlayerStats _playerStats;
    private Transform _playerTransform;
    private WaveManager _waveManager;

    private Renderer[] _renderers;
    private Color[][] _originalSubmeshColors;
    private bool[][] _submeshHasEmission;
    private Color[][] _originalSubmeshEmissions;
    private MaterialPropertyBlock _propBlock;
    private Coroutine _hitFlashCoroutine;
    private ZombieImpactAndGore _impactAndGore;
    private ZombieProceduralAnimator _proceduralAnimator;
    private AudioSource _zombieAudioSource;
    private float _nextVoiceTime;
    private bool _isExploderFusing;
    private static float s_nextGlobalVoiceTime;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _renderers = GetComponentsInChildren<Renderer>();
        _propBlock = new MaterialPropertyBlock();
        _impactAndGore = GetComponent<ZombieImpactAndGore>();
        if (_impactAndGore == null)
            _impactAndGore = gameObject.AddComponent<ZombieImpactAndGore>();

        _proceduralAnimator = GetComponent<ZombieProceduralAnimator>();

        _zombieAudioSource = GetComponent<AudioSource>();
        if (_zombieAudioSource == null)
        {
            _zombieAudioSource = gameObject.AddComponent<AudioSource>();
            _zombieAudioSource.playOnAwake = false;
            _zombieAudioSource.spatialBlend = 1f;
            _zombieAudioSource.minDistance = 2.5f;
            _zombieAudioSource.maxDistance = 24f;
            _zombieAudioSource.rolloffMode = AudioRolloffMode.Linear;
        }
        _nextVoiceTime = Time.time + UnityEngine.Random.Range(2.5f, 8.5f);

        // Zapamiętujemy oryginalne kolory i emisję OSOBNO dla każdego submesha (np. ręce + koszula, głowa + świecące oczy)
        _originalSubmeshColors = new Color[_renderers.Length][];
        _submeshHasEmission = new bool[_renderers.Length][];
        _originalSubmeshEmissions = new Color[_renderers.Length][];

        for (int i = 0; i < _renderers.Length; i++)
        {
            Material[] mats = _renderers[i].sharedMaterials;
            int count = mats != null ? mats.Length : 0;
            _originalSubmeshColors[i] = new Color[count];
            _submeshHasEmission[i] = new bool[count];
            _originalSubmeshEmissions[i] = new Color[count];

            for (int m = 0; m < count; m++)
            {
                Material mat = mats[m];
                if (mat != null)
                {
                    if (mat.HasProperty(BaseColorId))
                        _originalSubmeshColors[i][m] = mat.GetColor(BaseColorId);
                    else if (mat.HasProperty(LegacyColorId))
                        _originalSubmeshColors[i][m] = mat.GetColor(LegacyColorId);
                    else
                        _originalSubmeshColors[i][m] = Color.white;

                    if (mat.HasProperty(EmissionColorId) && mat.IsKeywordEnabled("_EMISSION"))
                    {
                        _submeshHasEmission[i][m] = true;
                        _originalSubmeshEmissions[i][m] = mat.GetColor(EmissionColorId);
                    }
                }
                else
                {
                    _originalSubmeshColors[i][m] = Color.white;
                }
            }
        }

        _currentHealth = maxHealth;
    }

    private void Start()
    {
        if (_playerStats == null)
            _playerStats = FindAnyObjectByType<PlayerStats>();

        if (_playerStats != null)
            _playerTransform = _playerStats.transform;
        else
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                _playerTransform = playerObj.transform;
        }

        ConfigureAgent();
        IgnorePlayerCharacterCollision();
    }

    /// <summary>
    /// Inicjalizuje statystyki zombie przeskalowane przez aktualny numer rundy.
    /// </summary>
    public void InitializeForWave(float hpMultiplier, float damageMultiplier, WaveManager waveManager, PlayerStats player)
    {
        _waveManager = waveManager;
        if (player != null)
        {
            _playerStats = player;
            _playerTransform = player.transform;
        }

        maxHealth *= hpMultiplier;
        _currentHealth = maxHealth;
        damage *= damageMultiplier;

        ApplyActiveRoundModifiers();

        ConfigureAgent();
        IgnorePlayerCharacterCollision();
    }

    public void ApplyActiveRoundModifiers()
    {
        var mgr = FPS.Systems.Waves.RoundModifierManager.Instance;
        if (mgr == null)
            return;

        if (FPS.Systems.Waves.RoundModifierManager.IsModifierActive(FPS.Systems.Waves.RoundModifierType.AdrenalineRush))
            moveSpeed *= mgr.adrenalineSpeedMultiplier;

        if (FPS.Systems.Waves.RoundModifierManager.IsModifierActive(FPS.Systems.Waves.RoundModifierType.SavageClaws))
            damage *= mgr.savageClawsDamageMultiplier;

        if (FPS.Systems.Waves.RoundModifierManager.IsModifierActive(FPS.Systems.Waves.RoundModifierType.ArmoredVestsAndHelmets))
            EquipRoundArmorAndHelmet(maxHealth * mgr.armorPoolRatio);

        if (FPS.Systems.Waves.RoundModifierManager.IsModifierActive(FPS.Systems.Waves.RoundModifierType.HealingDeathNova))
            _hasHealingDeathNova = true;
    }

    public void EquipRoundArmorAndHelmet(float armorPool)
    {
        _maxArmor = Mathf.Max(10f, armorPool);
        _currentArmor = _maxArmor;
        _helmetDurability = Mathf.Max(12f, _maxArmor * 0.65f);
        _hasHelmet = true;
        AttachArmorVisuals();
    }

    private void AttachArmorVisuals()
    {
        if (_armorVestVisual != null || _armorHelmetVisual != null)
            return;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");
        Material armorMat = new Material(urpLit);
        armorMat.SetColor("_BaseColor", new Color(0.18f, 0.24f, 0.34f, 1f));
        armorMat.SetFloat("_Metallic", 0.55f);
        armorMat.SetFloat("_Smoothness", 0.42f);

        Material helmetMat = new Material(urpLit);
        helmetMat.SetColor("_BaseColor", new Color(0.20f, 0.26f, 0.22f, 1f));
        helmetMat.SetFloat("_Metallic", 0.45f);
        helmetMat.SetFloat("_Smoothness", 0.38f);

        Transform headT = null;
        Transform torsoT = null;
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (headT == null && n.Contains("head")) headT = t;
            if (torsoT == null && (n.Contains("torso") || n.Contains("chest") || n.Contains("spine"))) torsoT = t;
        }

        // Kamizelka kuloodporna (płyta taktyczna dopasowana do tułowia)
        _armorVestVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _armorVestVisual.name = "Mod_ArmorVest";
        Destroy(_armorVestVisual.GetComponent<Collider>());
        _armorVestVisual.GetComponent<MeshRenderer>().sharedMaterial = armorMat;
        if (torsoT != null)
        {
            _armorVestVisual.transform.SetParent(torsoT, false);
            _armorVestVisual.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _armorVestVisual.transform.localScale = new Vector3(0.56f, 0.54f, 0.36f);
        }
        else
        {
            _armorVestVisual.transform.SetParent(transform, false);
            _armorVestVisual.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            _armorVestVisual.transform.localScale = new Vector3(0.56f, 0.54f, 0.36f);
        }

        // Prawdziwy wieloelementowy model 3D hełmu taktycznego FAST/PASGT dopasowany dokładnie do bounds głowy zombie
        _armorHelmetVisual = new GameObject("Mod_ArmorHelmet", typeof(MeshFilter), typeof(MeshRenderer));
        _armorHelmetVisual.GetComponent<MeshFilter>().sharedMesh = FPS.Systems.Enemies.ZombieTacticalHelmetMesh.GetHelmetMesh();
        _armorHelmetVisual.GetComponent<MeshRenderer>().sharedMaterial = helmetMat;
        if (headT != null)
        {
            _armorHelmetVisual.transform.SetParent(headT, false);
            MeshFilter headMf = headT.GetComponent<MeshFilter>();
            if (headMf != null && headMf.sharedMesh != null)
            {
                Bounds hb = headMf.sharedMesh.bounds;
                // Osadzamy nisko i pewnie na linii brwi/skroni każdego typu zombie (bez lewitowania i z odkrytą twarzą)
                _armorHelmetVisual.transform.localPosition = new Vector3(
                    hb.center.x,
                    hb.center.y + hb.extents.y * 0.04f,
                    hb.center.z - hb.extents.z * 0.04f
                );
                _armorHelmetVisual.transform.localRotation = Quaternion.identity;
                _armorHelmetVisual.transform.localScale = new Vector3(
                    (hb.extents.x * 1.14f) / 0.255f,
                    (hb.extents.y * 1.02f) / 0.235f,
                    (hb.extents.z * 1.15f) / 0.275f
                );
            }
            else
            {
                _armorHelmetVisual.transform.localPosition = new Vector3(0f, 0.18f, 0.03f);
                _armorHelmetVisual.transform.localRotation = Quaternion.identity;
                _armorHelmetVisual.transform.localScale = new Vector3(0.65f, 0.70f, 0.65f);
            }
        }
        else
        {
            _armorHelmetVisual.transform.SetParent(transform, false);
            _armorHelmetVisual.transform.localPosition = new Vector3(0f, 1.68f, 0.10f);
            _armorHelmetVisual.transform.localRotation = Quaternion.identity;
            _armorHelmetVisual.transform.localScale = new Vector3(0.65f, 0.70f, 0.65f);
        }
    }

    public void OnArmorOrHelmetHit(Vector3 hitPoint, Vector3 hitNormal, bool isHelmet)
    {
        Color sparkCol = isHelmet ? new Color(0.55f, 0.85f, 1.0f, 1f) : new Color(1.0f, 0.82f, 0.38f, 1f);
        FPS.Systems.Enemies.ZombieShieldBlock.SpawnMetallicSparks(hitPoint, hitNormal, sparkCol);
        FPS.Systems.Enemies.ZombieShieldBlock.PlayMetallicRicochet(hitPoint, 0.55f);

        if (isHelmet && _hasHelmet && _helmetDurability > 0f)
        {
            _helmetDurability -= 18f;
            if (_helmetDurability <= 0f)
                DestroyHelmetWithVfx(-hitNormal, showPopup: true);
        }
    }

    public void DestroyHelmetWithVfx(Vector3 hitDirection, bool showPopup)
    {
        if (!_hasHelmet && _armorHelmetVisual == null)
            return;

        _hasHelmet = false;
        _helmetDurability = 0f;

        if (_armorHelmetVisual != null)
        {
            Vector3 fxPos = _armorHelmetVisual.transform.position;
            Vector3 fxNormal = hitDirection.sqrMagnitude > 0.01f ? -hitDirection.normalized : Vector3.up;

            // Hełm ulega natychmiastowemu zniszczeniu z VFX rozpadnięcia/iskier (bez spadania jako luźny obiekt na ziemię)
            Destroy(_armorHelmetVisual);
            _armorHelmetVisual = null;

            FPS.Systems.Enemies.ZombieShieldBlock.SpawnMetallicSparks(fxPos, fxNormal, new Color(0.55f, 0.88f, 1.0f, 1f));
            FPS.Systems.Enemies.ZombieShieldBlock.SpawnMetallicSparks(fxPos, Vector3.up, new Color(0.95f, 0.80f, 0.35f, 1f));
            FPS.Systems.Enemies.ZombieShieldBlock.PlayMetallicRicochet(fxPos, 0.75f);

            if (showPopup)
            {
                FPS.Systems.UI.DamageNumberPopup.SpawnLabel(
                    fxPos + Vector3.up * 0.25f,
                    "HEŁM ZNISZCZONY!",
                    new Color(0.45f, 0.90f, 1.0f, 1f),
                    1.15f
                );
            }
        }
    }

    public void HealFromNova(float healAmount)
    {
        if (IsDead || healAmount <= 0f)
            return;

        float before = _currentHealth;
        _currentHealth = Mathf.Min(maxHealth, _currentHealth + healAmount);
        float gained = _currentHealth - before;
        if (gained > 0.5f)
        {
            FPS.Systems.UI.DamageNumberPopup.SpawnLabel(
                transform.position + Vector3.up * 1.9f,
                $"+{Mathf.RoundToInt(gained)} HP",
                new Color(0.28f, 1.0f, 0.48f, 1f),
                1.05f
            );
            SpawnSingleHealPulseVfx(transform.position + Vector3.up * 1.1f);
        }
    }

    private void IgnorePlayerCharacterCollision()
    {
        if (_playerTransform == null)
            return;

        CharacterController playerController = _playerTransform.GetComponent<CharacterController>();
        if (playerController == null)
            playerController = _playerTransform.GetComponentInParent<CharacterController>();

        if (playerController == null)
            return;

        Collider[] myColliders = GetComponentsInChildren<Collider>();
        for (int i = 0; i < myColliders.Length; i++)
        {
            if (myColliders[i] != null && !myColliders[i].isTrigger)
            {
                Physics.IgnoreCollision(myColliders[i], playerController, true);
            }
        }
    }

    private void ConfigureAgent()
    {
        if (_agent == null)
            return;

        _agent.speed = moveSpeed;
        float desiredStop = isExploder ? explosionTriggerDistance * 0.75f : attackRange * 0.75f;
        _agent.stoppingDistance = Mathf.Max(0.5f, desiredStop);

        // Anty-klinowanie hordy: zróżnicowany priorytet unikania, mniejszy promień kolizji agenta i brak hamowania na zakrętach
        _agent.avoidancePriority = UnityEngine.Random.Range(25, 76);
        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        _agent.radius = Mathf.Clamp(_agent.radius, 0.28f, 0.38f);
        _agent.autoBraking = false;
        _agent.autoRepath = true;
        _agent.angularSpeed = Mathf.Max(_agent.angularSpeed, 360f);
        _agent.acceleration = Mathf.Max(_agent.acceleration, 18f);
        _lastProgressPos = transform.position;
        _stuckTimer = 0f;
    }

    private void Update()
    {
        if (IsDead || _playerTransform == null || (_playerStats != null && _playerStats.IsDead))
            return;

        UpdateTrapImpactEffects();
        UpdateStatusEffects();

        // Ogłuszony zombie zatrzymuje ruch oraz atak do czasu wygaśnięcia ogłuszenia
        if (IsStunned)
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = true;
            return;
        }
        else if (_wasStunned)
        {
            _wasStunned = false;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = false;
            RefreshStatusTint();
        }

        // Odświeżanie ścieżki NavMesh co 0.15s odciąża CPU przy dużej liczbie zombie
        if (Time.time >= _nextPathUpdateTime && _agent != null && _agent.isOnNavMesh)
        {
            _nextPathUpdateTime = Time.time + 0.15f;
            _agent.SetDestination(_playerTransform.position);
        }

        // Wykrywanie i rozbijanie zaklinowania w grupie / na krawędzi przeszkody
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
        {
            if (_bypassAvoidanceUntil > 0f && Time.time >= _bypassAvoidanceUntil)
            {
                _bypassAvoidanceUntil = 0f;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            }

            float distToTarget = Vector3.Distance(transform.position, _playerTransform.position);
            if (distToTarget > attackRange + 0.65f)
            {
                if (Vector3.SqrMagnitude(transform.position - _lastProgressPos) < 0.09f)
                {
                    _stuckTimer += Time.deltaTime;
                    if (_stuckTimer >= 1.05f)
                    {
                        _stuckTimer = 0f;
                        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                        _bypassAvoidanceUntil = Time.time + 0.65f;

                        Vector3 toPlayer = (_playerTransform.position - transform.position);
                        toPlayer.y = 0f;
                        Vector3 side = Vector3.Cross(Vector3.up, toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward);
                        Vector3 flankPos = transform.position + side * (UnityEngine.Random.value < 0.5f ? 1.8f : -1.8f) + toPlayer.normalized * 1.4f;
                        if (NavMesh.SamplePosition(flankPos, out NavMeshHit flankHit, 3.5f, NavMesh.AllAreas))
                            _agent.SetDestination(flankHit.position);
                        else
                            _agent.SetDestination(_playerTransform.position);
                    }
                }
                else
                {
                    _lastProgressPos = transform.position;
                    _stuckTimer = 0f;
                }
            }
            else
            {
                _lastProgressPos = transform.position;
                _stuckTimer = 0f;
            }
        }

        // Sprawdzamy dystans w płaszczyźnie poziomej / 3D do gracza
        float distanceToPlayer = Vector3.Distance(transform.position, _playerTransform.position);

        // Okresowe gardłowe głosy zombie podczas patrolu / pościgu (z globalnym limitem, by nie tworzyły hałasu)
        if (!_isExploderFusing && voiceClips != null && voiceClips.Length > 0 && distanceToPlayer <= 20f
            && Time.time >= _nextVoiceTime && Time.time >= s_nextGlobalVoiceTime)
        {
            AudioClip vc = PickRandomClip(voiceClips, null);
            if (vc != null && _zombieAudioSource != null)
            {
                _zombieAudioSource.pitch = UnityEngine.Random.Range(0.84f, 1.12f);
                _zombieAudioSource.PlayOneShot(vc, voiceVolume);
                s_nextGlobalVoiceTime = Time.time + UnityEngine.Random.Range(1.2f, 2.6f);
            }
            _nextVoiceTime = Time.time + UnityEngine.Random.Range(5.0f, 11.5f);
        }

        if (isExploder)
        {
            if (!_isExploderFusing && distanceToPlayer <= explosionTriggerDistance)
            {
                StartCoroutine(ExploderFuseRoutine());
            }
        }
        else
        {
            if (distanceToPlayer <= attackRange && Time.time >= _nextAttackTime)
            {
                float effectiveCooldown = IsFrozen ? attackCooldown / Mathf.Clamp(_freezeSlowMultiplier, 0.25f, 1f) : attackCooldown;
                _nextAttackTime = Time.time + effectiveCooldown;
                if (_proceduralAnimator != null)
                    _proceduralAnimator.TriggerAttackAnimation();

                AudioClip ac = PickRandomClip(attackClips, null);
                if (ac != null && _zombieAudioSource != null)
                {
                    _zombieAudioSource.pitch = UnityEngine.Random.Range(0.90f, 1.12f);
                    _zombieAudioSource.PlayOneShot(ac, attackVolume);
                }

                if (_playerStats != null)
                    _playerStats.TakeDamage(damage);
            }
        }
    }

    /// <summary>
    /// Zadaje obrażenia zombie (wersja z kierunkiem i punktem trafienia dla wgnieceń, krwi i odrywania kończyn).
    /// </summary>
    public bool TakeDamage(
        float amount,
        Vector3 hitPoint,
        Vector3 hitDirection,
        bool isHeadshot,
        bool isMelee,
        bool allowBlood = true,
        bool allowDismemberment = true,
        bool isBluntImpact = false)
    {
        if (IsDead || amount <= 0f)
            return false;

        // Pancerz / kamizelka pochłania część obrażeń zanim przebiją się do HP
        float effectiveDamage = amount;
        if (_currentArmor > 0f)
        {
            float absorbRatio = FPS.Systems.Waves.RoundModifierManager.Instance != null
                ? FPS.Systems.Waves.RoundModifierManager.Instance.armorAbsorption
                : 0.65f;
            float absorbed = Mathf.Min(_currentArmor, amount * absorbRatio);
            _currentArmor = Mathf.Max(0f, _currentArmor - absorbed);
            effectiveDamage = Mathf.Max(1f, amount - absorbed);

            OnArmorOrHelmetHit(hitPoint, -hitDirection, isHeadshot);
            if (_currentArmor <= 0f)
            {
                if (_armorVestVisual != null) _armorVestVisual.SetActive(false);
                if (_hasHelmet) DestroyHelmetWithVfx(hitDirection, showPopup: true);
            }
        }

        bool willKill = (_currentHealth - effectiveDamage) <= 0f;
        _lastHitDirection = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : -transform.forward;
        _lastHitImpulse = isMelee ? 3.8f : (isHeadshot ? 4.4f : 3.0f);

        if (_impactAndGore != null)
        {
            _impactAndGore.OnZombieHit(hitPoint, hitDirection, isHeadshot, isMelee, willKill, allowBlood, allowDismemberment, isBluntImpact);
        }

        return TakeDamage(effectiveDamage);
    }

    /// <summary>
    /// Zadaje obrażenia zombie. Zwraca true, jeśli ten strzał zabił przeciwnika (używane przez Lifesteal).
    /// </summary>
    public bool TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f)
            return false;

        _currentHealth -= amount;

        if (_currentHealth <= 0f)
        {
            if (isExploder)
                TriggerExplosionAndDie(killedByPlayer: true);
            else
                Die(killedByPlayer: true);

            return true;
        }

        if (gameObject.activeInHierarchy)
        {
            if (_hitFlashCoroutine != null)
                StopCoroutine(_hitFlashCoroutine);
            _hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        return false;
    }

    /// <summary>
    /// Aplikuje efekt spowolnienia i lekkiego odrzutu po trafieniu przez pułapkę podłogową.
    /// </summary>
    public void ApplyTrapImpact(float slowMultiplier, float slowDuration, Vector3 knockbackDisplacement)
    {
        if (IsDead)
            return;

        _activeSlowMultiplier = Mathf.Clamp(slowMultiplier, 0.1f, 1f);
        _slowUntilTime = Mathf.Max(_slowUntilTime, Time.time + Mathf.Max(0.05f, slowDuration));

        if (_agent != null && _agent.enabled)
            _agent.speed = GetEffectiveMoveSpeed();

        if (knockbackDisplacement.sqrMagnitude > 0.0001f)
        {
            const float knockbackDuration = 0.12f;
            _knockbackVelocity = knockbackDisplacement / knockbackDuration;
            _knockbackTimeRemaining = knockbackDuration;
        }
    }

    public void ApplyBurn(float damagePerTick, float duration)
    {
        if (IsDead || damagePerTick <= 0f || duration <= 0f)
            return;

        bool wasBurning = IsBurning;
        _burnDamagePerTick = Mathf.Max(_burnDamagePerTick, damagePerTick);
        _burnUntilTime = Mathf.Max(_burnUntilTime, Time.time + duration);
        if (!wasBurning)
            _nextBurnTickTime = Time.time + 0.5f;

        RefreshStatusTint();
    }

    public void ApplyFreeze(float slowMultiplier, float duration)
    {
        if (IsDead || duration <= 0f)
            return;

        _freezeSlowMultiplier = Mathf.Clamp(slowMultiplier, 0.25f, 0.9f);
        _freezeUntilTime = Mathf.Max(_freezeUntilTime, Time.time + duration);

        if (_agent != null && _agent.enabled)
            _agent.speed = GetEffectiveMoveSpeed();

        RefreshStatusTint();
    }

    public void ApplyPoison(float damagePerTick, float duration)
    {
        if (IsDead || damagePerTick <= 0f || duration <= 0f)
            return;

        bool wasPoisoned = IsPoisoned;
        _poisonDamagePerTick = Mathf.Max(_poisonDamagePerTick, damagePerTick);
        _poisonUntilTime = Mathf.Max(_poisonUntilTime, Time.time + duration);
        if (!wasPoisoned)
            _nextPoisonTickTime = Time.time + 0.5f;

        RefreshStatusTint();
    }

    public void ApplyStun(float duration)
    {
        if (IsDead || duration <= 0f)
            return;

        _stunUntilTime = Mathf.Max(_stunUntilTime, Time.time + duration);
        _wasStunned = true;

        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.isStopped = true;

        DamageNumberPopup.SpawnLabel(
            transform.position + Vector3.up * 2.15f,
            "OGŁUSZONY!",
            new Color(1f, 0.92f, 0.2f, 1f),
            1.15f
        );

        RefreshStatusTint();
    }

    /// <summary>
    /// Aplikuje spowolnienie z Drzewka Umiejętności (maksymalnie do 25%), bez kumulowania w nieskończoność
    /// i z czystym przywróceniem bazowej prędkości po wygaśnięciu.
    /// </summary>
    public void ApplySkillSlow(float slowPercent, float duration)
    {
        if (IsDead || slowPercent <= 0f || duration <= 0f)
            return;

        _skillSlowPercent = Mathf.Clamp(Mathf.Max(_skillSlowPercent, slowPercent), 0f, 0.25f);
        _skillSlowUntilTime = Mathf.Max(_skillSlowUntilTime, Time.time + duration);

        if (_agent != null && _agent.enabled)
            _agent.speed = GetEffectiveMoveSpeed();
    }

    private float GetEffectiveMoveSpeed()
    {
        float mult = 1f;
        if (Time.time < _slowUntilTime)
            mult = Mathf.Min(mult, _activeSlowMultiplier);
        if (IsFrozen)
            mult = Mathf.Min(mult, _freezeSlowMultiplier);
        if (IsSkillSlowed)
            mult = Mathf.Min(mult, 1f - Mathf.Clamp(_skillSlowPercent, 0f, 0.25f));

        return moveSpeed * Mathf.Clamp(mult, 0.2f, 1f);
    }

    private void UpdateStatusEffects()
    {
        bool anyChanged = false;

        // 1. Podpalenie (Burn) — co 0.5 s
        if (IsBurning && Time.time >= _nextBurnTickTime)
        {
            _nextBurnTickTime = Time.time + 0.5f;
            DamageNumberPopup.Spawn(transform.position + Vector3.up * 1.75f, _burnDamagePerTick, new Color(1f, 0.35f, 0.1f, 1f));
            TakeDamage(_burnDamagePerTick);
            if (IsDead) return;
        }
        else if (!IsBurning && _burnDamagePerTick > 0f)
        {
            _burnDamagePerTick = 0f;
            anyChanged = true;
        }

        // 2. Zatrucie (Poison) — co 0.5 s
        if (IsPoisoned && Time.time >= _nextPoisonTickTime)
        {
            _nextPoisonTickTime = Time.time + 0.5f;
            DamageNumberPopup.Spawn(transform.position + Vector3.up * 1.55f, _poisonDamagePerTick, new Color(0.25f, 0.95f, 0.3f, 1f));
            TakeDamage(_poisonDamagePerTick);
            if (IsDead) return;
        }
        else if (!IsPoisoned && _poisonDamagePerTick > 0f)
        {
            _poisonDamagePerTick = 0f;
            anyChanged = true;
        }

        // 3. Synergia Podpalenie + Zatrucie (Spalenie Toksyn): bonusowy krytyczny tick co 1.0 s
        if (IsBurning && IsPoisoned && Time.time >= _nextBurnPoisonSynergyTime)
        {
            _nextBurnPoisonSynergyTime = Time.time + 1.0f;
            const float synergyDamage = 25f;
            DamageNumberPopup.SpawnLabel(
                transform.position + Vector3.up * 2.05f,
                $"{Mathf.RoundToInt(synergyDamage)}! SYNERGIA",
                new Color(1f, 0.2f, 0.85f, 1f),
                1.3f
            );
            TakeDamage(synergyDamage);
            if (IsDead) return;
        }

        // 4. Wygaśnięcie Zamrożenia (Freeze)
        if (!IsFrozen && _freezeSlowMultiplier < 0.999f)
        {
            _freezeSlowMultiplier = 1f;
            if (_agent != null && _agent.enabled)
                _agent.speed = GetEffectiveMoveSpeed();
            anyChanged = true;
        }

        // 5. Wygaśnięcie Spowolnienia z Drzewka Umiejętności
        if (!IsSkillSlowed && _skillSlowPercent > 0f)
        {
            _skillSlowPercent = 0f;
            if (_agent != null && _agent.enabled)
                _agent.speed = GetEffectiveMoveSpeed();
        }

        if (anyChanged)
            RefreshStatusTint();
    }

    private void UpdateTrapImpactEffects()
    {
        if (_agent == null || !_agent.enabled)
            return;

        // Przywracanie prędkości po wygaśnięciu spowolnienia z pułapki
        if (_activeSlowMultiplier < 0.999f && Time.time >= _slowUntilTime)
        {
            _activeSlowMultiplier = 1f;
            _agent.speed = GetEffectiveMoveSpeed();
        }

        // Płynny, krótki odrzut bezpieczny dla NavMeshAgent
        if (_knockbackTimeRemaining > 0f && _agent.isOnNavMesh)
        {
            float dt = Mathf.Min(Time.deltaTime, _knockbackTimeRemaining);
            _agent.Move(_knockbackVelocity * dt);
            _knockbackTimeRemaining -= dt;
        }
    }

    private IEnumerator ExploderFuseRoutine()
    {
        _isExploderFusing = true;

        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.isStopped = true;

        if (exploderFuseClip != null)
            AudioSource.PlayClipAtPoint(exploderFuseClip, transform.position + Vector3.up * 1.1f, 0.9f);

        float dur = Mathf.Max(0.2f, exploderFuseDuration);
        float elapsed = 0f;
        while (elapsed < dur && !IsDead)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            if (_proceduralAnimator != null)
                _proceduralAnimator.SetExploderFuseProgress(t);

            // Ostrzegawcze pulsowanie na pomarańczowo-czerwono przed detonacją
            bool flash = Mathf.Sin(elapsed * 40f) > 0f;
            if (flash)
                SetRenderersColor(new Color(1f, 0.35f, 0.08f, 1f));
            else
                RestoreRenderersColor();

            yield return null;
        }

        if (!IsDead)
            TriggerExplosionAndDie(killedByPlayer: false);
    }

    private void TriggerExplosionAndDie(bool killedByPlayer)
    {
        if (IsDead)
            return;

        IsDead = true;

        // Obrażenia obszarowe (AoE) + bezpieczny krótki odrzut dla gracza w promieniu wybuchu
        if (_playerTransform != null && _playerStats != null && !_playerStats.IsDead)
        {
            float dist = Vector3.Distance(transform.position, _playerTransform.position);
            if (dist <= explosionRadius)
            {
                _playerStats.TakeDamage(damage);
                CharacterController cc = _playerTransform.GetComponent<CharacterController>();
                if (cc != null && cc.enabled)
                {
                    Vector3 pushDir = (_playerTransform.position - transform.position);
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude > 0.001f)
                        cc.Move(pushDir.normalized * Mathf.Lerp(1.6f, 0.4f, dist / explosionRadius));
                }
            }
        }

        AudioClip boomClip = PickRandomClip(explosionClipVariants, explosionClip);
        if (boomClip != null)
        {
            GameObject sfxObj = new GameObject("ExplosionAudioOneShot");
            sfxObj.transform.position = transform.position + Vector3.up * 1.0f;
            AudioSource src = sfxObj.AddComponent<AudioSource>();
            src.clip = boomClip;
            src.volume = 1.0f;
            src.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            src.spatialBlend = 0.8f;
            src.minDistance = 4f;
            src.maxDistance = 35f;
            src.Play();
            Destroy(sfxObj, boomClip.length + 0.15f);
        }

        SpawnExplosionVisual();
        FinalizeDeath(killedByPlayer);
    }

    private static AudioClip PickRandomClip(AudioClip[] variants, AudioClip fallback)
    {
        if (variants != null && variants.Length > 0)
        {
            int idx = UnityEngine.Random.Range(0, variants.Length);
            if (variants[idx] != null)
                return variants[idx];

            for (int i = 0; i < variants.Length; i++)
            {
                if (variants[i] != null)
                    return variants[i];
            }
        }
        return fallback;
    }

    private void Die(bool killedByPlayer)
    {
        if (IsDead)
            return;

        IsDead = true;
        FinalizeDeath(killedByPlayer);
    }

    private void FinalizeDeath(bool killedByPlayer)
    {
        if (_agent != null && _agent.enabled)
            _agent.enabled = false;

        // Natychmiastowe wyrejestrowanie martwego zombie z licznika fali (zanim odpalimy dropy i ragdoll)
        if (_waveManager != null)
            _waveManager.NotifyZombieDied();

        // Zniszczenie hełmu przy śmierci zombie (bez spadania na ziemię jako luźny obiekt)
        if (_armorHelmetVisual != null)
            DestroyHelmetWithVfx(_lastHitDirection, showPopup: false);

        if (_hasHealingDeathNova)
            TriggerHealingDeathNova();

        if (killedByPlayer && _playerStats != null)
            _playerStats.AddXP(xpReward);

        if (killedByPlayer)
        {
            try
            {
                TrySpawnLootDrop();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ZombieEnemy] Błąd spawnu dropu: {ex.Message}");
            }
        }

        if (isExploder)
        {
            Destroy(gameObject);
        }
        else
        {
            // Aktywujemy fizyczny ragdoll, który wywraca się z impulsem i po 3s płynnie wsiąka w podłoże
            ZombieRagdollCorpse.ConvertToRagdoll(gameObject, _lastHitDirection, _lastHitImpulse, 3.0f, 1.4f);
        }
    }

    private void TriggerHealingDeathNova()
    {
        float radius = FPS.Systems.Waves.RoundModifierManager.Instance != null
            ? FPS.Systems.Waves.RoundModifierManager.Instance.healingNovaRadius
            : 5.0f;
        float healPct = FPS.Systems.Waves.RoundModifierManager.Instance != null
            ? FPS.Systems.Waves.RoundModifierManager.Instance.healingNovaPercent
            : 0.22f;
        int maxTargets = FPS.Systems.Waves.RoundModifierManager.Instance != null
            ? FPS.Systems.Waves.RoundModifierManager.Instance.healingNovaMaxTargets
            : 4;

        Vector3 center = transform.position + Vector3.up * 0.9f;
        SpawnHealingNovaVfx(center, radius);

        Collider[] nearby = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
        System.Collections.Generic.HashSet<ZombieEnemy> healedSet = new System.Collections.Generic.HashSet<ZombieEnemy>();
        for (int i = 0; i < nearby.Length && healedSet.Count < maxTargets; i++)
        {
            ZombieEnemy other = nearby[i].GetComponentInParent<ZombieEnemy>();
            if (other != null && other != this && !other.IsDead && healedSet.Add(other))
            {
                other.HealFromNova(other.maxHealth * healPct);
            }
        }
    }

    private static void SpawnHealingNovaVfx(Vector3 center, float radius)
    {
        GameObject fx = new GameObject("HealingDeathNovaVFX");
        fx.transform.position = center;

        Color healGreen = new Color(0.22f, 0.98f, 0.45f, 1f);

        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.5f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.1f, radius * 1.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startColor = healGreen;
        main.gravityModifier = -0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.enabled = true;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        ParticleSystemRenderer psr = fx.GetComponent<ParticleSystemRenderer>();
        Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpPart == null) urpPart = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpPart != null)
        {
            Material mat = new Material(urpPart);
            mat.SetColor("_BaseColor", healGreen);
            psr.sharedMaterial = mat;
        }

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "HealingWaveRing";
        Destroy(ring.GetComponent<Collider>());
        ring.transform.SetParent(fx.transform, false);
        ring.transform.localPosition = new Vector3(0f, -0.55f, 0f);
        ring.transform.localScale = new Vector3(0.6f, 0.06f, 0.6f);
        if (urpPart != null)
        {
            Material ringMat = new Material(urpPart);
            ringMat.SetColor("_BaseColor", new Color(0.25f, 1.0f, 0.48f, 0.65f));
            ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
        }
        ring.AddComponent<HealingRingExpander>().Init(radius * 2f, 0.55f);

        Light light = fx.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = healGreen;
        light.intensity = 5.5f;
        light.range = radius * 1.3f;
        light.shadows = LightShadows.None;

        ps.Play();
        Destroy(fx, 1.2f);
    }

    private static void SpawnSingleHealPulseVfx(Vector3 pos)
    {
        GameObject fx = new GameObject("ZombieHealedPulse");
        fx.transform.position = pos;
        ParticleSystem ps = fx.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
        main.startColor = new Color(0.35f, 1.0f, 0.55f, 1f);
        main.gravityModifier = -0.6f;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.enabled = true;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

        ParticleSystemRenderer psr = fx.GetComponent<ParticleSystemRenderer>();
        Shader urpPart = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpPart != null)
        {
            Material mat = new Material(urpPart);
            mat.SetColor("_BaseColor", new Color(0.35f, 1.0f, 0.55f, 1f));
            psr.sharedMaterial = mat;
        }
        ps.Play();
        Destroy(fx, 0.9f);
    }

    private sealed class HealingRingExpander : MonoBehaviour
    {
        private float _targetDiameter;
        private float _duration;
        private float _t;

        public void Init(float targetDiameter, float duration)
        {
            _targetDiameter = targetDiameter;
            _duration = Mathf.Max(0.1f, duration);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _duration);
            float d = Mathf.Lerp(0.6f, _targetDiameter, 1f - (1f - u) * (1f - u));
            transform.localScale = new Vector3(d, Mathf.Lerp(0.12f, 0.02f, u), d);
            if (u >= 1f) Destroy(gameObject);
        }
    }

    private void TrySpawnLootDrop()
    {
        float roll = UnityEngine.Random.value;
        Vector3 dropPos = transform.position + Vector3.up * 0.5f;

        WeaponHotbarController hotbar = FindAnyObjectByType<WeaponHotbarController>();
        bool rifleUnlocked = hotbar != null && hotbar.IsRifleUnlocked;

        float cursor = 0f;
        if (rifleUnlocked && rifleAmmoDropChance > 0f)
        {
            cursor += rifleAmmoDropChance;
            if (roll < cursor)
            {
                SpawnRifleAmmoDrop(dropPos);
                return;
            }
        }

        if (shotgunAmmoDropPrefab != null && shotgunAmmoDropChance > 0f)
        {
            cursor += shotgunAmmoDropChance;
            if (roll < cursor)
            {
                Instantiate(shotgunAmmoDropPrefab, dropPos, Quaternion.identity);
                return;
            }
        }

        if (pistolAmmoDropPrefab != null)
        {
            cursor += ammoDropChance;
            if (roll < cursor)
            {
                Instantiate(pistolAmmoDropPrefab, dropPos, Quaternion.identity);
                return;
            }
        }

        if (woodPlankDropPrefab != null)
        {
            cursor += woodDropChance;
            if (roll < cursor)
            {
                Instantiate(woodPlankDropPrefab, dropPos, Quaternion.identity);
                return;
            }
        }

        if (scrapDropPrefab != null)
        {
            cursor += scrapDropChance;
            if (roll < cursor)
            {
                Instantiate(scrapDropPrefab, dropPos, Quaternion.identity);
            }
        }
    }

    private void SpawnRifleAmmoDrop(Vector3 dropPos)
    {
        if (rifleAmmoDropPrefab != null)
        {
            Instantiate(rifleAmmoDropPrefab, dropPos, Quaternion.identity);
            return;
        }

        // Fallback: tworzymy pickup amunicji karabinowej z modelem 3D (NAJPIERW SphereCollider przed AmmoPickup!)
        GameObject obj = new GameObject("Pickup_RifleAmmo_Drop");
        obj.transform.position = new Vector3(dropPos.x, 0.04f, dropPos.z);
        SphereCollider sc = obj.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.45f;

        AmmoPickup ap = obj.AddComponent<AmmoPickup>();
        if (ap != null)
        {
            ap.ammoType = AmmoType.Rifle;
            ap.displayName = "Amunicja (Karabin)";
            ap.baseAmount = 18;
        }

        WaveManager wm = FindAnyObjectByType<WaveManager>();
        GameObject cratePref = wm != null ? wm.weaponCratePrefab : null;
        WeaponSupplyCrate crateComp = cratePref != null ? cratePref.GetComponent<WeaponSupplyCrate>() : null;
        if (crateComp != null && crateComp.rifleAmmoBoxPrefab != null)
        {
            GameObject vis = Instantiate(crateComp.rifleAmmoBoxPrefab, obj.transform);
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localScale = Vector3.one * 1.15f;
        }
    }

    private void SpawnExplosionVisual()
    {
        Vector3 blastCenter = transform.position + Vector3.up * 0.9f;

        // 1. Krótki błysk światła (PointLight)
        GameObject lightGo = new GameObject("ExplosionFlashLight");
        lightGo.transform.position = blastCenter;
        Light flashLight = lightGo.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.45f, 0.1f);
        flashLight.range = explosionRadius * 2.2f;
        flashLight.intensity = 14f;
        Destroy(lightGo, 0.22f);

        // 2. Cząsteczki ognia, iskier i odłamków (URP ParticleSystem)
        GameObject vfxGo = new GameObject("ZombieExplosionParticles");
        vfxGo.transform.position = blastCenter;
        ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.35f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 11.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 1f), new Color(0.95f, 0.18f, 0.05f, 1f));
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 32;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 32) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        ParticleSystemRenderer psr = vfxGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            GameObject cubeTmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            psr.mesh = cubeTmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cubeTmp);

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                Material mat = new Material(sh);
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, new Color(1f, 0.42f, 0.08f, 1f));
                else mat.color = new Color(1f, 0.42f, 0.08f, 1f);
                psr.sharedMaterial = mat;
            }
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        ps.Play();
        Destroy(vfxGo, 1.1f);
    }

    private IEnumerator HitFlashRoutine()
    {
        _isHitFlashing = true;
        SetRenderersColor(Color.white);
        yield return new WaitForSeconds(0.07f);
        _isHitFlashing = false;
        RefreshStatusTint();
        _hitFlashCoroutine = null;
    }

    private void RefreshStatusTint()
    {
        if (_isHitFlashing || _renderers == null)
            return;

        Color statusTint = Color.black;
        int activeCount = 0;

        if (IsBurning) { statusTint += new Color(1f, 0.4f, 0.1f, 1f); activeCount++; }
        if (IsFrozen) { statusTint += new Color(0.25f, 0.8f, 1f, 1f); activeCount++; }
        if (IsPoisoned) { statusTint += new Color(0.2f, 0.95f, 0.3f, 1f); activeCount++; }
        if (IsStunned) { statusTint += new Color(1f, 0.92f, 0.15f, 1f); activeCount++; }

        if (activeCount == 0)
        {
            RestoreRenderersColor();
            return;
        }

        statusTint /= activeCount;

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null || !r.transform.IsChildOf(transform))
                continue;

            int subCount = _originalSubmeshColors[i].Length;
            for (int m = 0; m < subCount; m++)
            {
                // Zachowujemy pełną czytelność świecących oczu (nie przyciemniamy ich kolorem skóry ani statusu)
                if (_submeshHasEmission[i][m])
                {
                    r.SetPropertyBlock(null, m);
                    continue;
                }

                Color blended = Color.Lerp(_originalSubmeshColors[i][m], statusTint, 0.55f);
                _propBlock.Clear();
                _propBlock.SetColor(BaseColorId, blended);
                _propBlock.SetColor(LegacyColorId, blended);
                r.SetPropertyBlock(_propBlock, m);
            }
        }
    }

    private void SetRenderersColor(Color flashColor)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null || !r.transform.IsChildOf(transform))
                continue;

            int subCount = _originalSubmeshColors[i].Length;
            for (int m = 0; m < subCount; m++)
            {
                _propBlock.Clear();
                _propBlock.SetColor(BaseColorId, flashColor);
                _propBlock.SetColor(LegacyColorId, flashColor);
                if (_submeshHasEmission[i][m])
                    _propBlock.SetColor(EmissionColorId, _originalSubmeshEmissions[i][m]);
                r.SetPropertyBlock(_propBlock, m);
            }
        }
    }

    private void RestoreRenderersColor()
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null || !r.transform.IsChildOf(transform))
                continue;

            // Czyszczenie PropertyBlock na każdym submeshu bezbłędnie przywraca oryginalny kolor rąk, koszuli i świecących oczu
            int subCount = _originalSubmeshColors[i].Length;
            for (int m = 0; m < subCount; m++)
                r.SetPropertyBlock(null, m);
            r.SetPropertyBlock(null);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = isExploder ? Color.yellow : Color.red;
        Gizmos.DrawWireSphere(transform.position, isExploder ? explosionRadius : attackRange);
    }
}
