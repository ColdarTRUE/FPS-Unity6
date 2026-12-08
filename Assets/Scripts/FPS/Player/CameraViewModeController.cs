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

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
        [SerializeField] private Transform cameraPivotTarget;
        [SerializeField] private PlayerThirdPersonAnimator tppAnimator;
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private PlayerStats playerStats;

        public static bool IsThirdPersonActive { get; private set; }
        public static PlayerThirdPersonAnimator ActiveTppAnimator { get; private set; }

        private bool _isThirdPerson;
        private float _currentDistance;
        private Vector3 _currentShoulderOffset;

        private void Awake()
        {
            if (thirdPersonFollow == null) thirdPersonFollow = FindAnyObjectByType<CinemachineThirdPersonFollow>();
            if (tppAnimator == null) tppAnimator = FindAnyObjectByType<PlayerThirdPersonAnimator>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (playerStats == null) playerStats = FindAnyObjectByType<PlayerStats>();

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

            float dt = Time.deltaTime;
            Vector3 desiredShoulder = _isThirdPerson ? tpsShoulderOffset : Vector3.zero;
            float desiredDist = _isThirdPerson ? ComputeCollisionSafeDistance() : 0f;

            _currentShoulderOffset = Vector3.Lerp(_currentShoulderOffset, desiredShoulder, dt * transitionSpeed);
            _currentDistance = Mathf.Lerp(_currentDistance, desiredDist, dt * transitionSpeed);

            thirdPersonFollow.ShoulderOffset = _currentShoulderOffset;
            thirdPersonFollow.CameraDistance = _currentDistance;
            thirdPersonFollow.CameraSide = 1f;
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
