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

        [Header("Modele broni TPP do prawej dłoni (widoczne w cieniu i TPP)")]
        [SerializeField] private GameObject tppBatPrefab;
        [SerializeField] private GameObject tppPistolPrefab;
        [SerializeField] private GameObject tppRiflePrefab;

        [Header("Parametry płynności animacji")]
        [SerializeField] private float blendSpeed = 12f;

        private Transform _pelvis;
        private Transform _torso;
        private Transform _head;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _rightHandSocket;

        private Vector3 _pelvisBasePos;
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

        private float _gaitPhase;
        private float _idlePhase;
        private float _smoothedSpeed;
        private Vector3 _smoothedLocalVel;
        private float _sprintBlend;
        private float _airBlend;
        private bool _wasGrounded = true;
        private float _takeoffTimer;
        private float _landSquashTimer;
        private float _smoothedVerticalVel;

        private float _meleeSwingTimer;
        private const float MeleeSwingDuration = 0.36f;
        private bool _meleeSwingFromLeft;
        private float _fireRecoilTimer;
        private const float FireRecoilDuration = 0.14f;
        private float _smoothedAimPitch;
        private float _smoothedAimYaw;
        private Camera _mainCam;

        private void Awake()
        {
            if (characterController == null) characterController = GetComponentInParent<CharacterController>();
            if (starterInputs == null) starterInputs = GetComponentInParent<StarterAssetsInputs>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();

            CacheRigBones();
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
        }

        private void Start()
        {
            if (hotbarController != null && hotbarController.ActiveWeapon != null)
                HandleActiveSlotChanged(hotbarController.ActiveSlotIndex, hotbarController.ActiveWeapon);
            else
                SpawnTppWeaponVisual(HotbarSlotType.MeleeWeapon);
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
            ApplyShadowMode(gameObject);
        }

        private void ApplyShadowMode(GameObject target)
        {
            if (target == null) return;
            ShadowCastingMode mode = isLocalFirstPersonShadowOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.shadowCastingMode = mode;
            }
        }

        private void HandleMeleeSwingStarted(bool fromLeft)
        {
            _meleeSwingFromLeft = fromLeft;
            _meleeSwingTimer = MeleeSwingDuration;
        }

        private void HandleFirearmShot()
        {
            _fireRecoilTimer = FireRecoilDuration;
        }

        private void HandleActiveSlotChanged(int _, WeaponSlotData weaponData)
        {
            _currentSlotType = weaponData != null ? weaponData.slotType : HotbarSlotType.MeleeWeapon;
            SpawnTppWeaponVisual(_currentSlotType);
        }

        private void SpawnTppWeaponVisual(HotbarSlotType slotType)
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

            GameObject prefab = null;
            Vector3 localOffset = Vector3.zero;
            Vector3 localEuler = Vector3.zero;

            switch (slotType)
            {
                case HotbarSlotType.MeleeWeapon:
                    prefab = tppBatPrefab;
                    localOffset = Vector3.zero;
                    localEuler = new Vector3(16f, 0f, 0f);
                    break;

                case HotbarSlotType.SecondaryWeapon:
                    prefab = tppPistolPrefab;
                    localOffset = Vector3.zero;
                    localEuler = new Vector3(86f, 0f, 0f);
                    break;

                case HotbarSlotType.PrimaryWeapon:
                    prefab = tppRiflePrefab;
                    localOffset = Vector3.zero;
                    localEuler = new Vector3(84f, -4f, 0f);
                    break;
            }

            if (prefab == null)
                return;

            _currentTppWeaponObj = Instantiate(prefab, socket);
            _currentTppWeaponObj.name = "TPP_Weapon_Instance";
            _currentTppWeaponObj.transform.localPosition = localOffset;
            _currentTppWeaponObj.transform.localRotation = Quaternion.Euler(localEuler);
            _currentTppWeaponObj.transform.localScale = Vector3.one;

            // Stosujemy zamontowane u Rusznikarza dodatki 3D również na modelu TPS i cieniu gracza
            WeaponAttachmentVisuals tppAtt = _currentTppWeaponObj.GetComponent<WeaponAttachmentVisuals>();
            if (tppAtt == null) tppAtt = _currentTppWeaponObj.AddComponent<WeaponAttachmentVisuals>();
            tppAtt.weaponId = slotType == HotbarSlotType.PrimaryWeapon
                ? GunsmithWeaponId.Rifle
                : (slotType == HotbarSlotType.SecondaryWeapon ? GunsmithWeaponId.Pistol : GunsmithWeaponId.Bat);
            tppAtt.ApplyFromProgression();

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
        }

        private void LateUpdate()
        {
            if (_pelvis == null)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            // 1. Odczyt stanu ruchu (Idle / Walk / Sprint / Strafe / Jump Takeoff / Apex / Fall / Soft Landing)
            Vector3 vel = characterController != null ? characterController.velocity : Vector3.zero;
            Vector3 localVel = transform.InverseTransformDirection(vel);
            _smoothedLocalVel = Vector3.Lerp(_smoothedLocalVel, localVel, dt * 11f);
            _smoothedVerticalVel = Mathf.Lerp(_smoothedVerticalVel, vel.y, dt * 14f);

            float horizSpeed = new Vector3(vel.x, 0f, vel.z).magnitude;
            bool isGrounded = characterController == null || characterController.isGrounded;
            bool isSprinting = starterInputs != null && starterInputs.sprint && horizSpeed > 3.6f && isGrounded;

            // Wykrycie wybicia (takeoff) oraz lądowania (soft landing)
            if (_wasGrounded && !isGrounded && vel.y > 0.8f)
                _takeoffTimer = 0.22f;
            if (!_wasGrounded && isGrounded)
                _landSquashTimer = 0.24f;
            _wasGrounded = isGrounded;

            if (_takeoffTimer > 0f) _takeoffTimer = Mathf.Max(0f, _takeoffTimer - dt);
            if (_landSquashTimer > 0f) _landSquashTimer = Mathf.Max(0f, _landSquashTimer - dt);
            if (_meleeSwingTimer > 0f) _meleeSwingTimer = Mathf.Max(0f, _meleeSwingTimer - dt);
            if (_fireRecoilTimer > 0f) _fireRecoilTimer = Mathf.Max(0f, _fireRecoilTimer - dt);

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, horizSpeed, dt * blendSpeed);
            _sprintBlend = Mathf.Lerp(_sprintBlend, isSprinting ? 1f : 0f, dt * 7.5f);
            _airBlend = Mathf.Lerp(_airBlend, isGrounded ? 0f : 1f, dt * 10f);

            float moveFactor = Mathf.Clamp01(_smoothedSpeed / 4.4f);
            float strafeRatio = Mathf.Clamp(_smoothedLocalVel.x / 4.5f, -1f, 1f);
            float backRatio = _smoothedLocalVel.z < -0.35f ? -1f : 1f;

            float gaitFreq = Mathf.Lerp(6.8f, 11.2f, _sprintBlend);
            _gaitPhase += dt * gaitFreq * Mathf.Max(0.12f, moveFactor) * backRatio;
            _idlePhase += dt * 2.0f;

            // 2. Animacja dolnej części ciała (Pelvis + LeftLeg + RightLeg) z płynnym chodem, sprintem i 3-fazowym skokiem
            float stride = Mathf.Sin(_gaitPhase);
            float strideCos = Mathf.Cos(_gaitPhase);
            float groundWeight = 1f - _airBlend;

            float legAngleAmp = Mathf.Lerp(24f, 44f, _sprintBlend) * moveFactor * groundWeight;
            float bobY = Mathf.Abs(strideCos) * Mathf.Lerp(0.032f, 0.068f, _sprintBlend) * moveFactor * groundWeight;
            float pelvisSideSway = stride * Mathf.Lerp(0.014f, 0.026f, _sprintBlend) * moveFactor * groundWeight;
            float idleBreath = Mathf.Sin(_idlePhase) * 0.011f * (1f - moveFactor) * groundWeight;

            // Miękka amortyzacja lądowania (ugięcie bioder i lekki przysiad po kontakcie z ziemią)
            float landNorm = _landSquashTimer > 0f ? Mathf.Sin((_landSquashTimer / 0.24f) * Mathf.PI) : 0f;
            float landDip = -landNorm * 0.135f;
            float takeoffLift = _takeoffTimer > 0f ? Mathf.Sin((_takeoffTimer / 0.22f) * Mathf.PI) * 0.045f : 0f;

            Vector3 targetPelvisPos = _pelvisBasePos + new Vector3(pelvisSideSway, bobY + idleBreath + landDip + takeoffLift, 0f);
            _pelvis.localPosition = Vector3.Lerp(_pelvis.localPosition, targetPelvisPos, dt * 15f);

            // Lekkie kołysanie bioder przy chodzie/sprincie + pochylenie przy strafe
            float pelvisYaw = -stride * Mathf.Lerp(3.5f, 7.5f, _sprintBlend) * moveFactor * groundWeight;
            float pelvisRoll = -strafeRatio * 6.5f * groundWeight;
            _pelvis.localRotation = Quaternion.Slerp(_pelvis.localRotation, _pelvisBaseRot * Quaternion.Euler(landNorm * 8f, pelvisYaw, pelvisRoll), dt * 14f);

            float leftLegX = stride * legAngleAmp;
            float rightLegX = -stride * legAngleAmp;
            float leftLegZ = -strafeRatio * 8f * groundWeight - landNorm * 6f;
            float rightLegZ = -strafeRatio * 8f * groundWeight + landNorm * 6f;

            // Wyraźne fazy skoku w locie:
            // - Wybicie / wznoszenie (vel.y > 1.0): wykroczna noga uniesiona w przód, zakroczna odepchnięta w tył
            // - Szczyt / opadanie (vel.y <= 1.0): obie nogi naturalnie przygotowane do amortyzacji lądowania
            if (_airBlend > 0.01f)
            {
                float riseFactor = Mathf.Clamp01((_smoothedVerticalVel + 1.5f) / 6.0f); // 1 = wznoszenie, 0 = opadanie
                float airLeftX = Mathf.Lerp(-12f, -34f, riseFactor);
                float airRightX = Mathf.Lerp(10f, 26f, riseFactor);
                leftLegX = Mathf.Lerp(leftLegX, airLeftX, _airBlend);
                rightLegX = Mathf.Lerp(rightLegX, airRightX, _airBlend);
                leftLegZ = Mathf.Lerp(leftLegZ, -6f, _airBlend);
                rightLegZ = Mathf.Lerp(rightLegZ, 6f, _airBlend);
            }

            if (_leftLeg != null)
                _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, _leftLegBaseRot * Quaternion.Euler(leftLegX, 0f, leftLegZ), dt * 15f);
            if (_rightLeg != null)
                _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, _rightLegBaseRot * Quaternion.Euler(rightLegX, 0f, rightLegZ), dt * 15f);

            // 3. Animacja górnej części ciała (Torso, Head, LeftArm, RightArm)
            //    Wyrównanie kierunku patrzenia i celowania w TPS z celownikiem kamery
            ComputeCrosshairAimAngles(dt);

            float sprintLean = Mathf.Lerp(2.5f, 15.5f, _sprintBlend) * moveFactor * groundWeight;
            float airLean = Mathf.Lerp(10f, -5f, Mathf.Clamp01((_smoothedVerticalVel + 2f) / 7f)) * _airBlend;
            float landLean = landNorm * 12f;

            float torsoPitch = sprintLean + airLean + landLean + (_smoothedAimPitch * 0.45f);
            float torsoYaw = -stride * Mathf.Lerp(4.5f, 10.5f, _sprintBlend) * moveFactor * groundWeight + _smoothedAimYaw;
            float torsoRoll = -strafeRatio * 5.5f * groundWeight;

            Vector3 leftArmEuler = new Vector3(-stride * Mathf.Lerp(20f, 42f, _sprintBlend) * moveFactor * groundWeight, 0f, 5f);
            Vector3 rightArmEuler = new Vector3(stride * Mathf.Lerp(20f, 42f, _sprintBlend) * moveFactor * groundWeight, 0f, -5f);

            bool isReloading = weaponController != null && weaponController.IsReloading;
            bool isFirearm = _currentSlotType == HotbarSlotType.PrimaryWeapon || _currentSlotType == HotbarSlotType.SecondaryWeapon;

            if (isReloading)
            {
                float rProg = weaponController.ReloadProgress;
                float magDip = Mathf.Sin(rProg * Mathf.PI);
                float rackPulse = rProg > 0.65f ? Mathf.Sin(((rProg - 0.65f) / 0.35f) * Mathf.PI) : 0f;

                torsoPitch += 10f * magDip;
                torsoYaw += -10f * magDip;
                rightArmEuler = new Vector3(-62f + 12f * magDip, -16f, -12f);
                leftArmEuler = new Vector3(-56f - 22f * magDip + 16f * rackPulse, 28f, 14f);
            }
            else if (_meleeSwingTimer > 0f)
            {
                float p = 1f - (_meleeSwingTimer / MeleeSwingDuration);
                float swingCurve = Mathf.Sin(p * Mathf.PI);
                float side = _meleeSwingFromLeft ? -1f : 1f;

                if (p < 0.28f)
                {
                    // Wind-up
                    float k = p / 0.28f;
                    torsoYaw += side * 22f * k;
                    torsoPitch -= 6f * k;
                    rightArmEuler = new Vector3(-115f * k, side * 28f * k, -16f * side * k);
                }
                else
                {
                    // Dynamiczne cięcie po łuku + wyhamowanie
                    float k = Mathf.SmoothStep(0f, 1f, (p - 0.28f) / 0.72f);
                    torsoYaw += Mathf.Lerp(side * 22f, -side * 28f, k);
                    torsoPitch += 14f * swingCurve;
                    rightArmEuler = new Vector3(Mathf.Lerp(-115f, -18f, k), Mathf.Lerp(side * 28f, -side * 42f, k), -10f * side);
                }
                leftArmEuler = new Vector3(-24f * swingCurve, 14f, 10f);
            }
            else if (isFirearm)
            {
                // Postawa celowania bronią palną dokładnie w punkt celownika + odrzut przy strzale
                float recoil = _fireRecoilTimer > 0f ? Mathf.Sin((_fireRecoilTimer / FireRecoilDuration) * Mathf.PI) : 0f;
                float armAimPitch = _smoothedAimPitch * 0.55f;
                torsoPitch -= 5f * recoil;
                if (_currentSlotType == HotbarSlotType.PrimaryWeapon)
                {
                    // Karabin (dwuręczne trzymanie zgodne z kierunkiem celownika)
                    torsoYaw += 4f;
                    rightArmEuler = new Vector3(-78f + armAimPitch - 10f * recoil, -6f, -4f);
                    leftArmEuler = new Vector3(-74f + armAimPitch - 8f * recoil, 22f, 8f);
                }
                else
                {
                    // Pistolet
                    rightArmEuler = new Vector3(-82f + armAimPitch - 12f * recoil, -2f, -2f);
                    leftArmEuler = new Vector3(-68f + armAimPitch - 8f * recoil, 18f, 6f);
                }
            }
            else if (_currentSlotType == HotbarSlotType.MeleeWeapon)
            {
                // Postawa gotowości z pałką
                rightArmEuler = new Vector3(-28f + stride * 14f * moveFactor, -6f, -10f);
                leftArmEuler = new Vector3(-12f - stride * 18f * moveFactor, 6f, 8f);
            }

            // Naturalny balans rąk w skoku / opadaniu oraz przy amortyzacji lądowania (jeśli nie celujemy ani nie przeładowujemy)
            if (_airBlend > 0.04f && !isReloading && !isFirearm && _meleeSwingTimer <= 0f)
            {
                float fallOpen = Mathf.Clamp01((-vel.y + 1f) / 6f);
                leftArmEuler.x = Mathf.Lerp(leftArmEuler.x, -36f - 18f * fallOpen, _airBlend);
                leftArmEuler.z = Mathf.Lerp(leftArmEuler.z, 18f + 12f * fallOpen, _airBlend);
                rightArmEuler.x = Mathf.Lerp(rightArmEuler.x, -32f - 14f * fallOpen, _airBlend);
                rightArmEuler.z = Mathf.Lerp(rightArmEuler.z, -16f - 10f * fallOpen, _airBlend);
            }
            else if (landNorm > 0.02f && !isReloading && !isFirearm && _meleeSwingTimer <= 0f)
            {
                leftArmEuler.z += landNorm * 14f;
                rightArmEuler.z -= landNorm * 14f;
            }

            if (_torso != null)
                _torso.localRotation = Quaternion.Slerp(_torso.localRotation, _torsoBaseRot * Quaternion.Euler(torsoPitch, torsoYaw, torsoRoll), dt * 15f);

            if (_head != null)
            {
                float headPitch = (_smoothedAimPitch * 0.50f) - (Mathf.Lerp(2f, 12f, _sprintBlend) * moveFactor * 0.35f) + Mathf.Sin(_idlePhase * 0.8f) * 1.2f;
                _head.localRotation = Quaternion.Slerp(_head.localRotation, _headBaseRot * Quaternion.Euler(headPitch, 0f, 0f), dt * 16f);
            }

            if (_leftArm != null)
                _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, _leftArmBaseRot * Quaternion.Euler(leftArmEuler), dt * 18f);

            if (_rightArm != null)
                _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, _rightArmBaseRot * Quaternion.Euler(rightArmEuler), dt * 18f);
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

            _smoothedAimPitch = Mathf.Lerp(_smoothedAimPitch, targetPitch, dt * 14f);
            _smoothedAimYaw = Mathf.Lerp(_smoothedAimYaw, targetYaw, dt * 14f);
        }
    }
}
