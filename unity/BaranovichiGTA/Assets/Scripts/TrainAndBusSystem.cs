using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Движущийся поезд БЧ (локомотив + 3 пассажирских вагона) по реальным ЖД-путям Барановичей
    /// и маршрутные городские автобусы МАЗ-103 с остановками и посадкой пассажиром (B / F).
    /// </summary>
    public static class TrainAndBusSystem
    {
        public static readonly List<Vector3> BusStopPositions = new List<Vector3>();
        public static readonly List<string> BusStopNames = new List<string>();

        public static void SpawnTrainsAndBuses(Transform parent)
        {
            var root = new GameObject("Trains_And_Buses").transform;
            root.SetParent(parent, false);

            SpawnTrains(root);
            SpawnBusStopsAndBuses(root);
        }

        private static void SpawnTrains(Transform root)
        {
            var tracks = new List<List<Vector3>>(BaranovichiCityLoader.RailTracks);
            if (tracks.Count == 0) return;

            // Берём 2 самые длинные ЖД-ветки (в т.ч. через Барановичи-Полесские / Центральные)
            tracks.Sort((a, b) => TrackLength(b).CompareTo(TrackLength(a)));
            int count = Mathf.Min(2, tracks.Count);
            for (int t = 0; t < count; t++)
            {
                var trk = tracks[t];
                var trainGo = new GameObject($"BCh_Train_{t + 1}");
                trainGo.transform.SetParent(root, false);
                var tc = trainGo.AddComponent<TrainController>();
                tc.Init(trk, 16.5f + t * 2.5f);
            }
        }

        private static float TrackLength(List<Vector3> pts)
        {
            float len = 0f;
            for (int i = 0; i < pts.Count - 1; i++) len += Vector3.Distance(pts[i], pts[i + 1]);
            return len;
        }

        private static void SpawnBusStopsAndBuses(Transform root)
        {
            BusStopPositions.Clear();
            BusStopNames.Clear();

            var targets = new (string name, Vector3 hint)[]
            {
                ("Ост. Пл. Ленина", new Vector3(0f, 0f, 0f)),
                ("Ост. ГОВД (ул. Чкалова)", new Vector3(-250f, 0f, 165f)),
                ("Ост. Вокзал Полесские", new Vector3(950f, 0f, -680f)),
                ("Ост. Ледовый дворец", new Vector3(-920f, 0f, 1520f)),
                ("Ост. Текстильный", new Vector3(1560f, 0f, 1480f)),
                ("Ост. Боровки", new Vector3(2950f, 0f, -1700f))
            };

            var segs = BaranovichiCityLoader.RoadSegments;
            if (segs.Count == 0) return;

            var glassMat = MakeMat(new Color(0.18f, 0.34f, 0.45f, 0.5f), 0.85f, 0.2f);
            var metalMat = MakeMat(new Color(0.22f, 0.24f, 0.27f), 0.4f, 0.5f);
            var signMat = MakeMat(new Color(0.95f, 0.78f, 0.08f), 0.3f, 0.1f);

            foreach (var t in targets)
            {
                // Находим ближайший крупный дорожный сегмент для остановки
                float bestD = float.MaxValue;
                Vector3 stopPos = t.hint;
                Vector3 stopRight = Vector3.right;
                Vector3 stopFwd = Vector3.forward;

                foreach (var s in segs)
                {
                    if (s.code > 2) continue;
                    Vector3 mid = (s.a + s.b) * 0.5f;
                    float d = Vector3.Distance(mid, t.hint);
                    if (d < bestD)
                    {
                        bestD = d;
                        stopFwd = (s.b - s.a).normalized;
                        stopRight = new Vector3(stopFwd.z, 0f, -stopFwd.x);
                        stopPos = mid + stopRight * (s.width * 0.5f + 1.6f);
                    }
                }
                stopPos.y = 0.14f;
                BusStopPositions.Add(stopPos);
                BusStopNames.Add(t.name);

                // Павильон остановки
                var stopGo = new GameObject(t.name);
                stopGo.transform.SetParent(root, false);
                stopGo.transform.position = stopPos;
                stopGo.transform.rotation = Quaternion.LookRotation(-stopRight);
                Box("ShelterBack", stopGo.transform, new Vector3(0f, 1.35f, -0.7f), new Vector3(3.8f, 2.4f, 0.12f), glassMat);
                Box("ShelterRoof", stopGo.transform, new Vector3(0f, 2.55f, 0f), new Vector3(4.1f, 0.14f, 1.7f), metalMat);
                Box("Bench", stopGo.transform, new Vector3(0f, 0.48f, -0.35f), new Vector3(2.6f, 0.10f, 0.45f), metalMat);
                Box("SignPost", stopGo.transform, new Vector3(2.2f, 1.4f, 0.4f), new Vector3(0.08f, 2.8f, 0.08f), metalMat);
                Box("SignBoard", stopGo.transform, new Vector3(2.2f, 2.55f, 0.4f), new Vector3(0.55f, 0.55f, 0.08f), signMat);
            }

            if (BusStopPositions.Count < 2) return;

            // Спавним 3 маршрутных автобуса МАЗ-103
            string[] routes = { "№1 Центр — Вокзал — Северный", "№7 Центр — Текстильный", "№14 ГОВД — Боровки" };
            for (int b = 0; b < routes.Length; b++)
            {
                var busGo = new GameObject($"MAZ_Bus_{b + 1}");
                busGo.transform.SetParent(root, false);
                var bus = busGo.AddComponent<BusRouteController>();
                bus.Init(routes[b], b * 2 % BusStopPositions.Count);
            }
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static Material MakeMat(Color col, float smooth, float metal)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = col;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }
    }

    public class TrainController : MonoBehaviour
    {
        private List<Vector3> track;
        private readonly List<float> cumDist = new List<float>();
        private float totalLen = 0f;
        private float dist = 0f;
        private int dir = 1;
        private float speed = 17f;
        private readonly List<Transform> units = new List<Transform>();

        public void Init(List<Vector3> trackPts, float spd)
        {
            track = trackPts;
            speed = spd;
            cumDist.Clear();
            totalLen = 0f;
            cumDist.Add(0f);
            for (int i = 0; i < track.Count - 1; i++)
            {
                totalLen += Vector3.Distance(track[i], track[i + 1]);
                cumDist.Add(totalLen);
            }
            dist = Mathf.Min(totalLen * 0.25f, 80f);

            var locoBlue = TrainAndBusSystem.MakeMat(new Color(0.08f, 0.28f, 0.62f), 0.55f, 0.3f);
            var locoRed = TrainAndBusSystem.MakeMat(new Color(0.76f, 0.12f, 0.12f), 0.5f, 0.2f);
            var carGreen = TrainAndBusSystem.MakeMat(new Color(0.10f, 0.42f, 0.22f), 0.45f, 0.2f);
            var darkMat = TrainAndBusSystem.MakeMat(new Color(0.10f, 0.11f, 0.12f), 0.25f, 0.4f);
            var glassMat = TrainAndBusSystem.MakeMat(new Color(0.14f, 0.24f, 0.34f), 0.9f, 0.2f);
            var headMat = TrainAndBusSystem.MakeMat(new Color(1.0f, 0.95f, 0.78f), 0.8f, 0f);
            headMat.EnableKeyword("_EMISSION");
            headMat.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.7f) * 2.0f);

            // Локомотив БЧ ТЭП70 + 3 вагона
            for (int u = 0; u < 4; u++)
            {
                var unit = new GameObject(u == 0 ? "Locomotive_TEP70" : $"Carriage_{u}").transform;
                unit.SetParent(transform, false);
                bool isLoco = u == 0;
                float len = isLoco ? 13.5f : 14.5f;
                TrainAndBusSystem.Box("Body", unit, new Vector3(0f, 2.25f, 0f), new Vector3(2.9f, 3.2f, len), isLoco ? locoBlue : carGreen);
                TrainAndBusSystem.Box("Stripe", unit, new Vector3(0f, 1.55f, 0f), new Vector3(2.94f, 0.32f, len + 0.02f), locoRed);
                TrainAndBusSystem.Box("Bogies", unit, new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 0.8f, len - 1.2f), darkMat);
                TrainAndBusSystem.Box("Windows", unit, new Vector3(0f, 2.55f, 0f), new Vector3(2.95f, 0.85f, len - 1.6f), glassMat);
                if (isLoco) TrainAndBusSystem.Box("Headlight", unit, new Vector3(0f, 1.85f, len * 0.5f + 0.02f), new Vector3(0.8f, 0.38f, 0.08f), headMat);
                units.Add(unit);
            }
        }

        private void Update()
        {
            if (track == null || totalLen < 40f) return;
            dist += dir * speed * Time.deltaTime;
            if (dist >= totalLen - 65f) { dist = totalLen - 65f; dir = -1; }
            else if (dist <= 65f) { dist = 65f; dir = 1; }

            for (int u = 0; u < units.Count; u++)
            {
                float ud = Mathf.Clamp(dist - dir * u * 15.8f, 2f, totalLen - 2f);
                SampleTrack(ud, out Vector3 p, out Vector3 fwd);
                units[u].position = p + Vector3.up * 0.22f;
                units[u].rotation = Quaternion.LookRotation(fwd * dir);
            }

            // Отбрасываем машины/NPC с путей перед локомотивом
            if (units.Count > 0)
            {
                Vector3 front = units[0].position + units[0].forward * 6.5f;
                var hits = Physics.OverlapSphere(front, 2.8f);
                for (int i = 0; i < hits.Length; i++)
                {
                    var npc = hits[i].GetComponentInParent<BaranovichiNPC>();
                    if (npc != null && npc.health > 0f) npc.TakeDamage(100f, units[0].right * 6f);
                }
            }
        }

        private void SampleTrack(float d, out Vector3 pos, out Vector3 fwd)
        {
            for (int i = 0; i < cumDist.Count - 1; i++)
            {
                if (d <= cumDist[i + 1] || i == cumDist.Count - 2)
                {
                    float segLen = Mathf.Max(0.01f, cumDist[i + 1] - cumDist[i]);
                    float t = Mathf.Clamp01((d - cumDist[i]) / segLen);
                    pos = Vector3.Lerp(track[i], track[i + 1], t);
                    fwd = (track[i + 1] - track[i]).normalized;
                    return;
                }
            }
            pos = track[0];
            fwd = Vector3.forward;
        }
    }

    public class BusRouteController : MonoBehaviour
    {
        public string routeName = "Маршрут №1";
        private int stopIndex = 0;
        private float waitTimer = 0f;
        private float speed = 11.5f;
        private bool playerAboard = false;
        private DanilController player;
        private PoliceSystem police;

        public void Init(string rName, int startStopIdx)
        {
            routeName = rName;
            stopIndex = startStopIdx;
            if (TrainAndBusSystem.BusStopPositions.Count > 0)
            {
                transform.position = TrainAndBusSystem.BusStopPositions[stopIndex] + Vector3.up * 0.1f;
            }

            var yellowMat = TrainAndBusSystem.MakeMat(new Color(0.92f, 0.72f, 0.10f), 0.55f, 0.25f);
            var greenMat = TrainAndBusSystem.MakeMat(new Color(0.08f, 0.48f, 0.22f), 0.5f, 0.2f);
            var glassMat = TrainAndBusSystem.MakeMat(new Color(0.10f, 0.18f, 0.26f), 0.9f, 0.2f);
            var darkMat = TrainAndBusSystem.MakeMat(new Color(0.08f, 0.09f, 0.10f), 0.2f, 0.1f);

            TrainAndBusSystem.Box("MAZ_Body", transform, new Vector3(0f, 1.55f, 0f), new Vector3(2.45f, 2.35f, 9.6f), yellowMat);
            TrainAndBusSystem.Box("MAZ_Skirt", transform, new Vector3(0f, 0.55f, 0f), new Vector3(2.47f, 0.55f, 9.65f), greenMat);
            TrainAndBusSystem.Box("MAZ_Glass", transform, new Vector3(0f, 1.95f, 0.05f), new Vector3(2.48f, 0.95f, 8.9f), glassMat);
            foreach (float sx in new[] { -1.1f, 1.1f })
            {
                foreach (float sz in new[] { 3.1f, -2.9f })
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    w.name = "BusWheel";
                    w.transform.SetParent(transform, false);
                    w.transform.localPosition = new Vector3(sx, 0.48f, sz);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.transform.localScale = new Vector3(0.95f, 0.18f, 0.95f);
                    w.GetComponent<Renderer>().sharedMaterial = darkMat;
                }
            }
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<DanilController>();
                police = FindAnyObjectByType<PoliceSystem>();
            }
            var stops = TrainAndBusSystem.BusStopPositions;
            if (stops.Count < 2) return;

            // Посадка/высадка Данила в маршрутный автобус (B — сесть за 1 BYN, F — выйти)
            if (player != null)
            {
                float dToPlayer = Vector3.Distance(transform.position, player.transform.position);
                if (!playerAboard && !player.IsInCar && dToPlayer < 6.5f && Input.GetKeyDown(KeyCode.B))
                {
                    if (player.moneyBYN >= 1)
                    {
                        player.moneyBYN -= 1;
                        playerAboard = true;
                        var cc = player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        var vis = player.transform.Find("Visual");
                        if (vis != null) vis.gameObject.SetActive(false);
                        police?.ShowBanner($"Сели в автобус {routeName} (-1 BYN). Выход: F", 3.2f);
                    }
                    else police?.ShowBanner("Нужен 1 BYN на талончик!", 2f);
                }
                else if (playerAboard)
                {
                    player.transform.position = transform.TransformPoint(new Vector3(0f, 0.6f, 0.5f));
                    player.transform.rotation = transform.rotation;
                    if (Input.GetKeyDown(KeyCode.F))
                    {
                        playerAboard = false;
                        player.transform.position = transform.position + transform.right * 2.4f + Vector3.up * 0.3f;
                        var vis = player.transform.Find("Visual");
                        if (vis != null) vis.gameObject.SetActive(true);
                        var cc = player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = true;
                        police?.ShowBanner("Вы вышли на остановке.", 2f);
                    }
                }
            }

            if (waitTimer > 0f)
            {
                waitTimer -= Time.deltaTime;
                return;
            }

            Vector3 target = stops[stopIndex];
            Vector3 diff = target - transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 3.5f)
            {
                waitTimer = 4.2f;
                if (playerAboard || (player != null && Vector3.Distance(player.transform.position, transform.position) < 18f))
                {
                    police?.ShowBanner($"{routeName}: {TrainAndBusSystem.BusStopNames[stopIndex]} (B — сесть)", 2.8f);
                }
                stopIndex = (stopIndex + 1) % stops.Count;
                return;
            }

            Vector3 dir = diff / dist;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 4f);
            transform.position += transform.forward * (speed * Time.deltaTime);
        }
    }
}
