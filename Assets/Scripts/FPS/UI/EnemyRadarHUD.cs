using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Lekki, czytelny radar taktyczny w lewym górnym rogu HUD (SampleScene).
    /// Obraca znaczniki przeciwników zgodnie z kierunkiem patrzenia gracza (góra = przód kamery)
    /// i pokazuje nadchodzące zombie w promieniu wykrywania (z wyróżnieniem bliskich zagrożeń).
    /// </summary>
    public class EnemyRadarHUD : MonoBehaviour
    {
        [Header("Parametry radaru")]
        [SerializeField] private float radarSize = 152f;
        [SerializeField] private Vector2 topLeftOffset = new Vector2(20f, -152f);
        [SerializeField] private float detectionRadius = 28f;
        [SerializeField] private float outerEdgeRadius = 48f;
        [SerializeField] private float closeThreatRadius = 7.5f;
        [SerializeField] private float scanInterval = 0.08f;

        [Header("Kolory znaczników")]
        [SerializeField] private Color enemyColor = new Color(1f, 0.24f, 0.24f, 0.96f);
        [SerializeField] private Color closeEnemyColor = new Color(1f, 0.56f, 0.14f, 1f);
        [SerializeField] private Color edgeEnemyColor = new Color(0.95f, 0.26f, 0.26f, 0.55f);

        private PlayerStats _playerStats;
        private WeaponHotbarController _hotbarController;
        private Transform _playerTransform;
        private Camera _playerCamera;

        private RectTransform _radarRoot;
        private RectTransform _blipsContainer;
        private readonly List<Image> _blipPool = new List<Image>();
        private ZombieEnemy[] _cachedEnemies = new ZombieEnemy[0];
        private float _nextScanTime;

        private Sprite _discSprite;
        private Sprite _dotSprite;
        private Texture2D _discTex;
        private Texture2D _dotTex;

        private void Awake()
        {
            _playerStats = FindAnyObjectByType<PlayerStats>();
            _hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            _playerTransform = _playerStats != null ? _playerStats.transform : null;
            _playerCamera = Camera.main;

            BuildRadarUI();
        }

        private void OnDestroy()
        {
            if (_discSprite != null) Destroy(_discSprite);
            if (_dotSprite != null) Destroy(_dotSprite);
            if (_discTex != null) Destroy(_discTex);
            if (_dotTex != null) Destroy(_dotTex);
        }

        private void Update()
        {
            if (_radarRoot == null)
                return;

            bool shouldHide = UpgradeManager.IsUpgradeScreenOpen
                || (_playerStats != null && _playerStats.IsDead)
                || (_hotbarController != null && _hotbarController.IsInventoryMenuOpen);

            if (_radarRoot.gameObject.activeSelf == shouldHide)
                _radarRoot.gameObject.SetActive(!shouldHide);

            if (shouldHide)
                return;

            if (_playerCamera == null)
                _playerCamera = Camera.main;

            if (_playerTransform == null && _playerStats != null)
                _playerTransform = _playerStats.transform;

            if (_playerTransform == null)
                return;

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + scanInterval;
                _cachedEnemies = FindObjectsByType<ZombieEnemy>();
            }

            UpdateEnemyBlips();
        }

        private void UpdateEnemyBlips()
        {
            Vector3 origin = _playerTransform.position;
            float yawDeg = _playerCamera != null ? _playerCamera.transform.eulerAngles.y : _playerTransform.eulerAngles.y;
            float yawRad = yawDeg * Mathf.Deg2Rad;
            float cosY = Mathf.Cos(yawRad);
            float sinY = Mathf.Sin(yawRad);

            float usableRadius = (radarSize * 0.5f) - 10f;
            int usedCount = 0;

            for (int i = 0; i < _cachedEnemies.Length; i++)
            {
                ZombieEnemy enemy = _cachedEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy)
                    continue;

                Vector3 delta = enemy.transform.position - origin;
                float worldX = delta.x;
                float worldZ = delta.z;
                float distSq = worldX * worldX + worldZ * worldZ;

                if (distSq > outerEdgeRadius * outerEdgeRadius)
                    continue;

                float dist = Mathf.Sqrt(distSq);

                // Obrót wektora przeciwnika do lokalnego układu kamery (+Y na radarze = przód gracza)
                float localRight = worldX * cosY - worldZ * sinY;
                float localForward = worldX * sinY + worldZ * cosY;

                float norm = dist > 0.001f ? Mathf.Clamp01(dist / detectionRadius) : 0f;
                Vector2 dir = dist > 0.001f ? new Vector2(localRight / dist, localForward / dist) : Vector2.zero;
                Vector2 blipPos = dir * (norm * usableRadius);

                Image blip = GetOrCreateBlip(usedCount++);
                blip.gameObject.SetActive(true);
                RectTransform rt = blip.rectTransform;
                rt.anchoredPosition = blipPos;

                if (dist <= closeThreatRadius)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
                    float sz = Mathf.Lerp(8.5f, 11.5f, pulse);
                    rt.sizeDelta = new Vector2(sz, sz);
                    blip.color = Color.Lerp(enemyColor, closeEnemyColor, pulse);
                }
                else if (dist <= detectionRadius)
                {
                    rt.sizeDelta = new Vector2(7.5f, 7.5f);
                    blip.color = enemyColor;
                }
                else
                {
                    // Przeciwnik poza głównym zasięgiem — mniejszy znacznik kierunkowy na krawędzi radaru
                    rt.sizeDelta = new Vector2(5.5f, 5.5f);
                    blip.color = edgeEnemyColor;
                }
            }

            for (int i = usedCount; i < _blipPool.Count; i++)
            {
                if (_blipPool[i].gameObject.activeSelf)
                    _blipPool[i].gameObject.SetActive(false);
            }
        }

        private Image GetOrCreateBlip(int index)
        {
            while (_blipPool.Count <= index)
            {
                GameObject dot = new GameObject($"Blip_{_blipPool.Count}", typeof(RectTransform), typeof(Image));
                dot.transform.SetParent(_blipsContainer, false);
                RectTransform rt = dot.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(7.5f, 7.5f);

                Image img = dot.GetComponent<Image>();
                img.sprite = _dotSprite;
                img.color = enemyColor;
                img.raycastTarget = false;
                dot.SetActive(false);
                _blipPool.Add(img);
            }

            return _blipPool[index];
        }

        private void BuildRadarUI()
        {
            _discSprite = CreateRadarDiscSprite(256, out _discTex);
            _dotSprite = CreateCircleDotSprite(32, out _dotTex);

            Transform parent = transform;
            Transform existing = parent.Find("EnemyRadar_TopLeft");
            if (existing != null)
                Destroy(existing.gameObject);

            GameObject rootObj = new GameObject("EnemyRadar_TopLeft", typeof(RectTransform), typeof(Image));
            rootObj.transform.SetParent(parent, false);
            _radarRoot = rootObj.GetComponent<RectTransform>();
            _radarRoot.anchorMin = new Vector2(0f, 1f);
            _radarRoot.anchorMax = new Vector2(0f, 1f);
            _radarRoot.pivot = new Vector2(0f, 1f);
            _radarRoot.anchoredPosition = topLeftOffset;
            _radarRoot.sizeDelta = new Vector2(radarSize, radarSize);

            Image discImg = rootObj.GetComponent<Image>();
            discImg.sprite = _discSprite;
            discImg.color = Color.white;
            discImg.raycastTarget = false;

            // Kontener na znaczniki wrogów
            GameObject blipsObj = new GameObject("EnemyBlips", typeof(RectTransform));
            blipsObj.transform.SetParent(rootObj.transform, false);
            _blipsContainer = blipsObj.GetComponent<RectTransform>();
            _blipsContainer.anchorMin = Vector2.zero;
            _blipsContainer.anchorMax = Vector2.one;
            _blipsContainer.offsetMin = Vector2.zero;
            _blipsContainer.offsetMax = Vector2.zero;

            // Środkowy znacznik gracza (jasny biało-cyjanowy punkt)
            GameObject centerDot = new GameObject("PlayerMarker", typeof(RectTransform), typeof(Image));
            centerDot.transform.SetParent(rootObj.transform, false);
            RectTransform cRt = centerDot.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(9f, 9f);
            Image cImg = centerDot.GetComponent<Image>();
            cImg.sprite = _dotSprite;
            cImg.color = new Color(0.55f, 0.96f, 1f, 1f);
            cImg.raycastTarget = false;

            // Wstępna pula znaczników (zero alokacji w trakcie rundy)
            for (int i = 0; i < 24; i++)
                GetOrCreateBlip(i);
        }

        private static Sprite CreateRadarDiscSprite(int size, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            float maxR = half - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float nr = r / maxR;

                    if (nr > 1.02f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Bazowe ciemne, półprzezroczyste tło taktyczne
                    Color col = new Color(0.05f, 0.08f, 0.12f, 0.78f);

                    // Stożek pola widzenia gracza skierowany w górę (+Y)
                    if (dy > 0f && nr < 0.97f)
                    {
                        float angle = Mathf.Abs(Mathf.Atan2(dx, dy)) * Mathf.Rad2Deg;
                        if (angle <= 40f)
                        {
                            float coneFade = (1f - nr * 0.65f) * (1f - angle / 42f);
                            col = Color.Lerp(col, new Color(0.28f, 0.78f, 0.95f, 0.84f), coneFade * 0.24f);
                        }
                    }

                    // Krzyż osi celowania
                    if ((Mathf.Abs(dx) < 0.85f || Mathf.Abs(dy) < 0.85f) && nr < 0.96f)
                    {
                        col = Color.Lerp(col, new Color(0.45f, 0.75f, 0.90f, 0.55f), 0.22f);
                    }

                    // Wewnętrzne pierścienie dystansu (35% i 70%)
                    if (Mathf.Abs(nr - 0.35f) < 0.011f || Mathf.Abs(nr - 0.70f) < 0.011f)
                    {
                        col = Color.Lerp(col, new Color(0.45f, 0.82f, 0.95f, 0.8f), 0.36f);
                    }

                    // Wyraźna zewnętrzna ramka radaru
                    if (nr >= 0.945f)
                    {
                        float rimAlpha = Mathf.Clamp01((1.015f - nr) / 0.025f);
                        col = new Color(0.38f, 0.82f, 0.98f, 0.72f * rimAlpha);
                    }

                    // Górny znacznik kierunku przodu (N / przód)
                    if (dy > maxR * 0.88f && Mathf.Abs(dx) < 3.2f && nr <= 1.0f)
                    {
                        col = new Color(0.65f, 0.98f, 1f, 0.96f);
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCircleDotSprite(int size, out Texture2D tex)
        {
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            float maxR = half - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((maxR - dist) / 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
