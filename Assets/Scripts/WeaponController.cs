using System;
using System.Collections;
using System.Collections.Generic;
using FPS.Systems;
using FPS.Systems.UI;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Obsługuje strzelanie raycastem na LPM (nowy Input System), magazynek i przeładowanie na R,
/// zużycie amunicji z AmmoPool, rozrzut wielostrzału, przebijanie wrogów, wampiryzm (lifesteal),
/// smugi pocisków (LineRenderer), wyskakujące liczby obrażeń oraz odrzut broni.
/// Podpinany pod obiekt MainCamera z prefaba First Person.
/// </summary>
public class WeaponController : MonoBehaviour
{
    [Header("Statystyki Broni (modyfikowane przez ulepszenia)")]
    [Tooltip("Obrażenia zadawane przez pojedynczy pocisk/śrut.")]
    public float damage = 25f;
    [Tooltip("Liczba strzałów na sekundę.")]
    public float fireRate = 4f;
    [Tooltip("Liczba pocisków wystrzeliwanych jednocześnie (1 = pojedynczy strzał, >1 = wielostrzał).")]
    public int pelletCount = 1;
    [Header("Balans Wielostrzału (Multishot, max +2)")]
    [Tooltip("Kątowy wachlarz w stopniach między sąsiednimi pociskami salwy (gdy pelletCount > 1).")]
    public float multishotFanSpreadAngle = 2.6f;
    [Range(0.45f, 1f)]
    [Tooltip("Mnożnik obrażeń pojedynczego pocisku przy 2 pociskach naraz (0.82 = 1.64x maks. potencjału).")]
    public float multishotTwoPelletDamageScale = 0.82f;
    [Range(0.45f, 1f)]
    [Tooltip("Mnożnik obrażeń pojedynczego pocisku przy 3 pociskach naraz (0.74 = 2.22x maks. potencjału).")]
    public float multishotThreePelletDamageScale = 0.74f;

    [Header("Strzelby (Nova / Obrzyn) — ładowanie po 1 naboju")]
    public bool isShotgunShellReload;
    public int baseShotgunPellets = 1;
    private bool _cancelShellReloadRequested;

    public bool CancelShellReloadForShot()
    {
        if (!IsReloading || !isShotgunShellReload || CurrentAmmoInMag <= 0)
            return false;
        _cancelShellReloadRequested = true;
        if (_reloadCoroutine != null)
        {
            StopCoroutine(_reloadCoroutine);
            _reloadCoroutine = null;
        }
        IsReloading = false;
        ReloadProgress = 0f;
        NotifyAmmoStateChanged();
        return true;
    }
    [Tooltip("Kąt rozrzutu w stopniach, aktywny gdy pelletCount > 1.")]
    public float spreadAngle = 4.5f;
    [Tooltip("Liczba dodatkowych wrogów, których może przebić pojedynczy pocisk (0 = brak przebicia).")]
    public int piercingCount = 0;
    [Tooltip("Punkty HP przywracane graczowi za każde zabójstwo.")]
    public float lifesteal = 0f;

    [Serializable]
    public struct WeaponFalloffProfile
    {
        [Min(0f)]
        [Tooltip("Dystans (w metrach), do którego broń zadaje 100% bazowych obrażeń.")]
        public float minDistance;
        [Min(0.1f)]
        [Tooltip("Dystans (w metrach), przy którym obrażenia osiągają minimalny mnożnik.")]
        public float maxDistance;
        [Range(0.05f, 1f)]
        [Tooltip("Minimalny mnożnik obrażeń na maksymalnym dystansie i powyżej.")]
        public float minDamageMultiplier;

        public float Evaluate(float distance)
        {
            if (distance <= minDistance || maxDistance <= minDistance)
                return 1f;
            float t = Mathf.Clamp01((distance - minDistance) / (maxDistance - minDistance));
            return Mathf.SmoothStep(1f, Mathf.Clamp(minDamageMultiplier, 0.05f, 1f), t);
        }
    }

    [Header("Spadek Obrażeń z Dystansem (Damage Falloff wg klasy broni)")]
    [Tooltip("Karabin — daleki dystans, późny i łagodny spadek obrażeń.")]
    public WeaponFalloffProfile rifleFalloff = new WeaponFalloffProfile { minDistance = 32f, maxDistance = 75f, minDamageMultiplier = 0.72f };
    [Tooltip("Pistolet — krótki/średni dystans, wyraźny spadek na dalszym dystansie.")]
    public WeaponFalloffProfile pistolFalloff = new WeaponFalloffProfile { minDistance = 14f, maxDistance = 38f, minDamageMultiplier = 0.42f };
    [Tooltip("Strzelba Nova — bliski zasięg, szybki spadek obrażeń z odległością.")]
    public WeaponFalloffProfile novaFalloff = new WeaponFalloffProfile { minDistance = 7f, maxDistance = 22f, minDamageMultiplier = 0.22f };
    [Tooltip("Obrzyn (Sawed-Off) — bardzo bliski zasięg, bardzo stromy spadek obrażeń.")]
    public WeaponFalloffProfile sawedOffFalloff = new WeaponFalloffProfile { minDistance = 4.5f, maxDistance = 15f, minDamageMultiplier = 0.15f };
    [Tooltip("Rewolwer (.357 / 6 nab.) — precyzyjna broń boczna na średni/dalszy dystans.")]
    public WeaponFalloffProfile revolverFalloff = new WeaponFalloffProfile { minDistance = 20f, maxDistance = 52f, minDamageMultiplier = 0.58f };

    [Header("Blokada ataku przy wyciąganiu broni (Equip / Draw Delay)")]
    [Min(0f)]
    [Tooltip("Domyślny czas blokady strzału/ataku po zmianie broni (sekundy).")]
    public float equipDrawDelay = 0.42f;
    [Min(0f)]
    [Tooltip("Czas dobycia broni bocznej (Pistolet, Obrzyn) przed pierwszym strzałem.")]
    public float sidearmEquipDrawDelay = 0.35f;
    [Min(0f)]
    [Tooltip("Czas dobycia broni głównej (Karabin, Strzelba Nova) przed pierwszym strzałem.")]
    public float primaryEquipDrawDelay = 0.48f;
    [Min(0f)]
    [Tooltip("Czas dobycia broni białej (Pałka, Katana) przed pierwszym zamachem.")]
    public float meleeEquipDrawDelay = 0.36f;

    [Header("Magazynek i Przeładowanie (Pistolet / Broń aktywna)")]
    public AmmoType currentAmmoType = AmmoType.Pistol;
    [Min(1)]
    public int magazineCapacity = 7;
    [Min(0.2f)]
    public float reloadDuration = 2.50f;
    [Tooltip("Automatycznie rozpoczyna przeładowanie przy próbie strzału na pustym magazynku (gdy jest zapas).")]
    public bool autoReloadOnEmptyTrigger = true;
    public Color shotDamageNumberColor = new Color(1f, 0.92f, 0.25f, 1f);

    [Header("Celny strzał (Headshot) i efekty statusowe (Level Up)")]
    [Tooltip("Mnożnik obrażeń przy trafieniu w górną część modelu zombie.")]
    public float headshotMultiplier = 1.5f;
    [Range(0.5f, 0.9f)]
    public float headshotHeightRatio = 0.68f;
    public Color headshotDamageColor = new Color(1f, 0.25f, 0.2f, 1f);

    [Range(0f, 1f)] public float burnChance = 0f;
    public float burnDamagePerTick = 6f;
    public float burnDuration = 3.5f;

    [Range(0f, 1f)] public float freezeChance = 0f;
    [Range(0.25f, 0.9f)] public float freezeSlowFactor = 0.55f;
    public float freezeDuration = 3.0f;

    [Header("Walka wręcz (Pałka startowa — modyfikowana przez Drzewko i Level Up)")]
    public float meleeDamage = 32f;
    public float meleeRange = 3.1f;
    public float meleeSwingCooldown = 0.55f;
    [Min(1)]
    public int meleeMaxTargets = 1;
    [Range(25f, 140f)]
    public float meleeHitArcAngle = 75f;
    public float meleeKnockback = 0.45f;
    [Range(0f, 1f)]
    public float meleeStunChance = 0f;
    public float meleeStunDuration = 1.0f;
    public Color meleeDamageColor = new Color(1f, 0.78f, 0.35f, 1f);
    public AudioClip meleeSwingClip;
    public AudioClip[] meleeSwingClipVariants;
    public AudioClip meleeHitClip;
    public AudioClip[] meleeHitClipVariants;

    [Header("Parametry Raycastu")]
    public float range = 100f;
    [Tooltip("Warstwy wykrywane przez pociski (domyślnie wszystko poza Ignore Raycast).")]
    public LayerMask hitLayers = ~0;

    [Header("Model Broni i Odrzut (Recoil)")]
    [Tooltip("Obiekt modelu broni (dziecko kamery), który cofa się przy strzale.")]
    public Transform weaponModel;
    [Tooltip("Punkt wylotu lufy (skąd rysowana jest smuga). Jeśli pusty, używa pozycji modelu broni lub kamery.")]
    public Transform muzzlePoint;
    public float recoilDistance = 0.08f;
    public float recoilPitchAngle = 6f;
    public float recoilRecoverySpeed = 14f;

    [Header("Efekt Wizualny Smugi, Błysku Wylotowego i Śladów Trafień")]
    [Tooltip("Opcjonalny materiał smugi. Jeśli pusty, zostanie utworzony domyślny materiał URP.")]
    public Material tracerMaterial;
    public Color tracerColor = new Color(1f, 0.85f, 0.2f, 1f);
    public float tracerDuration = 0.05f;
    public float tracerWidth = 0.025f;
    public float muzzleFlashDuration = 0.045f;
    public Color muzzleFlashColor = new Color(1f, 0.72f, 0.18f, 1f);
    public int maxImpactMarksPool = 25;
    public float impactMarkLifetime = 8.0f;

    [Header("Dźwięki Broni")]
    public AudioSource weaponAudioSource;
    public AudioClip shootClip;
    public AudioClip[] shootClipVariants;
    public AudioClip[] pistolSuppressedClipVariants;
    public AudioClip rifleShootClip;
    public AudioClip[] rifleShootClipVariants;
    public AudioClip[] rifleSuppressedClipVariants;
    public AudioClip reloadClip;
    public AudioClip pistolMagOutClip;
    public AudioClip pistolMagInClip;
    public AudioClip pistolSlideRackClip;
    public AudioClip rifleMagOutClip;
    public AudioClip rifleMagInClip;
    public AudioClip rifleBoltRackClip;
    [Range(0f, 1f)] public float shootVolume = 0.85f;
    [Range(0f, 1f)] public float reloadVolume = 0.9f;

    [Header("Referencje (auto-wyszukiwane jeśli puste)")]
    public PlayerStats playerStats;
    public AmmoPool ammoPool;
    public WeaponHotbarController hotbarController;
    public FirstPersonController firstPersonController;
    public CharacterController playerCharacterController;
    public StarterAssetsInputs starterInputs;
    public PlayerInteractor playerInteractor;
    public PlayerMedkitController medkitController;

    public int CurrentAmmoInMag { get; private set; }
    public bool IsReloading { get; private set; }
    public bool IsEquippingWeapon => Time.time < _equipLockUntil;
    public float RemainingEquipDelay => Mathf.Max(0f, _equipLockUntil - Time.time);
    public bool IsMeleeSwinging => _meleeSwingCoroutine != null;
    public float ReloadProgress { get; private set; }
    public int ReserveAmmo => ammoPool != null ? ammoPool.GetAmmo(currentAmmoType) : 0;
    public float CurrentDynamicSpreadDegrees => ComputeCurrentSpreadAngle(applyMultishotCone: isShotgunShellReload || pelletCount > 1);
    public bool IsShotgunEquipped => isShotgunShellReload || currentAmmoType == AmmoType.Shotgun;
    public float EffectiveRecoilMultiplier => _gunsmithRecoilMult;
    public float EffectiveSpreadMultiplier => _gunsmithSpreadMult;
    public bool IsAimingFocus => !IsReloading
        && (playerInteractor == null || !playerInteractor.IsPlacementPreviewActive)
        && Mouse.current != null
        && Mouse.current.rightButton.isPressed;

    public event Action<int, int, int, bool, float> OnAmmoStateChanged;
    public event Action OnDryFire;
    public event Action<bool> OnMeleeSwingStarted;
    public event Action OnFirearmShot;

    private Camera _cam;
    private float _nextFireTime;
    private float _nextMeleeTime;
    private float _equipLockUntil;
    private float _lastMeleeSwingTime;
    private bool _nextMeleeFromLeft;
    private float _resumeInputGuardUntil;
    private Coroutine _reloadCoroutine;
    private Coroutine _meleeSwingCoroutine;
    private Vector3 _reloadStartPos;
    private Quaternion _reloadStartRot = Quaternion.identity;
    private Transform _revolverCylinderTr;
    private Vector3 _revolverCylinderBasePos;
    private Quaternion _revolverCylinderBaseRot = Quaternion.identity;
    private Transform _revolverSpeedloaderAttTr;
    private Vector3 _revolverSpeedloaderBasePos;
    private Transform _revolverHeavyMagAttTr;
    private Vector3 _revolverHeavyMagBasePos;
    private readonly Dictionary<int, int> _savedMagAmmoBySlot = new Dictionary<int, int>();
    private readonly Dictionary<int, WeaponSlotData> _savedWeaponDataBySlot = new Dictionary<int, WeaponSlotData>();
    private int _lastFirearmSlotIndex = -1;
    private static readonly Vector3 RifleLeftArmRestPos = new Vector3(-0.075f, -0.028f, 0.245f);
    private static readonly Vector3 RifleLeftArmRestEuler = new Vector3(8f, 34f, 14f);
    private int _bonusMagazineCapacity;
    private float _reloadTimeMultiplier = 1f;

    private Vector3 _weaponInitialLocalPos;
    private Quaternion _weaponInitialLocalRot;
    private Vector3 _currentRecoilPosOffset;
    private float _currentRecoilPitch;
    private float _currentRecoilYaw;
    private float _currentRecoilRoll;

    // Dynamiczny rozrzut (spread bloom) narastający przy ogniu ciągłym i opadający po przerwie
    private float _currentBloomSpread;
    private float _bloomPauseUntil;

