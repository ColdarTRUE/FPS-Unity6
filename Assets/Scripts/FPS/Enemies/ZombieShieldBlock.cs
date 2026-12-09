using UnityEngine;
using FPS.Systems.UI;

namespace FPS.Systems.Enemies
{
    /// <summary>
    /// Komponent tarczy balistycznej dla przeciwnika Shield Zombie (pojawia się od 5. fali).
    /// Zatrzymuje pociski/raycasty z broni palnej bez zadawania obrażeń zombie,
    /// generując czytelne iskry rykoszetu URP, błysk oraz metaliczny odgłos bloku.
    /// </summary>
    public class ZombieShieldBlock : MonoBehaviour
    {
        [Header("Efekt trafienia w tarczę")]
        public Color sparkColor = new Color(1.0f, 0.85f, 0.35f, 1f);
        public Color popupColor = new Color(0.65f, 0.82f, 1.0f, 1f);

        private ZombieEnemy _owner;
        private Collider _shieldCollider;
        private static AudioClip _cachedRicochetClip;

        public bool IsBlocking => _owner == null || !_owner.IsDead;

        private void Awake()
        {
            _owner = GetComponentInParent<ZombieEnemy>();
            _shieldCollider = GetComponent<Collider>();
        }

        private void Update()
        {
            if (_owner != null && _owner.IsDead && _shieldCollider != null && _shieldCollider.enabled)
            {
                _shieldCollider.enabled = false;
            }
        }

        public void OnBulletBlocked(Vector3 hitPoint, Vector3 hitNormal)
        {
            SpawnMetallicSparks(hitPoint, hitNormal, sparkColor);
            PlayMetallicRicochet(hitPoint, 0.65f);
            DamageNumberPopup.SpawnLabel(hitPoint + Vector3.up * 0.22f, "BLOK!", popupColor, 1.05f);
        }

        public static void SpawnMetallicSparks(Vector3 pos, Vector3 normal, Color color)
        {
            GameObject fx = new GameObject("MetallicRicochetSparks");
            fx.transform.position = pos + normal * 0.04f;
            fx.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.up);

            ParticleSystem ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = color;
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.05f;

            ParticleSystemRenderer psr = fx.GetComponent<ParticleSystemRenderer>();
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpUnlit == null) urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpUnlit != null)
            {
                Material mat = new Material(urpUnlit);
                mat.SetColor("_BaseColor", color);
                psr.sharedMaterial = mat;
            }

            // Krótki punktowy błysk iskier
            Light flash = fx.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = color;
            flash.intensity = 3.2f;
            flash.range = 3.2f;
            flash.shadows = LightShadows.None;

            ps.Play();
            Destroy(fx, 0.55f);
        }

        public static void PlayMetallicRicochet(Vector3 pos, float volume = 0.6f)
        {
            if (_cachedRicochetClip == null)
                _cachedRicochetClip = BuildMetallicPingClip();

            if (_cachedRicochetClip != null)
                AudioSource.PlayClipAtPoint(_cachedRicochetClip, pos, volume);
        }

        private static AudioClip BuildMetallicPingClip()
        {
            const int sampleRate = 22050;
            const int len = (int)(sampleRate * 0.14f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 28f);
                // Metaliczny szczęk / rykoszet (nieharmoniczne alikwoty + krótki transjent)
                float s = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 2380f * t) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * 3610f * t) * 0.20f;
                data[i] = Mathf.Clamp(s * env, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("ProceduralMetallicBlock", len, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
