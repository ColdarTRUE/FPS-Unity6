using System;
using System.Collections;
using System.Collections.Generic;
using FPS.Systems.UI;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Pułapka ścienna prądowa (Low Poly).
    /// Montowana na pionowych ścianach (+Z skierowane na zewnątrz ściany).
    /// Cyklicznie razi prądem zombie w zasięgu strefy przed ścianą, wyświetla niebieskie DamageNumberPopup
    /// oraz krótki łuk elektryczny (LineRenderer).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public class ElectricWallTrap : MonoBehaviour, IInspectableTrap
    {
        [Header("Parametry obrażeń prądowych")]
        [SerializeField] private float damagePerTick = 12f;
        [Min(0.05f)]
        [SerializeField] private float damageInterval = 0.6f;

        [Header("Wytrzymałość")]
        [Min(1)]
        [SerializeField] private int maxDamageHits = 10;

        [Header("Wizualizacja prądu i dźwięk")]
        [SerializeField] private Color electricDamageColor = new Color(0.25f, 0.85f, 1f, 1f);
        [SerializeField] private Material electricArcMaterial;
        [SerializeField] private float damageNumberHeightOffset = 1.65f;
        [SerializeField] private float arcDuration = 0.12f;
        [SerializeField] private AudioSource trapAudioSource;
        public AudioClip electricZapClip;
        public AudioClip[] electricZapClipVariants;
        [Range(0f, 1f)]
        [SerializeField] private float zapVolume = 0.65f;

        private readonly HashSet<ZombieEnemy> _hitThisTick = new HashSet<ZombieEnemy>();
        private BoxCollider _boxCollider;
        private Material _runtimeArcMaterial;
        private int _remainingHits;
        private float _nextTickTime;

        public float DamagePerTick => damagePerTick;
        public float DamageInterval => damageInterval;
        public int RemainingHits => _remainingHits;
        public int MaxDamageHits => maxDamageHits;

        public event Action<int, int> OnDurabilityChanged;
        public event Action OnTrapBroken;

        private void Awake()
        {
            _remainingHits = maxDamageHits;

            _boxCollider = GetComponent<BoxCollider>();
            if (_boxCollider != null)
            {
                _boxCollider.isTrigger = true;
            }

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            if (trapAudioSource == null)
                trapAudioSource = GetComponent<AudioSource>();

            if (trapAudioSource == null)
            {
                trapAudioSource = gameObject.AddComponent<AudioSource>();
                trapAudioSource.playOnAwake = false;
                trapAudioSource.spatialBlend = 1f;
                trapAudioSource.minDistance = 2f;
                trapAudioSource.maxDistance = 18f;
            }

            if (electricArcMaterial == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Lit");

                if (sh != null)
                {
                    _runtimeArcMaterial = new Material(sh);
                    if (_runtimeArcMaterial.HasProperty("_BaseColor"))
                        _runtimeArcMaterial.SetColor("_BaseColor", electricDamageColor);
                    else if (_runtimeArcMaterial.HasProperty("_Color"))
                        _runtimeArcMaterial.SetColor("_Color", electricDamageColor);
                }
                else
                {
                    // Bezpieczny fallback do istniejącego materiału URP z modelu pułapki — nigdy różowy błąd shadera
                    Renderer fallbackRenderer = GetComponentInChildren<Renderer>();
                    if (fallbackRenderer != null)
                        electricArcMaterial = fallbackRenderer.sharedMaterial;
                }
            }
        }

        private void OnDestroy()
        {
            if (_runtimeArcMaterial != null)
                Destroy(_runtimeArcMaterial);
        }

        private Material GetSafeArcMaterial()
        {
            return electricArcMaterial != null ? electricArcMaterial : _runtimeArcMaterial;
        }

        /// <summary>
        /// Aplikuje bonusy z Level Up i drzewka do nowo postawionej pułapki prądowej.
        /// </summary>
        public void ApplyUpgrades(int bonusHits, float bonusDamage)
        {
            if (bonusHits > 0)
            {
                maxDamageHits += bonusHits;
                _remainingHits = maxDamageHits;
            }

            if (bonusDamage > 0f)
            {
                damagePerTick += bonusDamage;
            }

            OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);
        }

        /// <summary>
        /// Aplikuje natychmiastowo przyrost ulepszeń do już postawionej na arenie pułapki prądowej
        /// (proporcjonalnie zwiększając pozostałą wytrzymałość).
        /// </summary>
        public void ApplyLiveUpgradeDelta(int extraHits, float extraDamage)
        {
            if (extraHits > 0)
            {
                float prevRatio = maxDamageHits > 0 ? Mathf.Clamp01((float)_remainingHits / maxDamageHits) : 1f;
                maxDamageHits += extraHits;
                int scaledRemaining = Mathf.RoundToInt(maxDamageHits * prevRatio);
                _remainingHits = Mathf.Clamp(Mathf.Max(_remainingHits, scaledRemaining), 1, maxDamageHits);
            }

            if (extraDamage > 0f)
                damagePerTick += extraDamage;

            OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);
        }

        public string GetInspectText()
        {
            return $"<b>PUŁAPKA PRĄDOWA</b>\nWytrzymałość: {_remainingHits} / {maxDamageHits}\nDMG: {Mathf.RoundToInt(damagePerTick)} / {damageInterval:0.##}s";
        }

        private void Update()
        {
            if (_remainingHits <= 0)
                return;

            if (Time.time < _nextTickTime)
                return;

            bool hitAny = ApplyElectricTick();
            if (hitAny)
            {
                _nextTickTime = Time.time + damageInterval;
            }
        }

        private bool ApplyElectricTick()
        {
            if (_boxCollider == null)
                return false;

            Vector3 worldCenter = transform.TransformPoint(_boxCollider.center);
            Vector3 scaledSize = Vector3.Scale(_boxCollider.size, transform.lossyScale);
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(scaledSize.x) * 0.5f,
                Mathf.Abs(scaledSize.y) * 0.5f,
                Mathf.Abs(scaledSize.z) * 0.5f
            );

            Collider[] overlaps = Physics.OverlapBox(
                worldCenter,
                halfExtents,
                transform.rotation,
                ~0,
                QueryTriggerInteraction.Collide
            );

            if (overlaps == null || overlaps.Length == 0)
                return false;

            _hitThisTick.Clear();
            bool dealtAnyDamage = false;

            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider col = overlaps[i];
                if (col == null || col.transform.IsChildOf(transform))
                    continue;

                ZombieEnemy enemy = col.GetComponentInParent<ZombieEnemy>();
                if (enemy == null || enemy.IsDead || !_hitThisTick.Add(enemy))
                    continue;

                // Synergia: Zamrożony zombie trafiony prądem otrzymuje bonusowy szok krytyczny (+20 DMG)
                bool frozenSynergy = enemy.IsFrozen;
                float totalDamage = frozenSynergy ? damagePerTick + 20f : damagePerTick;
                enemy.TakeDamage(totalDamage);

                if (frozenSynergy)
                {
                    DamageNumberPopup.SpawnLabel(
                        enemy.transform.position + Vector3.up * (damageNumberHeightOffset + 0.2f),
                        $"{Mathf.RoundToInt(totalDamage)}! SZOK",
                        new Color(0.65f, 0.95f, 1f, 1f),
                        1.35f
                    );
                }
                else
                {
                    DamageNumberPopup.Spawn(
                        enemy.transform.position + Vector3.up * damageNumberHeightOffset,
                        totalDamage,
                        electricDamageColor
                    );
                }

                SpawnElectricArc(transform.position + transform.forward * 0.15f, enemy.transform.position + Vector3.up * 1.0f);
                SpawnElectricFlashLight(transform.position + transform.forward * 0.35f + Vector3.up * 0.35f);

                dealtAnyDamage = true;
                _remainingHits--;
                OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);

                if (_remainingHits <= 0)
                {
                    BreakTrap();
                    return true;
                }
            }

            AudioClip zapClip = PickRandomClip(electricZapClipVariants, electricZapClip);
            if (dealtAnyDamage && zapClip != null && trapAudioSource != null)
            {
                trapAudioSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                trapAudioSource.PlayOneShot(zapClip, zapVolume);
            }

            return dealtAnyDamage;
        }

        private static void SpawnElectricFlashLight(Vector3 worldPos)
        {
            GameObject flashObj = new GameObject("ElectricTrap_NightFlash");
            flashObj.transform.position = worldPos;
            Light l = flashObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.28f, 0.85f, 1f, 1f);
            float night = ArenaDayNightCycle.CurrentNightFactor;
            l.intensity = Mathf.Lerp(2.2f, 6.8f, night);
            l.range = Mathf.Lerp(4.0f, 8.0f, night);
            Destroy(flashObj, 0.14f);
        }

        private static AudioClip PickRandomClip(AudioClip[] variants, AudioClip fallback)
        {
            if (variants != null && variants.Length > 0)
            {
                int idx = UnityEngine.Random.Range(0, variants.Length);
                if (variants[idx] != null)
                    return variants[idx];
            }
            return fallback;
        }

        private void SpawnElectricArc(Vector3 start, Vector3 end)
        {
            Material mat = GetSafeArcMaterial();
            if (mat == null)
                return;

            GameObject arcObj = new GameObject("ElectricArcVFX");
            LineRenderer lr = arcObj.AddComponent<LineRenderer>();
            lr.positionCount = 4;
            lr.useWorldSpace = true;
            lr.startWidth = 0.055f;
            lr.endWidth = 0.025f;
            lr.startColor = electricDamageColor;
            lr.endColor = Color.white;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            Vector3 mid1 = Vector3.Lerp(start, end, 0.33f) + UnityEngine.Random.insideUnitSphere * 0.18f;
            Vector3 mid2 = Vector3.Lerp(start, end, 0.66f) + UnityEngine.Random.insideUnitSphere * 0.18f;
            lr.SetPosition(0, start);
            lr.SetPosition(1, mid1);
            lr.SetPosition(2, mid2);
            lr.SetPosition(3, end);

            // Bezwarunkowe zniszczenie obiektu po arcDuration — nigdy nie zostaje na scenie nawet po zniszczeniu pułapki
            Destroy(arcObj, Mathf.Max(0.05f, arcDuration));
        }

        private void BreakTrap()
        {
            SpawnBreakSparks();
            OnTrapBroken?.Invoke();
            Destroy(gameObject);
        }

        private void SpawnBreakSparks()
        {
            Material mat = GetSafeArcMaterial();
            for (int i = 0; i < 6; i++)
            {
                GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spark.name = "ElectricSpark";
                spark.transform.position = transform.position + transform.forward * 0.15f;
                spark.transform.localScale = Vector3.one * 0.09f;

                Collider c = spark.GetComponent<Collider>();
                if (c != null) Destroy(c);

                Renderer r = spark.GetComponent<Renderer>();
                if (r != null && mat != null) r.sharedMaterial = mat;

                Rigidbody rb = spark.AddComponent<Rigidbody>();
                rb.mass = 0.15f;
                Vector3 dir = transform.forward * UnityEngine.Random.Range(1.5f, 3.0f) + UnityEngine.Random.insideUnitSphere * 1.4f;
                rb.AddForce(dir, ForceMode.Impulse);
                Destroy(spark, 0.55f);
            }
        }
    }
}
