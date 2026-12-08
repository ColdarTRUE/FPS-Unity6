using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Systems
{
    /// <summary>
    /// Przełącznik widoku kamery FPP <-> TPS pod klawiszem V lub F5.
    /// - Płynnie przechodzi między widokiem pierwszoosobowym a trzecioosobowym (nad prawym ramieniem i za plecami).
    /// - W TPS wykonuje SphereCast, aby kamera nie przenikała przez ściany ani filary areny.
    /// - Czysto zarządza widocznością bez dublowania broni:
    ///   * FPP: widoczna dłoń/broń FPP, model TPP w trybie ShadowsOnly (pełny cień, brak zasłaniania kamery).
    ///   * TPS: widoczny cały model Player_Survivor z głową i bronią w prawej dłoni, ukryte renderery broni FPP.
    /// </summary>
    public class CameraViewModeController : MonoBehaviour
    {
        [Header("Parametry kamery TPS")]
        [SerializeField] private Vector3 tpsShoulderOffset = new Vector3(0.46f, 0.22f, 0f);
        [SerializeField] private float tpsDesiredDistance = 2.65f;
        [SerializeField] private float tpsMinDistance = 0.55f;
        [SerializeField] private float tpsCollisionRadius = 0.22f;
        [SerializeField] private float tpsCollisionBuffer = 0.14f;
        [SerializeField] private float transitionSpeed = 11f;

        [Header("Chwianie kamery przy chodzie i sprincie (FPP i TPS)")]
        [SerializeField] private float walkBobFreq = 9.0f;
        [SerializeField] private float sprintBobFreq = 12.6f;
        [SerializeField] private float walkBobY = 0.018f;
        [SerializeField] private float walkBobX = 0.010f;
        [SerializeField] private float sprintBobY = 0.044f;
        [SerializeField] private float sprintBobX = 0.024f;
        [SerializeField] private float walkCamRollDeg = 0.35f;
        [SerializeField] private float sprintCamRollDeg = 1.15f;

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
        [SerializeField] private Transform cameraPivotTarget;
        [SerializeField] private PlayerThirdPersonAnimator tppAnimator;
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private StarterAssets.StarterAssetsInputs starterInputs;

        public static bool IsThirdPersonActive { get; private set; }
        public static PlayerThirdPersonAnimator ActiveTppAnimator { get; private set; }

        private bool _isThirdPerson;
        private float _currentDistance;
        private Vector3 _currentShoulderOffset;
        private float _camBobPhase;
        private float _camMoveBlend;
        private float _camSprintBlend;
        private float _camAimBlend;
        private Vector3 _currentBobOffset;
        private float _currentCamRoll;
        private CinemachineCamera _cinemachineCam;

        private void Awake()
        {
            if (thirdPersonFollow == null) thirdPersonFollow = FindAnyObjectByType<CinemachineThirdPersonFollow>();
            if (tppAnimator == null) tppAnimator = FindAnyObjectByType<PlayerThirdPersonAnimator>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (playerStats == null) playerStats = FindAnyObjectByType<PlayerStats>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (characterController == null) characterController = FindAnyObjectByType<CharacterController>();
            if (starterInputs == null) starterInputs = FindAnyObjectByType<StarterAssets.StarterAssetsInputs>();
            if (thirdPersonFollow != null) _cinemachineCam = thirdPersonFollow.GetComponent<CinemachineCamera>();

            if (cameraPivotTarget == null && playerStats != null)
            {
                Transform camRoot = playerStats.transform.Find("PlayerCameraRoot");
                cameraPivotTarget = camRoot != null ? camRoot : playerStats.transform;
            }

            IsThirdPersonActive = false;
            ActiveTppAnimator = tppAnimator;
        }

        private void OnEnable()
        {
            if (hotbarController != null)
                hotbarController.OnActiveSlotChanged += HandleActiveWeaponChanged;
        }

        private void OnDisable()
        {
            if (hotbarController != null)
                hotbarController.OnActiveSlotChanged -= HandleActiveWeaponChanged;
        }

        private void OnDestroy()
        {
            IsThirdPersonActive = false;
            if (ActiveTppAnimator == tppAnimator)
                ActiveTppAnimator = null;
        }

        private void Start()
        {
            SetThirdPersonMode(false, immediate: true);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
                return;

            if (playerStats != null && playerStats.IsDead)
                return;

            if (UpgradeManager.IsUpgradeScreenOpen)
                return;

            if (hotbarController != null && hotbarController.IsInventoryMenuOpen)
                return;

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.vKey.wasPressedThisFrame || kb.f5Key.wasPressedThisFrame))
            {
                SetThirdPersonMode(!_isThirdPerson, immediate: false);
            }
        }

        private void LateUpdate()
        {
            if (thirdPersonFollow == null)
                return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 desiredShoulder = _isThirdPerson ? tpsShoulderOffset : Vector3.zero;
            float desiredDist = _isThirdPerson ? ComputeCollisionSafeDistance() : 0f;

            _currentShoulderOffset = Vector3.Lerp(_currentShoulderOffset, desiredShoulder, dt * transitionSpeed);
            _currentDistance = Mathf.Lerp(_currentDistance, desiredDist, dt * transitionSpeed);

            UpdateRunSprintCameraBob(dt);

            thirdPersonFollow.ShoulderOffset = _currentShoulderOffset + _currentBobOffset;
            thirdPersonFollow.CameraDistance = _currentDistance;
            thirdPersonFollow.CameraSide = 1f;

            if (_cinemachineCam != null)
            {
                LensSettings lens = _cinemachineCam.Lens;
                lens.Dutch = _currentCamRoll;
                _cinemachineCam.Lens = lens;
            }
        }

        private void UpdateRunSprintCameraBob(float dt)
        {
            bool pausedOrDead = Time.timeScale <= 0f
                || (playerStats != null && playerStats.IsDead)
                || UpgradeManager.IsUpgradeScreenOpen
                || (hotbarController != null && hotbarController.IsInventoryMenuOpen);

            bool isGrounded = characterController == null || characterController.isGrounded;
            Vector3 vel = characterController != null ? characterController.velocity : Vector3.zero;
            float horizSpeed = new Vector2(vel.x, vel.z).magnitude;
            bool isMoving = !pausedOrDead && isGrounded && horizSpeed > 0.35f;
            bool movingForward = starterInputs != null && starterInputs.move.y > 0.1f;
            bool isSprinting = isMoving && movingForward && starterInputs.sprint && horizSpeed > 3.6f;
            bool isAiming = weaponController != null && weaponController.IsAimingFocus;

            float smooth = 1f - Mathf.Exp(-10f * dt);
            _camMoveBlend = Mathf.Lerp(_camMoveBlend, isMoving ? Mathf.Clamp01(horizSpeed / 4.0f) : 0f, smooth);
            _camSprintBlend = Mathf.Lerp(_camSprintBlend, isSprinting ? 1f : 0f, 1f - Mathf.Exp(-8f * dt));
            _camAimBlend = Mathf.Lerp(_camAimBlend, isAiming ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));

            // Automatyczne tłumienie przy celowaniu (~18%) i w TPS (~78%) dla pełnego komfortu wzroku
            float aimDamp = Mathf.Lerp(1f, 0.18f, _camAimBlend);
            float modeDamp = _isThirdPerson ? 0.78f : 1.0f;
            float totalWeight = _camMoveBlend * aimDamp * modeDamp;

            if (_camMoveBlend > 0.02f && !pausedOrDead)
            {
                float freq = Mathf.Lerp(walkBobFreq, sprintBobFreq, _camSprintBlend);
                _camBobPhase += dt * freq;
            }

            float ampX = Mathf.Lerp(walkBobX, sprintBobX, _camSprintBlend) * totalWeight;
            float ampY = Mathf.Lerp(walkBobY, sprintBobY, _camSprintBlend) * totalWeight;
            float ampRoll = Mathf.Lerp(walkCamRollDeg, sprintCamRollDeg, _camSprintBlend) * totalWeight;

            Vector3 targetBob = new Vector3(
                Mathf.Cos(_camBobPhase) * ampX,
                Mathf.Sin(_camBobPhase * 2f) * ampY,
                0f
            );
            float targetRoll = Mathf.Clamp(-Mathf.Cos(_camBobPhase) * ampRoll, -1.25f, 1.25f);

            _currentBobOffset = Vector3.Lerp(_currentBobOffset, targetBob, 1f - Mathf.Exp(-14f * dt));
            _currentCamRoll = Mathf.Lerp(_currentCamRoll, targetRoll, 1f - Mathf.Exp(-12f * dt));
        }

        public void SetThirdPersonMode(bool enableTps, bool immediate)
        {
            _isThirdPerson = enableTps;
            IsThirdPersonActive = _isThirdPerson;
            ActiveTppAnimator = tppAnimator;

            if (tppAnimator != null)
                tppAnimator.SetLocalShadowOnly(!_isThirdPerson);

            ApplyFirstPersonWeaponVisibility(!_isThirdPerson);

            if (immediate && thirdPersonFollow != null)
            {
                _currentShoulderOffset = _isThirdPerson ? tpsShoulderOffset : Vector3.zero;
                _currentDistance = _isThirdPerson ? tpsDesiredDistance : 0f;
                thirdPersonFollow.ShoulderOffset = _currentShoulderOffset;
                thirdPersonFollow.CameraDistance = _currentDistance;
                thirdPersonFollow.CameraSide = 1f;
            }
        }

        private void HandleActiveWeaponChanged(int _, WeaponSlotData __)
        {
            // Po zmianie slotu broni w TPS natychmiast ukrywamy nowo zespawnowany model FPP, by nie dublował broni
            ApplyFirstPersonWeaponVisibility(!_isThirdPerson);
        }

        private void ApplyFirstPersonWeaponVisibility(bool visible)
        {
            if (hotbarController == null || hotbarController.WeaponHolder == null)
                return;

            foreach (Renderer r in hotbarController.WeaponHolder.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }
        }

        private float ComputeCollisionSafeDistance()
        {
            if (cameraPivotTarget == null)
                return tpsDesiredDistance;

            Vector3 pivotWorld = cameraPivotTarget.position + cameraPivotTarget.TransformDirection(tpsShoulderOffset);
            Vector3 backDir = -cameraPivotTarget.forward;

            RaycastHit[] hits = Physics.SphereCastAll(
                pivotWorld,
                tpsCollisionRadius,
                backDir,
                tpsDesiredDistance,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            float bestDist = tpsDesiredDistance;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null) continue;
                if (col.GetComponentInParent<ZombieEnemy>() != null) continue;
                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;

                float safe = Mathf.Max(tpsMinDistance, hits[i].distance - tpsCollisionBuffer);
                if (safe < bestDist)
                    bestDist = safe;
            }

            return bestDist;
        }
    }
}
