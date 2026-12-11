using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Systems
{
    /// <summary>
    /// Proceduralna fizyka ruchu broni i dłoni FPP (Player_FPP_Arm + bronie / pałka) oparta na 2nd-order spring-damper:
    /// - chód (krzywa ósemkowa Lissajous z roll w rytm kroków),
    /// - sprint (pozycja biegowa zróżnicowana dla karabinu, pistoletu i pałki),
    /// - celowanie / skupienie na PPM (wytłumienie do ~22% i delikatne wycentrowanie bez zasłaniania celownika),
    /// - wybicie, lot i miękkie sprężyste lądowanie skalowane prędkością spadania,
    /// - bezwładność pozycji i rotacji przy obrocie myszą (sway) z zakotwiczeniem przedramienia wokół barku.
    /// </summary>
    public class WeaponSwayAndBob : MonoBehaviour
    {
        [Header("Kołysanie przy chodzeniu (Walk Bob)")]
        [SerializeField] private float walkBobFrequency = 8.5f;
        [SerializeField] private float walkBobAmplitudeX = 0.012f;
        [SerializeField] private float walkBobAmplitudeY = 0.010f;
        [SerializeField] private float idleBreathAmplitude = 0.003f;

        [Header("Podążanie za myszą (Mouse Sway)")]
        [SerializeField] private float swayAmount = 0.008f;
        [SerializeField] private float maxSwayOffset = 0.025f;
        [SerializeField] private float smoothSpeed = 10f;

        [Header("Fizyka sprężynowa (2nd-order Spring-Damper)")]
        [SerializeField] private float posePosStiffness = 175f;
        [SerializeField] private float posePosDamping = 21f;
        [SerializeField] private float poseRotStiffness = 165f;
        [SerializeField] private float poseRotDamping = 20f;
        [SerializeField] private float impactPosStiffness = 145f;
        [SerializeField] private float impactPosDamping = 15.5f;
        [SerializeField] private float impactRotStiffness = 140f;
        [SerializeField] private float impactRotDamping = 15f;

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private StarterAssetsInputs starterInputs;
        [SerializeField] private CharacterController playerController;

        // Punkt zakotwiczenia przedramienia FPP (spójny z WeaponController), aby ramię nie wychodziło ucięte z kadru
        private static readonly Vector3 ArmShoulderPivot = new Vector3(0.16f, -0.22f, -0.46f);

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

            public void Reset()
            {
                Value = Vector3.zero;
                Velocity = Vector3.zero;
            }
        }

        private SpringVector3 _posePosSpring;
        private SpringVector3 _poseRotSpring;
        private SpringVector3 _impactPosSpring;
        private SpringVector3 _impactRotSpring;

        private float _bobPhase;
        private float _idlePhase;
        private float _moveBlend;
        private float _sprintBlend;
        private float _sprintPoseBlend;
        private float _focusBlend;
        private float _airBlend;
        private float _shootSprintSuppressTimer;

        private Vector2 _smoothedMouseDelta;
        private Vector3 _smoothedLocalVel;
        private bool _wasGrounded = true;
        private float _peakFallSpeed;

        private GameObject _lastViewModel;
        private float _equipTimer;
        private float _equipDuration = 0.30f;
        private GunsmithWeaponId _equipWeaponId = GunsmithWeaponId.Bat;

        private void Awake()
        {
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (starterInputs == null) starterInputs = FindAnyObjectByType<StarterAssetsInputs>();

            if (playerController == null && weaponController != null)
                playerController = weaponController.playerCharacterController;
            if (playerController == null)
                playerController = FindAnyObjectByType<CharacterController>();
        }

        private void OnEnable()
        {
            if (weaponController != null)
                weaponController.OnFirearmShot += HandleFirearmShot;
        }

        private void OnDisable()
        {
            if (weaponController != null)
                weaponController.OnFirearmShot -= HandleFirearmShot;
        }

        private void HandleFirearmShot()
        {
            // Oddanie strzału natychmiast wyprostowuje broń z pozycji biegowej sprintu
            _shootSprintSuppressTimer = 0.36f;
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || hotbarController == null || hotbarController.IsInventoryMenuOpen)
                return;

            float rawDt = Time.deltaTime;
            if (rawDt <= 0f)
                return;

            float dt = Mathf.Min(rawDt, 0.04f);

            if (playerController == null)
                playerController = weaponController != null && weaponController.playerCharacterController != null
                    ? weaponController.playerCharacterController
                    : FindAnyObjectByType<CharacterController>();

            GameObject viewModel = hotbarController.CurrentViewModel;
            if (viewModel != _lastViewModel)
            {
                if (_lastViewModel != null)
                {
                    _lastViewModel.transform.localPosition = Vector3.zero;
                    _lastViewModel.transform.localRotation = Quaternion.identity;
                }
                _posePosSpring.Reset();
                _poseRotSpring.Reset();
                _impactPosSpring.Reset();
                _impactRotSpring.Reset();
                _sprintPoseBlend = 0f;
                _lastViewModel = viewModel;
                TriggerEquipDrawAnimation();
            }

            if (viewModel == null)
                return;

            if (_shootSprintSuppressTimer > 0f)
                _shootSprintSuppressTimer = Mathf.Max(0f, _shootSprintSuppressTimer - rawDt);

            if (_equipTimer > 0f)
                _equipTimer = Mathf.Max(0f, _equipTimer - rawDt);

            // Zawsze śledzimy stan ziemi i prędkość spadania (nawet podczas przeładowania/zamachu, by uniknąć fałszywych impulsów po powrocie)
            Vector3 vel = playerController != null ? playerController.velocity : Vector3.zero;
            bool isGrounded = playerController == null || playerController.isGrounded;
            bool isBusyAnimation = weaponController != null && (weaponController.IsReloading || weaponController.IsMeleeSwinging || weaponController.IsPumpActionActive);
            bool isAimingFocus = weaponController != null && weaponController.IsAimingFocus;

            _focusBlend = Mathf.Lerp(_focusBlend, isAimingFocus ? 1f : 0f, ExpSmooth(12f, dt));
            float focusMotionScale = Mathf.Lerp(1f, 0.22f, _focusBlend);

            if (!isGrounded)
            {
                _peakFallSpeed = Mathf.Max(_peakFallSpeed, -vel.y);
            }

            if (_wasGrounded && !isGrounded && vel.y > 0.8f)
            {
                if (!isBusyAnimation)
                {
                    // Wybicie w górę: impuls bezwładności w dół + lekkie podniesienie lufy (pitch < 0)
                    _impactPosSpring.Impulse(new Vector3(0.03f, -0.78f, -0.14f) * focusMotionScale);
                    _impactRotSpring.Impulse(new Vector3(-38f, 6f, 14f) * focusMotionScale);
                }
                _peakFallSpeed = 0f;
            }
            else if (!_wasGrounded && isGrounded)
            {
                if (!isBusyAnimation && _peakFallSpeed > 0.55f)
                {
                    // Miękkie lądowanie: sprężyste dobicie w dół + lekkie kiwnięcie (pitch/roll) proporcjonalne do prędkości opadania
                    float impactScale = Mathf.Clamp(_peakFallSpeed / 7.5f, 0.45f, 1.5f) * focusMotionScale;
                    _impactPosSpring.Impulse(new Vector3(-0.04f, -0.44f, -0.14f) * impactScale);
                    _impactRotSpring.Impulse(new Vector3(68f, -10f, 32f) * impactScale);
                }
                _peakFallSpeed = 0f;
            }
            _wasGrounded = isGrounded;

            // Podczas przeładowania lub zamachu pałką płynnie zerujemy sprężyny i NIE nadpisujemy viewModel.transform
            if (isBusyAnimation)
            {
                _posePosSpring.Step(Vector3.zero, posePosStiffness * 1.3f, posePosDamping * 1.4f, dt);
                _poseRotSpring.Step(Vector3.zero, poseRotStiffness * 1.3f, poseRotDamping * 1.4f, dt);
                _impactPosSpring.Step(Vector3.zero, impactPosStiffness * 1.4f, impactPosDamping * 1.5f, dt);
                _impactRotSpring.Step(Vector3.zero, impactRotStiffness * 1.4f, impactRotDamping * 1.5f, dt);
                _sprintPoseBlend = Mathf.Lerp(_sprintPoseBlend, 0f, ExpSmooth(14f, dt));
                _smoothedMouseDelta = Vector2.Lerp(_smoothedMouseDelta, Vector2.zero, ExpSmooth(14f, dt));
                return;
            }

            // Odczyt typu aktywnej broni (Karabin / Pistolet / Pałka)
            WeaponSlotData activeSlot = hotbarController.ActiveWeapon;
            HotbarSlotType slotType = activeSlot != null ? activeSlot.slotType : HotbarSlotType.MeleeWeapon;
            bool isRifle = slotType == HotbarSlotType.PrimaryWeapon;
            bool isMelee = slotType == HotbarSlotType.MeleeWeapon;

            // Prędkość pozioma i kierunek lokalny gracza
            float horizSpeed = new Vector2(vel.x, vel.z).magnitude;
            Vector3 localVel = playerController != null
                ? playerController.transform.InverseTransformDirection(vel)
                : Vector3.zero;
            _smoothedLocalVel = Vector3.Lerp(_smoothedLocalVel, localVel, ExpSmooth(11f, dt));

            bool inputMoving = starterInputs != null && starterInputs.move.sqrMagnitude > 0.02f;
            bool movingForward = starterInputs != null && starterInputs.move.y > 0.1f;
            float targetMove = playerController != null
                ? Mathf.Clamp01(horizSpeed / 3.9f)
                : (inputMoving ? 1f : 0f);
            bool isSprinting = starterInputs != null && starterInputs.sprint && movingForward && isGrounded && (playerController != null ? horizSpeed > 3.6f : inputMoving);

            _moveBlend = Mathf.Lerp(_moveBlend, isGrounded ? targetMove : 0f, ExpSmooth(10f, dt));
            _sprintBlend = Mathf.Lerp(_sprintBlend, isSprinting ? 1f : 0f, ExpSmooth(8f, dt));
            _airBlend = Mathf.Lerp(_airBlend, isGrounded ? 0f : 1f, ExpSmooth(10f, dt));

            bool allowSprintPose = isSprinting && !isAimingFocus && _shootSprintSuppressTimer <= 0f;
            _sprintPoseBlend = Mathf.Lerp(_sprintPoseBlend, allowSprintPose ? 1f : 0f, ExpSmooth(9.5f, dt));
            float sprintPoseSmooth = EaseInOutCubic(_sprintPoseBlend);

            // 1. Bobbing chodu i sprintu: naturalna krzywa ósemkowa Lissajous + subtelny roll w rytm kroków
            float bobRate = walkBobFrequency * 0.5f * Mathf.Lerp(1.0f, 1.42f, _sprintBlend);
            if (_moveBlend > 0.02f)
            {
                float speedScale = playerController != null ? Mathf.Clamp(horizSpeed / 4.0f, 0.55f, 1.65f) : 1f;
                _bobPhase += dt * bobRate * speedScale;
            }
            _idlePhase += rawDt * 1.9f;

            float sinBob = Mathf.Sin(_bobPhase);
            float cosBob = Mathf.Cos(_bobPhase);
            float sin2Bob = Mathf.Sin(2f * _bobPhase);
            float cos2Bob = Mathf.Cos(2f * _bobPhase);

            // Krzywa ósemkowa Lissajous (płynna z wyczuwalnym dołkiem przy kontakcie stopy z ziemią)
            float bobAmpMult = Mathf.Lerp(1.0f, 1.65f, _sprintBlend) * _moveBlend * focusMotionScale;
            float lissajousX = cosBob * walkBobAmplitudeX * bobAmpMult;
            float lissajousY = (-Mathf.Abs(sinBob) * 0.55f + cos2Bob * 0.28f - sin2Bob * 0.14f + 0.34f) * walkBobAmplitudeY * 1.45f * bobAmpMult;
            float lissajousZ = sin2Bob * walkBobAmplitudeY * 0.35f * bobAmpMult;

            float idleWeight = (1f - _moveBlend) * (1f - _airBlend) * focusMotionScale;
            Vector3 idleOffset = new Vector3(
                Mathf.Cos(_idlePhase * 0.5f) * idleBreathAmplitude * 0.45f,
                Mathf.Sin(_idlePhase) * idleBreathAmplitude,
                0f
            ) * idleWeight;

            Vector3 bobPos = new Vector3(lissajousX, lissajousY, lissajousZ) + idleOffset;
            Vector3 bobRot = new Vector3(
                sin2Bob * Mathf.Lerp(0.75f, 2.2f, _sprintBlend) * _moveBlend * focusMotionScale + Mathf.Sin(_idlePhase) * 0.32f * idleWeight,
                cosBob * Mathf.Lerp(0.65f, 2.4f, _sprintBlend) * _moveBlend * focusMotionScale,
                -cosBob * Mathf.Lerp(1.35f, 3.6f, _sprintBlend) * _moveBlend * focusMotionScale
            );

            // 2. Pozycja biegowa (sprint): zróżnicowana dla karabinu, pistoletu i pałki
            Vector3 sprintRotTarget;
            Vector3 sprintExtraPos;
            if (isMelee)
            {
                // Pałka: mniejsze, naturalne pochylenie w biegu, zachowujące gotowość do ciosu
                sprintRotTarget = new Vector3(5.0f, -7.0f, 5.5f);
                sprintExtraPos = new Vector3(0.022f, 0.012f, -0.016f);
            }
            else if (isRifle)
            {
                // Karabin: wyraźne obniżenie i pochylenie lufy w poprzek klatki (low-ready)
                sprintRotTarget = new Vector3(9.5f, -18.5f, 13.5f);
                sprintExtraPos = new Vector3(0.070f, 0.028f, -0.045f);
            }
            else
            {
                // Pistolet: naturalne obniżenie i przechył w biegu
                sprintRotTarget = new Vector3(10.5f, -13.5f, 11.0f);
                sprintExtraPos = new Vector3(0.052f, 0.024f, -0.036f);
            }

            Vector3 sprintPos = sprintExtraPos * sprintPoseSmooth;
            Vector3 sprintRot = sprintRotTarget * sprintPoseSmooth;

            // 3. Celowanie / Skupienie (PPM): delikatne wycentrowanie broni bez zasłaniania celownika
            Vector3 focusPos = Vector3.zero;
            Vector3 focusRot = Vector3.zero;
            if (!isMelee && _focusBlend > 0.001f)
            {
                float f = EaseInOutCubic(_focusBlend);
                focusPos = (isRifle ? new Vector3(-0.040f, 0.014f, -0.018f) : new Vector3(-0.032f, 0.011f, -0.014f)) * f;
                focusRot = (isRifle ? new Vector3(-0.4f, -1.1f, -0.9f) : new Vector3(-0.3f, -0.9f, -0.7f)) * f;
            }

            // 4. Lot w powietrzu: płynne unoszenie przy spadaniu i opadanie przy wznoszeniu zależne od vel.y
            float airNorm = Mathf.Clamp(vel.y / 7.5f, -1f, 1f);
            Vector3 airPos = new Vector3(0f, -airNorm * 0.018f, -Mathf.Abs(airNorm) * 0.006f) * _airBlend * focusMotionScale;
            Vector3 airRot = new Vector3(airNorm * 3.2f, 0f, -airNorm * 1.4f) * _airBlend * focusMotionScale;

            // 5. Mouse Sway (bezwładność pozycji i rotacji pitch/yaw/roll) + delikatne pochylenie przy strafe
            Vector2 rawMouseDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            float mouseSmooth = ExpSmooth(Mathf.Max(4f, smoothSpeed * 1.6f), dt);
            _smoothedMouseDelta = Vector2.Lerp(_smoothedMouseDelta, rawMouseDelta, mouseSmooth);

            float swayScale = swayAmount * focusMotionScale;
            float maxPos = maxSwayOffset * focusMotionScale;
            Vector3 swayPos = new Vector3(
                Mathf.Clamp(-_smoothedMouseDelta.x * swayScale * 0.042f, -maxPos, maxPos),
                Mathf.Clamp(-_smoothedMouseDelta.y * swayScale * 0.038f, -maxPos * 0.85f, maxPos * 0.85f),
                0f
            );

            float strafeRatio = Mathf.Clamp(_smoothedLocalVel.x / 4.2f, -1f, 1f);
            float strafeRoll = -strafeRatio * 2.2f * (1f - _airBlend) * focusMotionScale;

            float rotGain = swayScale * 18f;
            Vector3 swayRot = new Vector3(
                Mathf.Clamp(_smoothedMouseDelta.y * rotGain * 0.62f, -2.8f, 2.8f),
                Mathf.Clamp(-_smoothedMouseDelta.x * rotGain * 0.72f, -3.2f, 3.2f),
                Mathf.Clamp(_smoothedMouseDelta.x * rotGain * 0.95f, -4.4f, 4.4f) + strafeRoll
            );

            // 6. Krok sprężyn 2. rzędu (pose + impact)
            Vector3 targetPos = bobPos + sprintPos + focusPos + airPos + swayPos;
            Vector3 targetRot = bobRot + sprintRot + focusRot + airRot + swayRot;

            Vector3 solvedPosePos = _posePosSpring.Step(targetPos, posePosStiffness, posePosDamping, dt);
            Vector3 solvedPoseRot = _poseRotSpring.Step(targetRot, poseRotStiffness, poseRotDamping, dt);
            Vector3 solvedImpactPos = _impactPosSpring.Step(Vector3.zero, impactPosStiffness, impactPosDamping, dt);
            Vector3 solvedImpactRot = _impactRotSpring.Step(Vector3.zero, impactRotStiffness, impactRotDamping, dt);

            Vector3 finalPosOffset = solvedPosePos + solvedImpactPos;
            Vector3 finalEuler = solvedPoseRot + solvedImpactRot;

            // Twarde bezpieczniki zakresu dla bazowego sway/bob
            finalEuler.x = Mathf.Clamp(finalEuler.x, -16f, 22f);
            finalEuler.y = Mathf.Clamp(finalEuler.y, -26f, 14f);
            finalEuler.z = Mathf.Clamp(finalEuler.z, -14f, 22f);
            finalPosOffset.x = Mathf.Clamp(finalPosOffset.x, -0.09f, 0.11f);
            finalPosOffset.y = Mathf.Clamp(finalPosOffset.y, -0.095f, 0.065f);
            finalPosOffset.z = Mathf.Clamp(finalPosOffset.z, -0.085f, 0.065f);

            // 7. Nakładka animacji wyciągania broni (equip/draw — zróżnicowana dla Pałki, Katany, Pistoletu i Karabinu)
            if (_equipTimer > 0f && _equipDuration > 0.01f)
            {
                float u = 1f - (_equipTimer / _equipDuration);
                EvaluateEquipDrawOffset(u, _equipWeaponId, out Vector3 eqPos, out Vector3 eqRot);
                finalPosOffset += eqPos;
                finalEuler += eqRot;
            }

            Quaternion finalRot = Quaternion.Euler(finalEuler);
            Vector3 pivotAnchoredPos = ArmShoulderPivot + (finalRot * -ArmShoulderPivot);

            viewModel.transform.localRotation = finalRot;
            viewModel.transform.localPosition = pivotAnchoredPos + finalPosOffset;
        }

        private void TriggerEquipDrawAnimation()
        {
            WeaponSlotData slot = hotbarController != null ? hotbarController.ActiveWeapon : null;
            if (slot == null)
                return;

            if (slot.slotType == HotbarSlotType.PrimaryWeapon)
            {
                _equipWeaponId = GunsmithWeaponId.Rifle;
                _equipDuration = 0.38f;
            }
            else if (slot.slotType == HotbarSlotType.SecondaryWeapon)
            {
                _equipWeaponId = GunsmithWeaponId.Pistol;
                _equipDuration = 0.26f;
            }
            else if (slot.slotType == HotbarSlotType.MeleeWeapon)
            {
                bool isKatana = hotbarController != null && hotbarController.IsKatanaSelected;
                _equipWeaponId = isKatana ? GunsmithWeaponId.Katana : GunsmithWeaponId.Bat;
                _equipDuration = isKatana ? 0.32f : 0.30f;
            }
            else
            {
                _equipTimer = 0f;
                return;
            }

            _equipTimer = _equipDuration;
        }

        private static void EvaluateEquipDrawOffset(float u, GunsmithWeaponId weaponId, out Vector3 pos, out Vector3 euler)
        {
            u = Mathf.Clamp01(u);
            float inv = 1f - EaseInOutCubic(u);
            float settlePulse = Mathf.Sin(u * Mathf.PI) * (1f - u);

            switch (weaponId)
            {
                case GunsmithWeaponId.Katana:
                    // Katana: zdecydowane skośne dobycie ostrza z lewego dołu do pozycji gotowości cięcia
                    pos = new Vector3(-0.14f * inv, -0.21f * inv, -0.07f * inv);
                    euler = new Vector3(22f * inv - 7f * settlePulse, -32f * inv + 6f * settlePulse, 26f * inv);
                    break;

                case GunsmithWeaponId.Pistol:
                    // Pistolet: szybkie dobycie w górę z lekkim przekrzywieniem i stabilizacją na linii celowania
                    pos = new Vector3(0.03f * inv, -0.20f * inv, -0.07f * inv);
                    euler = new Vector3(26f * inv - 4f * settlePulse, 6f * inv, -18f * inv);
                    break;

                case GunsmithWeaponId.Rifle:
                    // Karabin: uniesienie z wyczuwalną wagą lufy i ułożenie w barku
                    pos = new Vector3(-0.06f * inv, -0.24f * inv, -0.09f * inv);
                    euler = new Vector3(30f * inv + 4f * settlePulse, -16f * inv, 14f * inv);
                    break;

                default: // Bat
                    // Pałka: uniesienie z dołu z lekkim zamachem nadgarstka
                    pos = new Vector3(0.07f * inv, -0.22f * inv, -0.05f * inv);
                    euler = new Vector3(32f * inv - 6f * settlePulse, 10f * inv, -24f * inv + 5f * settlePulse);
                    break;
            }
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
    }
}