    // Bazowe wartości i modyfikatory Rusznikarza + Drzewka Umiejętności
    private float _baseFirearmDamage;
    private float _baseFirearmFireRate;
    private float _baseRecoilDistance;
    private float _baseRecoilPitchAngle;
    private float _baseSpreadAngle;
    private bool _gunsmithBaseCaptured;
    private bool _gunsmithMeleeApplied;
    private GunsmithWeaponId _lastAppliedMeleeWeaponId = GunsmithWeaponId.Bat;
    private bool _gunsmithIsSuppressed;
    private GunsmithWeaponId _activeGunsmithWeaponId = GunsmithWeaponId.Pistol;
    private float _gunsmithDamageDelta;
    private float _runDamageMultiplier = 1f;
    private float _lastAppliedWeaponDamage = -1f;
    private RoguelikeWeaponInstance _activeRoguelikeInstance;
    private float _gunsmithFireRateMult = 1f;
    private float _gunsmithRecoilMult = 1f;
    private float _gunsmithSpreadMult = 1f;

    private struct PooledImpactMark
    {
        public GameObject obj;
        public Renderer renderer;
        public float fadeStartAt;
        public float expireAt;
    }

    private static readonly int ImpactBaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ImpactColorId = Shader.PropertyToID("_Color");
    private MaterialPropertyBlock _impactPropBlock;

    private Material _runtimeTracerMaterial;
    private Material _muzzleFlashMaterial;
    private Material _impactMarkMaterial;
    private Transform _impactPoolRoot;
    private GameObject _muzzleFlashObj;
    private Light _muzzleFlashLight;
    private Coroutine _muzzleFlashCoroutine;
    private Coroutine _pumpActionCoroutine;
    private Transform _pumpForendTr;
    private Vector3 _pumpForendBaseLocalPos;
    private Transform _pumpExtraGripTr;
    private Vector3 _pumpExtraGripBaseLocalPos;
    private Transform _pumpViewModelTr;
    public bool IsPumpActionActive => _pumpActionCoroutine != null;
    private readonly Queue<LineRenderer> _tracerPool = new Queue<LineRenderer>();
    private readonly List<PooledImpactMark> _impactMarks = new List<PooledImpactMark>();
    private int _impactMarkWriteIndex = 0;
    private readonly Queue<GameObject> _impactSparkPool = new Queue<GameObject>();

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        if (_cam == null)
            _cam = Camera.main;

        if (playerStats == null)
            playerStats = FindAnyObjectByType<PlayerStats>();

        if (ammoPool == null)
            ammoPool = FindAnyObjectByType<AmmoPool>();

        if (hotbarController == null)
            hotbarController = FindAnyObjectByType<WeaponHotbarController>();

        if (firstPersonController == null)
            firstPersonController = FindAnyObjectByType<FirstPersonController>();

        if (playerCharacterController == null && firstPersonController != null)
            playerCharacterController = firstPersonController.GetComponent<CharacterController>();

        if (starterInputs == null)
            starterInputs = FindAnyObjectByType<StarterAssetsInputs>();

        if (playerInteractor == null)
            playerInteractor = FindAnyObjectByType<PlayerInteractor>();

        if (medkitController == null)
            medkitController = FindAnyObjectByType<PlayerMedkitController>();

        if (weaponAudioSource == null)
            weaponAudioSource = GetComponent<AudioSource>();

        if (weaponAudioSource == null)
        {
            weaponAudioSource = gameObject.AddComponent<AudioSource>();
            weaponAudioSource.playOnAwake = false;
            weaponAudioSource.spatialBlend = 0f;
        }

        if (weaponModel != null)
        {
            _weaponInitialLocalPos = weaponModel.localPosition;
            _weaponInitialLocalRot = weaponModel.localRotation;
        }

        // Domyślnie ignorujemy warstwę "Ignore Raycast" (warstwa nr 2)
        hitLayers &= ~(1 << 2);

