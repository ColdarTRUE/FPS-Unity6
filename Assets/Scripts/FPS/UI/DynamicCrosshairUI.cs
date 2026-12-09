using System.Collections.Generic;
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

        [Header("Dynamiczny rozrzut (Spread)")]
        [SerializeField] private float spreadSmoothSpeed = 18f;
        [SerializeField] private float armMinOffsetPx = 10f;
        [SerializeField] private float armSpreadScale = 0.75f;
        [SerializeField] private float maxArmOffsetPx = 85f;
        [SerializeField] private float shotgunSpreadScale = 0.42f;
        [SerializeField] private float minShotgunRadiusPx = 16f;
        [SerializeField] private float maxShotgunRadiusPx = 76f;

        private Image[] _lineImages;
        private RectTransform[] _armRects;
        private Vector2[] _armBasePositions;
        private Vector2[] _armOutwardDirs;
        private Image _shotgunCircleImage;
        private RectTransform _shotgunCircleRt;
        private Texture2D _circleTexture;
        private Sprite _circleSprite;
        private Canvas _rootCanvas;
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
        private float _currentSpreadDegrees;

        private void Awake()
        {
            Instance = this;
            _rootRt = GetComponent<RectTransform>();
            _rootCanvas = GetComponentInParent<Canvas>();
            _lineImages = GetComponentsInChildren<Image>(true);
            CaptureCrosshairArms();
            CreateShotgunCircleCrosshair();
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
            if (_circleSprite != null)
                Destroy(_circleSprite);
            if (_circleTexture != null)
                Destroy(_circleTexture);
        }

        private void CaptureCrosshairArms()
        {
            if (_lineImages == null || _lineImages.Length == 0)
                return;

            List<Image> sourceArms = new List<Image>();
            for (int i = 0; i < _lineImages.Length; i++)
            {
                if (_lineImages[i] != null && _lineImages[i].gameObject != gameObject)
                    sourceArms.Add(_lineImages[i]);
            }

            // Jeśli scena ma tylko 2 skrzyżowane linie (HorizontalLine + VerticalLine na (0,0)),
            // rozdzielamy je na 4 symetryczne ramiona (+offset, -offset w osi X i Y).
            if (sourceArms.Count == 2 &&
                sourceArms[0].rectTransform.anchoredPosition.sqrMagnitude < 0.25f &&
                sourceArms[1].rectTransform.anchoredPosition.sqrMagnitude < 0.25f)
            {
                Image horiz = sourceArms[0].rectTransform.sizeDelta.x >= sourceArms[0].rectTransform.sizeDelta.y
                    ? sourceArms[0]
                    : sourceArms[1];
                Image vert = horiz == sourceArms[0] ? sourceArms[1] : sourceArms[0];

                float hLen = Mathf.Max(8f, horiz.rectTransform.sizeDelta.x * 0.5f);
                float hThick = Mathf.Max(2f, horiz.rectTransform.sizeDelta.y);
                float vThick = Mathf.Max(2f, vert.rectTransform.sizeDelta.x);
                float vLen = Mathf.Max(8f, vert.rectTransform.sizeDelta.y * 0.5f);

                Image rightArm = horiz;
                rightArm.name = "RightArm";
                Image leftArm = Instantiate(horiz.gameObject, transform).GetComponent<Image>();
                leftArm.name = "LeftArm";

                Image topArm = vert;
                topArm.name = "TopArm";
                Image bottomArm = Instantiate(vert.gameObject, transform).GetComponent<Image>();
                bottomArm.name = "BottomArm";

                _lineImages = new[] { rightArm, leftArm, topArm, bottomArm };
                Vector2[] sizes =
                {
                    new Vector2(hLen, hThick),
                    new Vector2(hLen, hThick),
                    new Vector2(vThick, vLen),
                    new Vector2(vThick, vLen)
                };
                Vector2[] dirs =
                {
                    Vector2.right,
                    Vector2.left,
                    Vector2.up,
                    Vector2.down
                };

                _armRects = new RectTransform[4];
                _armBasePositions = new Vector2[4];
                _armOutwardDirs = new Vector2[4];

                for (int i = 0; i < 4; i++)
                {
                    _lineImages[i].gameObject.SetActive(true);
                    _lineImages[i].enabled = true;
                    _lineImages[i].raycastTarget = false;
                    RectTransform rt = _lineImages[i].rectTransform;
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.localRotation = Quaternion.identity;
                    rt.localScale = Vector3.one;
                    rt.sizeDelta = sizes[i];
                    rt.anchoredPosition = dirs[i] * armMinOffsetPx;

                    _armRects[i] = rt;
                    _armBasePositions[i] = Vector2.zero;
                    _armOutwardDirs[i] = dirs[i];
                }
                return;
            }

            _armRects = new RectTransform[_lineImages.Length];
            _armBasePositions = new Vector2[_lineImages.Length];
            _armOutwardDirs = new Vector2[_lineImages.Length];

            for (int i = 0; i < _lineImages.Length; i++)
            {
                if (_lineImages[i] == null || _lineImages[i].gameObject == gameObject)
                    continue;

                _lineImages[i].gameObject.SetActive(true);
                RectTransform rt = _lineImages[i].rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                _armRects[i] = rt;
                _armBasePositions[i] = rt.anchoredPosition;

                if (rt.anchoredPosition.sqrMagnitude > 0.25f)
                {
                    _armOutwardDirs[i] = rt.anchoredPosition.normalized;
                }
                else
                {
                    _armOutwardDirs[i] = Vector2.zero;
                }
            }
        }

        private void CreateShotgunCircleCrosshair()
        {
            GameObject circleGo = new GameObject("ShotgunCircleCrosshair", typeof(RectTransform), typeof(Image));
            circleGo.transform.SetParent(transform, false);

            _shotgunCircleRt = circleGo.GetComponent<RectTransform>();
            _shotgunCircleRt.anchorMin = new Vector2(0.5f, 0.5f);
            _shotgunCircleRt.anchorMax = new Vector2(0.5f, 0.5f);
            _shotgunCircleRt.pivot = new Vector2(0.5f, 0.5f);
            _shotgunCircleRt.anchoredPosition = Vector2.zero;
            _shotgunCircleRt.sizeDelta = new Vector2(88f, 88f);

            _circleSprite = CreateCircleSprite(256);
            _shotgunCircleImage = circleGo.GetComponent<Image>();
            _shotgunCircleImage.sprite = _circleSprite;
            _shotgunCircleImage.color = defaultColor;
            _shotgunCircleImage.raycastTarget = false;
            _shotgunCircleImage.enabled = false;
        }

        private Sprite CreateCircleSprite(int size)
        {
            _circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float outerRadius = size * 0.47f;
            float innerRadius = outerRadius - 2.6f;
            float feather = 1.2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    float outerAlpha = Mathf.Clamp01((outerRadius - dist) / feather);
                    float innerAlpha = Mathf.Clamp01((dist - innerRadius) / feather);
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Min(outerAlpha, innerAlpha) * 255f);

                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            _circleTexture.SetPixels32(pixels);
            _circleTexture.Apply(false, false);

            return Sprite.Create(_circleTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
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
            bool isMelee = false;
            bool isShotgun = false;

            if (_mainCam != null && (_playerStats == null || !_playerStats.IsDead) && !UpgradeManager.IsUpgradeScreenOpen)
            {
                WeaponSlotData activeSlot = _hotbar != null ? _hotbar.ActiveWeapon : null;
                isMelee = activeSlot != null && activeSlot.slotType == HotbarSlotType.MeleeWeapon;
                isShotgun = !isMelee && _weaponController != null && _weaponController.IsShotgunEquipped;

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

            float targetSpreadDeg = (!isMelee && _weaponController != null)
                ? _weaponController.CurrentDynamicSpreadDegrees
                : 0f;
            float spreadBlend = 1f - Mathf.Exp(-spreadSmoothSpeed * dt);
            _currentSpreadDegrees = Mathf.Lerp(_currentSpreadDegrees, targetSpreadDeg, spreadBlend);

            float coneRadiusPx = ComputeSpreadRadiusPixels(_currentSpreadDegrees);
            float armSpreadOffset = isMelee
                ? 0f
                : Mathf.Clamp(armMinOffsetPx + coneRadiusPx * armSpreadScale, armMinOffsetPx, maxArmOffsetPx);

            for (int i = 0; i < _lineImages.Length; i++)
            {
                if (_lineImages[i] == null)
                    continue;

                _lineImages[i].enabled = !isShotgun;
                _lineImages[i].color = _currentColor;

                if (!isShotgun && _armRects != null && i < _armRects.Length && _armRects[i] != null && _armOutwardDirs[i] != Vector2.zero)
                {
                    _armRects[i].anchoredPosition = _armBasePositions[i] + _armOutwardDirs[i] * armSpreadOffset;
                }
            }

            if (_shotgunCircleImage != null && _shotgunCircleRt != null)
            {
                if (_shotgunCircleImage.gameObject.activeSelf != isShotgun)
                    _shotgunCircleImage.gameObject.SetActive(isShotgun);
                _shotgunCircleImage.enabled = isShotgun;
                _shotgunCircleImage.color = _currentColor;
                if (isShotgun)
                {
                    float circleRadius = Mathf.Clamp(coneRadiusPx * shotgunSpreadScale, minShotgunRadiusPx, maxShotgunRadiusPx);
                    _shotgunCircleRt.sizeDelta = Vector2.one * (circleRadius * 2f);
                }
            }

            if (_rootRt != null)
                _rootRt.localScale = Vector3.one * _currentScale;
        }

        private float ComputeSpreadRadiusPixels(float spreadDegrees)
        {
            if (spreadDegrees <= 0.001f)
                return 0f;

            float fov = _mainCam != null ? Mathf.Max(10f, _mainCam.fieldOfView) : 60f;
            float halfFovRad = fov * 0.5f * Mathf.Deg2Rad;
            float canvasHalfHeight = 540f;
            if (_rootCanvas != null && _rootCanvas.scaleFactor > 0.01f && _rootCanvas.pixelRect.height > 1f)
                canvasHalfHeight = (_rootCanvas.pixelRect.height / _rootCanvas.scaleFactor) * 0.5f;

            return (Mathf.Tan(spreadDegrees * Mathf.Deg2Rad) / Mathf.Tan(halfFovRad)) * canvasHalfHeight;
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
