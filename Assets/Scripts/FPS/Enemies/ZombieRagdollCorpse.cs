using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Przekształca zabitego zombie w fizyczny ragdoll (bez blokowania gracza ani nawigacji innych zombie),
    /// a po krótkim czasie płynnie wsiąka ciało w podłoże areny i usuwa obiekt.
    /// </summary>
    public class ZombieRagdollCorpse : MonoBehaviour
    {
        private static PhysicsMaterial s_ragdollPhysMat;
        private static Collider[] s_cachedPlayerCols;

        public static void ConvertToRagdoll(GameObject zombieRoot, Vector3 hitDirection, float impulseStrength, float settleSeconds = 3.0f, float sinkDuration = 1.4f)
        {
            if (zombieRoot == null)
                return;

            EnsurePhysMat();

            // 1. Czyszczenie per-submesh MaterialPropertyBlock (eliminuje białe błyski / status tint na zwłokach)
            foreach (Renderer r in zombieRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                int matCount = r.sharedMaterials != null ? r.sharedMaterials.Length : 1;
                for (int m = 0; m < matCount; m++)
                    r.SetPropertyBlock(null, m);
                r.SetPropertyBlock(null);
            }

            // 2. Wyłączenie komponentów żywego zombie, Animatora oraz głównego collidera (martwy ragdoll nie przyjmuje trafień i nie blokuje gry)
            ZombieEnemy ze = zombieRoot.GetComponent<ZombieEnemy>();
            if (ze != null) ze.enabled = false;
            ZombieProceduralAnimator anim = zombieRoot.GetComponent<ZombieProceduralAnimator>();
            if (anim != null) anim.enabled = false;
            ZombieImpactAndGore gore = zombieRoot.GetComponent<ZombieImpactAndGore>();
            if (gore != null) gore.enabled = false;
            foreach (Animator a in zombieRoot.GetComponentsInChildren<Animator>(true))
                a.enabled = false;

            // Przeniesienie na warstwę Ignore Raycast (2), aby strzały i celownik ignorowały martwy ragdoll
            foreach (Transform t in zombieRoot.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = 2;

            foreach (Collider rootCol in zombieRoot.GetComponents<Collider>())
                rootCol.enabled = false;

            // 3. Zbudowanie prostego, stabilnego ragdolla na Torso + połączonych kończynach
            Transform torso = FindPart(zombieRoot.transform, "Torso");
            Transform head = FindPart(zombieRoot.transform, "Head");
            Transform leftArm = FindPart(zombieRoot.transform, "LeftArm");
            Transform rightArm = FindPart(zombieRoot.transform, "RightArm");
            Transform leftLeg = FindPart(zombieRoot.transform, "LeftLeg");
            Transform rightLeg = FindPart(zombieRoot.transform, "RightLeg");

            List<Rigidbody> bodies = new List<Rigidbody>();
            List<Collider> ragdollCols = new List<Collider>();

            Transform coreT = torso != null ? torso : zombieRoot.transform;
            Rigidbody coreRb = SetupPartPhysics(coreT, 18f, out Collider coreCol);
            bodies.Add(coreRb);
            ragdollCols.Add(coreCol);

            Transform[] limbs = { head, leftArm, rightArm, leftLeg, rightLeg };
            float[] masses = { 4.5f, 3.5f, 3.5f, 5.5f, 5.5f };
            for (int i = 0; i < limbs.Length; i++)
            {
                Transform limb = limbs[i];
                if (limb == null || limb == coreT) continue;

                Rigidbody lRb = SetupPartPhysics(limb, masses[i], out Collider lCol);
                bodies.Add(lRb);
                ragdollCols.Add(lCol);

                CharacterJoint joint = limb.GetComponent<CharacterJoint>();
                if (joint == null) joint = limb.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = coreRb;
                joint.enableCollision = false;
                joint.lowTwistLimit = new SoftJointLimit { limit = -25f };
                joint.highTwistLimit = new SoftJointLimit { limit = 25f };
                joint.swing1Limit = new SoftJointLimit { limit = 45f };
                joint.swing2Limit = new SoftJointLimit { limit = 35f };
            }

            // Ignorujemy kolizje między częściami ragdolla oraz między ragdollem a graczem
            CachePlayerColliders();
            for (int i = 0; i < ragdollCols.Count; i++)
            {
                if (ragdollCols[i] == null) continue;
                IgnorePlayer(ragdollCols[i]);
                for (int j = i + 1; j < ragdollCols.Count; j++)
                {
                    if (ragdollCols[j] != null)
                        Physics.IgnoreCollision(ragdollCols[i], ragdollCols[j], true);
                }
            }

            // 4. Wyraźny impuls i moment obalający, aby ragdoll zawsze naturalnie się wywracał i padał na podłoże
            Vector3 flatDir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (flatDir.sqrMagnitude < 0.001f) flatDir = -zombieRoot.transform.forward;
            else flatDir.Normalize();

            float speed = Mathf.Clamp(impulseStrength, 2.2f, 5.0f);
            coreRb.linearVelocity = flatDir * speed + Vector3.up * 0.75f;
            coreRb.angularVelocity = Vector3.Cross(Vector3.up, flatDir) * 5.8f + Random.insideUnitSphere * 1.4f;

            ZombieRagdollCorpse runner = zombieRoot.AddComponent<ZombieRagdollCorpse>();
            runner.StartCoroutine(runner.SettleAndSinkRoutine(bodies, ragdollCols, settleSeconds, sinkDuration));
        }

        private IEnumerator SettleAndSinkRoutine(List<Rigidbody> bodies, List<Collider> cols, float settleSeconds, float sinkDuration)
        {
            yield return new WaitForSeconds(Mathf.Max(0.8f, settleSeconds));

            // Zamrażamy fizykę i wyłączamy collidery, aby ciało płynnie wsiąkło pod ziemię
            for (int i = 0; i < cols.Count; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] != null)
                {
                    bodies[i].linearVelocity = Vector3.zero;
                    bodies[i].angularVelocity = Vector3.zero;
                    bodies[i].isKinematic = true;
                }
            }

            float elapsed = 0f;
            float dur = Mathf.Max(0.4f, sinkDuration);
            Vector3 startScale = transform.localScale;
            while (elapsed < dur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / dur);
                transform.position += Vector3.down * (0.95f * dt);
                transform.localScale = startScale * Mathf.Lerp(1f, 0.72f, t * t);
                yield return null;
            }

            Destroy(gameObject);
        }

        private static Rigidbody SetupPartPhysics(Transform part, float mass, out Collider createdCol)
        {
            BoxCollider bc = part.GetComponent<BoxCollider>();
            if (bc == null) bc = part.gameObject.AddComponent<BoxCollider>();
            MeshFilter mf = part.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                bc.center = b.center;
                bc.size = new Vector3(
                    Mathf.Max(0.14f, b.size.x * 0.9f),
                    Mathf.Max(0.14f, b.size.y * 0.9f),
                    Mathf.Max(0.14f, b.size.z * 0.9f)
                );
            }
            else
            {
                bc.size = new Vector3(0.28f, 0.35f, 0.22f);
            }
            bc.sharedMaterial = s_ragdollPhysMat;
            createdCol = bc;

            Rigidbody rb = part.GetComponent<Rigidbody>();
            if (rb == null) rb = part.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 1.6f;
            rb.angularDamping = 3.2f;
            rb.maxAngularVelocity = 6f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            return rb;
        }

        private static Transform FindPart(Transform root, string partName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == partName) return t;
            }
            return null;
        }

        private static void EnsurePhysMat()
        {
            if (s_ragdollPhysMat != null) return;
            s_ragdollPhysMat = new PhysicsMaterial("ZombieRagdollPhysMat")
            {
                dynamicFriction = 0.92f,
                staticFriction = 0.95f,
                bounciness = 0.02f,
                frictionCombine = PhysicsMaterialCombine.Maximum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        private static void CachePlayerColliders()
        {
            if (s_cachedPlayerCols != null && s_cachedPlayerCols.Length > 0 && s_cachedPlayerCols[0] != null)
                return;
            PlayerStats ps = FindAnyObjectByType<PlayerStats>();
            if (ps != null) s_cachedPlayerCols = ps.GetComponentsInChildren<Collider>(true);
        }

        private static void IgnorePlayer(Collider col)
        {
            if (s_cachedPlayerCols == null) return;
            for (int i = 0; i < s_cachedPlayerCols.Length; i++)
            {
                if (s_cachedPlayerCols[i] != null && s_cachedPlayerCols[i] != col)
                    Physics.IgnoreCollision(col, s_cachedPlayerCols[i], true);
            }
        }
    }

    /// <summary>
    /// Płynnie wsiąka oderwaną kończynę/głowę w podłoże przed usunięciem.
    /// </summary>
    public class DetachedLimbSinkCleanup : MonoBehaviour
    {
        public void Begin(float totalLifetime)
        {
            StartCoroutine(SinkRoutine(Mathf.Max(1.5f, totalLifetime)));
        }

        private IEnumerator SinkRoutine(float totalLifetime)
        {
            float sinkDur = 1.2f;
            yield return new WaitForSeconds(Mathf.Max(0.5f, totalLifetime - sinkDur));

            foreach (Collider c in GetComponentsInChildren<Collider>(true))
                c.enabled = false;
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            float elapsed = 0f;
            Vector3 startScale = transform.localScale;
            while (elapsed < sinkDur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / sinkDur);
                transform.position += Vector3.down * (0.45f * dt);
                transform.localScale = startScale * (1f - t * 0.65f);
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
