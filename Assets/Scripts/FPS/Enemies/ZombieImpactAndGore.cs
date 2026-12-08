using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje efekty trafień na zombie (zarówno z pałki, jak i z broni palnej):
    /// - lekkie wgniecenia mesha (bezpiecznie sprawdzające isReadable),
    /// - odrywanie kończyn (Head, LeftArm, RightArm, LeftLeg, RightLeg) z dopasowanym colliderem i ciągłą fizyką Rigidbody,
    /// - bryzgi cząsteczkowe krwi oraz płynnie zanikające, pulowane plamy krwi (limit 24 obiekty).
    /// </summary>
    public class ZombieImpactAndGore : MonoBehaviour
    {
        [Header("Wgniecenia mesha")]
        [SerializeField] private float maxCumulativeDent = 0.085f;

        [Header("Odrywanie kończyn")]
        [SerializeField] private float detachedLimbLifetime = 6.0f;

        private const int MaxBloodDecals = 24;
        private const float BloodDecalLifetime = 16f;
        private const float BloodFadeDuration = 4.0f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private struct PooledBloodDecal
        {
            public GameObject obj;
            public Renderer renderer;
            public Vector3 baseScale;
            public float fadeStartAt;
            public float expireAt;
        }

        private static Transform s_bloodPoolRoot;
        private static readonly List<PooledBloodDecal> s_bloodDecals = new List<PooledBloodDecal>();
        private static int s_bloodWriteIndex;
        private static Material s_bloodParticleMat;
        private static Material s_bloodDecalMat;
        private static PhysicsMaterial s_limbPhysMat;
        private static MaterialPropertyBlock s_decalPropBlock;
        private static Collider[] s_cachedPlayerColliders;

        private static void IgnorePlayerCollisions(Collider limbCollider)
        {
            if (limbCollider == null)
                return;

            if (s_cachedPlayerColliders == null || s_cachedPlayerColliders.Length == 0 || s_cachedPlayerColliders[0] == null)
            {
                PlayerStats ps = FindAnyObjectByType<PlayerStats>();
                if (ps != null)
                {
                    s_cachedPlayerColliders = ps.GetComponentsInChildren<Collider>(true);
                }
                else
                {
                    GameObject playerObj = GameObject.FindWithTag("Player");
                    if (playerObj != null)
                        s_cachedPlayerColliders = playerObj.GetComponentsInChildren<Collider>(true);
                }
            }

            if (s_cachedPlayerColliders == null)
                return;

            for (int i = 0; i < s_cachedPlayerColliders.Length; i++)
            {
                Collider playerCol = s_cachedPlayerColliders[i];
                if (playerCol != null && playerCol != limbCollider)
                    Physics.IgnoreCollision(limbCollider, playerCol, true);
            }
        }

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

            if (s_decalPropBlock == null)
                s_decalPropBlock = new MaterialPropertyBlock();

            if (s_limbPhysMat == null)
            {
                s_limbPhysMat = new PhysicsMaterial("DetachedLimbPhysMat")
                {
                    dynamicFriction = 0.95f,
                    staticFriction = 0.98f,
                    bounciness = 0.0f,
                    frictionCombine = PhysicsMaterialCombine.Maximum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            }

            if (s_bloodParticleMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    s_bloodParticleMat = new Material(sh);
                    Color c = new Color(0.52f, 0.03f, 0.03f, 1f);
                    if (s_bloodParticleMat.HasProperty(BaseColorId)) s_bloodParticleMat.SetColor(BaseColorId, c);
                    else s_bloodParticleMat.color = c;
                }
            }

            if (s_bloodDecalMat == null)
            {
                // Przezroczysty materiał URP pozwalający na płynne zanikanie kanałem alfa (bez nagłego znikania)
                Shader sh = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    s_bloodDecalMat = new Material(sh);
                    Color c = new Color(0.36f, 0.02f, 0.02f, 0.88f);
                    if (s_bloodDecalMat.HasProperty(BaseColorId)) s_bloodDecalMat.SetColor(BaseColorId, c);
                    if (s_bloodDecalMat.HasProperty(ColorId)) s_bloodDecalMat.SetColor(ColorId, c);
                }
            }
        }

        private void Update()
        {
            UpdateFadingBloodDecals();
        }

        private static void UpdateFadingBloodDecals()
        {
            if (s_bloodDecals.Count == 0 || s_decalPropBlock == null)
                return;

            float now = Time.time;
            for (int i = 0; i < s_bloodDecals.Count; i++)
            {
                PooledBloodDecal d = s_bloodDecals[i];
                if (d.obj == null || !d.obj.activeSelf)
                    continue;

                if (now >= d.expireAt)
                {
                    d.obj.SetActive(false);
                    continue;
                }

                if (now >= d.fadeStartAt)
                {
                    float remain = Mathf.Clamp01((d.expireAt - now) / Mathf.Max(0.1f, BloodFadeDuration));
                    if (d.renderer != null)
                    {
                        Color c = new Color(0.36f, 0.02f, 0.02f, 0.88f * remain);
                        s_decalPropBlock.Clear();
                        s_decalPropBlock.SetColor(BaseColorId, c);
                        s_decalPropBlock.SetColor(ColorId, c);
                        d.renderer.SetPropertyBlock(s_decalPropBlock);
                    }
                    d.obj.transform.localScale = d.baseScale * Mathf.Lerp(0.65f, 1f, remain);
                }
            }
        }

        public void OnZombieHit(
            Vector3 hitPoint,
            Vector3 hitDirection,
            bool isHeadshot,
            bool isMelee,
            bool isKill,
            bool allowBlood = true,
            bool allowDismemberment = true,
            bool isBluntImpact = false)
        {
            Vector3 dir = hitDirection.sqrMagnitude > 0.001f ? hitDirection.normalized : transform.forward;

            // 1. Krew (wyłączona dla gołej pałki — aktywna tylko dla broni palnej, katany lub pałki z kolcami/kolczugą)
            if (allowBlood)
            {
                SpawnBloodSpray(hitPoint, dir, isMelee || isHeadshot ? 16 : 10);
                SpawnBloodSurfaceDecal(hitPoint, dir);
            }

            // 2. Wgniecenie mesha i efekt uderzenia tępego (dla pałki wyraźniejsze wgniecenie + ślad stłuczenia na trafionej części)
            float dentRadius = isBluntImpact ? 0.38f : (isMelee ? 0.28f : 0.20f);
            float dentStrength = isBluntImpact ? 0.055f : (isMelee ? 0.030f : 0.020f);
            ApplyMeshDent(hitPoint, dir, dentRadius, dentStrength);

            if (isBluntImpact)
            {
                SpawnBluntDentVisual(hitPoint, dir);
            }

            // 3. Odrywanie kończyn (wyłączone całkowicie dla pałki)
            if (!allowDismemberment)
                return;

            if (isKill)
            {
                if (isHeadshot)
                {
                    TryDetachLimbByName("Head", dir, 4.2f);
                }
                else if (Random.value < 0.65f)
                {
                    TryDetachNearestLimb(hitPoint, dir, isMelee ? 4.6f : 3.8f, allowHead: false, allowLegs: true);
                }
            }
            else if (isMelee && Random.value < 0.28f)
            {
                TryDetachNearestLimb(hitPoint, dir, 4.4f, allowHead: false, allowLegs: false);
            }
        }

        private void SpawnBluntDentVisual(Vector3 worldHitPoint, Vector3 worldHitDir)
        {
            Transform closestLimb = transform;
            float bestDist = float.MaxValue;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r == null || r.gameObject.name.StartsWith("BluntDent_"))
                    continue;
                float d = Vector3.Distance(r.bounds.center, worldHitPoint);
                if (d < bestDist)
                {
                    bestDist = d;
                    closestLimb = r.transform;
                }
            }

            // Delikatne miejscowe wgniecenie skali (tępe uderzenie) + ciemna nakładka stłuczenia przylegająca do trafionego segmentu
            if (closestLimb != null && closestLimb != transform)
            {
                Vector3 localScale = closestLimb.localScale;
                closestLimb.localScale = new Vector3(
                    Mathf.Max(0.76f, localScale.x * 0.94f),
                    localScale.y,
                    Mathf.Max(0.76f, localScale.z * 0.92f)
                );
            }

            // Limit maks. 4 nakładek wgnieceń na jednym zombie
            int existingDents = 0;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "BluntDent_Mark") existingDents++;
            }
            if (existingDents >= 4)
                return;

            GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mark.name = "BluntDent_Mark";
            Destroy(mark.GetComponent<Collider>());
            mark.transform.SetParent(closestLimb, true);
            mark.transform.position = worldHitPoint - worldHitDir * 0.015f;
            mark.transform.rotation = Quaternion.LookRotation(-worldHitDir);
            mark.transform.localScale = new Vector3(0.14f, 0.14f, 0.035f);

            Renderer mr = mark.GetComponent<Renderer>();
            if (mr != null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                if (urpLit != null)
                {
                    Material mat = new Material(urpLit);
                    mat.color = new Color(0.14f, 0.16f, 0.11f, 1f);
                    mr.sharedMaterial = mat;
                }
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void ApplyMeshDent(Vector3 worldHitPoint, Vector3 worldHitDir, float radius, float strength)
        {
            MeshFilter closestMf = null;
            float bestDist = float.MaxValue;

            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
            {
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable)
                    continue;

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
                DetachLimbTransform(bestLimb, dir, impulse);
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
            EnsureSharedBloodResources();
            _detachedLimbs.Add(limb.name);

            // Czyścimy PropertyBlock dla KAŻDEGO submesha (naprawia białą głowę zostającą po błysku trafienia!)
            foreach (Renderer r in limb.GetComponentsInChildren<Renderer>(true))
            {
                int matCount = r.sharedMaterials != null ? r.sharedMaterials.Length : 1;
                for (int m = 0; m < matCount; m++)
                    r.SetPropertyBlock(null, m);
                r.SetPropertyBlock(null);
            }

            limb.SetParent(null, true);
            limb.name = "Detached_" + limb.name;

            // Unosimy lekko ponad podłogę, żeby collider nie startował zagłębiony w podłożu
            Vector3 safePos = limb.position;
            if (safePos.y < 0.25f) safePos.y = 0.25f;
            limb.position = safePos;

            // Dopasowujemy BoxCollider dokładnie do lokalnego mesha kończyny
            BoxCollider bc = limb.GetComponent<BoxCollider>();
            if (bc == null) bc = limb.gameObject.AddComponent<BoxCollider>();
            MeshFilter mf = limb.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                bc.center = b.center;
                bc.size = new Vector3(
                    Mathf.Max(0.14f, b.size.x),
                    Mathf.Max(0.14f, b.size.y),
                    Mathf.Max(0.14f, b.size.z)
                );
            }
            else
            {
                bc.size = new Vector3(0.22f, 0.28f, 0.22f);
            }
            bc.sharedMaterial = s_limbPhysMat;

            // Gracz ani sam zombie nie kolidują z oderwaną kończyną (zapobiega wystrzeliwaniu ramienia przez depenetrację)
            Collider[] parentZombieCols = GetComponentsInChildren<Collider>(true);
            foreach (Collider limbCol in limb.GetComponentsInChildren<Collider>(true))
            {
                IgnorePlayerCollisions(limbCol);
                for (int i = 0; i < parentZombieCols.Length; i++)
                {
                    Collider zc = parentZombieCols[i];
                    if (zc != null && zc != limbCol)
                        Physics.IgnoreCollision(limbCol, zc, true);
                }
            }

            // Stabilna, ciężka fizyka: kończyna spada naturalnie na ziemię i osiada bez latania czy wirowania
            Rigidbody rb = limb.GetComponent<Rigidbody>();
            if (rb == null) rb = limb.gameObject.AddComponent<Rigidbody>();
            rb.mass = 3.2f;
            rb.linearDamping = 2.4f;
            rb.angularDamping = 4.5f;
            rb.maxAngularVelocity = 5.0f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
            if (flatDir.sqrMagnitude < 0.001f) flatDir = transform.forward;
            else flatDir.Normalize();

            float clampedSpeed = Mathf.Clamp(impulse * 0.42f, 1.0f, 2.1f);
            Vector3 launchVel = flatDir * clampedSpeed + Vector3.up * Random.Range(0.45f, 0.95f);
            rb.linearVelocity = launchVel;
            rb.angularVelocity = Random.insideUnitSphere * 2.2f;

            SpawnBloodSpray(limb.position, Vector3.up, 12);
            DetachedLimbSinkCleanup cleanup = limb.gameObject.AddComponent<DetachedLimbSinkCleanup>();
            cleanup.Begin(detachedLimbLifetime);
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
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.10f);
            main.startColor = new Color(0.52f, 0.03f, 0.03f, 1f);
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

        private static bool IsValidBloodSurface(Collider col)
        {
            if (col == null || col.isTrigger)
                return false;

            if (col.CompareTag("Player") || col.GetComponentInParent<PlayerStats>() != null)
                return false;

            if (col.GetComponentInParent<ZombieEnemy>() != null)
                return false;

            // Ignorujemy dynamiczne obiekty (np. oderwane kończyny Detached_* z Rigidbody), pułapki i pickupy
            if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic)
                return false;

            if (col.GetComponentInParent<WoodenFloorTrap>() != null || col.GetComponentInParent<ElectricWallTrap>() != null)
                return false;

            if (col.GetComponentInParent<WorldPickup>() != null
                || col.GetComponentInParent<AmmoPickup>() != null
                || col.GetComponentInParent<WeaponSupplyCrate>() != null)
                return false;

            return true;
        }

        private static bool TryFindStaticSurfaceHit(Vector3 origin, Vector3 direction, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            RaycastHit[] hits = Physics.RaycastAll(origin, direction, maxDist, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsValidBloodSurface(hits[i].collider))
                {
                    bestHit = hits[i];
                    return true;
                }
            }
            return false;
        }

        private static bool HasFullSurfaceSupport(Vector3 point, Vector3 normal, float checkRadius)
        {
            Vector3 refUp = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 tangent = Vector3.Cross(normal, refUp).normalized;
            Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;

            Vector3[] offsets =
            {
                tangent * checkRadius,
                -tangent * checkRadius,
                bitangent * checkRadius,
                -bitangent * checkRadius
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 probeOrigin = point + offsets[i] + normal * 0.14f;
                if (!TryFindStaticSurfaceHit(probeOrigin, -normal, 0.28f, out RaycastHit probeHit))
                    return false;

                if (Vector3.Dot(probeHit.normal, normal) < 0.88f)
                    return false;

                if (Mathf.Abs(Vector3.Dot(probeHit.point - point, normal)) > 0.055f)
                    return false;
            }

            return true;
        }

        private void SpawnBloodSurfaceDecal(Vector3 hitPoint, Vector3 hitDir)
        {
            EnsureSharedBloodResources();

            // 1. Plama na podłodze pod miejscem trafienia (sprawdzamy pełne podparcie, aby nic nie wisiało poza krawędzią)
            if (TryFindStaticSurfaceHit(hitPoint + Vector3.up * 0.35f, Vector3.down, 4.5f, out RaycastHit floorHit))
            {
                if (floorHit.normal.y >= 0.75f)
                {
                    PlaceValidatedBloodDecal(floorHit.point, floorHit.normal, Random.Range(0.42f, 0.78f));
                }
            }

            // 2. Opcjonalny rozbryzg na pobliskiej ścianie / murze za trafionym zombie
            Vector3 flatDir = new Vector3(hitDir.x, 0f, hitDir.z);
            if (flatDir.sqrMagnitude > 0.01f)
            {
                flatDir.Normalize();
                if (TryFindStaticSurfaceHit(hitPoint, flatDir, 2.2f, out RaycastHit wallHit) && Mathf.Abs(wallHit.normal.y) < 0.35f)
                {
                    PlaceValidatedBloodDecal(wallHit.point, wallHit.normal, Random.Range(0.36f, 0.62f));
                }
            }
        }

        private void PlaceValidatedBloodDecal(Vector3 surfacePoint, Vector3 surfaceNormal, float desiredSize)
        {
            float finalSize = desiredSize;
            if (!HasFullSurfaceSupport(surfacePoint, surfaceNormal, finalSize * 0.44f))
            {
                finalSize = 0.30f;
                if (!HasFullSurfaceSupport(surfacePoint, surfaceNormal, finalSize * 0.44f))
                    return;
            }

            Vector3 scale = new Vector3(finalSize, finalSize * Random.Range(0.80f, 1.15f), 1f);
            float now = Time.time;
            float expire = now + BloodDecalLifetime;
            float fadeStart = expire - BloodFadeDuration;

            PooledBloodDecal entry;
            int idx;

            if (s_bloodDecals.Count < MaxBloodDecals)
            {
                GameObject decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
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

                entry = new PooledBloodDecal
                {
                    obj = decal,
                    renderer = r,
                    baseScale = scale,
                    fadeStartAt = fadeStart,
                    expireAt = expire
                };
                s_bloodDecals.Add(entry);
                idx = s_bloodDecals.Count - 1;
            }
            else
            {
                idx = s_bloodWriteIndex % s_bloodDecals.Count;
                entry = s_bloodDecals[idx];
                entry.baseScale = scale;
                entry.fadeStartAt = fadeStart;
                entry.expireAt = expire;
                s_bloodDecals[idx] = entry;
                s_bloodWriteIndex = (idx + 1) % s_bloodDecals.Count;
            }

            if (entry.obj != null)
            {
                entry.obj.transform.localScale = scale;
                entry.obj.transform.SetPositionAndRotation(
                    surfacePoint + surfaceNormal * 0.015f,
                    Quaternion.LookRotation(-surfaceNormal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))
                );
                if (entry.renderer != null)
                {
                    Color fullCol = new Color(0.36f, 0.02f, 0.02f, 0.88f);
                    s_decalPropBlock.Clear();
                    s_decalPropBlock.SetColor(BaseColorId, fullCol);
                    s_decalPropBlock.SetColor(ColorId, fullCol);
                    entry.renderer.SetPropertyBlock(s_decalPropBlock);
                }
                entry.obj.SetActive(true);
            }
        }
    }
}
