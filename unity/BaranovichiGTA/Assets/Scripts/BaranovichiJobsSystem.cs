using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    public enum JobKind { CourierEuroopt, BPHOLoader, STOMechanic, TaxiDriver }

    /// <summary>
    /// Система заработка BYN и авторитета в Барановичах:
    /// 1. Курьер «Евроопт» (доставка по Центру: +85 BYN, +3 авторитета)
    /// 2. Грузчик на БПХО (смена на складе: +45 BYN, +2 авторитета)
    /// 3. Механик/мойка на СТО (работа + ремонт авто: +60 BYN)
    /// 4. Такси/извоз от Вокзала Полесские (рейс до точки: +110 BYN, +4 авторитета)
    /// </summary>
    public class BaranovichiJobsSystem : MonoBehaviour
    {
        public static BaranovichiJobsSystem Instance { get; private set; }

        private DanilController player;
        private PoliceSystem police;

        private bool hasActiveDelivery = false;
        private string activeJobTitle = "";
        private Vector3 deliveryTarget = Vector3.zero;
        private int deliveryReward = 0;
        private int deliveryAuth = 0;
        private GameObject targetBeacon;

        public static void SpawnAllJobs(Transform parent)
        {
            var go = new GameObject("Baranovichi_Jobs_System");
            go.transform.SetParent(parent, false);
            var sys = go.AddComponent<BaranovichiJobsSystem>();
            Instance = sys;

            sys.CreateJobMarker("Работа: Курьер Евроопт (+85 BYN)", new Vector3(-45f, 0f, -2f), JobKind.CourierEuroopt, new Color(0.10f, 0.78f, 0.34f));
            sys.CreateJobMarker("Работа: Грузчик БПХО (+45 BYN)", new Vector3(1610f, 0f, 1465f), JobKind.BPHOLoader, new Color(0.95f, 0.65f, 0.12f));
            sys.CreateJobMarker("Работа: СТО Центр (+60 BYN + ремонт)", new Vector3(210f, 0f, -96f), JobKind.STOMechanic, new Color(0.20f, 0.62f, 0.95f));
            sys.CreateJobMarker("Работа: СТО Северный (+60 BYN + ремонт)", new Vector3(-920f, 0f, 1570f), JobKind.STOMechanic, new Color(0.20f, 0.62f, 0.95f));
            sys.CreateJobMarker("Работа: Извоз / Такси Вокзал (+110 BYN)", new Vector3(540f, 0f, 304f), JobKind.TaxiDriver, new Color(0.95f, 0.85f, 0.15f));
        }

        private void CreateJobMarker(string label, Vector3 rawPos, JobKind kind, Color col)
        {
            float y = BaranovichiCityLoader.SampleTerrainHeight(rawPos.x, rawPos.z);
            Vector3 pos = new Vector3(rawPos.x, y, rawPos.z);

            var go = new GameObject("Job_" + kind);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            ring.transform.localScale = new Vector3(2.4f, 0.06f, 2.4f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.color = col;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 1.4f);
            ring.GetComponent<Renderer>().sharedMaterial = mat;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(go.transform, false);
            beam.transform.localPosition = new Vector3(0f, 4.5f, 0f);
            beam.transform.localScale = new Vector3(0.22f, 4.5f, 0.22f);
            beam.GetComponent<Renderer>().sharedMaterial = mat;

            var tmGo = new GameObject("Label");
            tmGo.transform.SetParent(go.transform, false);
            tmGo.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            var tm = tmGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.characterSize = 0.065f;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;

            var spot = go.AddComponent<JobSpotTrigger>();
            spot.Init(this, kind, label, tmGo.transform);
        }

        public void TriggerJob(JobKind kind, JobSpotTrigger spot)
        {
            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (police == null) police = FindAnyObjectByType<PoliceSystem>();
            if (player == null) return;

            if (kind == JobKind.BPHOLoader)
            {
                if (spot.cooldown > 0f) { police?.ShowBanner($"Следующая смена на БПХО через {Mathf.CeilToInt(spot.cooldown)} сек.", 2f); return; }
                spot.cooldown = 18f;
                player.moneyBYN += 45;
                player.ChangeAuthority(2, "БПХО: партия ткани разгружена! +45 BYN (+2 авторитета)");
                return;
            }

            if (kind == JobKind.STOMechanic)
            {
                if (spot.cooldown > 0f) { police?.ShowBanner($"СТО занято ещё {Mathf.CeilToInt(spot.cooldown)} сек.", 2f); return; }
                spot.cooldown = 15f;
                player.moneyBYN += 60;
                if (player.CurrentCar != null)
                {
                    player.CurrentCar.carHealth = 100f;
                    police?.ShowBanner("СТО: авто обслужено и отремонтировано! +60 BYN", 3f);
                }
                else
                {
                    police?.ShowBanner("СТО: помогли с ремонтом машины! +60 BYN", 2.8f);
                }
                return;
            }

            if (hasActiveDelivery)
            {
                police?.ShowBanner($"Сначала заверши текущую работу: {activeJobTitle}!", 2.5f);
                return;
            }

            if (kind == JobKind.CourierEuroopt)
            {
                Vector3[] dropPoints = {
                    new Vector3(145f, 0f, -20f),
                    new Vector3(-165f, 0f, -22f),
                    new Vector3(78f, 0f, -35f),
                    new Vector3(-240f, 0f, 260f)
                };
                Vector3 p = dropPoints[Random.Range(0, dropPoints.Length)];
                p.y = BaranovichiCityLoader.SampleTerrainHeight(p.x, p.z);
                StartDelivery("Доставка из Евроопта", p, 85, 3);
            }
            else if (kind == JobKind.TaxiDriver)
            {
                Vector3[] dropPoints = {
                    new Vector3(145f, 0f, -20f),
                    new Vector3(-1017f, 0f, 1680f),
                    new Vector3(1560f, 0f, 1440f),
                    new Vector3(-420f, 0f, -440f)
                };
                Vector3 p = dropPoints[Random.Range(0, dropPoints.Length)];
                p.y = BaranovichiCityLoader.SampleTerrainHeight(p.x, p.z);
                StartDelivery("Рейс такси от Вокзала", p, 110, 4);
            }
        }

        private void StartDelivery(string title, Vector3 target, int rewardBYN, int authGain)
        {
            hasActiveDelivery = true;
            activeJobTitle = title;
            deliveryTarget = target;
            deliveryReward = rewardBYN;
            deliveryAuth = authGain;

            if (targetBeacon != null) Destroy(targetBeacon);
            targetBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(targetBeacon.GetComponent<Collider>());
            targetBeacon.name = "Job_DeliveryBeacon";
            targetBeacon.transform.position = target + Vector3.up * 16f;
            targetBeacon.transform.localScale = new Vector3(1.6f, 16f, 1.6f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.color = new Color(0.2f, 0.95f, 0.35f, 0.65f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.35f) * 2f);
            targetBeacon.GetComponent<Renderer>().sharedMaterial = mat;

            police?.ShowBanner($"{title}: доберись до зелёного луча! Награда: +{rewardBYN} BYN", 3.5f);
        }

        private void Update()
        {
            if (!hasActiveDelivery) return;
            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (police == null) police = FindAnyObjectByType<PoliceSystem>();
            if (player == null) return;

            float d = Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                                       new Vector3(deliveryTarget.x, 0f, deliveryTarget.z));
            if (d < 7.5f)
            {
                hasActiveDelivery = false;
                if (targetBeacon != null) { Destroy(targetBeacon); targetBeacon = null; }
                player.moneyBYN += deliveryReward;
                player.ChangeAuthority(deliveryAuth, $"{activeJobTitle} выполнена! +{deliveryReward} BYN (+{deliveryAuth} авторитета)");
            }
        }

        private void OnGUI()
        {
            if (!hasActiveDelivery || player == null) return;
            float d = Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                                       new Vector3(deliveryTarget.x, 0f, deliveryTarget.z));
            GUI.Box(new Rect(14, 130, 320, 32), "");
            GUI.Label(new Rect(24, 136, 300, 22), $"<color=#69f0ae><b>{activeJobTitle}: {Mathf.RoundToInt(d)} м (+{deliveryReward} BYN)</b></color>");
        }
    }

    public class JobSpotTrigger : MonoBehaviour
    {
        public float cooldown = 0f;
        private BaranovichiJobsSystem sys;
        private JobKind kind;
        private string label;
        private Transform labelTf;
        private DanilController player;
        private bool isNear = false;

        public void Init(BaranovichiJobsSystem s, JobKind k, string lbl, Transform lblTf)
        {
            sys = s;
            kind = k;
            label = lbl;
            labelTf = lblTf;
        }

        private void Update()
        {
            if (cooldown > 0f) cooldown -= Time.deltaTime;
            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (player == null) return;

            if (labelTf != null && Camera.main != null)
            {
                labelTf.LookAt(Camera.main.transform);
                labelTf.Rotate(0f, 180f, 0f);
            }

            isNear = Vector3.Distance(transform.position, player.transform.position) < 5.2f;
            if (isNear && Input.GetKeyDown(KeyCode.E))
            {
                sys.TriggerJob(kind, this);
            }
        }

        private void OnGUI()
        {
            if (!isNear) return;
            GUI.Box(new Rect(Screen.width * 0.5f - 205, Screen.height - 90, 410, 34), "");
            GUI.Label(new Rect(Screen.width * 0.5f - 195, Screen.height - 83, 390, 24), $"<b>[E]</b> {label}");
        }
    }
}
