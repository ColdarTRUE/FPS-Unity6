using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje dedykowany slot apteczki (klawisz 5 / H):
    /// przechowywanie i limit apteczek, leczenie skalowane Drzewkiem Umiejętności i Infinity,
    /// oraz pełną 6-fazową sekwencję animacji w FPP (otwarcie wieka -> wyjęcie bandaża -> wyrzucenie pustej apteczki -> owijanie ręki bandażem -> powrót do broni),
    /// zsynchronizowaną czasowo z animacją TPS w PlayerThirdPersonAnimator.
    /// </summary>
    public class PlayerMedkitController : MonoBehaviour
    {
        [Header("Parametry bazowe apteczki")]
        [SerializeField] private int baseMaxMedkits = 3;
        [SerializeField] private float baseHealAmount = 35f;
        [SerializeField] private float baseUseDuration = 2.35f;

        [Header("Model 3D apteczki (Item_Medkit.fbx z Medkit_LidPivot i Medkit_BandageRoll)")]
        [SerializeField] private GameObject medkitModelPrefab;

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private AudioSource audioSource;
        public AudioClip healCompleteClip;

        private int _medkitCount;
        private bool _isUsingMedkit;
        private float _useElapsed;
        private float _currentDuration = 2.35f;
        private bool _healAppliedThisUse;
        private bool _wasWeaponHidden;
        private bool _wasMedkitTossed;
        private bool _wasBandageDetached;

        private GameObject _fppStageRoot;
        private GameObject _fppMedkitObj;
        private Transform _fppLidPivot;
        private Quaternion _fppLidBaseRot;
        private Transform _fppBandageObj;
        private Transform _fppLeftForearm;
        private Transform[] _fppWrapRings;
        private Transform _hiddenWeaponTransform;
        private Vector3 _savedWeaponLocalPos;
        private Quaternion _savedWeaponLocalRot;

        public int MedkitCount => _medkitCount;
        public int MaxMedkits => Mathf.Max(1, baseMaxMedkits + PlayerProgression.GetMedkitMaxCapacityBonus() + CharacterCustomizationProgression.ComputeActiveBonuses().bonusMedkitCapacity);
        public float HealAmount => baseHealAmount + PlayerProgression.GetTotalPermanentMedkitHealBonus();
        public float UseDuration => Mathf.Max(0.75f, baseUseDuration * PlayerProgression.GetMedkitUseSpeedMultiplier());
        public bool IsUsingMedkit => _isUsingMedkit;
        public float UseProgress => _isUsingMedkit && _currentDuration > 0.001f ? Mathf.Clamp01(_useElapsed / _currentDuration) : 0f;
        public GameObject MedkitModelPrefab => medkitModelPrefab;

        public event Action<int, int> OnMedkitCountChanged;
        public event Action<bool, float> OnMedkitUseStateChanged;
        public event Action<string> OnMedkitMessage;

        private void Awake()
        {
            if (playerStats == null) playerStats = FindAnyObjectByType<PlayerStats>();
            if (hotbarController == null) hotbarController = GetComponent<WeaponHotbarController>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (playerInteractor == null) playerInteractor = FindAnyObjectByType<PlayerInteractor>();

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
            }
        }

        private void OnDisable()
        {
            CancelMedkitUse();
        }

        private void OnDestroy()
        {
            CancelMedkitUse();
        }

        private void Update()
        {
            if (playerStats != null && playerStats.IsDead)
            {
                if (_isUsingMedkit) CancelMedkitUse();
                return;
            }

            bool menuBlocked = UpgradeManager.IsUpgradeScreenOpen
                || (hotbarController != null && hotbarController.IsInventoryMenuOpen);

            if (!menuBlocked)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.digit5Key.wasPressedThisFrame || kb.hKey.wasPressedThisFrame))
                {
                    TryUseMedkit();
                }
            }

            if (_isUsingMedkit)
            {
                UpdateMedkitAnimation(Time.deltaTime);
            }
        }

        public int AddMedkits(int amount)
        {
            if (amount <= 0)
                return 0;

            int maxCap = MaxMedkits;
            int before = _medkitCount;
            _medkitCount = Mathf.Clamp(_medkitCount + amount, 0, maxCap);
            int added = _medkitCount - before;

            OnMedkitCountChanged?.Invoke(_medkitCount, maxCap);
            return added;
        }

        public bool TryUseMedkit()
        {
            if (_isUsingMedkit || playerStats == null || playerStats.IsDead || _medkitCount <= 0)
                return false;

            if (playerStats.currentHealth >= playerStats.maxHealth - 0.5f)
            {
                OnMedkitMessage?.Invoke("Zdrowie jest już pełne!");
                return false;
            }

            if (playerInteractor != null && playerInteractor.IsPlacementPreviewActive)
                playerInteractor.CancelTrapPlacementPreview();

            _isUsingMedkit = true;
            _useElapsed = 0f;
            _currentDuration = UseDuration;
            _healAppliedThisUse = false;
            _wasWeaponHidden = false;
            _wasMedkitTossed = false;
            _wasBandageDetached = false;

            if (hotbarController != null && hotbarController.CurrentViewModel != null)
            {
                _hiddenWeaponTransform = hotbarController.CurrentViewModel.transform;
                _savedWeaponLocalPos = _hiddenWeaponTransform.localPosition;
                _savedWeaponLocalRot = _hiddenWeaponTransform.localRotation;
            }
            else
            {
                _hiddenWeaponTransform = null;
            }

            OnMedkitUseStateChanged?.Invoke(true, 0f);
            return true;
        }

        public void CancelMedkitUse()
        {
            if (!_isUsingMedkit)
                return;

            _isUsingMedkit = false;
            _useElapsed = 0f;
            CleanupFppStage();
            RestoreWeaponViewModel();
            OnMedkitUseStateChanged?.Invoke(false, 0f);
        }

        private void CleanupFppStage()
        {
            if (_fppStageRoot != null)
            {
                Destroy(_fppStageRoot);
                _fppStageRoot = null;
            }
            _fppMedkitObj = null;
            _fppLidPivot = null;
            _fppBandageObj = null;
            _fppLeftForearm = null;
            _fppWrapRings = null;
        }

        private void UpdateMedkitAnimation(float dt)
        {
            _useElapsed += dt;
            float t = Mathf.Clamp01(_useElapsed / Mathf.Max(0.05f, _currentDuration));
            bool isTps = CameraViewModeController.IsThirdPersonActive;

            // W trybie TPS całkowicie ukrywamy obiekty FPP apteczki (widoczna jest wyłącznie animacja postaci TPS + cień)
            if (isTps)
            {
                if (_fppStageRoot != null && _fppStageRoot.activeSelf)
                    _fppStageRoot.SetActive(false);

                if (!_healAppliedThisUse && t >= 0.82f)
                {
                    _healAppliedThisUse = true;
                    ApplyMedkitHeal();
                }

                OnMedkitUseStateChanged?.Invoke(true, t);

                if (t >= 1f)
                {
                    _isUsingMedkit = false;
                    CleanupFppStage();
                    RestoreWeaponViewModel();
                    OnMedkitUseStateChanged?.Invoke(false, 0f);
                }
                return;
            }

            // Tryb FPP: pełna 6-fazowa animacja (opuszczenie broni -> otwarcie apteczki -> bandaż -> wyrzut -> owijanie -> powrót)
            if (t < 0.12f)
            {
                float k = EaseInOutCubic(t / 0.12f);
                if (_hiddenWeaponTransform != null)
                {
                    _hiddenWeaponTransform.localPosition = _savedWeaponLocalPos + new Vector3(0.04f * k, -0.34f * k, -0.06f * k);
                    _hiddenWeaponTransform.localRotation = _savedWeaponLocalRot * Quaternion.Euler(30f * k, 8f * k, -10f * k);
                }
            }
            else if (t < 0.88f)
            {
                if (!_wasWeaponHidden)
                {
                    _wasWeaponHidden = true;
                    if (_hiddenWeaponTransform != null)
                        _hiddenWeaponTransform.gameObject.SetActive(false);

                    SpawnFppMedkitStage();
                }
                else if (_fppStageRoot == null)
                {
                    // Gracz przełączył TPS -> FPP w trakcie używania apteczki
                    SpawnFppMedkitStage();
                }
                else if (!_fppStageRoot.activeSelf)
                {
                    _fppStageRoot.SetActive(true);
                }

                AnimateFppSequence(t);

                if (!_healAppliedThisUse && t >= 0.82f)
                {
                    _healAppliedThisUse = true;
                    ApplyMedkitHeal();
                }
            }
            else
            {
                if (!_healAppliedThisUse)
                {
                    _healAppliedThisUse = true;
                    ApplyMedkitHeal();
                }

                CleanupFppStage();

                if (_wasWeaponHidden)
                {
                    _wasWeaponHidden = false;
                    if (_hiddenWeaponTransform != null)
                        _hiddenWeaponTransform.gameObject.SetActive(true);
                }

                float k = EaseInOutCubic((t - 0.88f) / 0.12f);
                if (_hiddenWeaponTransform != null)
                {
                    _hiddenWeaponTransform.localPosition = Vector3.Lerp(
                        _savedWeaponLocalPos + new Vector3(0.03f, -0.30f, -0.05f),
                        _savedWeaponLocalPos,
                        k
                    );
                    _hiddenWeaponTransform.localRotation = Quaternion.Slerp(
                        _savedWeaponLocalRot * Quaternion.Euler(26f, 6f, -8f),
                        _savedWeaponLocalRot,
                        k
                    );
                }
            }

            OnMedkitUseStateChanged?.Invoke(true, t);

            if (t >= 1f)
            {
                _isUsingMedkit = false;
                RestoreWeaponViewModel();
                OnMedkitUseStateChanged?.Invoke(false, 0f);
            }
        }

        private void SpawnFppMedkitStage()
        {
            CleanupFppStage();

            Transform parent = hotbarController != null && hotbarController.WeaponHolder != null
                ? hotbarController.WeaponHolder
                : (Camera.main != null ? Camera.main.transform : transform);

            _fppStageRoot = new GameObject("FPP_Medkit_Stage");
            _fppStageRoot.transform.SetParent(parent, false);
            _fppStageRoot.transform.localPosition = Vector3.zero;
            _fppStageRoot.transform.localRotation = Quaternion.identity;

            // 1. Model zamkniętej apteczki z wiekiem i rolką bandaża (jednolita skala 1:1:1 dopasowana do kadru 16:9)
            _fppMedkitObj = CreateMedkitVisual(medkitModelPrefab, _fppStageRoot.transform, castShadows: false);
            _fppMedkitObj.name = "FPP_Medkit_Case";
            _fppMedkitObj.transform.localPosition = new Vector3(-0.06f, -0.34f, 0.44f);
            _fppMedkitObj.transform.localRotation = Quaternion.Euler(22f, 168f, 6f);
            _fppMedkitObj.transform.localScale = Vector3.one;

            _fppLidPivot = FindChildByName(_fppMedkitObj.transform, "Medkit_Lid")
                ?? FindChildByName(_fppMedkitObj.transform, "Medkit_LidPivot");
            if (_fppLidPivot != null)
            {
                _fppLidBaseRot = _fppLidPivot.localRotation;
                _fppLidPivot.localRotation = _fppLidBaseRot;
            }

            _fppBandageObj = FindChildByName(_fppMedkitObj.transform, "Medkit_BandageRoll");

            // 2. Przedramię lewej ręki (wysuwane do owijania bandażem w fazie 4-5)
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Material sleeveMat = new Material(urpLit) { color = new Color(0.16f, 0.20f, 0.24f, 1f) };
            Material skinMat = new Material(urpLit) { color = new Color(0.84f, 0.68f, 0.56f, 1f) };
            Material handGloveMat = new Material(urpLit) { color = PlayerCustomizationVisuals.GetFppHandGloveColor() };
            Material wrapMat = new Material(urpLit) { color = new Color(0.96f, 0.95f, 0.90f, 1f) };

            GameObject forearmObj = new GameObject("FPP_LeftForearm_BandageTarget");
            forearmObj.transform.SetParent(_fppStageRoot.transform, false);
            forearmObj.transform.localPosition = new Vector3(-0.22f, -0.34f, 0.34f);
            forearmObj.transform.localRotation = Quaternion.Euler(14f, 38f, -18f);
            _fppLeftForearm = forearmObj.transform;

            CreateNoShadowBox(_fppLeftForearm, "Sleeve", new Vector3(-0.14f, 0f, 0f), new Vector3(0.24f, 0.068f, 0.068f), sleeveMat);
            CreateNoShadowBox(_fppLeftForearm, "WristSkin", new Vector3(0.05f, 0f, 0f), new Vector3(0.14f, 0.056f, 0.056f), skinMat);
            CreateNoShadowBox(_fppLeftForearm, "Hand", new Vector3(0.145f, 0f, 0f), new Vector3(0.075f, 0.052f, 0.064f), handGloveMat);

            // 4 pierścienie opatrunku pojawiające się progresywnie podczas owijania bandażem
            _fppWrapRings = new Transform[4];
            for (int i = 0; i < _fppWrapRings.Length; i++)
            {
                float rx = -0.015f + i * 0.026f;
                GameObject ring = CreateNoShadowBox(_fppLeftForearm, $"BandageWrap_{i}", new Vector3(rx, 0f, 0f), new Vector3(0.024f, 0.063f, 0.063f), wrapMat);
                ring.transform.localScale = Vector3.zero;
                _fppWrapRings[i] = ring.transform;
            }
            _fppLeftForearm.gameObject.SetActive(false);
        }

        private void AnimateFppSequence(float t)
        {
            // Kadrowanie dopasowane do proporcji 16:9 (bez przycinania i rozciągania)
            float aspect = Camera.main != null ? Camera.main.aspect : (16f / 9f);
            float xFit = Mathf.Clamp(aspect / (16f / 9f), 0.88f, 1.12f);

            Vector3 caseLowPos = new Vector3(-0.06f * xFit, -0.34f, 0.44f);
            Vector3 caseReadyPos = new Vector3(-0.03f * xFit, -0.09f, 0.46f);
            Quaternion caseLowRot = Quaternion.Euler(22f, 168f, 6f);
            Quaternion caseReadyRot = Quaternion.Euler(16f, 174f, -3f);

            // Faza 2 (0.12 - 0.30): Podniesienie apteczki i otwarcie wieka
            if (t < 0.30f)
            {
                float k = EaseInOutCubic((t - 0.12f) / 0.18f);
                if (_fppMedkitObj != null)
                {
                    _fppMedkitObj.transform.localPosition = Vector3.Lerp(caseLowPos, caseReadyPos, k);
                    _fppMedkitObj.transform.localRotation = Quaternion.Slerp(caseLowRot, caseReadyRot, k);
                }

                if (_fppLidPivot != null)
                {
                    float openK = EaseInOutCubic(Mathf.Clamp01((t - 0.17f) / 0.13f));
                    _fppLidPivot.localRotation = _fppLidBaseRot * Quaternion.Euler(-118f * openK, 0f, 0f);
                }
            }
            // Faza 3 (0.30 - 0.44): Wyjęcie rolki bandaża z otwartej apteczki
            else if (t < 0.44f)
            {
                float k = EaseInOutCubic((t - 0.30f) / 0.14f);
                if (_fppLidPivot != null)
                    _fppLidPivot.localRotation = _fppLidBaseRot * Quaternion.Euler(-118f, 0f, 0f);

                if (!_wasBandageDetached && _fppBandageObj != null && _fppStageRoot != null)
                {
                    _wasBandageDetached = true;
                    _fppBandageObj.SetParent(_fppStageRoot.transform, true);
                }

                if (_fppBandageObj != null)
                {
                    Vector3 startB = caseReadyPos + new Vector3(0f, 0.01f, 0f);
                    Vector3 liftedB = new Vector3(0.11f, 0.02f, 0.39f);
                    _fppBandageObj.localPosition = Vector3.Lerp(startB, liftedB, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.055f);
                    _fppBandageObj.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 174f, 0f), Quaternion.Euler(18f, 40f, -24f), k);
                }

                if (_fppMedkitObj != null)
                {
                    _fppMedkitObj.transform.localPosition = caseReadyPos + new Vector3(-0.04f * k, -0.02f * k, 0f);
                    _fppMedkitObj.transform.localRotation = caseReadyRot * Quaternion.Euler(0f, 0f, 12f * k);
                }
            }
            // Faza 4 (0.44 - 0.56): Wyrzucenie pustej otwartej apteczki na bok/w dół + wysunięcie lewego przedramienia
            else if (t < 0.56f)
            {
                float k = EaseInOutCubic((t - 0.44f) / 0.12f);

                if (!_wasMedkitTossed && _fppMedkitObj != null)
                {
                    _wasMedkitTossed = true;
                    TossEmptyMedkitProp(_fppMedkitObj, Camera.main != null ? Camera.main.transform : transform);
                    _fppMedkitObj = null;
                    _fppLidPivot = null;
                }

                if (_fppLeftForearm != null)
                {
                    _fppLeftForearm.gameObject.SetActive(true);
                    _fppLeftForearm.localPosition = Vector3.Lerp(new Vector3(-0.24f, -0.32f, 0.34f), new Vector3(-0.04f, -0.11f, 0.40f), k);
                    _fppLeftForearm.localRotation = Quaternion.Slerp(Quaternion.Euler(24f, 52f, -26f), Quaternion.Euler(8f, 22f, -8f), k);
                }

                if (_fppBandageObj != null)
                {
                    _fppBandageObj.localPosition = Vector3.Lerp(new Vector3(0.11f, 0.02f, 0.39f), new Vector3(0.05f, -0.04f, 0.38f), k);
                    _fppBandageObj.localRotation = Quaternion.Slerp(Quaternion.Euler(18f, 40f, -24f), Quaternion.Euler(0f, 90f, 0f), k);
                }
            }
            // Faza 5 (0.56 - 0.88): Owijanie bandażem wokół przedramienia (2 płynne pełne pętle + narastający opatrunek)
            else
            {
                float wrapT = Mathf.Clamp01((t - 0.56f) / 0.27f);
                float exitT = Mathf.Clamp01((t - 0.83f) / 0.05f);

                if (_fppLeftForearm != null)
                {
                    _fppLeftForearm.gameObject.SetActive(true);
                    Vector3 baseArmPos = new Vector3(-0.04f, -0.11f, 0.40f);
                    Vector3 dropArmPos = new Vector3(-0.22f, -0.36f, 0.32f);
                    float sway = Mathf.Sin(wrapT * Mathf.PI * 4f) * 0.008f;
                    _fppLeftForearm.localPosition = Vector3.Lerp(baseArmPos + new Vector3(0f, sway, 0f), dropArmPos, EaseInOutCubic(exitT));
                    _fppLeftForearm.localRotation = Quaternion.Slerp(Quaternion.Euler(8f, 22f, -8f + sway * 180f), Quaternion.Euler(26f, 46f, -24f), EaseInOutCubic(exitT));

                    // Progresywne pojawianie się kolejnych warstw bandaża na przedramieniu
                    if (_fppWrapRings != null)
                    {
                        for (int i = 0; i < _fppWrapRings.Length; i++)
                        {
                            if (_fppWrapRings[i] == null) continue;
                            float ringStart = i * 0.22f;
                            float ringK = EaseInOutCubic(Mathf.Clamp01((wrapT - ringStart) / 0.20f));
                            _fppWrapRings[i].localScale = new Vector3(0.024f, 0.063f, 0.063f) * ringK;
                        }
                    }
                }

                if (_fppBandageObj != null)
                {
                    // Ruch orbitalny rolki bandaża wokół przedramienia (2 pełne obroty)
                    float angle = wrapT * Mathf.PI * 4f;
                    float orbitR = 0.068f;
                    float alongX = Mathf.Lerp(-0.02f, 0.065f, wrapT);
                    Vector3 orbitLocal = new Vector3(alongX, Mathf.Cos(angle) * orbitR, Mathf.Sin(angle) * orbitR);
                    Vector3 armCenter = _fppLeftForearm != null ? _fppLeftForearm.localPosition : new Vector3(-0.04f, -0.11f, 0.40f);
                    Vector3 targetPos = armCenter + orbitLocal;

                    _fppBandageObj.localPosition = Vector3.Lerp(targetPos, new Vector3(0.22f, -0.34f, 0.30f), EaseInOutCubic(exitT));
                    _fppBandageObj.localRotation = Quaternion.Euler(angle * Mathf.Rad2Deg, 90f, 0f);
                }
            }
        }

        private static void TossEmptyMedkitProp(GameObject medkitObj, Transform referenceTransform)
        {
            if (medkitObj == null)
                return;

            medkitObj.transform.SetParent(null, true);
            medkitObj.name = "Tossed_Empty_Medkit";

            // Prosty fizyczny rzut w dół/na lewo z obrotem i automatycznym zniknięciem po 1.5s
            TossedMedkitProp prop = medkitObj.AddComponent<TossedMedkitProp>();
            Vector3 vel = (-referenceTransform.right * 1.45f) + (referenceTransform.forward * 0.75f) + (Vector3.up * 0.65f);
            prop.Launch(vel, new Vector3(220f, -160f, 280f), 1.5f);
        }

        private void ApplyMedkitHeal()
        {
            if (_medkitCount <= 0 || playerStats == null || playerStats.IsDead)
                return;

            _medkitCount = Mathf.Max(0, _medkitCount - 1);
            float gained = playerStats.HealAndReturnAmount(HealAmount);

            if (healCompleteClip != null && audioSource != null)
            {
                audioSource.pitch = 1f;
                audioSource.PlayOneShot(healCompleteClip, 0.85f);
            }

            OnMedkitCountChanged?.Invoke(_medkitCount, MaxMedkits);
            OnMedkitMessage?.Invoke($"Użyto apteczki: +{Mathf.RoundToInt(gained)} HP");
            FPS.Systems.Audio.ArenaAnnouncer.NotifyMedkitUsed();
        }

        private void RestoreWeaponViewModel()
        {
            if (_hiddenWeaponTransform != null)
            {
                _hiddenWeaponTransform.gameObject.SetActive(true);
                _hiddenWeaponTransform.localPosition = _savedWeaponLocalPos;
                _hiddenWeaponTransform.localRotation = _savedWeaponLocalRot;
                _hiddenWeaponTransform = null;
            }
            _wasWeaponHidden = false;
        }

        public static Transform FindChildByName(Transform root, string targetName)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        public static GameObject CreateMedkitVisual(GameObject prefab, Transform parent, bool castShadows)
        {
            GameObject instance = prefab != null ? Instantiate(prefab, parent) : BuildProceduralUrpMedkit(parent);

            foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            ShadowCastingMode mode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = mode;

            return instance;
        }

        private static GameObject BuildProceduralUrpMedkit(Transform parent)
        {
            GameObject root = new GameObject("Medkit_Procedural");
            root.transform.SetParent(parent, false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Material bodyMat = new Material(urpLit) { color = new Color(0.93f, 0.94f, 0.96f, 1f) };
            Material crossMat = new Material(urpLit) { color = new Color(0.85f, 0.12f, 0.12f, 1f) };
            Material bandageMat = new Material(urpLit) { color = new Color(0.96f, 0.95f, 0.90f, 1f) };

            CreateNoShadowBox(root.transform, "Medkit_Base", new Vector3(0f, -0.01f, 0f), new Vector3(0.19f, 0.10f, 0.066f), bodyMat);
            CreateNoShadowBox(root.transform, "CrossV", new Vector3(0f, -0.01f, 0.036f), new Vector3(0.022f, 0.062f, 0.005f), crossMat);
            CreateNoShadowBox(root.transform, "CrossH", new Vector3(0f, -0.01f, 0.036f), new Vector3(0.062f, 0.022f, 0.005f), crossMat);

            GameObject lidPivot = new GameObject("Medkit_LidPivot");
            lidPivot.transform.SetParent(root.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.04f, -0.033f);
            CreateNoShadowBox(lidPivot.transform, "Medkit_Lid", new Vector3(0f, 0.014f, 0.033f), new Vector3(0.194f, 0.028f, 0.070f), bodyMat);

            CreateNoShadowBox(root.transform, "Medkit_BandageRoll", new Vector3(0f, 0.01f, 0f), new Vector3(0.06f, 0.045f, 0.045f), bandageMat);
            return root;
        }

        private static GameObject CreateNoShadowBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static float EaseInOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
        }
    }

    /// <summary>
    /// Krótkożyjący rekwizyt wyrzuconej pustej apteczki — spada łukiem z obrotem i znika po upływie czasu.
    /// </summary>
    public class TossedMedkitProp : MonoBehaviour
    {
        private Vector3 _velocity;
        private Vector3 _angularVel;
        private float _lifeRemaining = 1.5f;

        public void Launch(Vector3 velocity, Vector3 angularVelocityDeg, float lifetime)
        {
            _velocity = velocity;
            _angularVel = angularVelocityDeg;
            _lifeRemaining = lifetime;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            _velocity += Physics.gravity * dt;
            transform.position += _velocity * dt;
            transform.Rotate(_angularVel * dt, Space.Self);

            if (_lifeRemaining < 0.35f)
            {
                float s = Mathf.Clamp01(_lifeRemaining / 0.35f);
                transform.localScale = Vector3.one * (1.15f * s);
            }
        }
    }
}
