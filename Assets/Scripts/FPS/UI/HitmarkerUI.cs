using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Wyraźny hitmarker (krzyżyk X na celowniku) przy trafieniu zombie bronią palną lub pałką.
    /// Biały przy zwykłym trafieniu, większy czerwono-złoty przy celnym strzale w głowę lub zabójstwie.
    /// </summary>
    public class HitmarkerUI : MonoBehaviour
    {
        public static HitmarkerUI Instance { get; private set; }

        [Header("Referencje wizualne")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform markerRoot;
        [SerializeField] private Image[] tickImages;

        [Header("Kolory i czasy")]
        [SerializeField] private Color normalHitColor = Color.white;
        [SerializeField] private Color killHitColor = new Color(1f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color headshotHitColor = new Color(1f, 0.82f, 0.16f, 1f);
        [SerializeField] private float normalDuration = 0.12f;
        [SerializeField] private float criticalDuration = 0.20f;

        [Header("Dźwięk trafienia")]
        public AudioClip hitmarkerClip;
        [SerializeField] private AudioSource hitAudioSource;

        private float _fadeTimer;
        private float _activeDuration = 0.12f;

        private void Awake()
        {
            Instance = this;

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (markerRoot == null)
                markerRoot = GetComponent<RectTransform>();

            if (tickImages == null || tickImages.Length == 0)
                tickImages = GetComponentsInChildren<Image>(true);

            if (hitAudioSource == null)
            {
                hitAudioSource = gameObject.AddComponent<AudioSource>();
                hitAudioSource.playOnAwake = false;
                hitAudioSource.spatialBlend = 0f;
            }

            if (canvasGroup != null)
                canvasGroup.alpha = 0f;
        }

        public static void ShowHit(bool isHeadshot, bool isKill)
        {
            if (Instance != null)
                Instance.Trigger(isHeadshot || isKill, isHeadshot);

            DynamicCrosshairUI.NotifyHit(isHeadshot, isKill);
        }

        public void Trigger(bool isCritical, bool isHeadshot)
        {
            _activeDuration = isCritical ? criticalDuration : normalDuration;
            _fadeTimer = _activeDuration;

            // Złoty błysk dla trafienia w głowę (krytyk), czerwony dla zabójstwa, biały dla zwykłego trafienia
            Color c = isHeadshot ? headshotHitColor : (isCritical ? killHitColor : normalHitColor);
            if (tickImages != null)
            {
                for (int i = 0; i < tickImages.Length; i++)
                {
                    if (tickImages[i] != null)
                        tickImages[i].color = c;
                }
            }

            if (markerRoot != null)
                markerRoot.localScale = Vector3.one * (isHeadshot ? 1.44f : (isCritical ? 1.28f : 1.0f));

            if (canvasGroup != null)
                canvasGroup.alpha = 1f;

            if (hitmarkerClip != null && hitAudioSource != null)
            {
                hitAudioSource.pitch = isHeadshot ? 1.32f : (isCritical ? 1.12f : Random.Range(0.95f, 1.05f));
                hitAudioSource.PlayOneShot(hitmarkerClip, isCritical ? 0.88f : 0.65f);
            }
        }

        private void Update()
        {
            if (_fadeTimer <= 0f)
                return;

            _fadeTimer -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_fadeTimer / Mathf.Max(0.01f, _activeDuration));

            if (canvasGroup != null)
                canvasGroup.alpha = t;

            if (markerRoot != null)
                markerRoot.localScale = Vector3.Lerp(Vector3.one * 0.85f, markerRoot.localScale, t);
        }
    }
}
