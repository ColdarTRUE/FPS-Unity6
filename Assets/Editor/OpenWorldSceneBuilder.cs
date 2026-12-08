using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    public static class OpenWorldSceneBuilder
    {
        private const string SourceScenePath = "Assets/Scenes/SampleScene.unity";
        private const string TargetScenePath = "Assets/Scenes/OpenWorldScene.unity";
        private const string TerrainAssetPath = "Assets/Settings/OpenWorldTerrainData.asset";
        private const string NavMeshAssetPath = "Assets/Settings/OpenWorldNavMeshData.asset";
        private const string MatFolder = "Assets/Materials/OpenWorld";

        private const float WorldSize = 240f;
        private const float HalfSize = WorldSize * 0.5f; // 120m
        private const float PlayableHalf = 112f;         // 224x224m = 50,176 m^2 (~20x of 50x50m arena)
        private const float MaxTerrainHeight = 24f;

        private static Dictionary<string, Material> _mats;

        [MenuItem("Tools/FPS/Build OpenWorldScene")]
        public static void BuildOpenWorldScene()
        {
            if (!File.Exists(SourceScenePath))
            {
                Debug.LogError("[OpenWorldSceneBuilder] Nie znaleziono sceny źródłowej: " + SourceScenePath);
                return;
            }

            EnsureDirectory("Assets/Settings");
            EnsureDirectory(MatFolder);

            // 1. Kopiujemy SampleScene -> OpenWorldScene, aby zachować 100% systemów gracza, HUD, audio i progresji
            AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath);
            AssetDatabase.Refresh();

            Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

            // 2. Usuwamy starą arenę i stare spawnpointy
            GameObject oldArena = GameObject.Find("Arena");
            if (oldArena != null) Object.DestroyImmediate(oldArena);

            GameObject worldRoot = new GameObject("OpenWorld_Environment");
            ArenaNavMeshHolder navHolder = worldRoot.AddComponent<ArenaNavMeshHolder>();

            InitMaterials();

            // 3. Generujemy zróżnicowany teren 240x240m (wzgórza, dolina, tarasy, skarpy)
            Terrain terrain = CreateTerrain(worldRoot.transform);

            // 4. Drogi główne i centralny plac
            CreateRoadsAndPlaza(worldRoot.transform, terrain);

            // 5. Graniczny mur przemysłowy (brak możliwości wypadnięcia poza świat)
            CreatePerimeterWalls(worldRoot.transform, terrain);

            // 6. Budynki z wnętrzami, rampami/schodami i dostępnymi dachami + punkty skrzyń
            List<Transform> cratePoints = new List<Transform>();
            GameObject cratePointsRoot = new GameObject("OpenWorldCratePoints");
            cratePointsRoot.transform.SetParent(worldRoot.transform, false);

            BuildCentralWarehouse(worldRoot.transform, terrain, new Vector2(26f, 22f), 0f, cratePointsRoot.transform, cratePoints);
            BuildTwoStoryBuilding(worldRoot.transform, terrain, "Building_WestTerrace", new Vector2(-58f, 18f), 90f, cratePointsRoot.transform, cratePoints);
            BuildTwoStoryBuilding(worldRoot.transform, terrain, "Building_NorthQuarter", new Vector2(-22f, 66f), 0f, cratePointsRoot.transform, cratePoints);
            BuildTwoStoryBuilding(worldRoot.transform, terrain, "Building_EastStreet", new Vector2(68f, -24f), -90f, cratePointsRoot.transform, cratePoints);
            BuildWatchtowerOutpost(worldRoot.transform, terrain, new Vector2(64f, 66f), cratePointsRoot.transform, cratePoints);
            BuildValleyDepot(worldRoot.transform, terrain, new Vector2(-58f, -56f), cratePointsRoot.transform, cratePoints);
            BuildRuinsSector(worldRoot.transform, terrain, new Vector2(46f, -68f), cratePointsRoot.transform, cratePoints);

            // Dodatkowe punkty skrzyń w terenie otwartym (plac, skrzyżowania)
            AddCratePoint(cratePointsRoot.transform, cratePoints, "CratePt_CentralPlaza", new Vector3(-12f, SampleY(terrain, -12f, -10f), -10f));
            AddCratePoint(cratePointsRoot.transform, cratePoints, "CratePt_SouthCrossroad", new Vector3(0f, SampleY(terrain, 0f, -52f), -52f));
            AddCratePoint(cratePointsRoot.transform, cratePoints, "CratePt_WestRidge", new Vector3(-86f, SampleY(terrain, -86f, 52f), 52f));

            // 7. Rekwizyty taktyczne: kontenery, murki, latarnie, drzewa low-poly
            CreateTacticalPropsAndNature(worldRoot.transform, terrain);

            // 8. Pozycja startowa gracza na centralnym placu nad terenem
            GameObject player = GameObject.Find("PlayerRig_FirstPerson");
            if (player != null)
            {
                float startY = SampleY(terrain, 0f, 0f);
                player.transform.position = new Vector3(0f, startY + 1.05f, 0f);
                player.transform.rotation = Quaternion.identity;
            }

            // 9. Konfiguracja WaveManager pod Open World (24 punkty spawnu + 10 punktów skrzyń + limit aktywnych)
            ConfigureWaveManager(terrain, cratePoints);

            // 10. Wypiekanie NavMeshData dla całej mapy 240x240m (teren + wnętrza + rampy + dachy)
            BakeOpenWorldNavMesh(navHolder);

            // 11. Zapis sceny i rejestracja w EditorBuildSettings
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            RegisterSceneInBuildSettings(TargetScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("[OpenWorldSceneBuilder] OpenWorldScene wygenerowana pomyślnie! Rozmiar: 240x240m, CratePoints: " + cratePoints.Count);
        }

        private static void EnsureDirectory(string path)
        {
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);
        }

        private static void InitMaterials()
        {
            _mats = new Dictionary<string, Material>();
            _mats["Concrete"] = GetOrCreateMat("OW_Concrete", new Color(0.56f, 0.58f, 0.60f), 0.12f);
            _mats["ConcreteDark"] = GetOrCreateMat("OW_ConcreteDark", new Color(0.32f, 0.34f, 0.37f), 0.15f);
            _mats["Asphalt"] = GetOrCreateMat("OW_Asphalt", new Color(0.18f, 0.19f, 0.21f), 0.18f);
            _mats["BrickWarm"] = GetOrCreateMat("OW_BrickWarm", new Color(0.58f, 0.34f, 0.26f), 0.10f);
            _mats["PlasterBeige"] = GetOrCreateMat("OW_PlasterBeige", new Color(0.70f, 0.66f, 0.56f), 0.08f);
            _mats["MetalBlue"] = GetOrCreateMat("OW_MetalBlue", new Color(0.20f, 0.36f, 0.52f), 0.35f, 0.45f);
            _mats["MetalRust"] = GetOrCreateMat("OW_MetalRust", new Color(0.52f, 0.24f, 0.16f), 0.25f, 0.35f);
            _mats["MetalGreen"] = GetOrCreateMat("OW_MetalGreen", new Color(0.22f, 0.38f, 0.26f), 0.30f, 0.40f);
            _mats["MetalDark"] = GetOrCreateMat("OW_MetalDark", new Color(0.16f, 0.18f, 0.20f), 0.40f, 0.60f);
            _mats["Wood"] = GetOrCreateMat("OW_Wood", new Color(0.46f, 0.32f, 0.20f), 0.12f);
            _mats["RoofTar"] = GetOrCreateMat("OW_RoofTar", new Color(0.24f, 0.25f, 0.28f), 0.10f);
            _mats["Foliage"] = GetOrCreateMat("OW_Foliage", new Color(0.18f, 0.36f, 0.18f), 0.05f);
            _mats["Trunk"] = GetOrCreateMat("OW_Trunk", new Color(0.30f, 0.20f, 0.12f), 0.05f);
            _mats["LampGlow"] = GetOrCreateMat("OW_LampGlow", new Color(1.0f, 0.90f, 0.65f), 0.6f, 0f, true);
        }

        private static Material GetOrCreateMat(string name, Color color, float smoothness, float metallic = 0f, bool emissive = false)
        {
            string path = MatFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Universal Render Pipeline/Simple Lit");

            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit && urpLit != null)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2.2f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Terrain CreateTerrain(Transform parent)
        {
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainAssetPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, TerrainAssetPath);
            }

            const int res = 257;
            td.heightmapResolution = res;
            td.size = new Vector3(WorldSize, MaxTerrainHeight, WorldSize);

            float[,] heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            {
                float nz = iz / (float)(res - 1);
                float wz = (nz - 0.5f) * WorldSize;

                for (int ix = 0; ix < res; ix++)
                {
                    float nx = ix / (float)(res - 1);
                    float wx = (nx - 0.5f) * WorldSize;

                    float h = EvaluateWorldHeight(wx, wz);
                    heights[iz, ix] = Mathf.Clamp01(h / MaxTerrainHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // Warstwa terenu URP (niskopoligonalna ziemia/trawa)
            TerrainLayer baseLayer = CreateTerrainLayer("OW_TerrainGrass", new Color(0.28f, 0.36f, 0.22f), new Color(0.24f, 0.31f, 0.19f));
            TerrainLayer rockLayer = CreateTerrainLayer("OW_TerrainRock", new Color(0.38f, 0.37f, 0.35f), new Color(0.32f, 0.31f, 0.30f));
            TerrainLayer dirtLayer = CreateTerrainLayer("OW_TerrainDirt", new Color(0.38f, 0.32f, 0.24f), new Color(0.33f, 0.27f, 0.20f));
            td.terrainLayers = new[] { baseLayer, rockLayer, dirtLayer };

            // Splatmapa wg wysokości i nachylenia (skały na stromych skarpach, ziemia w dolinie i wzdłuż osi dróg, trawa na wzgórzach)
            int alphaRes = 128;
            td.alphamapResolution = alphaRes;
            float[,,] alpha = new float[alphaRes, alphaRes, 3];
            for (int iz = 0; iz < alphaRes; iz++)
            {
                float nz = iz / (float)(alphaRes - 1);
                float wz = (nz - 0.5f) * WorldSize;
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    float nx = ix / (float)(alphaRes - 1);
                    float wx = (nx - 0.5f) * WorldSize;

                    float steepness = td.GetSteepness(nx, nz);
                    float rockW = Mathf.Clamp01((steepness - 16f) / 18f);
                    float roadDist = Mathf.Min(Mathf.Abs(wx), Mathf.Abs(wz));
                    float dirtW = Mathf.Clamp01(1f - (roadDist - 6f) / 8f) * (1f - rockW);
                    float valleyW = (wz < -25f && wx < -20f) ? 0.55f * (1f - rockW) : 0f;
                    dirtW = Mathf.Clamp01(Mathf.Max(dirtW, valleyW));
                    float grassW = Mathf.Max(0f, 1f - rockW - dirtW);

                    float sum = grassW + rockW + dirtW;
                    if (sum < 0.001f) { grassW = 1f; sum = 1f; }
                    alpha[iz, ix, 0] = grassW / sum;
                    alpha[iz, ix, 1] = rockW / sum;
                    alpha[iz, ix, 2] = dirtW / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "OpenWorld_Terrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-HalfSize, 0f, -HalfSize);

            Terrain terrain = terrainGo.GetComponent<Terrain>();
            Shader terrainUrp = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (terrainUrp != null)
            {
                Material tMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/OW_TerrainMat.mat");
                if (tMat == null)
                {
                    tMat = new Material(terrainUrp);
                    AssetDatabase.CreateAsset(tMat, MatFolder + "/OW_TerrainMat.mat");
                }
                terrain.materialTemplate = tMat;
            }
            return terrain;
        }

        private static TerrainLayer CreateTerrainLayer(string name, Color c1, Color c2)
        {
            string texPath = MatFolder + "/" + name + "_Tex.png";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                tex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
                for (int y = 0; y < 64; y++)
                {
                    for (int x = 0; x < 64; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.18f, y * 0.18f);
                        tex.SetPixel(x, y, Color.Lerp(c1, c2, n));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            string layerPath = MatFolder + "/" + name + ".terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = tex;
            layer.tileSize = new Vector2(18f, 18f);
            layer.smoothness = 0.08f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        /// <summary>
        /// Deterministyczna funkcja wysokości terenu:
        /// - Centralny plac (0,0): płaski Y = 3.5m
        /// - Wzgórze NE (64,66): płaski szczyt Y = 11.5m (łagodny podjazd)
        /// - Dolina SW (-58,-56): obniżenie Y = 0.8m
        /// - Tarasy W (-58,18) & N (-22,66): Y = 6.5m / 5.5m
        /// - Ruiny SE (46,-68): Y = 4.8m
        /// - Naturalny wał na krawędziach poza PlayableHalf (112m)
        /// </summary>
        private static float EvaluateWorldHeight(float x, float z)
        {
            float baseH = 3.5f;

            // Delikatne falowanie terenu
            float noise = (Mathf.PerlinNoise((x + 200f) * 0.018f, (z + 200f) * 0.018f) - 0.5f) * 3.2f;
            float detail = (Mathf.PerlinNoise((x + 500f) * 0.05f, (z + 500f) * 0.05f) - 0.5f) * 0.7f;
            float h = baseH + noise + detail;

            // Wzgórze NE (obserwacyjne)
            h = BlendPlateau(h, x, z, 64f, 66f, 11.5f, 18f, 44f);

            // Dolina SW (przemysłowa)
            h = BlendPlateau(h, x, z, -58f, -56f, 0.8f, 20f, 46f);

            // Taras Zachodni (osiedle)
            h = BlendPlateau(h, x, z, -58f, 18f, 6.8f, 16f, 36f);

            // Północny kwartał
            h = BlendPlateau(h, x, z, -22f, 66f, 5.5f, 15f, 34f);

            // Wschodnia ulica
            h = BlendPlateau(h, x, z, 68f, -24f, 5.0f, 15f, 34f);

            // Ruiny SE
            h = BlendPlateau(h, x, z, 46f, -68f, 4.5f, 16f, 36f);

            // Centralny plac + magazyn centralny (płaskie centrum komunikacyjne)
            h = BlendPlateau(h, x, z, 0f, 0f, 3.5f, 18f, 38f);
            h = BlendPlateau(h, x, z, 26f, 22f, 3.5f, 14f, 26f);

            // Naturalny wał brzegowy przy krawędzi mapy (112m -> 120m)
            float edgeDist = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            if (edgeDist > PlayableHalf - 2f)
            {
                float t = Mathf.Clamp01((edgeDist - (PlayableHalf - 2f)) / 9f);
                h += t * t * 7.5f;
            }

            return Mathf.Clamp(h, 0.2f, MaxTerrainHeight - 1f);
        }

        private static float BlendPlateau(float currentH, float x, float z, float cx, float cz, float targetH, float innerR, float outerR)
        {
            float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
            if (d <= innerR) return targetH;
            if (d >= outerR) return currentH;
            float t = (d - innerR) / (outerR - innerR);
            float smooth = t * t * (3f - 2f * t);
            return Mathf.Lerp(targetH, currentH, smooth);
        }

        private static float SampleY(Terrain terrain, float x, float z)
        {
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        private static void CreateRoadsAndPlaza(Transform parent, Terrain terrain)
        {
            GameObject roads = new GameObject("RoadsAndPlaza");
            roads.transform.SetParent(parent, false);

            // Centralny plac asfaltowy
            float py = SampleY(terrain, 0f, 0f);
            CreateBox(roads.transform, "CentralPlaza", new Vector3(0f, py - 0.08f, 0f), new Vector3(32f, 0.22f, 32f), _mats["Asphalt"]);

            // Segmenty dróg krzyżowych (co 12m, dopasowane nachyleniem do terenu!)
            for (int i = -8; i <= 8; i++)
            {
                if (Mathf.Abs(i) <= 1) continue;
                float z = i * 12f;
                CreateRoadSegment(roads.transform, terrain, "Road_NS_" + i, new Vector2(0f, z), new Vector2(0f, z + 12f), 7.5f);
                float x = i * 12f;
                CreateRoadSegment(roads.transform, terrain, "Road_EW_" + i, new Vector2(x, 0f), new Vector2(x + 12f, 0f), 7.5f);
            }
        }

        private static void CreateRoadSegment(Transform parent, Terrain terrain, string name, Vector2 a, Vector2 b, float width)
        {
            Vector3 pa = new Vector3(a.x, SampleY(terrain, a.x, a.y) + 0.03f, a.y);
            Vector3 pb = new Vector3(b.x, SampleY(terrain, b.x, b.y) + 0.03f, b.y);
            Vector3 mid = (pa + pb) * 0.5f;
            Vector3 dir = pb - pa;
            float len = dir.magnitude + 0.3f;

            GameObject seg = CreateBox(parent, name, mid - new Vector3(0f, 0.08f, 0f), new Vector3(width, 0.16f, len), _mats["Asphalt"]);
            seg.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private static void CreatePerimeterWalls(Transform parent, Terrain terrain)
        {
            GameObject walls = new GameObject("PerimeterWalls");
            walls.transform.SetParent(parent, false);

            float len = PlayableHalf * 2f + 4f;
            float wallH = 14f;
            float yBase = 8f;

            CreateBox(walls.transform, "Border_North", new Vector3(0f, yBase, PlayableHalf), new Vector3(len, wallH, 2.2f), _mats["ConcreteDark"]);
            CreateBox(walls.transform, "Border_South", new Vector3(0f, yBase, -PlayableHalf), new Vector3(len, wallH, 2.2f), _mats["ConcreteDark"]);
            CreateBox(walls.transform, "Border_East", new Vector3(PlayableHalf, yBase, 0f), new Vector3(2.2f, wallH, len), _mats["ConcreteDark"]);
            CreateBox(walls.transform, "Border_West", new Vector3(-PlayableHalf, yBase, 0f), new Vector3(2.2f, wallH, len), _mats["ConcreteDark"]);
        }

        /// <summary>
        /// Duży Magazyn Centralny (18x14m) z dwoma szerokimi bramami, antresolą, rampą wewnętrzną i dostępnym dachem!
        /// </summary>
        private static void BuildCentralWarehouse(Transform parent, Terrain terrain, Vector2 center, float yaw, Transform crateRoot, List<Transform> cratePoints)
        {
            float y = SampleY(terrain, center.x, center.y);
            GameObject root = new GameObject("Building_CentralWarehouse");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, y, center.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float w = 18f, d = 14f, h = 6.2f, t = 0.45f;

            // Fundament i podłoga parteru
            CreateLocalBox(root.transform, "Foundation", new Vector3(0f, -0.45f, 0f), new Vector3(w + 0.6f, 1.1f, d + 0.6f), _mats["ConcreteDark"]);

            // Ściany boczne (W, E) z szerokimi bramami pośrodku (szerokość 4.6m)
            CreateWallWithDoor(root.transform, "Wall_West", new Vector3(-w * 0.5f, 0f, 0f), d, h, t, 4.6f, 3.6f, true, _mats["MetalBlue"]);
            CreateWallWithDoor(root.transform, "Wall_East", new Vector3(w * 0.5f, 0f, 0f), d, h, t, 4.6f, 3.6f, true, _mats["MetalBlue"]);
            // Ściany pełne N i S
            CreateLocalBox(root.transform, "Wall_North", new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, t), _mats["Concrete"]);
            CreateLocalBox(root.transform, "Wall_South", new Vector3(0f, h * 0.5f, -d * 0.5f), new Vector3(w, h, t), _mats["Concrete"]);

            // Antresola wewnętrzna (połowa magazynu od północy na Y = 3.1m) + rampa wjazdowa
            CreateLocalBox(root.transform, "Mezzanine", new Vector3(0f, 3.1f, 3.6f), new Vector3(w - 1.0f, 0.35f, 6.0f), _mats["ConcreteDark"]);
            CreateRamp(root.transform, "Ramp_ToMezzanine", new Vector3(-5.8f, 0.1f, -4.2f), new Vector3(-5.8f, 3.25f, 0.8f), 2.8f, _mats["Wood"]);

            // Dach z otworem / rampą zewnętrzną prowadzącą na dach (po południowej ścianie)
            CreateLocalBox(root.transform, "Roof", new Vector3(0f, h, 0f), new Vector3(w + 0.4f, 0.4f, d + 0.4f), _mats["RoofTar"]);
            // Niskie parapety na dachu (osłona przy strzelaniu)
            CreateLocalBox(root.transform, "Parapet_N", new Vector3(0f, h + 0.65f, d * 0.5f), new Vector3(w, 1.0f, 0.35f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Parapet_W", new Vector3(-w * 0.5f, h + 0.65f, 0f), new Vector3(0.35f, 1.0f, d), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Parapet_E", new Vector3(w * 0.5f, h + 0.65f, 0f), new Vector3(0.35f, 1.0f, d), _mats["ConcreteDark"]);
            // Zewnętrzna szeroka rampa na dach od południa
            CreateRamp(root.transform, "Ramp_ToRoof", new Vector3(-6.5f, 0.05f, -d * 0.5f - 1.8f), new Vector3(6.5f, h + 0.15f, -d * 0.5f - 1.8f), 2.8f, _mats["MetalDark"]);
            CreateLocalBox(root.transform, "RoofLanding", new Vector3(7.2f, h, -d * 0.5f - 1.6f), new Vector3(2.8f, 0.4f, 3.6f), _mats["MetalDark"]);

            // Punkty skrzyń: wewnątrz na antresoli + na dachu
            AddCratePoint(crateRoot, cratePoints, "CratePt_WarehouseMezzanine", root.transform.TransformPoint(new Vector3(4.5f, 3.3f, 3.8f)));
            AddCratePoint(crateRoot, cratePoints, "CratePt_WarehouseRoof", root.transform.TransformPoint(new Vector3(0f, h + 0.22f, 2f)));
        }

        /// <summary>
        /// Dwupiętrowy budynek miejski (14x12m) z 2 wejściami na parterze, rampą na 1. piętro i dostępnym dachem z osłonami.
        /// </summary>
        private static void BuildTwoStoryBuilding(Transform parent, Terrain terrain, string name, Vector2 center, float yaw, Transform crateRoot, List<Transform> cratePoints)
        {
            float y = SampleY(terrain, center.x, center.y);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, y, center.y);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float w = 14f, d = 12f, floorH = 3.8f, totalH = floorH * 2f, t = 0.42f;
            Material wallMat = name.Contains("West") ? _mats["BrickWarm"] : (name.Contains("North") ? _mats["PlasterBeige"] : _mats["Concrete"]);

            // Fundament
            CreateLocalBox(root.transform, "Foundation", new Vector3(0f, -0.6f, 0f), new Vector3(w + 0.6f, 1.4f, d + 0.6f), _mats["ConcreteDark"]);

            // Parter: ściany N i S z szerokimi drzwiami (3.2m), ściany W i E pełne
            CreateWallWithDoor(root.transform, "G_Wall_South", new Vector3(0f, 0f, -d * 0.5f), w, floorH, t, 3.2f, 3.0f, false, wallMat);
            CreateWallWithDoor(root.transform, "G_Wall_North", new Vector3(0f, 0f, d * 0.5f), w, floorH, t, 3.2f, 3.0f, false, wallMat);
            CreateLocalBox(root.transform, "G_Wall_West", new Vector3(-w * 0.5f, floorH * 0.5f, 0f), new Vector3(t, floorH, d), wallMat);
            CreateLocalBox(root.transform, "G_Wall_East", new Vector3(w * 0.5f, floorH * 0.5f, 0f), new Vector3(t, floorH, d), wallMat);

            // Strop 1. piętra z otworem na rampę po stronie zachodniej
            CreateLocalBox(root.transform, "Floor1_Main", new Vector3(2.2f, floorH, 0f), new Vector3(w - 4.8f, 0.35f, d - 0.4f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Floor1_Landing", new Vector3(-4.6f, floorH, 4.0f), new Vector3(4.6f, 0.35f, 3.8f), _mats["ConcreteDark"]);
            CreateRamp(root.transform, "Ramp_GroundTo1", new Vector3(-4.6f, 0.1f, -4.4f), new Vector3(-4.6f, floorH + 0.12f, 2.2f), 2.8f, _mats["Wood"]);

            // Ściany 1. piętra (z szerokimi otworami okiennymi/tarasowymi)
            CreateWallWithDoor(root.transform, "F1_Wall_South", new Vector3(0f, floorH, -d * 0.5f), w, floorH, t, 5.0f, 2.6f, false, wallMat);
            CreateWallWithDoor(root.transform, "F1_Wall_North", new Vector3(0f, floorH, d * 0.5f), w, floorH, t, 5.0f, 2.6f, false, wallMat);
            CreateLocalBox(root.transform, "F1_Wall_West", new Vector3(-w * 0.5f, floorH * 1.5f, 0f), new Vector3(t, floorH, d), wallMat);
            CreateLocalBox(root.transform, "F1_Wall_East", new Vector3(w * 0.5f, floorH * 1.5f, 0f), new Vector3(t, floorH, d), wallMat);

            // Dach z otworem po stronie wschodniej i rampą na dach
            CreateLocalBox(root.transform, "Roof_Main", new Vector3(-2.2f, totalH, 0f), new Vector3(w - 4.8f, 0.38f, d + 0.3f), _mats["RoofTar"]);
            CreateLocalBox(root.transform, "Roof_Landing", new Vector3(4.6f, totalH, -4.0f), new Vector3(4.6f, 0.38f, 3.8f), _mats["RoofTar"]);
            CreateRamp(root.transform, "Ramp_1ToRoof", new Vector3(4.6f, floorH + 0.15f, 4.4f), new Vector3(4.6f, totalH + 0.15f, -2.2f), 2.6f, _mats["Wood"]);

            // Parapety dachowe (niskie osłony)
            CreateLocalBox(root.transform, "Parapet_N", new Vector3(0f, totalH + 0.6f, d * 0.5f), new Vector3(w, 0.95f, 0.35f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Parapet_S", new Vector3(0f, totalH + 0.6f, -d * 0.5f), new Vector3(w, 0.95f, 0.35f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Parapet_W", new Vector3(-w * 0.5f, totalH + 0.6f, 0f), new Vector3(0.35f, 0.95f, d), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Parapet_E", new Vector3(w * 0.5f, totalH + 0.6f, 0f), new Vector3(0.35f, 0.95f, d), _mats["ConcreteDark"]);

            // Punkt skrzyni na dachu
            AddCratePoint(crateRoot, cratePoints, "CratePt_" + name + "_Roof", root.transform.TransformPoint(new Vector3(-2.5f, totalH + 0.22f, 0f)));
        }

        /// <summary>
        /// Wieża / Posterunek Obserwacyjny na Wzgórzu NE (punkt widokowy na całą mapę!).
        /// </summary>
        private static void BuildWatchtowerOutpost(Transform parent, Terrain terrain, Vector2 center, Transform crateRoot, List<Transform> cratePoints)
        {
            float y = SampleY(terrain, center.x, center.y);
            GameObject root = new GameObject("Outpost_NorthEastHill");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, y, center.y);

            // Podstawa platformy + 4 słupy + górny taras (Y = +4.2m nad wzgórzem = ~15.7m npm!)
            CreateLocalBox(root.transform, "BasePad", new Vector3(0f, -0.4f, 0f), new Vector3(11f, 1.0f, 11f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "Pillar_NW", new Vector3(-4.2f, 2.1f, 4.2f), new Vector3(0.7f, 4.2f, 0.7f), _mats["MetalDark"]);
            CreateLocalBox(root.transform, "Pillar_NE", new Vector3(4.2f, 2.1f, 4.2f), new Vector3(0.7f, 4.2f, 0.7f), _mats["MetalDark"]);
            CreateLocalBox(root.transform, "Pillar_SW", new Vector3(-4.2f, 2.1f, -4.2f), new Vector3(0.7f, 4.2f, 0.7f), _mats["MetalDark"]);
            CreateLocalBox(root.transform, "Pillar_SE", new Vector3(4.2f, 2.1f, -4.2f), new Vector3(0.7f, 4.2f, 0.7f), _mats["MetalDark"]);

            CreateLocalBox(root.transform, "Deck", new Vector3(0f, 4.2f, 0f), new Vector3(10.2f, 0.35f, 10.2f), _mats["Wood"]);
            CreateLocalBox(root.transform, "Rail_N", new Vector3(0f, 4.9f, 4.9f), new Vector3(10.2f, 1.0f, 0.3f), _mats["MetalRust"]);
            CreateLocalBox(root.transform, "Rail_E", new Vector3(4.9f, 4.9f, 0f), new Vector3(0.3f, 1.0f, 10.2f), _mats["MetalRust"]);
            CreateLocalBox(root.transform, "Rail_W", new Vector3(-4.9f, 4.9f, 0f), new Vector3(0.3f, 1.0f, 10.2f), _mats["MetalRust"]);

            // Szeroka rampa od południa na taras
            CreateRamp(root.transform, "Ramp_Watchtower", new Vector3(0f, 0.05f, -12.5f), new Vector3(0f, 4.35f, -5.0f), 3.0f, _mats["Wood"]);

            AddCratePoint(crateRoot, cratePoints, "CratePt_WatchtowerDeck", root.transform.TransformPoint(new Vector3(0f, 4.4f, 1.5f)));
        }

        /// <summary>
        /// Skład kontenerów i hala w Dolinie SW.
        /// </summary>
        private static void BuildValleyDepot(Transform parent, Terrain terrain, Vector2 center, Transform crateRoot, List<Transform> cratePoints)
        {
            float y = SampleY(terrain, center.x, center.y);
            GameObject root = new GameObject("Depot_SouthWestValley");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, y, center.y);

            CreateLocalBox(root.transform, "DepotPad", new Vector3(0f, -0.35f, 0f), new Vector3(26f, 0.9f, 24f), _mats["ConcreteDark"]);

            // 4 kontenery tworzące korytarze i osłony + rampa na dach kontenera
            CreateLocalBox(root.transform, "Container_1", new Vector3(-7f, 1.5f, 5f), new Vector3(7.5f, 2.8f, 3.0f), _mats["MetalRust"]);
            CreateLocalBox(root.transform, "Container_2", new Vector3(6f, 1.5f, 6f), new Vector3(3.0f, 2.8f, 7.5f), _mats["MetalBlue"]);
            CreateLocalBox(root.transform, "Container_3", new Vector3(-6f, 1.5f, -6f), new Vector3(3.0f, 2.8f, 7.5f), _mats["MetalGreen"]);
            CreateLocalBox(root.transform, "Container_4", new Vector3(5f, 1.5f, -5f), new Vector3(7.5f, 2.8f, 3.0f), _mats["MetalRust"]);
            CreateRamp(root.transform, "Ramp_ToContainer1", new Vector3(-13.5f, 0.1f, 5f), new Vector3(-10.6f, 2.9f, 5f), 2.4f, _mats["Wood"]);

            AddCratePoint(crateRoot, cratePoints, "CratePt_ValleyDepot", root.transform.TransformPoint(new Vector3(0f, 0.15f, 0f)));
        }

        /// <summary>
        /// Sektor Ruin na południowym wschodzie (murki, filary, podwyższenie).
        /// </summary>
        private static void BuildRuinsSector(Transform parent, Terrain terrain, Vector2 center, Transform crateRoot, List<Transform> cratePoints)
        {
            float y = SampleY(terrain, center.x, center.y);
            GameObject root = new GameObject("Ruins_SouthEast");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, y, center.y);

            CreateLocalBox(root.transform, "RuinFloor", new Vector3(0f, -0.35f, 0f), new Vector3(20f, 0.9f, 18f), _mats["Concrete"]);
            CreateLocalBox(root.transform, "RuinWall_N", new Vector3(-3f, 2.0f, 8.5f), new Vector3(11f, 4.0f, 0.6f), _mats["BrickWarm"]);
            CreateLocalBox(root.transform, "RuinWall_E", new Vector3(9.5f, 1.6f, -1f), new Vector3(0.6f, 3.2f, 12f), _mats["BrickWarm"]);
            CreateLocalBox(root.transform, "RuinWall_W", new Vector3(-9.5f, 1.2f, -3f), new Vector3(0.6f, 2.4f, 9f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "RuinCover_1", new Vector3(2f, 0.8f, 2f), new Vector3(4.5f, 1.6f, 0.6f), _mats["ConcreteDark"]);
            CreateLocalBox(root.transform, "RuinCover_2", new Vector3(-2f, 0.8f, -3f), new Vector3(0.6f, 1.6f, 4.5f), _mats["ConcreteDark"]);

            AddCratePoint(crateRoot, cratePoints, "CratePt_RuinsCenter", root.transform.TransformPoint(new Vector3(3.5f, 0.15f, -3.5f)));
        }

        private static void CreateTacticalPropsAndNature(Transform parent, Terrain terrain)
        {
            GameObject props = new GameObject("PropsAndNature");
            props.transform.SetParent(parent, false);

            // Latarnie uliczne wzdłuż głównych dróg (delikatne światło widoczne w nocy)
            Vector2[] lampCoords =
            {
                new Vector2(8f, 16f), new Vector2(-8f, -16f),
                new Vector2(8f, 52f), new Vector2(-8f, -52f),
                new Vector2(44f, 8f), new Vector2(-44f, -8f),
                new Vector2(82f, 8f), new Vector2(-82f, -8f),
            };
            for (int i = 0; i < lampCoords.Length; i++)
            {
                CreateStreetLamp(props.transform, terrain, "StreetLamp_" + i, lampCoords[i]);
            }

            // Betonowe bariery / osłony na ulicach
            Vector2[] barrierCoords =
            {
                new Vector2(-4f, 28f), new Vector2(4f, -28f),
                new Vector2(30f, -4f), new Vector2(-30f, 4f),
                new Vector2(18f, 46f), new Vector2(-28f, -32f),
                new Vector2(36f, -38f), new Vector2(-36f, 42f),
            };
            for (int i = 0; i < barrierCoords.Length; i++)
            {
                Vector2 p = barrierCoords[i];
                float y = SampleY(terrain, p.x, p.y);
                GameObject b = CreateBox(props.transform, "Barrier_" + i, new Vector3(p.x, y + 0.55f, p.y), new Vector3(3.8f, 1.2f, 0.7f), _mats["ConcreteDark"]);
                b.transform.rotation = Quaternion.Euler(0f, (i % 2 == 0) ? 15f : 105f, 0f);
            }

            // Drzewa low-poly na wzgórzach i obrzeżach (z pominięciem dróg i budynków)
            System.Random rng = new System.Random(2026);
            int placedTrees = 0;
            for (int attempt = 0; attempt < 220 && placedTrees < 72; attempt++)
            {
                float tx = (float)(rng.NextDouble() * 204.0 - 102.0);
                float tz = (float)(rng.NextDouble() * 204.0 - 102.0);

                // Omijamy pasy dróg głównych i centralny plac
                if (Mathf.Abs(tx) < 12f || Mathf.Abs(tz) < 12f) continue;
                if (Vector2.Distance(new Vector2(tx, tz), Vector2.zero) < 24f) continue;
                // Omijamy obszary budynków
                if (IsNearBuilding(tx, tz)) continue;

                float ty = SampleY(terrain, tx, tz);
                float scale = 0.85f + (float)rng.NextDouble() * 0.65f;
                CreateLowPolyTree(props.transform, "Tree_" + placedTrees, new Vector3(tx, ty, tz), scale);
                placedTrees++;
            }
        }

        private static bool IsNearBuilding(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            if (Vector2.Distance(p, new Vector2(26f, 22f)) < 18f) return true;
            if (Vector2.Distance(p, new Vector2(-58f, 18f)) < 16f) return true;
            if (Vector2.Distance(p, new Vector2(-22f, 66f)) < 16f) return true;
            if (Vector2.Distance(p, new Vector2(68f, -24f)) < 16f) return true;
            if (Vector2.Distance(p, new Vector2(64f, 66f)) < 18f) return true;
            if (Vector2.Distance(p, new Vector2(-58f, -56f)) < 20f) return true;
            if (Vector2.Distance(p, new Vector2(46f, -68f)) < 18f) return true;
            return false;
        }

        private static void CreateStreetLamp(Transform parent, Terrain terrain, string name, Vector2 pos)
        {
            float y = SampleY(terrain, pos.x, pos.y);
            GameObject lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = new Vector3(pos.x, y, pos.y);

            CreateLocalBox(lamp.transform, "Pole", new Vector3(0f, 3.2f, 0f), new Vector3(0.24f, 6.4f, 0.24f), _mats["MetalDark"]);
            CreateLocalBox(lamp.transform, "Arm", new Vector3(0.75f, 6.3f, 0f), new Vector3(1.6f, 0.18f, 0.22f), _mats["MetalDark"]);
            CreateLocalBox(lamp.transform, "Bulb", new Vector3(1.4f, 6.12f, 0f), new Vector3(0.5f, 0.16f, 0.35f), _mats["LampGlow"]);

            GameObject lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(lamp.transform, false);
            lightGo.transform.localPosition = new Vector3(1.4f, 5.8f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.86f, 0.62f);
            l.intensity = 2.6f;
            l.range = 14f;
            l.shadows = LightShadows.None; // Brak cieni = wysoka wydajność FPS!
        }

        private static void CreateLowPolyTree(Transform parent, string name, Vector3 pos, float scale)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;

            // Pień (z BoxColliderem)
            CreateLocalBox(tree.transform, "Trunk", new Vector3(0f, 1.4f * scale, 0f), new Vector3(0.65f * scale, 2.8f * scale, 0.65f * scale), _mats["Trunk"]);
            // Korona 2-piętrowa low-poly (bez collidera, żeby nie blokować celowania ponad głową)
            GameObject crown1 = CreateLocalBox(tree.transform, "Crown_Low", new Vector3(0f, 3.6f * scale, 0f), new Vector3(3.0f * scale, 2.2f * scale, 3.0f * scale), _mats["Foliage"], false);
            crown1.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);
            GameObject crown2 = CreateLocalBox(tree.transform, "Crown_Top", new Vector3(0f, 5.4f * scale, 0f), new Vector3(1.9f * scale, 1.8f * scale, 1.9f * scale), _mats["Foliage"], false);
            crown2.transform.localRotation = Quaternion.Euler(0f, 55f, 0f);
        }

        private static void CreateWallWithDoor(Transform parent, string name, Vector3 centerBase, float length, float height, float thickness, float doorW, float doorH, bool alongZ, Material mat)
        {
            float sideLen = (length - doorW) * 0.5f;
            float lintelH = Mathf.Max(0.3f, height - doorH);

            if (alongZ)
            {
                CreateLocalBox(parent, name + "_L", centerBase + new Vector3(0f, height * 0.5f, -(doorW + sideLen) * 0.5f), new Vector3(thickness, height, sideLen), mat);
                CreateLocalBox(parent, name + "_R", centerBase + new Vector3(0f, height * 0.5f, (doorW + sideLen) * 0.5f), new Vector3(thickness, height, sideLen), mat);
                CreateLocalBox(parent, name + "_Top", centerBase + new Vector3(0f, doorH + lintelH * 0.5f, 0f), new Vector3(thickness, lintelH, doorW), mat);
            }
            else
            {
                CreateLocalBox(parent, name + "_L", centerBase + new Vector3(-(doorW + sideLen) * 0.5f, height * 0.5f, 0f), new Vector3(sideLen, height, thickness), mat);
                CreateLocalBox(parent, name + "_R", centerBase + new Vector3((doorW + sideLen) * 0.5f, height * 0.5f, 0f), new Vector3(sideLen, height, thickness), mat);
                CreateLocalBox(parent, name + "_Top", centerBase + new Vector3(0f, doorH + lintelH * 0.5f, 0f), new Vector3(doorW, lintelH, thickness), mat);
            }
        }

        private static void CreateRamp(Transform parent, string name, Vector3 localStart, Vector3 localEnd, float width, Material mat)
        {
            Vector3 diff = localEnd - localStart;
            float len = diff.magnitude;
            Vector3 mid = (localStart + localEnd) * 0.5f;
            GameObject ramp = CreateLocalBox(parent, name, mid - new Vector3(0f, 0.14f, 0f), new Vector3(width, 0.28f, len + 0.35f), mat);
            ramp.transform.localRotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 worldPos, Vector3 size, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.localScale = size;
            go.isStatic = true;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateLocalBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.isStatic = true;
            if (!withCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddCratePoint(Transform parent, List<Transform> list, string name, Vector3 worldPos)
        {
            GameObject pt = new GameObject(name);
            pt.transform.SetParent(parent, false);
            pt.transform.position = worldPos;
            list.Add(pt.transform);
        }

        private static void ConfigureWaveManager(Terrain terrain, List<Transform> cratePoints)
        {
            GameObject gs = GameObject.Find("GameSystems");
            if (gs == null) return;

            Transform oldSpawns = gs.transform.Find("SpawnPoints");
            if (oldSpawns != null) Object.DestroyImmediate(oldSpawns.gameObject);

            GameObject spawnsRoot = new GameObject("SpawnPoints");
            spawnsRoot.transform.SetParent(gs.transform, false);

            // 24 punkty spawnu równomiernie rozłożone po dzielnicach, drogach, dolinie i wzgórzach
            List<Transform> spawnList = new List<Transform>();
            float[] rings = { 34f, 68f, 96f };
            int idx = 0;
            for (int r = 0; r < rings.Length; r++)
            {
                int count = 8;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + r * 0.35f;
                    float sx = Mathf.Cos(ang) * rings[r];
                    float sz = Mathf.Sin(ang) * rings[r];
                    float sy = SampleY(terrain, sx, sz) + 0.1f;

                    GameObject sp = new GameObject("OW_Spawn_" + idx++);
                    sp.transform.SetParent(spawnsRoot.transform, false);
                    sp.transform.position = new Vector3(sx, sy, sz);
                    spawnList.Add(sp.transform);
                }
            }

            WaveManager wm = gs.GetComponent<WaveManager>();
            if (wm != null)
            {
                wm.spawnPoints = spawnList.ToArray();
                wm.openWorldMode = true;
                wm.openWorldMinSpawnRadius = 22f;
                wm.openWorldMaxSpawnRadius = 56f;
                wm.openWorldMaxActiveZombies = 28;
                wm.openWorldCratePoints = cratePoints.ToArray();
                wm.openWorldInitialCrates = 5;
                wm.fallbackArenaRadius = 38f;
                EditorUtility.SetDirty(wm);
            }
        }

        private static void BakeOpenWorldNavMesh(ArenaNavMeshHolder navHolder)
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.9f;
            settings.agentSlope = 45f;
            settings.agentClimb = 0.65f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.22f; // Optymalny kompromis precyzji i rozmiaru pliku dla 240x240m

            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
            Bounds bounds = new Bounds(new Vector3(0f, 12f, 0f), new Vector3(WorldSize + 8f, 40f, WorldSize + 8f));

            NavMeshBuilder.CollectSources(
                bounds,
                ~0,
                NavMeshCollectGeometry.PhysicsColliders,
                0,
                markups,
                sources
            );

            NavMeshData navData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (navData == null)
            {
                Debug.LogError("[OpenWorldSceneBuilder] Nie udało się wypiec NavMeshData dla OpenWorldScene!");
                return;
            }

            NavMeshData existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshAssetPath);
            if (existing != null)
                AssetDatabase.DeleteAsset(NavMeshAssetPath);

            AssetDatabase.CreateAsset(navData, NavMeshAssetPath);
            navHolder.navMeshData = navData;
            navHolder.ApplyNavMesh();
            EditorUtility.SetDirty(navHolder);
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found)
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
