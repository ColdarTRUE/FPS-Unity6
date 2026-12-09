using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    public enum LobbyTimeOfDay
    {
        Morning = 0,    // Ranek
        Noon = 1,       // Południe
        Afternoon = 2,  // Popołudnie
        Night = 3       // Noc
    }

    /// <summary>
    /// Kontroler Lobby 3D w stylu Fortnite na scenie MainMenu:
    /// - Wyświetla trójwymiarowy model gracza (Player_Survivor) stojący na leśnej polanie w tle menu głównego,
    /// - Obsługuje naturalny chwyt dwuręczny dla strzelb (Nova, Obrzyn) i karabinów (prawa ręka na chwycie, lewa na łożu)
    ///   oraz stabilny chwyt jednoręczny dla pistoletu i broni białej bez wbijania w klatkę piersiową,
    /// - Animuje wielowarstwowe płomienie ogniska i migotanie światła (także w Edit Mode przez [ExecuteAlways]),
    /// - Udostępnia 4-stanowy przełącznik pory dnia w Lobby (Ranek, Południe, Popołudnie, Noc) z zapisem w PlayerPrefs.
    /// </summary>
    [ExecuteAlways]
    public class MainMenuLobby3D : MonoBehaviour
    {
        public static MainMenuLobby3D Instance { get; private set; }

        private const string LobbyTimeOfDayPrefsKey = "FPS_Lobby_TimeOfDay_v1";

        private static readonly Color ActiveTodColor = new Color(0.15f, 0.62f, 0.32f, 1f);
        private static readonly Color ActiveTodOutline = new Color(0.38f, 0.96f, 0.56f, 0.95f);
        private static readonly Color InactiveTodColor = new Color(0.12f, 0.16f, 0.22f, 0.90f);
        private static readonly Color InactiveTodOutline = new Color(1f, 1f, 1f, 0.18f);

        [Header("Obiekty Lobby 3D")]
        public GameObject lobbyEnvironmentRoot;
        public Transform characterAnchor;
        public Light sunLight;
        public Light rimLight;
        public Light campfireLight;
        public Transform[] flameLayers;
        public ParticleSystem campfireParticles;

        [Header("Prefaby postaci i broni do podglądu w Lobby")]
        public GameObject playerModelPrefab;
        public GameObject batPrefab;
        public GameObject katanaPrefab;
        public GameObject pistolPrefab;
        public GameObject riflePrefab;
        public GameObject novaPrefab;
        public GameObject sawedOffPrefab;

        [Header("Pora dnia w Lobby")]
        public LobbyTimeOfDay currentTimeOfDay = LobbyTimeOfDay.Afternoon;

        private float _campfireBaseIntensity = 4.4f;
        private GameObject _spawnedPlayer;
        private PlayerCustomizationVisuals _playerVisuals;
        private Transform _pelvis;
        private Vector3 _pelvisBasePos;
        private Transform _torso;
        private Quaternion _torsoBaseRot;
        private Transform _head;
        private Quaternion _headBaseRot;
        private Transform _leftArm;
        private Quaternion _leftArmBaseRot;
        private Transform _rightArm;
        private Quaternion _rightArmBaseRot;
        private Transform _rightHandSocket;
        private GameObject _equippedWeaponObj;
        private GunsmithWeaponId _currentLobbyWeaponId = GunsmithWeaponId.Bat;
        private Vector3[] _flameBaseScales;
        private Vector3[] _flameBasePositions;
        private float _animTime;

        private GameObject _todSwitcherBar;
        private readonly Dictionary<LobbyTimeOfDay, Button> _todButtons = new Dictionary<LobbyTimeOfDay, Button>();

        public GameObject SpawnedPlayer => _spawnedPlayer;
        public GameObject EquippedWeaponObject => _equippedWeaponObj;
        public GunsmithWeaponId CurrentLobbyWeaponId => _currentLobbyWeaponId;
        public bool IsLobbyVisible => lobbyEnvironmentRoot != null && lobbyEnvironmentRoot.activeSelf;

        public static void SetLobbyVisible(bool visible)
        {
            if (Instance != null)
                Instance.ApplyVisibility(visible);
        }

        private void Awake()
        {
            if (Application.isPlaying)
                Instance = this;
            CacheFlameBaseTransforms();
        }

        private void OnEnable()
        {
            CacheFlameBaseTransforms();
            if (Application.isPlaying)
            {
                Instance = this;
                CharacterCustomizationProgression.OnCustomizationChanged += RefreshCharacterAppearance;
                GunsmithProgression.OnGunsmithChanged += RefreshCharacterAppearance;
            }
        }

        private void OnDisable()
        {
            if (Application.isPlaying)
            {
                CharacterCustomizationProgression.OnCustomizationChanged -= RefreshCharacterAppearance;
                GunsmithProgression.OnGunsmithChanged -= RefreshCharacterAppearance;
            }
        }

        private void OnDestroy()
        {
            if (Application.isPlaying && Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                ApplyTimeOfDay(currentTimeOfDay, savePrefs: false);
                return;
            }

            int saved = PlayerPrefs.GetInt(LobbyTimeOfDayPrefsKey, (int)LobbyTimeOfDay.Afternoon);
            if (saved >= 0 && saved <= 3)
                currentTimeOfDay = (LobbyTimeOfDay)saved;

            EnsureTimeOfDaySwitcherUI();
            ApplyTimeOfDay(currentTimeOfDay, savePrefs: false);
            EnsureLobbyCharacterSpawned();
            RefreshCharacterAppearance();
        }

        private void CacheFlameBaseTransforms()
        {
            if (flameLayers == null || flameLayers.Length == 0)
                return;

            if (_flameBaseScales == null || _flameBaseScales.Length != flameLayers.Length)
            {
                _flameBaseScales = new Vector3[flameLayers.Length];
                _flameBasePositions = new Vector3[flameLayers.Length];
                for (int i = 0; i < flameLayers.Length; i++)
                {
                    if (flameLayers[i] != null)
                    {
                        _flameBaseScales[i] = flameLayers[i].localScale;
                        _flameBasePositions[i] = flameLayers[i].localPosition;
                    }
                }
            }
        }

        public void ApplyVisibility(bool visible)
        {
            if (lobbyEnvironmentRoot != null)
                lobbyEnvironmentRoot.SetActive(visible);

            if (_todSwitcherBar != null)
                _todSwitcherBar.SetActive(visible);

            if (visible && Application.isPlaying)
            {
                EnsureLobbyCharacterSpawned();
                RefreshCharacterAppearance();
                ApplyTimeOfDay(currentTimeOfDay, savePrefs: false);
            }
        }

        public void SetTimeOfDay(LobbyTimeOfDay tod)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);

            ApplyTimeOfDay(tod, savePrefs: Application.isPlaying);
        }

        public void ApplyTimeOfDay(LobbyTimeOfDay tod, bool savePrefs = true)
        {
            currentTimeOfDay = tod;
            if (savePrefs && Application.isPlaying)
            {
                PlayerPrefs.SetInt(LobbyTimeOfDayPrefsKey, (int)tod);
                PlayerPrefs.Save();
            }

            Camera mainCam = Camera.main;
            switch (tod)
            {
                case LobbyTimeOfDay.Morning:
                    ConfigureLighting(
                        sunEuler: new Vector3(18f, 64f, 0f),
                        sunCol: new Color(1.00f, 0.88f, 0.78f, 1f),
                        sunInt: 1.40f,
                        rimCol: new Color(0.68f, 0.86f, 1.00f, 1f),
                        rimInt: 2.6f,
                        skyBg: new Color(0.42f, 0.56f, 0.68f, 1f),
                        fogCol: new Color(0.46f, 0.58f, 0.68f, 1f),
                        fogStart: 10f,
                        fogEnd: 32f,
                        ambient: new Color(0.45f, 0.50f, 0.56f, 1f),
                        campInt: 2.8f,
                        mainCam: mainCam);
                    break;

                case LobbyTimeOfDay.Noon:
                    ConfigureLighting(
                        sunEuler: new Vector3(58f, -24f, 0f),
                        sunCol: new Color(1.00f, 0.97f, 0.90f, 1f),
                        sunInt: 2.05f,
                        rimCol: new Color(0.74f, 0.90f, 1.00f, 1f),
                        rimInt: 2.2f,
                        skyBg: new Color(0.36f, 0.60f, 0.80f, 1f),
                        fogCol: new Color(0.44f, 0.64f, 0.78f, 1f),
                        fogStart: 12f,
                        fogEnd: 36f,
                        ambient: new Color(0.56f, 0.62f, 0.68f, 1f),
                        campInt: 1.8f,
                        mainCam: mainCam);
                    break;

                case LobbyTimeOfDay.Night:
                    ConfigureLighting(
                        sunEuler: new Vector3(42f, 138f, 0f),
                        sunCol: new Color(0.36f, 0.52f, 0.86f, 1f),
                        sunInt: 0.42f,
                        rimCol: new Color(0.34f, 0.56f, 0.96f, 1f),
                        rimInt: 4.5f,
                        skyBg: new Color(0.04f, 0.06f, 0.12f, 1f),
                        fogCol: new Color(0.05f, 0.08f, 0.14f, 1f),
                        fogStart: 6f,
                        fogEnd: 24f,
                        ambient: new Color(0.11f, 0.15f, 0.24f, 1f),
                        campInt: 7.8f,
                        mainCam: mainCam);
                    break;

                default: // Afternoon (Popołudnie — złota godzina)
                    ConfigureLighting(
                        sunEuler: new Vector3(22f, -42f, 0f),
                        sunCol: new Color(1.00f, 0.72f, 0.42f, 1f),
                        sunInt: 1.65f,
                        rimCol: new Color(0.48f, 0.72f, 0.98f, 1f),
                        rimInt: 3.2f,
                        skyBg: new Color(0.24f, 0.22f, 0.28f, 1f),
                        fogCol: new Color(0.28f, 0.24f, 0.26f, 1f),
                        fogStart: 8f,
                        fogEnd: 28f,
                        ambient: new Color(0.36f, 0.32f, 0.34f, 1f),
                        campInt: 4.4f,
                        mainCam: mainCam);
                    break;
            }

            RefreshTodButtons();
        }

        private void ConfigureLighting(
            Vector3 sunEuler, Color sunCol, float sunInt,
            Color rimCol, float rimInt,
            Color skyBg, Color fogCol, float fogStart, float fogEnd,
            Color ambient, float campInt, Camera mainCam)
        {
            if (sunLight != null)
            {
                sunLight.transform.localRotation = Quaternion.Euler(sunEuler);
                sunLight.color = sunCol;
                sunLight.intensity = sunInt;
            }

            if (rimLight != null)
            {
                rimLight.color = rimCol;
                rimLight.intensity = rimInt;
            }

            _campfireBaseIntensity = campInt;
            if (campfireLight != null)
                campfireLight.intensity = campInt;

            if (mainCam != null)
                mainCam.backgroundColor = skyBg;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientLight = ambient;
        }

        private void EnsureTimeOfDaySwitcherUI()
        {
            if (!Application.isPlaying || _todSwitcherBar != null)
                return;

            GameObject canvasObj = GameObject.Find("MainMenuCanvas");
            if (canvasObj == null)
                return;

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            _todSwitcherBar = new GameObject("LobbyTimeOfDayBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            _todSwitcherBar.transform.SetParent(canvasObj.transform, false);
            _todSwitcherBar.transform.SetAsFirstSibling();

            RectTransform rt = _todSwitcherBar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -20f);
            rt.sizeDelta = new Vector2(456f, 44f);

            Image bg = _todSwitcherBar.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.78f);

            HorizontalLayoutGroup hlg = _todSwitcherBar.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 5, 5);
            hlg.spacing = 6f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            (LobbyTimeOfDay tod, string label)[] opts =
            {
                (LobbyTimeOfDay.Morning, "RANEK"),
                (LobbyTimeOfDay.Noon, "POŁUDNIE"),
                (LobbyTimeOfDay.Afternoon, "POPOŁUDNIE"),
                (LobbyTimeOfDay.Night, "NOC")
            };

            _todButtons.Clear();
            for (int i = 0; i < opts.Length; i++)
            {
                LobbyTimeOfDay captured = opts[i].tod;
                GameObject btnGo = new GameObject("TodBtn_" + captured, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
                btnGo.transform.SetParent(_todSwitcherBar.transform, false);
                Outline ol = btnGo.GetComponent<Outline>();
                ol.effectDistance = new Vector2(1.2f, -1.2f);
                ol.useGraphicAlpha = false;

                Button btn = btnGo.GetComponent<Button>();
                btn.onClick.AddListener(() => SetTimeOfDay(captured));

                GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtGo.transform.SetParent(btnGo.transform, false);
                RectTransform tRt = txtGo.GetComponent<RectTransform>();
                tRt.anchorMin = Vector2.zero;
                tRt.anchorMax = Vector2.one;
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                TMP_Text tmp = txtGo.GetComponent<TextMeshProUGUI>();
                tmp.font = font;
                tmp.text = $"<b>{opts[i].label}</b>";
                tmp.fontSize = 13f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.raycastTarget = false;

                _todButtons[captured] = btn;
            }

            RefreshTodButtons();
        }

        private void RefreshTodButtons()
        {
            foreach (var kv in _todButtons)
            {
                Button btn = kv.Value;
                if (btn == null) continue;
                bool active = kv.Key == currentTimeOfDay;
                Image img = btn.GetComponent<Image>();
                if (img != null) img.color = active ? ActiveTodColor : InactiveTodColor;
                Outline ol = btn.GetComponent<Outline>();
                if (ol != null) ol.effectColor = active ? ActiveTodOutline : InactiveTodOutline;

                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = active ? new Color(1.08f, 1.08f, 1.08f, 1f) : new Color(1.16f, 1.16f, 1.16f, 1f);
                cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
                cb.selectedColor = Color.white;
                btn.colors = cb;
            }
        }

        private void EnsureLobbyCharacterSpawned()
        {
            if (!Application.isPlaying || _spawnedPlayer != null || playerModelPrefab == null || characterAnchor == null)
                return;

            _spawnedPlayer = Instantiate(playerModelPrefab, characterAnchor);
            _spawnedPlayer.name = "Lobby_Player_Survivor";
            _spawnedPlayer.transform.localPosition = Vector3.zero;
            _spawnedPlayer.transform.localRotation = Quaternion.identity;
            _spawnedPlayer.transform.localScale = Vector3.one;

            PlayerThirdPersonAnimator tpa = _spawnedPlayer.GetComponent<PlayerThirdPersonAnimator>();
            if (tpa != null) Destroy(tpa);
            foreach (Collider col in _spawnedPlayer.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            foreach (Transform t in _spawnedPlayer.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Pelvis":                _pelvis = t; _pelvisBasePos = t.localPosition; break;
                    case "Torso":                 _torso = t; _torsoBaseRot = t.localRotation; break;
                    case "Head":                  _head = t; _headBaseRot = t.localRotation; break;
                    case "LeftArm":               _leftArm = t; _leftArmBaseRot = t.localRotation; break;
                    case "RightArm":              _rightArm = t; _rightArmBaseRot = t.localRotation; break;
                    case "RightHandWeaponSocket":
                    case "RightHandSocket":       _rightHandSocket = t; break;
                }
            }

            // Jeśli RightHandWeaponSocket jest rodzeństwem RightArm (np. płaska hierarchia Player_Survivor), podpinamy go pod RightArm
            if (_rightHandSocket != null && _rightArm != null && _rightHandSocket.parent != _rightArm)
                _rightHandSocket.SetParent(_rightArm, worldPositionStays: true);

            _playerVisuals = _spawnedPlayer.GetComponent<PlayerCustomizationVisuals>();
            if (_playerVisuals == null)
                _playerVisuals = _spawnedPlayer.AddComponent<PlayerCustomizationVisuals>();
        }

        public void RefreshCharacterAppearance()
        {
            if (!Application.isPlaying)
                return;

            EnsureLobbyCharacterSpawned();
            if (_playerVisuals != null)
                _playerVisuals.ApplyFromProgression();

            RefreshLobbyWeapon();
        }

        private static bool IsTwoHandedWeapon(GunsmithWeaponId id)
        {
            return id == GunsmithWeaponId.Rifle
                || id == GunsmithWeaponId.NovaShotgun
                || id == GunsmithWeaponId.SawedOff;
        }

        private void RefreshLobbyWeapon()
        {
            if (_equippedWeaponObj != null)
            {
                Destroy(_equippedWeaponObj);
                _equippedWeaponObj = null;
            }

            Transform socket = _rightHandSocket != null ? _rightHandSocket : _rightArm;
            if (socket == null)
                return;

            GunsmithWeaponId startWep = GunsmithProgression.StartingWeapon;
            _currentLobbyWeaponId = startWep;

            GameObject prefab;
            float scale = 1f;
            switch (startWep)
            {
                case GunsmithWeaponId.Katana:
                    prefab = katanaPrefab != null ? katanaPrefab : batPrefab;
                    break;
                case GunsmithWeaponId.Pistol:
                    prefab = pistolPrefab;
                    break;
                case GunsmithWeaponId.Rifle:
                    prefab = riflePrefab;
                    break;
                case GunsmithWeaponId.NovaShotgun:
                    prefab = novaPrefab != null ? novaPrefab : riflePrefab;
                    scale = 0.90f;
                    break;
                case GunsmithWeaponId.SawedOff:
                    prefab = sawedOffPrefab != null ? sawedOffPrefab : pistolPrefab;
                    scale = 0.92f;
                    break;
                default:
                    prefab = batPrefab;
                    break;
            }

            if (prefab == null)
                return;

            _equippedWeaponObj = Instantiate(prefab, socket);
            _equippedWeaponObj.name = "Lobby_Weapon_" + startWep;
            _equippedWeaponObj.transform.localPosition = Vector3.zero;
            _equippedWeaponObj.transform.localRotation = Quaternion.identity;
            _equippedWeaponObj.transform.localScale = Vector3.one * scale;

            foreach (Collider c in _equippedWeaponObj.GetComponentsInChildren<Collider>(true))
                Destroy(c);

            WeaponAttachmentVisuals attVis = _equippedWeaponObj.GetComponent<WeaponAttachmentVisuals>();
            if (attVis == null) attVis = _equippedWeaponObj.AddComponent<WeaponAttachmentVisuals>();
            attVis.weaponId = startWep;
            attVis.ApplyFromProgression();

            // Natychmiastowe ustawienie pozy rąk i broni bez 1-klatkowego przeskoku
            UpdateCharacterPoseAndGrip(0f);
        }

        private void Update()
        {
            if (lobbyEnvironmentRoot != null && !lobbyEnvironmentRoot.activeInHierarchy)
                return;

            float dt = Application.isPlaying ? Time.unscaledDeltaTime : 0.016f;
            _animTime += dt;

            UpdateCampfireAnimation(_animTime);

            if (Application.isPlaying)
                UpdateCharacterPoseAndGrip(_animTime);
        }

        private void UpdateCampfireAnimation(float t)
        {
            CacheFlameBaseTransforms();
            if (flameLayers != null && _flameBaseScales != null)
            {
                for (int i = 0; i < flameLayers.Length; i++)
                {
                    Transform fl = flameLayers[i];
                    if (fl == null) continue;

                    float phase = t * (5.2f + i * 1.45f) + i * 1.7f;
                    float waveY = 1f + 0.22f * Mathf.Sin(phase) + 0.10f * Mathf.Sin(phase * 2.3f);
                    float waveXZ = 1f + 0.12f * Mathf.Cos(phase * 1.3f);
                    float swayX = Mathf.Sin(phase * 0.9f) * (0.025f + i * 0.004f);
                    float swayZ = Mathf.Cos(phase * 1.1f) * (0.025f + i * 0.004f);

                    Vector3 bScale = _flameBaseScales[i];
                    fl.localScale = new Vector3(bScale.x * waveXZ, bScale.y * waveY, bScale.z * waveXZ);
                    fl.localPosition = _flameBasePositions[i] + new Vector3(swayX, (waveY - 1f) * bScale.y * 0.35f, swayZ);
                    fl.localRotation = Quaternion.Euler(swayZ * 260f, t * (32f + i * 18f) * (i % 2 == 0 ? 1f : -1f), -swayX * 260f);
                }
            }

            if (campfireLight != null)
            {
                float flicker = 0.86f + 0.11f * Mathf.Sin(t * 7.8f) + 0.07f * Mathf.Sin(t * 14.1f);
                campfireLight.intensity = _campfireBaseIntensity * flicker;
            }
        }

        private void UpdateCharacterPoseAndGrip(float t)
        {
            float breath = Mathf.Sin(t * 2.0f);
            float sway = Mathf.Sin(t * 0.95f);

            if (_pelvis != null)
                _pelvis.localPosition = _pelvisBasePos + new Vector3(sway * 0.008f, breath * 0.011f, 0f);

            if (_torso != null)
                _torso.localRotation = _torsoBaseRot * Quaternion.Euler(breath * 1.2f, sway * 2.2f, sway * 1.0f);

            if (_head != null)
            {
                float lookYaw = Mathf.Sin(t * 0.55f) * 15f + Mathf.Sin(t * 1.15f) * 4f;
                float lookPitch = Mathf.Sin(t * 0.80f) * 3.0f - 1.0f;
                _head.localRotation = _headBaseRot * Quaternion.Euler(lookPitch, lookYaw, sway * 1.5f);
            }

            bool twoHanded = IsTwoHandedWeapon(_currentLobbyWeaponId);
            if (twoHanded)
            {
                // Heroiczny, stabilny chwyt dwuręczny przed klatką (prawa ręka na chwycie/spuście, lewa na łożu/pompce)
                if (_rightArm != null)
                    _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-56f - breath * 1.4f, -18f, 6f);
                if (_leftArm != null)
                    _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(-52f - breath * 1.4f, 34f, -10f);

                if (_equippedWeaponObj != null && _rightArm != null && _leftArm != null)
                {
                    // Dynamiczne wyrównanie osi lufy (+Z) z prawej dłoni dokładnie przez lewą dłoń (łoże przednie), zero wbijania w klatkę!
                    Vector3 rightHandWorld = _rightHandSocket != null
                        ? _rightHandSocket.position
                        : _rightArm.TransformPoint(new Vector3(0f, -0.50f, 0.02f));
                    Vector3 leftHandWorld = _leftArm.TransformPoint(new Vector3(0f, -0.50f, 0.02f));
                    Vector3 toLeftHand = leftHandWorld - rightHandWorld;
                    if (toLeftHand.sqrMagnitude > 0.0004f)
                    {
                        Vector3 aimDir = (toLeftHand.normalized + (_spawnedPlayer.transform.forward * 0.22f) + Vector3.up * 0.10f).normalized;
                        _equippedWeaponObj.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
                        Vector3 gripOffset = _currentLobbyWeaponId == GunsmithWeaponId.SawedOff
                            ? new Vector3(0f, 0.02f, 0.06f)
                            : new Vector3(0f, 0.02f, 0.09f);
                        _equippedWeaponObj.transform.position = rightHandWorld + _equippedWeaponObj.transform.TransformDirection(gripOffset);
                    }
                }
            }
            else if (_currentLobbyWeaponId == GunsmithWeaponId.Pistol)
            {
                // Pewny, czysty chwyt pistoletu wysunięty przed tułów (zero kolizji z klatką)
                if (_rightArm != null)
                    _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-44f - breath * 1.4f, -10f, 4f);
                if (_leftArm != null)
                    _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(-8f + breath * 1.6f, 6f, 4.5f);

                if (_equippedWeaponObj != null && _rightHandSocket != null)
                {
                    _equippedWeaponObj.transform.localPosition = new Vector3(0f, 0.01f, 0.04f);
                    _equippedWeaponObj.transform.localRotation = Quaternion.Euler(48f, -6f, 0f);
                }
            }
            else
            {
                // Broń biała (Pałka / Katana) — swobodny, naturalny chwyt u boku
                if (_rightArm != null)
                    _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-22f - breath * 1.5f, -6f, -6f);
                if (_leftArm != null)
                    _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(breath * 1.8f, 0f, 4.5f + breath * 1.0f);

                if (_equippedWeaponObj != null && _rightHandSocket != null)
                {
                    _equippedWeaponObj.transform.localPosition = new Vector3(0f, -0.02f, 0.03f);
                    _equippedWeaponObj.transform.localRotation = Quaternion.Euler(34f, 0f, -8f);
                }
            }
        }
    }
}
