using System.Collections;
using UnityEngine;

namespace FPS.Systems.Audio
{
    /// <summary>
    /// Komentator Areny (styl Ringmaster / Host z LoL Arena):
    /// - Automatycznie odtwarza komentator.mp3 na starcie SampleScene po krótkim opóźnieniu (0.7s).
    /// - Buduje w czasie rzeczywistym łańcuch filtrów stadionowego megafonu / nagłośnienia areny:
    ///   AudioSource (2D, podbity Pitch) -> HighPass -> LowPass -> subtelny Distortion -> krótki Arena Reverb.
    /// - Pozwala na bieżąco dostrajać siłę efektu megafonu, pogłosu i Pitch w Inspectorze podczas Play Mode.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class ArenaAnnouncer : MonoBehaviour
    {
        [Header("Nagranie i start na arenie")]
        [Tooltip("Plik głosowy komentatora (np. Assets/Sounds/komentator.mp3).")]
        public AudioClip announcerClip;
        [Tooltip("Automatycznie odtwórz komentatora po wejściu na arenę.")]
        public bool playOnArenaStart = true;
        [Range(0f, 3f)]
        [Tooltip("Krótkie opóźnienie na starcie sceny, aby nie ucięło początku zdania podczas ładowania.")]
        public float startDelay = 0.7f;

        [Header("Energia i głośność (respektuje globalne Opcje)")]
        [Range(0f, 1.5f)]
        public float baseVolume = 1.0f;
        [Range(0.85f, 1.35f)]
        [Tooltip("Lekkie przyspieszenie i podbicie energii głosu (1.07–1.12 daje tempo komentatora z LoL Arena).")]
        public float pitch = 1.09f;

        [Header("Szybkie strojenie w Play Mode (suwaki główne)")]
        [Range(0f, 1f)]
        [Tooltip("Siła efektu megafonu / głośników areny (1.0 = pełne ustawienia HighPass/LowPass/Distortion poniżej).")]
        public float megaphoneStrength = 1.0f;
        [Range(0f, 1f)]
        [Tooltip("Siła pogłosu stadionowego (0 = suchy głos, 1 = pełny kontrolowany pogłos areny poniżej).")]
        public float reverbStrength = 1.0f;

        [Header("Szczegółowe parametry łańcucha filtrów")]
        [Range(150f, 600f)]
        [Tooltip("Odcięcie dołu (260–320 Hz usuwa dudnienie i nadaje charakter megafonu).")]
        public float highPassCutoff = 290f;
        [Range(1f, 3f)]
        public float highPassResonanceQ = 1.15f;

        [Range(2200f, 8000f)]
        [Tooltip("Odcięcie góry (4200–5200 Hz daje brzmienie głośników stadionowych przy pełnej czytelności słów).")]
        public float lowPassCutoff = 4700f;
        [Range(1f, 3f)]
        public float lowPassResonanceQ = 1.10f;

        [Range(0f, 0.4f)]
        [Tooltip("Bardzo subtelne przesterowanie (0.08–0.15) dające lekki pazur i chrypkę przy krzyku.")]
        public float distortionLevel = 0.11f;

        [Range(0.3f, 2.5f)]
        [Tooltip("Krótki czas zanikania pogłosu (0.8–1.2s), aby nie rozmywać szybkiej mowy.")]
        public float reverbDecayTime = 1.05f;
        [Range(-2500f, 0f)]
        [Tooltip("Poziom pogłosu w mB (ok. -950 mB daje wyraźną przestrzeń areny bez zlewania słów).")]
        public float reverbLevel = -950f;

        private AudioSource _source;
        private AudioHighPassFilter _highPass;
        private AudioLowPassFilter _lowPass;
        private AudioDistortionFilter _distortion;
        private AudioReverbFilter _reverb;
        private bool _hasPlayedIntro;

        public AudioSource Source => _source;

        private void Awake()
        {
            EnsureFilterChain();
            ApplySettings();
        }

        private void Start()
        {
            // Synchronizujemy globalną głośność z ustawień Opcji (AudioListener.volume)
            PlayerProgression.ApplySavedSettings();
            ApplySettings();

            if (playOnArenaStart && !_hasPlayedIntro)
            {
                _hasPlayedIntro = true;
                StartCoroutine(PlayIntroDelayedRoutine());
            }
        }

        private void OnValidate()
        {
            EnsureFilterChain();
            ApplySettings();
        }

        private void Update()
        {
            // Na bieżąco reaguje na strojenie w Inspectorze podczas Play Mode
            if (Application.isPlaying)
                ApplySettings();
        }

        public void EnsureFilterChain()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();

            if (_highPass == null) _highPass = GetComponent<AudioHighPassFilter>();
            if (_highPass == null) _highPass = gameObject.AddComponent<AudioHighPassFilter>();

            if (_lowPass == null) _lowPass = GetComponent<AudioLowPassFilter>();
            if (_lowPass == null) _lowPass = gameObject.AddComponent<AudioLowPassFilter>();

            if (_distortion == null) _distortion = GetComponent<AudioDistortionFilter>();
            if (_distortion == null) _distortion = gameObject.AddComponent<AudioDistortionFilter>();

            if (_reverb == null) _reverb = GetComponent<AudioReverbFilter>();
            if (_reverb == null) _reverb = gameObject.AddComponent<AudioReverbFilter>();
        }

