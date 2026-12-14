using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Внутриигровой смартфон в стиле GTA 5/6 (P / Tab, без паузы) и система диалогов с NPC (E) в Unity:
    /// - Браузер (av.by, baranovichi24.by, БеларусБанк, DarkNet)
    /// - Соцсеть «Барановичи Live» с постами от NPC и публикацией от Данила Мельника
    /// - Службы 101/102/103, ОПГ, Решала ГОВД, Время суток (День / Закат / Ночь)
    /// </summary>
    public class UnityPhoneAndDialog : MonoBehaviour
    {
        public bool phoneOpen = false;
        public bool dialogOpen = false;
        public bool bigMapOpen = false;

        private Camera minimapCam;
        private RenderTexture minimapRT;
        private RenderTexture bigMapRT;
        private Texture2D dotTex;

        private float bigMapZoom = 420f;
        private Vector2 mapPanOffset = Vector2.zero;
        private bool hasWaypoint = false;
        private Vector3 waypointPos = Vector3.zero;
        private readonly List<Vector3> gpsPath = new List<Vector3>();
        private float gpsRecalcTimer = 0f;

        private string phoneTab = "home"; // home | av | social | news | services
        private string newPostText = "";
        private int timeMode = 0; // 0=День, 1=Закат, 2=Ночь
        private Vector2 scrollPos;

        private DanilController player;
        private PoliceSystem police;
        private BaranovichiNPC activeNpc;
        private string dialogReply = "";

        private class Post
        {
            public string author;
            public string text;
            public int likes;
            public bool liked;
        }

        private readonly List<Post> posts = new List<Post>
        {
            new Post { author = "Димон (Южный)", text = "На Ленина опять плотный движ, пацаны на Пассатах не поделили полосу.", likes = 14 },
            new Post { author = "Подслушано Барановичи", text = "Кто видел жёлтую маршрутку №39? Водила валит боком на кольце!", likes = 38 },
            new Post { author = "Витя Текстильный", text = "У Ледового вечером сходка, приезжайте на бумерах, менты пока тихо.", likes = 21 },
        };

        private void Awake()
        {
            player = GetComponent<DanilController>();
            police = GetComponent<PoliceSystem>();
            SetupMinimap();
        }

        private void SetupMinimap()
        {
            minimapRT = new RenderTexture(256, 256, 16);
            bigMapRT = new RenderTexture(1024, 768, 16);
            var go = new GameObject("MinimapCamera");
            minimapCam = go.AddComponent<Camera>();
            minimapCam.orthographic = true;
            minimapCam.orthographicSize = 95f;
            minimapCam.targetTexture = minimapRT;
            minimapCam.cullingMask = ~0;
            minimapCam.clearFlags = CameraClearFlags.SolidColor;
            minimapCam.backgroundColor = new Color(0.18f, 0.24f, 0.16f);

            dotTex = new Texture2D(1, 1);
            dotTex.SetPixel(0, 0, Color.white);
            dotTex.Apply();
            GTAModernUI.EnsureExists();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        private void LateUpdate()
        {
            if (minimapCam != null)
            {
                if (bigMapOpen)
                {
                    float h = Mathf.Max(1f, Screen.height - 48f);
                    float asp = Screen.width / h;
                    minimapCam.targetTexture = bigMapRT;
                    minimapCam.aspect = asp;
                    minimapCam.orthographicSize = bigMapZoom;
                    minimapCam.transform.position = new Vector3(transform.position.x + mapPanOffset.x, 480f, transform.position.z + mapPanOffset.y);
                }
                else
                {
                    minimapCam.targetTexture = minimapRT;
                    minimapCam.aspect = 1f;
                    minimapCam.orthographicSize = 95f;
                    minimapCam.transform.position = new Vector3(transform.position.x, 140f, transform.position.z);
                }
                minimapCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            UpdateGPS();
        }

        private void UpdateGPS()
        {
            if (!hasWaypoint) return;
            float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(waypointPos.x, waypointPos.z));
            if (d < 10f)
            {
                ClearWaypoint();
                police?.ShowBanner("Вы прибыли к GPS-метке!", 2.5f);
                return;
            }
            gpsRecalcTimer -= Time.deltaTime;
            if (gpsRecalcTimer <= 0f || gpsPath.Count == 0)
            {
                gpsRecalcTimer = 1.2f;
                ComputeRoadPath();
            }
        }

        private void ComputeRoadPath()
        {
            gpsPath.Clear();
            var nodes = BaranovichiCityLoader.RoadNodes;
            if (nodes.Count == 0)
            {
                gpsPath.Add(transform.position);
                gpsPath.Add(waypointPos);
                return;
            }

            BaranovichiCityLoader.RoadNode startN = null, endN = null;
            float bestS = float.MaxValue, bestE = float.MaxValue;
            foreach (var n in nodes)
            {
                if (n.edges.Count == 0) continue;
                float ds = (n.pos.x - transform.position.x) * (n.pos.x - transform.position.x) + (n.pos.z - transform.position.z) * (n.pos.z - transform.position.z);
                if (ds < bestS) { bestS = ds; startN = n; }
                float de = (n.pos.x - waypointPos.x) * (n.pos.x - waypointPos.x) + (n.pos.z - waypointPos.z) * (n.pos.z - waypointPos.z);
                if (de < bestE) { bestE = de; endN = n; }
            }

            if (startN == null || endN == null)
            {
                gpsPath.Add(transform.position);
                gpsPath.Add(waypointPos);
                return;
            }

            // Поиск кратчайшего пути по графу дорог (быстрый A* с эвристикой)
            var gScore = new Dictionary<BaranovichiCityLoader.RoadNode, float>();
            var fScore = new Dictionary<BaranovichiCityLoader.RoadNode, float>();
            var prev = new Dictionary<BaranovichiCityLoader.RoadNode, BaranovichiCityLoader.RoadNode>();
            var closed = new HashSet<BaranovichiCityLoader.RoadNode>();
            var open = new List<BaranovichiCityLoader.RoadNode> { startN };
            gScore[startN] = 0f;
            fScore[startN] = Vector3.Distance(startN.pos, endN.pos);

            BaranovichiCityLoader.RoadNode bestReached = startN;
            float bestReachedDist = Vector3.Distance(startN.pos, endN.pos);

            int steps = 0;
            while (open.Count > 0 && steps < 12000)
            {
                steps++;
                int bestIdx = 0;
                float bestF = fScore[open[0]];
                for (int i = 1; i < open.Count; i++)
                {
                    float fv = fScore[open[i]];
                    if (fv < bestF) { bestF = fv; bestIdx = i; }
                }
                var cur = open[bestIdx];
                open.RemoveAt(bestIdx);
                closed.Add(cur);

                float dToEnd = Vector3.Distance(cur.pos, endN.pos);
                if (dToEnd < bestReachedDist) { bestReachedDist = dToEnd; bestReached = cur; }
                if (cur == endN) { bestReached = endN; break; }

                float curG = gScore[cur];
                foreach (var edge in cur.edges)
                {
                    if (closed.Contains(edge.to)) continue;
                    float nd = curG + Vector3.Distance(cur.pos, edge.to.pos);
                    if (!gScore.TryGetValue(edge.to, out float oldD) || nd < oldD)
                    {
                        gScore[edge.to] = nd;
                        fScore[edge.to] = nd + Vector3.Distance(edge.to.pos, endN.pos);
                        prev[edge.to] = cur;
                        if (!open.Contains(edge.to)) open.Add(edge.to);
                    }
                }
            }

            gpsPath.Add(transform.position);
            if (prev.ContainsKey(bestReached) || startN == bestReached)
            {
                var chain = new List<Vector3>();
                var c = bestReached;
                int guard = 0;
                while (c != null && guard++ < 1500)
                {
                    chain.Add(c.pos);
                    if (c == startN) break;
                    prev.TryGetValue(c, out c);
                }
                chain.Reverse();
                gpsPath.AddRange(chain);
            }
            gpsPath.Add(waypointPos);
        }

        private void SetWaypoint(float wx, float wz)
        {
            float wy = BaranovichiCityLoader.SampleTerrainHeight(wx, wz);
            waypointPos = new Vector3(wx, wy, wz);
            hasWaypoint = true;
            ComputeRoadPath();
            police?.ShowBanner("GPS-маршрут по дорогам построен!", 2.2f);
        }

        private void ClearWaypoint()
        {
            hasWaypoint = false;
            gpsPath.Clear();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Tab))
            {
                phoneOpen = !phoneOpen;
                SyncCursorState();
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                bigMapOpen = !bigMapOpen;
                if (bigMapOpen) mapPanOffset = Vector2.zero;
                SyncCursorState();
            }
            if (bigMapOpen)
            {
                float dt = Time.unscaledDeltaTime;
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    bigMapZoom = Mathf.Clamp(bigMapZoom - scroll * 65f, 120f, 2400f);
                }
                if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus)) bigMapZoom = Mathf.Max(120f, bigMapZoom - 380f * dt);
                if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) bigMapZoom = Mathf.Min(2400f, bigMapZoom + 380f * dt);

                float panSpd = bigMapZoom * 0.9f * dt;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) mapPanOffset.y += panSpd;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) mapPanOffset.y -= panSpd;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) mapPanOffset.x += panSpd;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) mapPanOffset.x -= panSpd;
                if (Input.GetMouseButton(1))
                {
                    mapPanOffset.x -= Input.GetAxis("Mouse X") * bigMapZoom * 0.06f;
                    mapPanOffset.y -= Input.GetAxis("Mouse Y") * bigMapZoom * 0.06f;
                }
            }
            if (Input.GetKeyDown(KeyCode.E) && !dialogOpen && !bigMapOpen)
            {
                TryOpenNearestNPCDialog();
                SyncCursorState();
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (bigMapOpen) bigMapOpen = false;
                else if (dialogOpen) CloseDialog();
                else if (phoneOpen) phoneOpen = false;
                SyncCursorState();
            }
        }

        private void SyncCursorState()
        {
            bool ui = phoneOpen || dialogOpen || bigMapOpen;
            Cursor.lockState = ui ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = ui;
            Time.timeScale = bigMapOpen ? 0f : 1f;
        }

        private BaranovichiNPC FindNearestTalkableNPC()
        {
            var npcs = FindObjectsByType<BaranovichiNPC>();
            BaranovichiNPC best = null;
            float bd = 4.6f;
            foreach (var n in npcs)
            {
                if (n == null || n.health <= 0f || n.boardedCar != null) continue;
                float d = Vector3.Distance(transform.position, n.transform.position);
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        private void TryOpenNearestNPCDialog()
        {
            var best = FindNearestTalkableNPC();
            if (best != null)
            {
                activeNpc = best;
                activeNpc.isTalking = true;
                dialogOpen = true;
                dialogReply = GetGreetingForNPC(best);
            }
        }

        private string GetGreetingForNPC(BaranovichiNPC npc)
        {
            if (npc.role == NPCRole.Police)
            {
                if (police != null && police.wantedLevel > 0)
                    return $"Гражданин Мельник! Вы в розыске ({police.wantedLevel} ★)! Решаем вопрос или едем в ГОВД?";
                return "Добрый день. Соблюдайте порядок на улицах Барановичей.";
            }
            if (npc.role == NPCRole.Medic) return "Здравствуйте! Скорая 103 на связи. Нужна помощь или просто мимо проходите?";
            if (npc.role == NPCRole.Fire) return "Здравия желаю! МЧС дежурит, всё под контролем.";
            if (npc.role == NPCRole.OPG) return "Здарова, босс! Жду приказа, район под нами.";

            switch (npc.archetype)
            {
                case NPCLifeArchetype.Alkoholic:
                    return "Эээ... ик... здарова, братишка! Нет пару рублей на опохмел? Трубы горят...";
                case NPCLifeArchetype.Gopnik:
                    return "Чё надо, земляк? С какого района будешь, кого знаешь?";
                case NPCLifeArchetype.Worker:
                    return "Привет, мужик. Только со смены иду, ноги гудят. Чё хотел?";
                case NPCLifeArchetype.Pensioner:
                    return "Здравствуй, сынок! Куда торопишься? Цены-то в магазине видел?!";
                case NPCLifeArchetype.Student:
                    return "Хай! Я тут с пар иду, голова кипит. Что случилось?";
                case NPCLifeArchetype.Businessman:
                    return "Добрый день. У меня времени в обрез — говорите коротко и по делу.";
                default:
                    return "Здарова, земляк! Чё нового по Барановичам?";
            }
        }

        private void CloseDialog()
        {
            if (activeNpc != null) activeNpc.isTalking = false;
            dialogOpen = false;
            activeNpc = null;
        }

        private void OnGUI()
        {
            GUI.skin.label.wordWrap = true;
            GUI.skin.box.wordWrap = true;
            DrawMinimap();
            if (bigMapOpen) DrawBigMap();
            if (phoneOpen && GTAModernUI.Instance == null) DrawPhone();
            if (dialogOpen && activeNpc != null) DrawDialog();
            else if (!phoneOpen && !bigMapOpen && (player == null || !player.IsInCar))
            {
                var nearNpc = FindNearestTalkableNPC();
                if (nearNpc != null)
                {
                    string label = $"<b>[E] Поговорить: {nearNpc.npcName}</b> ({nearNpc.GetDisplayRole()})";
                    GUI.Box(new Rect(Screen.width * 0.5f - 185f, Screen.height - 62f, 370f, 30f), label);
                }
            }
        }

        private void DrawMinimap()
        {
            if (minimapRT == null || bigMapOpen) return;
            float sz = 164f;
            float x = 16f, y = Screen.height - sz - 16f;
            GUI.Box(new Rect(x - 4, y - 4, sz + 8, sz + 26), "");
            Rect miniRect = new Rect(x, y, sz, sz);
            GUI.DrawTexture(miniRect, minimapRT);
            if (dotTex != null)
            {
                if (hasWaypoint && gpsPath.Count >= 2)
                {
                    DrawPathOnGui(miniRect, transform.position.x, transform.position.z, 95f, 1f, new Color(0.85f, 0.30f, 1.0f), 3f);
                }
                GUI.color = new Color(0.2f, 0.95f, 0.35f);
                GUI.DrawTexture(new Rect(x + sz * 0.5f - 4, y + sz * 0.5f - 4, 8, 8), dotTex);
                if (hasWaypoint)
                {
                    float wx = Mathf.Clamp(x + sz * 0.5f + ((waypointPos.x - transform.position.x) / 95f) * (sz * 0.5f), x + 3f, x + sz - 3f);
                    float wy = Mathf.Clamp(y + sz * 0.5f - ((waypointPos.z - transform.position.z) / 95f) * (sz * 0.5f), y + 3f, y + sz - 3f);
                    GUI.color = new Color(0.85f, 0.30f, 1.0f);
                    GUI.DrawTexture(new Rect(wx - 4, wy - 4, 8, 8), dotTex);
                }
                GUI.color = Color.white;
            }
            if (hasWaypoint)
            {
                float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(waypointPos.x, waypointPos.z));
                GUI.Label(new Rect(x + 4, y + sz + 1, sz, 20), $"<b>GPS: {Mathf.RoundToInt(d)} м</b> | M — карта");
            }
            else
            {
                GUI.Label(new Rect(x + 4, y + sz + 1, sz, 20), "<b>M — Карта Барановичей</b>");
            }
        }

        private void DrawBigMap()
        {
            if (bigMapRT == null) return;
            float w = Screen.width;
            float h = Mathf.Max(200f, Screen.height - 48f);
            float asp = w / h;
            Rect mapRect = new Rect(0f, 0f, w, h);
            GUI.DrawTexture(mapRect, bigMapRT, ScaleMode.StretchToFill);

            GUI.Box(new Rect(14f, 10f, 560f, 30f), "<b>КАРТА БАРАНОВИЧЕЙ (ПАУЗА)</b> • ЛКМ — метка | Колесо — зум | ПКМ/WASD — сдвиг");

            float camX = transform.position.x + mapPanOffset.x;
            float camZ = transform.position.z + mapPanOffset.y;

            if (dotTex != null)
            {
                if (hasWaypoint && gpsPath.Count >= 2)
                {
                    DrawPathOnGui(mapRect, camX, camZ, bigMapZoom, asp, new Color(0.85f, 0.30f, 1.0f), 4f);
                }

                // Метки свободного транспорта на карте: машины на обочинах (голубые) и велики/самокаты во дворах (салатовые)
                var allVeh = FindObjectsByType<CarPhysicsController>();
                for (int v = 0; v < allVeh.Length; v++)
                {
                    var vc = allVeh[v];
                    if (vc == null || vc.isPlayerDriving || vc.GetComponent<CityTrafficCar>() != null) continue;
                    float vx = w * 0.5f + ((vc.transform.position.x - camX) / (bigMapZoom * asp)) * (w * 0.5f);
                    float vy = h * 0.5f - ((vc.transform.position.z - camZ) / bigMapZoom) * (h * 0.5f);
                    if (mapRect.Contains(new Vector2(vx, vy)))
                    {
                        GUI.color = vc.IsTwoWheeler ? new Color(0.25f, 0.95f, 0.78f) : new Color(0.35f, 0.70f, 1.0f);
                        GUI.DrawTexture(new Rect(vx - 3, vy - 3, 6, 6), dotTex);
                    }
                }
                float px = w * 0.5f + ((transform.position.x - camX) / (bigMapZoom * asp)) * (w * 0.5f);
                float py = h * 0.5f - ((transform.position.z - camZ) / bigMapZoom) * (h * 0.5f);
                if (mapRect.Contains(new Vector2(px, py)))
                {
                    GUI.color = new Color(0.2f, 0.95f, 0.35f);
                    GUI.DrawTexture(new Rect(px - 6, py - 6, 12, 12), dotTex);
                }
                if (hasWaypoint)
                {
                    float wx = w * 0.5f + ((waypointPos.x - camX) / (bigMapZoom * asp)) * (w * 0.5f);
                    float wy = h * 0.5f - ((waypointPos.z - camZ) / bigMapZoom) * (h * 0.5f);
                    if (mapRect.Contains(new Vector2(wx, wy)))
                    {
                        GUI.color = new Color(0.85f, 0.30f, 1.0f);
                        GUI.DrawTexture(new Rect(wx - 7, wy - 7, 14, 14), dotTex);
                    }
                }
                GUI.color = Color.white;
            }

            // Подписи всех микрорайонов Барановичей прямо на карте
            var districts = new (string title, Vector2 pos)[]
            {
                ("ЦЕНТР\n(Пл. Ленина / ГОВД)", new Vector2(120f, 0f)),
                ("СЕВЕРНЫЙ\n(Ледовый / Светилово)", new Vector2(-1000f, 1650f)),
                ("ТЕКСТИЛЬНЫЙ\n(БПХО / ДК)", new Vector2(1580f, 1480f)),
                ("ПОЛЕССКИЙ\n(ЖД Вокзал)", new Vector2(540f, 320f)),
                ("ВОЕННЫЙ ГОРОДОК\n(61-я ИАБ)", new Vector2(1550f, -1100f)),
                ("БОРОВКИ\n(Школа / Евроопт)", new Vector2(3040f, -1770f)),
                ("ЮЖНЫЙ\n(Барановичи-Центр.)", new Vector2(-890f, -2260f)),
                ("ЗАПАДНЫЙ\n(Больница)", new Vector2(-420f, -420f)),
                ("ТРЕТЬЯКИ\n(Молодой парк)", new Vector2(-310f, 380f))
            };
            foreach (var d in districts)
            {
                float dx = w * 0.5f + ((d.pos.x - camX) / (bigMapZoom * asp)) * (w * 0.5f);
                float dy = h * 0.5f - ((d.pos.y - camZ) / bigMapZoom) * (h * 0.5f);
                if (dx > 40f && dx < w - 40f && dy > 40f && dy < h - 30f)
                {
                    GUI.Box(new Rect(dx - 78f, dy - 18f, 156f, 36f), $"<color=#ffeb3b><b>{d.title}</b></color>");
                }
            }

            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && mapRect.Contains(ev.mousePosition))
            {
                float nx = (ev.mousePosition.x - w * 0.5f) / (w * 0.5f);
                float nz = (h * 0.5f - ev.mousePosition.y) / (h * 0.5f);
                SetWaypoint(camX + nx * (bigMapZoom * asp), camZ + nz * bigMapZoom);
                ev.Use();
            }

            GUI.Box(new Rect(0f, h, w, 48f), "");
            float btnY = h + 9f;
            if (GUI.Button(new Rect(16f, btnY, 110f, 30f), "+ Приблизить")) bigMapZoom = Mathf.Max(120f, bigMapZoom * 0.75f);
            if (GUI.Button(new Rect(134f, btnY, 110f, 30f), "- Отдалить")) bigMapZoom = Mathf.Min(2400f, bigMapZoom * 1.35f);
            if (GUI.Button(new Rect(252f, btnY, 105f, 30f), "На игрока")) mapPanOffset = Vector2.zero;
            if (GUI.Button(new Rect(365f, btnY, 105f, 30f), "Весь город"))
            {
                bigMapZoom = 2150f;
                mapPanOffset = new Vector2(350f - transform.position.x, -150f - transform.position.z);
            }
            if (hasWaypoint && GUI.Button(new Rect(478f, btnY, 110f, 30f), "Снять метку")) ClearWaypoint();
            if (GUI.Button(new Rect(w - 130f, btnY, 114f, 30f), "Закрыть [M]")) { bigMapOpen = false; SyncCursorState(); }
        }

        private void DrawPathOnGui(Rect r, float camX, float camZ, float zoom, float asp, Color col, float thickness)
        {
            GUI.BeginGroup(r);
            GUI.color = col;
            for (int i = 0; i < gpsPath.Count - 1; i++)
            {
                Vector3 a = gpsPath[i], b = gpsPath[i + 1];
                float ax = r.width * 0.5f + ((a.x - camX) / (zoom * asp)) * (r.width * 0.5f);
                float ay = r.height * 0.5f - ((a.z - camZ) / zoom) * (r.height * 0.5f);
                float bx = r.width * 0.5f + ((b.x - camX) / (zoom * asp)) * (r.width * 0.5f);
                float by = r.height * 0.5f - ((b.z - camZ) / zoom) * (r.height * 0.5f);

                Vector2 p0 = new Vector2(ax, ay), p1 = new Vector2(bx, by);
                float len = Vector2.Distance(p0, p1);
                if (len < 0.8f || len > 4000f) continue;
                float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
                Matrix4x4 prev = GUI.matrix;
                GUIUtility.RotateAroundPivot(ang, p0);
                GUI.DrawTexture(new Rect(p0.x, p0.y - thickness * 0.5f, len, thickness), dotTex);
                GUI.matrix = prev;
            }
            GUI.color = Color.white;
            GUI.EndGroup();
        }

        private void DrawPhone()
        {
            float w = 310f, h = 470f;
            float x = Screen.width - w - 20f, y = Screen.height - h - 20f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUI.Label(new Rect(x + 12, y + 8, w - 24, 22), $"<b>A1 BY 4G</b> • Барановичи   {player.moneyBYN} BYN");
            GUI.Label(new Rect(x + 12, y + 28, w - 24, 20), $"HP: {Mathf.RoundToInt(player.health)} | Авторитет: {player.authority}/100 | {(police != null && police.wantedLevel > 0 ? new string('★', police.wantedLevel) : "Чисто")}");

            Rect inner = new Rect(x + 12, y + 54, w - 24, h - 102);
            GUILayout.BeginArea(inner);
            scrollPos = GUILayout.BeginScrollView(scrollPos);

            if (phoneTab == "home")
            {
                if (GUILayout.Button("🚗  av.by — Авторынок и Аренда", GUILayout.Height(40))) phoneTab = "av";
                if (GUILayout.Button("📱  Соцсеть «Барановичи Live»", GUILayout.Height(40))) phoneTab = "social";
                if (GUILayout.Button("📰  Новости Барановичи 24", GUILayout.Height(40))) phoneTab = "news";
                if (GUILayout.Button("🚓  Службы 101/102/103, ОПГ, Банк", GUILayout.Height(40))) phoneTab = "services";
                if (GUILayout.Button("🗺️  Районы Барановичей (Навигатор)", GUILayout.Height(40))) phoneTab = "districts";
                if (GUILayout.Button("🌗  Перемотать время (+6 ч)")) CycleTime();
                if (GUILayout.Button("🌦️  Сменить погоду (Ясно/Дождь/Снег)")) WeatherAndTimeSystem.Instance?.CycleWeather();
                if (GUILayout.Button("🎬  Пересмотреть кат-сцену (Психушка)"))
                {
                    phoneOpen = false;
                    SyncCursorState();
                    PsychWardAndMenuSystem.Instance?.StartIntroCutscene();
                }
            }
            else if (phoneTab == "districts")
            {
                GUILayout.Label("<b>Навигатор по районам Барановичей</b>");
                DrawDistrictBtn("Центр (Пл. Ленина / Октябрь)", new Vector3(145f, 0f, -22f));
                DrawDistrictBtn("Центр — ГОВД (Чкалова 5)", new Vector3(642f, 0f, -180f));
                DrawDistrictBtn("Северный — Ледовый / Светилово", new Vector3(-1017f, 0f, 1680f));
                DrawDistrictBtn("Текстильный — БПХО / ДК", new Vector3(1560f, 0f, 1440f));
                DrawDistrictBtn("Полесский — ЖД Вокзал", new Vector3(540f, 0f, 295f));
                DrawDistrictBtn("Военный городок — 61-я ИАБ", new Vector3(1510f, 0f, -1135f));
                DrawDistrictBtn("Боровки — Школа / Евроопт", new Vector3(3040f, 0f, -1790f));
                DrawDistrictBtn("Южный — Барановичи-Центр.", new Vector3(-890f, 0f, -2280f));
                DrawDistrictBtn("Западный — Городская больница", new Vector3(-420f, 0f, -440f));
                DrawDistrictBtn("Третьяки — Молодой парк", new Vector3(-310f, 0f, 340f));
                GUILayout.Space(6);
                GUILayout.Label("<b>💼 Места для заработка (BYN):</b>");
                DrawDistrictBtn("Работа: Курьер Евроопт (+85 BYN)", new Vector3(-45f, 0f, -2f));
                DrawDistrictBtn("Работа: СТО Центр (+60 BYN)", new Vector3(210f, 0f, -96f));
                DrawDistrictBtn("Работа: Грузчик БПХО (+45 BYN)", new Vector3(1610f, 0f, 1465f));
                DrawDistrictBtn("Работа: Такси Вокзал (+110 BYN)", new Vector3(540f, 0f, 304f));
                DrawDistrictBtn("Работа: СТО Северный (+60 BYN)", new Vector3(-920f, 0f, 1570f));
            }
            else if (phoneTab == "av")
            {
                GUILayout.Label("<b>av.by/baranovichi — Доставка авто</b>");
                DrawBuyCarBtn("Аренда VW Passat B5", 45, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[6]);
                DrawBuyCarBtn("Купить VW Passat B5", 12500, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[1]);
                DrawBuyCarBtn("Купить BMW E39 525i", 18500, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[3]);
                DrawBuyCarBtn("Купить Маршрутку Sprinter", 42000, VehicleKind.Van, RealisticCarBuilder.DiversePaints[7]);
                DrawBuyCarBtn("Купить Geely Atlas Pro", 68000, VehicleKind.SUV, RealisticCarBuilder.DiversePaints[4]);
            }
            else if (phoneTab == "social")
            {
                GUILayout.Label("<b>Барановичи Live</b>");
                GUILayout.BeginHorizontal();
                newPostText = GUILayout.TextField(newPostText, 90);
                if (GUILayout.Button("Пост", GUILayout.Width(54)) && !string.IsNullOrWhiteSpace(newPostText))
                {
                    posts.Insert(0, new Post { author = "Данил Мельник", text = newPostText.Trim(), likes = 1, liked = true });
                    newPostText = "";
                }
                GUILayout.EndHorizontal();
                foreach (var p in posts)
                {
                    GUILayout.BeginVertical("box");
                    GUILayout.Label($"<b>{p.author}</b>\n{p.text}");
                    if (GUILayout.Button($"{(p.liked ? "❤️" : "🤍")} {p.likes}"))
                    {
                        p.liked = !p.liked;
                        p.likes += p.liked ? 1 : -1;
                    }
                    GUILayout.EndVertical();
                }
            }
            else if (phoneTab == "news")
            {
                GUILayout.Label("<b>baranovichi24.by</b>");
                if (police != null && police.wantedLevel > 0)
                {
                    GUILayout.Box($"🚨 СРОЧНО ГОВД: В городе объявлен перехват Данила Мельника ({police.wantedLevel} ★)!");
                }
                GUILayout.Box("🚗 На улицах Ленина и Советской выросло число авто — работает новый автопарк.");
                GUILayout.Box("🚆 БелЖД: Полесский вокзал работает в штатном режиме.");
            }
            else if (phoneTab == "services")
            {
                GUILayout.Label("<b>Службы, ОПГ и БеларусБанк</b>");
                if (GUILayout.Button("🏥 Купить аптечку (+50 HP) — 18 BYN"))
                {
                    if (player.moneyBYN >= 18) { player.moneyBYN -= 18; player.health = Mathf.Min(100f, player.health + 50f); police?.ShowBanner("+50 HP!", 2f); }
                    else police?.ShowBanner("Нужно 18 BYN!", 2f);
                }
                if (GUILayout.Button("👊 Вызвать ОПГ (+2 бойца) — 120 BYN"))
                {
                    if (player.moneyBYN >= 120) { player.moneyBYN -= 120; SpawnOPGFighters(); }
                    else police?.ShowBanner("Нужно 120 BYN!", 2f);
                }
                if (GUILayout.Button("🕵️ Решала ГОВД (снять розыск)") && police != null && police.wantedLevel > 0)
                {
                    int cost = police.wantedLevel * 150;
                    if (player.moneyBYN >= cost) { player.moneyBYN -= cost; police.wantedLevel = 0; police.ShowBanner($"Дело замято (-{cost} BYN)", 2.5f); }
                    else police?.ShowBanner($"Нужно {cost} BYN!", 2f);
                }
                if (GUILayout.Button("🚓 102 Вызвать наряд ППС")) SpawnServiceCar(VehicleKind.Police);
                if (GUILayout.Button("🚑 103 Вызвать Скорую")) SpawnServiceCar(VehicleKind.Ambulance);
                if (GUILayout.Button("🚒 101 Вызвать МЧС")) SpawnServiceCar(VehicleKind.Fire);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (GUI.Button(new Rect(x + 12, y + h - 38, 136, 28), "⌂ Домой")) phoneTab = "home";
            if (GUI.Button(new Rect(x + w - 148, y + h - 38, 136, 28), "✕ Убрать (P)")) phoneOpen = false;
        }

        public void PublicCycleTime() => CycleTime();
        public void PublicClosePhone() { phoneOpen = false; SyncCursorState(); }

        public void PublicTeleportTo(string label, Vector3 targetPos)
        {
            if (player == null || player.IsInCar) return;
            targetPos.y = BaranovichiCityLoader.SampleTerrainHeight(targetPos.x, targetPos.z) + 0.7f;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = targetPos;
            if (cc != null) cc.enabled = true;
            phoneOpen = false;
            SyncCursorState();
            police?.ShowBanner($"Прибыли: {label}", 2.6f);
        }

        public void PublicBuyCar(string label, int cost, VehicleKind kind, Color paint)
        {
            if (player == null) return;
            if (player.moneyBYN >= cost)
            {
                player.moneyBYN -= cost;
                Vector3 spawnPos = transform.position + transform.forward * 5.2f + Vector3.up * 0.25f;
                RealisticCarBuilder.BuildCar($"Ordered_{kind}", kind, paint, spawnPos, transform.rotation);
                posts.Insert(0, new Post { author = "Очевидец Барановичи", text = $"Кто-то только что заказал {label} с av.by прямо к себе!", likes = 3 });
                police?.ShowBanner($"{label} доставлен рядом!", 3f);
            }
            else police?.ShowBanner($"Нужно {cost} BYN!", 2.5f);
        }

        public void PublicBuyMedkit()
        {
            if (player == null) return;
            if (player.moneyBYN >= 18) { player.moneyBYN -= 18; player.health = Mathf.Min(100f, player.health + 50f); police?.ShowBanner("+50 HP!", 2f); }
            else police?.ShowBanner("Нужно 18 BYN!", 2f);
        }

        public void PublicCallOPG()
        {
            if (player == null) return;
            if (player.moneyBYN >= 120) { player.moneyBYN -= 120; SpawnOPGFighters(); }
            else police?.ShowBanner("Нужно 120 BYN!", 2f);
        }

        public void PublicBribePolice()
        {
            if (player == null || police == null || police.wantedLevel <= 0) return;
            int cost = police.wantedLevel * 150;
            if (player.moneyBYN >= cost) { player.moneyBYN -= cost; police.wantedLevel = 0; police.ShowBanner($"Дело замято (-{cost} BYN)", 2.5f); }
            else police?.ShowBanner($"Нужно {cost} BYN!", 2f);
        }

        public void PublicCallService(VehicleKind kind) => SpawnServiceCar(kind);
        public int PublicPostsCount => posts.Count;
        public (string author, string text, int likes, bool liked) PublicGetPost(int i) => (posts[i].author, posts[i].text, posts[i].likes, posts[i].liked);
        public void PublicToggleLike(int i) { posts[i].liked = !posts[i].liked; posts[i].likes += posts[i].liked ? 1 : -1; }
        public void PublicAddPost(string txt)
        {
            if (!string.IsNullOrWhiteSpace(txt))
                posts.Insert(0, new Post { author = "Данил Мельник", text = txt.Trim(), likes = 1, liked = true });
        }

        private void DrawDistrictBtn(string label, Vector3 targetPos)
        {
            if (GUILayout.Button(label, GUILayout.Height(32)) && player != null && !player.IsInCar)
            {
                targetPos.y = BaranovichiCityLoader.SampleTerrainHeight(targetPos.x, targetPos.z) + 0.7f;
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = targetPos;
                if (cc != null) cc.enabled = true;
                phoneOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                police?.ShowBanner($"Прибыли: {label}", 2.6f);
            }
        }

        private void DrawBuyCarBtn(string label, int cost, VehicleKind kind, Color paint)
        {
            if (GUILayout.Button($"{label} — {cost} BYN", GUILayout.Height(34)))
            {
                if (player.moneyBYN >= cost)
                {
                    player.moneyBYN -= cost;
                    Vector3 spawnPos = transform.position + transform.forward * 5.2f + Vector3.up * 0.25f;
                    RealisticCarBuilder.BuildCar($"Ordered_{kind}", kind, paint, spawnPos, transform.rotation);
                    posts.Insert(0, new Post { author = "Очевидец Барановичи", text = $"Кто-то только что заказал {label} с av.by прямо к себе!", likes = 3 });
                    police?.ShowBanner($"{label} доставлен рядом!", 3f);
                }
                else
                {
                    police?.ShowBanner($"Нужно {cost} BYN!", 2.5f);
                }
            }
        }

        private void SpawnOPGFighters()
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 pos = transform.position + transform.right * (i == 0 ? -2.5f : 2.5f) - transform.forward * 2.5f;
                var go = new GameObject($"NPC_OPG_{i}");
                go.transform.position = pos;
                CharacterVisualBuilder.BuildHumanVisual(go.transform, NPCRole.OPG, false);
                var col = go.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.9f, 0f); col.height = 1.8f; col.radius = 0.35f;
                var npc = go.AddComponent<BaranovichiNPC>();
                npc.role = NPCRole.OPG;
            }
            police?.ShowBanner("2 бойца ОПГ прибыли на связь!", 3f);
        }

        private void SpawnServiceCar(VehicleKind kind)
        {
            Vector3 pos = transform.position + transform.forward * 10f + Vector3.up * 0.3f;
            RealisticCarBuilder.BuildCar($"Service_{kind}", kind, Color.white, pos, Quaternion.LookRotation(-transform.forward));
            police?.ShowBanner($"Служба {kind} прибыла!", 2.5f);
        }

        private void CycleTime()
        {
            if (WeatherAndTimeSystem.Instance != null)
            {
                WeatherAndTimeSystem.Instance.AdvanceHours(6f);
                police?.ShowBanner($"Время: {WeatherAndTimeSystem.Instance.GetFormattedTime()}", 2f);
            }
        }

        private void DrawDialog()
        {
            float w = 540f, h = 250f;
            float x = (Screen.width - w) * 0.5f, y = Screen.height - h - 24f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUILayout.BeginArea(new Rect(x + 14, y + 12, w - 28, h - 24));
            GUILayout.Label($"<b>{activeNpc.npcName}</b> — {activeNpc.GetDisplayRole()}  <i>({activeNpc.currentActivity})</i>");
            GUILayout.Label(dialogReply);
            GUILayout.Space(6);

            if (activeNpc.role == NPCRole.Police && police != null && police.wantedLevel > 0)
            {
                int fine = police.wantedLevel * 80;
                if (GUILayout.Button($"1. Оплатить официальный штраф ({fine} BYN)"))
                {
                    if (player.moneyBYN >= fine) { player.moneyBYN -= fine; police.wantedLevel = 0; dialogReply = "Квитанция оформлена. Свободен!"; }
                    else dialogReply = "Денег нет! Пакуем в ГОВД!";
                }
                int bribe = Mathf.Max(30, fine / 2);
                if (GUILayout.Button($"2. Договориться по-тихому ({bribe} BYN)"))
                {
                    if (player.authority >= 45 && player.moneyBYN >= bribe)
                    {
                        player.moneyBYN -= bribe;
                        police.wantedLevel = 0;
                        dialogReply = "Ладно, Мельник, на первый раз не видел тебя. Вали отсюда.";
                    }
                    else if (player.authority < 45) dialogReply = "С таким авторитетом даже не подходи с такими разговорами!";
                    else dialogReply = "Не хватает наличных! Оформляем протокол.";
                }
            }
            else if (activeNpc.role == NPCRole.Medic)
            {
                if (GUILayout.Button("1. «Как смена на скорой?»"))
                    dialogReply = "Вызовов хватает: то на Южном кто-то упадёт, то лихачи на проспекте кого-то зацепят.";
                if (GUILayout.Button("2. «Подлечите, пожалуйста (25 BYN)»"))
                {
                    if (player.moneyBYN >= 25)
                    {
                        player.moneyBYN -= 25;
                        player.health = Mathf.Min(100f, player.health + 45f);
                        dialogReply = "Готово, держитесь крепче и не лезьте в драки!";
                    }
                    else dialogReply = "Извините, лекарства сейчас не бесплатные — нужно 25 BYN.";
                }
            }
            else if (activeNpc.role == NPCRole.Police || activeNpc.role == NPCRole.Fire || activeNpc.role == NPCRole.OPG)
            {
                if (GUILayout.Button("1. «Как обстановка в Барановичах?»"))
                {
                    dialogReply = activeNpc.role == NPCRole.Police ? "Патрулируем Центр и Северный, смотрим за порядком."
                        : activeNpc.role == NPCRole.Fire ? "Пока без пожаров, тьфу-тьфу. На улице аккуратнее."
                        : posts.Count > 0 ? $"Пацаны пишут в Барановичи Live: {posts[0].text}" : "На районе всё ровно, босс.";
                }
            }
            else
            {
                if (GUILayout.Button("1. «Чё по жизни и что нового в городе?»"))
                {
                    string news = posts.Count > 0 ? posts[Random.Range(0, posts.Count)].text : "Всё тихо на районе.";
                    switch (activeNpc.archetype)
                    {
                        case NPCLifeArchetype.Alkoholic:
                            dialogReply = $"Эх, вчера с Толиком у Копеечки сидели... Говорят: {news}";
                            break;
                        case NPCLifeArchetype.Gopnik:
                            dialogReply = $"Да пацаны на районе трут, что {news}";
                            break;
                        case NPCLifeArchetype.Worker:
                            dialogReply = $"Цены растут, а смены длинные... Слышал, {news}";
                            break;
                        case NPCLifeArchetype.Pensioner:
                            dialogReply = $"Ой, молодёжь носится как угорелая! Вон соседка говорила: {news}";
                            break;
                        case NPCLifeArchetype.Student:
                            dialogReply = $"Короче, в телеге Барановичи Live все постят: {news}";
                            break;
                        case NPCLifeArchetype.Businessman:
                            dialogReply = $"Налоги душат, аренда растёт. Из новостей: {news}";
                            break;
                        default:
                            dialogReply = $"В Барановичи Live пишут: {news}";
                            break;
                    }
                }

                if (activeNpc.archetype == NPCLifeArchetype.Alkoholic && !activeNpc.helpedByPlayer)
                {
                    if (GUILayout.Button("2. «Держи 5 BYN на опохмел»"))
                    {
                        if (player.moneyBYN >= 5)
                        {
                            player.moneyBYN -= 5;
                            activeNpc.helpedByPlayer = true;
                            player.authority = Mathf.Min(DanilController.MaxAuthority, player.authority + 2);
                            dialogReply = "Вот это ты настоящий мужик, Данил! Уважаю! Говорят, у вокзала и в промзоне сейчас неплохо платят.";
                        }
                        else dialogReply = "У самого по карманам пусто? Ну бывай тогда...";
                    }
                }

                bool canInviteToOPG = activeNpc.archetype == NPCLifeArchetype.Gopnik
                    || activeNpc.archetype == NPCLifeArchetype.Worker
                    || activeNpc.archetype == NPCLifeArchetype.Student
                    || activeNpc.archetype == NPCLifeArchetype.Alkoholic;

                if (canInviteToOPG && !activeNpc.recruitedAttempted && GUILayout.Button("3. «Го в мою ОПГ „Барановичи“!»"))
                {
                    activeNpc.recruitedAttempted = true;
                    bool agreed = false;
                    if (activeNpc.archetype == NPCLifeArchetype.Gopnik)
                        agreed = player.authority >= 35 || Random.value < 0.55f;
                    else if (activeNpc.archetype == NPCLifeArchetype.Worker)
                        agreed = player.authority >= 60 && Random.value < 0.45f;
                    else if (activeNpc.archetype == NPCLifeArchetype.Student)
                        agreed = player.authority >= 50 && Random.value < 0.30f;
                    else if (activeNpc.archetype == NPCLifeArchetype.Alkoholic)
                        agreed = activeNpc.helpedByPlayer && Random.value < 0.35f;

                    if (agreed)
                    {
                        activeNpc.role = NPCRole.OPG;
                        activeNpc.currentActivity = "Прикрывает Данила";
                        dialogReply = activeNpc.archetype == NPCLifeArchetype.Gopnik
                            ? "Погнали, босс! Покажем этому городу, кто тут главный!"
                            : "Ладно, уговорил! С такими условиями я в деле.";
                    }
                    else
                    {
                        dialogReply = activeNpc.archetype == NPCLifeArchetype.Gopnik
                            ? "Сорян, но авторитета у тебя пока маловато. Подкачайся на районе!"
                            : activeNpc.archetype == NPCLifeArchetype.Worker
                            ? "Не, мужик, мне семью кормить надо и завтра к 7 на завод!"
                            : activeNpc.archetype == NPCLifeArchetype.Student
                            ? "Не-не, у меня сессия, мне проблемы с ГОВД вообще не нужны."
                            : "Ик... я до ларька еле дошёл, какой из меня боец ОПГ...";
                    }
                }
            }
            if (GUILayout.Button("Закрыть (Esc)")) CloseDialog();
            GUILayout.EndArea();
        }
    }
}
