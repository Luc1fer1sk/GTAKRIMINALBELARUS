using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Заполняет город Барановичи автомобилями и живыми NPC вокруг игрока
    /// и динамически переносит уехавших трафик-ботов поближе (как в GTA).
    /// </summary>
    public class CityPopulator : MonoBehaviour
    {
        [Header("Blender Smooth Car Prefabs (.fbx)")]
        public GameObject[] realCarPrefabs;

        [Header("Rigged Mixamo Character Prefabs (.glb)")]
        public GameObject[] characterPrefabs;

        [Header("Fallback Legacy Prefabs")]
        public GameObject[] carPrefabs;

        public int vehicleCount = 110;
        public int npcCount = 110;

        private Transform player;
        private readonly List<CityTrafficCar> trafficCars = new List<CityTrafficCar>();
        private readonly List<BaranovichiNPC> cityNpcs = new List<BaranovichiNPC>();
        private float streamTimer = 0f;

        private void Start()
        {
            var pGo = GameObject.Find("DanilMelnik");
            if (pGo != null) player = pGo.transform;
            SpawnVehicles();
            SpawnNPCs();
            TrainAndBusSystem.SpawnTrainsAndBuses(transform);
            BaranovichiJobsSystem.SpawnAllJobs(transform);
            BaranovichiAudioSystem.EnsureExists(transform);
            TrafficLightsAndNightSystem.Spawn(transform);
            PsychWardAndMenuSystem.EnsureExists(transform);
            WeatherAndTimeSystem.EnsureExists(transform);
        }

        private void Update()
        {
            if (player == null) return;
            streamTimer -= Time.deltaTime;
            if (streamTimer > 0f) return;
            streamTimer = 1.5f;

            var nodes = BaranovichiCityLoader.RoadNodes;
            if (nodes.Count > 0)
            {
                foreach (var tc in trafficCars)
                {
                    if (tc == null) continue;
                    var ctrl = tc.GetComponent<CarPhysicsController>();
                    if (ctrl != null && ctrl.isPlayerDriving) continue;
                    if (Vector3.Distance(tc.transform.position, player.position) > 390f)
                    {
                        for (int tries = 0; tries < 10; tries++)
                        {
                            var node = nodes[Random.Range(0, nodes.Count)];
                            if (node.edges.Count == 0) continue;
                            float d = Vector3.Distance(node.pos, player.position);
                            if (d > 110f && d < 320f)
                            {
                                var edge = node.edges[0];
                                Vector3 dir = (edge.to.pos - node.pos).normalized;
                                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                                float laneOff = edge.width < 5.5f ? 0f : edge.width < 11.5f ? edge.width * 0.24f : edge.width * 0.35f;
                                tc.transform.SetPositionAndRotation(node.pos + right * laneOff + Vector3.up * 0.14f, Quaternion.LookRotation(dir));
                                tc.currentNode = node;
                                tc.targetNode = edge.to;
                                tc.laneOffset = laneOff;
                                tc.edgeCode = edge.code;
                                break;
                            }
                        }
                    }
                }
            }

            var segs = BaranovichiCityLoader.RoadSegments;
            if (segs.Count > 0)
            {
                foreach (var npc in cityNpcs)
                {
                    if (npc == null || npc.health <= 0f || npc.role == NPCRole.OPG) continue;
                    if (Vector3.Distance(npc.transform.position, player.position) > 260f)
                    {
                        for (int tries = 0; tries < 10; tries++)
                        {
                            var s = segs[Random.Range(0, segs.Count)];
                            Vector3 mid = (s.a + s.b) * 0.5f;
                            float d = Vector3.Distance(mid, player.position);
                            if (d > 55f && d < 200f)
                            {
                                Vector3 dir = (s.b - s.a).normalized;
                                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                                npc.RelocateTo(mid + right * (s.width * 0.5f + 1.15f) + Vector3.up * 0.16f);
                                break;
                            }
                        }
                    }
                }
            }
        }

        private GameObject SpawnSingleCar(string name, int variantIdx, Color paint, Vector3 pos, Quaternion rot)
        {
            if (realCarPrefabs != null && realCarPrefabs.Length > 0)
            {
                var valid = new List<GameObject>();
                foreach (var p in realCarPrefabs)
                {
                    if (p != null && !p.name.Contains("Ferrari")) valid.Add(p);
                }
                if (valid.Count > 0)
                {
                    var prefab = valid[variantIdx % valid.Count];
                    var go = Instantiate(prefab, pos, rot);
                    go.name = name;
                    bool isVan = prefab.name.Contains("Sprinter");
                    bool isSuv = prefab.name.Contains("Geely");
                    RealisticCarBuilder.AttachWheelPhysics(go, isVan, isSuv, paint);
                    return go;
                }
            }
            VehicleKind kind = (VehicleKind)(variantIdx % 6);
            return RealisticCarBuilder.BuildCar(name, kind, paint, pos, rot);
        }

        private void SpawnVehicles()
        {
            var allNodes = BaranovichiCityLoader.RoadNodes;
            if (allNodes.Count == 0) return;

            var paints = RealisticCarBuilder.DiversePaints;
            Vector3 pPos = player != null ? player.position : new Vector3(-104f, 0f, 20f);

            if (player != null)
            {
                Vector3 c1 = pPos + new Vector3(4.5f, 0f, 4f); c1.y = BaranovichiCityLoader.SampleTerrainHeight(c1.x, c1.z) + 0.14f;
                Vector3 c2 = pPos + new Vector3(8.5f, 0f, 6f); c2.y = BaranovichiCityLoader.SampleTerrainHeight(c2.x, c2.z) + 0.14f;
                Vector3 c3 = pPos + new Vector3(-7.2f, 0f, 4.5f); c3.y = BaranovichiCityLoader.SampleTerrainHeight(c3.x, c3.z) + 0.14f;
                Vector3 c4 = pPos + new Vector3(-8.8f, 0f, 5.5f); c4.y = BaranovichiCityLoader.SampleTerrainHeight(c4.x, c4.z) + 0.14f;
                SpawnSingleCar("PlayerStart_Passat", 0, paints[1], c1, Quaternion.Euler(0, -15f, 0));
                SpawnSingleCar("PlayerStart_BMW", 1, paints[3], c2, Quaternion.Euler(0, 20f, 0));
                RealisticCarBuilder.BuildCar("PlayerStart_Scooter", VehicleKind.Scooter, paints[2], c3, Quaternion.Euler(0, 35f, 0));
                RealisticCarBuilder.BuildCar("PlayerStart_Bike", VehicleKind.Bike, paints[0], c4, Quaternion.Euler(0, -25f, 0));
            }

            var nearNodes = new List<BaranovichiCityLoader.RoadNode>();
            foreach (var n in allNodes)
            {
                if (n.edges.Count > 0 && Vector3.Distance(n.pos, pPos) < 550f) nearNodes.Add(n);
            }
            if (nearNodes.Count == 0) nearNodes = allNodes;

            int spawned = 0;
            int step = Mathf.Max(1, nearNodes.Count / vehicleCount);
            for (int i = 0; i < nearNodes.Count && spawned < vehicleCount; i += step)
            {
                var node = nearNodes[i];
                if (node.edges.Count == 0) continue;
                var edge = node.edges[0];
                Vector3 dir = (edge.to.pos - node.pos).normalized;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float laneOff = edge.width < 5.5f ? 0f : edge.width < 11.5f ? edge.width * 0.24f : edge.width * 0.35f;
                Vector3 pos = node.pos + right * laneOff + dir * 2.5f + Vector3.up * 0.12f;

                Color paint = paints[(spawned * 5 + 1) % paints.Length];
                GameObject carGo;
                if (spawned % 9 == 4) carGo = RealisticCarBuilder.BuildCar($"Car_Police_{spawned}", VehicleKind.Police, Color.white, pos, Quaternion.LookRotation(dir));
                else if (spawned % 11 == 7) carGo = RealisticCarBuilder.BuildCar($"Car_Amb_{spawned}", VehicleKind.Ambulance, Color.white, pos, Quaternion.LookRotation(dir));
                else carGo = SpawnSingleCar($"Car_City_{spawned}", spawned, paint, pos, Quaternion.LookRotation(dir));

                var rb = carGo.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;

                var traffic = carGo.AddComponent<CityTrafficCar>();
                traffic.currentNode = node;
                traffic.targetNode = edge.to;
                traffic.laneOffset = laneOff;
                traffic.edgeCode = edge.code;
                trafficCars.Add(traffic);

                // Сажаем водителя-NPC внутрь каждой машины трафика (при угоне Данил его выкинет)
                var carCtrl = carGo.GetComponent<CarPhysicsController>();
                if (carCtrl != null)
                {
                    NPCRole drvRole = spawned % 9 == 4 ? NPCRole.Police : spawned % 11 == 7 ? NPCRole.Medic : NPCRole.Civil;
                    var drvGo = new GameObject($"Driver_{drvRole}_{spawned}");
                    drvGo.transform.position = pos;
                    CharacterVisualBuilder.BuildHumanVisual(drvGo.transform, drvRole, false);
                    var drvCol = drvGo.AddComponent<CapsuleCollider>();
                    drvCol.center = new Vector3(0f, 0.9f, 0f);
                    drvCol.height = 1.8f;
                    drvCol.radius = 0.35f;
                    var drvNpc = drvGo.AddComponent<BaranovichiNPC>();
                    drvNpc.role = drvRole;
                    carCtrl.npcDriver = drvNpc;
                    drvNpc.SetBoardedCar(carCtrl, 0);
                    cityNpcs.Add(drvNpc);
                }
                spawned++;
            }

            SpawnParkedAndCourtyardVehicles(paints);
        }

        private void SpawnParkedAndCourtyardVehicles(Color[] paints)
        {
            var segs = BaranovichiCityLoader.RoadSegments;
            if (segs.Count == 0) return;

            int parkedCount = 0;
            int yardCount = 0;
            int step = Mathf.Max(1, segs.Count / 65);
            for (int i = 0; i < segs.Count; i += step)
            {
                var s = segs[i];
                if (s.code > 2) continue;
                Vector3 dir = (s.b - s.a).normalized;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                Vector3 mid = Vector3.Lerp(s.a, s.b, 0.5f);

                // Машины на обочине дорог и парковках
                if (parkedCount < 28)
                {
                    float side = (parkedCount % 2 == 0) ? 1f : -1f;
                    Vector3 pPos = mid + right * (side * (s.width * 0.5f + 0.65f));
                    pPos.y = BaranovichiCityLoader.SampleTerrainHeight(pPos.x, pPos.z) + 0.14f;
                    if (!Physics.CheckSphere(pPos + Vector3.up * 1.1f, 1.8f))
                    {
                        Color paint = paints[(parkedCount * 3 + 2) % paints.Length];
                        SpawnSingleCar($"Parked_Car_{parkedCount}", parkedCount, paint, pPos, Quaternion.LookRotation(dir * side));
                        parkedCount++;
                    }
                }

                // Велосипеды и электросамокаты во дворах
                if (yardCount < 26)
                {
                    float side = (yardCount % 2 == 0) ? -1f : 1f;
                    Vector3 yPos = mid + right * (side * (s.width * 0.5f + 10.5f));
                    yPos = BaranovichiNPC.EnsureOffRoad(yPos);
                    yPos.y = BaranovichiCityLoader.SampleTerrainHeight(yPos.x, yPos.z) + 0.14f;
                    if (!Physics.CheckSphere(yPos + Vector3.up * 0.85f, 1.2f))
                    {
                        bool isScooter = yardCount % 2 == 0;
                        VehicleKind k = isScooter ? VehicleKind.Scooter : VehicleKind.Bike;
                        RealisticCarBuilder.BuildCar(isScooter ? $"Yard_Scooter_{yardCount}" : $"Yard_Bike_{yardCount}",
                            k, paints[yardCount % paints.Length], yPos, Quaternion.Euler(0, (yardCount * 47) % 360, 0));
                        yardCount++;
                    }
                }
            }
        }

        private void SpawnNPCs()
        {
            var allSegs = BaranovichiCityLoader.RoadSegments;
            if (allSegs.Count == 0) return;

            Vector3 pPos = player != null ? player.position : new Vector3(-104f, 0f, 20f);
            var nearSegs = new List<BaranovichiCityLoader.RoadSegment>();
            foreach (var s in allSegs)
            {
                if (Vector3.Distance((s.a + s.b) * 0.5f, pPos) < 420f) nearSegs.Add(s);
            }
            if (nearSegs.Count == 0) nearSegs = allSegs;

            NPCRole[] roles = { NPCRole.Civil, NPCRole.Civil, NPCRole.Civil, NPCRole.Police, NPCRole.Medic, NPCRole.Fire };
            int step = Mathf.Max(1, nearSegs.Count / npcCount);
            int spawned = 0;
            for (int i = 0; i < nearSegs.Count && spawned < npcCount; i += step)
            {
                var s = nearSegs[i];
                Vector3 dir = (s.b - s.a).normalized;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float side = (spawned % 2 == 0) ? 1f : -1f;
                Vector3 pos = Vector3.Lerp(s.a, s.b, 0.5f) + right * (side * (s.width * 0.5f + 1.85f));
                pos = BaranovichiNPC.EnsureOffRoad(pos);
                pos.y = BaranovichiCityLoader.SampleTerrainHeight(pos.x, pos.z) + 0.16f;

                NPCRole role = roles[spawned % roles.Length];
                var go = new GameObject($"NPC_{role}_{spawned}");
                go.transform.position = pos;

                // Всегда используем анимированные 3D-модели в реальной одежде (без серых роботов Xbot)
                CharacterVisualBuilder.BuildHumanVisual(go.transform, role, false);

                var col = go.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.9f, 0f);
                col.height = 1.8f;
                col.radius = 0.35f;

                var npc = go.AddComponent<BaranovichiNPC>();
                npc.role = role;
                cityNpcs.Add(npc);
                spawned++;
            }
        }
    }
}
