using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS.Systems
{
    /// <summary>
    /// Zarządza kondycją (staminą) gracza, spowolnieniem przy wyczerpaniu (0 kondycji -> 0.65x prędkości chodu, brak sprintu)
    /// oraz mechaniką uniku / odskoku pod klawiszem Lewy Alt (działa również przy 0 kondycji).
    /// Podpinany pod obiekt PlayerCapsule.
    /// </summary>
    public class PlayerStaminaAndDodge : MonoBehaviour
    {
        [Header("Kondycja (Stamina)")]
        [Min(1f)] public float maxStamina = 100f;
        public float currentStamina = 100f;
        [Tooltip("Zużycie kondycji na sekundę podczas sprintu.")]
        public float sprintDrainPerSecond = 24f;
        [Tooltip("Regeneracja kondycji na sekundę po odpoczynku.")]
        public float regenPerSecond = 22f;
        [Tooltip("Opóźnienie (s) zanim kondycja zacznie się regenerować.")]
        public float regenDelay = 1.0f;
        [Tooltip("Próg % kondycji potrzebny do wyjścia ze stanu zmęczenia po spadku do 0.")]
        [Range(0.05f, 0.5f)] public float exhaustionRecoveryThreshold = 0.2f;
        [Tooltip("Mnożnik prędkości chodzenia podczas wyczerpania kondycji.")]
        [Range(0.3f, 0.95f)] public float exhaustedWalkMultiplier = 0.65f;
        [Tooltip("Mnożnik zużycia kondycji (zmniejszany przez ulepszenie Level Up).")]
        public float staminaDrainMultiplier = 1f;

        [Header("Unik / Odskok (Lewy Alt)")]
        [Tooltip("Minimalny koszt kondycji odskoku — przy braku kondycji odskok jest zablokowany.")]
        public float dodgeStaminaCost = 28f;
        [Tooltip("Dystans pokonywany podczas odskoku (w metrach).")]
        public float dodgeDistance = 3.6f;
        [Tooltip("Czas trwania zrywu odskoku (w sekundach).")]
        [Min(0.05f)] public float dodgeDuration = 0.16f;
        [Tooltip("Cooldown (w sekundach) między kolejnymi odskokami.")]
        [Min(0.1f)] public float dodgeCooldown = 0.9f;

        [Header("Interfejs HUD")]
        public Slider staminaSlider;
        public Image staminaFillImage;
        public TMP_Text staminaText;
        public Color normalStaminaColor = new Color(0.22f, 0.85f, 0.45f, 1f);
        public Color exhaustedStaminaColor = new Color(0.95f, 0.4f, 0.18f, 1f);

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        public FirstPersonController firstPersonController;
        public StarterAssetsInputs starterInputs;
        public CharacterController characterController;
        public PlayerStats playerStats;
        public WeaponHotbarController hotbarController;

        public bool IsExhausted { get; private set; }
        public bool IsDodging => _dodgeTimeRemaining > 0f;
        public Vector2 LastDodgeLocalDir { get; private set; } = Vector2.up;

        /// <summary>Wywoływane przy starcie uniku (lokalny kierunek WASD + czas trwania animacji TPS).</summary>
        public event System.Action<Vector2, float> OnDodgeStarted;

        private float _regenBlockedUntil;
        private float _nextDodgeTime;
        private float _dodgeTimeRemaining;
        private Vector3 _dodgeVelocity;
        private bool _appliedExhaustionSlow;
        private float _noStaminaNoticeUntil;
        private string _noticeMessage = string.Empty;

        private void Awake()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (starterInputs == null) starterInputs = GetComponent<StarterAssetsInputs>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();

            currentStamina = maxStamina;
        }

        private void Start()
        {
            UpdateUI();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || (playerStats != null && playerStats.IsDead))
                return;

            bool menuOpen = hotbarController != null && hotbarController.IsInventoryMenuOpen;

            // 1. Obsługa aktywnego zrywu odskoku
            if (_dodgeTimeRemaining > 0f)
            {
                float dt = Mathf.Min(Time.deltaTime, _dodgeTimeRemaining);
                if (characterController != null && characterController.enabled)
                {
                    characterController.Move(_dodgeVelocity * dt);
                }
                _dodgeTimeRemaining -= dt;
            }

            // 2. Wyzwolenie odskoku pod Lewy Alt (zablokowane przy 0 kondycji / poniżej kosztu)
            if (!menuOpen && Keyboard.current != null && Keyboard.current.leftAltKey.wasPressedThisFrame)
            {
                TryTriggerDodge();
            }

            // 3. Obsługa sprintu i zużycia / regeneracji kondycji
            UpdateStaminaAndExhaustion(menuOpen);
            UpdateUI();
        }

        public void MultiplyStaminaDrain(float factor)
        {
            if (factor <= 0f)
                return;

            staminaDrainMultiplier = Mathf.Clamp(staminaDrainMultiplier * factor, 0.2f, 2f);
        }

        private void TryTriggerDodge()
        {
            if (Time.time < _nextDodgeTime || _dodgeTimeRemaining > 0f)
                return;

            // Uniki muszą być najpierw odblokowane w Drzewku Umiejętności
            if (!PlayerProgression.IsDodgeUnlocked)
            {
                _noticeMessage = "UNIK ZABLOKOWANY (Drzewko Umiejętności)";
                _noStaminaNoticeUntil = Time.time + 1.1f;
                return;
            }

            float cost = dodgeStaminaCost * staminaDrainMultiplier;

            // Blokada odskoku, gdy kondycja wynosi 0 lub jest mniejsza niż wymagany koszt
            if (IsExhausted || currentStamina <= 0f || currentStamina < cost)
            {
                _noticeMessage = "BRAK KONDYCJI NA ODSKOK!";
                _noStaminaNoticeUntil = Time.time + 0.75f;
                return;
            }

            // Kierunek odskoku: kierunek ruchu gracza (WASD) lub do przodu jeśli stoi w miejscu
            Vector2 localDir = Vector2.up;
            Vector3 dodgeDir = transform.forward;
            if (starterInputs != null && starterInputs.move.sqrMagnitude > 0.01f)
            {
                localDir = starterInputs.move.normalized;
                dodgeDir = transform.right * starterInputs.move.x + transform.forward * starterInputs.move.y;
                dodgeDir.y = 0f;
                if (dodgeDir.sqrMagnitude > 0.001f)
                    dodgeDir.Normalize();
                else
                {
                    dodgeDir = transform.forward;
                    localDir = Vector2.up;
                }
            }

            currentStamina = Mathf.Max(0f, currentStamina - cost);
            _regenBlockedUntil = Time.time + regenDelay;

            if (currentStamina <= 0f)
            {
                SetExhausted(true);
            }

            LastDodgeLocalDir = localDir;
            _dodgeTimeRemaining = dodgeDuration;
            _dodgeVelocity = dodgeDir * (dodgeDistance / dodgeDuration);
            _nextDodgeTime = Time.time + dodgeCooldown;
            OnDodgeStarted?.Invoke(localDir, 0.42f);
        }

        private void UpdateStaminaAndExhaustion(bool menuOpen)
        {
            bool wantsToMove = !menuOpen && starterInputs != null && starterInputs.move.sqrMagnitude > 0.01f;
            bool wantsToSprint = wantsToMove && starterInputs.sprint;

            if (IsExhausted)
            {
                // Blokujemy sprint dopóki kondycja się nie odbuduje
                if (starterInputs != null)
                    starterInputs.sprint = false;

                wantsToSprint = false;
            }

            if (wantsToSprint && !IsDodging)
            {
                float drain = sprintDrainPerSecond * staminaDrainMultiplier * Time.deltaTime;
                currentStamina = Mathf.Max(0f, currentStamina - drain);
                _regenBlockedUntil = Time.time + regenDelay;

                if (currentStamina <= 0f)
                {
                    SetExhausted(true);
                    if (starterInputs != null)
                        starterInputs.sprint = false;
                }
            }
            else if (Time.time >= _regenBlockedUntil && currentStamina < maxStamina)
            {
                currentStamina = Mathf.Min(maxStamina, currentStamina + regenPerSecond * Time.deltaTime);

                if (IsExhausted && currentStamina >= maxStamina * exhaustionRecoveryThreshold)
                {
                    SetExhausted(false);
                }
            }
        }

        private void SetExhausted(bool exhausted)
        {
            if (IsExhausted == exhausted)
                return;

            IsExhausted = exhausted;

            if (firstPersonController == null)
                return;

            if (exhausted && !_appliedExhaustionSlow)
            {
                firstPersonController.MoveSpeed *= exhaustedWalkMultiplier;
                _appliedExhaustionSlow = true;
            }
            else if (!exhausted && _appliedExhaustionSlow)
            {
                firstPersonController.MoveSpeed /= exhaustedWalkMultiplier;
                _appliedExhaustionSlow = false;
            }
        }

        private void UpdateUI()
        {
            if (staminaSlider != null)
            {
                staminaSlider.maxValue = maxStamina;
                staminaSlider.value = currentStamina;
            }

            if (staminaFillImage != null)
            {
                staminaFillImage.color = IsExhausted ? exhaustedStaminaColor : normalStaminaColor;
            }

            if (staminaText != null)
            {
                if (Time.time < _noStaminaNoticeUntil)
                {
                    staminaText.text = _noticeMessage;
                }
                else
                {
                    staminaText.text = IsExhausted
                        ? $"ZMĘCZENIE: {Mathf.CeilToInt(currentStamina)} / {Mathf.CeilToInt(maxStamina)}"
                        : $"KONDYCJA: {Mathf.CeilToInt(currentStamina)} / {Mathf.CeilToInt(maxStamina)}";
                }
            }
        }
    }
}
