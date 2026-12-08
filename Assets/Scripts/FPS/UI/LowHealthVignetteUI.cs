using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Stopniowe przyciemnianie ekranu oraz pulsująca czerwona winieta, gdy zdrowie gracza spada poniżej 50% HP.
    /// Płynnie narasta przy spadku HP i płynnie ustępuje przy leczeniu lub włączeniu/wyłączeniu Godmode.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class LowHealthVignetteUI : MonoBehaviour
    {
        [Header("Próg i intensywność przyciemnienia (< 50% HP)")]
        [Range(0.2f, 0.8f)]
        [SerializeField] private float lowHealthThreshold = 0.50f;
        [Range(0.1f, 0.8f)]
        [SerializeField] private float maxDarkenAlpha = 0.52f;
        [Range(0.1f, 0.9f)]
        [SerializeField] private float maxVignetteAlpha = 0.72f;
        [SerializeField] private float pulseSpeed = 4.2f;
        [SerializeField] private float fadeSmoothSpeed = 4.5f;
        [SerializeField] private Color vignetteColor = new Color(0.85f, 0.04f, 0.04f, 1f);
        [SerializeField] private Color darkenColor = new Color(0.04f, 0.0f, 0.01f, 1f);

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private PlayerStats playerStats;

        private RawImage _vignetteImage;
        private Image _darkenOverlay;
        private Texture2D _vignetteTexture;
        private float _currentDarkenAlpha;
        private float _currentVignetteAlpha;

        private void Awake()
        {
            _vignetteImage = GetComponent<RawImage>();
            _vignetteImage.raycastTarget = false;

            if (playerStats == null)
                playerStats = FindAnyObjectByType<PlayerStats>();

            BuildRadialVignetteTexture();
            CreateDarkenOverlayChild();
            ApplyAlphas(0f, 0f);
        }

        private void OnDestroy()
        {
            if (_vignetteTexture != null)
                Destroy(_vignetteTexture);
        }

        private void Update()
        {
            float targetDarken = 0f;
            float targetVignette = 0f;

            if (playerStats != null && !playerStats.IsDead && !playerStats.isGodmode && playerStats.maxHealth > 0f)
            {
                float hpRatio = Mathf.Clamp01(playerStats.currentHealth / playerStats.maxHealth);
                if (hpRatio < lowHealthThreshold)
                {
                    // 0 przy 50% HP -> 1 przy 0% HP
                    float severity = 1f - Mathf.Clamp01(hpRatio / lowHealthThreshold);
                    targetDarken = Mathf.Lerp(0.05f, maxDarkenAlpha, severity * severity);

                    float pulse = hpRatio < 0.30f
                        ? (0.58f + 0.42f * Mathf.Sin(Time.unscaledTime * pulseSpeed))
                        : 0.75f;
                    targetVignette = Mathf.Lerp(0.12f, maxVignetteAlpha, severity) * pulse;
                }
            }

            float dt = Time.unscaledDeltaTime * fadeSmoothSpeed;
            _currentDarkenAlpha = Mathf.MoveTowards(_currentDarkenAlpha, targetDarken, dt);
            _currentVignetteAlpha = Mathf.MoveTowards(_currentVignetteAlpha, targetVignette, dt);

            ApplyAlphas(_currentDarkenAlpha, _currentVignetteAlpha);
        }

        private void ApplyAlphas(float darkenAlpha, float vignetteAlpha)
        {
            if (_darkenOverlay != null)
            {
                Color dc = darkenColor;
                dc.a = darkenAlpha;
                _darkenOverlay.color = dc;
            }

            if (_vignetteImage != null)
            {
                Color vc = vignetteColor;
                vc.a = vignetteAlpha;
                _vignetteImage.color = vc;
            }
        }

        private void CreateDarkenOverlayChild()
        {
            Transform existing = transform.Find("ScreenDarkenOverlay");
            if (existing != null)
            {
                _darkenOverlay = existing.GetComponent<Image>();
                return;
            }

            GameObject go = new GameObject("ScreenDarkenOverlay", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            _darkenOverlay = go.GetComponent<Image>();
            _darkenOverlay.raycastTarget = false;
            _darkenOverlay.color = new Color(darkenColor.r, darkenColor.g, darkenColor.b, 0f);
        }

        private void BuildRadialVignetteTexture()
        {
            const int size = 128;
            _vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _vignetteTexture.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01((dist - 0.48f) / 0.62f);
                    float alpha = edge * edge;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            _vignetteTexture.SetPixels(pixels);
            _vignetteTexture.Apply();
            _vignetteImage.texture = _vignetteTexture;
        }
    }
}
