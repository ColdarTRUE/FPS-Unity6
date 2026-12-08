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
    [Tooltip("Kąt rozrzutu w stopniach, aktywny gdy pelletCount > 1.")]
    public float spreadAngle = 4.5f;
    [Tooltip("Liczba dodatkowych wrogów, których może przebić pojedynczy pocisk (0 = brak przebicia).")]
    public int piercingCount = 0;
    [Tooltip("Punkty HP przywracane graczowi za każde zabójstwo.")]
    public float lifesteal = 0f;

    [Header("Magazynek i Przeładowanie (Pistolet / Broń aktywna)")]
    public AmmoType currentAmmoType = AmmoType.Pistol;
    [Min(1)]
    public int magazineCapacity = 7;
    [Min(0.2f)]
    public float reloadDuration = 1.5f;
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

    public int CurrentAmmoInMag { get; private set; }
    public bool IsReloading { get; private set; }
    public bool IsMeleeSwinging => _meleeSwingCoroutine != null;
    public float ReloadProgress { get; private set; }
    public int ReserveAmmo => ammoPool != null ? ammoPool.GetAmmo(currentAmmoType) : 0;
    public float CurrentDynamicSpreadDegrees => ComputeCurrentSpreadAngle(applyMultishotCone: false);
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
    private float _lastMeleeSwingTime;
    private bool _nextMeleeFromLeft;
    private float _resumeInputGuardUntil;
    private Coroutine _reloadCoroutine;
    private Coroutine _meleeSwingCoroutine;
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
    private bool _gunsmithIsSuppressed;
    private float _gunsmithDamageDelta;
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

        UpdateExpiredImpactMarks();

        if (hotbarController != null && hotbarController.IsInventoryMenuOpen)
            return;

        RecoverRecoil();

        if (Time.unscaledTime < _resumeInputGuardUntil)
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

        // Blokada strzału w trakcie przeładowania
        if (IsReloading)
            return;

        // Strzelanie na LPM przy użyciu nowego UnityEngine.InputSystem
        bool isFiring = Mouse.current != null && Mouse.current.leftButton.isPressed;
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
        if (IsReloading)
            return false;

        if (CurrentAmmoInMag >= magazineCapacity)
            return false;

        if (ReserveAmmo <= 0)
            return false;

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

        if (reloadClip != null && weaponAudioSource != null)
        {
            weaponAudioSource.pitch = 1f;
            weaponAudioSource.PlayOneShot(reloadClip, reloadVolume);
        }

        float duration = Mathf.Max(0.2f, reloadDuration);
        float elapsed = 0f;
        bool isRifle = currentAmmoType == AmmoType.Rifle;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            ReloadProgress = Mathf.Clamp01(elapsed / duration);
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

    private void ApplyReloadViewModelPose(float t, bool isRifle)
    {
        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm == null) return;

        // Wielofazowy, naturalny łuk przeładowania (SmoothStep + wyraźne fazy bez sztywnego przesunięcia góra-dół):
        // 1) 0.00..0.20: uniesienie i odchylenie broni po łuku
        // 2) 0.20..0.44: wyjęcie pustego magazynka (szarpnięcie w dół)
        // 3) 0.44..0.68: wsunięcie i dobicie nowego magazynka (zdecydowany impuls w górę)
        // 4) 0.68..0.85: przeładowanie zamka / suwadła (cofnięcie + zwolnienie)
        // 5) 0.85..1.00: powrót na celownik z lekkim wyhamowaniem (overshoot & settle)
        Vector3 pos;
        Vector3 euler;

        if (isRifle)
        {
            Vector3 tiltPos = new Vector3(-0.055f, -0.085f, -0.045f);
            Vector3 tiltRot = new Vector3(22f, 18f, -38f);

            if (t < 0.20f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.20f);
                float arcY = Mathf.Sin(k * Mathf.PI) * 0.025f;
                pos = Vector3.Lerp(Vector3.zero, tiltPos, k) + new Vector3(0f, arcY, 0f);
                euler = Vector3.Lerp(Vector3.zero, tiltRot, k);
            }
            else if (t < 0.44f)
            {
                float k = (t - 0.20f) / 0.24f;
                float pull = Mathf.Sin(Mathf.SmoothStep(0f, 1f, k) * Mathf.PI);
                pos = tiltPos + new Vector3(-0.015f * pull, -0.065f * pull, 0.012f * pull);
                euler = tiltRot + new Vector3(10f * pull, -4f * pull, -8f * pull);
            }
            else if (t < 0.68f)
            {
                float k = (t - 0.44f) / 0.24f;
                float seat = Mathf.Sin(Mathf.SmoothStep(0f, 1f, k) * Mathf.PI);
                float slap = k > 0.55f ? Mathf.Sin(((k - 0.55f) / 0.45f) * Mathf.PI) : 0f;
                pos = tiltPos + new Vector3(0.01f * seat, -0.035f * (1f - seat) + 0.032f * slap, -0.01f * slap);
                euler = tiltRot + new Vector3(-12f * slap, 6f * seat, 10f * slap);
            }
            else if (t < 0.85f)
            {
                float k = (t - 0.68f) / 0.17f;
                float rack = Mathf.Sin(k * Mathf.PI);
                Vector3 preReadyPos = new Vector3(-0.022f, -0.035f, -0.025f);
                Vector3 preReadyRot = new Vector3(8f, 6f, -14f);
                pos = Vector3.Lerp(tiltPos, preReadyPos, Mathf.SmoothStep(0f, 1f, k)) + new Vector3(0.012f * rack, 0.015f * rack, -0.055f * rack);
                euler = Vector3.Lerp(tiltRot, preReadyRot, Mathf.SmoothStep(0f, 1f, k)) + new Vector3(-11f * rack, -6f * rack, 8f * rack);
            }
            else
            {
                float k = (t - 0.85f) / 0.15f;
                float settle = Mathf.SmoothStep(0f, 1f, k);
                float overshoot = Mathf.Sin(k * Mathf.PI) * 0.010f;
                pos = Vector3.Lerp(new Vector3(-0.022f, -0.035f, -0.025f), Vector3.zero, settle) + new Vector3(0f, overshoot, 0f);
                euler = Vector3.Lerp(new Vector3(8f, 6f, -14f), Vector3.zero, settle) + new Vector3(-2.5f * Mathf.Sin(k * Mathf.PI), 0f, 0f);
            }
        }
        else
        {
            Vector3 tiltPos = new Vector3(0.030f, -0.078f, -0.028f);
            Vector3 tiltRot = new Vector3(-20f, -14f, 46f);

            if (t < 0.18f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.18f);
                float arcY = Mathf.Sin(k * Mathf.PI) * 0.022f;
                pos = Vector3.Lerp(Vector3.zero, tiltPos, k) + new Vector3(0f, arcY, 0f);
                euler = Vector3.Lerp(Vector3.zero, tiltRot, k);
            }
            else if (t < 0.42f)
            {
                float k = (t - 0.18f) / 0.24f;
                float drop = Mathf.Sin(Mathf.SmoothStep(0f, 1f, k) * Mathf.PI);
                pos = tiltPos + new Vector3(0.015f * drop, -0.058f * drop, 0.010f * drop);
                euler = tiltRot + new Vector3(-8f * drop, -5f * drop, 10f * drop);
            }
            else if (t < 0.67f)
            {
                float k = (t - 0.42f) / 0.25f;
                float insert = Mathf.Sin(Mathf.SmoothStep(0f, 1f, k) * Mathf.PI);
                float click = k > 0.58f ? Mathf.Sin(((k - 0.58f) / 0.42f) * Mathf.PI) : 0f;
                pos = tiltPos + new Vector3(-0.012f * insert, -0.025f * (1f - insert) + 0.036f * click, -0.008f * click);
                euler = tiltRot + new Vector3(-14f * click, 6f * click, -10f * click);
            }
            else if (t < 0.85f)
            {
                float k = (t - 0.67f) / 0.18f;
                float slide = Mathf.Sin(k * Mathf.PI);
                Vector3 preReadyPos = new Vector3(0.012f, -0.024f, -0.018f);
                Vector3 preReadyRot = new Vector3(-6f, -4f, 14f);
                pos = Vector3.Lerp(tiltPos, preReadyPos, Mathf.SmoothStep(0f, 1f, k)) + new Vector3(-0.01f * slide, 0.024f * slide, -0.048f * slide);
                euler = Vector3.Lerp(tiltRot, preReadyRot, Mathf.SmoothStep(0f, 1f, k)) + new Vector3(-15f * slide, 4f * slide, -8f * slide);
            }
            else
            {
                float k = (t - 0.85f) / 0.15f;
                float settle = Mathf.SmoothStep(0f, 1f, k);
                float overshoot = Mathf.Sin(k * Mathf.PI) * 0.009f;
                pos = Vector3.Lerp(new Vector3(0.012f, -0.024f, -0.018f), Vector3.zero, settle) + new Vector3(0f, overshoot, 0f);
                euler = Vector3.Lerp(new Vector3(-6f, -4f, 14f), Vector3.zero, settle) + new Vector3(-2.0f * Mathf.Sin(k * Mathf.PI), 0f, 0f);
            }
        }

        vm.localPosition = pos;
        vm.localRotation = Quaternion.Euler(euler);
    }

    private void ResetReloadViewModelPose()
    {
        Transform vm = hotbarController != null && hotbarController.CurrentViewModel != null
            ? hotbarController.CurrentViewModel.transform
            : null;
        if (vm != null)
        {
            vm.localPosition = Vector3.zero;
            vm.localRotation = Quaternion.identity;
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

    private void HandleActiveWeaponChanged(int slotIndex, WeaponSlotData weaponData)
    {
        CancelReload();
        _currentBloomSpread = 0f;
        ApplyWeaponSlotConfig(weaponData, refillMag: false);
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

        // Cofamy poprzedni delta z Rusznikarza, aby wielokrotne przełączanie broni nie kumulowało bonusów
        damage -= _gunsmithDamageDelta;
        if (_gunsmithFireRateMult > 0.01f)
            fireRate /= _gunsmithFireRateMult;

        GunsmithWeaponId gId = weaponData.ammoType == AmmoType.Rifle ? GunsmithWeaponId.Rifle : GunsmithWeaponId.Pistol;
        GunsmithWeaponComputedStats gStats = GunsmithProgression.ComputeWeaponStats(gId);
        float baseWeaponDmg = gId == GunsmithWeaponId.Rifle ? 30f : 25f;
        float baseWeaponRoF = gId == GunsmithWeaponId.Rifle ? 7.5f : 4.0f;
        int baseWeaponMag = gId == GunsmithWeaponId.Rifle ? 24 : 7;
        float baseWeaponReload = gId == GunsmithWeaponId.Rifle ? 2.0f : 1.5f;

        bool isRifleWeapon = weaponData.ammoType == AmmoType.Rifle;
        float skillDmgMult = isRifleWeapon ? PlayerProgression.GetRifleDamageSkillMultiplier() : PlayerProgression.GetPistolDamageSkillMultiplier();
        float skillRecoilMult = isRifleWeapon ? PlayerProgression.GetRifleRecoilSkillMultiplier() : PlayerProgression.GetPistolRecoilSkillMultiplier();
        float skillSpreadMult = isRifleWeapon ? PlayerProgression.GetRifleSpreadSkillMultiplier() : PlayerProgression.GetPistolSpreadSkillMultiplier();
        float skillReloadMult = isRifleWeapon ? PlayerProgression.GetRifleReloadSkillMultiplier() : PlayerProgression.GetPistolReloadSkillMultiplier();
        int skillMagBonus = isRifleWeapon ? PlayerProgression.GetRifleMagSkillBonus() : PlayerProgression.GetPistolMagSkillBonus();

        _gunsmithDamageDelta = (gStats.damage * skillDmgMult) - baseWeaponDmg;
        _gunsmithFireRateMult = Mathf.Max(0.5f, gStats.attackSpeedOrFireRate / baseWeaponRoF);
        _gunsmithRecoilMult = Mathf.Clamp(gStats.recoilMultiplier * skillRecoilMult, 0.20f, 1.5f);
        _gunsmithSpreadMult = Mathf.Clamp(gStats.spreadMultiplier * skillSpreadMult, 0.20f, 1.5f);
        _gunsmithIsSuppressed = gStats.isSuppressed;

        damage += _gunsmithDamageDelta;
        fireRate *= _gunsmithFireRateMult;

        // Osobna baza odrzutu modelu dla Pistoletu i Karabinu skalowana przez Rusznikarza i Drzewko Umiejętności
        float weaponBaseRecoilDist = isRifleWeapon ? 0.056f : 0.072f;
        float weaponBaseRecoilPitch = isRifleWeapon ? 5.4f : 7.8f;
        recoilDistance = weaponBaseRecoilDist * _gunsmithRecoilMult;
        recoilPitchAngle = weaponBaseRecoilPitch * _gunsmithRecoilMult;
        spreadAngle = gStats.baseSpreadDegrees * _gunsmithSpreadMult;

        int gunsmithMagBonus = (gStats.magazineCapacity - baseWeaponMag) + skillMagBonus;
        float gunsmithReloadScale = (gStats.reloadTime / baseWeaponReload) * skillReloadMult;

        currentAmmoType = weaponData.ammoType;
        magazineCapacity = Mathf.Max(1, weaponData.magazineCapacity + _bonusMagazineCapacity + gunsmithMagBonus);
        reloadDuration = Mathf.Max(0.25f, weaponData.reloadTime * _reloadTimeMultiplier * gunsmithReloadScale);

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

    private void ApplyGunsmithBatBonusesOnce()
    {
        if (_gunsmithMeleeApplied)
            return;

        _gunsmithMeleeApplied = true;
        GunsmithWeaponComputedStats batStats = GunsmithProgression.ComputeWeaponStats(GunsmithWeaponId.Bat);
        float dmgBonus = (batStats.damage - 32f) + PlayerProgression.GetMeleeDamageSkillBonus();
        float speedMult = Mathf.Max(0.5f, (batStats.attackSpeedOrFireRate / 1.82f) * PlayerProgression.GetMeleeSpeedSkillMultiplier());

        meleeDamage += dmgBonus;
        meleeSwingCooldown = Mathf.Max(0.22f, meleeSwingCooldown / speedMult);
        meleeKnockback *= batStats.knockbackMultiplier;
        meleeStunChance = Mathf.Clamp01(meleeStunChance + batStats.meleeStunBonus);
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

        for (int i = 0; i < hitCount; i++)
        {
            ZombieEnemy zombie = candidates[i];
            Vector3 meleeHitPos = zombie.transform.position + Vector3.up * 1.15f;
            Vector3 meleeDir = (meleeHitPos - origin.position).normalized;
            bool killed = zombie.TakeDamage(meleeDamage, meleeHitPos, meleeDir, isHeadshot: false, isMelee: true);
            DamageNumberPopup.Spawn(zombie.transform.position + Vector3.up * 1.5f, meleeDamage, meleeDamageColor, 1.1f);
            HitmarkerUI.ShowHit(isHeadshot: false, isKill: killed);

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

                float skillSlow = PlayerProgression.GetSkillSlowPercent();
                if (skillSlow > 0f)
                {
                    zombie.ApplySkillSlow(skillSlow, 2.5f);
                }
            }

            if (killed)
            {
                ApplyVampirismHeal(zombie.transform.position);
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
        }
    }

    public void NotifyAmmoStateChanged()
    {
        OnAmmoStateChanged?.Invoke(CurrentAmmoInMag, magazineCapacity, ReserveAmmo, IsReloading, ReloadProgress);
    }

    private void Shoot()
    {
        Transform originTransform = _cam != null ? _cam.transform : transform;
        int shots = Mathf.Max(1, pelletCount);

        Vector3 visualStart = GetMuzzleWorldPosition(originTransform);

        for (int i = 0; i < shots; i++)
        {
            Vector3 shootDirection = GetShotDirection(originTransform, shots > 1);
            FireSingleRay(originTransform.position, shootDirection, visualStart);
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
    }

    private Vector3 GetShotDirection(Transform origin, bool isMultishot)
    {
        float effectiveSpread = ComputeCurrentSpreadAngle(isMultishot);
        if (effectiveSpread <= 0.001f)
            return origin.forward;

        Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * effectiveSpread;
        Quaternion spreadRotation = Quaternion.Euler(randomOffset.y, randomOffset.x, 0f);
        return (origin.rotation * spreadRotation) * Vector3.forward;
    }

    private float ComputeCurrentSpreadAngle(bool applyMultishotCone)
    {
        bool isRifle = currentAmmoType == AmmoType.Rifle;
        float baseHipSpread = isRifle ? 1.20f : 0.95f;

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

    private void FireSingleRay(Vector3 rayOrigin, Vector3 direction, Vector3 tracerStart)
    {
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

                ZombieEnemy zombie = hit.collider.GetComponentInParent<ZombieEnemy>();

                if (zombie != null)
                {
                    if (zombie.IsDead || !hitZombiesThisPellet.Add(zombie))
                        continue;

                    Bounds colBounds = hit.collider.bounds;
                    bool isHeadshot = colBounds.size.y > 0.2f
                        && hit.point.y >= (colBounds.min.y + colBounds.size.y * headshotHeightRatio);

                    float finalDamage = isHeadshot ? damage * headshotMultiplier : damage;
                    bool killed = zombie.TakeDamage(finalDamage, hit.point, direction, isHeadshot, isMelee: false);
                    HitmarkerUI.ShowHit(isHeadshot, killed);

                    if (isHeadshot)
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

                    // Efekty statusowe pistoletu (Podpalenie / Zamrożenie)
                    if (!killed)
                    {
                        if (burnChance > 0f && UnityEngine.Random.value <= burnChance)
                        {
                            zombie.ApplyBurn(burnDamagePerTick, burnDuration);
                        }

                        if (freezeChance > 0f && UnityEngine.Random.value <= freezeChance)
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
                    break;
                }
            }
        }

        StartCoroutine(SpawnTracerRoutine(tracerStart, tracerEnd));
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