        /// <summary>
        /// Nakłada wszystkie parametry AudioSource i filtrów (można wywoływać w czasie rzeczywistym).
        /// </summary>
        public void ApplySettings()
        {
            if (_source == null)
                return;

            // AudioSource 2D podpięty pod globalną głośność z Opcji (ignoreListenerVolume = false)
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.ignoreListenerVolume = false;
            _source.priority = 32;
            _source.pitch = Mathf.Clamp(pitch, 0.85f, 1.35f);
            _source.volume = Mathf.Clamp(baseVolume, 0f, 1.5f);
            if (announcerClip != null && _source.clip != announcerClip)
                _source.clip = announcerClip;

            float mega = Mathf.Clamp01(megaphoneStrength);
            float rev = Mathf.Clamp01(reverbStrength);

            // 1. HighPass — usuwa dudnienie i nadaje kontur megafonu
            if (_highPass != null)
            {
                _highPass.enabled = mega > 0.01f;
                _highPass.cutoffFrequency = Mathf.Lerp(40f, highPassCutoff, mega);
                _highPass.highpassResonanceQ = Mathf.Lerp(1f, highPassResonanceQ, mega);
            }

            // 2. LowPass — charakter głośników stadionowych przy zachowaniu czytelności spółgłosek
            if (_lowPass != null)
            {
                _lowPass.enabled = mega > 0.01f;
                _lowPass.cutoffFrequency = Mathf.Lerp(20000f, lowPassCutoff, mega);
                _lowPass.lowpassResonanceQ = Mathf.Lerp(1f, lowPassResonanceQ, mega);
            }

            // 3. Subtelny Distortion — lekki pazur i chrypka głośników przy krzyku
            if (_distortion != null)
            {
                float d = distortionLevel * mega;
                _distortion.enabled = d > 0.005f;
                _distortion.distortionLevel = Mathf.Clamp(d, 0f, 0.45f);
            }

            // 4. Krótki, kontrolowany Reverb areny (bazowany na presecie Arena, nie rozmywa szybkiej mowy)
            if (_reverb != null)
            {
                _reverb.enabled = rev > 0.01f;
                _reverb.reverbPreset = AudioReverbPreset.User;
                _reverb.dryLevel = 0f;
                _reverb.room = Mathf.Lerp(-2500f, -650f, rev);
                _reverb.roomHF = -550f;
                _reverb.roomLF = -400f;
                _reverb.decayTime = Mathf.Clamp(reverbDecayTime, 0.3f, 2.5f);
                _reverb.decayHFRatio = 0.55f;
                _reverb.reflectionsLevel = Mathf.Lerp(-2500f, -900f, rev);
                _reverb.reflectionsDelay = 0.018f;
                _reverb.reverbLevel = Mathf.Lerp(-2800f, reverbLevel, rev);
                _reverb.reverbDelay = 0.032f;
                _reverb.hfReference = 5000f;
                _reverb.lfReference = 250f;
                _reverb.diffusion = 85f;
                _reverb.density = 90f;
            }
        }

        private IEnumerator PlayIntroDelayedRoutine()
        {
            if (startDelay > 0f)
                yield return new WaitForSecondsRealtime(startDelay);

            PlayAnnouncer();
        }

        [ContextMenu("Test Play Announcer")]
        public void PlayAnnouncer()
        {
            EnsureFilterChain();
            ApplySettings();

            if (announcerClip == null || _source == null)
                return;

            _source.Stop();
            _source.clip = announcerClip;
            _source.Play();
        }
    }
}
