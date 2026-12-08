using UnityEngine;
using UnityEngine.AI;

namespace FPS.Systems
{
    /// <summary>
    /// Lekka proceduralna animacja chodu i kołysania rąk dla modelu Low Poly Zombie
    /// podzielonego na segmenty: Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg.
    /// </summary>
    public class ZombieProceduralAnimator : MonoBehaviour
    {
        [Header("Parametry animacji chodu")]
        [SerializeField] private float walkCycleFrequency = 3.8f;
        [SerializeField] private float legSwingAngle = 28f;
        [SerializeField] private float armSwayAngle = 14f;
        [SerializeField] private float torsoRollAngle = 5.5f;
        [SerializeField] private float headBobAngle = 7f;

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
        private Quaternion _leftArmBaseRot;
        private Quaternion _rightArmBaseRot;
        private Quaternion _leftLegBaseRot;
        private Quaternion _rightLegBaseRot;

        private float _phase;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _zombie = GetComponent<ZombieEnemy>();
            _phase = Random.Range(0f, Mathf.PI * 2f);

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
                    case "Torso": _torso = t; _torsoBaseRot = t.localRotation; break;
                    case "LeftArm": _leftArm = t; _leftArmBaseRot = t.localRotation; break;
                    case "RightArm": _rightArm = t; _rightArmBaseRot = t.localRotation; break;
                    case "LeftLeg": _leftLeg = t; _leftLegBaseRot = t.localRotation; break;
                    case "RightLeg": _rightLeg = t; _rightLegBaseRot = t.localRotation; break;
                }
            }
        }

        private void Update()
        {
            if (_zombie != null && (_zombie.IsDead || _zombie.IsStunned))
                return;

            float speed = _agent != null && _agent.enabled ? _agent.velocity.magnitude : 0f;
            float moveWeight = Mathf.Clamp01(speed / 2.2f);
            float rate = walkCycleFrequency * Mathf.Lerp(0.45f, 1.35f, moveWeight);
            _phase += Time.deltaTime * rate;

            float sin = Mathf.Sin(_phase);
            float cos = Mathf.Cos(_phase);

            if (_leftLeg != null)
                _leftLeg.localRotation = _leftLegBaseRot * Quaternion.Euler(sin * legSwingAngle * moveWeight, 0f, 0f);

            if (_rightLeg != null)
                _rightLeg.localRotation = _rightLegBaseRot * Quaternion.Euler(-sin * legSwingAngle * moveWeight, 0f, 0f);

            if (_leftArm != null)
                _leftArm.localRotation = _leftArmBaseRot * Quaternion.Euler(-sin * armSwayAngle * Mathf.Max(0.3f, moveWeight), 0f, 0f);

            if (_rightArm != null)
                _rightArm.localRotation = _rightArmBaseRot * Quaternion.Euler(sin * armSwayAngle * Mathf.Max(0.3f, moveWeight), 0f, 0f);

            if (_torso != null)
                _torso.localRotation = _torsoBaseRot * Quaternion.Euler(0f, 0f, cos * torsoRollAngle * moveWeight);

            if (_head != null)
                _head.localRotation = _headBaseRot * Quaternion.Euler(cos * headBobAngle * 0.6f, sin * headBobAngle * 0.5f, 0f);
        }
    }
}
