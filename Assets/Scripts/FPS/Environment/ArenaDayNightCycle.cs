using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FPS.Systems
{
    public enum ArenaTimeOfDay
    {
        Day = 0,
        AfternoonSunset = 1,
        Night = 2
    }

    /// <summary>
    /// Cykl pory dnia na arenie (SampleScene): Dzień -> Pomarańczowe Popołudnie (zachód słońca) -> Głęboka Noc.
    /// Przy starcie areny losuje początkową porę dnia z równym prawdopodobieństwem (~33.3% każda),
    /// płynnie steruje oświetleniem, odbiciami, mgłą oraz ekspozycją Global Volume i udostępnia CurrentNightFactor.
    /// </summary>
    public class ArenaDayNightCycle : MonoBehaviour
    {
        public static float CurrentNightFactor { get; private set; }

        [Header("Referencje oświetlenia i post-processingu (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private Light sunLight;
        [SerializeField] private Volume globalVolume;

        [Header("Czas trwania pojedynczej fazy (sekundy)")]
        [SerializeField] private float phaseDurationSeconds = 65f;

        [Header("Dzień")]
        [SerializeField] private Vector3 daySunEuler = new Vector3(52f, 35f, 0f);
        [SerializeField] private Color dayLightColor = new Color(1.00f, 0.96f, 0.88f);
        [SerializeField] private float dayLightIntensity = 1.35f;
        [SerializeField] private Color dayAmbientColor = new Color(0.48f, 0.58f, 0.72f);
        [SerializeField] private Color dayFogColor = new Color(0.64f, 0.76f, 0.88f);
        [SerializeField] private float dayFogDensity = 0.007f;
        [SerializeField] private float dayReflectionIntensity = 1.0f;
        [SerializeField] private float dayPostExposure = 0.0f;

        [Header("Popołudnie (pomarańczowy zachód słońca)")]
        [SerializeField] private Vector3 sunsetSunEuler = new Vector3(14f, 64f, 0f);
        [SerializeField] private Color sunsetLightColor = new Color(1.00f, 0.54f, 0.22f);
        [SerializeField] private float sunsetLightIntensity = 1.15f;
        [SerializeField] private Color sunsetAmbientColor = new Color(0.68f, 0.36f, 0.22f);
        [SerializeField] private Color sunsetFogColor = new Color(0.88f, 0.48f, 0.24f);
        [SerializeField] private float sunsetFogDensity = 0.012f;
        [SerializeField] private float sunsetReflectionIntensity = 0.72f;
        [SerializeField] private float sunsetPostExposure = -0.08f;

        [Header("Noc (ciemny, klimatyczny nokturn z czytelnym konturem sylwetek)")]
        [SerializeField] private Vector3 nightSunEuler = new Vector3(26f, -42f, 0f);
        [SerializeField] private Color nightLightColor = new Color(0.26f, 0.40f, 0.72f);
        [SerializeField] private float nightLightIntensity = 0.16f;
        [SerializeField] private Color nightAmbientColor = new Color(0.042f, 0.062f, 0.115f);
        [SerializeField] private Color nightFogColor = new Color(0.022f, 0.035f, 0.068f);
        [SerializeField] private float nightFogDensity = 0.024f;
        [SerializeField] private float nightReflectionIntensity = 0.22f;
        [SerializeField] private float nightPostExposure = -0.55f;

        private float _cycleTime;
        private Camera _mainCam;
        private ColorAdjustments _colorAdjustments;
        private VolumeProfile _runtimeProfile;

        public ArenaTimeOfDay StartingPhase { get; private set; }
        public ArenaTimeOfDay CurrentPhase => (ArenaTimeOfDay)(Mathf.FloorToInt(_cycleTime / Mathf.Max(5f, phaseDurationSeconds)) % 3);

        private void Awake()
        {
            if (sunLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional)
                    {
                        sunLight = l;
                        break;
                    }
                }
            }

            if (globalVolume == null)
                globalVolume = FindAnyObjectByType<Volume>();

            if (globalVolume != null && globalVolume.sharedProfile != null)
            {
                // Klonujemy profil w runtime, żeby nie modyfikować assetu na dysku
                _runtimeProfile = Instantiate(globalVolume.sharedProfile);
                globalVolume.profile = _runtimeProfile;
                if (!_runtimeProfile.TryGet(out _colorAdjustments))
                    _colorAdjustments = _runtimeProfile.Add<ColorAdjustments>(true);
                if (_colorAdjustments != null)
                    _colorAdjustments.postExposure.overrideState = true;
            }

            _mainCam = Camera.main;
            CurrentNightFactor = 0f;
        }

        private void OnDestroy()
        {
            CurrentNightFactor = 0f;
            if (_runtimeProfile != null)
                Destroy(_runtimeProfile);
        }

        private void Start()
        {
            // Równe losowanie ~33.3% / ~33.3% / ~33.3% (0 = Dzień, 1 = Popołudnie/Zachód, 2 = Noc)
            int rolled = Random.Range(0, 3);
            StartingPhase = (ArenaTimeOfDay)rolled;
            _cycleTime = rolled * Mathf.Max(5f, phaseDurationSeconds);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            ApplyCycleVisuals();
        }

        public void SetTimeOfDay(ArenaTimeOfDay phase)
        {
            _cycleTime = (int)phase * Mathf.Max(5f, phaseDurationSeconds);
            ApplyCycleVisuals();
        }

        private void Update()
        {
            float totalDuration = Mathf.Max(5f, phaseDurationSeconds) * 3f;
            _cycleTime = (_cycleTime + Time.deltaTime) % totalDuration;
            ApplyCycleVisuals();
        }

        private void ApplyCycleVisuals()
        {
            float phaseDur = Mathf.Max(5f, phaseDurationSeconds);
            float phaseFloat = _cycleTime / phaseDur;
            int idxA = Mathf.FloorToInt(phaseFloat) % 3;
            int idxB = (idxA + 1) % 3;
            float rawT = phaseFloat - Mathf.Floor(phaseFloat);
            float blendT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rawT - 0.65f) / 0.35f));

            GetPhasePreset(idxA, out Vector3 eA, out Color lColA, out float lIntA, out Color ambA, out Color fogA, out float fogDA, out float reflA, out float expA, out float nightA);
            GetPhasePreset(idxB, out Vector3 eB, out Color lColB, out float lIntB, out Color ambB, out Color fogB, out float fogDB, out float reflB, out float expB, out float nightB);

            CurrentNightFactor = Mathf.Lerp(nightA, nightB, blendT);

            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Slerp(Quaternion.Euler(eA), Quaternion.Euler(eB), blendT);
                sunLight.color = Color.Lerp(lColA, lColB, blendT);
                sunLight.intensity = Mathf.Lerp(lIntA, lIntB, blendT);
            }

            Color curAmb = Color.Lerp(ambA, ambB, blendT);
            Color curFog = Color.Lerp(fogA, fogB, blendT);
            RenderSettings.ambientLight = curAmb;
            RenderSettings.fogColor = curFog;
            RenderSettings.fogDensity = Mathf.Lerp(fogDA, fogDB, blendT);
            RenderSettings.reflectionIntensity = Mathf.Lerp(reflA, reflB, blendT);

            if (_colorAdjustments != null)
                _colorAdjustments.postExposure.value = Mathf.Lerp(expA, expB, blendT);

            if (_mainCam == null)
                _mainCam = Camera.main;
            if (_mainCam != null && _mainCam.clearFlags == CameraClearFlags.SolidColor)
                _mainCam.backgroundColor = curFog;
        }

        private void GetPhasePreset(
            int idx,
            out Vector3 euler,
            out Color lightCol,
            out float intensity,
            out Color ambient,
            out Color fogCol,
            out float fogDens,
            out float reflInt,
            out float exposure,
            out float nightWeight)
        {
            switch (idx)
            {
                case 1:
                    euler = sunsetSunEuler;
                    lightCol = sunsetLightColor;
                    intensity = sunsetLightIntensity;
                    ambient = sunsetAmbientColor;
                    fogCol = sunsetFogColor;
                    fogDens = sunsetFogDensity;
                    reflInt = sunsetReflectionIntensity;
                    exposure = sunsetPostExposure;
                    nightWeight = 0.15f;
                    break;
                case 2:
                    euler = nightSunEuler;
                    lightCol = nightLightColor;
                    intensity = nightLightIntensity;
                    ambient = nightAmbientColor;
                    fogCol = nightFogColor;
                    fogDens = nightFogDensity;
                    reflInt = nightReflectionIntensity;
                    exposure = nightPostExposure;
                    nightWeight = 1.0f;
                    break;
                default:
                    euler = daySunEuler;
                    lightCol = dayLightColor;
                    intensity = dayLightIntensity;
                    ambient = dayAmbientColor;
                    fogCol = dayFogColor;
                    fogDens = dayFogDensity;
                    reflInt = dayReflectionIntensity;
                    exposure = dayPostExposure;
                    nightWeight = 0.0f;
                    break;
            }
        }
    }
}
