using UnityEngine;
using UnityEngine.AI;

namespace FPS.Systems
{
    /// <summary>
    /// Lekka proceduralna animacja chodu, ataku wręcz (zamach ramion i pochylenie tułowia)
    /// oraz pęcznienia/drgania przed wybuchem (Exploder) dla modeli Low Poly Zombie.
    /// </summary>
    public class ZombieProceduralAnimator : MonoBehaviour
    {
        [Header("Parametry animacji chodu")]
        [SerializeField] private float walkCycleFrequency = 3.8f;
        [SerializeField] private float legSwingAngle = 28f;
        [SerializeField] private float armSwayAngle = 14f;
        [SerializeField] private float torsoRollAngle = 5.5f;
        [SerializeField] private float headBobAngle = 7f;

        [Header("Parametry animacji ataku")]
        [SerializeField] private float attackDuration = 0.38f;

        private NavMeshAgent _agent;
        private ZombieEnemy _zombie;

        private Transform _head;
        private Transform _torso;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _leftLeg;
        private Transform _rightLeg;

        private Quaternion _headBaseRot;
        private Quaternion _torsoBaseRot;
        private Vector3 _torsoBaseScale = Vector3.one;
        private Vector3 _torsoBasePos;
        private Quaternion _leftArmBaseRot;
        private Quaternion _rightArmBaseRot;
        private Quaternion _leftLegBaseRot;
        private Quaternion _rightLegBaseRot;

        private float _phase;
        private float _headSeed;
        private float _attackTimer;
        private float _fuseProgress;
        private Transform _playerTarget;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _zombie = GetComponent<ZombieEnemy>();
            _phase = Random.Range(0f, Mathf.PI * 2f);
            _headSeed = Random.Range(0f, 100f);

            PlayerStats ps = FindAnyObjectByType<PlayerStats>();
            if (ps != null) _playerTarget = ps.transform;

            BindLimbs();
        }

