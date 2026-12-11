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
        public GunsmithWeaponId gunsmithWeaponId = GunsmithWeaponId.Pistol;
        public RoguelikeWeaponInstance roguelikeWeapon;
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
        private Light _lootGlowLight;
        private Transform _groundHalo;
        private float _baseLightIntensity;

        public bool CanBePickedUp => Time.time >= _canPickupAt;

        public void InitializeAndLaunch(
            CrateLootKind kind,
            string label,
            int slotIdx,
            AmmoType aType,
            int qty,
            Vector3 initialVelocity,
            float targetGroundY,
            float pickupGraceDelay = 0.55f,
            GunsmithWeaponId weaponId = GunsmithWeaponId.Pistol,
            RoguelikeWeaponInstance roguelikeInst = null)
        {
            lootKind = kind;
            displayName = label;
            weaponSlotIndex = slotIdx;
            gunsmithWeaponId = weaponId;
            roguelikeWeapon = roguelikeInst;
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

            CreateSubtleLootBeacon(kind);
        }

        private void CreateSubtleLootBeacon(CrateLootKind kind)
        {
            Color beaconColor = roguelikeWeapon != null
                ? RoguelikeWeaponInstance.GetRarityColor(roguelikeWeapon.rarity)
                : (kind == CrateLootKind.FirearmWeapon
                    ? new Color(1.00f, 0.80f, 0.24f, 1f)
                    : (kind == CrateLootKind.Medkit
                        ? new Color(0.24f, 0.94f, 0.48f, 1f)
                        : new Color(1.00f, 0.64f, 0.20f, 1f)));

            // Subtelne światło punktowe — czytelność dropu podczas pomarańczowego zachodu i nocy
            GameObject lightObj = new GameObject("LootGlowLight");
            lightObj.transform.SetParent(transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            _lootGlowLight = lightObj.AddComponent<Light>();
            _lootGlowLight.type = LightType.Point;
            _lootGlowLight.color = beaconColor;
            _lootGlowLight.range = 2.6f;
            _baseLightIntensity = kind == CrateLootKind.FirearmWeapon ? 1.8f : 1.35f;
            _lootGlowLight.intensity = _baseLightIntensity;

            // Delikatny, płaski pierścień/poświata pod pickupem na podłodze
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            halo.name = "LootGroundHalo";
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(transform, false);
            halo.transform.localPosition = new Vector3(0f, -0.14f, 0f);
            halo.transform.localScale = new Vector3(0.46f, 0.004f, 0.46f);
            Renderer r = halo.GetComponent<Renderer>();
            if (r != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    Material mat = new Material(sh);
                    Color c = new Color(beaconColor.r, beaconColor.g, beaconColor.b, 0.55f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                    else mat.color = c;
                    r.sharedMaterial = mat;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            _groundHalo = halo.transform;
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
                // Delikatne unoszenie, obrót oraz pulsowanie poświaty po wylądowaniu na ziemi
                float tSince = Time.time - _landedTime;
                float bob = Mathf.Sin(tSince * 3.0f) * 0.055f;
                transform.position = new Vector3(transform.position.x, _restPosition.y + bob, transform.position.z);
                transform.Rotate(0f, 65f * dt, 0f, Space.World);

                float pulse = 0.85f + 0.15f * Mathf.Sin(tSince * 4.2f);
                float nightBoost = Mathf.Lerp(1f, 1.55f, ArenaDayNightCycle.CurrentNightFactor);
                if (_lootGlowLight != null)
                    _lootGlowLight.intensity = _baseLightIntensity * pulse * nightBoost;
                if (_groundHalo != null)
                {
                    float s = 0.44f + 0.06f * pulse;
                    _groundHalo.localScale = new Vector3(s, 0.004f, s);
                    _groundHalo.position = new Vector3(transform.position.x, _groundY - 0.14f, transform.position.z);
                }
            }
        }
    }
}
