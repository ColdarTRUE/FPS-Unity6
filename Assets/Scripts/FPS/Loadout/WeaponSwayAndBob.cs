using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Systems
{
    /// <summary>
    /// Subtelne kołysanie broni (walk bob + mouse sway) aplikowane do aktualnego modelu broni
    /// w WeaponHolder, bez zakłócania odrzutu na samym WeaponHolder w WeaponController.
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

        [Header("Referencje (auto-wyszukiwane jeśli puste)")]
        [SerializeField] private WeaponHotbarController hotbarController;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private StarterAssetsInputs starterInputs;

        private float _bobTimer;
        private Vector3 _currentOffset;

        private void Awake()
        {
            if (hotbarController == null) hotbarController = FindAnyObjectByType<WeaponHotbarController>();
            if (weaponController == null) weaponController = FindAnyObjectByType<WeaponController>();
            if (starterInputs == null) starterInputs = FindAnyObjectByType<StarterAssetsInputs>();
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || hotbarController == null || hotbarController.IsInventoryMenuOpen)
                return;

            GameObject viewModel = hotbarController.CurrentViewModel;
            if (viewModel == null)
                return;

            // Podczas przeładowania lub zamachu pałką nie nadpisujemy animacji modelu broni
            if (weaponController != null && (weaponController.IsReloading || weaponController.IsMeleeSwinging))
            {
                _currentOffset = Vector3.Lerp(_currentOffset, Vector3.zero, Time.deltaTime * 14f);
                return;
            }

            bool isMoving = starterInputs != null && starterInputs.move.sqrMagnitude > 0.02f;
            float speedMult = (starterInputs != null && starterInputs.sprint) ? 1.35f : 1.0f;

            Vector3 bobOffset;
            if (isMoving)
            {
                _bobTimer += Time.deltaTime * walkBobFrequency * speedMult;
                bobOffset = new Vector3(
                    Mathf.Cos(_bobTimer * 0.5f) * walkBobAmplitudeX,
                    Mathf.Sin(_bobTimer) * walkBobAmplitudeY,
                    0f
                );
            }
            else
            {
                _bobTimer += Time.deltaTime * 1.8f;
                bobOffset = new Vector3(0f, Mathf.Sin(_bobTimer) * idleBreathAmplitude, 0f);
            }

            Vector3 swayOffset = Vector3.zero;
            if (Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                float sx = Mathf.Clamp(-delta.x * swayAmount * 0.05f, -maxSwayOffset, maxSwayOffset);
                float sy = Mathf.Clamp(-delta.y * swayAmount * 0.05f, -maxSwayOffset, maxSwayOffset);
                swayOffset = new Vector3(sx, sy, 0f);
            }

            _currentOffset = Vector3.Lerp(_currentOffset, bobOffset + swayOffset, Time.deltaTime * smoothSpeed);
            viewModel.transform.localPosition = _currentOffset;
        }
    }
}