        private void BindLimbs()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform) continue;
                switch (t.name)
                {
                    case "Head": _head = t; _headBaseRot = t.localRotation; break;
                    case "Torso":
                        _torso = t;
                        _torsoBaseRot = t.localRotation;
                        _torsoBaseScale = t.localScale;
                        _torsoBasePos = t.localPosition;
                        break;
                    case "LeftArm": _leftArm = t; _leftArmBaseRot = t.localRotation; break;
                    case "RightArm": _rightArm = t; _rightArmBaseRot = t.localRotation; break;
                    case "LeftLeg": _leftLeg = t; _leftLegBaseRot = t.localRotation; break;
                    case "RightLeg": _rightLeg = t; _rightLegBaseRot = t.localRotation; break;
                }
            }
        }

        /// <summary>
        /// Wyzwala wyraźną animację zamachu ramion i pochylenia tułowia przy ataku wręcz.
        /// </summary>
        public void TriggerAttackAnimation()
        {
            _attackTimer = Mathf.Max(0.15f, attackDuration);
        }

        /// <summary>
        /// Ustawia postęp zapalnika Explodera (0..1): pęcznienie tułowia i szybkie drganie przed detonacją.
        /// </summary>
        public void SetExploderFuseProgress(float progress)
        {
            _fuseProgress = Mathf.Clamp01(progress);
        }

        private void Update()
        {
            if (_zombie != null && (_zombie.IsDead || _zombie.IsStunned))
                return;

            // 1. Pęcznienie i drganie Explodera tuż przed wybuchem
            if (_fuseProgress > 0.001f && _torso != null && _torso.IsChildOf(transform))
            {
                float pulse = 1f + _fuseProgress * 0.36f + Mathf.Sin(Time.time * 38f) * 0.06f * _fuseProgress;
                _torso.localScale = _torsoBaseScale * pulse;
                _torso.localPosition = _torsoBasePos + Random.insideUnitSphere * (0.045f * _fuseProgress);

                if (_leftArm != null && _leftArm.IsChildOf(transform))
                    _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(-45f * _fuseProgress, 0f, -22f * _fuseProgress);
                if (_rightArm != null && _rightArm.IsChildOf(transform))
                    _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(-45f * _fuseProgress, 0f, 22f * _fuseProgress);
                return;
            }

            // 2. Animacja chodu nóg
            float speed = _agent != null && _agent.enabled ? _agent.velocity.magnitude : 0f;
            float moveWeight = Mathf.Clamp01(speed / 2.2f);
            float rate = walkCycleFrequency * Mathf.Lerp(0.45f, 1.35f, moveWeight);
            _phase += Time.deltaTime * rate;

            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);

            if (_leftLeg != null && _leftLeg.IsChildOf(transform))
                _leftLeg.localRotation = _leftLegBaseRot * Quaternion.Euler(sin * legSwingAngle * moveWeight, 0f, 0f);

            if (_rightLeg != null && _rightLeg.IsChildOf(transform))
                _rightLeg.localRotation = _rightLegBaseRot * Quaternion.Euler(-sin * legSwingAngle * moveWeight, 0f, 0f);

            // 3. Animacja ataku wręcz (priorytet nad kołysaniem rąk i tułowia)
            if (_attackTimer > 0f)
            {
                _attackTimer = Mathf.Max(0f, _attackTimer - Time.deltaTime);
                float u = 1f - (_attackTimer / Mathf.Max(0.15f, attackDuration));
                // 0..0.35 = zamach w górę, 0.35..0.70 = mocne uderzenie w przód, 0.70..1 = powrót
                float armPitch;
                float torsoPitch;
                if (u < 0.35f)
                {
                    float k = u / 0.35f;
                    armPitch = Mathf.Lerp(0f, -65f, k);
                    torsoPitch = Mathf.Lerp(0f, -10f, k);
                }
                else if (u < 0.70f)
                {
                    float k = (u - 0.35f) / 0.35f;
                    armPitch = Mathf.Lerp(-65f, 48f, k);
                    torsoPitch = Mathf.Lerp(-10f, 24f, k);
                }
                else
                {
                    float k = (u - 0.70f) / 0.30f;
                    armPitch = Mathf.Lerp(48f, 0f, k);
                    torsoPitch = Mathf.Lerp(24f, 0f, k);
                }

                if (_leftArm != null && _leftArm.IsChildOf(transform))
                    _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(armPitch, 0f, 0f);
                if (_rightArm != null && _rightArm.IsChildOf(transform))
                    _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(armPitch * 0.92f, 0f, 0f);
                if (_torso != null && _torso.IsChildOf(transform))
                    _torso.localRotation = _torsoBaseRot * Quaternion.Euler(torsoPitch, 0f, 0f);
                UpdateNaturalHeadMovement(Time.deltaTime, moveWeight, sin, cos, isAttacking: true);
                return;
            }

            if (_leftArm != null && _leftArm.IsChildOf(transform))
                _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(-sin * armSwayAngle * Mathf.Max(0.3f, moveWeight), 0f, 0f);

            if (_rightArm != null && _rightArm.IsChildOf(transform))
                _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(sin * armSwayAngle * Mathf.Max(0.3f, moveWeight), 0f, 0f);

            if (_torso != null && _torso.IsChildOf(transform))
                _torso.localRotation = _torsoBaseRot * Quaternion.Euler(0f, 0f, cos * torsoRollAngle * moveWeight);

            UpdateNaturalHeadMovement(Time.deltaTime, moveWeight, sin, cos, isAttacking: false);
        }

        private void UpdateNaturalHeadMovement(float dt, float moveWeight, float gaitSin, float gaitCos, bool isAttacking)
        {
            if (_head == null || !_head.IsChildOf(transform))
                return;

            float t = Time.time + _headSeed;

            // Organiczne kołysanie, przechylanie i rozglądanie (brak sztywnego karku)
            float idleScanYaw = Mathf.Sin(t * 0.85f) * 16f + Mathf.Sin(t * 1.95f) * 6f;
            float eerieRoll = Mathf.Sin(t * 1.25f) * 9.5f + gaitCos * 4.5f * moveWeight;
            float gaitPitch = gaitCos * headBobAngle * 0.75f * Mathf.Max(0.35f, moveWeight) + Mathf.Sin(t * 1.4f) * 3.5f;

            float targetYaw = idleScanYaw;
            float targetPitch = gaitPitch;

            // Płynne śledzenie gracza głową podczas pościgu
            if (_playerTarget != null)
            {
                Vector3 toPlayer = (_playerTarget.position + Vector3.up * 1.45f) - _head.position;
                float dist = toPlayer.magnitude;
                if (dist > 0.35f && dist < 24f)
                {
                    Vector3 localDir = transform.InverseTransformDirection(toPlayer / dist);
                    float lookYaw = Mathf.Atan2(localDir.x, Mathf.Max(0.1f, localDir.z)) * Mathf.Rad2Deg;
                    float lookPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.7f, 0.7f)) * Mathf.Rad2Deg;

                    float trackWeight = Mathf.Clamp01(1f - (dist - 12f) / 12f);
                    targetYaw = Mathf.Lerp(idleScanYaw, Mathf.Clamp(lookYaw, -32f, 32f) + gaitSin * 5.5f, trackWeight);
                    targetPitch = Mathf.Lerp(gaitPitch, Mathf.Clamp(lookPitch, -18f, 18f) + gaitPitch * 0.55f, trackWeight);
                }
            }

            if (isAttacking)
            {
                targetPitch += 10f;
                eerieRoll *= 0.5f;
            }

            Quaternion desired = _headBaseRot * Quaternion.Euler(
                Mathf.Clamp(targetPitch, -24f, 26f),
                Mathf.Clamp(targetYaw, -36f, 36f),
                Mathf.Clamp(eerieRoll, -15f, 15f)
            );

            float smooth = 1f - Mathf.Exp(-7.5f * Mathf.Min(dt, 0.05f));
            _head.localRotation = Quaternion.Slerp(_head.localRotation, desired, smooth);
        }
    }
}
