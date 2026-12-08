using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje efekty trafień na zombie (zarówno z pałki, jak i z broni palnej):
    /// - lekkie wgniecenia mesha w miejscu trafienia (z bezpiecznym limitem odkształcenia),
    /// - odrywanie kończyn (Head, LeftArm, RightArm, LeftLeg, RightLeg) z fizyką Rigidbody i auto-czyszczeniem,
    /// - bryzgi cząsteczkowe krwi (ParticleSystem URP) oraz pulowane plamy krwi na podłożu (limit 24 obiektów).
    /// </summary>
    public class ZombieImpactAndGore : MonoBehaviour
    {
        [Header("Wgniecenia mesha")]
        [SerializeField] private float maxCumulativeDent = 0.055f;

        [Header("Odrywanie kończyn")]
        [SerializeField] private float detachedLimbLifetime = 5.5f;

        // Statyczny, współdzielony pool plam krwi i materiałów URP (zero wycieków i puchnięcia hierarchii)
        private const int MaxBloodDecals = 24;
        private const float BloodDecalLifetime = 18f;

        private struct PooledBloodDecal
        {
            public GameObject obj;
            public float expireAt;
        }

        private static Transform s_bloodPoolRoot;
        private static readonly List<PooledBloodDecal> s_bloodDecals = new List<PooledBloodDecal>();
        private static int s_bloodWriteIndex;
        private static Material s_bloodParticleMat;
        private static Material s_bloodDecalMat;

        private readonly Dictionary<MeshFilter, Mesh> _clonedMeshes = new Dictionary<MeshFilter, Mesh>();
        private readonly Dictionary<MeshFilter, Vector3[]> _originalVertices = new Dictionary<MeshFilter, Vector3[]>();
        private readonly HashSet<string> _detachedLimbs = new HashSet<string>();

        private static void EnsureSharedBloodResources()
        {
            if (s_bloodPoolRoot == null)
            {
                GameObject root = new GameObject("BloodDecalsPool");
                s_bloodPoolRoot = root.transform;
            }

            if (s_bloodParticleMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    s_bloodParticleMat = new Material(sh);
                    Color c = new Color(0.58f, 0.04f, 0.04f, 1f);
                    if (s_bloodParticleMat.HasProperty("_BaseColor")) s_bloodParticleMat.SetColor("_BaseColor", c);
                    else s_bloodParticleMat.color = c;
                }
            }

            if (s_bloodDecalMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    s_bloodDecalMat = new Material(sh);
                    Color c = new Color(0.36f, 0.02f, 0.02f, 0.92f);
                    if (s_bloodDecalMat.HasProperty("_BaseColor")) s_bloodDecalMat.SetColor("_BaseColor", c);
                    else s_bloodDecalMat.color = c;
                }
            }
        }

        private void Update()
        {
            // Wygaszanie starych plam krwi
            if (s_bloodDecals.Count == 0) return;
            float now = Time.time;
            for (int i = 0; i < s_bloodDecals.Count; i++)
            {
                PooledBloodDecal d = s_bloodDecals[i];
                if (d.obj != null && d.obj.activeSelf && now >= d.expireAt)
                    d.obj.SetActive(false);
            }
        }

        public void OnZombieHit(Vector3 hitPoint, Vector3 hitDirection, bool isHeadshot, bool isMelee, bool isKill)
        {
            Vector3 dir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : transform.forward;

            // 1. Krew (bryzg cząsteczkowy + plama na podłożu)
            SpawnBloodSpray(hitPoint, dir, isMelee || isHeadshot ? 16 : 10);
            SpawnBloodFloorDecal(hitPoint);

            // 2. Lekkie wgniecenie mesha w miejscu trafienia (pałka i broń palna)
            float dentRadius = isMelee ? 0.30f : 0.20f;
            float dentStrength = isMelee ? 0.032f : 0.020f;
            ApplyMeshDent(hitPoint, dir, dentRadius, dentStrength);

            // 3. Odrywanie kończyn przy mocnym ciosie, headshocie lub dobiciu
            if (isKill)
            {
                if (isHeadshot)
                {
                    TryDetachLimbByName("Head", dir, 5.5f);
                }
                else if (Random.value < 0.65f)
                {
                    TryDetachNearestLimb(hitPoint, dir, isMelee ? 6.2f : 4.8f, allowHead: false, allowLegs: true);
                }
            }
            else if (isMelee && Random.value < 0.28f)
            {
                // Mocny cios pałką może oderwać rękę jeszcze przed śmiercią zombie
                TryDetachNearestLimb(hitPoint, dir, 5.5f, allowHead: false, allowLegs: false);
            }
        }

        private void ApplyMeshDent(Vector3 worldHitPoint, Vector3 worldHitDir, float radius, float strength)
        {
            MeshFilter closestMf = null;
            float bestDist = float.MaxValue;

            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
            {
                if (mf == null || mf.sharedMesh == null) continue;
                float d = Vector3.Distance(mf.transform.position, worldHitPoint);
                if (d < bestDist)
                {
                    bestDist = d;
                    closestMf = mf;
                }
            }

            if (closestMf == null)
                return;

            if (!_clonedMeshes.TryGetValue(closestMf, out Mesh workingMesh))
            {
                workingMesh = Instantiate(closestMf.sharedMesh);
                workingMesh.name = closestMf.sharedMesh.name + "_Dented";
                closestMf.sharedMesh = workingMesh;
                _clonedMeshes[closestMf] = workingMesh;
                _originalVertices[closestMf] = workingMesh.vertices;
            }

            Vector3[] verts = workingMesh.vertices;
            Vector3[] origVerts = _originalVertices[closestMf];
            Vector3 localHit = closestMf.transform.InverseTransformPoint(worldHitPoint);
            Vector3 localDir = closestMf.transform.InverseTransformDirection(worldHitDir).normalized;

            bool modified = false;
            for (int i = 0; i < verts.Length; i++)
            {
                float dist = Vector3.Distance(verts[i], localHit);
                if (dist < radius)
                {
                    float falloff = 1f - (dist / radius);
                    Vector3 candidate = verts[i] + localDir * (strength * falloff);
                    // Bezpieczny limit maksymalnego odkształcenia względem bazowego wierzchołka
                    Vector3 totalOffset = candidate - origVerts[i];
                    if (totalOffset.magnitude > maxCumulativeDent)
                        candidate = origVerts[i] + totalOffset.normalized * maxCumulativeDent;

                    verts[i] = candidate;
                    modified = true;
                }
            }

            if (modified)
            {
                workingMesh.vertices = verts;
                workingMesh.RecalculateNormals();
                workingMesh.RecalculateBounds();
            }
        }

        private void TryDetachNearestLimb(Vector3 hitPoint, Vector3 dir, float impulse, bool allowHead, bool allowLegs)
        {
            Transform bestLimb = null;
            float bestDist = float.MaxValue;

            foreach (Transform t in GetComponentsInChildren<Transform>())
            {
                if (t == transform || _detachedLimbs.Contains(t.name))
                    continue;

                bool isArm = t.name == "LeftArm" || t.name == "RightArm";
                bool isLeg = allowLegs && (t.name == "LeftLeg" || t.name == "RightLeg");
                bool isHead = allowHead && t.name == "Head";

                if (!isArm && !isLeg && !isHead)
                    continue;

                float d = Vector3.Distance(t.position, hitPoint);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestLimb = t;
                }
            }

            if (bestLimb != null)
            {
                DetachLimbTransform(bestLimb, dir, impulse);
            }
        }

        private void TryDetachLimbByName(string limbName, Vector3 dir, float impulse)
        {
            if (_detachedLimbs.Contains(limbName))
                return;

            foreach (Transform t in GetComponentsInChildren<Transform>())
            {
                if (t.name == limbName)
                {
                    DetachLimbTransform(t, dir, impulse);
                    return;
                }
            }
        }

        private void DetachLimbTransform(Transform limb, Vector3 dir, float impulse)
        {
            _detachedLimbs.Add(limb.name);

            // Czyścimy ewentualny tymczasowy PropertyBlock przed oderwaniem, aby kończyna miała naturalny kolor
            foreach (Renderer r in limb.GetComponentsInChildren<Renderer>())
                r.SetPropertyBlock(null);

            limb.SetParent(null, true);
            limb.name = "Detached_" + limb.name;

            if (limb.GetComponent<Collider>() == null)
            {
                BoxCollider bc = limb.gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.22f, 0.28f, 0.22f);
            }

            Rigidbody rb = limb.GetComponent<Rigidbody>();
            if (rb == null) rb = limb.gameObject.AddComponent<Rigidbody>();
            rb.mass = 1.1f;
            rb.AddForce(dir * impulse + Vector3.up * Random.Range(1.8f, 3.0f), ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.Impulse);

            // Dodatkowy bryzg krwi w miejscu oderwania
            SpawnBloodSpray(limb.position, Vector3.up, 12);

            Destroy(limb.gameObject, detachedLimbLifetime);
        }

        private void SpawnBloodSpray(Vector3 pos, Vector3 dir, int burstCount)
        {
            EnsureSharedBloodResources();

            GameObject go = new GameObject("BloodSprayVFX");
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.58f, 0.04f, 0.04f, 1f);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = burstCount;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.08f;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                GameObject cubeTmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                psr.mesh = cubeTmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(cubeTmp);
                if (s_bloodParticleMat != null)
                    psr.sharedMaterial = s_bloodParticleMat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            ps.Play();
            Destroy(go, 0.85f);
        }

        private void SpawnBloodFloorDecal(Vector3 hitPoint)
        {
            EnsureSharedBloodResources();

            if (!Physics.Raycast(hitPoint + Vector3.up * 0.25f, Vector3.down, out RaycastHit floorHit, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                return;

            // Unikamy stawiania plamy na samym zombie lub graczu
            if (floorHit.collider.GetComponentInParent<ZombieEnemy>() != null || floorHit.collider.CompareTag("Player"))
                return;

            GameObject decal;
            if (s_bloodDecals.Count < MaxBloodDecals)
            {
                decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
                decal.name = "BloodDecal";
                decal.transform.SetParent(s_bloodPoolRoot, false);
                Destroy(decal.GetComponent<Collider>());
                Renderer r = decal.GetComponent<Renderer>();
                if (r != null)
                {
                    if (s_bloodDecalMat != null) r.sharedMaterial = s_bloodDecalMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                s_bloodDecals.Add(new PooledBloodDecal { obj = decal, expireAt = Time.time + BloodDecalLifetime });
            }
            else
            {
                s_bloodWriteIndex = s_bloodWriteIndex % s_bloodDecals.Count;
                PooledBloodDecal reused = s_bloodDecals[s_bloodWriteIndex];
                decal = reused.obj;
                reused.expireAt = Time.time + BloodDecalLifetime;
                s_bloodDecals[s_bloodWriteIndex] = reused;
                s_bloodWriteIndex = (s_bloodWriteIndex + 1) % s_bloodDecals.Count;
            }

            if (decal != null)
            {
                float size = Random.Range(0.42f, 0.82f);
                decal.transform.localScale = new Vector3(size, size * Random.Range(0.75f, 1.2f), 1f);
                decal.transform.SetPositionAndRotation(
                    floorHit.point + floorHit.normal * 0.015f,
                    Quaternion.LookRotation(-floorHit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))
                );
                decal.SetActive(true);
            }
        }
    }
}
