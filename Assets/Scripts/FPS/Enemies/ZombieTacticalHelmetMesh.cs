using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems.Enemies
{
    /// <summary>
    /// Buduje czysty, wieloelementowy model 3D wojskowego/taktycznego hełmu low-poly (kopuła FAST/PASGT
    /// z przednim daszkiem, osłonami skroni/karku, pogrubioną krawędzią i szynami bocznymi) pod URP.
    /// Zastępuje proste kule (PrimitiveType.Sphere) i jest cachowany jako jeden współdzielony Mesh.
    /// </summary>
    public static class ZombieTacticalHelmetMesh
    {
        private static Mesh _cachedMesh;

        public static Mesh GetHelmetMesh()
        {
            if (_cachedMesh != null)
                return _cachedMesh;

            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            List<Vector2> uvs = new List<Vector2>();

            // 1. Kopuła taktyczna (górna półkula z wyprofilowaną krawędzią: wyższy przód nad oczami, niższy kark/boki)
            const int segLon = 16;
            const int segLat = 6;
            const float radiusX = 0.255f;
            const float radiusZ = 0.275f;
            const float domeHeight = 0.235f;

            int domeStart = verts.Count;
            for (int lat = 0; lat <= segLat; lat++)
            {
                float v = lat / (float)segLat; // 0 = czubek, 1 = dolny rant
                float theta = v * (Mathf.PI * 0.56f); // nieco ponad półkulę
                float sinT = Mathf.Sin(theta);
                float cosT = Mathf.Cos(theta);

                for (int lon = 0; lon <= segLon; lon++)
                {
                    float u = lon / (float)segLon;
                    float phi = u * Mathf.PI * 2f;
                    float sinP = Mathf.Sin(phi);
                    float cosP = Mathf.Cos(phi);

                    // Wyprofilowanie krawędzi hełmu (przód +Z ma lekki daszek, tył -Z osłania kark, boki lekko podcięte)
                    float flare = 1f + (v * v) * 0.08f;
                    float brimDrop = 0f;
                    if (v > 0.65f)
                    {
                        float rimT = (v - 0.65f) / 0.35f;
                        // Przedni daszek lekko wysunięty (+Z) i uniesiony nad oczami
                        if (cosP > 0.25f)
                        {
                            flare += cosP * rimT * 0.14f;
                            brimDrop += cosP * rimT * 0.025f;
                        }
                        // Osłona karku (-Z) opuszczona niżej
                        if (cosP < -0.2f)
                        {
                            brimDrop -= (-cosP) * rimT * 0.055f;
                        }
                    }

                    float x = sinT * sinP * radiusX * flare;
                    float y = cosT * domeHeight + brimDrop;
                    float z = sinT * cosP * radiusZ * flare;

                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int stride = segLon + 1;
            for (int lat = 0; lat < segLat; lat++)
            {
                for (int lon = 0; lon < segLon; lon++)
                {
                    int a = domeStart + lat * stride + lon;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;

                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            // 2. Wzmocnienie czołowe (uchwyt NVG na przodzie kopuły)
            AddBox(verts, tris, uvs, new Vector3(0f, 0.105f, 0.258f), new Vector3(0.085f, 0.075f, 0.036f));

            // 3. Boczne szyny taktyczne ARC (lewa i prawa strona hełmu)
            AddBox(verts, tris, uvs, new Vector3(-0.258f, 0.045f, 0.02f), new Vector3(0.032f, 0.045f, 0.21f));
            AddBox(verts, tris, uvs, new Vector3(0.258f, 0.045f, 0.02f), new Vector3(0.032f, 0.045f, 0.21f));

            // 4. Tylny stabilizator / przeciwwaga na karku
            AddBox(verts, tris, uvs, new Vector3(0f, 0.015f, -0.275f), new Vector3(0.14f, 0.065f, 0.042f));

            Mesh mesh = new Mesh
            {
                name = "ZombieTacticalHelmet_LowPoly"
            };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            _cachedMesh = mesh;
            return _cachedMesh;
        }

        private static void AddBox(List<Vector3> verts, List<int> tris, List<Vector2> uvs, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] corners =
            {
                center + new Vector3(-h.x, -h.y, -h.z),
                center + new Vector3( h.x, -h.y, -h.z),
                center + new Vector3( h.x,  h.y, -h.z),
                center + new Vector3(-h.x,  h.y, -h.z),
                center + new Vector3(-h.x, -h.y,  h.z),
                center + new Vector3( h.x, -h.y,  h.z),
                center + new Vector3( h.x,  h.y,  h.z),
                center + new Vector3(-h.x,  h.y,  h.z)
            };

            int[,] faces =
            {
                { 4, 5, 6, 7 }, // +Z
                { 1, 0, 3, 2 }, // -Z
                { 5, 1, 2, 6 }, // +X
                { 0, 4, 7, 3 }, // -X
                { 7, 6, 2, 3 }, // +Y
                { 0, 1, 5, 4 }  // -Y
            };

            for (int f = 0; f < 6; f++)
            {
                int baseIdx = verts.Count;
                verts.Add(corners[faces[f, 0]]);
                verts.Add(corners[faces[f, 1]]);
                verts.Add(corners[faces[f, 2]]);
                verts.Add(corners[faces[f, 3]]);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
            }
        }
    }
}
