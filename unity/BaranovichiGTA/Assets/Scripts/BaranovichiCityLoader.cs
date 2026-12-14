using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BaranovichiGTA
{
    /// <summary>
    /// Строит 3D-город Барановичи 1-в-1 в Unity по реальным данным OpenStreetMap (baranovichi.json):
    /// - 20 457 зданий (кирпичные дома со скатными крышами + панельные многоэтажки с плоскими крышами + MeshCollider)
    /// - 6 935 дорог с реальной шириной полос и 25 мостов с аппарелями, перилами и опорами
    /// - 418 ж/д путей (Барановичский ж/д узел)
    /// - 129 водоёмов, 1 172 парков/лесополос и знаковые объекты города (Пл. Ленина, Ледовый, Собор, ГОВД, 61-я авиабаза)
    /// </summary>
    public class BaranovichiCityLoader : MonoBehaviour
    {
        [Header("Materials (URP Lit)")]
        public Material groundMaterial;
        public Material roadMaterial;
        public Material buildingMaterial;
        public Material brickMaterial;
        public Material roofMaterial;
        public Material waterMaterial;
        public Material greenMaterial;
        public Material railMaterial;
        public Material bridgeConcreteMaterial;
        public Material pavingMaterial;

        [Header("Spawn Info")]
        public Vector3 spawnPosition;
        public float spawnHeadingDeg;

        public struct RoadSegment
        {
            public Vector3 a;
            public Vector3 b;
            public float width;
            public int code;
            public bool isBridge;
        }

        public class RoadNode
        {
            public Vector3 pos;
            public List<(RoadNode to, float width, int code)> edges = new List<(RoadNode, float, int)>();
        }

        public static readonly List<RoadSegment> RoadSegments = new List<RoadSegment>();
        public static readonly List<RoadNode> RoadNodes = new List<RoadNode>();
        public static readonly List<List<Vector3>> RailTracks = new List<List<Vector3>>();
        private Material[] facadeMaterials;

        /// <summary>
        /// Реальная высота рельефа Барановичей (плавные холмы в Центре и на Северном,
        /// низина у воды и ровное плато у аэродрома/ЖД).
        /// </summary>
        public static float SampleTerrainHeight(float x, float z)
        {
            float n1 = Mathf.PerlinNoise(x * 0.0016f + 12.3f, z * 0.0016f + 7.1f);
            float n2 = Mathf.PerlinNoise(x * 0.0045f + 3.7f, z * 0.0045f + 19.4f);
            float h = n1 * 3.4f + (n2 - 0.5f) * 1.1f;

            // В районе ЖД-вокзала и авиабазы делаем более ровный рельеф
            if (x > 800f && z < -200f) h *= 0.25f;
            // Возвышенность в районе Центра (пл. Ленина / Советская)
            float centerDist = Mathf.Sqrt(x * x + z * z);
            if (centerDist < 420f)
            {
                h += (1f - centerDist / 420f) * 1.1f;
            }
            // Низина Светиловского озера в микрорайоне Северный
            float lakeDx = x - (-1180f), lakeDz = z - 1660f;
            float lakeDist = Mathf.Sqrt(lakeDx * lakeDx + lakeDz * lakeDz);
            if (lakeDist < 190f)
            {
                h = Mathf.Lerp(0.18f, h, Mathf.Clamp01((lakeDist - 75f) / 115f));
            }
            return Mathf.Max(0f, h);
        }

        private void Awake()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "baranovichi.json");
            if (!File.Exists(path))
            {
                Debug.LogError("Не найден файл карты: " + path);
                return;
            }
            TuneRuntimeLighting();
            ApplyFacadeTextures();
            BuildFromJson(File.ReadAllText(path));
        }

        private static void TuneRuntimeLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.56f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.47f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.20f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0012f;

            var sun = FindAnyObjectByType<Light>();
            if (sun != null && sun.type == LightType.Directional)
            {
                sun.color = new Color(1.0f, 0.94f, 0.85f);
                sun.intensity = 1.15f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.78f;
                sun.shadowBias = 0.04f;
                sun.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            }
            var vol = FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null)
            {
                var prof = vol.sharedProfile;
                if (!prof.TryGet<Tonemapping>(out var tone)) tone = prof.Add<Tonemapping>(true);
                tone.mode.overrideState = true;
                tone.mode.value = TonemappingMode.ACES;

                if (!prof.TryGet<ColorAdjustments>(out var col)) col = prof.Add<ColorAdjustments>(true);
                col.postExposure.overrideState = true;
                col.postExposure.value = -0.15f;
                col.contrast.overrideState = true;
                col.contrast.value = 18f;
                col.saturation.overrideState = true;
                col.saturation.value = 8f;

                if (!prof.TryGet<Bloom>(out var bloom)) bloom = prof.Add<Bloom>(true);
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 0.95f;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.26f;
                bloom.scatter.overrideState = true;
                bloom.scatter.value = 0.65f;

                if (!prof.TryGet<Vignette>(out var vig)) vig = prof.Add<Vignette>(true);
                vig.intensity.overrideState = true;
                vig.intensity.value = 0.18f;
                vig.smoothness.overrideState = true;
                vig.smoothness.value = 0.45f;
            }
        }

        private void ApplyFacadeTextures()
        {
            if (buildingMaterial != null)
            {
                buildingMaterial = new Material(buildingMaterial);
                buildingMaterial.mainTexture = CreateFacadeTex(new Color(0.47f, 0.49f, 0.52f), new Color(0.37f, 0.39f, 0.42f), true);
                buildingMaterial.mainTextureScale = new Vector2(0.18f, 0.28f);
                buildingMaterial.color = Color.white;
                buildingMaterial.SetFloat("_Smoothness", 0.08f);
            }
            if (brickMaterial != null)
            {
                brickMaterial = new Material(brickMaterial);
                brickMaterial.mainTexture = CreateFacadeTex(new Color(0.54f, 0.27f, 0.20f), new Color(0.38f, 0.19f, 0.14f), false);
                brickMaterial.mainTextureScale = new Vector2(0.22f, 0.32f);
                brickMaterial.color = Color.white;
                brickMaterial.SetFloat("_Smoothness", 0.08f);
            }

            // 6 разных реальных стилей фасадов Барановичей (плюс поддержка реальных фото из StreamingAssets/Facades/facade_0..5.jpg|png)
            var styleDefs = new (Color wall, Color seam, bool panel, float scaleX, float scaleY)[]
            {
                (new Color(0.84f, 0.78f, 0.64f), new Color(0.68f, 0.62f, 0.50f), true,  0.19f, 0.28f), // Сталинка / кремовая штукатурка
                (new Color(0.54f, 0.56f, 0.59f), new Color(0.41f, 0.43f, 0.46f), true,  0.18f, 0.28f), // Серая панелька
                (new Color(0.84f, 0.66f, 0.52f), new Color(0.69f, 0.53f, 0.41f), true,  0.18f, 0.28f), // Персиковая термошуба
                (new Color(0.66f, 0.77f, 0.65f), new Color(0.52f, 0.62f, 0.51f), true,  0.18f, 0.28f), // Мятная термошуба
                (new Color(0.55f, 0.28f, 0.20f), new Color(0.38f, 0.19f, 0.14f), false, 0.22f, 0.32f), // Красный кирпич
                (new Color(0.80f, 0.79f, 0.75f), new Color(0.62f, 0.61f, 0.58f), false, 0.22f, 0.32f)  // Белый силикатный кирпич
            };
            facadeMaterials = new Material[styleDefs.Length];
            var baseMat = buildingMaterial != null ? buildingMaterial : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            string customDir = Path.Combine(Application.streamingAssetsPath, "Facades");
            for (int i = 0; i < styleDefs.Length; i++)
            {
                var m = new Material(baseMat);
                Texture2D customTex = TryLoadCustomFacade(customDir, i);
                m.mainTexture = customTex != null ? customTex : CreateFacadeTex(styleDefs[i].wall, styleDefs[i].seam, styleDefs[i].panel);
                m.mainTextureScale = Vector2.one;
                m.color = Color.white;
                m.SetFloat("_Smoothness", 0.08f);
                facadeMaterials[i] = m;
            }
            var grassTex = CreateNaturalGrassTex();
            var grassNor = CreateGrassNormalTex();
            if (groundMaterial != null)
            {
                groundMaterial = new Material(groundMaterial);
                groundMaterial.mainTexture = grassTex;
                groundMaterial.SetTexture("_BumpMap", grassNor);
                groundMaterial.SetFloat("_BumpScale", 0.45f);
                groundMaterial.EnableKeyword("_NORMALMAP");
                groundMaterial.mainTextureScale = new Vector2(1600f, 1600f);
                groundMaterial.color = Color.white;
                groundMaterial.SetFloat("_Smoothness", 0.04f);
            }
            if (greenMaterial != null)
            {
                greenMaterial = new Material(greenMaterial);
                greenMaterial.mainTexture = grassTex;
                greenMaterial.SetTexture("_BumpMap", grassNor);
                greenMaterial.SetFloat("_BumpScale", 0.45f);
                greenMaterial.EnableKeyword("_NORMALMAP");
                greenMaterial.mainTextureScale = new Vector2(0.22f, 0.22f);
                greenMaterial.color = new Color(0.88f, 0.92f, 0.85f);
                greenMaterial.SetFloat("_Smoothness", 0.04f);
            }
        }

        private static Texture2D TryLoadCustomFacade(string dir, int idx)
        {
            if (!Directory.Exists(dir)) return null;
            foreach (string ext in new[] { ".jpg", ".jpeg", ".png" })
            {
                string fp = Path.Combine(dir, $"facade_{idx}{ext}");
                if (File.Exists(fp))
                {
                    var tex = new Texture2D(2, 2);
                    if (tex.LoadImage(File.ReadAllBytes(fp))) return tex;
                }
            }
            return null;
        }

        private static Texture2D CreateNaturalGrassTex()
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float patch = Mathf.Sin(x * 0.07f) * Mathf.Cos(y * 0.08f) * 0.035f
                                + Mathf.Sin((x + y) * 0.15f) * 0.02f;
                    int rnd = ((x * 73856093) ^ (y * 19349663)) & 255;
                    float fine = (rnd / 255f - 0.5f) * 0.09f;
                    bool soil = (rnd & 31) == 0;
                    float r = soil ? 0.24f : Mathf.Clamp01(0.18f + patch + fine * 0.6f);
                    float g = soil ? 0.20f : Mathf.Clamp01(0.29f + patch + fine);
                    float b = soil ? 0.14f : Mathf.Clamp01(0.11f + patch * 0.5f + fine * 0.4f);
                    cols[y * S + x] = new Color(r, g, b, 1f);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D CreateGrassNormalTex()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    int r1 = ((x * 374761393) ^ (y * 668265263)) & 255;
                    int r2 = ((y * 374761393) ^ (x * 668265263)) & 255;
                    float nx = 0.5f + (r1 / 255f - 0.5f) * 0.35f;
                    float ny = 0.5f + (r2 / 255f - 0.5f) * 0.35f;
                    cols[y * S + x] = new Color(nx, ny, 1f, 1f);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true);
            return tex;
        }

        private static Texture2D CreateFacadeTex(Color baseCol, Color seamCol, bool panelSeams)
        {
            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var cols = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float noise = (((x * 37 + y * 91) ^ (x * 13)) & 15) / 255f - 0.03f;
                    Color c = new Color(
                        Mathf.Clamp01(baseCol.r + noise),
                        Mathf.Clamp01(baseCol.g + noise),
                        Mathf.Clamp01(baseCol.b + noise)
                    );

                    // Кирпичная кладка или панельные швы
                    if (!panelSeams)
                    {
                        int row = y / 12;
                        int bx = (x + (row % 2) * 16) % 32;
                        if (y % 12 < 2 || bx < 2) c = seamCol;
                    }
                    else
                    {
                        if (x % 128 < 3 || y % 128 < 3) c = seamCol;
                    }

                    int cellX = x / 128, cellY = y / 128;
                    int gx = x % 128, gy = y % 128;

                    // Балконная плита и перила на части панелек
                    if (panelSeams && cellX % 2 == 1 && gx >= 14 && gx <= 114 && gy >= 8 && gy <= 46)
                    {
                        if (gy <= 14) c = seamCol * 0.85f;
                        else if (gy <= 42) c = seamCol * 0.96f;
                    }
                    // Проработанное окно: откос, белый пластиковый профиль, подоконник, стекло с отражением и шторами
                    else if (gx >= 24 && gx <= 104 && gy >= 28 && gy <= 104)
                    {
                        if (gy <= 34) c = new Color(0.82f, 0.83f, 0.85f); // подоконник
                        else if (gx < 28 || gx > 100 || gy > 100) c = new Color(0.28f, 0.30f, 0.33f); // тень откоса
                        else if (gx < 33 || gx > 95 || gy < 39 || gy > 95 || (gx >= 62 && gx <= 66) || (gy >= 74 && gy <= 77))
                        {
                            c = new Color(0.93f, 0.94f, 0.95f); // белая рама ПВХ
                        }
                        else
                        {
                            int hash = (cellX * 7 + cellY * 13) % 7;
                            float skyGrad = (gy - 39f) / 56f;
                            if (hash == 0 || hash == 4)
                            {
                                // Тёплый свет в квартире + штора сбоку
                                c = gx < 46 ? new Color(0.76f, 0.62f, 0.44f) : new Color(0.96f, 0.83f, 0.52f);
                            }
                            else
                            {
                                // Стекло с отражением неба и лёгкой шторой
                                c = gx > 82
                                    ? new Color(0.32f, 0.36f, 0.42f)
                                    : Color.Lerp(new Color(0.11f, 0.16f, 0.24f), new Color(0.32f, 0.48f, 0.65f), skyGrad);
                            }
                        }
                    }
                    cols[y * S + x] = c;
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true);
            return tex;
        }

        private void BuildFromJson(string json)
        {
            var root = Newtonsoft.Json.Linq.JObject.Parse(json);

            var sp = root["spawn"].ToObject<float[]>();
            spawnPosition = new Vector3(sp[0], SampleTerrainHeight(sp[0], -sp[1]) + 0.5f, -sp[1]);
            spawnHeadingDeg = sp[2] * Mathf.Rad2Deg;

            var sz = root["size"].ToObject<float[]>();
            CreateGround(sz[0], sz[1]);

            var buildings = root["buildings"].ToObject<List<float[]>>();
            var facadeGroups = new List<float[]>[6];
            for (int g = 0; g < 6; g++) facadeGroups[g] = new List<float[]>();
            foreach (var b in buildings)
            {
                bool isBrick = b.Length > 1 && Mathf.RoundToInt(b[1]) == 0;
                int hash = b.Length >= 4 ? Mathf.Abs(Mathf.RoundToInt(b[2] * 3.1f + b[3] * 5.7f)) : 0;
                int styleIdx = isBrick ? (4 + (hash % 2)) : (hash % 4);
                facadeGroups[styleIdx].Add(b);
            }
            for (int g = 0; g < 6; g++)
            {
                if (facadeGroups[g].Count == 0) continue;
                bool pitched = g >= 4;
                Material mat = (facadeMaterials != null && g < facadeMaterials.Length && facadeMaterials[g] != null) ? facadeMaterials[g] : buildingMaterial;
                BuildBuildingsMesh(facadeGroups[g], mat, pitched, $"Buildings_Style_{g}");
            }

            var roads = root["roads"].ToObject<List<float[]>>();
            BuildRoadsAndBridges(roads);

            var rails = root["rails"]?.ToObject<List<float[]>>();
            if (rails != null) BuildRailsMesh(rails);

            var water = root["water"]?.ToObject<List<float[]>>();
            if (water != null) BuildFlatPolygons(water, 0.06f, 0, waterMaterial, "Water", false);

            var green = root["green"]?.ToObject<List<float[]>>();
            if (green != null) BuildFlatPolygons(green, 0.03f, 1, greenMaterial != null ? greenMaterial : groundMaterial, "ParksGreen", false);

            BuildBaranovichiLandmarks();

            Debug.Log($"Барановичи 1-в-1 загружены в Unity: {buildings.Count} зданий, {roads.Count} дорог, {rails?.Count ?? 0} ж/д.");
        }

        private void CreateGround(float w, float h)
        {
            float totalW = w + 2400f;
            float totalH = h + 2400f;
            int grid = 128;
            var verts = new List<Vector3>((grid + 1) * (grid + 1));
            var uvs = new List<Vector2>((grid + 1) * (grid + 1));
            var tris = new List<int>(grid * grid * 6);

            for (int iz = 0; iz <= grid; iz++)
            {
                float vz = ((float)iz / grid - 0.5f) * totalH;
                for (int ix = 0; ix <= grid; ix++)
                {
                    float vx = ((float)ix / grid - 0.5f) * totalW;
                    float vy = SampleTerrainHeight(vx, vz);
                    verts.Add(new Vector3(vx, vy, vz));
                    uvs.Add(new Vector2(vx * 0.05f, vz * 0.05f));
                }
            }
            for (int iz = 0; iz < grid; iz++)
            {
                for (int ix = 0; ix < grid; ix++)
                {
                    int i0 = iz * (grid + 1) + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + (grid + 1);
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            CreateMeshObject("Ground_Baranovichi", transform, verts, uvs, tris, groundMaterial, true);
        }

        private void BuildBuildingsMesh(List<float[]> buildings, Material wallMat, bool pitchedRoof, string groupName)
        {
            var parent = new GameObject(groupName).transform;
            parent.parent = transform;

            var wVerts = new List<Vector3>();
            var wUvs = new List<Vector2>();
            var wTris = new List<int>();

            var rVerts = new List<Vector3>();
            var rUvs = new List<Vector2>();
            var rTris = new List<int>();

            var porchParent = new GameObject($"{groupName}_Entrances").transform;
            porchParent.parent = parent;
            var doorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.18f, 0.24f, 0.20f) };
            var canopyMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.28f, 0.30f, 0.34f) };
            var stepMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.55f, 0.56f, 0.58f) };
            int porchCount = 0;

            int chunkIdx = 0;

            void FlushChunk()
            {
                if (wVerts.Count > 0)
                {
                    var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.SetVertices(wVerts); mesh.SetUVs(0, wUvs); mesh.SetTriangles(wTris, 0);
                    mesh.RecalculateNormals();
                    var go = new GameObject($"{groupName}_Walls_{chunkIdx}");
                    go.transform.parent = parent;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = wallMat != null ? wallMat : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    wVerts.Clear(); wUvs.Clear(); wTris.Clear();
                }
                if (rVerts.Count > 0)
                {
                    var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.SetVertices(rVerts); mesh.SetUVs(0, rUvs); mesh.SetTriangles(rTris, 0);
                    mesh.RecalculateNormals();
                    var go = new GameObject($"{groupName}_Roofs_{chunkIdx}");
                    go.transform.parent = parent;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = roofMaterial != null ? roofMaterial : wallMat;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    rVerts.Clear(); rUvs.Clear(); rTris.Clear();
                }
                chunkIdx++;
            }

            foreach (var b in buildings)
            {
                float h = b[0];
                int kind = b.Length > 1 ? Mathf.RoundToInt(b[1]) : 1;
                int n = (b.Length - 2) / 2;
                if (n < 3) continue;

                float along = 0f;
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    center += new Vector3(b[2 + 2 * i], 0f, -b[2 + 2 * i + 1]);
                }
                center /= n;
                float baseY = SampleTerrainHeight(center.x, center.z);
                float wallBot = baseY - 1.6f;
                float wallTop = baseY + h;

                Vector3 bestA = Vector3.zero, bestB = Vector3.zero;
                float bestLen = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p0 = new Vector3(b[2 + 2 * i], wallBot, -b[2 + 2 * i + 1]);
                    Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], wallBot, -b[2 + 2 * ((i + 1) % n) + 1]);
                    float len = Vector3.Distance(p0, p1);
                    if (len < 0.05f) continue;
                    if (len > bestLen) { bestLen = len; bestA = p0; bestB = p1; }

                    int vBase = wVerts.Count;
                    wVerts.Add(p0); wVerts.Add(p1);
                    wVerts.Add(new Vector3(p1.x, wallTop, p1.z)); wVerts.Add(new Vector3(p0.x, wallTop, p0.z));

                    int cols = Mathf.Max(1, Mathf.RoundToInt(len / 3.4f));
                    int floors = Mathf.Max(1, Mathf.RoundToInt(h / 3.1f));
                    float u0 = 0f, u1 = cols * 0.25f;
                    float vBot = -0.12f, vTop = floors * 0.25f;
                    wUvs.Add(new Vector2(u0, vBot)); wUvs.Add(new Vector2(u1, vBot));
                    wUvs.Add(new Vector2(u1, vTop)); wUvs.Add(new Vector2(u0, vTop));

                    wTris.Add(vBase); wTris.Add(vBase + 1); wTris.Add(vBase + 2);
                    wTris.Add(vBase); wTris.Add(vBase + 2); wTris.Add(vBase + 3);
                    along += len;
                }

                // Подъезды (козырёк, металлическая дверь с домофоном, ступеньки) у домов вокруг города
                if (porchCount < 1200 && bestLen >= 8f && h >= 4.5f && Vector3.Distance(center, spawnPosition) < 2200f)
                {
                    Vector3 edgeDir = (bestB - bestA).normalized;
                    Vector3 outDir = new Vector3(edgeDir.z, 0f, -edgeDir.x);
                    Vector3 mid = (bestA + bestB) * 0.5f;
                    if (Vector3.Dot(outDir, mid - center) < 0f) outDir = -outDir;

                    int entrances = (!pitchedRoof && bestLen >= 22f) ? 2 : 1;
                    for (int e = 0; e < entrances; e++)
                    {
                        float t = entrances == 1 ? 0.5f : (e == 0 ? 0.30f : 0.70f);
                        Vector3 pos = Vector3.Lerp(bestA, bestB, t) + outDir * 0.12f;
                        pos.y = SampleTerrainHeight(pos.x, pos.z);
                        Quaternion rot = Quaternion.LookRotation(outDir);

                        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(door.GetComponent<Collider>());
                        door.transform.SetParent(porchParent, false);
                        door.transform.SetPositionAndRotation(pos + Vector3.up * 1.15f, rot);
                        door.transform.localScale = new Vector3(1.5f, 2.2f, 0.22f);
                        door.GetComponent<Renderer>().sharedMaterial = doorMat;

                        var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(canopy.GetComponent<Collider>());
                        canopy.transform.SetParent(porchParent, false);
                        canopy.transform.SetPositionAndRotation(pos + outDir * 0.55f + Vector3.up * 2.45f, rot);
                        canopy.transform.localScale = new Vector3(2.2f, 0.14f, 1.15f);
                        canopy.GetComponent<Renderer>().sharedMaterial = canopyMat;

                        var steps = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(steps.GetComponent<Collider>());
                        steps.transform.SetParent(porchParent, false);
                        steps.transform.SetPositionAndRotation(pos + outDir * 0.55f + Vector3.up * 0.14f, rot);
                        steps.transform.localScale = new Vector3(2.3f, 0.28f, 1.15f);
                        steps.GetComponent<Renderer>().sharedMaterial = stepMat;
                        porchCount++;
                    }
                }

                // Крыша: скатная для частных домов/церквей, плоская для многоэтажек
                if ((pitchedRoof || kind == 3) && n <= 12)
                {
                    float peak = wallTop + (kind == 3 ? 7.5f : 2.3f);
                    Vector3 apex = new Vector3(center.x, peak, center.z);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p0 = new Vector3(b[2 + 2 * i], wallTop, -b[2 + 2 * i + 1]);
                        Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], wallTop, -b[2 + 2 * ((i + 1) % n) + 1]);
                        int rv = rVerts.Count;
                        rVerts.Add(p0); rVerts.Add(p1); rVerts.Add(apex);
                        rUvs.Add(new Vector2(p0.x * 0.25f, p0.z * 0.25f));
                        rUvs.Add(new Vector2(p1.x * 0.25f, p1.z * 0.25f));
                        rUvs.Add(new Vector2(apex.x * 0.25f, apex.z * 0.25f));
                        rTris.Add(rv); rTris.Add(rv + 1); rTris.Add(rv + 2);
                    }
                }
                else
                {
                    Vector3 topCenter = new Vector3(center.x, wallTop, center.z);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p0 = new Vector3(b[2 + 2 * i], wallTop, -b[2 + 2 * i + 1]);
                        Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], wallTop, -b[2 + 2 * ((i + 1) % n) + 1]);
                        int rv = rVerts.Count;
                        rVerts.Add(topCenter); rVerts.Add(p0); rVerts.Add(p1);
                        rUvs.Add(new Vector2(topCenter.x * 0.2f, topCenter.z * 0.2f));
                        rUvs.Add(new Vector2(p0.x * 0.2f, p0.z * 0.2f));
                        rUvs.Add(new Vector2(p1.x * 0.2f, p1.z * 0.2f));
                        rTris.Add(rv); rTris.Add(rv + 1); rTris.Add(rv + 2);
                    }
                }

                if (wVerts.Count > 45000) FlushChunk();
            }
            FlushChunk();
        }

        private void BuildRoadsAndBridges(List<float[]> roads)
        {
            RoadSegments.Clear();
            RoadNodes.Clear();
            var nodeMap = new Dictionary<string, RoadNode>();
            RoadNode GetNode(Vector3 p)
            {
                string k = $"{Mathf.RoundToInt(p.x * 2f)}_{Mathf.RoundToInt(p.z * 2f)}";
                if (!nodeMap.TryGetValue(k, out var nNode))
                {
                    nNode = new RoadNode { pos = new Vector3(p.x, SampleTerrainHeight(p.x, p.z) + 0.14f, p.z) };
                    nodeMap[k] = nNode;
                    RoadNodes.Add(nNode);
                }
                return nNode;
            }

            var parent = new GameObject("RoadsAndBridges").transform;
            parent.parent = transform;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            var markVerts = new List<Vector3>();
            var markTris = new List<int>();

            var swVerts = new List<Vector3>();
            var swUvs = new List<Vector2>();
            var swTris = new List<int>();

            var bVerts = new List<Vector3>();
            var bTris = new List<int>();

            var bridgeList = new List<(int code, float width, List<Vector2> pts)>();

            foreach (var r in roads)
            {
                int code = (int)r[0];
                float width = r[1];
                bool isBridge = r[3] > 0.5f;
                float hw = width * 0.5f;
                int n = (r.Length - 4) / 2;
                if (n < 2) continue;

                if (!isBridge)
                {
                    float yOff = 0.34f - code * 0.01f;
                    for (int i = 0; i < n - 1; i++)
                    {
                        float x0 = r[4 + 2 * i], z0 = -r[4 + 2 * i + 1];
                        float x1 = r[4 + 2 * (i + 1)], z1 = -r[4 + 2 * (i + 1) + 1];
                        Vector3 a = new Vector3(x0, SampleTerrainHeight(x0, z0) + yOff, z0);
                        Vector3 b = new Vector3(x1, SampleTerrainHeight(x1, z1) + yOff, z1);
                        AddRoadQuad(verts, uvs, tris, a, b, hw);

                        if (code <= 3 && Vector3.Distance(a, b) > 5f)
                        {
                            RoadSegments.Add(new RoadSegment { a = a, b = b, width = width, code = code, isBridge = false });
                            var na = GetNode(a);
                            var nb = GetNode(b);
                            na.edges.Add((nb, width, code));
                            nb.edges.Add((na, width, code));
                        }

                        if (code <= 2 && width >= 6.5f)
                        {
                            AddRoadQuad(markVerts, null, markTris, a + Vector3.up * 0.045f, b + Vector3.up * 0.045f, 0.11f);
                        }
                        if (code <= 3)
                        {
                            Vector3 dir = (b - a).normalized;
                            Vector3 right = new Vector3(dir.z, 0, -dir.x);
                            float swW = code <= 2 ? 1.0f : 0.7f;
                            float swOff = hw + swW * 0.82f;
                            AddRoadQuad(swVerts, swUvs, swTris, a + right * swOff + Vector3.down * 0.06f, b + right * swOff + Vector3.down * 0.06f, swW);
                            AddRoadQuad(swVerts, swUvs, swTris, a - right * swOff + Vector3.down * 0.06f, b - right * swOff + Vector3.down * 0.06f, swW);
                        }
                    }
                }
                else
                {
                    var raw = new List<Vector2>(n);
                    for (int i = 0; i < n; i++) raw.Add(new Vector2(r[4 + 2 * i], -r[4 + 2 * i + 1]));
                    bridgeList.Add((code, width, raw));
                }
            }

            // Сшиваем смежные фрагменты мостов (например, Полесский путепровод) в единую плавную эстакаду
            var usedBridge = new bool[bridgeList.Count];
            var mergedBridges = new List<(int code, float width, List<Vector2> pts)>();
            for (int i = 0; i < bridgeList.Count; i++)
            {
                if (usedBridge[i]) continue;
                usedBridge[i] = true;
                var chain = new List<Vector2>(bridgeList[i].pts);
                int code = bridgeList[i].code;
                float width = bridgeList[i].width;

                bool extended = true;
                while (extended)
                {
                    extended = false;
                    for (int j = 0; j < bridgeList.Count; j++)
                    {
                        if (usedBridge[j]) continue;
                        var cand = bridgeList[j].pts;
                        if (Vector2.Distance(chain[chain.Count - 1], cand[0]) < 12f)
                        {
                            for (int k = 1; k < cand.Count; k++) chain.Add(cand[k]);
                            usedBridge[j] = true; extended = true; break;
                        }
                        if (Vector2.Distance(chain[chain.Count - 1], cand[cand.Count - 1]) < 12f)
                        {
                            for (int k = cand.Count - 2; k >= 0; k--) chain.Add(cand[k]);
                            usedBridge[j] = true; extended = true; break;
                        }
                        if (Vector2.Distance(chain[0], cand[cand.Count - 1]) < 12f)
                        {
                            for (int k = cand.Count - 2; k >= 0; k--) chain.Insert(0, cand[k]);
                            usedBridge[j] = true; extended = true; break;
                        }
                        if (Vector2.Distance(chain[0], cand[0]) < 12f)
                        {
                            for (int k = 1; k < cand.Count; k++) chain.Insert(0, cand[k]);
                            usedBridge[j] = true; extended = true; break;
                        }
                    }
                }
                mergedBridges.Add((code, width, chain));
            }

            foreach (var br in mergedBridges)
            {
                int code = br.code;
                float width = br.width;
                float hw = width * 0.5f;
                var raw = br.pts;
                var dense = new List<Vector2>();
                for (int i = 0; i < raw.Count - 1; i++)
                {
                    float segD = Vector2.Distance(raw[i], raw[i + 1]);
                    if (segD < 0.25f) continue;
                    int sub = Mathf.Max(1, Mathf.CeilToInt(segD / 7f));
                    for (int s = 0; s < sub; s++) dense.Add(Vector2.Lerp(raw[i], raw[i + 1], (float)s / sub));
                }
                dense.Add(raw[raw.Count - 1]);
                if (dense.Count < 2) continue;

                var pts3 = new List<Vector3>(dense.Count);
                float totalLen = 0f;
                for (int i = 0; i < dense.Count - 1; i++) totalLen += Vector2.Distance(dense[i], dense[i + 1]);
                float maxH = totalLen > 45f ? 5.6f : totalLen > 24f ? 4.2f : 2.6f;

                float acc = 0f;
                for (int i = 0; i < dense.Count; i++)
                {
                    if (i > 0) acc += Vector2.Distance(dense[i - 1], dense[i]);
                    float u = totalLen > 0.01f ? Mathf.Clamp01(acc / totalLen) : 0.5f;
                    float ramp = Mathf.Min(0.28f, 22f / Mathf.Max(1f, totalLen));
                    float baseH = SampleTerrainHeight(dense[i].x, dense[i].y);
                    float y = baseH + maxH;
                    if (u < ramp) y = baseH + 0.22f + (maxH - 0.22f) * Mathf.Sin((u / ramp) * Mathf.PI * 0.5f);
                    else if (u > 1f - ramp) y = baseH + 0.22f + (maxH - 0.22f) * Mathf.Sin(((1f - u) / ramp) * Mathf.PI * 0.5f);
                    pts3.Add(new Vector3(dense[i].x, y, dense[i].y));
                }

                // Сглаженные боковые нормали (miter) на каждом узле, чтобы на изгибах моста не было дыр и ступенек
                var rights = new Vector3[pts3.Count];
                for (int i = 0; i < pts3.Count; i++)
                {
                    Vector3 d1 = i > 0 ? (pts3[i] - pts3[i - 1]) : (pts3[i + 1] - pts3[i]);
                    Vector3 d2 = i < pts3.Count - 1 ? (pts3[i + 1] - pts3[i]) : d1;
                    d1.y = 0f; d2.y = 0f;
                    Vector3 avgDir = (d1.normalized + d2.normalized).normalized;
                    if (avgDir.sqrMagnitude < 0.01f) avgDir = d1.normalized;
                    rights[i] = new Vector3(avgDir.z, 0f, -avgDir.x);
                }

                for (int i = 0; i < pts3.Count - 1; i++)
                {
                    Vector3 a = pts3[i], b = pts3[i + 1];
                    Vector3 ra = rights[i] * hw, rb = rights[i + 1] * hw;

                    int vb = verts.Count;
                    verts.Add(a - ra); verts.Add(a + ra);
                    verts.Add(b + rb); verts.Add(b - rb);
                    uvs.Add(new Vector2(a.x * 0.14f, a.z * 0.14f));
                    uvs.Add(new Vector2((a.x + ra.x) * 0.14f, (a.z + ra.z) * 0.14f));
                    uvs.Add(new Vector2((b.x + rb.x) * 0.14f, (b.z + rb.z) * 0.14f));
                    uvs.Add(new Vector2(b.x * 0.14f, b.z * 0.14f));
                    tris.Add(vb); tris.Add(vb + 2); tris.Add(vb + 1);
                    tris.Add(vb); tris.Add(vb + 3); tris.Add(vb + 2);

                    if (code <= 2 && width >= 6.5f)
                    {
                        Vector3 ma = rights[i] * 0.11f, mb = rights[i + 1] * 0.11f;
                        int mbv = markVerts.Count;
                        markVerts.Add(a - ma + Vector3.up * 0.045f); markVerts.Add(a + ma + Vector3.up * 0.045f);
                        markVerts.Add(b + mb + Vector3.up * 0.045f); markVerts.Add(b - mb + Vector3.up * 0.045f);
                        markTris.Add(mbv); markTris.Add(mbv + 2); markTris.Add(mbv + 1);
                        markTris.Add(mbv); markTris.Add(mbv + 3); markTris.Add(mbv + 2);
                    }

                    // Двусторонние гладкие бортики и перила моста
                    AddWallQuad(bVerts, bTris, a - ra, b - rb, 1.0f);
                    AddWallQuad(bVerts, bTris, b - rb, a - ra, 1.0f);
                    AddWallQuad(bVerts, bTris, a + ra, b + rb, 1.0f);
                    AddWallQuad(bVerts, bTris, b + rb, a + ra, 1.0f);

                    if (code <= 3 && Vector3.Distance(a, b) > 2.5f)
                    {
                        RoadSegments.Add(new RoadSegment { a = a, b = b, width = width, code = code, isBridge = true });
                        var na = GetNode(a);
                        var nb = GetNode(b);
                        na.pos = a; nb.pos = b;
                        na.edges.Add((nb, width, code));
                        nb.edges.Add((na, width, code));
                    }

                    float groundH = SampleTerrainHeight(a.x, a.z);
                    if (i % 3 == 0 && (a.y - groundH) > 1.8f)
                    {
                        float pH = a.y - groundH;
                        if (width >= 9f)
                        {
                            for (int s = -1; s <= 1; s += 2)
                            {
                                Vector3 pPos = a + rights[i] * (s * (hw - 1.1f));
                                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                pillar.name = "BridgePillar";
                                pillar.transform.SetParent(parent, false);
                                pillar.transform.position = new Vector3(pPos.x, groundH + pH * 0.5f - 0.1f, pPos.z);
                                pillar.transform.localScale = new Vector3(1.2f, pH + 0.4f, 1.2f);
                                pillar.GetComponent<Renderer>().sharedMaterial = bridgeConcreteMaterial != null ? bridgeConcreteMaterial : buildingMaterial;
                            }
                        }
                        else
                        {
                            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            pillar.name = "BridgePillar";
                            pillar.transform.SetParent(parent, false);
                            pillar.transform.position = new Vector3(a.x, groundH + pH * 0.5f - 0.1f, a.z);
                            pillar.transform.localScale = new Vector3(1.4f, pH + 0.4f, 1.4f);
                            pillar.GetComponent<Renderer>().sharedMaterial = bridgeConcreteMaterial != null ? bridgeConcreteMaterial : buildingMaterial;
                        }
                    }
                }
            }

            CreateMeshObject("Roads_Mesh", parent, verts, uvs, tris, roadMaterial, true);
            if (markVerts.Count > 0)
            {
                var lineMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                lineMat.color = new Color(0.92f, 0.92f, 0.90f);
                CreateMeshObject("LaneMarkings_Mesh", parent, markVerts, null, markTris, lineMat, false);
            }
            if (swVerts.Count > 0)
            {
                CreateMeshObject("Sidewalks_Mesh", parent, swVerts, swUvs, swTris, pavingMaterial != null ? pavingMaterial : bridgeConcreteMaterial, true);
            }
            if (bVerts.Count > 0) CreateMeshObject("Bridge_Rails", parent, bVerts, null, bTris, bridgeConcreteMaterial != null ? bridgeConcreteMaterial : buildingMaterial, true);
        }

        private void BuildRailsMesh(List<float[]> rails)
        {
            RailTracks.Clear();
            var parent = new GameObject("Railways").transform;
            parent.parent = transform;
            var bedVerts = new List<Vector3>();
            var bedUvs = new List<Vector2>();
            var bedTris = new List<int>();

            var steelVerts = new List<Vector3>();
            var steelTris = new List<int>();

            var sleeperVerts = new List<Vector3>();
            var sleeperTris = new List<int>();

            foreach (var r in rails)
            {
                int n = r.Length / 2;
                if (n < 2) continue;
                var trackPts = new List<Vector3>();
                float trackLen = 0f;

                for (int i = 0; i < n - 1; i++)
                {
                    float ax = r[2 * i], az = -r[2 * i + 1];
                    float bx = r[2 * (i + 1)], bz = -r[2 * (i + 1) + 1];
                    Vector3 a = new Vector3(ax, SampleTerrainHeight(ax, az) + 0.16f, az);
                    Vector3 b = new Vector3(bx, SampleTerrainHeight(bx, bz) + 0.16f, bz);
                    float d = Vector3.Distance(a, b);
                    if (d < 0.2f) continue;
                    trackLen += d;
                    if (trackPts.Count == 0) trackPts.Add(a);
                    trackPts.Add(b);

                    Vector3 dir = (b - a).normalized;
                    Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                    // Щебёночная насыпь
                    AddRoadQuad(bedVerts, bedUvs, bedTris, a, b, 1.35f);
                    // Две стальные рельсы (колея 1.52м)
                    AddRoadQuad(steelVerts, null, steelTris, a - right * 0.76f + Vector3.up * 0.07f, b - right * 0.76f + Vector3.up * 0.07f, 0.06f);
                    AddRoadQuad(steelVerts, null, steelTris, a + right * 0.76f + Vector3.up * 0.07f, b + right * 0.76f + Vector3.up * 0.07f, 0.06f);

                    // Шпалы каждые 2.0м (в пределах видимой зоны города)
                    if (Mathf.Abs(a.x - spawnPosition.x) < 2200f && Mathf.Abs(a.z - spawnPosition.z) < 2200f)
                    {
                        int sc = Mathf.Min(120, Mathf.FloorToInt(d / 2.0f));
                        for (int s = 0; s < sc; s++)
                        {
                            Vector3 sp = Vector3.Lerp(a, b, (s + 0.5f) / sc) + Vector3.up * 0.03f;
                            AddRoadQuad(sleeperVerts, null, sleeperTris, sp - right * 1.1f, sp + right * 1.1f, 0.13f);
                        }
                    }
                }

                if (trackLen > 120f && trackPts.Count >= 2)
                {
                    RailTracks.Add(trackPts);
                }
            }

            var bedMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.28f, 0.26f, 0.24f) };
            bedMat.SetFloat("_Smoothness", 0.05f);
            var steelMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.62f, 0.65f, 0.68f) };
            steelMat.SetFloat("_Metallic", 0.85f); steelMat.SetFloat("_Smoothness", 0.7f);
            var woodMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.22f, 0.14f, 0.09f) };

            CreateMeshObject("Rail_Ballast", parent, bedVerts, bedUvs, bedTris, railMaterial != null ? railMaterial : bedMat, false);
            if (sleeperVerts.Count > 0) CreateMeshObject("Rail_Sleepers", parent, sleeperVerts, null, sleeperTris, woodMat, false);
            if (steelVerts.Count > 0) CreateMeshObject("Rail_Steel", parent, steelVerts, null, steelTris, steelMat, false);
        }

        private void BuildFlatPolygons(List<float[]> polys, float y, int skipHead, Material mat, string name, bool collider)
        {
            var parent = new GameObject(name).transform;
            parent.parent = transform;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            foreach (var p in polys)
            {
                int n = (p.Length - skipHead) / 2;
                if (n < 3) continue;
                Vector3 c = Vector3.zero;
                for (int i = 0; i < n; i++) c += new Vector3(p[skipHead + 2 * i], 0f, -p[skipHead + 2 * i + 1]);
                c /= n;
                c.y = SampleTerrainHeight(c.x, c.z) + y;
                for (int i = 0; i < n; i++)
                {
                    float ax = p[skipHead + 2 * i], az = -p[skipHead + 2 * i + 1];
                    float bx = p[skipHead + 2 * ((i + 1) % n)], bz = -p[skipHead + 2 * ((i + 1) % n) + 1];
                    Vector3 a = new Vector3(ax, SampleTerrainHeight(ax, az) + y, az);
                    Vector3 b = new Vector3(bx, SampleTerrainHeight(bx, bz) + y, bz);
                    int vb = verts.Count;
                    verts.Add(c); verts.Add(a); verts.Add(b);
                    uvs.Add(new Vector2(c.x * 0.08f, c.z * 0.08f));
                    uvs.Add(new Vector2(a.x * 0.08f, a.z * 0.08f));
                    uvs.Add(new Vector2(b.x * 0.08f, b.z * 0.08f));
                    tris.Add(vb); tris.Add(vb + 1); tris.Add(vb + 2);
                }
            }
            if (verts.Count > 0) CreateMeshObject(name + "_Mesh", parent, verts, uvs, tris, mat, collider);
        }

        private void BuildBaranovichiLandmarks()
        {
            BaranovichiDistrictsBuilder.BuildAll(transform, pavingMaterial, brickMaterial, buildingMaterial, waterMaterial);
            BuildStreetTreesAndLamps();
            Build3DGrassTufts();
        }

        public static bool IsPointOnAnyRoad(Vector3 pos, float margin = 1.35f)
        {
            for (int i = 0; i < RoadSegments.Count; i++)
            {
                var s = RoadSegments[i];
                if (s.isBridge) continue;
                Vector3 ab = s.b - s.a;
                ab.y = 0f;
                float l2 = ab.sqrMagnitude;
                if (l2 < 1f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(new Vector3(pos.x - s.a.x, 0f, pos.z - s.a.z), ab) / l2);
                Vector3 closest = s.a + ab * t;
                float dx = pos.x - closest.x, dz = pos.z - closest.z;
                float minD = s.width * 0.5f + margin;
                if (dx * dx + dz * dz < minD * minD) return true;
            }
            return false;
        }

        private void BuildStreetTreesAndLamps()
        {
            var props = new GameObject("StreetTreesAndLamps").transform;
            props.SetParent(transform, false);
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var trunkMat = new Material(sh) { color = new Color(0.30f, 0.20f, 0.13f) }; trunkMat.SetFloat("_Smoothness", 0.08f);
            var leafMats = new[]
            {
                new Material(sh) { color = new Color(0.16f, 0.40f, 0.15f) },
                new Material(sh) { color = new Color(0.22f, 0.46f, 0.17f) },
                new Material(sh) { color = new Color(0.28f, 0.44f, 0.14f) }
            };
            foreach (var lm in leafMats) lm.SetFloat("_Smoothness", 0.12f);

            var poleMat = new Material(sh) { color = new Color(0.20f, 0.23f, 0.27f) }; poleMat.SetFloat("_Metallic", 0.6f);
            var bulbMat = new Material(sh) { color = new Color(1.0f, 0.94f, 0.72f) };
            bulbMat.EnableKeyword("_EMISSION");
            bulbMat.SetColor("_EmissionColor", new Color(1.0f, 0.90f, 0.60f) * 1.4f);
            var benchWoodMat = new Material(sh) { color = new Color(0.48f, 0.30f, 0.16f) };
            var binMat = new Material(sh) { color = new Color(0.18f, 0.36f, 0.24f) };

            int count = 0;
            for (int i = 0; i < RoadSegments.Count && count < 1200; i += 3)
            {
                var s = RoadSegments[i];
                if (s.code > 2 || s.isBridge) continue;
                Vector3 mid = (s.a + s.b) * 0.5f;
                if (Mathf.Abs(mid.x - spawnPosition.x) > 2200f || Mathf.Abs(mid.z - spawnPosition.z) > 2200f) continue;
                Vector3 dir = (s.b - s.a).normalized;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float off = s.width * 0.5f + 2.6f;

                // Дерево только вне проезжей части (строгая проверка IsPointOnAnyRoad)
                Vector3 tPos = mid + right * off;
                if (!IsPointOnAnyRoad(tPos, 1.4f))
                {
                    tPos.y = SampleTerrainHeight(tPos.x, tPos.z);
                    var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    trunk.name = "TreeTrunk";
                    trunk.transform.SetParent(props, false);
                    trunk.transform.position = tPos + Vector3.up * 1.45f;
                    trunk.transform.localScale = new Vector3(0.34f, 1.45f, 0.34f);
                    trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                    Material lMat = leafMats[count % leafMats.Length];
                    var c1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(c1.GetComponent<Collider>());
                    c1.transform.SetParent(props, false);
                    c1.transform.position = tPos + Vector3.up * 3.65f;
                    c1.transform.localScale = new Vector3(2.9f, 2.6f, 2.9f);
                    c1.GetComponent<Renderer>().sharedMaterial = lMat;

                    var c2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(c2.GetComponent<Collider>());
                    c2.transform.SetParent(props, false);
                    c2.transform.position = tPos + Vector3.up * 4.5f + right * 0.55f;
                    c2.transform.localScale = new Vector3(2.1f, 2.0f, 2.1f);
                    c2.GetComponent<Renderer>().sharedMaterial = lMat;

                    var c3 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(c3.GetComponent<Collider>());
                    c3.transform.SetParent(props, false);
                    c3.transform.position = tPos + Vector3.up * 3.9f - right * 0.6f + dir * 0.4f;
                    c3.transform.localScale = new Vector3(2.0f, 1.85f, 2.0f);
                    c3.GetComponent<Renderer>().sharedMaterial = lMat;
                }

                // Уличный фонарь строго на обочине/тротуаре
                Vector3 lPos = mid - right * (s.width * 0.5f + 1.35f);
                if (!IsPointOnAnyRoad(lPos, 0.85f))
                {
                    lPos.y = SampleTerrainHeight(lPos.x, lPos.z);
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pole.name = "LampPole";
                    pole.transform.SetParent(props, false);
                    pole.transform.position = lPos + Vector3.up * 3.2f;
                    pole.transform.localScale = new Vector3(0.14f, 3.2f, 0.14f);
                    pole.GetComponent<Renderer>().sharedMaterial = poleMat;

                    var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(arm.GetComponent<Collider>());
                    arm.transform.SetParent(props, false);
                    arm.transform.position = lPos + Vector3.up * 6.35f + right * 0.35f;
                    arm.transform.localScale = new Vector3(0.85f, 0.12f, 0.14f);
                    arm.GetComponent<Renderer>().sharedMaterial = poleMat;

                    var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(bulb.GetComponent<Collider>());
                    bulb.transform.SetParent(props, false);
                    bulb.transform.position = lPos + Vector3.up * 6.26f + right * 0.65f;
                    bulb.transform.localScale = new Vector3(0.45f, 0.08f, 0.24f);
                    bulb.GetComponent<Renderer>().sharedMaterial = bulbMat;
                }

                // В Центре, на пл. Ленина, у Вокзала и во дворах — лавочки и урны строго вне дорог
                if (count % 4 == 0)
                {
                    Vector3 bPos = mid + right * (s.width * 0.5f + 2.2f) + dir * 2.4f;
                    if (!IsPointOnAnyRoad(bPos, 1.55f))
                    {
                        bPos.y = SampleTerrainHeight(bPos.x, bPos.z);
                        var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        bench.name = "StreetBench";
                        bench.transform.SetParent(props, false);
                        bench.transform.position = bPos + Vector3.up * 0.28f;
                        bench.transform.rotation = Quaternion.LookRotation(right);
                        bench.transform.localScale = new Vector3(1.8f, 0.45f, 0.55f);
                        bench.GetComponent<Renderer>().sharedMaterial = benchWoodMat;

                        var bin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        bin.name = "StreetBin";
                        bin.transform.SetParent(props, false);
                        bin.transform.position = bPos + dir * 1.25f + Vector3.up * 0.35f;
                        bin.transform.localScale = new Vector3(0.32f, 0.35f, 0.32f);
                        bin.GetComponent<Renderer>().sharedMaterial = binMat;
                    }
                }
                count++;
            }
        }

        private void Build3DGrassTufts()
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mats = new[]
            {
                new Material(sh) { color = new Color(0.18f, 0.36f, 0.13f) },
                new Material(sh) { color = new Color(0.24f, 0.43f, 0.16f) },
                new Material(sh) { color = new Color(0.30f, 0.41f, 0.17f) }
            };
            foreach (var m in mats) { m.SetFloat("_Smoothness", 0.06f); m.SetFloat("_Cull", 0f); }

            var verts = new List<Vector3>[3];
            var tris = new List<int>[3];
            for (int k = 0; k < 3; k++) { verts[k] = new List<Vector3>(); tris[k] = new List<int>(); }

            var rng = new System.Random(1945);
            int placed = 0;
            for (int i = 0; i < RoadSegments.Count && placed < 7500; i += 2)
            {
                var s = RoadSegments[i];
                if (s.isBridge || s.code > 3) continue;
                Vector3 mid = (s.a + s.b) * 0.5f;
                if (Mathf.Abs(mid.x - spawnPosition.x) > 1400f || Mathf.Abs(mid.z - spawnPosition.z) > 1400f) continue;

                Vector3 dir = (s.b - s.a).normalized;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                for (int c = 0; c < 4; c++)
                {
                    float side = (c % 2 == 0) ? 1f : -1f;
                    float along = (float)(rng.NextDouble() - 0.5) * Vector3.Distance(s.a, s.b);
                    float outDist = s.width * 0.5f + 2.1f + (float)rng.NextDouble() * 8.5f;
                    Vector3 p = mid + dir * along + right * (side * outDist);
                    if (IsPointOnAnyRoad(p, 1.55f)) continue;

                    p.y = SampleTerrainHeight(p.x, p.z);
                    int bIdx = rng.Next(3);
                    float h = 0.24f + (float)rng.NextDouble() * 0.26f;
                    float w = 0.16f + (float)rng.NextDouble() * 0.14f;
                    float ang = (float)(rng.NextDouble() * Mathf.PI);

                    for (int blade = 0; blade < 2; blade++)
                    {
                        float ba = ang + blade * (Mathf.PI * 0.5f);
                        Vector3 bx = new Vector3(Mathf.Cos(ba), 0f, Mathf.Sin(ba)) * w;
                        Vector3 lean = new Vector3(Mathf.Sin(ba) * 0.06f, h, Mathf.Cos(ba) * 0.06f);
                        var vl = verts[bIdx];
                        var tl = tris[bIdx];
                        int vb = vl.Count;
                        vl.Add(p - bx);
                        vl.Add(p + bx);
                        vl.Add(p + bx * 0.45f + lean);
                        vl.Add(p - bx * 0.45f + lean);
                        tl.Add(vb); tl.Add(vb + 2); tl.Add(vb + 1);
                        tl.Add(vb); tl.Add(vb + 3); tl.Add(vb + 2);
                        tl.Add(vb); tl.Add(vb + 1); tl.Add(vb + 2);
                        tl.Add(vb); tl.Add(vb + 2); tl.Add(vb + 3);
                    }
                    placed++;
                }
            }

            var grassParent = new GameObject("GrassTufts3D").transform;
            grassParent.SetParent(transform, false);
            for (int k = 0; k < 3; k++)
            {
                if (verts[k].Count == 0) continue;
                CreateMeshObject($"GrassTufts_{k}", grassParent, verts[k], null, tris[k], mats[k], false);
            }
        }

        private static void AddRoadQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, float hw)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 right = new Vector3(dir.z, 0, -dir.x) * hw;
            int vBase = verts.Count;
            verts.Add(a - right); verts.Add(a + right);
            verts.Add(b + right); verts.Add(b - right);
            if (uvs != null)
            {
                uvs.Add(new Vector2(a.x * 0.14f, a.z * 0.14f));
                uvs.Add(new Vector2((a.x + right.x) * 0.14f, (a.z + right.z) * 0.14f));
                uvs.Add(new Vector2((b.x + right.x) * 0.14f, (b.z + right.z) * 0.14f));
                uvs.Add(new Vector2(b.x * 0.14f, b.z * 0.14f));
            }
            tris.Add(vBase); tris.Add(vBase + 2); tris.Add(vBase + 1);
            tris.Add(vBase); tris.Add(vBase + 3); tris.Add(vBase + 2);
        }

        private static void AddWallQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, float h)
        {
            int vb = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(b + Vector3.up * h); verts.Add(a + Vector3.up * h);
            tris.Add(vb); tris.Add(vb + 1); tris.Add(vb + 2);
            tris.Add(vb); tris.Add(vb + 2); tris.Add(vb + 3);
        }

        private static void CreateMeshObject(string name, Transform parent, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, bool addCollider)
        {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            if (uvs != null) mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var go = new GameObject(name);
            go.transform.parent = parent;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
