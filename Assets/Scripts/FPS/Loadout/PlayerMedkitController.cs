using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje dedykowany slot apteczki (klawisz 5 / H):
    /// przechowywanie i limit apteczek, drop ze skrzynki, leczenie skalowane Drzewkiem Umiejętności i Infinity,
    /// oraz płynną 3-fazową animację użycia w widoku FPP (zsynchronizowaną z animacją TPS w PlayerThirdPersonAnimator).
    /// </summary>
    public class PlayerMedkitController : MonoBehaviour
    {
        [Header("Parametry bazowe apteczki")]
        [SerializeField] private int baseMaxMedkits = 3;
        [SerializeField] private float baseHealAmount = 35f;
        [SerializeField] private float baseUseDuration = 1.65f;

        [Header("Model 3D apteczki (Item_Medkit.fbx lub prefab)")]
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
        private float _currentDuration = 1.65f;
        private bool _healAppliedThisUse;
        private bool _wasWeaponHidden;

        private GameObject _fppMedkitRoot;
        private Transform _hiddenWeaponTransform;
        private Vector3 _savedWeaponLocalPos;
        private Quaternion _savedWeaponLocalRot;

        public int MedkitCount => _medkitCount;
        public int MaxMedkits => Mathf.Max(1, baseMaxMedkits + PlayerProgression.GetMedkitMaxCapacityBonus());
        public float HealAmount => baseHealAmount + PlayerProgression.GetTotalPermanentMedkitHealBonus();
        public float UseDuration => Mathf.Max(0.45f, baseUseDuration * PlayerProgression.GetMedkitUseSpeedMultiplier());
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

        /// <summary>
        /// Dodaje apteczki do dedykowanego slotu (z poszanowaniem maksymalnego limitu).
        /// Zwraca faktyczną liczbę dodanych sztuk.
        /// </summary>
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
            if (_isUsingMedkit)
                return false;

            if (playerStats == null || playerStats.IsDead)
                return false;

            if (_medkitCount <= 0)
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

            if (_fppMedkitRoot != null)
            {
                Destroy(_fppMedkitRoot);
                _fppMedkitRoot = null;
            }

            RestoreWeaponViewModel();
            OnMedkitUseStateChanged?.Invoke(false, 0f);
        }

        private void UpdateMedkitAnimation(float dt)
        {
            _useElapsed += dt;
            float t = Mathf.Clamp01(_useElapsed / Mathf.Max(0.05f, _currentDuration));

            // Faza 1 (0.00 - 0.18): Płynne opuszczenie aktywnej broni
            if (t < 0.18f)
            {
                float k = EaseInOutCubic(t / 0.18f);
                if (_hiddenWeaponTransform != null)
                {
                    _hiddenWeaponTransform.localPosition = _savedWeaponLocalPos + new Vector3(0.04f * k, -0.32f * k, -0.06f * k);
                    _hiddenWeaponTransform.localRotation = _savedWeaponLocalRot * Quaternion.Euler(28f * k, 8f * k, -10f * k);
                }
            }
            // Faza 2 (0.18 - 0.80): Podniesienie apteczki FPP, aplikacja z płynnym impulsem i uleczenie w 0.72
            else if (t < 0.80f)
            {
                if (!_wasWeaponHidden)
                {
                    _wasWeaponHidden = true;
                    if (_hiddenWeaponTransform != null)
                        _hiddenWeaponTransform.gameObject.SetActive(false);

                    SpawnFppMedkit();
                }

                float localT = (t - 0.18f) / 0.62f;
                AnimateFppMedkit(localT);

                if (!_healAppliedThisUse && t >= 0.72f)
                {
                    _healAppliedThisUse = true;
                    ApplyMedkitHeal();
                }
            }
            // Faza 3 (0.80 - 1.00): Schowanie apteczki i płynny powrót broni
            else
            {
                if (!_healAppliedThisUse)
                {
                    _healAppliedThisUse = true;
                    ApplyMedkitHeal();
                }

                if (_fppMedkitRoot != null)
                {
                    Destroy(_fppMedkitRoot);
                    _fppMedkitRoot = null;
                }

                if (_wasWeaponHidden)
                {
                    _wasWeaponHidden = false;
                    if (_hiddenWeaponTransform != null)
                        _hiddenWeaponTransform.gameObject.SetActive(true);
                }

                float k = EaseInOutCubic((t - 0.80f) / 0.20f);
                if (_hiddenWeaponTransform != null)
                {
                    _hiddenWeaponTransform.localPosition = Vector3.Lerp(
                        _savedWeaponLocalPos + new Vector3(0.03f, -0.28f, -0.05f),
                        _savedWeaponLocalPos,
                        k
                    );
                    _hiddenWeaponTransform.localRotation = Quaternion.Slerp(
                        _savedWeaponLocalRot * Quaternion.Euler(24f, 6f, -8f),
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
        }

        private void SpawnFppMedkit()
        {
            if (_fppMedkitRoot != null)
                Destroy(_fppMedkitRoot);

            Transform parent = hotbarController != null && hotbarController.WeaponHolder != null
                ? hotbarController.WeaponHolder
                : (Camera.main != null ? Camera.main.transform : transform);

            _fppMedkitRoot = new GameObject("FPP_Medkit_ViewModel");
            _fppMedkitRoot.transform.SetParent(parent, false);
            _fppMedkitRoot.transform.localPosition = new Vector3(0.06f, -0.40f, 0.36f);
            _fppMedkitRoot.transform.localRotation = Quaternion.Euler(22f, -18f, 10f);

            GameObject visual = CreateMedkitVisual(medkitModelPrefab, _fppMedkitRoot.transform, castShadows: false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            visual.transform.localScale = Vector3.one * 1.15f;

            if (hotbarController != null && hotbarController.FppArmPrefab != null)
            {
                GameObject arm = Instantiate(hotbarController.FppArmPrefab, _fppMedkitRoot.transform);
                arm.name = "FPP_Medkit_Arm";
                arm.transform.localPosition = new Vector3(0.09f, -0.08f, -0.06f);
                arm.transform.localRotation = Quaternion.Euler(8f, -12f, 12f);
                arm.transform.localScale = Vector3.one;

                foreach (Collider col in arm.GetComponentsInChildren<Collider>(true))
                    Destroy(col);
                foreach (Renderer r in arm.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void AnimateFppMedkit(float localT)
        {
            if (_fppMedkitRoot == null)
                return;

            Vector3 lowPos = new Vector3(0.08f, -0.36f, 0.34f);
            Vector3 readyPos = new Vector3(0.0f, -0.08f, 0.44f);
            Vector3 applyPos = new Vector3(-0.02f, -0.03f, 0.36f);

            Quaternion lowRot = Quaternion.Euler(28f, -20f, 14f);
            Quaternion readyRot = Quaternion.Euler(-8f, -10f, -4f);
            Quaternion applyRot = Quaternion.Euler(-16f, 8f, -12f);

            Vector3 pos;
            Quaternion rot;

            if (localT < 0.28f)
            {
                // Płynne podniesienie apteczki przed klatkę/kamerę
                float k = EaseInOutCubic(localT / 0.28f);
                pos = Vector3.Lerp(lowPos, readyPos, k);
                rot = Quaternion.Slerp(lowRot, readyRot, k);
            }
            else if (localT < 0.80f)
            {
                // Aplikacja: wyraźny, naturalny podwójny ruch dociśnięcia i opatrzenia
                float appT = (localT - 0.28f) / 0.52f;
                float pulse = Mathf.Sin(appT * Mathf.PI * 2f) * 0.5f + 0.5f;
                float arc = Mathf.Sin(appT * Mathf.PI);
                pos = Vector3.Lerp(readyPos, applyPos, pulse * 0.75f) + new Vector3(0f, -0.018f * arc, -0.025f * pulse);
                rot = Quaternion.Slerp(readyRot, applyRot, pulse * 0.85f);
            }
            else
            {
                // Płynne schowanie apteczki w dół
                float k = EaseInOutCubic((localT - 0.80f) / 0.20f);
                pos = Vector3.Lerp(readyPos, lowPos, k);
                rot = Quaternion.Slerp(readyRot, lowRot, k);
            }

            _fppMedkitRoot.transform.localPosition = pos;
            _fppMedkitRoot.transform.localRotation = rot;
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

        /// <summary>
        /// Tworzy instancję modelu 3D apteczki (z FBX/prefabu jeśli podpięty lub proceduralny low-poly fallback w URP).
        /// </summary>
        public static GameObject CreateMedkitVisual(GameObject prefab, Transform parent, bool castShadows)
        {
            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, parent);
            }
            else
            {
                instance = BuildProceduralUrpMedkit(parent);
            }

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

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");

            Material bodyMat = new Material(urpLit) { color = new Color(0.93f, 0.94f, 0.96f, 1f) };
            Material crossMat = new Material(urpLit) { color = new Color(0.85f, 0.12f, 0.12f, 1f) };
            Material trimMat = new Material(urpLit) { color = new Color(0.18f, 0.20f, 0.24f, 1f) };

            CreateBoxPart(root.transform, "Body", Vector3.zero, new Vector3(0.19f, 0.132f, 0.066f), bodyMat);
            CreateBoxPart(root.transform, "Trim", Vector3.zero, new Vector3(0.196f, 0.138f, 0.016f), trimMat);
            CreateBoxPart(root.transform, "CrossV_F", new Vector3(0f, 0f, 0.035f), new Vector3(0.024f, 0.072f, 0.006f), crossMat);
            CreateBoxPart(root.transform, "CrossH_F", new Vector3(0f, 0f, 0.035f), new Vector3(0.072f, 0.024f, 0.006f), crossMat);
            CreateBoxPart(root.transform, "CrossV_B", new Vector3(0f, 0f, -0.035f), new Vector3(0.024f, 0.072f, 0.006f), crossMat);
            CreateBoxPart(root.transform, "CrossH_B", new Vector3(0f, 0f, -0.035f), new Vector3(0.072f, 0.024f, 0.006f), crossMat);
            CreateBoxPart(root.transform, "HandleTop", new Vector3(0f, 0.086f, 0f), new Vector3(0.10f, 0.014f, 0.022f), trimMat);
            CreateBoxPart(root.transform, "HandleL", new Vector3(-0.042f, 0.074f, 0f), new Vector3(0.016f, 0.022f, 0.020f), trimMat);
            CreateBoxPart(root.transform, "HandleR", new Vector3(0.042f, 0.074f, 0f), new Vector3(0.016f, 0.022f, 0.020f), trimMat);

            return root;
        }

        private static void CreateBoxPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static float EaseInOutCubic(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f;
        }
    }
}
