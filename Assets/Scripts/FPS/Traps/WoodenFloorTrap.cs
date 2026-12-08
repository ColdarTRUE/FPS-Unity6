using System;
using System.Collections.Generic;
using FPS.Systems.UI;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Drewniana pułapka podłogowa (Low Poly).
    /// Co damageInterval (domyślnie 0.5 s) wykrywa wrogów w zasięgu BoxCollidera przez Physics.OverlapBox,
    /// zadaje obrażenia, wyświetla DamageNumberPopup, odtwarza dźwięk, spowalnia i lekko odrzuca zombie.
    /// Po wyczerpaniu wytrzymałości rozpada się z efektem drewnianych drzazg i dźwiękiem.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public class WoodenFloorTrap : MonoBehaviour, IInspectableTrap
    {
        [Header("Parametry obrażeń")]
        [Tooltip("Obrażenia zadawane pojedynczym impulsem (tickiem).")]
        [SerializeField] private float damagePerTick = 10f;

        [Tooltip("Co ile sekund pułapka zadaje obrażenia (domyślnie 0.5 s).")]
        [Min(0.05f)]
        [SerializeField] private float damageInterval = 0.5f;

        [Header("Wytrzymałość")]
        [Tooltip("Bazowa liczba użyć pułapki przed ulepszeniami (domyślnie 10).")]
        [Min(1)]
        [SerializeField] private int maxDamageHits = 10;

        [Header("Efekt spowolnienia przy ticku (bez odrzutu)")]
        [Range(0.1f, 1f)]
        [SerializeField] private float slowMultiplier = 0.45f;
        [SerializeField] private float slowDuration = 0.6f;
        [SerializeField] private float knockbackDistance = 0f;

        [Header("Zatrucie (odblokowywane przez ulepszenie dla NOWYCH pułapek)")]
        [SerializeField] private float poisonDamagePerTick = 0f;
        [SerializeField] private float poisonDuration = 4.0f;

        [Header("Dźwięk i efekt zniszczenia")]
        [SerializeField] private AudioSource trapAudioSource;
        public AudioClip trapHitClip;
        public AudioClip[] trapHitClipVariants;
        [Range(0f, 1f)]
        [SerializeField] private float hitSoundVolume = 0.75f;
        [SerializeField] private int breakSplinterCount = 6;

        [Header("Wizualizacja obrażeń (Damage Ticks)")]
        [SerializeField] private Color trapDamageNumberColor = new Color(1f, 0.45f, 0.15f, 1f);
        [SerializeField] private float damageNumberHeightOffset = 1.6f;

        private readonly HashSet<ZombieEnemy> _hitThisTick = new HashSet<ZombieEnemy>();
        private BoxCollider _boxCollider;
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
        }

        /// <summary>
        /// Aplikuje bonusy z Level Up wyłącznie do tej nowo postawionej instancji pułapki.
        /// </summary>
        public void ApplyUpgrades(int bonusHits, float bonusDamage, float bonusPoisonDamage = 0f, float newPoisonDuration = 4.0f)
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

            if (bonusPoisonDamage > 0f)
            {
                poisonDamagePerTick += bonusPoisonDamage;
                poisonDuration = Mathf.Max(1f, newPoisonDuration);
            }

            OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);
        }

        /// <summary>
        /// Aplikuje natychmiastowo przyrost ulepszeń do już postawionej na arenie pułapki podłogowej
        /// (proporcjonalnie zwiększając pozostałą wytrzymałość).
        /// </summary>
        public void ApplyLiveUpgradeDelta(int extraHits, float extraDamage, float extraPoisonDamage, float newPoisonDuration, float targetScaleMultiplier = -1f)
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

            if (extraPoisonDamage > 0f)
            {
                poisonDamagePerTick += extraPoisonDamage;
                poisonDuration = Mathf.Max(1f, newPoisonDuration);
            }

            if (targetScaleMultiplier > 0.99f)
                ApplyScaleMultiplier(targetScaleMultiplier);

            OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);
        }

        /// <summary>
        /// Skaluje fizyczny rozmiar oraz strefę rażenia pułapki podłogowej (X/Z) zgodnie z drzewkiem umiejętności.
        /// </summary>
        public void ApplyScaleMultiplier(float scaleMultiplier)
        {
            float clamped = Mathf.Clamp(scaleMultiplier, 1f, 2.5f);
            transform.localScale = new Vector3(clamped, 1f, clamped);
        }

        public string GetInspectText()
        {
            string baseText = $"<b>DREWNIANA PUŁAPKA</b>\nWytrzymałość: {_remainingHits} / {maxDamageHits}\nDMG: {Mathf.RoundToInt(damagePerTick)} / {damageInterval:0.##}s";
            if (poisonDamagePerTick > 0f)
                baseText += $"\n<color=#4CFF5E>Zatrucie: {Mathf.RoundToInt(poisonDamagePerTick)} / 0.5s</color>";
            return baseText;
        }

        private void Update()
        {
            if (_remainingHits <= 0)
                return;

            if (Time.time < _nextTickTime)
                return;

            bool hitAny = ApplyDamageTick();
            if (hitAny)
            {
                _nextTickTime = Time.time + damageInterval;
            }
        }

        private bool ApplyDamageTick()
        {
            if (_boxCollider == null)
                return false;

            Vector3 worldCenter = transform.TransformPoint(_boxCollider.center);
            Vector3 scaledSize = Vector3.Scale(_boxCollider.size, transform.lossyScale);
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(scaledSize.x) * 0.5f,
                Mathf.Max(0.45f, Mathf.Abs(scaledSize.y) * 0.5f),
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

                enemy.TakeDamage(damagePerTick);
                DamageNumberPopup.Spawn(
                    enemy.transform.position + Vector3.up * damageNumberHeightOffset,
                    damagePerTick,
                    trapDamageNumberColor
                );

                if (!enemy.IsDead)
                {
                    // Pułapka spowalnia zombie bez odrzucania ich do tyłu (Vector3.zero)
                    enemy.ApplyTrapImpact(slowMultiplier, slowDuration, Vector3.zero);

                    if (poisonDamagePerTick > 0f)
                    {
                        enemy.ApplyPoison(poisonDamagePerTick, poisonDuration);
                    }
                }

                dealtAnyDamage = true;
                _remainingHits--;
                OnDurabilityChanged?.Invoke(_remainingHits, maxDamageHits);

                if (_remainingHits <= 0)
                {
                    BreakTrap();
                    return true;
                }
            }

            AudioClip hitClip = PickRandomClip(trapHitClipVariants, trapHitClip);
            if (dealtAnyDamage && hitClip != null && trapAudioSource != null)
            {
                trapAudioSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                trapAudioSource.PlayOneShot(hitClip, hitSoundVolume);
            }

            return dealtAnyDamage;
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

        private void BreakTrap()
        {
            PlayDetachedBreakSound();
            SpawnBreakSplinters();
            OnTrapBroken?.Invoke();
            Destroy(gameObject);
        }

        private void PlayDetachedBreakSound()
        {
            if (trapHitClip == null)
                return;

            GameObject soundObj = new GameObject("TrapBreakSFX");
            soundObj.transform.position = transform.position;
            AudioSource src = soundObj.AddComponent<AudioSource>();
            src.clip = trapHitClip;
            src.volume = Mathf.Clamp01(hitSoundVolume * 1.15f);
            src.pitch = 0.65f;
            src.spatialBlend = 1f;
            src.minDistance = 2f;
            src.maxDistance = 20f;
            src.Play();
            Destroy(soundObj, trapHitClip.length / 0.65f + 0.1f);
        }

        private void SpawnBreakSplinters()
        {
            Renderer baseRenderer = GetComponentInChildren<Renderer>();
            Material woodMat = baseRenderer != null ? baseRenderer.sharedMaterial : null;

            int count = Mathf.Clamp(breakSplinterCount, 3, 12);
            for (int i = 0; i < count; i++)
            {
                GameObject splinter = GameObject.CreatePrimitive(PrimitiveType.Cube);
                splinter.name = "TrapSplinter";
                splinter.transform.position = transform.position + new Vector3(
                    UnityEngine.Random.Range(-0.45f, 0.45f),
                    0.15f,
                    UnityEngine.Random.Range(-0.45f, 0.45f)
                );
                splinter.transform.rotation = UnityEngine.Random.rotation;
                splinter.transform.localScale = new Vector3(
                    UnityEngine.Random.Range(0.18f, 0.38f),
                    0.05f,
                    UnityEngine.Random.Range(0.08f, 0.16f)
                );

                Collider col = splinter.GetComponent<Collider>();
                if (col != null) Destroy(col);

                if (woodMat != null)
                {
                    Renderer r = splinter.GetComponent<Renderer>();
                    if (r != null) r.sharedMaterial = woodMat;
                }

                Rigidbody rb = splinter.AddComponent<Rigidbody>();
                rb.mass = 0.25f;
                Vector3 burst = new Vector3(
                    UnityEngine.Random.Range(-1.8f, 1.8f),
                    UnityEngine.Random.Range(2.2f, 3.8f),
                    UnityEngine.Random.Range(-1.8f, 1.8f)
                );
                rb.AddForce(burst, ForceMode.Impulse);
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 6f, ForceMode.Impulse);

                Destroy(splinter, 0.75f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            BoxCollider bc = GetComponent<BoxCollider>();
            if (bc == null)
                return;

            Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(bc.center, bc.size);
        }
    }
}
