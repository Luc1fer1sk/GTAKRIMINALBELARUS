using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Загружает реальную карту Барановичей (StreamingAssets/baranovichi.json)
    /// и строит 3D-город в Unity с дорогами, 25 мостами, зданиями и коллайдерами.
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

        [Header("Spawn Info")]
        public Vector3 spawnPosition;
        public float spawnHeadingDeg;

        [Serializable]
        private class MapData
        {
            public string name;
            public float[] size;
            public float[] spawn;
            public string[] names;
            public List<float[]> buildings;
            public List<float[]> roads;
            public List<float[]> rails;
            public List<float[]> water;
            public List<float[]> green;
        }

        private void Start()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "baranovichi.json");
            if (!File.Exists(path))
            {
                Debug.LogError("Не найден файл карты: " + path);
                return;
            }

            // Используем Newtonsoft.Json (или JsonUtility-обёртку, если подключён com.unity.nuget.newtonsoft-json)
            string json = File.ReadAllText(path);
            BuildFromJson(json);
        }

        private void BuildFromJson(string json)
        {
            // Простой парсер через Newtonsoft.Json (добавляется в Packages/manifest.json)
            var root = Newtonsoft.Json.Linq.JObject.Parse(json);

            var sp = root["spawn"].ToObject<float[]>();
            spawnPosition = new Vector3(sp[0], 0.5f, -sp[1]);
            spawnHeadingDeg = sp[2] * Mathf.Rad2Deg;

            var sz = root["size"].ToObject<float[]>();
            CreateGround(sz[0], sz[1]);

            var buildings = root["buildings"].ToObject<List<float[]>>();
            // Разделяем частные дома (kind==0 -> кирпич) и многоэтажки (панель/штукатурка)
            var brickList = new List<float[]>();
            var panelList = new List<float[]>();
            foreach (var b in buildings)
            {
                if (b.Length > 1 && Mathf.RoundToInt(b[1]) == 0) brickList.Add(b);
                else panelList.Add(b);
            }
            BuildBuildingsMesh(panelList, buildingMaterial, "PanelBuildings");
            BuildBuildingsMesh(brickList, brickMaterial != null ? brickMaterial : buildingMaterial, "BrickHouses");

            var roads = root["roads"].ToObject<List<float[]>>();
            BuildRoadsMesh(roads);

            Debug.Log($"Барановичи загружены в Unity: {buildings.Count} зданий (кирпич + панель), {roads.Count} дорог.");
        }

        private void CreateGround(float w, float h)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Ground_Baranovichi";
            go.transform.parent = transform;
            go.transform.localScale = new Vector3((w + 2000f) / 10f, 1f, (h + 2000f) / 10f);
            if (groundMaterial != null) go.GetComponent<Renderer>().sharedMaterial = groundMaterial;
        }

        private void BuildBuildingsMesh(List<float[]> buildings, Material mat, string groupName)
        {
            // Объединяем здания в чанки и вешаем точный MeshCollider (чтобы коллайдер 100% совпадал со стеной и крышей)
            var parent = new GameObject(groupName).transform;
            parent.parent = transform;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int chunkIdx = 0;

            void FlushChunk()
            {
                if (verts.Count == 0) return;
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();

                var go = new GameObject($"{groupName}_Chunk_{chunkIdx++}");
                go.transform.parent = parent;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                go.AddComponent<MeshCollider>().sharedMesh = mesh;

                verts.Clear(); uvs.Clear(); tris.Clear();
            }

            foreach (var b in buildings)
            {
                float h = b[0];
                int n = (b.Length - 2) / 2;
                if (n < 3) continue;

                float along = 0f;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    // Инвертируем Z, т.к. в Unity +Z = север (левосторонняя система), а в Three.js -Z = север
                    Vector3 p0 = new Vector3(b[2 + 2 * i], 0f, -b[2 + 2 * i + 1]);
                    Vector3 p1 = new Vector3(b[2 + 2 * j], 0f, -b[2 + 2 * j + 1]);
                    float len = Vector3.Distance(p0, p1);
                    if (len < 0.05f) continue;

                    int vBase = verts.Count;
                    verts.Add(p0);
                    verts.Add(p1);
                    verts.Add(p1 + Vector3.up * h);
                    verts.Add(p0 + Vector3.up * h);

                    float u0 = along / 3.2f, u1 = (along + len) / 3.2f, vTop = h / 3f;
                    uvs.Add(new Vector2(u0, 0));
                    uvs.Add(new Vector2(u1, 0));
                    uvs.Add(new Vector2(u1, vTop));
                    uvs.Add(new Vector2(u0, vTop));

                    tris.Add(vBase); tris.Add(vBase + 1); tris.Add(vBase + 2);
                    tris.Add(vBase); tris.Add(vBase + 2); tris.Add(vBase + 3);
                    along += len;
                }

                if (verts.Count > 45000) FlushChunk();
            }
            FlushChunk();
        }

        private void BuildRoadsMesh(List<float[]> roads)
        {
            var parent = new GameObject("Roads").transform;
            parent.parent = transform;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            foreach (var r in roads)
            {
                int code = (int)r[0];
                float width = r[1];
                bool isBridge = r[3] > 0.5f;
                float hw = width * 0.5f;
                int n = (r.Length - 4) / 2;
                if (n < 2) continue;

                float y = isBridge ? 4.5f : (0.14f - code * 0.01f);
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 a = new Vector3(r[4 + 2 * i], y, -r[4 + 2 * i + 1]);
                    Vector3 b = new Vector3(r[4 + 2 * (i + 1)], y, -r[4 + 2 * (i + 1) + 1]);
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
            }

            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var go = new GameObject("Roads_Mesh");
            go.transform.parent = parent;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = roadMaterial != null ? roadMaterial : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
