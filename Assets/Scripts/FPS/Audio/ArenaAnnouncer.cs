using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems.Audio
{
    public enum AnnouncerEventType
    {
        ArenaIntro,
        WaveStart,
        CrateOpened,
        FloorTrapPlaced,
        LowHealth,
        KillStreak,
        MeleeAction,
        NightFall,
        WaveCleared,
        TankSpawned,
        UpgradePicked,
        LastMagazine,
        WallTrapPlaced,
        MedkitUsed,
        ExploderSpawned
    }

    [Serializable]
    public class AnnouncerCategoryConfig
    {
        public AnnouncerEventType eventType;
        public List<AudioClip> clips = new List<AudioClip>();
        [Tooltip("Wyższy priorytet może przerwać mniej ważną kwestię (np. Nowa Fala > Seria Zabójstw > Pułapka).")]
        public int priority = 50;
        [Tooltip("Odtwórz maksymalnie RAZ na całą rozgrywkę (np. pierwsze postawienie pułapki podłogowej).")]
        public bool playOncePerSession = false;
        [Tooltip("Odtwórz maksymalnie RAZ na bieżącą falę/rundę.")]
        public bool playOncePerWave = false;
        [Tooltip("Minimalny odstęp w sekundach między kolejnymi odtworzeniami tej kategorii.")]
        public float cooldownSeconds = 12f;

        [NonSerialized] public bool playedThisSession;
        [NonSerialized] public bool playedThisWave;
        [NonSerialized] public float lastPlayedTime = -999f;
        [NonSerialized] public int lastClipIndex = -1;
    }

    /// <summary>
    /// Komentator Areny i Otwartego Świata (styl Ringmaster / Host z LoL Arena):
    /// - Jednolity łańcuch filtrów stadionowego nagłośnienia dla WSZYSTKICH kwestii komentatora:
    ///   AudioSource (2D, Pitch 1.09) -> HighPass (290 Hz) -> LowPass (4700 Hz) -> Distortion (0.11) -> Arena Reverb (decay 1.05s).
    /// - Obsługuje kategorie zdarzeń, losowanie wariantów bez powtórzeń, priorytety, flagi once-per-session / once-per-wave oraz cooldowny.
    /// - Głośność automatycznie respektuje globalne ustawienie z Opcji (AudioListener.volume).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class ArenaAnnouncer : MonoBehaviour
    {
        public static ArenaAnnouncer Instance { get; private set; }
        public static event Action<string, float> OnSubtitleTriggered;
        public static event Action OnSubtitleCleared;

        [Serializable]
        public class ClipSubtitleOverride
        {
            public AudioClip clip;
            [TextArea(1, 3)]
            public string subtitleText;
        }

        [Serializable]
        private class SubtitleJsonEntry
        {
            public string clipName;
            public string filePath;
            public string detectedText;
            public string subtitleText;
            public bool locked;
        }

        [Serializable]
        private class SubtitleJsonDatabase
        {
            public List<SubtitleJsonEntry> entries = new List<SubtitleJsonEntry>();
        }

        [Header("Napisy (opcjonalne nadpisania per AudioClip)")]
        public List<ClipSubtitleOverride> subtitleOverrides = new List<ClipSubtitleOverride>();

        private Dictionary<string, string> _jsonSubtitles;

        [Header("Intro na starcie sceny")]
        [Tooltip("Główny klip powitalny komentatora (np. Assets/Sounds/komentator.mp3).")]
        public AudioClip announcerClip;
        [Tooltip("Automatycznie odtwórz intro komentatora po wejściu na mapę.")]
        public bool playOnArenaStart = true;
        [Range(0f, 3f)]
        [Tooltip("Krótkie opóźnienie na starcie sceny, aby nie ucięło początku zdania podczas ładowania.")]
        public float startDelay = 0.7f;

        [Header("Kategorie kwestii, priorytety i limity odtwarzania")]
        public List<AnnouncerCategoryConfig> categories = new List<AnnouncerCategoryConfig>();

        [Header("Globalna ochrona przed spamem, kolejka i seria zabójstw")]
        [Range(0f, 10f)]
        [Tooltip("Minimalna przerwa po zakończeniu kwestii przed kolejną drobną reakcją.")]
        public float globalMinGapSeconds = 1.5f;
        [Range(0, 4)]
        [Tooltip("Maksymalna liczba ważnych zdarzeń oczekujących w kolejce, gdy komentator już mówi.")]
        public int maxQueuedImportantEvents = 2;
        [Range(2f, 20f)]
        [Tooltip("Czas ważności (sekundy) zakolejkowanej kwestii — po upływie tego czasu nieaktualne zdarzenie jest pomijane.")]
        public float queuedEventTTLSeconds = 8f;
        [Tooltip("Minimalny priorytet kategorii uprawniający do wejścia do kolejki (niższe reakcje są pomijane gdy kanał jest zajęty).")]
        public int queueMinPriority = 80;
        [Range(3f, 25f)]
        [Tooltip("Okno na starcie rundy, w którym odgrywana jest wyłącznie JEDNA kwestia startowa (bez sklejania z Tank/Kamikaze).")]
        public float roundStartSingleLineWindowSeconds = 12f;
        [Range(0.05f, 0.6f)]
        [Tooltip("Próg niskiego HP (0.30 = 30% max HP), poniżej którego komentator reaguje.")]
        public float lowHealthThreshold = 0.30f;
        [Range(2, 10)]
        [Tooltip("Liczba szybkich zabójstw w oknie czasowym uruchamiająca reakcję serii zabójstw.")]
        public int killStreakCount = 4;
        [Range(2f, 15f)]
        [Tooltip("Okno czasowe (sekundy) dla naliczania serii zabójstw.")]
        public float killStreakWindowSeconds = 6.5f;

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
        public float highPassCutoff = 290f;
        [Range(1f, 3f)]
        public float highPassResonanceQ = 1.15f;

        [Range(2200f, 8000f)]
        public float lowPassCutoff = 4700f;
        [Range(1f, 3f)]
        public float lowPassResonanceQ = 1.10f;

        [Range(0f, 0.4f)]
        public float distortionLevel = 0.11f;

        [Range(0.3f, 2.5f)]
        public float reverbDecayTime = 1.05f;
        [Range(-2500f, 0f)]
        public float reverbLevel = -950f;

        private AudioSource _source;
        private AudioHighPassFilter _highPass;
        private AudioLowPassFilter _lowPass;
        private AudioDistortionFilter _distortion;
        private AudioReverbFilter _reverb;

        private struct QueuedAnnouncerEvent
        {
            public AnnouncerEventType EventType;
            public float EnqueuedAt;
        }

        private bool _hasPlayedIntro;
        private bool _isPausedByMenu;
        private float _pausedAtUnscaledTime;
        private int _currentPlayingPriority = -1;
        private float _lastPlaybackEndTime = -999f;
        private float _roundStartLockUntil = -999f;
        private readonly Queue<float> _recentKillTimes = new Queue<float>();
        private readonly Queue<QueuedAnnouncerEvent> _pendingImportantQueue = new Queue<QueuedAnnouncerEvent>();

        public int PendingQueueCount => _pendingImportantQueue.Count;
        public bool IsPausedByMenu => _isPausedByMenu;

        public AudioSource Source => _source;

        public static void SetGamePaused(bool paused)
        {
            if (Instance != null)
                Instance.SetPaused(paused);
        }

        public static void StopAndClearAll()
        {
            if (Instance != null)
                Instance.StopAndClear();
        }

        public void SetPaused(bool paused)
        {
            if (paused)
            {
                if (_isPausedByMenu)
                    return;

                _isPausedByMenu = true;
                _pausedAtUnscaledTime = Time.unscaledTime;
                if (_source != null && _source.isPlaying)
                    _source.Pause();
            }
            else
            {
                if (!_isPausedByMenu)
                    return;

                _isPausedByMenu = false;
                float pausedDuration = Mathf.Max(0f, Time.unscaledTime - _pausedAtUnscaledTime);
                if (pausedDuration > 0f)
                {
                    _lastPlaybackEndTime += pausedDuration;
                    _roundStartLockUntil += pausedDuration;

                    int qCount = _pendingImportantQueue.Count;
                    for (int i = 0; i < qCount; i++)
                    {
                        QueuedAnnouncerEvent item = _pendingImportantQueue.Dequeue();
                        item.EnqueuedAt += pausedDuration;
                        _pendingImportantQueue.Enqueue(item);
                    }
                }

                if (_source != null && _currentPlayingPriority >= 0)
                    _source.UnPause();
            }
        }

        public void StopAndClear()
        {
            _isPausedByMenu = false;
            _currentPlayingPriority = -1;
            _pendingImportantQueue.Clear();
            if (_source != null)
                _source.Stop();
            OnSubtitleCleared?.Invoke();
        }

        private void Awake()
        {
            Instance = this;
            EnsureFilterChain();
            EnsureDefaultCategories();
            LoadSubtitlesFromResources();
            ApplySettings();
        }

        private void OnEnable()
        {
            PlayerProgression.OnAnnouncerVolumeChanged += ApplySettings;
        }

        private void OnDisable()
        {
            PlayerProgression.OnAnnouncerVolumeChanged -= ApplySettings;
        }

        public void LoadSubtitlesFromResources()
        {
            _jsonSubtitles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            TextAsset jsonAsset = Resources.Load<TextAsset>("AnnouncerSubtitles");
            if (jsonAsset == null || string.IsNullOrWhiteSpace(jsonAsset.text))
                return;

            try
            {
                SubtitleJsonDatabase db = JsonUtility.FromJson<SubtitleJsonDatabase>(jsonAsset.text);
                if (db != null && db.entries != null)
                {
                    for (int i = 0; i < db.entries.Count; i++)
                    {
                        SubtitleJsonEntry e = db.entries[i];
                        if (e != null && !string.IsNullOrWhiteSpace(e.clipName) && !string.IsNullOrWhiteSpace(e.subtitleText))
                            _jsonSubtitles[e.clipName.Trim()] = e.subtitleText.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ArenaAnnouncer] Nie udało się wczytać Resources/AnnouncerSubtitles.json: " + ex.Message);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                StopAndClear();
                Instance = null;
            }
        }

        private void Start()
        {
            PlayerProgression.ApplySavedSettings();
            ApplySettings();
            EnsureSubtitlesUIOnCanvas();

            if (playOnArenaStart && !_hasPlayedIntro)
            {
                _hasPlayedIntro = true;
                StartCoroutine(PlayIntroDelayedRoutine());
            }
        }

        private void EnsureSubtitlesUIOnCanvas()
        {
            if (FindAnyObjectByType<FPS.Systems.UI.AnnouncerSubtitlesUI>() != null)
                return;

            GameObject canvasObj = GameObject.Find("GameCanvas");
            if (canvasObj == null)
            {
                Canvas anyCanvas = FindAnyObjectByType<Canvas>();
                if (anyCanvas != null) canvasObj = anyCanvas.gameObject;
            }

            if (canvasObj != null)
                canvasObj.AddComponent<FPS.Systems.UI.AnnouncerSubtitlesUI>();
        }

        private void OnValidate()
        {
            EnsureFilterChain();
            ApplySettings();
        }

        private void Update()
        {
            if (!Application.isPlaying)
                return;

            ApplySettings();

            // Podczas pauzy (ESC) wstrzymujemy audio, odliczanie kolejki i nie czyścimy aktywnego napisu
            if (_isPausedByMenu)
                return;

            if (_source != null && !_source.isPlaying && _currentPlayingPriority >= 0)
            {
                _currentPlayingPriority = -1;
                _lastPlaybackEndTime = Time.unscaledTime;
                OnSubtitleCleared?.Invoke();
            }

            // Odtwarzanie ważnych zdarzeń z kolejki po zakończeniu bieżącej kwestii (z krótkim oddechem 0.35s)
            if (_source != null && !_source.isPlaying && _pendingImportantQueue.Count > 0 && (Time.unscaledTime - _lastPlaybackEndTime) >= 0.35f)
            {
                TryDequeueAndPlayNext();
            }
        }

        private void TryDequeueAndPlayNext()
        {
            float now = Time.unscaledTime;
            while (_pendingImportantQueue.Count > 0)
            {
                QueuedAnnouncerEvent next = _pendingImportantQueue.Dequeue();
                if ((now - next.EnqueuedAt) > queuedEventTTLSeconds)
                    continue;

                if (TryPlayEvent(next.EventType))
                    return;
            }
        }

        private bool EnqueueImportantEvent(AnnouncerEventType eventType)
        {
            if (maxQueuedImportantEvents <= 0 || _pendingImportantQueue.Count >= maxQueuedImportantEvents)
                return false;

            foreach (QueuedAnnouncerEvent existing in _pendingImportantQueue)
            {
                if (existing.EventType == eventType)
                    return false;
            }

            _pendingImportantQueue.Enqueue(new QueuedAnnouncerEvent
            {
                EventType = eventType,
                EnqueuedAt = Time.unscaledTime
            });
            return true;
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

        public void EnsureDefaultCategories()
        {
            if (categories == null)
                categories = new List<AnnouncerCategoryConfig>();

            EnsureCategoryExists(AnnouncerEventType.ArenaIntro, 100, playOncePerSession: true, playOncePerWave: false, cooldown: 999f);
            EnsureCategoryExists(AnnouncerEventType.WaveStart, 90, playOncePerSession: false, playOncePerWave: true, cooldown: 12f);
            EnsureCategoryExists(AnnouncerEventType.TankSpawned, 88, playOncePerSession: false, playOncePerWave: true, cooldown: 25f);
            EnsureCategoryExists(AnnouncerEventType.ExploderSpawned, 87, playOncePerSession: false, playOncePerWave: true, cooldown: 25f);
            EnsureCategoryExists(AnnouncerEventType.WaveCleared, 85, playOncePerSession: false, playOncePerWave: true, cooldown: 15f);
            EnsureCategoryExists(AnnouncerEventType.CrateOpened, 80, playOncePerSession: false, playOncePerWave: true, cooldown: 20f);
            EnsureCategoryExists(AnnouncerEventType.LastMagazine, 72, playOncePerSession: false, playOncePerWave: true, cooldown: 35f);
            EnsureCategoryExists(AnnouncerEventType.LowHealth, 70, playOncePerSession: false, playOncePerWave: true, cooldown: 35f);
            EnsureCategoryExists(AnnouncerEventType.UpgradePicked, 65, playOncePerSession: false, playOncePerWave: true, cooldown: 25f);
            EnsureCategoryExists(AnnouncerEventType.KillStreak, 60, playOncePerSession: false, playOncePerWave: false, cooldown: 22f);
            EnsureCategoryExists(AnnouncerEventType.MedkitUsed, 55, playOncePerSession: false, playOncePerWave: true, cooldown: 35f);
            EnsureCategoryExists(AnnouncerEventType.WallTrapPlaced, 52, playOncePerSession: true, playOncePerWave: false, cooldown: 60f);
            EnsureCategoryExists(AnnouncerEventType.FloorTrapPlaced, 50, playOncePerSession: true, playOncePerWave: false, cooldown: 60f);

            // Podpinamy główny klip intro, jeśli lista ArenaIntro jest pusta
            AnnouncerCategoryConfig introCfg = GetCategory(AnnouncerEventType.ArenaIntro);
            if (introCfg != null && introCfg.clips.Count == 0 && announcerClip != null)
                introCfg.clips.Add(announcerClip);
        }

        private void EnsureCategoryExists(AnnouncerEventType type, int priority, bool playOncePerSession, bool playOncePerWave, float cooldown)
        {
            if (GetCategory(type) != null)
                return;

            categories.Add(new AnnouncerCategoryConfig
            {
                eventType = type,
                priority = priority,
                playOncePerSession = playOncePerSession,
                playOncePerWave = playOncePerWave,
                cooldownSeconds = cooldown
            });
        }

        public AnnouncerCategoryConfig GetCategory(AnnouncerEventType type)
        {
            if (categories == null) return null;
            for (int i = 0; i < categories.Count; i++)
            {
                if (categories[i] != null && categories[i].eventType == type)
                    return categories[i];
            }
            return null;
        }

        public void ApplySettings()
        {
            if (_source == null)
                return;

            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.ignoreListenerVolume = false;
            _source.priority = 32;
            _source.pitch = Mathf.Clamp(pitch, 0.85f, 1.35f);
            float announcerMult = Application.isPlaying ? PlayerProgression.AnnouncerVolume : 1f;
            _source.volume = Mathf.Clamp(baseVolume, 0f, 1.5f) * announcerMult;

            float mega = Mathf.Clamp01(megaphoneStrength);
            float rev = Mathf.Clamp01(reverbStrength);

            if (_highPass != null)
            {
                _highPass.enabled = mega > 0.01f;
                _highPass.cutoffFrequency = Mathf.Lerp(40f, highPassCutoff, mega);
                _highPass.highpassResonanceQ = Mathf.Lerp(1f, highPassResonanceQ, mega);
            }

            if (_lowPass != null)
            {
                _lowPass.enabled = mega > 0.01f;
                _lowPass.cutoffFrequency = Mathf.Lerp(20000f, lowPassCutoff, mega);
                _lowPass.lowpassResonanceQ = Mathf.Lerp(1f, lowPassResonanceQ, mega);
            }

            if (_distortion != null)
            {
                float d = distortionLevel * mega;
                _distortion.enabled = d > 0.005f;
                _distortion.distortionLevel = Mathf.Clamp(d, 0f, 0.45f);
            }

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
            float remaining = Mathf.Max(0f, startDelay);
            while (remaining > 0f)
            {
                if (!_isPausedByMenu)
                    remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            while (_isPausedByMenu)
                yield return null;

            TryPlayEvent(AnnouncerEventType.ArenaIntro);
        }

        /// <summary>
        /// Próbuje odtworzyć losowy wariant z danej kategorii z uwzględnieniem flag, cooldownu i priorytetu.
        /// Zwraca true, jeśli kwestia została faktycznie uruchomiona.
        /// </summary>
        public bool TryPlayEvent(AnnouncerEventType eventType)
        {
            EnsureFilterChain();
            ApplySettings();

            AnnouncerCategoryConfig cfg = GetCategory(eventType);
            if (cfg == null || cfg.clips == null || cfg.clips.Count == 0)
            {
                if (eventType == AnnouncerEventType.ArenaIntro && announcerClip != null)
                    return PlayClipInternal(announcerClip, 100);
                return false;
            }

            if (cfg.playOncePerSession && cfg.playedThisSession)
                return false;

            if (cfg.playOncePerWave && cfg.playedThisWave)
                return false;

            float now = Time.unscaledTime;
            if (cfg.cooldownSeconds > 0f && (now - cfg.lastPlayedTime) < cfg.cooldownSeconds)
                return false;

            // Podczas pauzy (ESC) nie uruchamiamy nowego głosu — ważne zdarzenia i jednorazówki trafiają do kolejki
            if (_isPausedByMenu)
            {
                if (cfg.priority >= queueMinPriority || cfg.playOncePerSession)
                    EnqueueImportantEvent(eventType);
                return false;
            }

            // BLOKADA PRZERYWANIA: żaden nowy dźwięk nie może uciąć aktualnie odtwarzanej kwestii!
            // Ważne zdarzenia ORAZ jednorazowe kwestie sesji (np. pierwsze postawienie pułapki ściennej/podłogowej) trafiają do kolejki.
            if (_source != null && _source.isPlaying)
            {
                if (cfg.priority >= queueMinPriority || cfg.playOncePerSession)
                    EnqueueImportantEvent(eventType);
                return false;
            }

            if (cfg.priority < queueMinPriority && !cfg.playOncePerSession && (now - _lastPlaybackEndTime) < globalMinGapSeconds)
            {
                return false;
            }

            AudioClip chosen = PickClipForCategory(cfg);
            if (chosen == null)
                return false;

            if (!PlayClipInternal(chosen, cfg.priority))
                return false;

            cfg.playedThisSession = true;
            cfg.playedThisWave = true;
            cfg.lastPlayedTime = now;
            return true;
        }

        private static AudioClip PickClipForCategory(AnnouncerCategoryConfig cfg)
        {
            if (cfg == null || cfg.clips == null || cfg.clips.Count == 0)
                return null;

            // Przy pierwszym postawieniu pułapki ściennej w sesji priorytetowo odtwarzamy trap_wall_1
            if (cfg.eventType == AnnouncerEventType.WallTrapPlaced && !cfg.playedThisSession)
            {
                for (int i = 0; i < cfg.clips.Count; i++)
                {
                    if (cfg.clips[i] != null && string.Equals(cfg.clips[i].name, "trap_wall_1", StringComparison.OrdinalIgnoreCase))
                    {
                        cfg.lastClipIndex = i;
                        return cfg.clips[i];
                    }
                }
            }

            return PickRandomClipNoImmediateRepeat(cfg);
        }

        private static AudioClip PickRandomClipNoImmediateRepeat(AnnouncerCategoryConfig cfg)
        {
            int count = cfg.clips.Count;
            if (count == 0) return null;
            if (count == 1)
            {
                cfg.lastClipIndex = 0;
                return cfg.clips[0];
            }

            int idx = UnityEngine.Random.Range(0, count);
            if (idx == cfg.lastClipIndex)
                idx = (idx + 1) % count;

            cfg.lastClipIndex = idx;
            return cfg.clips[idx];
        }

        private bool PlayClipInternal(AudioClip clip, int priority)
        {
            if (clip == null || _source == null)
                return false;

            _source.Stop();
            _source.clip = clip;
            _source.Play();
            _currentPlayingPriority = priority;

            string subtitle = ResolveSubtitleForClip(clip);
            if (!string.IsNullOrEmpty(subtitle))
            {
                float effectiveDuration = clip.length / Mathf.Max(0.5f, _source.pitch);
                OnSubtitleTriggered?.Invoke(subtitle, effectiveDuration);
            }
            else
            {
                OnSubtitleCleared?.Invoke();
            }
            return true;
        }

        public string ResolveSubtitleForClip(AudioClip clip)
        {
            if (clip == null)
                return string.Empty;

            if (subtitleOverrides != null)
            {
                for (int i = 0; i < subtitleOverrides.Count; i++)
                {
                    if (subtitleOverrides[i] != null && subtitleOverrides[i].clip == clip && !string.IsNullOrWhiteSpace(subtitleOverrides[i].subtitleText))
                        return subtitleOverrides[i].subtitleText;
                }
            }

            if (_jsonSubtitles == null)
                LoadSubtitlesFromResources();

            if (_jsonSubtitles != null && _jsonSubtitles.TryGetValue(clip.name.Trim(), out string jsonSubtitle) && !string.IsNullOrWhiteSpace(jsonSubtitle))
                return jsonSubtitle;

            string key = clip.name.Trim().ToLowerInvariant();
            if (key.Contains("spectacular"))
                return "Spectacular!";
            if (key.Contains("unbevielieble") || key.Contains("unbelievable"))
                return "Unbelievable!";
            if (key.Contains("low_hp") || key.Contains("lowhp"))
                return "Taking heavy hits! Our contender is bleeding out — don't drop now!";
            if (key.Contains("opening_chest") || key.Contains("crate") || key.Contains("chest"))
                return "Cracking open a supply crate! Let's see what toys the arena gods dropped!";
            if (key.Contains("another_wave") || key.Contains("wave_03"))
                return "Another wave incoming! Don't blink, folks, the carnage is on!";
            if (key.Contains("komentator") || key.Contains("round_one") || key.Contains("wave_01"))
                return "Ladies and gentlemen, let's kick off ROUND ONE! Let's see how long this contestant lasts!";
            if (key.Contains("setting trap") || key.Contains("trap"))
                return "Planting a nasty little trap on the floor? Oh, I like your style!";

            return string.Empty;
        }

        public void ResetWaveFlags()
        {
            if (categories == null) return;
            for (int i = 0; i < categories.Count; i++)
            {
                if (categories[i] != null)
                    categories[i].playedThisWave = false;
            }
        }

        [ContextMenu("Test Play Announcer")]
        public void PlayAnnouncer()
        {
            EnsureFilterChain();
            ApplySettings();
            if (announcerClip != null)
                PlayClipInternal(announcerClip, 100);
        }

        // === Statyczne punkty wejścia dla systemów rozgrywki ===

        public static void NotifyWaveStarted(int roundNumber)
        {
            if (Instance == null) return;
            Instance.ResetWaveFlags();
            // Czyścimy zaległe zapowiedzi i otwieramy okno pojedynczej kwestii na start rundy
            Instance._pendingImportantQueue.Clear();
            Instance._roundStartLockUntil = Time.unscaledTime + Instance.roundStartSingleLineWindowSeconds;
            // W rundzie 1 gra intro (start_round_1/2), od rundy 2+ gra dokładnie jedna kwestia WaveStart
            if (roundNumber >= 2)
                Instance.TryPlayEvent(AnnouncerEventType.WaveStart);
        }

        public static void NotifyCrateOpened()
        {
            if (Instance == null) return;
            Instance.TryPlayEvent(AnnouncerEventType.CrateOpened);
        }

        public static bool NotifyFloorTrapPlaced()
        {
            if (Instance == null) return false;
            return Instance.TryPlayEvent(AnnouncerEventType.FloorTrapPlaced);
        }

        public static bool NotifyWallTrapPlaced()
        {
            if (Instance == null) return false;
            return Instance.TryPlayEvent(AnnouncerEventType.WallTrapPlaced);
        }

        public static void NotifyWaveCleared()
        {
            if (Instance == null) return;
            Instance.TryPlayEvent(AnnouncerEventType.WaveCleared);
        }

        public static void NotifyTankSpawned()
        {
            if (Instance == null) return;
            if (Time.unscaledTime < Instance._roundStartLockUntil) return;
            Instance.TryPlayEvent(AnnouncerEventType.TankSpawned);
        }

        public static void NotifyExploderSpawned()
        {
            if (Instance == null) return;
            if (Time.unscaledTime < Instance._roundStartLockUntil) return;
            Instance.TryPlayEvent(AnnouncerEventType.ExploderSpawned);
        }

        public static void NotifyUpgradePicked()
        {
            if (Instance == null) return;
            Instance.TryPlayEvent(AnnouncerEventType.UpgradePicked);
        }

        public static void NotifyLastMagazine()
        {
            if (Instance == null) return;
            Instance.TryPlayEvent(AnnouncerEventType.LastMagazine);
        }

        public static void NotifyMedkitUsed()
        {
            if (Instance == null) return;
            Instance.TryPlayEvent(AnnouncerEventType.MedkitUsed);
        }

        public static void NotifyLowHealth(float healthRatio)
        {
            if (Instance == null) return;
            if (healthRatio > 0f && healthRatio <= Instance.lowHealthThreshold)
                Instance.TryPlayEvent(AnnouncerEventType.LowHealth);
        }

        public static void NotifyZombieKilled()
        {
            if (Instance == null) return;
            float now = Time.unscaledTime;
            Instance._recentKillTimes.Enqueue(now);

            while (Instance._recentKillTimes.Count > 0 && (now - Instance._recentKillTimes.Peek()) > Instance.killStreakWindowSeconds)
                Instance._recentKillTimes.Dequeue();

            if (Instance._recentKillTimes.Count >= Instance.killStreakCount)
            {
                if (Instance.TryPlayEvent(AnnouncerEventType.KillStreak))
                    Instance._recentKillTimes.Clear();
            }
        }
    }
}
