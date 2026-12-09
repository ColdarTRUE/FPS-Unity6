using UnityEngine;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Kontroler Lobby 3D w stylu Fortnite na scenie MainMenu:
    /// - Wyświetla trójwymiarowy model gracza (Player_Survivor) stojący na leśnej polanie w tle menu głównego,
    /// - Synchronizuje w czasie rzeczywistym aktualną customizację ubioru (PlayerCustomizationVisuals)
    ///   oraz wybraną broń początkową i dodatki z Rusznikarza (GunsmithProgression + WeaponAttachmentVisuals),
    /// - Animuje subtelny oddech, balans ciała i rozglądanie się postaci oraz delikatne migotanie ogniska,
    /// - Bezpiecznie włącza/wyłącza obiekt sceny lobby przy przełączaniu na Rusznikarza, Customizację lub Drzewko,
    ///   zapobiegając kolizjom kamer i świateł podglądu 3D.
    /// </summary>
    public class MainMenuLobby3D : MonoBehaviour
    {
        public static MainMenuLobby3D Instance { get; private set; }

        [Header("Obiekty Lobby 3D")]
        public GameObject lobbyEnvironmentRoot;
        public Transform characterAnchor;
        public Light campfireLight;

        [Header("Prefaby postaci i broni do podglądu w Lobby")]
        public GameObject playerModelPrefab;
        public GameObject batPrefab;
        public GameObject katanaPrefab;
        public GameObject pistolPrefab;
        public GameObject riflePrefab;
        public GameObject novaPrefab;
        public GameObject sawedOffPrefab;

        [Header("Animacja bezczynności i ogniska")]
        [SerializeField] private float campfireBaseIntensity = 4.2f;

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
        private float _animTime;

        public GameObject SpawnedPlayer => _spawnedPlayer;
        public bool IsLobbyVisible => lobbyEnvironmentRoot != null && lobbyEnvironmentRoot.activeSelf;

        public static void SetLobbyVisible(bool visible)
        {
            if (Instance != null)
                Instance.ApplyVisibility(visible);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged += RefreshCharacterAppearance;
            GunsmithProgression.OnGunsmithChanged += RefreshCharacterAppearance;
        }

        private void OnDisable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged -= RefreshCharacterAppearance;
            GunsmithProgression.OnGunsmithChanged -= RefreshCharacterAppearance;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            EnsureLobbyCharacterSpawned();
            RefreshCharacterAppearance();
        }

        public void ApplyVisibility(bool visible)
        {
            if (lobbyEnvironmentRoot != null)
                lobbyEnvironmentRoot.SetActive(visible);

            if (visible)
            {
                EnsureLobbyCharacterSpawned();
                RefreshCharacterAppearance();
            }
        }

        private void EnsureLobbyCharacterSpawned()
        {
            if (_spawnedPlayer != null || playerModelPrefab == null || characterAnchor == null)
                return;

            _spawnedPlayer = Instantiate(playerModelPrefab, characterAnchor);
            _spawnedPlayer.name = "Lobby_Player_Survivor";
            _spawnedPlayer.transform.localPosition = Vector3.zero;
            _spawnedPlayer.transform.localRotation = Quaternion.identity;
            _spawnedPlayer.transform.localScale = Vector3.one;

            // Wyłączamy komponenty gameplayowe (animator TPS / collidery), zostawiamy czystą sylwetkę do lobby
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

            _playerVisuals = _spawnedPlayer.GetComponent<PlayerCustomizationVisuals>();
            if (_playerVisuals == null)
                _playerVisuals = _spawnedPlayer.AddComponent<PlayerCustomizationVisuals>();
        }

        public void RefreshCharacterAppearance()
        {
            EnsureLobbyCharacterSpawned();
            if (_playerVisuals != null)
                _playerVisuals.ApplyFromProgression();

            RefreshLobbyWeapon();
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
            GameObject prefab;
            Vector3 localEuler;
            float scale = 1f;
            switch (startWep)
            {
                case GunsmithWeaponId.Katana:
                    prefab = katanaPrefab != null ? katanaPrefab : batPrefab;
                    localEuler = new Vector3(18f, 0f, 0f);
                    break;
                case GunsmithWeaponId.Pistol:
                    prefab = pistolPrefab;
                    localEuler = new Vector3(84f, 0f, 0f);
                    break;
                case GunsmithWeaponId.Rifle:
                    prefab = riflePrefab;
                    localEuler = new Vector3(80f, -6f, 0f);
                    break;
                case GunsmithWeaponId.NovaShotgun:
                    prefab = novaPrefab != null ? novaPrefab : riflePrefab;
                    localEuler = new Vector3(80f, -6f, 0f);
                    scale = 0.92f;
                    break;
                case GunsmithWeaponId.SawedOff:
                    prefab = sawedOffPrefab != null ? sawedOffPrefab : pistolPrefab;
                    localEuler = new Vector3(84f, 0f, 0f);
                    scale = 0.92f;
                    break;
                default:
                    prefab = batPrefab;
                    localEuler = new Vector3(18f, 0f, 0f);
                    break;
            }

            if (prefab == null)
                return;

            _equippedWeaponObj = Instantiate(prefab, socket);
            _equippedWeaponObj.name = "Lobby_Weapon_" + startWep;
            _equippedWeaponObj.transform.localPosition = Vector3.zero;
            _equippedWeaponObj.transform.localRotation = Quaternion.Euler(localEuler);
            _equippedWeaponObj.transform.localScale = Vector3.one * scale;

            foreach (Collider c in _equippedWeaponObj.GetComponentsInChildren<Collider>(true))
                Destroy(c);

            WeaponAttachmentVisuals attVis = _equippedWeaponObj.GetComponent<WeaponAttachmentVisuals>();
            if (attVis == null) attVis = _equippedWeaponObj.AddComponent<WeaponAttachmentVisuals>();
            attVis.weaponId = startWep;
            attVis.ApplyFromProgression();
        }

        private void Update()
        {
            if (lobbyEnvironmentRoot != null && !lobbyEnvironmentRoot.activeInHierarchy)
                return;

            float dt = Time.unscaledDeltaTime;
            _animTime += dt;

            // Delikatna animacja bezczynności (oddech, balans ciała i rozglądanie się po lesie)
            float breath = Mathf.Sin(_animTime * 2.0f);
            float sway = Mathf.Sin(_animTime * 0.95f);

            if (_pelvis != null)
                _pelvis.localPosition = _pelvisBasePos + new Vector3(sway * 0.009f, breath * 0.012f, 0f);

            if (_torso != null)
                _torso.localRotation = _torsoBaseRot * Quaternion.Euler(breath * 1.4f, sway * 2.4f, sway * 1.2f);

            if (_head != null)
            {
                float lookYaw = Mathf.Sin(_animTime * 0.55f) * 16f + Mathf.Sin(_animTime * 1.15f) * 4f;
                float lookPitch = Mathf.Sin(_animTime * 0.80f) * 3.5f - 1.5f;
                _head.localRotation = _headBaseRot * Quaternion.Euler(lookPitch, lookYaw, sway * 1.8f);
            }

            if (_leftArm != null)
                _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(breath * 2.0f, 0f, 4.0f + breath * 1.1f);

            if (_rightArm != null)
                _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-14f - breath * 1.6f, -6f, -4.5f - breath * 1.0f);

            // Ciepłe, naturalne migotanie ogniska w leśnym lobby
            if (campfireLight != null)
            {
                float flicker = 0.88f + 0.12f * Mathf.Sin(_animTime * 7.5f) + 0.06f * Mathf.Sin(_animTime * 13.3f);
                campfireLight.intensity = campfireBaseIntensity * flicker;
            }
        }
    }
}
