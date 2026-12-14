using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Система крышевания магазинов и контроля районов Барановичей:
    /// - Захват района ([H] при авторитете >= 55 и 2+ бойцах ОПГ рядом)
    /// - Крышевание магазина ([R] при авторитете >= 65, 2+ бойцах ОПГ и контроле района -> пассивный доход)
    /// - При провале: анимированная 3D-катсцена, где продавец выкидывает Данила на улицу, валит и сцыт на него.
    /// </summary>
    public class ShopRacketeeringSystem : MonoBehaviour
    {
        public static ShopRacketeeringSystem Instance { get; private set; }

        public const int RequiredDistrictAuthority = 55;
        public const int RequiredShopAuthority = 65;
        public const int RequiredOpgCount = 2;

        public readonly HashSet<string> controlledDistricts = new HashSet<string>();
        public readonly List<CenterShopZone> racketeeredShops = new List<CenterShopZone>();

        public bool IsCutscenePlaying => cutsceneActive;

        private DanilController player;
        private PoliceSystem police;
        private float incomeTimer = 35f;

        // Поля анимированной кат-сцены позора
        private bool cutsceneActive = false;
        private float cutsceneTimer = 0f;
        private string cutsceneShopName = "";
        private string failReason = "";
        private Vector3 sceneOrigin;
        private Vector3 throwDir;
        private Vector3 playerStartPos;
        private Vector3 playerFallPos;
        private Quaternion playerOrigRot;
        private GameObject sellerObj;
        private HumanLocomotionAnimator sellerAnim;
        private GameObject peeStreamObj;
        private GameObject peePuddleObj;
        private readonly List<GameObject> peeDrops = new List<GameObject>();
        private bool punchTriggered = false;
        private bool peeStarted = false;

        public static ShopRacketeeringSystem EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("ShopRacketeeringSystem");
            Instance = go.AddComponent<ShopRacketeeringSystem>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<DanilController>();
                police = FindAnyObjectByType<PoliceSystem>();
            }

            if (racketeeredShops.Count > 0 && !cutsceneActive)
            {
                incomeTimer -= Time.deltaTime;
                if (incomeTimer <= 0f)
                {
                    incomeTimer = 35f;
                    int totalIncome = racketeeredShops.Count * 45;
                    if (player != null)
                    {
                        player.moneyBYN += totalIncome;
                        police?.ShowBanner($"Крыша ({racketeeredShops.Count} магаз.): +{totalIncome} BYN", 2.8f);
                    }
                }
            }

            if (cutsceneActive) UpdateHumiliationCutscene();
        }

        public int CountNearbyOpg(Vector3 center, float radius = 38f)
        {
            int count = 0;
            var npcs = FindObjectsByType<BaranovichiNPC>();
            for (int i = 0; i < npcs.Length; i++)
            {
                var n = npcs[i];
                if (n == null || n.health <= 0f || n.role != NPCRole.OPG) continue;
                if (Vector3.Distance(n.transform.position, center) <= radius) count++;
            }
            return count;
        }

        public bool IsDistrictControlled(Vector3 pos)
        {
            string d = DanilController.GetDistrictName(pos);
            return controlledDistricts.Contains(d);
        }

        public void TryCaptureDistrict(Vector3 pos)
        {
            if (player == null || cutsceneActive) return;
            string district = DanilController.GetDistrictName(pos);
            if (controlledDistricts.Contains(district))
            {
                police?.ShowBanner($"Район «{district}» уже под твоим контролем!", 2.2f);
                return;
            }
            int opg = CountNearbyOpg(player.transform.position);
            if (player.authority < RequiredDistrictAuthority || opg < RequiredOpgCount)
            {
                police?.ShowBanner($"Чтобы отжать «{district}»: авторитет ≥ {RequiredDistrictAuthority} и {RequiredOpgCount}+ бойца ОПГ рядом!", 3.2f);
                return;
            }
            controlledDistricts.Add(district);
            player.authority = Mathf.Min(DanilController.MaxAuthority, player.authority + 5);
            police?.AddWanted(1, null);
            police?.ShowBanner($"Район «{district}» взят под контроль ОПГ Данила! (+5 авторитета)", 3.5f);
        }

        public void TryRacketeerShop(CenterShopZone shop)
        {
            if (player == null || shop == null || cutsceneActive) return;
            if (shop.isRacketeered)
            {
                police?.ShowBanner($"«{shop.shopName}» уже платит тебе долю!", 2.2f);
                return;
            }

            string district = DanilController.GetDistrictName(shop.transform.position);
            int opg = CountNearbyOpg(player.transform.position);
            bool hasAuth = player.authority >= RequiredShopAuthority;
            bool hasOpg = opg >= RequiredOpgCount;
            bool hasDistrict = controlledDistricts.Contains(district);

            if (hasAuth && hasOpg && hasDistrict)
            {
                shop.isRacketeered = true;
                if (!racketeeredShops.Contains(shop)) racketeeredShops.Add(shop);
                player.authority = Mathf.Min(DanilController.MaxAuthority, player.authority + 8);
                police?.AddWanted(1, null);
                police?.ShowBanner($"Магазин «{shop.shopName}» под твоей крышей! (+45 BYN / 35с, +8 авторитета)", 4.0f);
                return;
            }

            var missing = new List<string>();
            if (!hasAuth) missing.Add($"авторитета ({player.authority}/{RequiredShopAuthority})");
            if (!hasOpg) missing.Add($"людей ({opg}/{RequiredOpgCount} ОПГ)");
            if (!hasDistrict) missing.Add($"контроля района «{district}»");
            failReason = string.Join(", ", missing);

            StartHumiliationCutscene(shop);
        }

        private void StartHumiliationCutscene(CenterShopZone shop)
        {
            CleanupCutsceneObjects();
            cutsceneActive = true;
            cutsceneTimer = 0f;
            cutsceneShopName = shop.shopName;
            punchTriggered = false;
            peeStarted = false;

            player.SetCutsceneLock(true);
            playerOrigRot = player.transform.rotation;

            Vector3 shopPos = shop.transform.position;
            Vector3 outDir = player.transform.position - shopPos;
            outDir.y = 0f;
            if (outDir.sqrMagnitude < 0.05f) outDir = Vector3.back;
            throwDir = outDir.normalized;

            sceneOrigin = shopPos;
            playerStartPos = shopPos + throwDir * 1.4f;
            playerStartPos.y = BaranovichiCityLoader.SampleTerrainHeight(playerStartPos.x, playerStartPos.z) + 0.12f;

            playerFallPos = shopPos + throwDir * 5.2f;
            playerFallPos.y = BaranovichiCityLoader.SampleTerrainHeight(playerFallPos.x, playerFallPos.z) + 0.12f;

            player.transform.position = playerStartPos;
            player.transform.rotation = Quaternion.LookRotation(-throwDir);

            sellerObj = new GameObject("Cutscene_Shopkeeper");
            Vector3 sellerSpawn = shopPos + throwDir * 0.3f;
            sellerSpawn.y = BaranovichiCityLoader.SampleTerrainHeight(sellerSpawn.x, sellerSpawn.z) + 0.16f;
            sellerObj.transform.position = sellerSpawn;
            sellerObj.transform.rotation = Quaternion.LookRotation(throwDir);
            CharacterVisualBuilder.BuildHumanVisual(sellerObj.transform, NPCRole.Civil, false);
            sellerAnim = sellerObj.GetComponent<HumanLocomotionAnimator>();
        }

        private void UpdateHumiliationCutscene()
        {
            cutsceneTimer += Time.deltaTime;
            var cam = Camera.main;
            Vector3 side = new Vector3(throwDir.z, 0f, -throwDir.x);

            // Фаза 1 (0.0 - 1.4с): Продавец выкидывает Данила на улицу
            if (cutsceneTimer < 1.4f)
            {
                float t = cutsceneTimer / 1.4f;
                float ease = 1f - (1f - t) * (1f - t);
                player.transform.position = Vector3.Lerp(playerStartPos, playerFallPos, ease);
                player.transform.rotation = Quaternion.LookRotation(-throwDir);

                if (sellerObj != null)
                {
                    Vector3 sTarget = Vector3.Lerp(sceneOrigin + throwDir * 0.3f, playerFallPos - throwDir * 1.15f, ease);
                    sTarget.y = BaranovichiCityLoader.SampleTerrainHeight(sTarget.x, sTarget.z) + 0.16f;
                    sellerObj.transform.position = sTarget;
                    if (sellerAnim != null) sellerAnim.currentSpeed = 5.2f;
                }

                if (cam != null)
                {
                    Vector3 camPos = playerFallPos + side * 4.4f + throwDir * 1.8f + Vector3.up * 2.1f;
                    cam.transform.position = camPos;
                    cam.transform.LookAt(player.transform.position + Vector3.up * 1.0f);
                }
            }
            // Фаза 2 (1.4 - 2.6с): Продавец валит Данила ударом на землю
            else if (cutsceneTimer < 2.6f)
            {
                float t = (cutsceneTimer - 1.4f) / 1.2f;
                if (sellerAnim != null) sellerAnim.currentSpeed = 0f;

                if (!punchTriggered && cutsceneTimer > 1.55f)
                {
                    punchTriggered = true;
                    sellerAnim?.TriggerPunch();
                    BaranovichiAudioSystem.Instance?.PlayPunch();
                    player.health = Mathf.Max(15f, player.health - 18f);
                }

                if (cutsceneTimer > 1.75f)
                {
                    float fallT = Mathf.Clamp01((cutsceneTimer - 1.75f) / 0.55f);
                    Quaternion flatRot = Quaternion.LookRotation(-throwDir) * Quaternion.Euler(-86f, 0f, 0f);
                    player.transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(-throwDir), flatRot, fallT);
                    player.transform.position = new Vector3(playerFallPos.x, playerFallPos.y + Mathf.Lerp(0.12f, 0.22f, fallT), playerFallPos.z);
                }

                if (cam != null)
                {
                    Vector3 camPos = playerFallPos + side * 3.6f + Vector3.up * Mathf.Lerp(2.0f, 1.45f, t);
                    cam.transform.position = camPos;
                    cam.transform.LookAt(playerFallPos + Vector3.up * 0.65f);
                }
            }
            // Фаза 3 (2.6 - 5.6с): Продавец подходит и сцыт на лежащего Данила
            else if (cutsceneTimer < 5.6f)
            {
                float t = (cutsceneTimer - 2.6f) / 3.0f;
                if (sellerObj != null)
                {
                    Vector3 standPos = playerFallPos - throwDir * 0.95f;
                    standPos.y = BaranovichiCityLoader.SampleTerrainHeight(standPos.x, standPos.z) + 0.16f;
                    sellerObj.transform.position = Vector3.Lerp(sellerObj.transform.position, standPos, Time.deltaTime * 5f);
                    Vector3 look = playerFallPos - sellerObj.transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        sellerObj.transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(14f, 0f, 0f);
                }

                if (!peeStarted)
                {
                    peeStarted = true;
                    SpawnPeeEffects();
                }
                UpdatePeeEffects(t);

                if (cam != null)
                {
                    float ang = Mathf.Lerp(-0.4f, 1.1f, t);
                    Vector3 orbit = (side * Mathf.Cos(ang) + throwDir * Mathf.Sin(ang)) * 3.2f;
                    cam.transform.position = playerFallPos + orbit + Vector3.up * 1.35f;
                    cam.transform.LookAt(playerFallPos + Vector3.up * 0.55f);
                }
            }
            // Финал: уборка и возврат управления
            else
            {
                FinishHumiliationCutscene();
            }
        }

        private void SpawnPeeEffects()
        {
            if (sellerObj == null) return;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.color = new Color(0.95f, 0.85f, 0.12f, 0.88f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.75f, 0.65f, 0.05f));

            peeStreamObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(peeStreamObj.GetComponent<Collider>());
            peeStreamObj.GetComponent<Renderer>().sharedMaterial = mat;

            peePuddleObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(peePuddleObj.GetComponent<Collider>());
            peePuddleObj.GetComponent<Renderer>().sharedMaterial = mat;
            peePuddleObj.transform.position = playerFallPos + Vector3.up * 0.04f;
            peePuddleObj.transform.localScale = new Vector3(0.25f, 0.02f, 0.25f);

            for (int i = 0; i < 6; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(d.GetComponent<Collider>());
                d.GetComponent<Renderer>().sharedMaterial = mat;
                d.transform.localScale = Vector3.one * 0.07f;
                peeDrops.Add(d);
            }
        }

        private void UpdatePeeEffects(float t)
        {
            if (sellerObj == null || peeStreamObj == null) return;
            Vector3 start = sellerObj.transform.position + Vector3.up * 0.92f + sellerObj.transform.forward * 0.22f;
            Vector3 end = playerFallPos + Vector3.up * 0.24f;
            Vector3 mid = (start + end) * 0.5f;
            Vector3 diff = end - start;

            peeStreamObj.transform.position = mid;
            peeStreamObj.transform.up = diff.normalized;
            float pulse = 0.028f + Mathf.Sin(Time.time * 22f) * 0.006f;
            peeStreamObj.transform.localScale = new Vector3(pulse, diff.magnitude * 0.5f, pulse);

            if (peePuddleObj != null)
            {
                float sz = Mathf.Lerp(0.35f, 1.35f, t);
                peePuddleObj.transform.localScale = new Vector3(sz, 0.02f, sz);
            }

            for (int i = 0; i < peeDrops.Count; i++)
            {
                if (peeDrops[i] == null) continue;
                float phase = Mathf.Repeat(Time.time * 2.8f + i * 0.16f, 1f);
                Vector3 p = Vector3.Lerp(start, end, phase);
                p.y += Mathf.Sin(phase * Mathf.PI) * 0.14f;
                p += new Vector3(Mathf.Sin(i * 3.1f + Time.time * 8f) * 0.04f, 0f, Mathf.Cos(i * 2.3f + Time.time * 8f) * 0.04f);
                peeDrops[i].transform.position = p;
            }
        }

        private void FinishHumiliationCutscene()
        {
            CleanupCutsceneObjects();
            cutsceneActive = false;
            if (player != null)
            {
                player.transform.rotation = playerOrigRot;
                player.authority = Mathf.Max(0, player.authority - 10);
                player.SetCutsceneLock(false);
            }
            police?.ShowBanner($"Продавец «{cutsceneShopName}» выкинул Данила! (-10 авторитета). Не хватило: {failReason}", 4.5f);
        }

        private void CleanupCutsceneObjects()
        {
            if (sellerObj != null) { Destroy(sellerObj); sellerObj = null; }
            if (peeStreamObj != null) { Destroy(peeStreamObj); peeStreamObj = null; }
            if (peePuddleObj != null) { Destroy(peePuddleObj); peePuddleObj = null; }
            for (int i = 0; i < peeDrops.Count; i++)
                if (peeDrops[i] != null) Destroy(peeDrops[i]);
            peeDrops.Clear();
        }

        private void OnGUI()
        {
            if (!cutsceneActive) return;

            // Кинематографичные чёрные полосы сверху и снизу + субтитры
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, 54), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - 96, Screen.width, 96), Texture2D.whiteTexture);
            GUI.color = Color.white;

            string sub = cutsceneTimer < 1.4f
                ? $"Продавец «{cutsceneShopName}»: «А ну пошёл вон отсюда, крышеватель хренов!»"
                : cutsceneTimer < 2.6f
                ? $"Продавец «{cutsceneShopName}»: «Держи в бубен, чтобы знал своё место!»"
                : $"Продавец «{cutsceneShopName}»: «Вот тебе вся твоя крыша! Без {failReason} сюда больше не суйся!»";

            GUI.Label(new Rect(40, Screen.height - 72, Screen.width - 80, 56),
                $"<size=17><color=#ffeb3b><b>{sub}</b></color></size>");
        }
    }
}
