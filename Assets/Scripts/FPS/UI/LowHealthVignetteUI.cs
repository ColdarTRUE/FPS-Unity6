using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Pulsująca czerwona winieta na krawędziach ekranu, gdy zdrowie gracza spada poniżej 30%.
    /// Generuje lekki radialny gradient w pamięci (przezroczysty środek, czerwone brzegi).
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class LowHealthVignetteUI : MonoBehaviour
    {
        [Header("Parametry winiety niskiego HP")]
        [Range(0.1f, 0.5f)]
        [SerializeField] private float lowHealthThreshold = 0.30f;
        [SerializeField] private float pulseSpeed = 4.5f;
        [Range(0.1f, 0.9f)]
        [SerializeField] private float maxAlpha = 0.68f;
        [SerializeField] private Color vignetteColor = new Color(0.88f, 0.05f, 0.05f, 1f);

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private PlayerStats playerStats;

        private RawImage _rawImage;
        private Texture2D _vignetteTexture;

        private void Awake()
        {
            _rawImage = GetComponent<RawImage>();
            _rawImage.raycastTarget = false;

            if (playerStats == null)
                playerStats = FindAnyObjectByType<PlayerStats>();

            BuildRadialVignetteTexture();
            SetAlpha(0f);
        }

        private void OnDestroy()
        {
            if (_vignetteTexture != null)
                Destroy(_vignetteTexture);
        }

        private void Update()
        {
            if (playerStats == null || playerStats.IsDead || playerStats.maxHealth <= 0f)
            {
                SetAlpha(0f);
                return;
            }

            float hpRatio = playerStats.currentHealth / playerStats.maxHealth;
            if (hpRatio >= lowHealthThreshold)
            {
                SetAlpha(0f);
                return;
            }

            // Im niższe HP poniżej 30%, tym mocniejsze pulsowanie czerwonej winiety
            float severity = 1f - Mathf.Clamp01(hpRatio / lowHealthThreshold);
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            float targetAlpha = Mathf.Lerp(0.22f, maxAlpha, severity) * pulse;
            SetAlpha(targetAlpha);
        }

        private void SetAlpha(float alpha)
        {
            if (_rawImage == null)
                return;

            Color c = vignetteColor;
            c.a = alpha;
            _rawImage.color = c;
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
                    float edge = Mathf.Clamp01((dist - 0.52f) / 0.58f);
                    float alpha = edge * edge;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            _vignetteTexture.SetPixels(pixels);
            _vignetteTexture.Apply();
            _rawImage.texture = _vignetteTexture;
        }
    }
}
