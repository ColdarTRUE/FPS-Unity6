using StarterAssets;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPS.Systems
{
    /// <summary>
    /// Proceduralny animator trzecioosobowy (TPP) modelu gracza (Player_Survivor).
    /// Obsługuje wszystkie stany ruchu i walki: Idle, Walk, Sprint, Jump/Fall/Land, Reload oraz Attack/Aim,
    /// zsynchronizowane z kontrolerem ruchu, bronią/pałką i cieniem na podłodze (a w przyszłości z multiplayerem).
    /// Dla lokalnego gracza w FPP ustawia ShadowCastingMode.ShadowsOnly, by sylwetka i trzymana broń rzucały
    /// pełny animowany cień bez zasłaniania kamery FPP.
    /// </summary>
    public class PlayerThirdPersonAnimator : MonoBehaviour
    {
        [Header("Tryb widoczności (FPP lokalny vs TPP / Multiplayer)")]
        [Tooltip("True = lokalny gracz FPP (model rzuca pełny cień, ale nie zasłania kamery). False = pełny model TPP (np. inny gracz w multiplayerze).")]
        public bool isLocalFirstPersonShadowOnly = true;

        [Header("Referencje systemów gracza (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private CharacterController characterController;
        [SerializeField] private StarterAssetsInputs starterInputs;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private PlayerMedkitController medkitController;
        [SerializeField] private PlayerStaminaAndDodge staminaAndDodge;

        [Header("Modele broni TPP do prawej dłoni (widoczne w cieniu i TPP)")]
        [SerializeField] private GameObject tppBatPrefab;
        public GameObject tppKatanaPrefab;
        [SerializeField] private GameObject tppPistolPrefab;
        [SerializeField] private GameObject tppRiflePrefab;
        public GameObject tppNovaPrefab;
        public GameObject tppSawedOffPrefab;
        public GameObject tppRevolverPrefab;

        [Header("Parametry płynności animacji")]
        [SerializeField] private float blendSpeed = 12f;

        /// <summary>
        /// Stabilna, półjawna (semi-implicit) sprężyna 2. rzędu (spring-damper) dla wartości skalarnych.
        /// Bezpiecznie ogranicza dt &lt;= 0.04f i dzieli duży krok na podkroki, aby nie eksplodować przy spadku FPS.
        /// </summary>
        private struct SpringFloat
        {
            public float Value;
            public float Velocity;

            public float Step(float target, float stiffness, float damping, float dt)
            {
                dt = Mathf.Min(dt, 0.04f);
                if (dt <= 0f)
                    return Value;

                int subSteps = dt > 0.02f ? 2 : 1;
                float h = dt / subSteps;
                for (int i = 0; i < subSteps; i++)
                {
                    float accel = (target - Value) * stiffness - Velocity * damping;
                    Velocity += accel * h;
                    Value += Velocity * h;
                }
                return Value;
            }

            public void Impulse(float deltaVelocity)
            {
                Velocity += deltaVelocity;
            }

            public void Reset(float value = 0f)
            {
                Value = value;
                Velocity = 0f;
            }
        }

        /// <summary>
        /// Stabilna, półjawna (semi-implicit) sprężyna 2. rzędu (spring-damper) dla wektorów 3D.
        /// </summary>
        private struct SpringVector3
        {
            public Vector3 Value;
            public Vector3 Velocity;

            public Vector3 Step(Vector3 target, float stiffness, float damping, float dt)
            {
                dt = Mathf.Min(dt, 0.04f);
                if (dt <= 0f)
                    return Value;

                int subSteps = dt > 0.02f ? 2 : 1;
                float h = dt / subSteps;
                for (int i = 0; i < subSteps; i++)
                {
                    Vector3 accel = (target - Value) * stiffness - Velocity * damping;
                    Velocity += accel * h;
                    Value += Velocity * h;
                }
                return Value;
            }

            public void Impulse(Vector3 deltaVelocity)
            {
                Velocity += deltaVelocity;
            }

            public void Reset(Vector3 value)
            {
                Value = value;
                Velocity = Vector3.zero;
            }
        }

        private Transform _pelvis;
        private Transform _torso;
        private Transform _head;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _rightHandSocket;

        private Vector3 _pelvisBasePos;
        private float _tppDodgeTimer;
        private float _tppDodgeDuration = 0.42f;
        private Vector2 _tppDodgeLocalDir = Vector2.up;

        public bool IsPlayingDodgeAnimation => _tppDodgeTimer > 0f;
        private Quaternion _pelvisBaseRot;
        private Quaternion _torsoBaseRot;
        private Quaternion _headBaseRot;
        private Quaternion _leftArmBaseRot;
        private Quaternion _rightArmBaseRot;
        private Quaternion _leftLegBaseRot;
        private Quaternion _rightLegBaseRot;

        private GameObject _currentTppWeaponObj;
        private Transform _currentTppMuzzlePoint;
        private HotbarSlotType _currentSlotType = HotbarSlotType.MeleeWeapon;

        public Transform CurrentTppMuzzleOrSocket => _currentTppMuzzlePoint != null ? _currentTppMuzzlePoint : _rightHandSocket;
        public GameObject CurrentTppWeaponObject => _currentTppWeaponObj;
        public GunsmithWeaponId CurrentTppWeaponId => _tppEquipWeaponId;

        private float _gaitPhase;
        private float _idlePhase;
        private float _smoothedSpeed;
        private Vector3 _smoothedLocalVel;
        private float _sprintBlend;
        private float _sprintWeaponBlend;
        private float _airBlend;
        private bool _wasGrounded = true;
        private float _peakFallSpeed;
        private float _takeoffTimer;
        private bool _jumpLeadLeft = true;
        private float _smoothedVerticalVel;

        // Sprężyny 2. rzędu do amortyzacji lądowania, wybicia, odrzutu i impulsów przeładowania
        private SpringFloat _pelvisVerticalSpring;
        private SpringFloat _torsoPitchSpring;
        private SpringFloat _landKneeSpring;
        private SpringFloat _recoilSpring;
        private SpringVector3 _reloadRightImpulseSpring;
        private int _reloadPhaseStage;

        private float _meleeSwingTimer;
        private const float MeleeSwingDuration = 0.36f;
        private bool _meleeSwingFromLeft;
        private float _combatAimOverrideTimer;
        private float _smoothedAimPitch;
        private float _smoothedAimYaw;
        private Camera _mainCam;
        private GameObject _tppMedkitObj;
        private Transform _tppMedkitLidPivot;
        private Quaternion _tppMedkitLidBaseRot;
        private Transform _tppBandageRoll;
        private bool _wasTppUsingMedkit;
        private bool _wasTppMedkitTossed;
        private float _tppEquipTimer;
        private float _tppEquipDuration = 0.30f;
        private GunsmithWeaponId _tppEquipWeaponId = GunsmithWeaponId.Bat;
        private bool _fppTorsoHiddenByDownLook;
        private PlayerCustomizationVisuals _customizationVisuals;

        private void Awake()
        {
            if (characterController == null) characterController = GetComponentInParent<CharacterController>();
            if (starterInputs == null) starterInputs = GetComponentInParent<StarterAssetsInputs>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (medkitController == null) medkitController = FindAnyObjectByType<PlayerMedkitController>();

            CacheRigBones();
            _customizationVisuals = GetComponent<PlayerCustomizationVisuals>();
            if (_customizationVisuals == null)
                _customizationVisuals = gameObject.AddComponent<PlayerCustomizationVisuals>();
            _customizationVisuals.ApplyFromProgression();
            ApplyShadowMode(gameObject);
        }

        private void OnEnable()
        {
            if (weaponController != null)
            {
                weaponController.OnMeleeSwingStarted += HandleMeleeSwingStarted;
                weaponController.OnFirearmShot += HandleFirearmShot;
            }

            if (hotbarController != null)
            {
                hotbarController.OnActiveSlotChanged += HandleActiveSlotChanged;
            }

            if (staminaAndDodge == null)
                staminaAndDodge = GetComponentInParent<PlayerStaminaAndDodge>();
            if (staminaAndDodge != null)
                staminaAndDodge.OnDodgeStarted += HandleDodgeStarted;
        }

        private void OnDisable()
        {
            if (weaponController != null)
            {
                weaponController.OnMeleeSwingStarted -= HandleMeleeSwingStarted;
                weaponController.OnFirearmShot -= HandleFirearmShot;
            }

            if (hotbarController != null)
            {
                hotbarController.OnActiveSlotChanged -= HandleActiveSlotChanged;
            }

            if (staminaAndDodge != null)
                staminaAndDodge.OnDodgeStarted -= HandleDodgeStarted;
        }

        private void Start()
        {
            if (hotbarController != null && hotbarController.ActiveWeapon != null)
                HandleActiveSlotChanged(hotbarController.ActiveSlotIndex, hotbarController.ActiveWeapon);
            else
                SpawnTppWeaponVisual(null);
        }

        private void CacheRigBones()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Pelvis":          _pelvis = t; break;
                    case "Torso":           _torso = t; break;
                    case "Head":            _head = t; break;
                    case "LeftArm":         _leftArm = t; break;
                    case "RightArm":        _rightArm = t; break;
                    case "LeftLeg":         _leftLeg = t; break;
                    case "RightLeg":        _rightLeg = t; break;
                    case "RightHandWeaponSocket":
                    case "RightHandSocket":
                        _rightHandSocket = t;
                        break;
                }
            }

            if (_pelvis != null) { _pelvisBasePos = _pelvis.localPosition; _pelvisBaseRot = _pelvis.localRotation; }
            if (_torso != null) _torsoBaseRot = _torso.localRotation;
            if (_head != null) _headBaseRot = _head.localRotation;
            if (_leftArm != null) _leftArmBaseRot = _leftArm.localRotation;
            if (_rightArm != null) _rightArmBaseRot = _rightArm.localRotation;
            if (_leftLeg != null) _leftLegBaseRot = _leftLeg.localRotation;
            if (_rightLeg != null) _rightLegBaseRot = _rightLeg.localRotation;
        }

        public void SetLocalShadowOnly(bool shadowOnly)
        {
            isLocalFirstPersonShadowOnly = shadowOnly;
            // Odświeżamy aktywny model broni TPS przy przełączaniu FPP <-> TPS, aby zawsze odpowiadał bieżącej broni gracza
            if (hotbarController != null && hotbarController.ActiveWeapon != null)
            {
                GunsmithWeaponId expectedId = ResolveGunsmithWeaponId(hotbarController.ActiveWeapon);
                if (_currentTppWeaponObj == null || _tppEquipWeaponId != expectedId)
                    SpawnTppWeaponVisual(hotbarController.ActiveWeapon);
            }
            ApplyShadowMode(gameObject);
        }

        private void ApplyShadowMode(GameObject target)
        {
            if (target == null) return;
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                if (!isLocalFirstPersonShadowOnly)
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                else
                {
                    // W trybie FPP: głowa, ręce TPP i broń TPP są zawsze ShadowsOnly;
                    // tułów (Torso) jest widoczny normalnie, ale płynnie przechodzi w ShadowsOnly przy ostrym patrzeniu w dół (> 38°),
                    // aby NIGDY nie zasłaniał podłoża, pickupów ani pułapek (nogi i cień na podłodze pozostają w pełni widoczne!)
                    bool isTorsoPart = _torso != null && (r.transform == _torso || r.transform.IsChildOf(_torso))
                        && !(_head != null && (r.transform == _head || r.transform.IsChildOf(_head)))
                        && !(_leftArm != null && (r.transform == _leftArm || r.transform.IsChildOf(_leftArm)))
                        && !(_rightArm != null && (r.transform == _rightArm || r.transform.IsChildOf(_rightArm)));

                    bool isUpperHiddenPart = (_head != null && (r.transform == _head || r.transform.IsChildOf(_head)))
                        || (_leftArm != null && (r.transform == _leftArm || r.transform.IsChildOf(_leftArm)))
                        || (_rightArm != null && (r.transform == _rightArm || r.transform.IsChildOf(_rightArm)))
                        || (_currentTppWeaponObj != null && r.transform.IsChildOf(_currentTppWeaponObj.transform))
                        || (_tppMedkitObj != null && r.transform.IsChildOf(_tppMedkitObj.transform))
                        || (_tppBandageRoll != null && r.transform.IsChildOf(_tppBandageRoll))
                        || (_fppTorsoHiddenByDownLook && isTorsoPart);
                    r.shadowCastingMode = isUpperHiddenPart ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
        }

        private void HandleMeleeSwingStarted(bool fromLeft)
        {
            _meleeSwingFromLeft = fromLeft;
            _meleeSwingTimer = MeleeSwingDuration;
        }

        private void HandleFirearmShot()
        {
            bool isRifle = _currentSlotType == HotbarSlotType.PrimaryWeapon;
            _recoilSpring.Impulse(isRifle ? 14.5f : 18.5f);
            _torsoPitchSpring.Impulse(isRifle ? -34f : -42f);
            // Po oddaniu strzału płynnie wracamy z pozycji biegowej broni na celownik
            _combatAimOverrideTimer = 0.48f;
        }

        private void HandleActiveSlotChanged(int _, WeaponSlotData weaponData)
        {
            _currentSlotType = weaponData != null ? weaponData.slotType : HotbarSlotType.MeleeWeapon;
            SpawnTppWeaponVisual(weaponData);
        }

        private GunsmithWeaponId ResolveGunsmithWeaponId(WeaponSlotData weaponData)
        {
            if (weaponData == null)
            {
                bool useKatana = hotbarController != null && hotbarController.IsKatanaSelected && tppKatanaPrefab != null;
                return useKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat;
            }

            if (weaponData.usesAmmo && weaponData.ammoType == AmmoType.Shotgun)
            {
                return !string.IsNullOrEmpty(weaponData.displayName)
                    && weaponData.displayName.IndexOf("Obrzyn", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? GunsmithWeaponId.SawedOff
                    : GunsmithWeaponId.NovaShotgun;
            }

            if (weaponData.usesAmmo && weaponData.ammoType == AmmoType.Pistol
                && !string.IsNullOrEmpty(weaponData.displayName)
                && weaponData.displayName.IndexOf("Rewolwer", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return GunsmithWeaponId.Revolver;
            }

            switch (weaponData.slotType)
            {
                case HotbarSlotType.PrimaryWeapon:
                    return GunsmithWeaponId.Rifle;
                case HotbarSlotType.SecondaryWeapon:
                    return GunsmithWeaponId.Pistol;
                default:
                    bool isKatana = hotbarController != null && hotbarController.IsKatanaSelected && tppKatanaPrefab != null;
                    return isKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat;
            }
        }

        private void SpawnTppWeaponVisual(WeaponSlotData weaponData)
        {
            if (_currentTppWeaponObj != null)
            {
                Destroy(_currentTppWeaponObj);
                _currentTppWeaponObj = null;
            }
            _currentTppMuzzlePoint = null;

            Transform socket = _rightHandSocket != null ? _rightHandSocket : _rightArm;
            if (socket == null)
                return;

            // Sprzątamy ewentualne pozostałe stare instancje broni w gnieździe dłoni TPS
            for (int i = socket.childCount - 1; i >= 0; i--)
            {
                Transform child = socket.GetChild(i);
                if (child != null && child.name.StartsWith("TPP_Weapon_"))
                    Destroy(child.gameObject);
            }

            HotbarSlotType slotType = weaponData != null ? weaponData.slotType : HotbarSlotType.MeleeWeapon;
            if (slotType != HotbarSlotType.MeleeWeapon && slotType != HotbarSlotType.PrimaryWeapon && slotType != HotbarSlotType.SecondaryWeapon)
                return;

            GunsmithWeaponId weaponId = ResolveGunsmithWeaponId(weaponData);
            GameObject prefab = null;
            Vector3 localOffset = Vector3.zero;
            Vector3 localEuler = Vector3.zero;
            float localScale = 1f;

            switch (weaponId)
            {
                case GunsmithWeaponId.Katana:
                    prefab = tppKatanaPrefab != null ? tppKatanaPrefab : tppBatPrefab;
                    localEuler = new Vector3(16f, 0f, 0f);
                    break;

                case GunsmithWeaponId.Bat:
                    prefab = tppBatPrefab;
                    localEuler = new Vector3(16f, 0f, 0f);
                    break;

                case GunsmithWeaponId.Pistol:
                    prefab = tppPistolPrefab != null ? tppPistolPrefab : (weaponData != null ? weaponData.viewModelPrefab : null);
                    localEuler = new Vector3(86f, 0f, 0f);
                    break;

                case GunsmithWeaponId.Revolver:
                    prefab = tppRevolverPrefab != null ? tppRevolverPrefab : (weaponData != null ? weaponData.viewModelPrefab : null);
                    localEuler = new Vector3(86f, 0f, 0f);
                    break;

                case GunsmithWeaponId.NovaShotgun:
                    prefab = tppNovaPrefab != null ? tppNovaPrefab : (weaponData != null ? weaponData.viewModelPrefab : null);
                    localOffset = new Vector3(0f, 0.01f, 0.02f);
                    localEuler = new Vector3(84f, -4f, 0f);
                    localScale = 0.92f;
                    break;

                case GunsmithWeaponId.SawedOff:
                    prefab = tppSawedOffPrefab != null ? tppSawedOffPrefab : (weaponData != null ? weaponData.viewModelPrefab : null);
                    localOffset = new Vector3(0f, 0.005f, 0.01f);
                    localEuler = new Vector3(86f, 0f, 0f);
                    localScale = 0.92f;
                    break;

                default: // Rifle
                    prefab = tppRiflePrefab != null ? tppRiflePrefab : (weaponData != null ? weaponData.viewModelPrefab : null);
                    localEuler = new Vector3(84f, -4f, 0f);
                    break;
            }

            if (prefab == null)
                return;

            _currentTppWeaponObj = Instantiate(prefab, socket);
            _currentTppWeaponObj.name = "TPP_Weapon_" + weaponId;
            _currentTppWeaponObj.transform.localPosition = localOffset;
            _currentTppWeaponObj.transform.localRotation = Quaternion.Euler(localEuler);
            _currentTppWeaponObj.transform.localScale = Vector3.one * localScale;

            // Stosujemy dodatki 3D na modelu TPS i cieniu gracza (w Roguelike: z instancji broni, w klasycznym: z Rusznikarza)
            WeaponAttachmentVisuals tppAtt = _currentTppWeaponObj.GetComponent<WeaponAttachmentVisuals>();
            if (tppAtt == null) tppAtt = _currentTppWeaponObj.AddComponent<WeaponAttachmentVisuals>();
            tppAtt.weaponId = weaponId;
            if (RoguelikeArenaManager.IsRoguelikeMode && hotbarController != null)
            {
                RoguelikeWeaponInstance rInst = RoguelikeArenaManager.Instance.GetEquippedInstance(hotbarController.ActiveSlotIndex);
                tppAtt.ApplyActiveAttachmentIds(rInst != null ? rInst.rolledAttachmentIds : null);
            }
            else
            {
                tppAtt.ApplyFromProgression();
            }

            foreach (Collider col in _currentTppWeaponObj.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            foreach (Transform t in _currentTppWeaponObj.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MuzzlePoint")
                {
                    _currentTppMuzzlePoint = t;
                    break;
                }
            }

            ApplyShadowMode(_currentTppWeaponObj);

            // Uruchamiamy zróżnicowaną animację wyciągania broni w TPS (i cieniu)
            _tppEquipWeaponId = weaponId;
            if (weaponId == GunsmithWeaponId.Rifle || weaponId == GunsmithWeaponId.NovaShotgun)
                _tppEquipDuration = 0.42f;
            else if (weaponId == GunsmithWeaponId.Pistol || weaponId == GunsmithWeaponId.SawedOff || weaponId == GunsmithWeaponId.Revolver)
                _tppEquipDuration = 0.30f;
            else
                _tppEquipDuration = weaponId == GunsmithWeaponId.Katana ? 0.34f : 0.32f;
            _tppEquipTimer = _tppEquipDuration;
        }

        private static void ApplyTppEquipPose(
            float invWeight,
            GunsmithWeaponId weaponId,
            ref float torsoPitch,
            ref float torsoYaw,
            ref Vector3 leftArmEuler,
            ref Vector3 rightArmEuler)
        {
            switch (weaponId)
            {
                case GunsmithWeaponId.Katana:
                    // Dobycie katany z lewego biodra po skosie
                    rightArmEuler = Vector3.Lerp(rightArmEuler, new Vector3(-22f, -44f, 16f), invWeight);
                    leftArmEuler = Vector3.Lerp(leftArmEuler, new Vector3(-34f, 24f, 10f), invWeight);
                    torsoYaw -= 12f * invWeight;
                    break;

                case GunsmithWeaponId.Pistol:
                case GunsmithWeaponId.SawedOff:
                case GunsmithWeaponId.Revolver:
                    // Szybkie dobycie pistoletu lub obrzyna
                    rightArmEuler = Vector3.Lerp(rightArmEuler, new Vector3(-16f, -14f, -12f), invWeight);
                    leftArmEuler = Vector3.Lerp(leftArmEuler, new Vector3(-24f, 14f, 8f), invWeight);
                    break;

                case GunsmithWeaponId.Rifle:
                case GunsmithWeaponId.NovaShotgun:
                    // Uniesienie ciężkiego karabinu lub strzelby Nova do barku obiema rękami
                    rightArmEuler = Vector3.Lerp(rightArmEuler, new Vector3(-28f, -26f, -14f), invWeight);
                    leftArmEuler = Vector3.Lerp(leftArmEuler, new Vector3(-32f, 32f, 16f), invWeight);
                    torsoPitch += 5.5f * invWeight;
                    break;

                default: // Bat
                    // Uniesienie pałki z dołu z lekkim zamachem
                    rightArmEuler = Vector3.Lerp(rightArmEuler, new Vector3(14f, -18f, -16f), invWeight);
                    break;
            }
        }

        private void LateUpdate()
        {
            if (_pelvis == null)
                return;

            float rawDt = Time.deltaTime;
            if (rawDt <= 0f)
                return;

            float dt = Mathf.Min(rawDt, 0.04f);

            // 1. Odczyt stanu ruchu (8-kierunkowy chód/strafe, sprint, wybicie, lot, miękkie lądowanie)
            Vector3 vel = characterController != null ? characterController.velocity : Vector3.zero;
            Vector3 localVel = transform.InverseTransformDirection(vel);
            float velSmooth = ExpSmooth(12f, dt);
            _smoothedLocalVel = Vector3.Lerp(_smoothedLocalVel, localVel, velSmooth);
            _smoothedVerticalVel = Mathf.Lerp(_smoothedVerticalVel, vel.y, ExpSmooth(14f, dt));

            float horizSpeed = new Vector3(vel.x, 0f, vel.z).magnitude;
            bool isGrounded = characterController == null || characterController.isGrounded;
            bool movingForward = starterInputs != null ? starterInputs.move.y > 0.1f : localVel.z > 0.4f;
            bool isSprinting = starterInputs != null && starterInputs.sprint && movingForward && horizSpeed > 3.6f && isGrounded;

            // Śledzenie maksymalnej prędkości opadania oraz impulsów sprężynowych wybicia / lądowania
            if (!isGrounded)
            {
                _peakFallSpeed = Mathf.Max(_peakFallSpeed, -vel.y);
            }

            if (_wasGrounded && !isGrounded && vel.y > 0.8f)
            {
                _takeoffTimer = 0.24f;
                _peakFallSpeed = 0f;
                _jumpLeadLeft = Mathf.Sin(_gaitPhase) >= 0f;
                _pelvisVerticalSpring.Impulse(0.95f);
                _torsoPitchSpring.Impulse(-42f);
            }
            else if (!_wasGrounded && isGrounded)
            {
                if (_peakFallSpeed > 0.55f)
                {
                    float impactScale = Mathf.Clamp(_peakFallSpeed / 7.5f, 0.45f, 1.5f);
                    _pelvisVerticalSpring.Impulse(-2.15f * impactScale);
                    _torsoPitchSpring.Impulse(165f * impactScale);
                    _landKneeSpring.Impulse(12.5f * impactScale);
                }
                _peakFallSpeed = 0f;
            }
            _wasGrounded = isGrounded;

            if (_takeoffTimer > 0f) _takeoffTimer = Mathf.Max(0f, _takeoffTimer - rawDt);
            if (_meleeSwingTimer > 0f) _meleeSwingTimer = Mathf.Max(0f, _meleeSwingTimer - rawDt);
            if (_combatAimOverrideTimer > 0f) _combatAimOverrideTimer = Mathf.Max(0f, _combatAimOverrideTimer - rawDt);
            if (_tppEquipTimer > 0f) _tppEquipTimer = Mathf.Max(0f, _tppEquipTimer - rawDt);

            // Aktualizacja 2nd-order sprężyn (bezpiecznie z dt <= 0.04f)
            float pelvisSpringY = Mathf.Clamp(_pelvisVerticalSpring.Step(0f, 185f, 17.5f, dt), -0.22f, 0.14f);
            float torsoSpringPitch = Mathf.Clamp(_torsoPitchSpring.Step(0f, 170f, 16.5f, dt), -18f, 26f);
            float landKneeVal = Mathf.Clamp(_landKneeSpring.Step(0f, 160f, 15.5f, dt), -0.25f, 1.8f);
            float recoilVal = Mathf.Clamp(_recoilSpring.Step(0f, 260f, 22f, dt), -0.25f, 1.6f);
            Vector3 reloadRightImpulse = _reloadRightImpulseSpring.Step(Vector3.zero, 220f, 19f, dt);

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, horizSpeed, ExpSmooth(blendSpeed, dt));
            _sprintBlend = Mathf.Lerp(_sprintBlend, isSprinting ? 1f : 0f, ExpSmooth(7.5f, dt));
            _airBlend = Mathf.Lerp(_airBlend, isGrounded ? 0f : 1f, ExpSmooth(11f, dt));

            float moveFactor = Mathf.Clamp01(_smoothedSpeed / 4.2f);
            float forwardRatio = Mathf.Clamp(_smoothedLocalVel.z / 4.2f, -1f, 1f);
            float strafeRatio = Mathf.Clamp(_smoothedLocalVel.x / 4.2f, -1f, 1f);
            float fwdAbs = Mathf.Abs(forwardRatio);
            float strAbs = Mathf.Abs(strafeRatio);
            float strafeDominance = (fwdAbs + strAbs) > 0.05f ? strAbs / (fwdAbs + strAbs) : 0f;

            // Synchronizacja fazy kroku z rzeczywistą prędkością poziomą (horizSpeed / strideLength), aby stopy się nie ślizgały
            float strideLength = Mathf.Lerp(1.32f, 1.82f, _sprintBlend);
            if (horizSpeed > 0.10f && isGrounded)
            {
                float phaseSign = (_smoothedLocalVel.z < -0.35f && fwdAbs >= strAbs * 0.65f) ? -1f : 1f;
                _gaitPhase += (horizSpeed / strideLength) * Mathf.PI * dt * phaseSign;
            }
            else if (isGrounded)
            {
                // Miękkie domknięcie kroku do pozycji spoczynkowej po zatrzymaniu
                float nearestRest = Mathf.Round(_gaitPhase / Mathf.PI) * Mathf.PI;
                _gaitPhase = Mathf.Lerp(_gaitPhase, nearestRest, ExpSmooth(8f, dt));
            }
            _idlePhase += rawDt * 2.0f;

            // 2. Animacja dolnej części ciała (Pelvis + LeftLeg + RightLeg)
            float stride = Mathf.Sin(_gaitPhase);
            float strideCos = Mathf.Cos(_gaitPhase);
            float groundWeight = 1f - _airBlend;

            // Praca bioder: opadanie w rozkroku, unoszenie przy przejściu przez pion, kołysanie boczne i skręt
            float stepBounceY = (Mathf.Abs(strideCos) * Mathf.Lerp(0.022f, 0.048f, _sprintBlend)
                               - Mathf.Abs(stride) * Mathf.Lerp(0.014f, 0.032f, _sprintBlend)) * moveFactor * groundWeight;
            float pelvisSideSway = stride * Mathf.Lerp(0.018f, 0.032f, _sprintBlend) * moveFactor * groundWeight;
            float idleBreath = Mathf.Sin(_idlePhase) * 0.011f * (1f - moveFactor) * groundWeight;

            // Dynamiczne cofnięcie miednicy oraz płynne ukrycie samego tułowia (ShadowsOnly) przy ostrym patrzeniu w dół w FPP,
            // aby gracz zawsze miał 100% czysty widok na podłogę, pickupy, pułapki i swoje nogi bez wpływu na TPS/cień
            float downLookPitch = 0f;
            if (isLocalFirstPersonShadowOnly)
            {
                if (_mainCam == null) _mainCam = Camera.main;
                if (_mainCam != null)
                {
                    float rawX = _mainCam.transform.eulerAngles.x;
                    downLookPitch = rawX > 180f ? rawX - 360f : rawX;
                }
                bool shouldHideTorso = downLookPitch > 22f;
                if (shouldHideTorso != _fppTorsoHiddenByDownLook)
                {
                    _fppTorsoHiddenByDownLook = shouldHideTorso;
                    ApplyShadowMode(gameObject);
                }
            }
            else if (_fppTorsoHiddenByDownLook)
            {
                _fppTorsoHiddenByDownLook = false;
                ApplyShadowMode(gameObject);
            }

            float downFactor = isLocalFirstPersonShadowOnly ? Mathf.Clamp01((downLookPitch - 10f) / 40f) : 0f;
            float fppBackOffset = isLocalFirstPersonShadowOnly ? Mathf.Lerp(-0.20f, -0.38f, downFactor) : 0f;
            Vector3 targetPelvisPos = _pelvisBasePos + new Vector3(
                pelvisSideSway,
                stepBounceY + idleBreath + pelvisSpringY,
                fppBackOffset
            );

            // Animacja uniku z trzeciej osoby (Forward Roll / Side Dash / Backstep Evade) — nie rusza kamery FPP!
            float dodgeEnv = 0f;
            float dodgeRollAngleX = 0f;
            float dodgePelvisYaw = 0f;
            float dodgePelvisRoll = 0f;
            float dodgeTorsoPitch = 0f;
            float dodgeTorsoRoll = 0f;
            bool isForwardRoll = false;

            if (_tppDodgeTimer > 0f)
            {
                _tppDodgeTimer = Mathf.Max(0f, _tppDodgeTimer - dt);
                float u = 1f - (_tppDodgeTimer / Mathf.Max(0.05f, _tppDodgeDuration));
                dodgeEnv = Mathf.Sin(u * Mathf.PI);
                float smoothU = u * u * (3f - 2f * u);

                if (_tppDodgeLocalDir.y > 0.35f && Mathf.Abs(_tppDodgeLocalDir.x) < 0.65f)
                {
                    // Przewrót taktyczny w przód (360° wokół osi X z obniżeniem środka ciężkości)
                    isForwardRoll = true;
                    targetPelvisPos.y -= 0.42f * dodgeEnv;
                    targetPelvisPos.z += 0.14f * dodgeEnv;
                    dodgeRollAngleX = 360f * smoothU;
                    dodgeTorsoPitch = 28f * dodgeEnv;
                }
                else if (Mathf.Abs(_tppDodgeLocalDir.x) >= Mathf.Abs(_tppDodgeLocalDir.y))
                {
                    // Boczny zryw / ślizg (Side Dash) w lewo lub w prawo
                    float dirX = Mathf.Sign(_tppDodgeLocalDir.x);
                    targetPelvisPos.y -= 0.28f * dodgeEnv;
                    targetPelvisPos.x += dirX * 0.16f * dodgeEnv;
                    dodgePelvisRoll = -dirX * 32f * dodgeEnv;
                    dodgePelvisYaw = dirX * 22f * dodgeEnv;
                    dodgeTorsoRoll = -dirX * 16f * dodgeEnv;
                    dodgeTorsoPitch = 18f * dodgeEnv;
                }
                else
                {
                    // Szybki odskok wstecz (Backstep Evade)
                    targetPelvisPos.y -= 0.24f * dodgeEnv;
                    targetPelvisPos.z -= 0.14f * dodgeEnv;
                    dodgeRollAngleX = -18f * dodgeEnv;
                    dodgeTorsoPitch = -14f * dodgeEnv;
                }
            }

            _pelvis.localPosition = Vector3.Lerp(_pelvis.localPosition, targetPelvisPos, ExpSmooth(22f, dt));

            // Skręt i kołysanie bioder (subtelny, naturalny balans bez przesadnego wyginania przy strafe A/D)
            float diagHipTurn = forwardRatio * strafeRatio * 5.5f;
            float pelvisYaw = (-stride * Mathf.Lerp(4.2f, 7.8f, _sprintBlend) + diagHipTurn) * moveFactor * groundWeight + dodgePelvisYaw;
            float pelvisRoll = Mathf.Clamp(
                (strideCos * Mathf.Lerp(0.8f, 1.5f, _sprintBlend) * moveFactor - strafeRatio * 1.35f) * groundWeight,
                -2.2f, 2.2f) + dodgePelvisRoll;
            float pelvisPitch = Mathf.Max(0f, landKneeVal) * 9.5f + dodgeRollAngleX;
            if (isForwardRoll)
            {
                _pelvis.localRotation = _pelvisBaseRot * Quaternion.Euler(pelvisPitch, pelvisYaw, pelvisRoll);
            }
            else
            {
                _pelvis.localRotation = Quaternion.Slerp(
                    _pelvis.localRotation,
                    _pelvisBaseRot * Quaternion.Euler(pelvisPitch, pelvisYaw, pelvisRoll),
                    ExpSmooth(18f, dt)
                );
            }

            // 8-kierunkowa praca nóg (przy czystym strafe'ie mniejszy wymach przód/tył, większy krok boczny)
            float legPitchAmp = Mathf.Lerp(26f, 48f, _sprintBlend) * Mathf.Lerp(1f, 0.45f, strafeDominance) * moveFactor * groundWeight;
            float legStrafeStep = stride * 13.5f * strafeDominance * moveFactor * groundWeight;
            float landFlex = Mathf.Max(0f, landKneeVal);

            float leftLegX = stride * legPitchAmp - landFlex * 13f;
            float rightLegX = -stride * legPitchAmp + landFlex * 7f;
            float leftLegZ = (-strafeRatio * 2.8f + legStrafeStep) * groundWeight - landFlex * 7.5f;
            float rightLegZ = (-strafeRatio * 2.8f - legStrafeStep) * groundWeight + landFlex * 7.5f;

            // Wielofazowy skok w locie:
            // - Wybicie (takeoff): dynamiczne odepchnięcie zakrocznej w tył i uniesienie wykrocznej w przód
            // - Wznoszenie i szczyt: naturalne ułożenie nóg (jedna ugięta z przodu, druga z tyłu)
            // - Opadanie: przygotowanie obu nóg do miękkiej amortyzacji lądowania
            if (_airBlend > 0.01f)
            {
                float takeoffPulse = _takeoffTimer > 0f ? Mathf.Sin((_takeoffTimer / 0.24f) * Mathf.PI) : 0f;
                float riseFactor = Mathf.Clamp01((_smoothedVerticalVel + 1.8f) / 6.8f);
                float leadAirX = Mathf.Lerp(-16f, -38f, riseFactor) - takeoffPulse * 10f;
                float trailAirX = Mathf.Lerp(10f, 26f, riseFactor) + takeoffPulse * 12f;

                float airLeftX = _jumpLeadLeft ? leadAirX : trailAirX;
                float airRightX = _jumpLeadLeft ? trailAirX : leadAirX;

                leftLegX = Mathf.Lerp(leftLegX, airLeftX, _airBlend);
                rightLegX = Mathf.Lerp(rightLegX, airRightX, _airBlend);
                leftLegZ = Mathf.Lerp(leftLegZ, -7f - takeoffPulse * 3f, _airBlend);
                rightLegZ = Mathf.Lerp(rightLegZ, 7f + takeoffPulse * 3f, _airBlend);
            }

            if (dodgeEnv > 0.01f)
            {
                if (isForwardRoll)
                {
                    leftLegX = Mathf.Lerp(leftLegX, -62f, dodgeEnv);
                    rightLegX = Mathf.Lerp(rightLegX, -58f, dodgeEnv);
                    leftLegZ = Mathf.Lerp(leftLegZ, -6f, dodgeEnv);
                    rightLegZ = Mathf.Lerp(rightLegZ, 6f, dodgeEnv);
                }
                else
                {
                    float dirX = Mathf.Sign(_tppDodgeLocalDir.x);
                    leftLegX = Mathf.Lerp(leftLegX, -34f, dodgeEnv);
                    rightLegX = Mathf.Lerp(rightLegX, 26f, dodgeEnv);
                    leftLegZ = Mathf.Lerp(leftLegZ, -14f * dirX, dodgeEnv);
                    rightLegZ = Mathf.Lerp(rightLegZ, 14f * dirX, dodgeEnv);
                }
            }

            if (_leftLeg != null)
                _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, _leftLegBaseRot * Quaternion.Euler(leftLegX, 0f, leftLegZ), ExpSmooth(16f, dt));
            if (_rightLeg != null)
                _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, _rightLegBaseRot * Quaternion.Euler(rightLegX, 0f, rightLegZ), ExpSmooth(16f, dt));

            // 3. Animacja górnej części ciała (Torso, Head, LeftArm, RightArm)
            ComputeCrosshairAimAngles(dt);

            bool isReloading = weaponController != null && weaponController.IsReloading;
            if (medkitController == null) medkitController = FindAnyObjectByType<PlayerMedkitController>();
            bool isUsingMedkit = medkitController != null && medkitController.IsUsingMedkit;
            UpdateTppMedkitVisual(isUsingMedkit);
            bool isFirearm = _currentSlotType == HotbarSlotType.PrimaryWeapon || _currentSlotType == HotbarSlotType.SecondaryWeapon;
            bool isAimingFocus = weaponController != null && weaponController.IsAimingFocus;

            // Płynne przejście broni do pozycji biegowej (low-ready) przy sprincie i powrót przy strzale/celowaniu/zatrzymaniu
            float targetSprintWeapon = (isFirearm && !isReloading && !isAimingFocus && _combatAimOverrideTimer <= 0f) ? _sprintBlend : 0f;
            _sprintWeaponBlend = Mathf.Lerp(_sprintWeaponBlend, targetSprintWeapon, ExpSmooth(10.5f, dt));
            float sprintPoseT = EaseInOutCubic(_sprintWeaponBlend);

            // Pochylenie tułowia zależne od kierunku ruchu (przód/tył/strafe) oraz wyraźna sylwetka sprintu (~17°)
            float dirForwardLean = forwardRatio >= 0f
                ? Mathf.Lerp(3.2f, 17.2f, _sprintBlend) * Mathf.Clamp01(forwardRatio + strafeDominance * 0.35f)
                : forwardRatio * 6.5f;
            float moveLean = dirForwardLean * moveFactor * groundWeight;
            float airLean = Mathf.Lerp(11f, -5.5f, Mathf.Clamp01((_smoothedVerticalVel + 2f) / 7.2f)) * _airBlend;

            float aimYawWeight = Mathf.Lerp(1f, 0.35f, sprintPoseT);
            float torsoPitch = moveLean + airLean + torsoSpringPitch + (_smoothedAimPitch * 0.45f * aimYawWeight);
            float torsoYaw = stride * Mathf.Lerp(5.0f, 11.2f, _sprintBlend) * moveFactor * groundWeight + (_smoothedAimYaw * aimYawWeight);
            float torsoRoll = Mathf.Clamp(
                (-strafeRatio * Mathf.Lerp(1.2f, 2.1f, _sprintBlend)
                 - strideCos * Mathf.Lerp(0.5f, 1.1f, _sprintBlend) * moveFactor) * groundWeight,
                -2.5f, 2.5f);

            // Przeciwbieżny balans ramion w chodzie i sprincie
            float armSwingAmp = Mathf.Lerp(22f, 46f, _sprintBlend) * moveFactor * groundWeight;
            Vector3 leftArmEuler = new Vector3(-stride * armSwingAmp, 0f, 5f);
            Vector3 rightArmEuler = new Vector3(stride * armSwingAmp, 0f, -5f);

            if (!isReloading)
            {
                _reloadPhaseStage = 0;
            }

            if (isUsingMedkit)
            {
                float medProg = medkitController.UseProgress;
                UpdateTppMedkitParts(medProg);
                EvaluateTppMedkitPose(
                    medProg,
                    ref torsoPitch,
                    ref torsoYaw,
                    ref torsoRoll,
                    out leftArmEuler,
                    out rightArmEuler
                );
            }
            else if (isReloading)
            {
                bool isRifle = _currentSlotType == HotbarSlotType.PrimaryWeapon;
                float rProg = weaponController.ReloadProgress;
                EvaluateTppReloadPose(
                    rProg,
                    isRifle,
                    _smoothedAimPitch * 0.55f,
                    reloadRightImpulse,
                    ref torsoPitch,
                    ref torsoYaw,
                    ref torsoRoll,
                    out leftArmEuler,
                    out rightArmEuler
                );
            }
            else if (_meleeSwingTimer > 0f)
            {
                float p = 1f - (_meleeSwingTimer / MeleeSwingDuration);
                float swingCurve = Mathf.Sin(p * Mathf.PI);
                float side = _meleeSwingFromLeft ? -1f : 1f;

                if (p < 0.28f)
                {
                    float k = EaseInOutCubic(p / 0.28f);
                    torsoYaw += side * 22f * k;
                    torsoPitch -= 6f * k;
                    rightArmEuler = new Vector3(-115f * k, side * 28f * k, -16f * side * k);
                }
                else
                {
                    float k = EaseInOutCubic((p - 0.28f) / 0.72f);
                    torsoYaw += Mathf.Lerp(side * 22f, -side * 28f, k);
                    torsoPitch += 14f * swingCurve;
                    rightArmEuler = new Vector3(Mathf.Lerp(-115f, -18f, k), Mathf.Lerp(side * 28f, -side * 42f, k), -10f * side);
                }
                leftArmEuler = new Vector3(-24f * swingCurve, 14f, 10f);
            }
            else if (isFirearm)
            {
                // Postawa celowania bronią palną + płynny crossfade do pozycji biegowej (low-ready) podczas sprintu
                float armAimPitch = _smoothedAimPitch * 0.55f;
                Vector3 aimRight;
                Vector3 aimLeft;
                Vector3 runRight;
                Vector3 runLeft;

                if (_currentSlotType == HotbarSlotType.PrimaryWeapon)
                {
                    // Chwyt dwuręczny karabinu w TPS (prawa ręka na chwycie, lewa pewnie podpiera łoże przednie + zsynchronizowany odrzut obu rąk)
                    torsoYaw += Mathf.Lerp(5f, 9f, sprintPoseT);
                    aimRight = new Vector3(-78f + armAimPitch - 10.5f * recoilVal, -8f, -4f);
                    aimLeft = new Vector3(-80f + armAimPitch - 10.5f * recoilVal, 32f, 12f);

                    // Low-ready dwuręczne w poprzek klatki podczas pełnego sprintu z rytmem biegu
                    runRight = new Vector3(-42f + stride * 10f, -30f + strideCos * 4f, -14f);
                    runLeft = new Vector3(-52f - stride * 9f, 40f - strideCos * 4f, 16f);
                }
                else
                {
                    aimRight = new Vector3(-82f + armAimPitch - 12.5f * recoilVal, -2f, -2f);
                    aimLeft = new Vector3(-68f + armAimPitch - 8.5f * recoilVal, 18f, 6f);

                    // Pozycja biegowa pistoletu (obniżony z dynamicznym balansem lewej ręki)
                    runRight = new Vector3(-42f + stride * 15f, -18f + strideCos * 4f, -10f);
                    runLeft = new Vector3(-28f - stride * 24f, 14f, 10f);
                }

                rightArmEuler = Vector3.Lerp(aimRight, runRight, sprintPoseT);
                leftArmEuler = Vector3.Lerp(aimLeft, runLeft, sprintPoseT);
            }
            else if (_currentSlotType == HotbarSlotType.MeleeWeapon)
            {
                // Postawa gotowości z pałką z mocniejszym rytmem rąk przy sprincie
                float meleeRightSwing = stride * Mathf.Lerp(15f, 30f, _sprintBlend) * moveFactor * groundWeight;
                float meleeLeftSwing = -stride * Mathf.Lerp(20f, 40f, _sprintBlend) * moveFactor * groundWeight;
                rightArmEuler = new Vector3(Mathf.Lerp(-28f, -38f, _sprintBlend) + meleeRightSwing, -6f - 6f * _sprintBlend, -10f);
                leftArmEuler = new Vector3(Mathf.Lerp(-12f, -20f, _sprintBlend) + meleeLeftSwing, 6f + 6f * _sprintBlend, 8f);
            }

            // Stabilizacja rąk w locie oraz amortyzacja lądowania (gdy nie celujemy bronią palną, nie przeładowujemy i nie używamy apteczki)
            if (_airBlend > 0.04f && !isReloading && !isUsingMedkit && !isFirearm && _meleeSwingTimer <= 0f)
            {
                float fallOpen = Mathf.Clamp01((-vel.y + 1f) / 6f);
                leftArmEuler.x = Mathf.Lerp(leftArmEuler.x, -34f - 18f * fallOpen, _airBlend);
                leftArmEuler.z = Mathf.Lerp(leftArmEuler.z, 18f + 12f * fallOpen, _airBlend);
                rightArmEuler.x = Mathf.Lerp(rightArmEuler.x, -30f - 14f * fallOpen, _airBlend);
                rightArmEuler.z = Mathf.Lerp(rightArmEuler.z, -16f - 10f * fallOpen, _airBlend);
            }
            else if (landFlex > 0.04f && !isReloading && !isUsingMedkit && !isFirearm && _meleeSwingTimer <= 0f)
            {
                float landArmSpread = Mathf.Min(1.2f, landFlex) * 14f;
                leftArmEuler.z += landArmSpread;
                rightArmEuler.z -= landArmSpread;
            }

            if (_tppEquipTimer > 0f && !isUsingMedkit && !isReloading && _meleeSwingTimer <= 0f)
            {
                float eqU = 1f - (_tppEquipTimer / Mathf.Max(0.05f, _tppEquipDuration));
                float eqWeight = 1f - EaseInOutCubic(eqU);
                ApplyTppEquipPose(eqWeight, _tppEquipWeaponId, ref torsoPitch, ref torsoYaw, ref leftArmEuler, ref rightArmEuler);
            }

            if (dodgeEnv > 0.01f)
            {
                torsoPitch += dodgeTorsoPitch;
                torsoRoll += dodgeTorsoRoll;
                if (isForwardRoll)
                {
                    leftArmEuler = Vector3.Lerp(leftArmEuler, new Vector3(-55f, 18f, 22f), dodgeEnv);
                    rightArmEuler = Vector3.Lerp(rightArmEuler, new Vector3(-55f, -18f, -22f), dodgeEnv);
                }
                else
                {
                    leftArmEuler.z += 20f * dodgeEnv;
                    rightArmEuler.z -= 20f * dodgeEnv;
                }
            }

            if (_torso != null)
                _torso.localRotation = Quaternion.Slerp(_torso.localRotation, _torsoBaseRot * Quaternion.Euler(torsoPitch, torsoYaw, torsoRoll), ExpSmooth(16f, dt));

            if (_head != null)
            {
                float headPitch = (_smoothedAimPitch * 0.50f)
                    - (Mathf.Lerp(2f, 14f, _sprintBlend) * moveFactor * 0.42f)
                    - (torsoSpringPitch * 0.35f)
                    + Mathf.Sin(_idlePhase * 0.8f) * 1.2f;
                _head.localRotation = Quaternion.Slerp(_head.localRotation, _headBaseRot * Quaternion.Euler(headPitch, 0f, 0f), ExpSmooth(17f, dt));
            }

            if (_leftArm != null)
                _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, _leftArmBaseRot * Quaternion.Euler(leftArmEuler), ExpSmooth(19f, dt));

            if (_rightArm != null)
                _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, _rightArmBaseRot * Quaternion.Euler(rightArmEuler), ExpSmooth(19f, dt));
        }

        private void HandleDodgeStarted(Vector2 localDir, float duration)
        {
            _tppDodgeLocalDir = localDir.sqrMagnitude > 0.01f ? localDir.normalized : Vector2.up;
            _tppDodgeDuration = Mathf.Max(0.20f, duration);
            _tppDodgeTimer = _tppDodgeDuration;
        }

        private void UpdateTppMedkitVisual(bool isUsingMedkit)
        {
            if (isUsingMedkit == _wasTppUsingMedkit)
                return;

            _wasTppUsingMedkit = isUsingMedkit;
            _wasTppMedkitTossed = false;

            if (_currentTppWeaponObj != null)
                _currentTppWeaponObj.SetActive(!isUsingMedkit);

            if (_tppMedkitObj != null)
            {
                Destroy(_tppMedkitObj);
                _tppMedkitObj = null;
            }
            if (_tppBandageRoll != null)
            {
                Destroy(_tppBandageRoll.gameObject);
                _tppBandageRoll = null;
            }
            _tppMedkitLidPivot = null;

            if (isUsingMedkit && _rightHandSocket != null)
            {
                Transform medkitParent = _leftArm != null ? _leftArm : _rightHandSocket;
                GameObject prefab = medkitController != null ? medkitController.MedkitModelPrefab : null;
                _tppMedkitObj = PlayerMedkitController.CreateMedkitVisual(prefab, medkitParent, castShadows: true);
                _tppMedkitObj.name = "TPP_Medkit_Visual";
                _tppMedkitObj.transform.localPosition = medkitParent == _leftArm
                    ? new Vector3(0.02f, -0.34f, 0.12f)
                    : new Vector3(0.0f, -0.02f, 0.09f);
                _tppMedkitObj.transform.localRotation = Quaternion.Euler(0f, 90f, 12f);
                _tppMedkitObj.transform.localScale = Vector3.one * 0.95f;
                ApplyShadowMode(_tppMedkitObj);

                _tppMedkitLidPivot = PlayerMedkitController.FindChildByName(_tppMedkitObj.transform, "Medkit_Lid")
                    ?? PlayerMedkitController.FindChildByName(_tppMedkitObj.transform, "Medkit_LidPivot");
                if (_tppMedkitLidPivot != null)
                {
                    _tppMedkitLidBaseRot = _tppMedkitLidPivot.localRotation;
                    _tppMedkitLidPivot.localRotation = _tppMedkitLidBaseRot;
                }

                _tppBandageRoll = PlayerMedkitController.FindChildByName(_tppMedkitObj.transform, "Medkit_BandageRoll");
            }
        }

        private void UpdateTppMedkitParts(float t)
        {
            // Faza 2 (0.17 - 0.30): Otwarcie wieka apteczki w dłoni TPP
            if (_tppMedkitLidPivot != null)
            {
                float openK = EaseInOutCubic(Mathf.Clamp01((t - 0.17f) / 0.13f));
                _tppMedkitLidPivot.localRotation = _tppMedkitLidBaseRot * Quaternion.Euler(-118f * openK, 0f, 0f);
            }

            // Faza 3 (0.30+): Przeniesienie rolki bandaża do prawej dłoni
            if (t >= 0.30f && _tppBandageRoll != null && _rightHandSocket != null && _tppBandageRoll.parent != _rightHandSocket)
            {
                _tppBandageRoll.SetParent(_rightHandSocket, false);
                _tppBandageRoll.localPosition = new Vector3(0f, -0.02f, 0.05f);
                _tppBandageRoll.localRotation = Quaternion.identity;
                ApplyShadowMode(_tppBandageRoll.gameObject);
            }

            // Faza 4 (0.44+): Wyrzucenie pustej apteczki na bok w TPS/cieniu
            if (t >= 0.44f && !_wasTppMedkitTossed && _tppMedkitObj != null)
            {
                _wasTppMedkitTossed = true;
                _tppMedkitObj.transform.SetParent(null, true);
                TossedMedkitProp prop = _tppMedkitObj.AddComponent<TossedMedkitProp>();
                Vector3 vel = (-transform.right * 1.4f) + (transform.forward * 0.55f) + (Vector3.up * 0.5f);
                prop.Launch(vel, new Vector3(190f, -150f, 240f), 1.4f);
                _tppMedkitObj = null;
                _tppMedkitLidPivot = null;
            }
        }

        private static void EvaluateTppMedkitPose(
            float t,
            ref float torsoPitch,
            ref float torsoYaw,
            ref float torsoRoll,
            out Vector3 leftArmEuler,
            out Vector3 rightArmEuler)
        {
            Vector3 restRight = new Vector3(-26f, -6f, -8f);
            Vector3 restLeft = new Vector3(-14f, 6f, 8f);
            Vector3 openLeft = new Vector3(-76f, 34f, 14f);
            Vector3 openRight = new Vector3(-82f, -26f, -12f);
            Vector3 tossLeft = new Vector3(-26f, -16f, 44f);
            Vector3 wrapLeft = new Vector3(-80f, 44f, 18f);

            // Faza 1-2 (0.00 - 0.30): Wyjęcie i otwarcie apteczki przed klatką
            if (t < 0.30f)
            {
                float k = EaseInOutCubic(t / 0.30f);
                leftArmEuler = Vector3.Lerp(restLeft, openLeft, k);
                rightArmEuler = Vector3.Lerp(restRight, openRight, k);
                torsoPitch += 6.5f * k;
            }
            // Faza 3 (0.30 - 0.44): Wyjęcie rolki bandaża prawą ręką w górę
            else if (t < 0.44f)
            {
                float k = EaseInOutCubic((t - 0.30f) / 0.14f);
                leftArmEuler = openLeft;
                rightArmEuler = Vector3.Lerp(openRight, new Vector3(-104f, -14f, -18f), k);
                torsoPitch += 7.5f;
                torsoYaw -= 4f * k;
            }
            // Faza 4 (0.44 - 0.56): Odrzucenie pustej apteczki lewą ręką i ustawienie przedramienia
            else if (t < 0.56f)
            {
                float k = EaseInOutCubic((t - 0.44f) / 0.12f);
                leftArmEuler = k < 0.5f
                    ? Vector3.Lerp(openLeft, tossLeft, k * 2f)
                    : Vector3.Lerp(tossLeft, wrapLeft, (k - 0.5f) * 2f);
                rightArmEuler = Vector3.Lerp(new Vector3(-104f, -14f, -18f), new Vector3(-86f, -34f, -14f), k);
                torsoPitch += 8f;
                torsoRoll -= 3.5f * Mathf.Sin(k * Mathf.PI);
            }
            // Faza 5 (0.56 - 0.86): Owijanie bandażem wokół lewego przedramienia (2 koliste pętle prawej ręki)
            else if (t < 0.86f)
            {
                float wrapT = (t - 0.56f) / 0.30f;
                float angle = wrapT * Mathf.PI * 4f;
                leftArmEuler = wrapLeft + new Vector3(Mathf.Sin(angle) * 3f, 0f, 0f);
                rightArmEuler = new Vector3(
                    -84f + Mathf.Cos(angle) * 14f,
                    -36f + Mathf.Sin(angle) * 16f,
                    -14f + Mathf.Cos(angle) * 10f
                );
                torsoPitch += 9.5f + Mathf.Sin(angle) * 1.5f;
                torsoYaw += Mathf.Sin(angle) * 3.5f;
            }
            // Faza 6 (0.86 - 1.00): Płynny powrót do postawy gotowości
            else
            {
                float k = EaseInOutCubic((t - 0.86f) / 0.14f);
                leftArmEuler = Vector3.Lerp(wrapLeft, restLeft, k);
                rightArmEuler = Vector3.Lerp(new Vector3(-84f, -36f, -14f), restRight, k);
                torsoPitch += 9.5f * (1f - k);
            }
        }

        private void EvaluateTppReloadPose(
            float rProg,
            bool isRifle,
            float armAimPitch,
            Vector3 rightImpulse,
            ref float torsoPitch,
            ref float torsoYaw,
            ref float torsoRoll,
            out Vector3 leftArmEuler,
            out Vector3 rightArmEuler)
        {
            // Impulsy sprężynowe zsynchronizowane dokładnie z kluczowymi fazami przeładowania
            if (_reloadPhaseStage < 1 && rProg >= 0.20f)
            {
                _reloadPhaseStage = 1;
                // Krótkie szarpnięcie prawej ręki przy wypięciu magazynka
                _reloadRightImpulseSpring.Impulse(isRifle ? new Vector3(48f, -14f, -22f) : new Vector3(42f, -10f, -18f));
            }
            else if (_reloadPhaseStage < 2 && rProg >= 0.56f)
            {
                _reloadPhaseStage = 2;
                // Wyraźne dobicie nowego magazynka w górę (impuls na prawej ręce i tułowiu)
                _reloadRightImpulseSpring.Impulse(isRifle ? new Vector3(-86f, 20f, 34f) : new Vector3(-78f, 16f, 28f));
                _torsoPitchSpring.Impulse(isRifle ? -52f : -42f);
            }
            else if (_reloadPhaseStage < 3 && rProg >= 0.74f)
            {
                _reloadPhaseStage = 3;
                // Wyraźny impuls do tyłu przy odciągnięciu zamka (Pistolet) lub suwadła (Karabin)
                _reloadRightImpulseSpring.Impulse(isRifle ? new Vector3(-76f, -34f, -26f) : new Vector3(-68f, -24f, -18f));
                _torsoPitchSpring.Impulse(isRifle ? -44f : -34f);
            }

            // Pozy bazowe (początkowa i końcowa = aktualna pozycja celowania dla 100% bezszwowego crossfade'u)
            Vector3 aimRight = isRifle
                ? new Vector3(-78f + armAimPitch, -6f, -4f)
                : new Vector3(-82f + armAimPitch, -2f, -2f);
            Vector3 aimLeft = isRifle
                ? new Vector3(-74f + armAimPitch, 22f, 8f)
                : new Vector3(-68f + armAimPitch, 18f, 6f);

            // Kluczowe węzły 5-fazowej sekwencji dla Karabinu i Pistoletu
            Vector3 tiltRight = isRifle
                ? new Vector3(-58f + armAimPitch * 0.4f, -22f, -18f)
                : new Vector3(-68f + armAimPitch * 0.4f, -18f, -16f);
            Vector3 magGrabLeft = isRifle
                ? new Vector3(-60f, 32f, 16f)
                : new Vector3(-62f, 28f, 14f);
            Vector3 magBeltLeft = isRifle
                ? new Vector3(-12f, 8f, 24f)
                : new Vector3(-16f, 10f, 22f);
            Vector3 magInsertLeft = isRifle
                ? new Vector3(-64f, 34f, 18f)
                : new Vector3(-66f, 30f, 16f);
            Vector3 rackReachLeft = isRifle
                ? new Vector3(-80f, 28f, 12f)
                : new Vector3(-84f, 26f, 10f);
            Vector3 rackPullLeft = isRifle
                ? new Vector3(-56f, 44f, 22f)
                : new Vector3(-64f, 38f, 18f);
            Vector3 rackRight = isRifle
                ? new Vector3(-70f + armAimPitch * 0.6f, -14f, -10f)
                : new Vector3(-76f + armAimPitch * 0.6f, -10f, -8f);

            float tiltTorsoPitch = isRifle ? 9.5f : 7.0f;
            float tiltTorsoYaw = isRifle ? -14f : -10f;
            float tiltTorsoRoll = isRifle ? 6.5f : 4.5f;

            float addPitch;
            float addYaw;
            float addRoll;

            if (rProg < 0.18f)
            {
                // Faza 1 (0.00–0.18): przechylenie broni w prawej ręce w wygodny kąt, skręt tułowia
                float u = EaseInOutCubic(rProg / 0.18f);
                rightArmEuler = EvalCubicBezier(aimRight, aimRight + new Vector3(8f, -10f, -8f), tiltRight + new Vector3(4f, -2f, -4f), tiltRight, u);
                leftArmEuler = EvalCubicBezier(aimLeft, aimLeft + new Vector3(6f, 6f, 4f), magGrabLeft + new Vector3(-4f, 4f, 4f), magGrabLeft, u);
                addPitch = Mathf.Lerp(0f, tiltTorsoPitch, u);
                addYaw = Mathf.Lerp(0f, tiltTorsoYaw, u);
                addRoll = Mathf.Lerp(0f, tiltTorsoRoll, u);
            }
            else if (rProg < 0.44f)
            {
                // Faza 2 (0.18–0.44): lewa ręka wyraźnie odpina i ściąga stary magazynek w dół/ku pasowi
                float u = (rProg - 0.18f) / 0.26f;
                float uSmooth = EaseInOutCubic(u);
                rightArmEuler = tiltRight + new Vector3(5f * Mathf.Sin(u * Mathf.PI), -2f * Mathf.Sin(u * Mathf.PI), -3f * Mathf.Sin(u * Mathf.PI));
                leftArmEuler = EvalCubicBezier(
                    magGrabLeft,
                    magGrabLeft + new Vector3(18f, -6f, 8f),
                    magBeltLeft + new Vector3(-8f, -6f, 6f),
                    magBeltLeft,
                    uSmooth
                );
                addPitch = tiltTorsoPitch + 3.5f * uSmooth;
                addYaw = tiltTorsoYaw - 5.0f * uSmooth;
                addRoll = tiltTorsoRoll + 2.5f * uSmooth;
            }
            else if (rProg < 0.68f)
            {
                // Faza 3 (0.44–0.68): lewa ręka unosi nowy magazynek z pasa i dobija go od dołu
                float u = (rProg - 0.44f) / 0.24f;
                float uLift = EaseOutCubic(Mathf.Clamp01(u / 0.62f));
                float slapPulse = u > 0.46f ? Mathf.Sin(((u - 0.46f) / 0.54f) * Mathf.PI) : 0f;

                rightArmEuler = tiltRight + new Vector3(-9f * slapPulse, 3f * slapPulse, 5f * slapPulse);
                leftArmEuler = EvalCubicBezier(
                    magBeltLeft,
                    magBeltLeft + new Vector3(-24f, 18f, 4f),
                    magInsertLeft + new Vector3(12f, 4f, 4f),
                    magInsertLeft,
                    uLift
                ) + new Vector3(-11f * slapPulse, 4f * slapPulse, 4f * slapPulse);

                addPitch = Mathf.Lerp(tiltTorsoPitch + 3.5f, tiltTorsoPitch - 2.0f, u) - 3.5f * slapPulse;
                addYaw = Mathf.Lerp(tiltTorsoYaw - 5.0f, tiltTorsoYaw * 0.75f, u);
                addRoll = Mathf.Lerp(tiltTorsoRoll + 2.5f, tiltTorsoRoll * 0.7f, u);
            }
            else if (rProg < 0.86f)
            {
                // Faza 4 (0.68–0.86): lewa ręka odciąga/zrzuca zamek (Pistolet) lub suwadło (Karabin)
                float u = (rProg - 0.68f) / 0.18f;
                float uSmooth = EaseInOutCubic(u);
                rightArmEuler = Vector3.Lerp(tiltRight, rackRight, uSmooth);

                if (u < 0.38f)
                {
                    float k = EaseInOutCubic(u / 0.38f);
                    leftArmEuler = Vector3.Lerp(magInsertLeft, rackReachLeft, k);
                }
                else
                {
                    float k = (u - 0.38f) / 0.62f;
                    float pullWave = Mathf.Sin(Mathf.SmoothStep(0f, 1f, k) * Mathf.PI);
                    leftArmEuler = Vector3.Lerp(rackReachLeft, rackPullLeft, pullWave);
                }

                float rackRecoil = Mathf.Sin(u * Mathf.PI);
                addPitch = Mathf.Lerp(tiltTorsoPitch - 2.0f, 3.0f, uSmooth) - 4.5f * rackRecoil;
                addYaw = Mathf.Lerp(tiltTorsoYaw * 0.75f, -3.5f, uSmooth) - 4.0f * rackRecoil;
                addRoll = Mathf.Lerp(tiltTorsoRoll * 0.7f, 1.5f, uSmooth);
            }
            else
            {
                // Faza 5 (0.86–1.00): płynny powrót obu rąk i tułowia dokładnie na celownik
                float u = EaseInOutCubic((rProg - 0.86f) / 0.14f);
                rightArmEuler = EvalCubicBezier(rackRight, rackRight + new Vector3(-4f, 3f, 2f), aimRight + new Vector3(-2f, 1f, 0f), aimRight, u);
                leftArmEuler = EvalCubicBezier(rackReachLeft, rackReachLeft + new Vector3(4f, -4f, -2f), aimLeft + new Vector3(-2f, 2f, 0f), aimLeft, u);
                addPitch = Mathf.Lerp(3.0f, 0f, u);
                addYaw = Mathf.Lerp(-3.5f, 0f, u);
                addRoll = Mathf.Lerp(1.5f, 0f, u);
            }

            rightArmEuler += rightImpulse * 0.16f;
            torsoPitch += addPitch;
            torsoYaw += addYaw;
            torsoRoll += addRoll;
        }

        private static float ExpSmooth(float speed, float dt)
        {
            return 1f - Mathf.Exp(-speed * dt);
        }

        private static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static Vector3 EvalCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * p0 + (3f * uu * t) * p1 + (3f * u * tt) * p2 + (tt * t) * p3;
        }

        private void ComputeCrosshairAimAngles(float dt)
        {
            if (_mainCam == null)
                _mainCam = Camera.main;

            if (_mainCam == null || _torso == null)
            {
                _smoothedAimPitch = Mathf.Lerp(_smoothedAimPitch, 0f, dt * 10f);
                _smoothedAimYaw = Mathf.Lerp(_smoothedAimYaw, 0f, dt * 10f);
                return;
            }

            Vector3 camPos = _mainCam.transform.position;
            Vector3 camFwd = _mainCam.transform.forward;
            Vector3 aimWorldPoint = camPos + camFwd * 35f;

            RaycastHit[] hits = Physics.RaycastAll(camPos, camFwd, 55f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = 55f;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null) continue;
                if (hits[i].distance < 1.5f) continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    aimWorldPoint = hits[i].point;
                }
            }

            Vector3 chestWorld = _torso.position + Vector3.up * 0.28f;
            Vector3 dirWorld = (aimWorldPoint - chestWorld);
            if (dirWorld.sqrMagnitude < 0.01f)
                return;

            Vector3 dirLocal = transform.InverseTransformDirection(dirWorld.normalized);
            float forwardZ = Mathf.Max(0.25f, dirLocal.z);
            float targetPitch = Mathf.Clamp(-Mathf.Atan2(dirLocal.y, forwardZ) * Mathf.Rad2Deg, -42f, 42f);
            float targetYaw = Mathf.Clamp(Mathf.Atan2(dirLocal.x, forwardZ) * Mathf.Rad2Deg, -26f, 26f);

            _smoothedAimPitch = Mathf.Lerp(_smoothedAimPitch, targetPitch, ExpSmooth(14f, dt));
            _smoothedAimYaw = Mathf.Lerp(_smoothedAimYaw, targetYaw, ExpSmooth(14f, dt));
        }
    }
}
