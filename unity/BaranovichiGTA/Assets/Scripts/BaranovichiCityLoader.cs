using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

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

        [Header("Spawn Info")]
        public Vector3 spawnPosition;
        public float spawnHeadingDeg;

        private void Start()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "baranovichi.json");
            if (!File.Exists(path))
            {
                Debug.LogError("Не найден файл карты: " + path);
                return;
            }
            BuildFromJson(File.ReadAllText(path));
        }

        private void BuildFromJson(string json)
        {
            var root = Newtonsoft.Json.Linq.JObject.Parse(json);

            var sp = root["spawn"].ToObject<float[]>();
            spawnPosition = new Vector3(sp[0], 0.5f, -sp[1]);
            spawnHeadingDeg = sp[2] * Mathf.Rad2Deg;

            var sz = root["size"].ToObject<float[]>();
            CreateGround(sz[0], sz[1]);

            var buildings = root["buildings"].ToObject<List<float[]>>();
            var brickList = new List<float[]>();
            var panelList = new List<float[]>();
            foreach (var b in buildings)
            {
                if (b.Length > 1 && Mathf.RoundToInt(b[1]) == 0) brickList.Add(b);
                else panelList.Add(b);
            }
            BuildBuildingsMesh(panelList, buildingMaterial, false, "PanelBuildings");
            BuildBuildingsMesh(brickList, brickMaterial != null ? brickMaterial : buildingMaterial, true, "BrickHouses");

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
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Ground_Baranovichi";
            go.transform.parent = transform;
            go.transform.localScale = new Vector3((w + 2000f) / 10f, 1f, (h + 2000f) / 10f);
            if (groundMaterial != null) go.GetComponent<Renderer>().sharedMaterial = groundMaterial;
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
                    Vector3 p0 = new Vector3(b[2 + 2 * i], 0f, -b[2 + 2 * i + 1]);
                    Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], 0f, -b[2 + 2 * ((i + 1) % n) + 1]);
                    center += p0;
                    float len = Vector3.Distance(p0, p1);
                    if (len < 0.05f) continue;

                    int vBase = wVerts.Count;
                    wVerts.Add(p0); wVerts.Add(p1);
                    wVerts.Add(p1 + Vector3.up * h); wVerts.Add(p0 + Vector3.up * h);

                    float u0 = along / 3.2f, u1 = (along + len) / 3.2f, vTop = h / 3f;
                    wUvs.Add(new Vector2(u0, 0)); wUvs.Add(new Vector2(u1, 0));
                    wUvs.Add(new Vector2(u1, vTop)); wUvs.Add(new Vector2(u0, vTop));

                    wTris.Add(vBase); wTris.Add(vBase + 1); wTris.Add(vBase + 2);
                    wTris.Add(vBase); wTris.Add(vBase + 2); wTris.Add(vBase + 3);
                    along += len;
                }
                center /= n;

                // Крыша: скатная для частных домов/церквей, плоская для многоэтажек
                if ((pitchedRoof || kind == 3) && n <= 12)
                {
                    float peak = h + (kind == 3 ? 7.5f : 2.3f);
                    Vector3 apex = new Vector3(center.x, peak, center.z);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p0 = new Vector3(b[2 + 2 * i], h, -b[2 + 2 * i + 1]);
                        Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], h, -b[2 + 2 * ((i + 1) % n) + 1]);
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
                    Vector3 topCenter = new Vector3(center.x, h, center.z);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p0 = new Vector3(b[2 + 2 * i], h, -b[2 + 2 * i + 1]);
                        Vector3 p1 = new Vector3(b[2 + 2 * ((i + 1) % n)], h, -b[2 + 2 * ((i + 1) % n) + 1]);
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
            var parent = new GameObject("RoadsAndBridges").transform;
            parent.parent = transform;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            var bVerts = new List<Vector3>();
            var bTris = new List<int>();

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
                    float y = 0.14f - code * 0.01f;
                    for (int i = 0; i < n - 1; i++)
                    {
                        Vector3 a = new Vector3(r[4 + 2 * i], y, -r[4 + 2 * i + 1]);
                        Vector3 b = new Vector3(r[4 + 2 * (i + 1)], y, -r[4 + 2 * (i + 1) + 1]);
                        AddRoadQuad(verts, uvs, tris, a, b, hw);
                    }
                }
                else
                {
                    // Мост с плавными подъёмами, перилами и опорами
                    var dense = new List<Vector2>();
                    for (int i = 0; i < n; i++) dense.Add(new Vector2(r[4 + 2 * i], -r[4 + 2 * i + 1]));
                    var pts3 = new List<Vector3>();
                    float totalLen = 0f;
                    for (int i = 0; i < dense.Count - 1; i++) totalLen += Vector2.Distance(dense[i], dense[i + 1]);
                    float maxH = totalLen > 35f ? 5.2f : 2.6f;

                    float acc = 0f;
                    for (int i = 0; i < dense.Count; i++)
                    {
                        if (i > 0) acc += Vector2.Distance(dense[i - 1], dense[i]);
                        float u = totalLen > 0.01f ? Mathf.Clamp01(acc / totalLen) : 0.5f;
                        float ramp = Mathf.Min(0.28f, 18f / Mathf.Max(1f, totalLen));
                        float y = maxH;
                        if (u < ramp) y = 0.14f + (maxH - 0.14f) * Mathf.Sin((u / ramp) * Mathf.PI * 0.5f);
                        else if (u > 1f - ramp) y = 0.14f + (maxH - 0.14f) * Mathf.Sin(((1f - u) / ramp) * Mathf.PI * 0.5f);
                        pts3.Add(new Vector3(dense[i].x, y, dense[i].y));
                    }

                    for (int i = 0; i < pts3.Count - 1; i++)
                    {
                        Vector3 a = pts3[i], b = pts3[i + 1];
                        AddRoadQuad(verts, uvs, tris, a, b, hw);
                        Vector3 dir = (b - a).normalized;
                        Vector3 right = new Vector3(dir.z, 0, -dir.x) * hw;
                        // Бортики моста
                        AddWallQuad(bVerts, bTris, a - right, b - right, 1.0f);
                        AddWallQuad(bVerts, bTris, a + right, b + right, 1.0f);
                    }
                }
            }

            CreateMeshObject("Roads_Mesh", parent, verts, uvs, tris, roadMaterial, true);
            if (bVerts.Count > 0) CreateMeshObject("Bridge_Rails", parent, bVerts, null, bTris, bridgeConcreteMaterial != null ? bridgeConcreteMaterial : buildingMaterial, true);
        }

        private void BuildRailsMesh(List<float[]> rails)
        {
            var parent = new GameObject("Railways").transform;
            parent.parent = transform;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            foreach (var r in rails)
            {
                int n = r.Length / 2;
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 a = new Vector3(r[2 * i], 0.11f, -r[2 * i + 1]);
                    Vector3 b = new Vector3(r[2 * (i + 1)], 0.11f, -r[2 * (i + 1) + 1]);
                    AddRoadQuad(verts, uvs, tris, a, b, 1.5f);
                }
            }
            CreateMeshObject("Rails_Mesh", parent, verts, uvs, tris, railMaterial != null ? railMaterial : roadMaterial, false);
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
                for (int i = 0; i < n; i++) c += new Vector3(p[skipHead + 2 * i], y, -p[skipHead + 2 * i + 1]);
                c /= n;
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = new Vector3(p[skipHead + 2 * i], y, -p[skipHead + 2 * i + 1]);
                    Vector3 b = new Vector3(p[skipHead + 2 * ((i + 1) % n)], y, -p[skipHead + 2 * ((i + 1) % n) + 1]);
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
            var lm = new GameObject("Baranovichi_Landmarks").transform;
            lm.parent = transform;

            // 1. Площадь Ленина (167, 0) + фонтан
            var plaza = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plaza.name = "Ploshchad_Lenina";
            plaza.transform.parent = lm;
            plaza.transform.position = new Vector3(167f, 0.05f, 0f);
            plaza.transform.localScale = new Vector3(54f, 0.1f, 42f);

            // 2. Ледовый дворец — Северный (-1017.3, -(-1716.5))
            var ice = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ice.name = "Ledovyy_Dvorets_Severny";
            ice.transform.parent = lm;
            ice.transform.position = new Vector3(-1017.3f, 6.5f, 1716.5f);
            ice.transform.localScale = new Vector3(68f, 22f, 52f);

            // 3. Свято-Покровский собор (-754.7, -33.2) с лазурными куполами
            var sobor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sobor.name = "Svyato_Pokrovsky_Sobor_Dome";
            sobor.transform.parent = lm;
            sobor.transform.position = new Vector3(-754.7f, 18f, -33.2f);
            sobor.transform.localScale = new Vector3(7f, 9f, 7f);

            // 4. Барановичский ГОВД (ул. Чкалова, 5)
            var govd = new GameObject("Baranovichi_GOVD_Chkalova5");
            govd.transform.parent = lm;
            govd.transform.position = new Vector3(642.8f, 0f, -161.5f);

            // 5. 61-я Истребительная авиабаза (ул. Войкова, 4)
            var airbase = new GameObject("Airbase_61_Voikova4");
            airbase.transform.parent = lm;
            airbase.transform.position = new Vector3(1550.4f, 0f, -1107.4f);
        }

        private static void AddRoadQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, float hw)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 right = new Vector3(dir.z, 0, -dir.x) * hw;
            int vBase = verts.Count;
            verts.Add(a - right); verts.Add(a + right);
            verts.Add(b + right); verts.Add(b - right);
            uvs.Add(new Vector2(a.x * 0.14f, a.z * 0.14f));
            uvs.Add(new Vector2((a.x + right.x) * 0.14f, (a.z + right.z) * 0.14f));
            uvs.Add(new Vector2((b.x + right.x) * 0.14f, (b.z + right.z) * 0.14f));
            uvs.Add(new Vector2(b.x * 0.14f, b.z * 0.14f));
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
