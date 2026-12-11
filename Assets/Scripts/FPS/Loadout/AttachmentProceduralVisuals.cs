using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Dodatkowe dodatki 3D (+2 na zakładkę każdej broni) budowane z dedykowanej, płasko cieniowanej siatki low-poly
    /// (fazowany blok, bez prymitywów Unity). Brakujący obiekt Att_&lt;id&gt; jest tworzony na korzeniu modelu broni
    /// przy pierwszym użyciu; potem przełączany przez WeaponAttachmentVisuals jak pozostałe dodatki.
    /// Współrzędne podane w lokalnej przestrzeni modelu broni (+Z = przód lufy).
    /// </summary>
    public static class AttachmentProceduralVisuals
    {
        private enum C { Dark, Steel, Brass, Leather, Red, Lens, Orange, Ice, Wood }

        private struct Part
        {
            public Vector3 pos, scale; public float rotX; public C col;
            public Part(float x, float y, float z, float sx, float sy, float sz, C c, float rx = 0f)
            { pos = new Vector3(x, y, z); scale = new Vector3(sx, sy, sz); col = c; rotX = rx; }
        }

        private static readonly Dictionary<string, Part[]> Specs = BuildSpecs();
        private static readonly Dictionary<C, Material> Mats = new Dictionary<C, Material>();
        private static Mesh s_block;

        public static bool HasSpec(string attachmentId) => Specs.ContainsKey(attachmentId);

        /// <summary>Tworzy (jeśli brak) obiekt Att_id na korzeniu broni. Zwraca true, gdy obiekt został utworzony.</summary>
        public static bool EnsureVisual(Transform weaponRoot, string attachmentId)
        {
            if (weaponRoot == null || !Specs.TryGetValue(attachmentId, out Part[] parts))
                return false;

            string goName = "Att_" + attachmentId;
            if (weaponRoot.Find(goName) != null)
                return false;

            GameObject root = new GameObject(goName);
            root.layer = weaponRoot.gameObject.layer;
            root.transform.SetParent(weaponRoot, false);

            for (int i = 0; i < parts.Length; i++)
            {
                GameObject go = new GameObject("P" + i);
                go.layer = root.layer;
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = parts[i].pos;
                go.transform.localRotation = Quaternion.Euler(parts[i].rotX, 0f, 0f);
                go.transform.localScale = parts[i].scale;
                go.AddComponent<MeshFilter>().sharedMesh = GetBlockMesh();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = GetMat(parts[i].col);
            }
            root.SetActive(false);
            return true;
        }

        private static Material GetMat(C c)
        {
            if (Mats.TryGetValue(c, out Material m) && m != null) return m;
            Color col; float smooth = 0.30f, metal = 0.1f;
            switch (c)
            {
                case C.Dark: col = new Color(0.13f, 0.14f, 0.17f); metal = 0.7f; break;
                case C.Steel: col = new Color(0.58f, 0.61f, 0.66f); metal = 0.8f; smooth = 0.35f; break;
                case C.Brass: col = new Color(0.82f, 0.62f, 0.22f); metal = 0.8f; break;
                case C.Leather: col = new Color(0.30f, 0.19f, 0.11f); smooth = 0.15f; metal = 0f; break;
                case C.Red: col = new Color(0.85f, 0.12f, 0.12f); metal = 0f; break;
                case C.Lens: col = new Color(0.16f, 0.82f, 1.0f); metal = 0.1f; break;
                case C.Orange: col = new Color(0.96f, 0.50f, 0.10f); metal = 0.2f; break;
                case C.Ice: col = new Color(0.70f, 0.92f, 1.0f); metal = 0.3f; smooth = 0.35f; break;
                default: col = new Color(0.45f, 0.30f, 0.16f); metal = 0f; smooth = 0.15f; break;
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            m = new Material(sh) { name = "AttProc_" + c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col); else m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            Mats[c] = m;
            return m;
        }

        // Fazowany, płasko cieniowany blok low-poly (8-kątny przekrój, fazy na krawędziach) o wymiarach 1x1x1
        private static Mesh GetBlockMesh()
        {
            if (s_block != null) return s_block;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

            Vector2[] oct = {
                new Vector2(-0.42f,  0.50f), new Vector2( 0.42f,  0.50f), new Vector2( 0.50f,  0.42f), new Vector2( 0.50f, -0.42f),
                new Vector2( 0.42f, -0.50f), new Vector2(-0.42f, -0.50f), new Vector2(-0.50f, -0.42f), new Vector2(-0.50f,  0.42f) };
            float[] yl = { -0.50f, -0.42f, 0.42f, 0.50f };
            float[] ys = { 0.86f, 1f, 1f, 0.86f };
            var rings = new Vector3[4][];
            for (int r = 0; r < 4; r++)
            {
                rings[r] = new Vector3[8];
                for (int p = 0; p < 8; p++) rings[r][p] = new Vector3(oct[p].x * ys[r], yl[r], oct[p].y * ys[r]);
            }
            for (int r = 0; r < 3; r++)
                for (int p = 0; p < 8; p++) { int pn = (p + 1) % 8; Quad(rings[r][p], rings[r][pn], rings[r + 1][pn], rings[r + 1][p]); }
            Vector3 bot = new Vector3(0f, -0.5f, 0f), top = new Vector3(0f, 0.5f, 0f);
            for (int p = 0; p < 8; p++) { int pn = (p + 1) % 8; Tri(bot, rings[0][pn], rings[0][p]); Tri(top, rings[3][p], rings[3][pn]); }

            s_block = new Mesh { name = "AttachmentProcBlock" };
            s_block.SetVertices(verts);
            s_block.SetTriangles(tris, 0);
            s_block.RecalculateNormals();
            s_block.RecalculateBounds();
            return s_block;
        }

        private static Dictionary<string, Part[]> BuildSpecs()
        {
            var d = new Dictionary<string, Part[]>();

            // ---------------- PAŁKA (oś Y, głowica ~y 0.5, chwyt ~y 0.06) ----------------
            d["bat_head_nails"] = new[] {
                new Part(0.04f, 0.46f, 0.19f, 0.07f, 0.016f, 0.016f, C.Steel), new Part(-0.08f, 0.52f, 0.19f, 0.07f, 0.016f, 0.016f, C.Steel),
                new Part(-0.02f, 0.58f, 0.25f, 0.016f, 0.016f, 0.07f, C.Steel), new Part(-0.02f, 0.48f, 0.13f, 0.016f, 0.016f, 0.07f, C.Steel) };
            d["bat_head_steelcap"] = new[] {
                new Part(-0.02f, 0.64f, 0.19f, 0.13f, 0.07f, 0.13f, C.Steel), new Part(-0.02f, 0.58f, 0.19f, 0.14f, 0.02f, 0.14f, C.Dark) };
            d["bat_grip_leather"] = new[] {
                new Part(0f, 0.04f, 0.02f, 0.08f, 0.05f, 0.08f, C.Leather), new Part(0f, 0.10f, 0.025f, 0.08f, 0.05f, 0.08f, C.Leather), new Part(0f, 0.16f, 0.03f, 0.08f, 0.05f, 0.08f, C.Leather) };
            d["bat_grip_weighted"] = new[] {
                new Part(0f, -0.045f, 0.015f, 0.11f, 0.06f, 0.11f, C.Steel), new Part(0f, 0.00f, 0.018f, 0.09f, 0.025f, 0.09f, C.Dark) };

            // ---------------- KATANA (ostrze wzdłuż Y z pochyleniem ~17.6° ku +Z) ----------------
            d["katana_blade_dual"] = new[] {
                new Part(-0.016f, 0.55f, 0.168f, 0.012f, 0.48f, 0.026f, C.Steel, 17.6f), new Part(-0.016f, 0.33f, 0.099f, 0.014f, 0.06f, 0.03f, C.Brass, 17.6f) };
            d["katana_blade_frost"] = new[] {
                new Part(-0.016f, 0.52f, 0.158f, 0.014f, 0.50f, 0.024f, C.Ice, 17.6f), new Part(-0.016f, 0.80f, 0.245f, 0.016f, 0.07f, 0.03f, C.Lens, 17.6f) };
            d["katana_grip_leather"] = new[] {
                new Part(-0.004f, 0.06f, 0.03f, 0.056f, 0.022f, 0.056f, C.Leather), new Part(-0.004f, 0.10f, 0.035f, 0.056f, 0.022f, 0.056f, C.Leather), new Part(-0.004f, 0.14f, 0.04f, 0.056f, 0.022f, 0.056f, C.Leather) };
            d["katana_grip_pommel"] = new[] {
                new Part(-0.002f, -0.02f, 0.015f, 0.062f, 0.04f, 0.064f, C.Brass), new Part(-0.002f, -0.045f, 0.012f, 0.040f, 0.02f, 0.042f, C.Steel) };

            // ---------------- PISTOLET ----------------
            d["pistol_muzzle_flashhider"] = new[] {
                new Part(0f, 0.086f, 0.250f, 0.034f, 0.034f, 0.05f, C.Dark), new Part(0f, 0.086f, 0.276f, 0.040f, 0.040f, 0.012f, C.Steel) };
            d["pistol_muzzle_ported"] = new[] {
                new Part(0f, 0.086f, 0.250f, 0.032f, 0.032f, 0.05f, C.Steel), new Part(0f, 0.105f, 0.250f, 0.014f, 0.008f, 0.03f, C.Dark), new Part(0f, 0.108f, 0.19f, 0.020f, 0.006f, 0.05f, C.Dark) };
            d["pistol_mag_double"] = new[] {
                new Part(0f, -0.12f, -0.04f, 0.046f, 0.10f, 0.082f, C.Dark), new Part(0f, -0.178f, -0.04f, 0.052f, 0.014f, 0.088f, C.Orange) };
            d["pistol_mag_quickdraw"] = new[] {
                new Part(0f, -0.115f, -0.03f, 0.040f, 0.085f, 0.075f, C.Dark), new Part(0f, -0.072f, -0.03f, 0.050f, 0.020f, 0.09f, C.Steel) };
            d["pistol_optic_irons"] = new[] {
                new Part(0f, 0.122f, 0.205f, 0.012f, 0.028f, 0.012f, C.Dark), new Part(0f, 0.12f, 0.01f, 0.032f, 0.022f, 0.012f, C.Dark) };
            d["pistol_optic_micro"] = new[] {
                new Part(0f, 0.132f, 0.05f, 0.034f, 0.026f, 0.05f, C.Dark), new Part(0f, 0.136f, 0.077f, 0.024f, 0.018f, 0.006f, C.Lens) };

            // ---------------- KARABIN ----------------
            d["rifle_muzzle_flashhider"] = new[] {
                new Part(0f, 0.085f, 0.665f, 0.040f, 0.040f, 0.07f, C.Dark), new Part(0f, 0.085f, 0.705f, 0.046f, 0.046f, 0.012f, C.Steel) };
            d["rifle_muzzle_slotted"] = new[] {
                new Part(0f, 0.085f, 0.665f, 0.046f, 0.046f, 0.09f, C.Steel), new Part(0f, 0.085f, 0.69f, 0.052f, 0.052f, 0.014f, C.Brass) };
            d["rifle_mag_extended"] = new[] {
                new Part(0f, -0.08f, 0.15f, 0.062f, 0.20f, 0.085f, C.Dark), new Part(0f, -0.185f, 0.15f, 0.068f, 0.018f, 0.092f, C.Orange) };
            d["rifle_mag_quickpull"] = new[] {
                new Part(0f, -0.04f, 0.145f, 0.058f, 0.17f, 0.09f, C.Dark), new Part(0f, -0.13f, 0.108f, 0.016f, 0.07f, 0.016f, C.Orange) };
            d["rifle_optic_reddot"] = new[] {
                new Part(0f, 0.14f, 0.07f, 0.04f, 0.04f, 0.07f, C.Dark), new Part(0f, 0.142f, 0.107f, 0.028f, 0.026f, 0.006f, C.Lens) };
            d["rifle_optic_acog"] = new[] {
                new Part(0f, 0.15f, 0.075f, 0.05f, 0.05f, 0.15f, C.Dark), new Part(0f, 0.15f, 0.153f, 0.04f, 0.04f, 0.008f, C.Lens), new Part(0f, 0.18f, 0.075f, 0.012f, 0.012f, 0.10f, C.Orange) };

            // ---------------- STRZELBA NOVA ----------------
            d["nova_muzzle_wide"] = new[] {
                new Part(0f, 0.045f, 0.64f, 0.05f, 0.05f, 0.04f, C.Dark), new Part(0f, 0.045f, 0.66f, 0.06f, 0.06f, 0.012f, C.Steel) };
            d["nova_muzzle_shroud"] = new[] {
                new Part(0f, 0.045f, 0.60f, 0.046f, 0.046f, 0.08f, C.Steel), new Part(0f, 0.056f, 0.60f, 0.014f, 0.008f, 0.05f, C.Dark) };
            d["nova_mag_sidesaddle"] = new[] {
                new Part(-0.044f, 0.02f, 0.02f, 0.012f, 0.05f, 0.12f, C.Leather),
                new Part(-0.054f, 0.02f, -0.02f, 0.016f, 0.03f, 0.016f, C.Red), new Part(-0.054f, 0.02f, 0.01f, 0.016f, 0.03f, 0.016f, C.Red),
                new Part(-0.054f, 0.02f, 0.04f, 0.016f, 0.03f, 0.016f, C.Red), new Part(-0.054f, 0.02f, 0.07f, 0.016f, 0.03f, 0.016f, C.Red) };
            d["nova_mag_tube10"] = new[] {
                new Part(0f, 0.008f, 0.57f, 0.034f, 0.034f, 0.12f, C.Steel), new Part(0f, 0.026f, 0.56f, 0.040f, 0.04f, 0.022f, C.Dark) };
            d["nova_optic_ghost"] = new[] {
                new Part(0f, 0.088f, 0.03f, 0.044f, 0.034f, 0.01f, C.Dark), new Part(0f, 0.076f, 0.59f, 0.012f, 0.03f, 0.012f, C.Orange) };
            d["nova_optic_laser"] = new[] {
                new Part(0.036f, 0.03f, 0.40f, 0.022f, 0.022f, 0.07f, C.Dark), new Part(0.036f, 0.03f, 0.438f, 0.012f, 0.012f, 0.010f, C.Red) };

            // ---------------- OBRZYN ----------------
            d["sawed_muzzle_flare"] = new[] {
                new Part(0f, 0.042f, 0.40f, 0.052f, 0.052f, 0.035f, C.Dark), new Part(0f, 0.042f, 0.42f, 0.062f, 0.062f, 0.010f, C.Steel) };
            d["sawed_muzzle_spread"] = new[] {
                new Part(0f, 0.042f, 0.395f, 0.05f, 0.05f, 0.045f, C.Steel), new Part(0.02f, 0.042f, 0.42f, 0.010f, 0.026f, 0.012f, C.Dark), new Part(-0.02f, 0.042f, 0.42f, 0.010f, 0.026f, 0.012f, C.Dark) };
            d["sawed_mag_bandolier"] = new[] {
                new Part(0.044f, 0.015f, 0.0f, 0.012f, 0.05f, 0.10f, C.Leather),
                new Part(0.054f, 0.018f, -0.03f, 0.016f, 0.03f, 0.016f, C.Red), new Part(0.054f, 0.018f, 0.0f, 0.016f, 0.03f, 0.016f, C.Red), new Part(0.054f, 0.018f, 0.03f, 0.016f, 0.03f, 0.016f, C.Red) };
            d["sawed_mag_speedcarrier"] = new[] {
                new Part(-0.044f, 0.015f, 0.01f, 0.012f, 0.06f, 0.13f, C.Steel),
                new Part(-0.054f, 0.018f, -0.02f, 0.016f, 0.03f, 0.016f, C.Brass), new Part(-0.054f, 0.018f, 0.01f, 0.016f, 0.03f, 0.016f, C.Brass), new Part(-0.054f, 0.018f, 0.04f, 0.016f, 0.03f, 0.016f, C.Brass) };
            d["sawed_optic_bead"] = new[] {
                new Part(0f, 0.066f, 0.375f, 0.014f, 0.016f, 0.014f, C.Brass), new Part(0f, 0.058f, 0.20f, 0.012f, 0.008f, 0.34f, C.Dark) };
            d["sawed_optic_flashlight"] = new[] {
                new Part(0.04f, 0.01f, 0.20f, 0.026f, 0.026f, 0.07f, C.Dark), new Part(0.04f, 0.01f, 0.238f, 0.020f, 0.020f, 0.006f, C.Lens) };

            // ---------------- REWOLWER ----------------
            d["revolver_muzzle_snub"] = new[] {
                new Part(0f, 0.078f, 0.325f, 0.034f, 0.034f, 0.03f, C.Dark), new Part(0f, 0.098f, 0.335f, 0.010f, 0.02f, 0.012f, C.Orange) };
            d["revolver_muzzle_ported"] = new[] {
                new Part(0f, 0.078f, 0.30f, 0.036f, 0.036f, 0.05f, C.Steel), new Part(0f, 0.099f, 0.30f, 0.012f, 0.006f, 0.03f, C.Dark) };
            d["revolver_mag_moonclip"] = new[] {
                new Part(0f, 0.062f, 0.02f, 0.07f, 0.07f, 0.010f, C.Steel), new Part(0f, 0.062f, 0.012f, 0.03f, 0.03f, 0.010f, C.Dark) };
            d["revolver_mag_match"] = new[] {
                new Part(0f, 0.062f, 0.07f, 0.075f, 0.075f, 0.012f, C.Brass), new Part(0f, 0.062f, 0.11f, 0.075f, 0.075f, 0.012f, C.Brass) };
            d["revolver_optic_laser"] = new[] {
                new Part(0.026f, 0.04f, 0.20f, 0.020f, 0.020f, 0.06f, C.Dark), new Part(0.026f, 0.04f, 0.23f, 0.012f, 0.012f, 0.010f, C.Red) };
            d["revolver_optic_irons"] = new[] {
                new Part(0f, 0.100f, 0.01f, 0.03f, 0.02f, 0.012f, C.Dark), new Part(0f, 0.102f, 0.30f, 0.012f, 0.024f, 0.012f, C.Orange) };

            return d;
        }
    }
}
