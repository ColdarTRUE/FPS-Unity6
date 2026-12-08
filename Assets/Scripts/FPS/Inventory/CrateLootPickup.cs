using UnityEngine;

namespace FPS.Systems
{
    public enum CrateLootKind
    {
        FirearmWeapon = 0,
        Medkit = 1,
        Ammo = 2
    }

    /// <summary>
    /// Fizyczny przedmiot wypadający ze skrzyni z bronią (broń palna, apteczka lub amunicja).
    /// Wylatuje łukiem ze skrzyni, ląduje na podłożu areny, lekko się obraca i może zostać zebrany przez gracza.
    /// </summary>
    public class CrateLootPickup : MonoBehaviour
    {
        public CrateLootKind lootKind;
        public int weaponSlotIndex = -1;
        public string displayName = "Przedmiot";
        public AmmoType ammoType = AmmoType.Pistol;
        public int amount = 1;

        private Vector3 _velocity;
        private float _groundY;
        private bool _hasLanded;
        private bool _bouncedOnce;
        private float _canPickupAt;
        private float _landedTime;
        private Vector3 _restPosition;

        public bool CanBePickedUp => Time.time >= _canPickupAt;

        public void InitializeAndLaunch(
            CrateLootKind kind,
            string label,
            int slotIdx,
            AmmoType aType,
            int qty,
            Vector3 initialVelocity,
            float targetGroundY,
            float pickupGraceDelay = 0.55f)
        {
            lootKind = kind;
            displayName = label;
            weaponSlotIndex = slotIdx;
            ammoType = aType;
            amount = Mathf.Max(1, qty);
            _velocity = initialVelocity;
            _groundY = targetGroundY;
            _hasLanded = false;
            _bouncedOnce = false;
            _canPickupAt = Time.time + pickupGraceDelay;

            // Trigger collider do wykrywania przez PlayerInteractor
            SphereCollider col = GetComponent<SphereCollider>();
            if (col == null) col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.45f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!_hasLanded)
            {
                _velocity += Physics.gravity * dt;
                Vector3 nextPos = transform.position + _velocity * dt;

                if (nextPos.y <= _groundY)
                {
                    nextPos.y = _groundY;
                    if (!_bouncedOnce && Mathf.Abs(_velocity.y) > 1.2f)
                    {
                        _bouncedOnce = true;
                        _velocity.y = -_velocity.y * 0.28f;
                        _velocity.x *= 0.45f;
                        _velocity.z *= 0.45f;
                    }
                    else
                    {
                        _hasLanded = true;
                        _velocity = Vector3.zero;
                        _restPosition = nextPos;
                        _landedTime = Time.time;
                    }
                }

                transform.position = nextPos;
                transform.Rotate(0f, 160f * dt, 0f, Space.World);
            }
            else
            {
                // Delikatne unoszenie i obrót po wylądowaniu na ziemi
                float bob = Mathf.Sin((Time.time - _landedTime) * 3.0f) * 0.055f;
                transform.position = new Vector3(transform.position.x, _restPosition.y + bob, transform.position.z);
                transform.Rotate(0f, 65f * dt, 0f, Space.World);
            }
        }
    }
}
