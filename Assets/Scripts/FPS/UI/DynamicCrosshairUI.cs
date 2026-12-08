using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Dynamiczne podświetlanie celownika na środku ekranu:
    /// - biały w spoczynku,
    /// - czerwony po najechaniu na zombie bronią palną (z uwzględnieniem przeszkód),
    /// - wyraźny złoto-pomarańczowy akcent + powiększenie, gdy przeciwnik jest w zasięgu uderzenia bronią białą (Pałka / Katana),
    /// - krótki, wyrazisty błysk przy trafieniu (w tym wyróżnienie trafienia w głowę / krytycznego).
    /// </summary>
    public class DynamicCrosshairUI : MonoBehaviour
    {
        public static DynamicCrosshairUI Instance { get; private set; }

        [Header("Kolory stanów celownika")]
        [SerializeField] private Color defaultColor = new Color(1f, 1f, 1f, 0.92f);
        [SerializeField] private Color enemyAimColor = new Color(1f, 0.24f, 0.22f, 0.98f);
        [SerializeField] private Color meleeOutOfRangeEnemyColor = new Color(1f, 0.56f, 0.42f, 0.95f);
        [SerializeField] private Color meleeInRangeBatColor = new Color(1f, 0.78f, 0.16f, 1f);
        [SerializeField] private Color meleeInRangeKatanaColor = new Color(1f, 0.36f, 0.16f, 1f);
        [SerializeField] private Color hitFlashNormalColor = new Color(1f, 0.95f, 0.65f, 1f);
        [SerializeField] private Color hitFlashCritColor = new Color(1f, 0.84f, 0.15f, 1f);

        [Header("Parametry wykrywania")]
        [SerializeField] private float firearmDetectRange = 65f;
        [SerializeField] private float colorBlendSpeed = 18f;

        private Image[] _lineImages;
        private RectTransform _rootRt;
        private Camera _mainCam;
        private WeaponHotbarController _hotbar;
        private WeaponController _weaponController;
        private PlayerStats _playerStats;

        private float _hitFlashTimer;
        private float _hitFlashDuration = 0.11f;
        private bool _hitFlashCritical;
        private Color _currentColor;
        private float _currentScale = 1f;

        private void Awake()
        {
            Instance = this;
            _rootRt = GetComponent<RectTransform>();
            _lineImages = GetComponentsInChildren<Image>(true);
            _hotbar = FindAnyObjectByType<WeaponHotbarController>();
            _weaponController = FindAnyObjectByType<WeaponController>();
            _playerStats = FindAnyObjectByType<PlayerStats>();
            _mainCam = Camera.main;
            _currentColor = defaultColor;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static void NotifyHit(bool isHeadshot, bool isKill)
        {
            if (Instance != null)
                Instance.TriggerHitFlash(isHeadshot || isKill);
        }

        public void TriggerHitFlash(bool isCritical)
        {
            _hitFlashCritical = isCritical;
            _hitFlashDuration = isCritical ? 0.16f : 0.10f;
            _hitFlashTimer = _hitFlashDuration;
        }

        private void Update()
        {
            if (_lineImages == null || _lineImages.Length == 0)
                return;

            if (_mainCam == null)
                _mainCam = Camera.main;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_hitFlashTimer > 0f)
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);

            Color targetColor = defaultColor;
            float targetScale = 1.0f;

            if (_mainCam != null && (_playerStats == null || !_playerStats.IsDead) && !UpgradeManager.IsUpgradeScreenOpen)
            {
                WeaponSlotData activeSlot = _hotbar != null ? _hotbar.ActiveWeapon : null;
                bool isMelee = activeSlot != null && activeSlot.slotType == HotbarSlotType.MeleeWeapon;

                if (isMelee)
                {
                    float meleeRange = _weaponController != null ? _weaponController.meleeRange : 3.1f;
                    bool inMeleeRange = CheckMeleeTargetInRange(meleeRange);
                    if (inMeleeRange)
                    {
                        bool isKatana = _hotbar != null && _hotbar.IsKatanaSelected;
                        targetColor = isKatana ? meleeInRangeKatanaColor : meleeInRangeBatColor;
                        float pulse = 0.04f * Mathf.Sin(Time.unscaledTime * 12f);
                        targetScale = 1.24f + pulse;
                    }
                    else if (CheckEnemyUnderCrosshair(firearmDetectRange, out _))
                    {
                        targetColor = meleeOutOfRangeEnemyColor;
                        targetScale = 1.05f;
                    }
                }
                else
                {
                    if (CheckEnemyUnderCrosshair(firearmDetectRange, out _))
                    {
                        targetColor = enemyAimColor;
                        targetScale = 1.12f;
                    }
                }
            }

            // Krótki, czytelny błysk trafienia na celowniku
            if (_hitFlashTimer > 0f && _hitFlashDuration > 0.001f)
            {
                float flashK = Mathf.Clamp01(_hitFlashTimer / _hitFlashDuration);
                Color flashCol = _hitFlashCritical ? hitFlashCritColor : hitFlashNormalColor;
                targetColor = Color.Lerp(targetColor, flashCol, flashK);
                targetScale += (_hitFlashCritical ? 0.28f : 0.14f) * flashK;
            }

            float blend = 1f - Mathf.Exp(-colorBlendSpeed * dt);
            _currentColor = Color.Lerp(_currentColor, targetColor, blend);
            _currentScale = Mathf.Lerp(_currentScale, targetScale, blend);

            for (int i = 0; i < _lineImages.Length; i++)
            {
                if (_lineImages[i] != null)
                    _lineImages[i].color = _currentColor;
            }

            if (_rootRt != null)
                _rootRt.localScale = Vector3.one * _currentScale;
        }

        private bool CheckEnemyUnderCrosshair(float maxRange, out float hitDistance)
        {
            hitDistance = float.MaxValue;
            if (_mainCam == null)
                return false;

            Ray ray = new Ray(_mainCam.transform.position, _mainCam.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, maxRange, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null) continue;

                ZombieEnemy enemy = col.GetComponentInParent<ZombieEnemy>();
                if (enemy != null)
                {
                    if (enemy.IsDead) continue;
                    hitDistance = hits[i].distance;
                    return true;
                }

                // Przeszkoda (ściana / filar) zasłania wroga
                return false;
            }

            return false;
        }

        private bool CheckMeleeTargetInRange(float meleeRange)
        {
            if (_mainCam == null)
                return false;

            Transform origin = _mainCam.transform;
            Vector3 playerRefPos = _playerStats != null ? (_playerStats.transform.position + Vector3.up * 1.3f) : origin.position;
            float effectiveRange = meleeRange + 0.15f;

            // 1. Szybki test celownika bezpośrednio na wrogu w zasięgu
            if (CheckEnemyUnderCrosshair(effectiveRange + (CameraViewModeController.IsThirdPersonActive ? 3.2f : 0f), out _))
            {
                // Weryfikujemy dystans od rzeczywistej pozycji gracza (ważne w TPS)
                Ray ray = new Ray(origin.position, origin.forward);
                if (Physics.Raycast(ray, out RaycastHit h, effectiveRange + 3.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    ZombieEnemy z = h.collider != null ? h.collider.GetComponentInParent<ZombieEnemy>() : null;
                    if (z != null && !z.IsDead && Vector3.Distance(playerRefPos, z.transform.position + Vector3.up * 0.9f) <= effectiveRange)
                        return true;
                }
            }

            // 2. Test stożka uderzenia wręcz przed graczem
            float halfArc = _weaponController != null ? (_weaponController.meleeHitArcAngle * 0.5f) : 45f;
            Collider[] near = Physics.OverlapSphere(playerRefPos, effectiveRange, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < near.Length; i++)
            {
                Collider col = near[i];
                if (col == null || col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null)
                    continue;

                ZombieEnemy z = col.GetComponentInParent<ZombieEnemy>();
                if (z == null || z.IsDead)
                    continue;

                Vector3 toEnemy = (z.transform.position + Vector3.up * 0.9f) - playerRefPos;
                float dist = toEnemy.magnitude;
                if (dist > effectiveRange)
                    continue;

                if (dist <= 1.25f || Vector3.Angle(origin.forward, toEnemy.normalized) <= halfArc)
                    return true;
            }

            return false;
        }
    }
}