        EnsureTracerMaterial();
        InitMuzzleFlashAndImpactMaterials();
        CurrentAmmoInMag = Mathf.Max(1, magazineCapacity);
        meleeRange += PlayerProgression.GetTotalPermanentMeleeRangeBonus();
        meleeDamage += PlayerProgression.GetInfinityMeleeDamageBonus();
        meleeStunChance = Mathf.Clamp01(meleeStunChance + PlayerProgression.GetMeleeStunChanceBonus());
        lifesteal += PlayerProgression.GetVampirismHealBonus();
    }

    private void Start()
    {
        if (hotbarController != null)
        {
            hotbarController.OnActiveSlotChanged += HandleActiveWeaponChanged;
            if (hotbarController.ActiveWeapon != null)
            {
                ApplyWeaponSlotConfig(hotbarController.ActiveWeapon, refillMag: true);
                if (hotbarController.ActiveWeapon.usesAmmo)
                {
                    _lastFirearmSlotIndex = hotbarController.ActiveSlotIndex;
                    _savedMagAmmoBySlot[_lastFirearmSlotIndex] = CurrentAmmoInMag;
                }
            }
        }

        if (ammoPool != null)
        {
            ammoPool.OnAmmoChanged += HandleReserveAmmoChanged;
        }

        NotifyAmmoStateChanged();
    }

    private void OnDestroy()
    {
        if (hotbarController != null)
            hotbarController.OnActiveSlotChanged -= HandleActiveWeaponChanged;

        if (ammoPool != null)
            ammoPool.OnAmmoChanged -= HandleReserveAmmoChanged;
    }

    private void OnEnable()
    {
        // Krótka blokada po zamknięciu panelu kart lub TAB, aby kliknięcie UI nie oddało od razu strzału
        _resumeInputGuardUntil = Time.unscaledTime + 0.12f;
    }

    private void OnDisable()
    {
        CancelShotgunPumpAction();
        CancelReload();

        foreach (LineRenderer lr in GetComponentsInChildren<LineRenderer>())
        {
            lr.enabled = false;
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || (playerStats != null && playerStats.IsDead))
            return;

        if (medkitController != null && medkitController.IsUsingMedkit)
            return;

        UpdateExpiredImpactMarks();

        if (hotbarController != null && hotbarController.IsInventoryMenuOpen)
            return;

        RecoverRecoil();

        if (Time.unscaledTime < _resumeInputGuardUntil)
            return;

        // Blokada strzału, ataku wręcz i przeładowania w trakcie fazy wyciągania/dobycia broni
        if (IsEquippingWeapon)
            return;

        // Sprawdzamy czy aktywny slot na pasku to walka wręcz (Pałka) czy broń palna
        WeaponSlotData activeSlot = hotbarController != null ? hotbarController.ActiveWeapon : null;
        if (activeSlot != null && !activeSlot.usesAmmo)
        {
            if (activeSlot.slotType == HotbarSlotType.MeleeWeapon)
            {
                bool swingPressed = Mouse.current != null && Mouse.current.leftButton.isPressed;
                if (swingPressed && Time.time >= _nextMeleeTime)
                {
                    _nextMeleeTime = Time.time + Mathf.Max(0.18f, meleeSwingCooldown);
                    PerformMeleeSwing();
                }
            }
            return;
        }

        // Ręczne przeładowanie klawiszem R
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            TryStartReload();
        }

        // Strzelanie na LPM przy użyciu nowego UnityEngine.InputSystem
        bool isFiring = Mouse.current != null && Mouse.current.leftButton.isPressed;

        // Dla strzelb (shell-by-shell reload): naciśnięcie strzału przerywa ładowanie, jeśli w tubie jest >= 1 nabój!
        if (IsReloading)
        {
            if (isFiring && isShotgunShellReload && CurrentAmmoInMag > 0)
            {
                CancelShellReloadForShot();
            }
            else
            {
                return;
            }
        }

        if (isFiring && Time.time >= _nextFireTime)
        {
            _nextFireTime = Time.time + (1f / Mathf.Max(0.1f, fireRate));

            if (CurrentAmmoInMag <= 0)
            {
                if (autoReloadOnEmptyTrigger && ReserveAmmo > 0)
                {
                    TryStartReload();
                }
                else
                {
                    // Kliknięcie na pusto (brak nabojów w magazynku i zapasie)
                    OnDryFire?.Invoke();
                    NotifyAmmoStateChanged();
                }
                return;
            }

            CurrentAmmoInMag--;
            Shoot();
            NotifyAmmoStateChanged();

            // Jeśli skończył się magazynek i mamy zapas, opcjonalnie od razu przeładujemy
            if (CurrentAmmoInMag <= 0 && autoReloadOnEmptyTrigger && ReserveAmmo > 0)
            {
                TryStartReload();
            }
        }
    }

    public bool TryStartReload()
    {
        if (IsReloading || IsEquippingWeapon)
            return false;

        if (hotbarController != null)
        {
            WeaponSlotData active = hotbarController.ActiveWeapon;
            if (active == null || !active.usesAmmo || !hotbarController.IsSlotUnlocked(hotbarController.ActiveSlotIndex))
                return false;
        }

        if (CurrentAmmoInMag >= magazineCapacity)
            return false;

        if (ReserveAmmo <= 0)
            return false;

        CancelShotgunPumpAction();
        _reloadCoroutine = StartCoroutine(ReloadRoutine());
        return true;
    }

    public void IncreaseMagazineCapacity(int bonusRounds)
    {
        if (bonusRounds <= 0)
            return;

        _bonusMagazineCapacity += bonusRounds;
        magazineCapacity += bonusRounds;
        CurrentAmmoInMag = Mathf.Min(magazineCapacity, CurrentAmmoInMag + bonusRounds);
        NotifyAmmoStateChanged();
    }

    public void MultiplyReloadDuration(float factor)
    {
        if (factor <= 0f)
            return;

        _reloadTimeMultiplier = Mathf.Clamp(_reloadTimeMultiplier * factor, 0.25f, 2f);
        reloadDuration = Mathf.Max(0.25f, reloadDuration * factor);
        NotifyAmmoStateChanged();
    }

    private IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        ReloadProgress = 0f;
        NotifyAmmoStateChanged();

        Transform startVm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        _reloadStartPos = startVm != null ? startVm.localPosition : Vector3.zero;
        _reloadStartRot = startVm != null ? startVm.localRotation : Quaternion.identity;

        bool isRifle = currentAmmoType == AmmoType.Rifle;
        AudioClip magOutClip = isRifle ? rifleMagOutClip : pistolMagOutClip;
        AudioClip magInClip = isRifle ? rifleMagInClip : pistolMagInClip;
        AudioClip rackClip = isRifle ? rifleBoltRackClip : pistolSlideRackClip;
        bool hasAnyPhasedClip = magOutClip != null || magInClip != null || rackClip != null;

        // Fallback do pojedynczego klipu reloadClip, gdy żaden z 3 fazowych dźwięków nie jest przypisany dla aktywnej broni
        if (!hasAnyPhasedClip && reloadClip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = 1f;
            weaponAudioSource.PlayOneShot(reloadClip, reloadVolume);
        }

        bool playedMagOut = false;
        bool playedMagIn = false;
        bool playedRack = false;

        if (isShotgunShellReload)
        {
            _cancelShellReloadRequested = false;
            float perShellDuration = Mathf.Clamp(reloadDuration, 0.22f, 1.50f);
            AudioClip shellInClip = pistolMagInClip != null ? pistolMagInClip : (rifleMagInClip != null ? rifleMagInClip : reloadClip);

            while (CurrentAmmoInMag < magazineCapacity && ReserveAmmo > 0 && !_cancelShellReloadRequested)
            {
                float shellElapsed = 0f;
                while (shellElapsed < perShellDuration && !_cancelShellReloadRequested)
                {
                    shellElapsed += Time.deltaTime;
                    ReloadProgress = Mathf.Clamp01(shellElapsed / perShellDuration);
                    Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
                        ? hotbarController.CurrentViewModel.transform : null;
                    if (vm != null)
                    {
                        float pulse = Mathf.Sin(ReloadProgress * Mathf.PI);
                        vm.localPosition = _reloadStartPos + new Vector3(0.03f * pulse, -0.05f * pulse, -0.04f * pulse);
                        vm.localRotation = _reloadStartRot * Quaternion.Euler(-16f * pulse, 8f * pulse, 22f * pulse);
                    }
                    NotifyAmmoStateChanged();
                    yield return null;
                }

                if (_cancelShellReloadRequested)
                    break;

                if (ammoPool != null)
                {
                    int taken = ammoPool.ConsumeAmmo(currentAmmoType, 1);
                    if (taken <= 0) break;
                    CurrentAmmoInMag = Mathf.Min(magazineCapacity, CurrentAmmoInMag + taken);
                }
                else
                {
                    CurrentAmmoInMag = Mathf.Min(magazineCapacity, CurrentAmmoInMag + 1);
                }

                if (shellInClip != null && weaponAudioSource != null)
                {
                    weaponAudioSource.pitch = UnityEngine.Random.Range(0.82f, 0.92f);
                    weaponAudioSource.PlayOneShot(shellInClip, reloadVolume * 0.9f);
                }
                NotifyAmmoStateChanged();
            }

            // Płynne przeładowanie pompki (pump-action) na zakończenie ładowania nabojów (jeśli nie przerwano strzałem)
            if (!_cancelShellReloadRequested)
            {
                yield return StartCoroutine(ShotgunPumpActionRoutine(0f, 0.36f, playAudio: true));
            }

            Transform endVm = hotbarController != null && hotbarController.CurrentViewModel != null
                ? hotbarController.CurrentViewModel.transform : null;
            if (endVm != null)
            {
                endVm.localPosition = _reloadStartPos;
                endVm.localRotation = _reloadStartRot;
            }

            IsReloading = false;
            ReloadProgress = 0f;
            _reloadCoroutine = null;
            NotifyAmmoStateChanged();
            yield break;
        }

        float duration = Mathf.Max(0.2f, reloadDuration);
        float elapsed = 0f;
        bool isRevolver = _activeGunsmithWeaponId == GunsmithWeaponId.Revolver;
        if (isRevolver)
            CacheRevolverCylinderForReload(startVm);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(elapsed / duration);

            if (!playedMagOut && ReloadProgress >= (isRevolver ? 0.16f : 0.20f))
            {
                playedMagOut = true;
                PlayReloadPhaseClip(magOutClip);
            }
            if (!playedMagIn && ReloadProgress >= (isRevolver ? 0.54f : 0.56f))
            {
                playedMagIn = true;
                PlayReloadPhaseClip(magInClip);
            }
            if (!playedRack && ReloadProgress >= 0.74f)
            {
                playedRack = true;
                PlayReloadPhaseClip(rackClip);
            }

            if (isRevolver)
                ApplyRevolverCs2ReloadPose(ReloadProgress);
            else
                ApplyReloadViewModelPose(ReloadProgress, isRifle);
            NotifyAmmoStateChanged();
            yield return null;
        }

        ResetReloadViewModelPose();

        int needed = Mathf.Max(0, magazineCapacity - CurrentAmmoInMag);
        int loaded = ammoPool != null ? ammoPool.ConsumeAmmo(currentAmmoType, needed) : needed;
        CurrentAmmoInMag += loaded;

        IsReloading = false;
        ReloadProgress = 0f;
        _reloadCoroutine = null;
        NotifyAmmoStateChanged();
    }

    private void PlayReloadPhaseClip(AudioClip clip)
    {
        if (clip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
            weaponAudioSource.PlayOneShot(clip, reloadVolume);
        }
    }

    private void ApplyReloadViewModelPose(float t, bool isRifle)
    {
        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm == null) return;

        // Obrót wokół punktu barku/łokcia (spójny z zamachem pałką), aby przedramię Player_FPP_Arm
        // zawsze pozostawało zakotwiczone w prawym dolnym rogu kadru i nigdy się nie „odrywało”.
        Vector3 shoulderPivot = new Vector3(0.16f, -0.22f, -0.46f);

        // 5-fazowa animacja oparta na krzywych sześciennych Beziera i EaseInOutCubic,
        // w pełni zsynchronizowana z fazowymi dźwiękami (0.20 mag out, 0.56 mag in, 0.74 slide/bolt rack):
        // 1) 0.00–0.18: przechylenie broni w bok/kąt do wymiany magazynka
        // 2) 0.18–0.44: wypięcie i wysunięcie starego magazynka
        // 3) 0.44–0.68: podpięcie i dobicie nowego magazynka z wyraźnym impulsem w górę
        // 4) 0.68–0.86: odciągnięcie i zrzut zamka (Pistolet) lub suwadła (Karabin)
        // 5) 0.86–1.00: płynny powrót z wyhamowaniem dokładnie do Vector3.zero / Quaternion.identity
        Vector3 euler;
        Vector3 extraPos;

        if (isRifle)
        {
            Vector3 tiltRot = new Vector3(-6f, -13f, 32f);
            Vector3 tiltPos = new Vector3(0.062f, 0.015f, 0.018f);

            Vector3 magOutRot = new Vector3(3f, -16f, 38f);
            Vector3 magOutPos = new Vector3(0.072f, -0.040f, 0.044f);

            Vector3 magReadyRot = new Vector3(-8f, -14f, 35f);
            Vector3 magReadyPos = new Vector3(0.066f, -0.002f, 0.014f);

            Vector3 seatApproachRot = new Vector3(-5f, -14f, 34f);
            Vector3 seatApproachPos = new Vector3(0.064f, -0.022f, 0.018f);

            Vector3 postMagRot = new Vector3(-9f, -11f, 24f);
            Vector3 postMagPos = new Vector3(0.046f, 0.008f, 0.012f);

            Vector3 boltBackRot = new Vector3(-16f, -6f, 18f);
            Vector3 boltBackPos = new Vector3(0.036f, 0.020f, -0.064f);

            Vector3 preReadyRot = new Vector3(-3f, -4f, 8f);
            Vector3 preReadyPos = new Vector3(0.016f, 0.002f, 0.006f);

            if (t < 0.18f)
            {
                // Faza 1 (0.00–0.18): przechylenie karabinu na bok (skręcenie komory zamkowej w stronę gracza)
                float u = EaseInOutCubic(t / 0.18f);
                euler = EvalCubicBezier(
                    Vector3.zero,
                    new Vector3(-10f, -4f, 10f),
                    new Vector3(-9f, -12f, 28f),
                    tiltRot,
                    u
                );
                extraPos = EvalCubicBezier(
                    Vector3.zero,
                    new Vector3(0.022f, 0.026f, 0.008f),
                    new Vector3(0.054f, 0.022f, 0.018f),
                    tiltPos,
                    u
                );
            }
            else if (t < 0.44f)
            {
                // Faza 2 (0.18–0.44): wypięcie magazynka ruchem łukowym w dół/przód
                float u = (t - 0.18f) / 0.26f;
                if (u < 0.42f)
                {
                    float k = EaseOutCubic(u / 0.42f);
                    euler = EvalCubicBezier(
                        tiltRot,
                        new Vector3(-1f, -14f, 35f),
                        new Vector3(4f, -16f, 39f),
                        magOutRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        tiltPos,
                        new Vector3(0.068f, -0.015f, 0.036f),
                        new Vector3(0.074f, -0.044f, 0.048f),
                        magOutPos,
                        k
                    );
                }
                else
                {
                    float k = EaseInOutCubic((u - 0.42f) / 0.58f);
                    euler = EvalCubicBezier(
                        magOutRot,
                        new Vector3(0f, -16f, 37f),
                        new Vector3(-7f, -15f, 36f),
                        magReadyRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        magOutPos,
                        new Vector3(0.070f, -0.028f, 0.032f),
                        new Vector3(0.068f, -0.008f, 0.018f),
                        magReadyPos,
                        k
                    );
                }
            }
            else if (t < 0.68f)
            {
                // Faza 3 (0.44–0.68): podpięcie nowego magazynka z wyraźnym zatrzaśnięciem i lekkim podbiciem broni
                float u = (t - 0.44f) / 0.24f;
                if (u < 0.50f)
                {
                    float k = EaseInOutCubic(u / 0.50f);
                    euler = EvalCubicBezier(
                        magReadyRot,
                        new Vector3(-7f, -14f, 35f),
                        new Vector3(-5f, -14f, 34f),
                        seatApproachRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        magReadyPos,
                        new Vector3(0.065f, -0.010f, 0.016f),
                        new Vector3(0.064f, -0.024f, 0.019f),
                        seatApproachPos,
                        k
                    );
                }
                else
                {
                    float k = (u - 0.50f) / 0.50f;
                    euler = EvalCubicBezier(
                        seatApproachRot,
                        new Vector3(-20f, -9f, 22f),
                        new Vector3(-15f, -10f, 23f),
                        postMagRot,
                        EaseOutCubic(k)
                    );
                    extraPos = EvalCubicBezier(
                        seatApproachPos,
                        new Vector3(0.048f, 0.056f, 0.002f),
                        new Vector3(0.046f, 0.024f, 0.008f),
                        postMagPos,
                        EaseOutCubic(k)
                    );
                }
            }
            else if (t < 0.86f)
            {
                // Faza 4 (0.68–0.86): przeładowanie suwadła / dźwigni przeładowania (ruch do tyłu i zrzut do przodu)
                float u = (t - 0.68f) / 0.18f;
                if (u < 0.38f)
                {
                    float k = EaseInOutCubic(u / 0.38f);
                    euler = EvalCubicBezier(
                        postMagRot,
                        new Vector3(-11f, -9f, 22f),
                        new Vector3(-16f, -6f, 18f),
                        boltBackRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        postMagPos,
                        new Vector3(0.042f, 0.014f, -0.022f),
                        new Vector3(0.036f, 0.022f, -0.066f),
                        boltBackPos,
                        k
                    );
                }
                else
                {
                    float k = EaseInOutCubic((u - 0.38f) / 0.62f);
                    euler = EvalCubicBezier(
                        boltBackRot,
                        new Vector3(-1f, -5f, 11f),
                        new Vector3(-2f, -4f, 9f),
                        preReadyRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        boltBackPos,
                        new Vector3(0.022f, -0.006f, 0.036f),
                        new Vector3(0.018f, -0.001f, 0.014f),
                        preReadyPos,
                        k
                    );
                }
            }
            else
            {
                // Faza 5 (0.86–1.00): stabilny powrót z wyhamowaniem dokładnie do Vector3.zero / Quaternion.identity
                float u = EaseInOutCubic((t - 0.86f) / 0.14f);
                euler = EvalCubicBezier(
                    preReadyRot,
                    new Vector3(-1.2f, -1.6f, 3.0f),
                    new Vector3(1.2f, 0.6f, -1.4f),
                    Vector3.zero,
                    u
                );
                extraPos = EvalCubicBezier(
                    preReadyPos,
                    new Vector3(0.006f, 0.006f, 0.002f),
                    new Vector3(-0.003f, 0.004f, -0.002f),
                    Vector3.zero,
                    u
                );
            }
        }
        else
        {
            Vector3 tiltRot = new Vector3(-13f, -11f, 28f);
            Vector3 tiltPos = new Vector3(0.045f, -0.022f, 0.020f);

            Vector3 magOutRot = new Vector3(-4f, -14f, 37f);
            Vector3 magOutPos = new Vector3(0.056f, -0.068f, -0.012f);

            Vector3 magReadyRot = new Vector3(-15f, -12f, 32f);
            Vector3 magReadyPos = new Vector3(0.050f, -0.028f, 0.018f);

            Vector3 seatApproachRot = new Vector3(-11f, -12f, 31f);
            Vector3 seatApproachPos = new Vector3(0.048f, -0.044f, 0.016f);

            Vector3 postMagRot = new Vector3(-14f, -9f, 20f);
            Vector3 postMagPos = new Vector3(0.034f, -0.014f, 0.016f);

            Vector3 slideBackRot = new Vector3(-22f, -6f, 14f);
            Vector3 slideBackPos = new Vector3(0.022f, 0.006f, -0.054f);

            Vector3 preReadyRot = new Vector3(-4f, -3f, 7f);
            Vector3 preReadyPos = new Vector3(0.014f, -0.008f, 0.006f);

            if (t < 0.18f)
            {
                // Faza 1 (0.00–0.18): przechylenie pistoletu lekko w bok i uniesienie lufy
                float u = EaseInOutCubic(t / 0.18f);
                euler = EvalCubicBezier(
                    Vector3.zero,
                    new Vector3(-14f, -4f, 10f),
                    new Vector3(-15f, -10f, 24f),
                    tiltRot,
                    u
                );
                extraPos = EvalCubicBezier(
                    Vector3.zero,
                    new Vector3(0.018f, 0.010f, 0.008f),
                    new Vector3(0.040f, -0.012f, 0.018f),
                    tiltPos,
                    u
                );
            }
            else if (t < 0.44f)
            {
                // Faza 2 (0.18–0.44): wypięcie i wysunięcie starego magazynka w dół (wyraźne szarpnięcie w dół/tył)
                float u = (t - 0.18f) / 0.26f;
                if (u < 0.40f)
                {
                    float k = EaseOutCubic(u / 0.40f);
                    euler = EvalCubicBezier(
                        tiltRot,
                        new Vector3(-8f, -13f, 34f),
                        new Vector3(-3f, -14f, 38f),
                        magOutRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        tiltPos,
                        new Vector3(0.052f, -0.050f, 0.002f),
                        new Vector3(0.058f, -0.072f, -0.015f),
                        magOutPos,
                        k
                    );
                }
                else
                {
                    float k = EaseInOutCubic((u - 0.40f) / 0.60f);
                    euler = EvalCubicBezier(
                        magOutRot,
                        new Vector3(-8f, -14f, 36f),
                        new Vector3(-14f, -12f, 33f),
                        magReadyRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        magOutPos,
                        new Vector3(0.054f, -0.052f, 0.004f),
                        new Vector3(0.051f, -0.032f, 0.016f),
                        magReadyPos,
                        k
                    );
                }
            }
            else if (t < 0.68f)
            {
                // Faza 3 (0.44–0.68): włożenie nowego magazynka od dołu z wyraźnym „dobiciem” / impulsem w górę
                float u = (t - 0.44f) / 0.24f;
                if (u < 0.50f)
                {
                    float k = EaseInOutCubic(u / 0.50f);
                    euler = EvalCubicBezier(
                        magReadyRot,
                        new Vector3(-13f, -12f, 32f),
                        new Vector3(-11f, -12f, 31f),
                        seatApproachRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        magReadyPos,
                        new Vector3(0.049f, -0.036f, 0.017f),
                        new Vector3(0.048f, -0.046f, 0.016f),
                        seatApproachPos,
                        k
                    );
                }
                else
                {
                    float k = (u - 0.50f) / 0.50f;
                    euler = EvalCubicBezier(
                        seatApproachRot,
                        new Vector3(-26f, -7f, 18f),
                        new Vector3(-20f, -8f, 19f),
                        postMagRot,
                        EaseOutCubic(k)
                    );
                    extraPos = EvalCubicBezier(
                        seatApproachPos,
                        new Vector3(0.034f, 0.032f, 0.008f),
                        new Vector3(0.034f, 0.004f, 0.012f),
                        postMagPos,
                        EaseOutCubic(k)
                    );
                }
            }
            else if (t < 0.86f)
            {
                // Faza 4 (0.68–0.86): odciągnięcie/zrzut zamka (ostry, krótki impuls do tyłu i sprężysty powrót)
                float u = (t - 0.68f) / 0.18f;
                if (u < 0.36f)
                {
                    float k = EaseInOutCubic(u / 0.36f);
                    euler = EvalCubicBezier(
                        postMagRot,
                        new Vector3(-17f, -8f, 18f),
                        new Vector3(-23f, -6f, 14f),
                        slideBackRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        postMagPos,
                        new Vector3(0.028f, -0.002f, -0.020f),
                        new Vector3(0.022f, 0.008f, -0.056f),
                        slideBackPos,
                        k
                    );
                }
                else
                {
                    float k = EaseInOutCubic((u - 0.36f) / 0.64f);
                    euler = EvalCubicBezier(
                        slideBackRot,
                        new Vector3(-2f, -4f, 10f),
                        new Vector3(-3f, -3f, 8f),
                        preReadyRot,
                        k
                    );
                    extraPos = EvalCubicBezier(
                        slideBackPos,
                        new Vector3(0.017f, -0.014f, 0.030f),
                        new Vector3(0.015f, -0.010f, 0.012f),
                        preReadyPos,
                        k
                    );
                }
            }
            else
            {
                // Faza 5 (0.86–1.00): płynny powrót z wyhamowaniem dokładnie do Vector3.zero / Quaternion.identity
                float u = EaseInOutCubic((t - 0.86f) / 0.14f);
                euler = EvalCubicBezier(
                    preReadyRot,
                    new Vector3(-1.5f, -1.2f, 2.6f),
                    new Vector3(1.1f, 0.5f, -1.2f),
                    Vector3.zero,
                    u
                );
                extraPos = EvalCubicBezier(
                    preReadyPos,
                    new Vector3(0.005f, 0.003f, 0.002f),
                    new Vector3(-0.002f, 0.003f, -0.002f),
                    Vector3.zero,
                    u
                );
            }
        }

        Quaternion targetRot = Quaternion.Euler(euler);
        Vector3 targetPos = shoulderPivot + (targetRot * -shoulderPivot) + extraPos;

        // Miękkie wblendowanie ze stanu startowego (sway/bob/sprint), aby start przeładowania nie miał żadnego przeskoku
        if (t < 0.12f)
        {
            float blendIn = EaseOutCubic(t / 0.12f);
            targetPos = Vector3.Lerp(_reloadStartPos, targetPos, blendIn);
            targetRot = Quaternion.Slerp(_reloadStartRot, targetRot, blendIn);
        }

        vm.localPosition = targetPos;
        vm.localRotation = targetRot;

        // Animacja lewej ręki na karabinie podczas przeładowania dwuręcznego (łoże -> wypięcie magazynka -> wpięcie -> suwadło -> powrót na łoże)
        if (isRifle)
        {
            Transform leftArm = vm.Find("Player_FPP_LeftArm_Instance");
            if (leftArm != null)
                AnimateRifleLeftArmReload(leftArm, t);
        }
    }

    private static void AnimateRifleLeftArmReload(Transform leftArm, float t)
    {
        Vector3 magPos = new Vector3(-0.055f, -0.088f, 0.085f);
        Vector3 magEuler = new Vector3(18f, 44f, 22f);

        Vector3 beltPos = new Vector3(-0.095f, -0.265f, 0.035f);
        Vector3 beltEuler = new Vector3(34f, 48f, 28f);

        Vector3 boltFwdPos = new Vector3(-0.068f, 0.012f, 0.060f);
        Vector3 boltBackPos = new Vector3(-0.068f, 0.018f, -0.042f);
        Vector3 boltEuler = new Vector3(-4f, 38f, 18f);

        Vector3 pos;
        Vector3 euler;

        if (t < 0.18f)
        {
            float u = EaseInOutCubic(t / 0.18f);
            pos = Vector3.Lerp(RifleLeftArmRestPos, magPos, u);
            euler = Vector3.Lerp(RifleLeftArmRestEuler, magEuler, u);
        }
        else if (t < 0.44f)
        {
            float u = EaseInOutCubic((t - 0.18f) / 0.26f);
            pos = Vector3.Lerp(magPos, beltPos, u);
            euler = Vector3.Lerp(magEuler, beltEuler, u);
        }
        else if (t < 0.68f)
        {
            float u = EaseInOutCubic((t - 0.44f) / 0.24f);
            pos = Vector3.Lerp(beltPos, magPos, u);
            euler = Vector3.Lerp(beltEuler, magEuler, u);
        }
        else if (t < 0.86f)
        {
            float u = (t - 0.68f) / 0.18f;
            if (u < 0.45f)
            {
                float k = EaseInOutCubic(u / 0.45f);
                pos = Vector3.Lerp(magPos, boltFwdPos, k);
                euler = Vector3.Lerp(magEuler, boltEuler, k);
            }
            else
            {
                float k = EaseInOutCubic((u - 0.45f) / 0.55f);
                pos = Vector3.Lerp(boltFwdPos, boltBackPos, Mathf.Sin(k * Mathf.PI));
                euler = boltEuler;
            }
        }
        else
        {
            float u = EaseInOutCubic((t - 0.86f) / 0.14f);
            pos = Vector3.Lerp(boltFwdPos, RifleLeftArmRestPos, u);
            euler = Vector3.Lerp(boltEuler, RifleLeftArmRestEuler, u);
        }

        leftArm.localPosition = pos;
        leftArm.localRotation = Quaternion.Euler(euler);
    }

    private static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    private static Vector3 EvalCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        t = Mathf.Clamp01(t);
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        return (uu * u) * p0 + (3f * uu * t) * p1 + (3f * u * tt) * p2 + (tt * t) * p3;
    }

    private void CacheRevolverCylinderForReload(Transform vm)
    {
        _revolverCylinderTr = null;
        _revolverSpeedloaderAttTr = null;
        _revolverHeavyMagAttTr = null;
        if (vm == null) return;

        foreach (Transform t in vm.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Revolver_Cylinder")
            {
                _revolverCylinderTr = t;
                _revolverCylinderBasePos = t.localPosition;
                _revolverCylinderBaseRot = t.localRotation;
            }
            else if (t.name == "Att_revolver_mag_speedloader")
            {
                _revolverSpeedloaderAttTr = t;
                _revolverSpeedloaderBasePos = t.localPosition;
            }
            else if (t.name == "Att_revolver_mag_heavy")
            {
                _revolverHeavyMagAttTr = t;
                _revolverHeavyMagBasePos = t.localPosition;
            }
        }
    }

    /// <summary>
    /// Wielofazowa animacja przeładowania rewolweru w stylu CS2 (R8 Revolver):
    /// 1) 0.00–0.20: Przechył broni w bok i płynne wysunięcie 6-komorowego bębenka w lewo z obrotem,
    /// 2) 0.20–0.44: Dynamiczne szarpnięcie wyrzutnika (wypchnięcie pustych łusek) i swobodny obrót bębenka,
    /// 3) 0.44–0.70: Włożenie nowego ładunku / szybkoładowacza z wyraźnym impulsem osadzenia w komorach,
    /// 4) 0.70–0.85: Sprężysty ruch nadgarstka (CS2 wrist-flick) zatrzaskujący bębenek w ramie z dobiciem (EaseOutBack),
    /// 5) 0.85–1.00: Płynne wyhamowanie broni i bębenka dokładnie do pozycji bazowej.
    /// </summary>
    public void ApplyRevolverCs2ReloadPose(float t)
    {
        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm == null) return;

        if (_revolverCylinderTr == null)
            CacheRevolverCylinderForReload(vm);

        Vector3 shoulderPivot = new Vector3(0.16f, -0.22f, -0.46f);
        Vector3 euler;
        Vector3 extraPos;

        // Kluczowe pozy broni
        Vector3 swingOutRot = new Vector3(-16f, -14f, 38f);
        Vector3 swingOutPos = new Vector3(0.052f, -0.014f, 0.024f);

        Vector3 ejectPeakRot = new Vector3(-34f, -10f, 44f);
        Vector3 ejectPeakPos = new Vector3(0.060f, 0.036f, -0.022f);

        Vector3 loadReadyRot = new Vector3(14f, -16f, 34f);
        Vector3 loadReadyPos = new Vector3(0.048f, -0.042f, 0.018f);

        Vector3 loadSeatRot = new Vector3(4f, -13f, 30f);
        Vector3 loadSeatPos = new Vector3(0.044f, -0.010f, 0.008f);

        Vector3 snapFlickRot = new Vector3(-10f, 8f, -14f);
        Vector3 snapFlickPos = new Vector3(-0.018f, 0.016f, 0.012f);

        // Parametry ruchu wyodrębnionego bębenka (Revolver_Model ma rotY=180°, więc +X lokalnie = w lewo gracza)
        float cylSwing = 0f;     // 0 = w ramie, 1 = w pełni wysunięty na bok
        float cylSpinDeg = 0f;   // obrót bębenka wokół własnej osi (Z lokalnie)
        float cylSeatPush = 0f;  // osiowe dobicie ładunku do bębenka

        if (t < 0.20f)
        {
            // Faza 1 (0.00–0.20): przechył rewolweru i wysunięcie bębenka
            float u = EaseInOutCubic(t / 0.20f);
            euler = EvalCubicBezier(Vector3.zero, new Vector3(-12f, -6f, 16f), new Vector3(-18f, -13f, 34f), swingOutRot, u);
            extraPos = EvalCubicBezier(Vector3.zero, new Vector3(0.022f, 0.008f, 0.010f), new Vector3(0.046f, -0.008f, 0.022f), swingOutPos, u);
            cylSwing = EaseOutCubic(Mathf.Clamp01((t - 0.06f) / 0.14f));
            cylSpinDeg = 120f * cylSwing;
        }
        else if (t < 0.44f)
        {
            // Faza 2 (0.20–0.44): energiczne wyrzucenie pustych łusek (impuls do góry/tyłu) i przejście do ładowania
            float u = (t - 0.20f) / 0.24f;
            if (u < 0.42f)
            {
                float k = EaseOutCubic(u / 0.42f);
                euler = EvalCubicBezier(swingOutRot, new Vector3(-28f, -12f, 42f), new Vector3(-36f, -10f, 45f), ejectPeakRot, k);
                extraPos = EvalCubicBezier(swingOutPos, new Vector3(0.058f, 0.018f, -0.006f), new Vector3(0.062f, 0.040f, -0.026f), ejectPeakPos, k);
            }
            else
            {
                float k = EaseInOutCubic((u - 0.42f) / 0.58f);
                euler = EvalCubicBezier(ejectPeakRot, new Vector3(-12f, -13f, 40f), new Vector3(12f, -15f, 35f), loadReadyRot, k);
                extraPos = EvalCubicBezier(ejectPeakPos, new Vector3(0.054f, -0.008f, 0.002f), new Vector3(0.050f, -0.044f, 0.018f), loadReadyPos, k);
            }
            cylSwing = 1f;
            cylSpinDeg = 120f + 180f * EaseInOutCubic(u);
        }
        else if (t < 0.70f)
        {
            // Faza 3 (0.44–0.70): włożenie nowego ładunku / szybkoładowacza z wyraźnym dobiciem w komory
            float u = (t - 0.44f) / 0.26f;
            if (u < 0.46f)
            {
                float k = EaseInOutCubic(u / 0.46f);
                euler = Vector3.Lerp(loadReadyRot, new Vector3(18f, -16f, 35f), k);
                extraPos = Vector3.Lerp(loadReadyPos, new Vector3(0.048f, -0.052f, 0.022f), k);
                cylSpinDeg = 300f;
            }
            else
            {
                float k = EaseOutBack((u - 0.46f) / 0.54f);
                euler = Vector3.LerpUnclamped(new Vector3(18f, -16f, 35f), loadSeatRot, k);
                extraPos = Vector3.LerpUnclamped(new Vector3(0.048f, -0.052f, 0.022f), loadSeatPos, k);
                cylSeatPush = Mathf.Sin(Mathf.Clamp01((u - 0.46f) / 0.35f) * Mathf.PI);
                cylSpinDeg = 300f + 30f * Mathf.Clamp01((u - 0.46f) / 0.54f);
            }
            cylSwing = 1f;
        }
        else if (t < 0.85f)
        {
            // Faza 4 (0.70–0.85): CS2 wrist-flick — zdecydowane zatrzaśnięcie bębenka w ramie ze sprężystym dobiciem!
            float u = (t - 0.70f) / 0.15f;
            float snap = EaseOutBack(u);
            euler = Vector3.LerpUnclamped(loadSeatRot, snapFlickRot, snap);
            extraPos = Vector3.LerpUnclamped(loadSeatPos, snapFlickPos, snap);

            // Bębenek zatrzaskuje się szybko w pierwszej połowie ruchu nadgarstka
            float closeT = EaseOutBack(Mathf.Clamp01(u / 0.65f));
            cylSwing = Mathf.Clamp01(1f - closeT);
            cylSpinDeg = 330f + 30f * Mathf.Clamp01(u / 0.65f);
        }
        else
        {
            // Faza 5 (0.85–1.00): płynne wyhamowanie dokładnie do pozycji celowania (Vector3.zero / Quaternion.identity)
            float u = EaseInOutCubic((t - 0.85f) / 0.15f);
            euler = EvalCubicBezier(snapFlickRot, new Vector3(-4f, 3f, -5f), new Vector3(1.5f, -1f, 2f), Vector3.zero, u);
            extraPos = EvalCubicBezier(snapFlickPos, new Vector3(-0.008f, 0.008f, 0.006f), new Vector3(0.003f, 0.002f, -0.002f), Vector3.zero, u);
            cylSwing = 0f;
            cylSpinDeg = 360f;
        }

        Quaternion targetRot = Quaternion.Euler(euler);
        Vector3 targetPos = shoulderPivot + (targetRot * -shoulderPivot) + extraPos;

        if (t < 0.10f)
        {
            float blendIn = EaseOutCubic(t / 0.10f);
            targetPos = Vector3.Lerp(_reloadStartPos, targetPos, blendIn);
            targetRot = Quaternion.Slerp(_reloadStartRot, targetRot, blendIn);
        }

        vm.localPosition = targetPos;
        vm.localRotation = targetRot;

        // Aplikujemy animację wyodrębnionego bębenka (wysunięcie w bok po łuku dźwigni + obrót + impuls osadzenia)
        if (_revolverCylinderTr != null)
        {
            Vector3 cylOffset = new Vector3(
                0.054f * cylSwing,
                -0.016f * cylSwing + 0.008f * Mathf.Sin(cylSwing * Mathf.PI),
                -0.010f * cylSeatPush);
            _revolverCylinderTr.localPosition = _revolverCylinderBasePos + cylOffset;
            _revolverCylinderTr.localRotation = _revolverCylinderBaseRot * Quaternion.Euler(0f, 0f, cylSpinDeg);

            if (_revolverSpeedloaderAttTr != null)
                _revolverSpeedloaderAttTr.localPosition = _revolverSpeedloaderBasePos + cylOffset;
            if (_revolverHeavyMagAttTr != null)
                _revolverHeavyMagAttTr.localPosition = _revolverHeavyMagBasePos + cylOffset;
        }
    }

    private static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private void ResetReloadViewModelPose()
    {
        _reloadStartPos = Vector3.zero;
        _reloadStartRot = Quaternion.identity;

        if (_revolverCylinderTr != null)
        {
            _revolverCylinderTr.localPosition = _revolverCylinderBasePos;
            _revolverCylinderTr.localRotation = _revolverCylinderBaseRot;
            _revolverCylinderTr = null;
        }
        if (_revolverSpeedloaderAttTr != null)
        {
            _revolverSpeedloaderAttTr.localPosition = _revolverSpeedloaderBasePos;
            _revolverSpeedloaderAttTr = null;
        }
        if (_revolverHeavyMagAttTr != null)
        {
            _revolverHeavyMagAttTr.localPosition = _revolverHeavyMagBasePos;
            _revolverHeavyMagAttTr = null;
        }

        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm != null)
        {
            vm.localPosition = Vector3.zero;
            vm.localRotation = Quaternion.identity;

            Transform leftArm = vm.Find("Player_FPP_LeftArm_Instance");
            if (leftArm != null)
            {
                leftArm.localPosition = RifleLeftArmRestPos;
                leftArm.localRotation = Quaternion.Euler(RifleLeftArmRestEuler);
            }
        }
    }

    private void CancelReload()
    {
        if (_reloadCoroutine != null)
        {
            StopCoroutine(_reloadCoroutine);
            _reloadCoroutine = null;
        }

        ResetReloadViewModelPose();

        if (IsReloading)
        {
            IsReloading = false;
            ReloadProgress = 0f;
            NotifyAmmoStateChanged();
        }
    }

    private float GetEquipDrawDelayForSlot(WeaponSlotData weaponData)
    {
        if (weaponData == null)
            return Mathf.Max(0f, equipDrawDelay);

        switch (weaponData.slotType)
        {
            case HotbarSlotType.MeleeWeapon:
                return Mathf.Max(0f, meleeEquipDrawDelay);
            case HotbarSlotType.PrimaryWeapon:
                return Mathf.Max(0f, primaryEquipDrawDelay);
            case HotbarSlotType.SecondaryWeapon:
                return Mathf.Max(0f, sidearmEquipDrawDelay);
            default:
                return Mathf.Max(0f, equipDrawDelay);
        }
    }

    private void HandleActiveWeaponChanged(int slotIndex, WeaponSlotData weaponData)
    {
        if (_lastFirearmSlotIndex >= 0)
            _savedMagAmmoBySlot[_lastFirearmSlotIndex] = CurrentAmmoInMag;

        CancelShotgunPumpAction();
        CancelReload();
        _currentBloomSpread = 0f;

        // Blokada ataku / strzału na czas fazy wyciągania (dobycia) broni po każdej zmianie slotu lub podniesieniu nowej broni
        float drawDelay = GetEquipDrawDelayForSlot(weaponData);
        _equipLockUntil = Time.time + drawDelay;
        _nextFireTime = Mathf.Max(_nextFireTime, _equipLockUntil);
        _nextMeleeTime = Mathf.Max(_nextMeleeTime, _equipLockUntil);

        bool isFirearm = weaponData != null && weaponData.usesAmmo;
        bool isNewWeaponInSlot = !_savedWeaponDataBySlot.TryGetValue(slotIndex, out WeaponSlotData prevData) || prevData != weaponData;
        bool isFirstPickup = isFirearm && (isNewWeaponInSlot || !_savedMagAmmoBySlot.ContainsKey(slotIndex));

        ApplyWeaponSlotConfig(weaponData, refillMag: isFirstPickup);

        if (isFirearm)
        {
            if (!isFirstPickup && _savedMagAmmoBySlot.TryGetValue(slotIndex, out int savedAmmo))
                CurrentAmmoInMag = Mathf.Clamp(savedAmmo, 0, magazineCapacity);

            _savedWeaponDataBySlot[slotIndex] = weaponData;
            _savedMagAmmoBySlot[slotIndex] = CurrentAmmoInMag;
            _lastFirearmSlotIndex = slotIndex;
        }
        else
        {
            _lastFirearmSlotIndex = -1;
        }

        NotifyAmmoStateChanged();
    }

    private void ApplyWeaponSlotConfig(WeaponSlotData weaponData, bool refillMag)
    {
        if (weaponModel != null)
        {
            bool isSharedHolder = hotbarController != null && weaponModel == hotbarController.WeaponHolder;
            if (!isSharedHolder)
            {
                // Ukrywamy stary bazowy model broni palnej, gdy gracz trzyma pałkę; wspólny WeaponHolder pozostaje aktywny
                weaponModel.gameObject.SetActive(weaponData != null && weaponData.usesAmmo);
            }
        }

        if (weaponData == null || !weaponData.usesAmmo)
        {
            ApplyGunsmithBatBonusesOnce();
            return;
        }

        CaptureGunsmithBaseFirearmStats();

        // Zachowujemy mnożnik obrażeń z kart Level-Up (DamagePercent), jeśli gracz zdobył ulepszenia w trakcie rundy
        if (_lastAppliedWeaponDamage > 0.01f && Mathf.Abs(damage - _lastAppliedWeaponDamage) > 0.005f)
            _runDamageMultiplier *= (damage / _lastAppliedWeaponDamage);

        if (_gunsmithFireRateMult > 0.01f)
            fireRate /= _gunsmithFireRateMult;

        GunsmithWeaponId gId;
        if (weaponData.ammoType == AmmoType.Shotgun)
        {
            gId = weaponData.displayName.IndexOf("Obrzyn", StringComparison.OrdinalIgnoreCase) >= 0
                ? GunsmithWeaponId.SawedOff
                : GunsmithWeaponId.NovaShotgun;
        }
        else if (weaponData.ammoType == AmmoType.Pistol
            && !string.IsNullOrEmpty(weaponData.displayName)
            && weaponData.displayName.IndexOf("Rewolwer", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            gId = GunsmithWeaponId.Revolver;
        }
        else
        {
            gId = weaponData.ammoType == AmmoType.Rifle ? GunsmithWeaponId.Rifle : GunsmithWeaponId.Pistol;
        }

        _activeGunsmithWeaponId = gId;
        bool isShotgunWeapon = weaponData.ammoType == AmmoType.Shotgun;
        bool isRifleWeapon = weaponData.ammoType == AmmoType.Rifle;
        bool isRevolver = gId == GunsmithWeaponId.Revolver;

        // Tryb Roguelike Arena: sprawdzamy czy w aktywnym slocie jest wylosowana instancja broni z afiksami
        int activeIdx = hotbarController != null ? hotbarController.ActiveSlotIndex : -1;
        _activeRoguelikeInstance = RoguelikeArenaManager.IsRoguelikeMode && activeIdx >= 0
            ? RoguelikeArenaManager.Instance.GetEquippedInstance(activeIdx)
            : null;

        // Jedno źródło prawdy (GunsmithProgression.ComputeWeaponStats): 100% zgodności obrażeń i statystyk z UI Rusznikarza!
        GunsmithWeaponComputedStats baseRef = GunsmithProgression.GetBaseStats(gId);
        GunsmithWeaponComputedStats finalStats = GunsmithProgression.ComputeWeaponStats(
            gId,
            previewOverrideId: null,
            includeSkillTree: true,
            ignoreGunsmithAttachments: RoguelikeArenaManager.IsRoguelikeMode);

        float computedDamage = finalStats.damage;
        float computedRoF = finalStats.attackSpeedOrFireRate;
        int computedMag = finalStats.magazineCapacity;
        float computedReload = finalStats.reloadTime;
        float computedRecoilMult = finalStats.recoilMultiplier;
        float computedSpreadMult = finalStats.spreadMultiplier;
        bool computedSuppressed = finalStats.isSuppressed;

        if (_activeRoguelikeInstance != null && _activeRoguelikeInstance.weaponId == gId)
        {
            computedDamage = _activeRoguelikeInstance.damage;
            computedRoF = _activeRoguelikeInstance.fireRate;
            computedMag = _activeRoguelikeInstance.magazineCapacity;
            computedReload = _activeRoguelikeInstance.reloadTime;
            computedRecoilMult = _activeRoguelikeInstance.recoilMultiplier;
            computedSpreadMult = _activeRoguelikeInstance.spreadMultiplier;
            computedSuppressed = _activeRoguelikeInstance.isSuppressed;
        }

        isShotgunShellReload = isShotgunWeapon;
        baseShotgunPellets = Mathf.Max(1, baseRef.pelletCount);

        _gunsmithDamageDelta = computedDamage - baseRef.damage;
        _gunsmithFireRateMult = Mathf.Max(0.5f, computedRoF / Mathf.Max(0.1f, baseRef.attackSpeedOrFireRate));
        _gunsmithRecoilMult = Mathf.Clamp(computedRecoilMult, 0.20f, 1.5f);
        _gunsmithSpreadMult = Mathf.Clamp(computedSpreadMult, 0.20f, 1.5f);
        _gunsmithIsSuppressed = computedSuppressed;

        damage = computedDamage * _runDamageMultiplier;
        _lastAppliedWeaponDamage = damage;

        float runRoFBonusFactor = _baseFirearmFireRate > 0.01f ? (fireRate / _baseFirearmFireRate) : 1f;
        _baseFirearmFireRate = baseRef.attackSpeedOrFireRate;
        fireRate = baseRef.attackSpeedOrFireRate * runRoFBonusFactor * _gunsmithFireRateMult;

        float weaponBaseRecoilDist = isRifleWeapon ? 0.056f : 0.072f;
        float weaponBaseRecoilPitch = isRifleWeapon ? 5.4f : 7.8f;
        recoilDistance = weaponBaseRecoilDist * _gunsmithRecoilMult;
        recoilPitchAngle = weaponBaseRecoilPitch * _gunsmithRecoilMult;
        spreadAngle = baseRef.baseSpreadDegrees * _gunsmithSpreadMult;

        currentAmmoType = weaponData.ammoType;
        magazineCapacity = isRevolver && _activeRoguelikeInstance == null
            ? Mathf.Max(1, weaponData.magazineCapacity)
            : Mathf.Max(1, computedMag + _bonusMagazineCapacity);
        reloadDuration = Mathf.Max(0.22f, computedReload * _reloadTimeMultiplier);

        if (refillMag)
            CurrentAmmoInMag = magazineCapacity;
        else
            CurrentAmmoInMag = Mathf.Clamp(CurrentAmmoInMag, 0, magazineCapacity);
    }

    private void CaptureGunsmithBaseFirearmStats()
    {
        if (_gunsmithBaseCaptured)
            return;

        _gunsmithBaseCaptured = true;
        _baseFirearmDamage = damage;
        _baseFirearmFireRate = fireRate;
        _baseRecoilDistance = recoilDistance;
        _baseRecoilPitchAngle = recoilPitchAngle;
        _baseSpreadAngle = spreadAngle;
    }

    private bool IsUsingKatana => hotbarController != null && hotbarController.IsKatanaSelected;

    private void ApplyGunsmithBatBonusesOnce()
    {
        if (RoguelikeArenaManager.IsRoguelikeMode)
        {
            int meleeIdx = (int)HotbarSlotType.MeleeWeapon;
            _activeRoguelikeInstance = RoguelikeArenaManager.Instance.GetEquippedInstance(meleeIdx);
            if (_activeRoguelikeInstance != null && _activeRoguelikeInstance.IsMelee)
            {
                meleeDamage = _activeRoguelikeInstance.damage;
                meleeSwingCooldown = Mathf.Max(0.20f, 1f / Mathf.Max(0.5f, _activeRoguelikeInstance.fireRate));
                meleeKnockback = 0.45f * _activeRoguelikeInstance.knockbackMultiplier;
                return;
            }
        }

        if (_gunsmithMeleeApplied && _lastAppliedMeleeWeaponId == (IsUsingKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat))
            return;

        _gunsmithMeleeApplied = true;
        GunsmithWeaponId meleeId = IsUsingKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat;
        _lastAppliedMeleeWeaponId = meleeId;
        GunsmithWeaponComputedStats meleeStats = GunsmithProgression.ComputeWeaponStats(
            meleeId,
            previewOverrideId: null,
            includeSkillTree: true,
            ignoreGunsmithAttachments: RoguelikeArenaManager.IsRoguelikeMode);

        // Jedno źródło prawdy: obrażenia i szybkość broni białej 100% zgodne z UI Rusznikarza
        meleeDamage = meleeStats.damage;
        if (IsUsingKatana)
            meleeRange += 0.35f;
        meleeSwingCooldown = Mathf.Max(0.20f, 1f / Mathf.Max(0.5f, meleeStats.attackSpeedOrFireRate));
        meleeKnockback = 0.45f * meleeStats.knockbackMultiplier;
        meleeStunChance = Mathf.Clamp01(meleeStats.meleeStunBonus);
    }

    private void PerformMeleeSwing()
    {
        Transform origin = _cam != null ? _cam.transform : transform;

        // Naprzemienne zamachy pałką (prawa -> lewa -> prawa); po dłuższej przerwie (>1.5s) zaczynamy od prawej
        if (Time.time - _lastMeleeSwingTime > 1.5f)
            _nextMeleeFromLeft = false;

        bool swingFromLeft = _nextMeleeFromLeft;
        _nextMeleeFromLeft = !_nextMeleeFromLeft;
        _lastMeleeSwingTime = Time.time;

        if (_meleeSwingCoroutine != null)
            StopCoroutine(_meleeSwingCoroutine);
        _meleeSwingCoroutine = StartCoroutine(AnimateMeleeViewModelRoutine(swingFromLeft));
        OnMeleeSwingStarted?.Invoke(swingFromLeft);

        AudioClip swingClip = PickRandomClip(meleeSwingClipVariants, meleeSwingClip);
        if (swingClip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = UnityEngine.Random.Range(0.92f, 1.10f);
            weaponAudioSource.PlayOneShot(swingClip, 0.78f);
        }

        Collider[] hits = Physics.OverlapSphere(origin.position, meleeRange, hitLayers, QueryTriggerInteraction.Ignore);
        List<ZombieEnemy> candidates = new List<ZombieEnemy>();
        HashSet<ZombieEnemy> seen = new HashSet<ZombieEnemy>();

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i];
            if (col == null) continue;
            if (col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null) continue;

            ZombieEnemy zombie = col.GetComponentInParent<ZombieEnemy>();
            if (zombie == null || zombie.IsDead || !seen.Add(zombie))
                continue;

            Vector3 toEnemy = (zombie.transform.position + Vector3.up * 0.9f) - origin.position;
            float dist = toEnemy.magnitude;
            if (dist > meleeRange)
                continue;

            float angle = Vector3.Angle(origin.forward, toEnemy.normalized);
            if (angle <= meleeHitArcAngle * 0.5f || dist <= 1.25f)
            {
                candidates.Add(zombie);
            }
        }

        // Sortujemy od najbliższego i trafiamy do meleeMaxTargets wrogów naraz (Cleave)
        candidates.Sort((a, b) =>
            Vector3.SqrMagnitude(a.transform.position - origin.position)
                .CompareTo(Vector3.SqrMagnitude(b.transform.position - origin.position)));

        int maxHits = Mathf.Max(1, meleeMaxTargets);
        int hitCount = Mathf.Min(maxHits, candidates.Count);

        AudioClip hitClip = PickRandomClip(meleeHitClipVariants, meleeHitClip);
        if (hitCount > 0 && hitClip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
            weaponAudioSource.PlayOneShot(hitClip, 0.86f);
        }

        bool katanaActive = IsUsingKatana;
        bool allowMeleeBlood = katanaActive || GunsmithProgression.HasSharpBatAttachment();
        bool allowMeleeDismember = katanaActive;
        bool isBluntBat = !katanaActive;

        RoguelikeWeaponInstance rMelee = (_activeRoguelikeInstance != null && _activeRoguelikeInstance.IsMelee)
            ? _activeRoguelikeInstance
            : null;

        for (int i = 0; i < hitCount; i++)
        {
            ZombieEnemy zombie = candidates[i];
            Vector3 meleeHitPos = zombie.transform.position + Vector3.up * 1.15f;
            Vector3 meleeDir = (meleeHitPos - origin.position).normalized;

            float dealtMeleeDmg = meleeDamage;
            bool isMeleeCrit = false;
            if (rMelee != null && rMelee.critChance > 0f && UnityEngine.Random.value <= rMelee.critChance)
            {
                isMeleeCrit = true;
                dealtMeleeDmg *= Mathf.Max(1.25f, rMelee.critDamageMultiplier);
            }

            bool killed = zombie.TakeDamage(
                dealtMeleeDmg,
                meleeHitPos,
                meleeDir,
                isHeadshot: isMeleeCrit,
                isMelee: true,
                allowBlood: allowMeleeBlood,
                allowDismemberment: allowMeleeDismember,
                isBluntImpact: isBluntBat
            );
            Color popupCol = isMeleeCrit ? new Color(1f, 0.35f, 0.15f, 1f) : meleeDamageColor;
            DamageNumberPopup.Spawn(zombie.transform.position + Vector3.up * 1.5f, dealtMeleeDmg, popupCol, isMeleeCrit ? 1.35f : 1.1f);
            HitmarkerUI.ShowHit(isHeadshot: isMeleeCrit, isKill: killed);

            if (!killed)
            {
                if (meleeKnockback > 0f)
                {
                    Vector3 push = zombie.transform.position - origin.position;
                    push.y = 0f;
                    if (push.sqrMagnitude > 0.001f) push.Normalize();
                    else push = origin.forward;

                    zombie.ApplyTrapImpact(0.7f, 0.22f, push * meleeKnockback);
                }

                if (meleeStunChance > 0f && UnityEngine.Random.value <= meleeStunChance)
                {
                    zombie.ApplyStun(meleeStunDuration);
                }

                if (rMelee != null && rMelee.freezeChance > 0f && UnityEngine.Random.value <= rMelee.freezeChance)
                {
                    zombie.ApplyFreeze(freezeSlowFactor, freezeDuration);
                }

                float skillSlow = PlayerProgression.GetSkillSlowPercent();
                if (skillSlow > 0f)
                {
                    zombie.ApplySkillSlow(skillSlow, 2.5f);
                }
            }

            if (killed)
            {
                ApplyVampirismHeal(zombie.transform.position);
                if (rMelee != null && rMelee.lifestealOnKill > 0f && playerStats != null)
                {
                    float rHeal = playerStats.HealAndReturnAmount(rMelee.lifestealOnKill);
                    if (rHeal > 0.01f)
                        DamageNumberPopup.Spawn(zombie.transform.position + Vector3.up * 1.9f, rHeal, new Color(0.25f, 1f, 0.45f, 1f), 1.0f);
                }
            }
        }
    }

    private void ApplyVampirismHeal(Vector3 enemyWorldPos)
    {
        if (lifesteal <= 0f || playerStats == null)
            return;

        float healed = playerStats.HealAndReturnAmount(lifesteal);
        if (healed > 0.01f)
        {
            DamageNumberPopup.SpawnLabel(
                enemyWorldPos + Vector3.up * 1.95f,
                $"+{healed:0.#} HP",
                new Color(0.25f, 1f, 0.45f, 1f),
                1.0f
            );
        }
    }

    private IEnumerator AnimateMeleeViewModelRoutine(bool fromLeft)
    {
        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;

        if (vm == null)
            yield break;

        // Obrót wokół punktu barku/łokcia (poza kamerą u dołu po prawej stronie) zamiast wokół dłoni:
        // dzięki temu przedramię pozostaje zakotwiczone przy ciele gracza i nigdy nie "odrywa się" na ekranie.
        Vector3 shoulderPivot = new Vector3(0.16f, -0.22f, -0.46f);
        Vector3 initialBobOffset = vm.localPosition;
        Quaternion startRot = Quaternion.identity;

        Quaternion windupRot;
        Quaternion strikeRot;
        Quaternion followRot;
        Vector3 windupExtra;
        Vector3 strikeExtra;
        Vector3 followExtra;

        if (fromLeft)
        {
            // Zamach z lewej strony po łuku wokół barku -> cięcie w prawo-przód
            windupRot = Quaternion.Euler(-12f, -26f, 18f);
            strikeRot = Quaternion.Euler(26f, 20f, -14f);
            followRot = Quaternion.Euler(30f, 24f, -16f);

            windupExtra = new Vector3(-0.02f, 0.015f, 0.01f);
            strikeExtra = new Vector3(0.015f, -0.015f, 0.055f);
            followExtra = new Vector3(0.020f, -0.020f, 0.035f);
        }
        else
        {
            // Zamach z prawej strony po łuku wokół barku -> cięcie w lewo-przód
            windupRot = Quaternion.Euler(-14f, 14f, -12f);
            strikeRot = Quaternion.Euler(28f, -24f, 16f);
            followRot = Quaternion.Euler(32f, -28f, 18f);

            windupExtra = new Vector3(0.012f, 0.018f, -0.010f);
            strikeExtra = new Vector3(-0.020f, -0.018f, 0.055f);
            followExtra = new Vector3(-0.026f, -0.022f, 0.035f);
        }

        void ApplyShoulderPivotedPose(Quaternion rot, Vector3 extraOffset, float bobWeight)
        {
            vm.localRotation = rot;
            vm.localPosition = shoulderPivot + (rot * -shoulderPivot) + extraOffset + initialBobOffset * bobWeight;
        }

        // Faza 1: Wind-up (0.070 s)
        float t = 0f;
        const float windupTime = 0.070f;
        while (t < windupTime && vm != null)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / windupTime));
            ApplyShoulderPivotedPose(
                Quaternion.Slerp(startRot, windupRot, k),
                Vector3.Lerp(Vector3.zero, windupExtra, k),
                1f - k
            );
            yield return null;
        }

        // Faza 2: Dynamiczne cięcie po łuku (0.095 s)
        t = 0f;
        const float strikeTime = 0.095f;
        while (t < strikeTime && vm != null)
        {
            t += Time.deltaTime;
            float raw = Mathf.Clamp01(t / strikeTime);
            float k = raw < 0.5f ? 2f * raw * raw : 1f - Mathf.Pow(-2f * raw + 2f, 2f) * 0.5f;
            Vector3 arc = new Vector3(0f, Mathf.Sin(raw * Mathf.PI) * 0.012f, Mathf.Sin(raw * Mathf.PI) * 0.032f);
            ApplyShoulderPivotedPose(
                Quaternion.Slerp(windupRot, strikeRot, k),
                Vector3.Lerp(windupExtra, strikeExtra, k) + arc,
                0f
            );
            yield return null;
        }

        // Faza 3a: Krótkie wyhamowanie po uderzeniu (0.055 s)
        t = 0f;
        const float followTime = 0.055f;
        while (t < followTime && vm != null)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / followTime), 2f);
            ApplyShoulderPivotedPose(
                Quaternion.Slerp(strikeRot, followRot, k),
                Vector3.Lerp(strikeExtra, followExtra, k),
                0f
            );
            yield return null;
        }

        // Faza 3b: Miękki powrót do spoczynku i bobbingu (0.185 s)
        t = 0f;
        const float returnTime = 0.185f;
        while (t < returnTime && vm != null)
        {
            t += Time.deltaTime;
            float raw = Mathf.Clamp01(t / returnTime);
            float k = Mathf.SmoothStep(0f, 1f, raw);
            ApplyShoulderPivotedPose(
                Quaternion.Slerp(followRot, startRot, k),
                Vector3.Lerp(followExtra, Vector3.zero, k),
                0f
            );
            yield return null;
        }

        if (vm != null)
        {
            vm.localRotation = startRot;
            vm.localPosition = Vector3.zero;
        }
        _meleeSwingCoroutine = null;
    }

    private void HandleReserveAmmoChanged(AmmoType type, int newAmount)
    {
        if (type == currentAmmoType)
        {
            NotifyAmmoStateChanged();
            if (magazineCapacity > 0 && newAmount == 0 && CurrentAmmoInMag > 0)
                FPS.Systems.Audio.ArenaAnnouncer.NotifyLastMagazine();
        }
    }

    public void NotifyAmmoStateChanged()
    {
        OnAmmoStateChanged?.Invoke(CurrentAmmoInMag, magazineCapacity, ReserveAmmo, IsReloading, ReloadProgress);
    }

    private void Shoot()
    {
        Transform originTransform = _cam != null ? _cam.transform : transform;
        int multishotPellets = Mathf.Clamp(pelletCount, 1, 3);
        int shots = isShotgunShellReload
            ? Mathf.Max(1, baseShotgunPellets + (multishotPellets - 1) * 2)
            : multishotPellets;
        float pelletDmgMult = multishotPellets == 1 ? 1f : (multishotPellets == 2 ? multishotTwoPelletDamageScale : multishotThreePelletDamageScale);

        Vector3 visualStart = GetMuzzleWorldPosition(originTransform);

        for (int i = 0; i < shots; i++)
        {
            float fanYaw = (!isShotgunShellReload && shots > 1) ? (i - (shots - 1) * 0.5f) * multishotFanSpreadAngle : 0f;
            Vector3 shootDirection = GetShotDirection(originTransform, shots > 1, fanYaw);
            FireSingleRay(originTransform.position, shootDirection, visualStart, pelletDmgMult);
        }

        // Narastanie rozrzutu (bloom) przy kolejnych szybkich strzałach / ogniu ciągłym
        AddShotSpreadBloom();
        ApplyRecoilKick();
        if (!_gunsmithIsSuppressed)
            TriggerMuzzleFlash(visualStart, originTransform.rotation);
        OnFirearmShot?.Invoke();

        AudioClip activeShotClip;
        float activeVolume = shootVolume;
        if (_gunsmithIsSuppressed)
        {
            activeShotClip = currentAmmoType == AmmoType.Rifle
                ? PickRandomClip(rifleSuppressedClipVariants, rifleShootClip)
                : PickRandomClip(pistolSuppressedClipVariants, shootClip);
            activeVolume = shootVolume * 0.62f;
        }
        else
        {
            activeShotClip = currentAmmoType == AmmoType.Rifle
                ? PickRandomClip(rifleShootClipVariants, rifleShootClip != null ? rifleShootClip : shootClip)
                : PickRandomClip(shootClipVariants, shootClip);
        }

        if (activeShotClip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            weaponAudioSource.PlayOneShot(activeShotClip, activeVolume);
        }

        // Animacja pump-action po każdym strzale ze strzelby (Nova / Obrzyn)
        if (isShotgunShellReload)
        {
            float maxCycleDur = Mathf.Clamp((1f / Mathf.Max(0.4f, fireRate)) - 0.14f, 0.24f, 0.44f);
            TriggerShotgunPumpAction(delayBeforePump: 0.10f, cycleDuration: maxCycleDur);
        }
    }

    private void TriggerShotgunPumpAction(float delayBeforePump, float cycleDuration)
    {
        CancelShotgunPumpAction();
        _pumpActionCoroutine = StartCoroutine(ShotgunPumpActionRoutine(delayBeforePump, cycleDuration, playAudio: true));
    }

    public void CancelShotgunPumpAction()
    {
        if (_pumpActionCoroutine != null)
        {
            StopCoroutine(_pumpActionCoroutine);
            _pumpActionCoroutine = null;
        }

        if (_pumpForendTr != null)
            _pumpForendTr.localPosition = _pumpForendBaseLocalPos;
        if (_pumpExtraGripTr != null)
            _pumpExtraGripTr.localPosition = _pumpExtraGripBaseLocalPos;
        if (_pumpViewModelTr != null && !IsReloading)
        {
            _pumpViewModelTr.localPosition = Vector3.zero;
            _pumpViewModelTr.localRotation = Quaternion.identity;
        }

        _pumpForendTr = null;
        _pumpExtraGripTr = null;
        _pumpViewModelTr = null;
    }

    private void CacheShotgunPumpParts(Transform vm)
    {
        _pumpForendTr = null;
        _pumpExtraGripTr = null;
        _pumpViewModelTr = vm;
        if (vm == null) return;

        foreach (Transform t in vm.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "PumpForend" || t.name == "WoodForend" || t.name == "Shotgun_Pump")
            {
                _pumpForendTr = t;
                _pumpForendBaseLocalPos = t.localPosition;
            }
            else if (t.name == "TacticalForegrip")
            {
                _pumpExtraGripTr = t;
                _pumpExtraGripBaseLocalPos = t.localPosition;
            }
        }
    }

    private IEnumerator ShotgunPumpActionRoutine(float delayBeforePump, float cycleDuration, bool playAudio)
    {
        if (delayBeforePump > 0f)
            yield return new WaitForSeconds(delayBeforePump);

        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm == null || !isShotgunShellReload)
        {
            _pumpActionCoroutine = null;
            yield break;
        }

        CacheShotgunPumpParts(vm);
        bool isSawedOff = _activeGunsmithWeaponId == GunsmithWeaponId.SawedOff;
        float slideDistance = isSawedOff ? 0.068f : 0.098f;
        float dur = Mathf.Max(0.22f, cycleDuration);

        Vector3 vmBasePos = IsReloading ? _reloadStartPos : Vector3.zero;
        Quaternion vmBaseRot = IsReloading ? _reloadStartRot : Quaternion.identity;

        AudioClip rackSfx = rifleBoltRackClip != null ? rifleBoltRackClip : pistolSlideRackClip;
        bool playedBackClick = false;
        bool playedFwdClick = false;

        float elapsed = 0f;
        while (elapsed < dur)
        {
            if (vm == null || !isShotgunShellReload)
                break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);

            float slide01;
            float tilt01;

            if (t < 0.15f)
            {
                // Faza 1: lekkie przechylenie broni po odrzucie
                float u = EaseOutCubic(t / 0.15f);
                slide01 = 0f;
                tilt01 = u * 0.65f;
            }
            else if (t < 0.48f)
            {
                // Faza 2: energiczne ściągnięcie czółenka / pompki w tył
                if (playAudio && !playedBackClick && rackSfx != null && weaponAudioSource != null)
                {
                    playedBackClick = true;
                    weaponAudioSource.pitch = isSawedOff ? 0.94f : 0.82f;
                    weaponAudioSource.PlayOneShot(rackSfx, reloadVolume * 0.72f);
                }
                float u = EaseInOutCubic((t - 0.15f) / 0.33f);
                slide01 = u;
                tilt01 = Mathf.Lerp(0.65f, 1f, u);
            }
            else if (t < 0.58f)
            {
                // Faza 3: krótki stop w tylnym położeniu (wyrzut łuski)
                slide01 = 1f;
                tilt01 = 1f;
            }
            else if (t < 0.86f)
            {
                // Faza 4: zdecydowane popchnięcie pompki w przód i zaryglowanie
                if (playAudio && !playedFwdClick && rackSfx != null && weaponAudioSource != null)
                {
                    playedFwdClick = true;
                    weaponAudioSource.pitch = isSawedOff ? 1.08f : 0.96f;
                    weaponAudioSource.PlayOneShot(rackSfx, reloadVolume * 0.62f);
                }
                float u = EaseOutCubic((t - 0.58f) / 0.28f);
                slide01 = 1f - u;
                tilt01 = Mathf.Lerp(1f, 0.25f, u);
            }
            else
            {
                // Faza 5: miękki powrót broni do linii celowania
                float u = EaseInOutCubic((t - 0.86f) / 0.14f);
                slide01 = 0f;
                tilt01 = Mathf.Lerp(0.25f, 0f, u);
            }

            Vector3 slideDelta = new Vector3(0f, 0f, -slideDistance * slide01);
            if (_pumpForendTr != null)
                _pumpForendTr.localPosition = _pumpForendBaseLocalPos + slideDelta;
            if (_pumpExtraGripTr != null)
                _pumpExtraGripTr.localPosition = _pumpExtraGripBaseLocalPos + slideDelta;

            // Subtelny, fizyczny balans całej strzelby podczas przeładowania pompki
            Vector3 bodyOffset = new Vector3(
                0.008f * tilt01,
                -0.010f * tilt01 + 0.004f * slide01,
                -0.018f * slide01
            );
            Quaternion bodyRot = Quaternion.Euler(
                -5.5f * tilt01 - 2.5f * slide01,
                3.0f * tilt01,
                9.5f * tilt01
            );
            vm.localPosition = vmBasePos + bodyOffset;
            vm.localRotation = vmBaseRot * bodyRot;

            yield return null;
        }

        if (_pumpForendTr != null)
            _pumpForendTr.localPosition = _pumpForendBaseLocalPos;
        if (_pumpExtraGripTr != null)
            _pumpExtraGripTr.localPosition = _pumpExtraGripBaseLocalPos;
        if (vm != null)
        {
            vm.localPosition = vmBasePos;
            vm.localRotation = vmBaseRot;
        }

        _pumpForendTr = null;
        _pumpExtraGripTr = null;
        _pumpViewModelTr = null;
        _pumpActionCoroutine = null;
    }

    private Vector3 GetShotDirection(Transform origin, bool isMultishot, float fanYawOffset = 0f)
    {
        float effectiveSpread = ComputeCurrentSpreadAngle(isMultishot);
        Vector2 randomOffset = effectiveSpread > 0.001f
            ? UnityEngine.Random.insideUnitCircle * effectiveSpread
            : Vector2.zero;

        Quaternion spreadRotation = Quaternion.Euler(randomOffset.y, randomOffset.x + fanYawOffset, 0f);
        return (origin.rotation * spreadRotation) * Vector3.forward;
    }

    private float ComputeCurrentSpreadAngle(bool applyMultishotCone)
    {
        bool isRifle = currentAmmoType == AmmoType.Rifle;
        bool isShotgun = isShotgunShellReload || currentAmmoType == AmmoType.Shotgun;
        float baseHipSpread = isShotgun
            ? (_activeGunsmithWeaponId == GunsmithWeaponId.SawedOff ? 7.2f : 4.2f)
            : (isRifle ? 1.20f : 0.95f);

        // Kara do rozrzutu za poruszanie się, sprint oraz przebywanie w powietrzu
        float moveSpread = 0f;
        if (playerCharacterController != null)
        {
            Vector3 vel = playerCharacterController.velocity;
            float horizSpeed = new Vector2(vel.x, vel.z).magnitude;
            bool isGrounded = playerCharacterController.isGrounded;
            bool isSprinting = starterInputs != null && starterInputs.sprint && horizSpeed > 3.6f;

            if (!isGrounded)
            {
                moveSpread += isRifle ? 3.80f : 2.80f;
            }
            else if (isSprinting)
            {
                moveSpread += isRifle ? 3.20f : 2.35f;
            }
            else if (horizSpeed > 0.35f)
            {
                float walkT = Mathf.Clamp01(horizSpeed / 4.2f);
                moveSpread += (isRifle ? 1.55f : 1.10f) * walkT;
            }
        }

        float multishotExtra = applyMultishotCone ? 2.40f : 0f;
        float rawSpread = (baseHipSpread + moveSpread + multishotExtra) * _gunsmithSpreadMult + _currentBloomSpread;

        // Skupienie / celowanie na PPM (gdy nie stawiamy pułapki) wyraźnie zawęża stożek rozrzutu
        if (IsAimingFocus)
            rawSpread *= isRifle ? 0.58f : 0.62f;

        return Mathf.Clamp(rawSpread, 0.05f, 14f);
    }

    private void AddShotSpreadBloom()
    {
        bool isRifle = currentAmmoType == AmmoType.Rifle;
        float bloomStep = (isRifle ? 0.64f : 0.96f) * _gunsmithSpreadMult;
        float maxBloom = (isRifle ? 5.80f : 4.20f) * _gunsmithSpreadMult;

        if (IsAimingFocus)
        {
            bloomStep *= 0.72f;
            maxBloom *= 0.72f;
        }

        _currentBloomSpread = Mathf.Min(maxBloom, _currentBloomSpread + bloomStep);
        _bloomPauseUntil = Time.time + (isRifle ? 0.10f : 0.09f);
    }

    public WeaponFalloffProfile GetActiveFalloffProfile()
    {
        switch (_activeGunsmithWeaponId)
        {
            case GunsmithWeaponId.Rifle:       return rifleFalloff;
            case GunsmithWeaponId.NovaShotgun: return novaFalloff;
            case GunsmithWeaponId.SawedOff:    return sawedOffFalloff;
            case GunsmithWeaponId.Revolver:    return revolverFalloff;
            default:                           return pistolFalloff;
        }
    }

    public float EvaluateDamageFalloff(float distance)
    {
        return GetActiveFalloffProfile().Evaluate(distance);
    }

    private void FireSingleRay(Vector3 rayOrigin, Vector3 direction, Vector3 tracerStart, float pelletDamageMultiplier = 1f, int remainingRicochets = -1)
    {
        if (remainingRicochets < 0)
            remainingRicochets = _activeRoguelikeInstance != null ? _activeRoguelikeInstance.ricochetBounces : 0;

        Ray ray = new Ray(rayOrigin, direction);
        Vector3 tracerEnd = rayOrigin + direction * range;

        RaycastHit[] hits = Physics.RaycastAll(ray, range, hitLayers, QueryTriggerInteraction.Ignore);

        if (hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            HashSet<ZombieEnemy> hitZombiesThisPellet = new HashSet<ZombieEnemy>();
            int enemiesHit = 0;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];

                if (hit.collider.CompareTag("Player") || hit.collider.GetComponentInParent<PlayerStats>() != null)
                    continue;

                // Tarcza balistyczna Shield Zombie zatrzymuje pociski całkowicie (zero obrażeń i penetracji)
                FPS.Systems.Enemies.ZombieShieldBlock shield = hit.collider.GetComponentInParent<FPS.Systems.Enemies.ZombieShieldBlock>();
                if (shield != null && shield.IsBlocking)
                {
                    shield.OnBulletBlocked(hit.point, hit.normal);
                    tracerEnd = hit.point;
                    break;
                }

                ZombieEnemy zombie = hit.collider.GetComponentInParent<ZombieEnemy>();

                if (zombie != null)
                {
                    if (zombie.IsDead || !hitZombiesThisPellet.Add(zombie))
                        continue;

                    Bounds colBounds = hit.collider.bounds;
                    bool isHeadshot = colBounds.size.y > 0.2f
                        && hit.point.y >= (colBounds.min.y + colBounds.size.y * headshotHeightRatio);

                    // Hełm balistyczny (modyfikator rundy) blokuje mnożnik obrażeń krytycznych w głowę
                    bool helmetBlocked = isHeadshot && zombie.IsHeadshotBlockedByHelmet;
                    if (helmetBlocked)
                    {
                        isHeadshot = false;
                        zombie.OnArmorOrHelmetHit(hit.point, hit.normal, isHelmet: true);
                    }

                    // Headshoty wymagają odblokowania w Drzewku Umiejętności (0/5 = 1.00x, 1/5 = 1.10x .. 5/5 = 1.50x)
                    bool headshotActive = isHeadshot && FPS.Systems.PlayerProgression.IsHeadshotUnlocked;
                    float effectiveHeadshotMult = headshotActive ? FPS.Systems.PlayerProgression.GetHeadshotMultiplier() : 1.0f;
                    float falloffMult = EvaluateDamageFalloff(hit.distance);
                    float baseShotDamage = damage * pelletDamageMultiplier * falloffMult;

                    // Afiks Roguelike: Szansa na trafienie krytyczne i mnożnik Crit Damage
                    bool isRoguelikeCrit = _activeRoguelikeInstance != null
                        && _activeRoguelikeInstance.critChance > 0f
                        && UnityEngine.Random.value <= _activeRoguelikeInstance.critChance;
                    float critMult = isRoguelikeCrit ? Mathf.Max(1.25f, _activeRoguelikeInstance.critDamageMultiplier) : 1f;

                    float finalDamage = baseShotDamage * effectiveHeadshotMult * critMult;
                    bool killed = zombie.TakeDamage(finalDamage, hit.point, direction, headshotActive || isRoguelikeCrit, isMelee: false);
                    HitmarkerUI.ShowHit(headshotActive || isRoguelikeCrit, killed);

                    if (helmetBlocked)
                    {
                        DamageNumberPopup.SpawnLabel(
                            hit.point + Vector3.up * 0.3f,
                            $"HEŁM ({Mathf.RoundToInt(finalDamage)})",
                            new Color(0.55f, 0.85f, 1.0f, 1f),
                            1.05f
                        );
                    }
                    else if (isRoguelikeCrit)
                    {
                        DamageNumberPopup.SpawnLabel(
                            hit.point + Vector3.up * 0.34f,
                            $"CRIT {Mathf.RoundToInt(finalDamage)}!",
                            new Color(1f, 0.82f, 0.16f, 1f),
                            1.42f
                        );
                    }
                    else if (headshotActive)
                    {
                        DamageNumberPopup.SpawnLabel(
                            hit.point + Vector3.up * 0.3f,
                            $"{Mathf.RoundToInt(finalDamage)}!",
                            headshotDamageColor,
                            1.35f
                        );
                    }
                    else
                    {
                        DamageNumberPopup.Spawn(hit.point + Vector3.up * 0.25f, finalDamage, shotDamageNumberColor);
                    }

                    // Afiks Roguelike: Wybuchowe pociski AoE przy trafieniu
                    if (_activeRoguelikeInstance != null && _activeRoguelikeInstance.explosiveRadius > 0.1f)
                    {
                        TriggerExplosiveAoe(hit.point, finalDamage * _activeRoguelikeInstance.explosiveDamageRatio, _activeRoguelikeInstance.explosiveRadius, zombie);
                    }

                    // Efekty statusowe (Podpalenie / Zamrożenie — łączy karty Level-Up oraz afiks Roguelike)
                    if (!killed)
                    {
                        if (burnChance > 0f && UnityEngine.Random.value <= burnChance)
                        {
                            zombie.ApplyBurn(burnDamagePerTick, burnDuration);
                        }

                        float totalFreezeChance = Mathf.Clamp01(freezeChance + (_activeRoguelikeInstance != null ? _activeRoguelikeInstance.freezeChance : 0f));
                        if (totalFreezeChance > 0f && UnityEngine.Random.value <= totalFreezeChance)
                        {
                            zombie.ApplyFreeze(freezeSlowFactor, freezeDuration);
                            DamageNumberPopup.SpawnLabel(
                                hit.point + Vector3.up * 0.55f,
                                "MRÓZ",
                                new Color(0.35f, 0.9f, 1f, 1f),
                                0.95f
                            );
                        }

                        float skillSlow = PlayerProgression.GetSkillSlowPercent();
                        if (skillSlow > 0f)
                        {
                            zombie.ApplySkillSlow(skillSlow, 2.5f);
                        }
                    }

                    if (killed)
                    {
                        ApplyVampirismHeal(hit.point);
                        if (_activeRoguelikeInstance != null && _activeRoguelikeInstance.lifestealOnKill > 0f && playerStats != null)
                            playerStats.Heal(_activeRoguelikeInstance.lifestealOnKill);
                    }

                    enemiesHit++;
                    tracerEnd = hit.point;

                    if (enemiesHit > piercingCount)
                        break;
                }
                else
                {
                    tracerEnd = hit.point;
                    SpawnPooledImpact(hit.point, hit.normal);

                    // Afiks Roguelike: Wybuchowe pociski AoE również przy uderzeniu w ścianę/podłogę
                    if (_activeRoguelikeInstance != null && _activeRoguelikeInstance.explosiveRadius > 0.1f)
                    {
                        TriggerExplosiveAoe(hit.point, damage * pelletDamageMultiplier * _activeRoguelikeInstance.explosiveDamageRatio, _activeRoguelikeInstance.explosiveRadius, null);
                    }

                    // Afiks Roguelike: Rykoszet od ścian/przeszkód w kierunku pobliskiego wroga lub pod kątem odbicia
                    if (remainingRicochets > 0)
                    {
                        Vector3 bounceOrigin = hit.point + hit.normal * 0.06f;
                        Vector3 bounceDir = ComputeRicochetDirection(bounceOrigin, Vector3.Reflect(direction, hit.normal).normalized);
                        FireSingleRay(bounceOrigin, bounceDir, bounceOrigin, pelletDamageMultiplier * 0.85f, remainingRicochets - 1);
                    }
                    break;
                }
            }
        }

        StartCoroutine(SpawnTracerRoutine(tracerStart, tracerEnd));
    }

    private Vector3 ComputeRicochetDirection(Vector3 origin, Vector3 idealReflectedDir)
    {
        Collider[] nearby = Physics.OverlapSphere(origin, 18f, hitLayers, QueryTriggerInteraction.Ignore);
        ZombieEnemy best = null;
        float bestScore = -1f;
        for (int i = 0; i < nearby.Length; i++)
        {
            ZombieEnemy z = nearby[i].GetComponentInParent<ZombieEnemy>();
            if (z == null || z.IsDead) continue;
            Vector3 toZ = (z.transform.position + Vector3.up * 1.1f) - origin;
            float dist = toZ.magnitude;
            if (dist < 0.6f) continue;
            float dot = Vector3.Dot(idealReflectedDir, toZ / dist);
            if (dot < 0.25f) continue; // tylko przed kierunkiem odbicia
            float score = dot / (1f + dist * 0.12f);
            if (score > bestScore)
            {
                bestScore = score;
                best = z;
            }
        }
        return best != null ? ((best.transform.position + Vector3.up * 1.1f) - origin).normalized : idealReflectedDir;
    }

    private void TriggerExplosiveAoe(Vector3 center, float aoeDamage, float radius, ZombieEnemy directTarget)
    {
        Collider[] cols = Physics.OverlapSphere(center, radius, hitLayers, QueryTriggerInteraction.Ignore);
        HashSet<ZombieEnemy> hitSet = new HashSet<ZombieEnemy>();
        if (directTarget != null) hitSet.Add(directTarget);

        for (int i = 0; i < cols.Length; i++)
        {
            ZombieEnemy z = cols[i].GetComponentInParent<ZombieEnemy>();
            if (z == null || z.IsDead || !hitSet.Add(z)) continue;
            Vector3 pushDir = (z.transform.position - center).normalized;
            bool killed = z.TakeDamage(aoeDamage, z.transform.position + Vector3.up, pushDir, false, isMelee: false);
            DamageNumberPopup.Spawn(z.transform.position + Vector3.up * 1.4f, aoeDamage, new Color(1f, 0.45f, 0.12f, 1f));
            if (killed && _activeRoguelikeInstance != null && _activeRoguelikeInstance.lifestealOnKill > 0f && playerStats != null)
                playerStats.Heal(_activeRoguelikeInstance.lifestealOnKill);
        }

        // Lekki, krótkotrwały rozbłysk eksplozji URP (bez zaśmiecania hierarchii)
        GameObject fx = new GameObject("ExplosiveRound_VFX");
        fx.transform.position = center;
        Light l = fx.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.46f, 0.10f, 1f);
        l.intensity = 6.5f;
        l.range = radius * 1.9f;
        Destroy(fx, 0.14f);
    }

    private Vector3 GetMuzzleWorldPosition(Transform camTransform)
    {
        if (CameraViewModeController.IsThirdPersonActive
            && CameraViewModeController.ActiveTppAnimator != null
            && CameraViewModeController.ActiveTppAnimator.CurrentTppMuzzleOrSocket != null)
        {
            return CameraViewModeController.ActiveTppAnimator.CurrentTppMuzzleOrSocket.position;
        }

        if (hotbarController != null && hotbarController.CurrentMuzzlePoint != null)
            return hotbarController.CurrentMuzzlePoint.position;

        if (muzzlePoint != null)
            return muzzlePoint.position;

        if (weaponModel != null)
            return weaponModel.position + camTransform.forward * 0.35f;

        return camTransform.position + camTransform.right * 0.2f - camTransform.up * 0.15f + camTransform.forward * 0.4f;
    }

    private void InitMuzzleFlashAndImpactMaterials()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Sprites/Default");

        if (unlit != null)
        {
            _muzzleFlashMaterial = new Material(unlit);
            if (_muzzleFlashMaterial.HasProperty("_BaseColor")) _muzzleFlashMaterial.SetColor("_BaseColor", muzzleFlashColor);
            else _muzzleFlashMaterial.color = muzzleFlashColor;

            _impactMarkMaterial = new Material(Shader.Find("Sprites/Default") ?? unlit);
            Color markCol = new Color(0.10f, 0.10f, 0.11f, 0.90f);
            if (_impactMarkMaterial.HasProperty(ImpactBaseColorId)) _impactMarkMaterial.SetColor(ImpactBaseColorId, markCol);
            if (_impactMarkMaterial.HasProperty(ImpactColorId)) _impactMarkMaterial.SetColor(ImpactColorId, markCol);
            _impactPropBlock = new MaterialPropertyBlock();
        }
    }

    private void TriggerMuzzleFlash(Vector3 worldPos, Quaternion camRot)
    {
        if (_muzzleFlashObj == null)
        {
            _muzzleFlashObj = new GameObject("MuzzleFlashVFX");

            // Dwa skrzyżowane spłaszczone diamenty low-poly tworzące czytelny błysk wylotowy
            for (int i = 0; i < 2; i++)
            {
                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                star.transform.SetParent(_muzzleFlashObj.transform, false);
                star.transform.localScale = i == 0 ? new Vector3(0.14f, 0.035f, 0.18f) : new Vector3(0.035f, 0.14f, 0.18f);
                star.transform.localPosition = new Vector3(0f, 0f, 0.06f);
                Destroy(star.GetComponent<Collider>());
                Renderer r = star.GetComponent<Renderer>();
                if (r != null)
                {
                    if (_muzzleFlashMaterial != null) r.sharedMaterial = _muzzleFlashMaterial;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            _muzzleFlashLight = _muzzleFlashObj.AddComponent<Light>();
            _muzzleFlashLight.type = LightType.Point;
            _muzzleFlashLight.color = muzzleFlashColor;
            _muzzleFlashLight.range = 4.8f;
            _muzzleFlashLight.intensity = 3.6f;
        }

        if (_muzzleFlashLight != null)
        {
            // W ciemnej nocy rozbłysk wystrzału mocniej rozświetla otoczenie i nadchodzące zombie
            float night = ArenaDayNightCycle.CurrentNightFactor;
            _muzzleFlashLight.intensity = Mathf.Lerp(3.6f, 8.8f, night);
            _muzzleFlashLight.range = Mathf.Lerp(4.8f, 9.2f, night);
        }

        _muzzleFlashObj.transform.SetPositionAndRotation(worldPos, camRot * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 180f)));
        _muzzleFlashObj.SetActive(true);

        if (_muzzleFlashCoroutine != null)
            StopCoroutine(_muzzleFlashCoroutine);
        _muzzleFlashCoroutine = StartCoroutine(HideMuzzleFlashRoutine());
    }

    private IEnumerator HideMuzzleFlashRoutine()
    {
        yield return new WaitForSeconds(Mathf.Max(0.02f, muzzleFlashDuration));
        if (_muzzleFlashObj != null)
            _muzzleFlashObj.SetActive(false);
        _muzzleFlashCoroutine = null;
    }

    private void EnsureImpactPoolRoot()
    {
        if (_impactPoolRoot != null)
            return;

        GameObject root = new GameObject("ImpactVFXPool");
        _impactPoolRoot = root.transform;
    }

    private void UpdateExpiredImpactMarks()
    {
        if (_impactMarks.Count == 0)
            return;

        float now = Time.time;
        const float fadeDur = 2.0f;

        for (int i = 0; i < _impactMarks.Count; i++)
        {
            PooledImpactMark entry = _impactMarks[i];
            if (entry.obj == null || !entry.obj.activeSelf)
                continue;

            if (now >= entry.expireAt)
            {
                entry.obj.SetActive(false);
                continue;
            }

            if (now >= entry.fadeStartAt)
            {
                float remain = Mathf.Clamp01((entry.expireAt - now) / fadeDur);
                if (entry.renderer != null && _impactPropBlock != null)
                {
                    Color c = new Color(0.10f, 0.10f, 0.11f, 0.90f * remain);
                    _impactPropBlock.Clear();
                    _impactPropBlock.SetColor(ImpactBaseColorId, c);
                    _impactPropBlock.SetColor(ImpactColorId, c);
                    entry.renderer.SetPropertyBlock(_impactPropBlock);
                }
                entry.obj.transform.localScale = Vector3.one * (0.11f * Mathf.Lerp(0.55f, 1f, remain));
            }
        }
    }

    private void SpawnPooledImpact(Vector3 point, Vector3 normal)
    {
        EnsureImpactPoolRoot();

        int limit = Mathf.Max(4, maxImpactMarksPool);
        float now = Time.time;
        float expire = now + Mathf.Max(2.5f, impactMarkLifetime);
        float fadeStart = expire - 2.0f;

        PooledImpactMark entry;
        if (_impactMarks.Count < limit)
        {
            GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mark.name = "BulletImpactMark";
            mark.transform.SetParent(_impactPoolRoot, false);
            Destroy(mark.GetComponent<Collider>());
            Renderer r = mark.GetComponent<Renderer>();
            if (r != null)
            {
                if (_impactMarkMaterial != null) r.sharedMaterial = _impactMarkMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            mark.transform.localScale = Vector3.one * 0.11f;
            entry = new PooledImpactMark { obj = mark, renderer = r, fadeStartAt = fadeStart, expireAt = expire };
            _impactMarks.Add(entry);
        }
        else
        {
            _impactMarkWriteIndex = _impactMarkWriteIndex % _impactMarks.Count;
            entry = _impactMarks[_impactMarkWriteIndex];
            entry.fadeStartAt = fadeStart;
            entry.expireAt = expire;
            _impactMarks[_impactMarkWriteIndex] = entry;
            _impactMarkWriteIndex = (_impactMarkWriteIndex + 1) % _impactMarks.Count;
        }

        if (entry.obj != null)
        {
            entry.obj.transform.localScale = Vector3.one * 0.11f;
            entry.obj.transform.SetPositionAndRotation(point + normal * 0.012f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)));
            if (entry.renderer != null && _impactPropBlock != null)
            {
                Color full = new Color(0.10f, 0.10f, 0.11f, 0.90f);
                _impactPropBlock.Clear();
                _impactPropBlock.SetColor(ImpactBaseColorId, full);
                _impactPropBlock.SetColor(ImpactColorId, full);
                entry.renderer.SetPropertyBlock(_impactPropBlock);
            }
            entry.obj.SetActive(true);
        }

        StartCoroutine(SpawnImpactSparkRoutine(point + normal * 0.03f, normal));
    }

    private IEnumerator SpawnImpactSparkRoutine(Vector3 pos, Vector3 normal)
    {
        EnsureImpactPoolRoot();

        GameObject spark = null;
        while (_impactSparkPool.Count > 0 && spark == null)
            spark = _impactSparkPool.Dequeue();

        if (spark == null)
        {
            spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spark.name = "ImpactSparkVFX";
            spark.transform.SetParent(_impactPoolRoot, false);
            Destroy(spark.GetComponent<Collider>());
            Renderer r = spark.GetComponent<Renderer>();
            if (r != null)
            {
                if (_muzzleFlashMaterial != null) r.sharedMaterial = _muzzleFlashMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            spark.transform.localScale = new Vector3(0.06f, 0.06f, 0.12f);
        }

        spark.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(normal));
        spark.SetActive(true);
        yield return new WaitForSeconds(0.07f);

        if (spark != null)
        {
            spark.SetActive(false);
            _impactSparkPool.Enqueue(spark);
        }
    }

    private void ApplyRecoilKick()
    {
        bool isRifle = currentAmmoType == AmmoType.Rifle;
        float focusRecoilMult = IsAimingFocus ? (isRifle ? 0.80f : 0.82f) : 1.0f;
        float totalRecoilMult = _gunsmithRecoilMult * focusRecoilMult;

        // 1. Podbicie kamery (w górę + lekki losowy dryf poziomy, płynnie wygaszany w FirstPersonController)
        if (firstPersonController != null)
        {
            float baseCamPitch = isRifle ? 1.12f : 1.55f;
            float baseCamYaw = isRifle ? 0.58f : 0.45f;
            float maxClimb = (isRifle ? 11.5f : 8.5f) * Mathf.Max(0.35f, totalRecoilMult);
            float camRecovery = isRifle ? 8.5f : 9.5f;

            float pitchKick = baseCamPitch * totalRecoilMult * UnityEngine.Random.Range(0.90f, 1.12f);
            float yawKick = UnityEngine.Random.Range(-baseCamYaw, baseCamYaw) * totalRecoilMult;
            firstPersonController.AddCameraRecoil(pitchKick, yawKick, maxClimb, camRecovery);
        }

        // 2. Proceduralny odrzut modelu broni (w tył, podbicie lufy i lekki obrót boczny, bez psucia MuzzlePoint)
        if (weaponModel == null)
            return;

        float sideSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        float sideKick = (isRifle ? 1.35f : 1.75f) * totalRecoilMult * sideSign * UnityEngine.Random.Range(0.6f, 1.1f);

        _currentRecoilPosOffset = new Vector3(
            sideSign * 0.006f * totalRecoilMult,
            0.008f * totalRecoilMult,
            -recoilDistance * focusRecoilMult
        );
        _currentRecoilPitch = -recoilPitchAngle * focusRecoilMult;
        _currentRecoilYaw = sideKick * 0.7f;
        _currentRecoilRoll = -sideKick;

        weaponModel.localPosition = _weaponInitialLocalPos + _currentRecoilPosOffset;
        weaponModel.localRotation = _weaponInitialLocalRot * Quaternion.Euler(_currentRecoilPitch, _currentRecoilYaw, _currentRecoilRoll);
    }

    private void RecoverRecoil()
    {
        // Wygaszanie dynamicznego rozrzutu (bloom) po krótkiej przerwie w ogniu
        if (_currentBloomSpread > 0f && Time.time >= _bloomPauseUntil)
        {
            float decayRate = currentAmmoType == AmmoType.Rifle ? 7.6f : 6.8f;
            _currentBloomSpread = Mathf.MoveTowards(_currentBloomSpread, 0f, decayRate * Time.deltaTime);
        }

        if (weaponModel == null)
            return;

        float dt = Time.deltaTime * recoilRecoverySpeed;
        _currentRecoilPosOffset = Vector3.Lerp(_currentRecoilPosOffset, Vector3.zero, dt);
        _currentRecoilPitch = Mathf.Lerp(_currentRecoilPitch, 0f, dt);
        _currentRecoilYaw = Mathf.Lerp(_currentRecoilYaw, 0f, dt);
        _currentRecoilRoll = Mathf.Lerp(_currentRecoilRoll, 0f, dt);

        weaponModel.localPosition = _weaponInitialLocalPos + _currentRecoilPosOffset;
        weaponModel.localRotation = _weaponInitialLocalRot * Quaternion.Euler(_currentRecoilPitch, _currentRecoilYaw, _currentRecoilRoll);
    }

    private IEnumerator SpawnTracerRoutine(Vector3 startPos, Vector3 endPos)
    {
        LineRenderer lr = GetPooledTracer();
        lr.enabled = true;
        lr.SetPosition(0, startPos);
        lr.SetPosition(1, endPos);

        yield return new WaitForSeconds(tracerDuration);

        if (lr != null)
        {
            lr.enabled = false;
            _tracerPool.Enqueue(lr);
        }
    }

    private LineRenderer GetPooledTracer()
    {
        while (_tracerPool.Count > 0)
        {
            LineRenderer pooled = _tracerPool.Dequeue();
            if (pooled != null)
                return pooled;
        }

        GameObject tracerObj = new GameObject("BulletTracer");
        tracerObj.transform.SetParent(transform, false);

        LineRenderer lr = tracerObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.startWidth = tracerWidth;
        lr.endWidth = tracerWidth * 0.4f;
        lr.startColor = tracerColor;
        lr.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0.15f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = tracerMaterial != null ? tracerMaterial : _runtimeTracerMaterial;

        return lr;
    }

    private void EnsureTracerMaterial()
    {
        if (tracerMaterial != null)
            return;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Sprites/Default");

        if (shader != null)
        {
            _runtimeTracerMaterial = new Material(shader);
            if (_runtimeTracerMaterial.HasProperty("_BaseColor"))
                _runtimeTracerMaterial.SetColor("_BaseColor", tracerColor);
            else
                _runtimeTracerMaterial.color = tracerColor;
        }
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
}
