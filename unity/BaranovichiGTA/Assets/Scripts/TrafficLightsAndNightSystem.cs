using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Рабочие светофоры на перекрёстках Барановичей (Красный/Жёлтый/Зелёный)
    /// и реальное ночное освещение: фары (SpotLight) у машин и уличные фонари (PointLight) вокруг игрока.
    /// </summary>
    public class TrafficLightsAndNightSystem : MonoBehaviour
    {
        public static TrafficLightsAndNightSystem Instance { get; private set; }
        public static bool IsNightMode = false;

        private class LightNode
        {
            public Vector3 pos;
            public Renderer redR, yellowR, greenR;
            public float phaseOffset;
        }

        private readonly List<LightNode> lights = new List<LightNode>();
        private readonly List<Light> streetPool = new List<Light>();
        private Light carHeadlightL, carHeadlightR;
        private DanilController player;

        public static void Spawn(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("TrafficLights_And_Night");
            if (parent != null) go.transform.SetParent(parent, false);
            Instance = go.AddComponent<TrafficLightsAndNightSystem>();
            Instance.BuildTrafficLights();
            Instance.BuildNightLights();
        }

        private void BuildTrafficLights()
        {
            var nodes = BaranovichiCityLoader.RoadNodes;
            var poleMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.22f, 0.24f, 0.27f) };
            var boxMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { color = new Color(0.08f, 0.08f, 0.09f) };

            int placed = 0;
            for (int i = 0; i < nodes.Count && placed < 16; i++)
            {
                var n = nodes[i];
                if (n.edges.Count < 3) continue;
                bool tooClose = false;
                foreach (var ex in lights)
                {
                    if (Vector3.Distance(ex.pos, n.pos) < 85f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                float y = BaranovichiCityLoader.SampleTerrainHeight(n.pos.x, n.pos.z);
                Vector3 basePos = new Vector3(n.pos.x + 5.2f, y, n.pos.z + 5.2f);
                var tl = new GameObject($"TrafficLight_{placed}");
                tl.transform.SetParent(transform, false);
                tl.transform.position = basePos;

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.transform.SetParent(tl.transform, false);
                pole.transform.localPosition = new Vector3(0f, 2.3f, 0f);
                pole.transform.localScale = new Vector3(0.14f, 2.3f, 0.14f);
                pole.GetComponent<Renderer>().sharedMaterial = poleMat;

                var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(housing.GetComponent<Collider>());
                housing.transform.SetParent(tl.transform, false);
                housing.transform.localPosition = new Vector3(0f, 4.3f, 0f);
                housing.transform.localScale = new Vector3(0.42f, 1.15f, 0.34f);
                housing.GetComponent<Renderer>().sharedMaterial = boxMat;

                var node = new LightNode
                {
                    pos = n.pos,
                    phaseOffset = (placed % 2) * 8.5f,
                    redR = MakeBulb(tl.transform, 4.65f, Color.red),
                    yellowR = MakeBulb(tl.transform, 4.30f, Color.yellow),
                    greenR = MakeBulb(tl.transform, 3.95f, Color.green)
                };
                lights.Add(node);
                placed++;
            }
        }

        private static Renderer MakeBulb(Transform parent, float y, Color c)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(parent, false);
            s.transform.localPosition = new Vector3(0f, y, 0f);
            s.transform.localScale = Vector3.one * 0.28f;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = c * 0.25f;
            m.EnableKeyword("_EMISSION");
            s.GetComponent<Renderer>().material = m;
            return s.GetComponent<Renderer>();
        }

        private void BuildNightLights()
        {
            for (int i = 0; i < 6; i++)
            {
                var lGo = new GameObject($"NightStreetLight_{i}");
                lGo.transform.SetParent(transform, false);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.84f, 0.56f);
                l.range = 26f;
                l.intensity = 5.5f;
                l.enabled = false;
                streetPool.Add(l);
            }

            carHeadlightL = MakeHeadlight("CarHeadlight_L");
            carHeadlightR = MakeHeadlight("CarHeadlight_R");
        }

        private Light MakeHeadlight(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.0f, 0.96f, 0.85f);
            l.range = 45f;
            l.spotAngle = 62f;
            l.intensity = 9.0f;
            l.enabled = false;
            return l;
        }

        private void Update()
        {
            float t = Time.time;
            foreach (var ln in lights)
            {
                float cyc = (t + ln.phaseOffset) % 16f;
                bool isGreen = cyc < 7f;
                bool isYellow = cyc >= 7f && cyc < 9f;
                bool isRed = cyc >= 9f;
                SetBulb(ln.greenR, Color.green, isGreen);
                SetBulb(ln.yellowR, Color.yellow, isYellow);
                SetBulb(ln.redR, Color.red, isRed);
            }

            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (player == null) return;

            // Фары машины ночью
            bool carOn = IsNightMode && player.IsInCar && player.CurrentCar != null;
            if (carHeadlightL != null && carHeadlightR != null)
            {
                carHeadlightL.enabled = carOn;
                carHeadlightR.enabled = carOn;
                if (carOn)
                {
                    Transform ct = player.CurrentCar.transform;
                    carHeadlightL.transform.position = ct.TransformPoint(new Vector3(-0.62f, 0.72f, 2.1f));
                    carHeadlightR.transform.position = ct.TransformPoint(new Vector3(0.62f, 0.72f, 2.1f));
                    Quaternion rot = Quaternion.LookRotation(ct.forward - Vector3.up * 0.14f);
                    carHeadlightL.transform.rotation = rot;
                    carHeadlightR.transform.rotation = rot;
                }
            }

            // Освещение улиц вокруг игрока ночью
            Vector3 p = player.transform.position;
            for (int i = 0; i < streetPool.Count; i++)
            {
                streetPool[i].enabled = IsNightMode;
                if (IsNightMode)
                {
                    float ang = i * (Mathf.PI * 2f / streetPool.Count);
                    float lx = p.x + Mathf.Cos(ang) * 18f;
                    float lz = p.z + Mathf.Sin(ang) * 18f;
                    float ly = BaranovichiCityLoader.SampleTerrainHeight(lx, lz) + 6.5f;
                    streetPool[i].transform.position = new Vector3(lx, ly, lz);
                }
            }
        }

        private static void SetBulb(Renderer r, Color col, bool on)
        {
            if (r == null) return;
            r.material.color = on ? col : col * 0.15f;
            r.material.SetColor("_EmissionColor", on ? col * 2.2f : Color.black);
        }

        public static bool IsRedLightAtNode(Vector3 nodePos, Vector3 carFwd)
        {
            if (Instance == null) return false;
            foreach (var ln in Instance.lights)
            {
                if (Vector3.Distance(ln.pos, nodePos) < 12f)
                {
                    float cyc = (Time.time + ln.phaseOffset) % 16f;
                    bool ew = Mathf.Abs(carFwd.x) > Mathf.Abs(carFwd.z);
                    // Перпендикулярные потоки едут по очереди
                    return ew ? (cyc >= 7f) : (cyc < 9f);
                }
            }
            return false;
        }
    }
}
