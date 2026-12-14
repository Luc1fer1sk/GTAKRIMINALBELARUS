using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Главное меню, меню настроек (Esc) и стартовая драматичная кат-сцена
    /// побега из психбольницы с падением Данила головой в унитаз с какашками.
    /// </summary>
    public class PsychWardAndMenuSystem : MonoBehaviour
    {
        public static PsychWardAndMenuSystem Instance { get; private set; }

        public bool mainMenuOpen = true;
        public bool pauseOpen = false;
        public bool settingsOpen = false;
        public bool cutsceneActive = false;
        public bool escapeMissionActive = false;

        private float cutsceneTimer = 0f;
        private int fxStage = 0;
        private Transform toiletRoom;
        private Transform escapeGate;
        private GameObject escapeBeacon;
        private Vector3 escapeGatePos;
        private readonly System.Collections.Generic.List<GameObject> cutsceneFx = new System.Collections.Generic.List<GameObject>();
        private Material poopMatCache;

        private DanilController player;
        private PoliceSystem police;
        private UnityPhoneAndDialog phoneUI;

        public static void EnsureExists(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("PsychWard_And_Menu");
            if (parent != null) go.transform.SetParent(parent, false);
            Instance = go.AddComponent<PsychWardAndMenuSystem>();
        }

        private void Start()
        {
            player = FindAnyObjectByType<DanilController>();
            police = FindAnyObjectByType<PoliceSystem>();
            phoneUI = FindAnyObjectByType<UnityPhoneAndDialog>();
            BuildPsychWardAndToilet();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void BuildPsychWardAndToilet()
        {
            float baseY = BaranovichiCityLoader.SampleTerrainHeight(-365f, -370f);
            var pw = new GameObject("PsychWard_Complex").transform;
            pw.SetParent(transform, false);
            pw.position = new Vector3(-365f, baseY, -370f);

            var wallMat = MakeMat(new Color(0.84f, 0.86f, 0.82f), 0.15f);
            var roofMat = MakeMat(new Color(0.26f, 0.28f, 0.30f), 0.3f);
            var gateMat = MakeMat(new Color(0.18f, 0.55f, 0.25f), 0.4f);

            // Здание психбольницы и забор с воротами
            Box("PsychWard_Building", pw, new Vector3(0f, 5f, 0f), new Vector3(28f, 10f, 14f), wallMat);
            Box("PsychWard_Roof", pw, new Vector3(0f, 10.4f, 0f), new Vector3(29f, 0.9f, 15f), roofMat);
            var tmGo = new GameObject("PsychWard_Sign");
            tmGo.transform.SetParent(pw, false);
            tmGo.transform.localPosition = new Vector3(0f, 8.6f, -7.2f);
            tmGo.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var tm = tmGo.AddComponent<TextMesh>();
            tm.text = "ПСИХБОЛЬНИЦА №1";
            tm.characterSize = 0.085f;
            tm.fontSize = 56;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.82f, 0.14f, 0.14f);

            escapeGate = new GameObject("PsychWard_EscapeGate").transform;
            escapeGate.SetParent(pw, false);
            escapeGate.localPosition = new Vector3(36f, 0f, 22f);
            escapeGatePos = escapeGate.position;
            Box("Gate_PillarL", escapeGate, new Vector3(-4f, 2f, 0f), new Vector3(0.8f, 4f, 0.8f), wallMat);
            Box("Gate_PillarR", escapeGate, new Vector3(4f, 2f, 0f), new Vector3(0.8f, 4f, 0.8f), wallMat);
            Box("Gate_Arch", escapeGate, new Vector3(0f, 4.1f, 0f), new Vector3(9f, 0.7f, 0.9f), gateMat);

            // Отдельный павильон туалета психбольницы для кат-сцены (рядом, внутри огороженной комнаты)
            toiletRoom = new GameObject("PsychWard_ToiletRoom").transform;
            toiletRoom.SetParent(pw, false);
            toiletRoom.localPosition = new Vector3(0f, 35f, 0f); // Изолированная комната высоко над двором
            var tileMat = MakeMat(new Color(0.76f, 0.82f, 0.78f), 0.35f);
            var floorMat = MakeMat(new Color(0.55f, 0.58f, 0.56f), 0.65f);
            var porcelain = MakeMat(new Color(0.95f, 0.96f, 0.98f), 0.85f);
            var poopMat = MakeMat(new Color(0.32f, 0.18f, 0.07f), 0.4f);

            Box("Toilet_Floor", toiletRoom, new Vector3(0f, -0.1f, 0f), new Vector3(5.5f, 0.2f, 5.5f), floorMat);
            Box("Toilet_WallBack", toiletRoom, new Vector3(0f, 1.8f, 2.6f), new Vector3(5.5f, 3.6f, 0.2f), tileMat);
            Box("Toilet_WallL", toiletRoom, new Vector3(-2.6f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 5.5f), tileMat);
            Box("Toilet_WallR", toiletRoom, new Vector3(2.6f, 1.8f, 0f), new Vector3(0.2f, 3.6f, 5.5f), tileMat);
            Box("Toilet_Ceiling", toiletRoom, new Vector3(0f, 3.6f, 0f), new Vector3(5.5f, 0.2f, 5.5f), tileMat);

            // Яркий свет внутри комнаты туалета, чтобы всё было чётко видно
            var lightGo = new GameObject("Toilet_Lamp");
            lightGo.transform.SetParent(toiletRoom, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.0f, 0f);
            var tl = lightGo.AddComponent<Light>();
            tl.type = LightType.Point;
            tl.range = 10f;
            tl.intensity = 7.5f;
            tl.color = new Color(1.0f, 0.96f, 0.88f);

            var sinkMat = porcelain;
            Box("Toilet_Sink", toiletRoom, new Vector3(-2.1f, 0.85f, 1.5f), new Vector3(0.55f, 0.25f, 0.70f), sinkMat);

            poopMatCache = poopMat;
            // Унитаз у задней стены (центр чаши: x=0, y=0.48, z=1.65)
            Box("Toilet_Base", toiletRoom, new Vector3(0f, 0.22f, 1.65f), new Vector3(0.50f, 0.44f, 0.58f), porcelain);
            Box("Toilet_Tank", toiletRoom, new Vector3(0f, 0.75f, 2.15f), new Vector3(0.52f, 0.65f, 0.24f), porcelain);
            Box("Toilet_Rim", toiletRoom, new Vector3(0f, 0.47f, 1.65f), new Vector3(0.56f, 0.08f, 0.64f), porcelain);
            Box("Toilet_LidOpen", toiletRoom, new Vector3(0f, 0.82f, 1.98f), new Vector3(0.48f, 0.54f, 0.05f), porcelain);
            // Какашки внутри унитаза
            for (int i = 0; i < 4; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(p.GetComponent<Collider>());
                p.name = $"Toilet_Poop_{i}";
                p.transform.SetParent(toiletRoom, false);
                p.transform.localPosition = new Vector3((i - 1.5f) * 0.07f, 0.44f, 1.62f + (i % 2) * 0.05f);
                p.transform.localScale = new Vector3(0.11f, 0.08f, 0.14f);
                p.GetComponent<Renderer>().sharedMaterial = poopMat;
            }
        }

        private void CleanupCutsceneFX()
        {
            for (int i = 0; i < cutsceneFx.Count; i++)
            {
                if (cutsceneFx[i] != null) Destroy(cutsceneFx[i]);
            }
            cutsceneFx.Clear();
        }

        private void SpawnFloorPoop(Vector3 localPos, Vector3 scale)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(toiletRoom, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = poopMatCache;
            cutsceneFx.Add(p);
        }

        public void StartIntroCutscene()
        {
            CleanupCutsceneFX();
            mainMenuOpen = false;
            pauseOpen = false;
            settingsOpen = false;
            Time.timeScale = 1f;
            cutsceneActive = true;
            cutsceneTimer = 0f;
            fxStage = 0;
            if (player != null)
            {
                if (player.IsInCar) player.SendMessage("ToggleCar", SendMessageOptions.DontRequireReceiver);
                player.SetCutsceneLock(true);
                player.transform.position = toiletRoom.position + new Vector3(0f, 0.05f, -1.2f);
                player.transform.rotation = Quaternion.identity;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void FinishCutsceneAndStartEscape()
        {
            CleanupCutsceneFX();
            cutsceneActive = false;
            escapeMissionActive = true;
            if (player != null)
            {
                player.SetCutsceneLock(false);
                float y = BaranovichiCityLoader.SampleTerrainHeight(-365f, -382f);
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(-365f, y + 0.6f, -382f);
                player.transform.rotation = Quaternion.LookRotation(escapeGatePos - player.transform.position);
                if (cc != null) cc.enabled = true;
            }

            // Спавним 2 злых санитаров в погоню
            for (int i = 0; i < 2; i++)
            {
                var ord = new GameObject($"PsychWard_Orderly_{i}");
                float oy = BaranovichiCityLoader.SampleTerrainHeight(-370f + i * 10f, -376f);
                ord.transform.position = new Vector3(-370f + i * 10f, oy + 0.16f, -376f);
                CharacterVisualBuilder.BuildHumanVisual(ord.transform, NPCRole.Medic, false);
                var col = ord.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.9f, 0f); col.height = 1.8f; col.radius = 0.35f;
                var npc = ord.AddComponent<BaranovichiNPC>();
                npc.role = NPCRole.Medic;
                npc.isHostile = true;
                npc.walkSpeed = 4.2f;
            }

            if (escapeBeacon != null) Destroy(escapeBeacon);
            escapeBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(escapeBeacon.GetComponent<Collider>());
            escapeBeacon.transform.position = escapeGatePos + Vector3.up * 15f;
            escapeBeacon.transform.localScale = new Vector3(1.8f, 15f, 1.8f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = new Color(0.2f, 0.95f, 0.35f, 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.35f) * 2f);
            escapeBeacon.GetComponent<Renderer>().sharedMaterial = m;

            police?.ShowBanner("ПОБЕГ ИЗ ПСИХБОЛЬНИЦЫ! Беги к зелёному лучу у ворот!", 4.5f);
        }

        private void Update()
        {
            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (police == null) police = FindAnyObjectByType<PoliceSystem>();
            if (phoneUI == null) phoneUI = FindAnyObjectByType<UnityPhoneAndDialog>();

            if (mainMenuOpen || pauseOpen || settingsOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (Input.GetKeyDown(KeyCode.Escape) && !mainMenuOpen)
                {
                    pauseOpen = false;
                    settingsOpen = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return;
            }

            if (cutsceneActive)
            {
                cutsceneTimer += Time.deltaTime;
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                {
                    FinishCutsceneAndStartEscape();
                    return;
                }

                Transform cam = Camera.main != null ? Camera.main.transform : null;
                if (player != null && toiletRoom != null)
                {
                    if (cutsceneTimer < 2.2f)
                    {
                        // Фаза 1: крадётся к туалету
                        float t = cutsceneTimer / 2.2f;
                        player.transform.position = toiletRoom.position + Vector3.Lerp(new Vector3(0f, 0.05f, -1.2f), new Vector3(0f, 0.05f, 0.35f), t);
                        player.transform.rotation = Quaternion.identity;
                        if (cam != null)
                        {
                            cam.position = toiletRoom.position + Vector3.Lerp(new Vector3(-1.55f, 1.45f, 0.8f), new Vector3(-1.45f, 1.35f, -0.4f), t);
                            cam.LookAt(player.transform.position + Vector3.up * 1.0f);
                        }
                    }
                    else if (cutsceneTimer < 4.3f)
                    {
                        // Фаза 2: скрутило живот — жёстко обсирается прямо на кафель!
                        float t = (cutsceneTimer - 2.2f) / 2.1f;
                        player.transform.position = toiletRoom.position + new Vector3(Mathf.Sin(t * 28f) * 0.04f, 0.05f, 0.42f);
                        player.transform.rotation = Quaternion.Euler(26f, 0f, Mathf.Sin(t * 20f) * 5f);
                        if (fxStage == 0 && cutsceneTimer > 2.4f)
                        {
                            fxStage = 1;
                            BaranovichiAudioSystem.Instance?.PlayPunch();
                            SpawnFloorPoop(new Vector3(-0.08f, 0.06f, 0.16f), new Vector3(0.28f, 0.08f, 0.28f));
                            SpawnFloorPoop(new Vector3(0.10f, 0.07f, 0.22f), new Vector3(0.24f, 0.09f, 0.22f));
                        }
                        if (fxStage == 1 && cutsceneTimer > 3.2f)
                        {
                            fxStage = 2;
                            BaranovichiAudioSystem.Instance?.PlaySplash();
                            SpawnFloorPoop(new Vector3(0.02f, 0.05f, 0.30f), new Vector3(0.45f, 0.06f, 0.42f));
                        }
                        if (cam != null)
                        {
                            cam.position = toiletRoom.position + Vector3.Lerp(new Vector3(1.65f, 1.25f, -0.6f), new Vector3(1.55f, 0.95f, 0.3f), t);
                            cam.LookAt(toiletRoom.position + new Vector3(0f, 0.65f, 0.45f));
                        }
                    }
                    else if (cutsceneTimer < 6.0f)
                    {
                        // Фаза 3: поскальзывается на полу и летит вперёд к унитазу!
                        float t = (cutsceneTimer - 4.3f) / 1.7f;
                        float arcY = Mathf.Sin(t * Mathf.PI) * 0.45f;
                        Vector3 startPos = new Vector3(0f, 0.05f, 0.42f);
                        Vector3 endPos = new Vector3(0f, 1.74f, 0.665f);
                        player.transform.position = toiletRoom.position + Vector3.Lerp(startPos, endPos, t) + Vector3.up * arcY;
                        player.transform.rotation = Quaternion.Euler(Mathf.Lerp(26f, 142f, t), 0f, Mathf.Sin(t * 10f) * 10f);
                        if (cam != null)
                        {
                            cam.position = toiletRoom.position + new Vector3(-1.55f, 1.25f, 0.85f);
                            cam.LookAt(toiletRoom.position + new Vector3(0f, 0.75f, 1.4f));
                        }
                    }
                    else if (cutsceneTimer < 9.3f)
                    {
                        // Фаза 4: голова точно в чаше унитаза (0, 0.48, 1.65), ноги торчат вверх, брызги!
                        if (fxStage < 3)
                        {
                            fxStage = 3;
                            BaranovichiAudioSystem.Instance?.PlaySplash();
                            for (int s = 0; s < 5; s++)
                            {
                                SpawnFloorPoop(new Vector3((s - 2) * 0.14f, 0.58f + (s % 2) * 0.1f, 1.48f + (s % 2) * 0.12f), new Vector3(0.09f, 0.09f, 0.09f));
                            }
                        }
                        player.transform.position = toiletRoom.position + new Vector3(0f, 1.74f, 0.665f);
                        player.transform.rotation = Quaternion.Euler(142f, 0f, 0f);
                        if (cam != null)
                        {
                            float t = (cutsceneTimer - 6.0f) / 3.3f;
                            cam.position = toiletRoom.position + Vector3.Lerp(new Vector3(1.45f, 1.15f, 0.9f), new Vector3(1.10f, 0.90f, 1.25f), t);
                            cam.LookAt(toiletRoom.position + new Vector3(0f, 0.55f, 1.55f));
                        }
                    }
                    else
                    {
                        FinishCutsceneAndStartEscape();
                    }
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) && (phoneUI == null || (!phoneUI.phoneOpen && !phoneUI.dialogOpen && !phoneUI.bigMapOpen)))
            {
                pauseOpen = !pauseOpen;
                Cursor.lockState = pauseOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = pauseOpen;
            }

            if (escapeMissionActive && player != null)
            {
                float d = Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z),
                                           new Vector2(escapeGatePos.x, escapeGatePos.z));
                if (d < 9.5f)
                {
                    escapeMissionActive = false;
                    if (escapeBeacon != null) { Destroy(escapeBeacon); escapeBeacon = null; }
                    player.moneyBYN += 100;
                    player.ChangeAuthority(10, "ПОБЕГ УДАЛСЯ! Вырвался из психбольницы! (+100 BYN, +10 авторитета)");
                }
            }
        }

        private void OnGUI()
        {
            if (mainMenuOpen)
            {
                DrawMainMenu();
                return;
            }
            if (settingsOpen)
            {
                DrawSettingsMenu();
                return;
            }
            if (pauseOpen)
            {
                DrawPauseMenu();
                return;
            }
            if (cutsceneActive)
            {
                string sub = cutsceneTimer < 2.2f
                    ? "Барановичи. Психбольница №1. Данил Мельник пробирается через туалет..."
                    : cutsceneTimer < 4.3f
                    ? "ЖИВОТ СКРУТИЛО!! Данил жёстко обсирается прямо на кафель!!"
                    : cutsceneTimer < 6.0f
                    ? "ОЙ-ОЙ!! Поскользнулся на собственном сюрпризе и летит вперёд!"
                    : "БУЛЬК!! Данил влетает головой прямо в унитаз с какашками!!";
                GUI.Box(new Rect(Screen.width * 0.5f - 330, Screen.height - 95, 660, 56), "");
                GUI.Label(new Rect(Screen.width * 0.5f - 295, Screen.height - 86, 590, 40),
                    $"<color=#ffeb3b><b>{sub}</b></color>\n<size=11>(Нажми Space или Enter, чтобы пропустить)</size>");
            }
            else if (escapeMissionActive && player != null)
            {
                float d = Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z),
                                           new Vector2(escapeGatePos.x, escapeGatePos.z));
                GUI.Box(new Rect(Screen.width * 0.5f - 230, 58, 460, 34), "");
                GUI.Label(new Rect(Screen.width * 0.5f - 218, 65, 436, 24),
                    $"<color=#69f0ae><b>ПОБЕГ ИЗ ПСИХБОЛЬНИЦЫ: до ворот {Mathf.RoundToInt(d)} м</b></color>");
            }
        }

        private void DrawMainMenu()
        {
            float w = 400f, h = 290f;
            float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUILayout.BeginArea(new Rect(x + 22, y + 20, w - 44, h - 40));
            GUILayout.Label("<size=18><b>GTA КРИМИНАЛЬНАЯ БЕЛАРУСЬ</b></size>\n<b>Барановичи Edition</b>");
            GUILayout.Space(16);
            if (GUILayout.Button("▶  НАЧАТЬ ИГРУ (Побег из психбольницы)", GUILayout.Height(44)))
            {
                StartIntroCutscene();
            }
            GUILayout.Space(8);
            if (GUILayout.Button("🏙️  Свободная игра (Центр Барановичей)", GUILayout.Height(38)))
            {
                mainMenuOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            GUILayout.Space(8);
            if (GUILayout.Button("⚙️  НАСТРОЙКИ", GUILayout.Height(38)))
            {
                mainMenuOpen = false;
                settingsOpen = true;
            }
            GUILayout.EndArea();
        }

        private void DrawPauseMenu()
        {
            float w = 340f, h = 250f;
            float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUILayout.BeginArea(new Rect(x + 20, y + 18, w - 40, h - 36));
            GUILayout.Label("<size=16><b>ПАУЗА</b></size>");
            GUILayout.Space(12);
            if (GUILayout.Button("▶  Продолжить игру", GUILayout.Height(38)))
            {
                pauseOpen = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (GUILayout.Button("⚙️  Настройки (Звук / Графика / Мышь)", GUILayout.Height(38)))
            {
                pauseOpen = false;
                settingsOpen = true;
            }
            if (GUILayout.Button("🚽  Повторить кат-сцену побега", GUILayout.Height(38)))
            {
                StartIntroCutscene();
            }
            if (GUILayout.Button("🏠  В главное меню", GUILayout.Height(34)))
            {
                pauseOpen = false;
                mainMenuOpen = true;
            }
            GUILayout.EndArea();
        }

        private void DrawSettingsMenu()
        {
            float w = 390f, h = 340f;
            float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;
            GUI.Box(new Rect(x, y, w, h), "");
            GUILayout.BeginArea(new Rect(x + 20, y + 18, w - 40, h - 36));
            GUILayout.Label("<size=16><b>НАСТРОЙКИ ИГРЫ</b></size>");
            GUILayout.Space(10);

            GUILayout.Label($"Общая громкость: {Mathf.RoundToInt(BaranovichiAudioSystem.MasterVolume * 100)}%");
            BaranovichiAudioSystem.MasterVolume = GUILayout.HorizontalSlider(BaranovichiAudioSystem.MasterVolume, 0f, 1f);

            GUILayout.Label($"Громкость радио в авто: {Mathf.RoundToInt(BaranovichiAudioSystem.RadioVolume * 100)}%");
            BaranovichiAudioSystem.RadioVolume = GUILayout.HorizontalSlider(BaranovichiAudioSystem.RadioVolume, 0f, 1f);

            GUILayout.Label($"Чувствительность мыши: {DanilController.MouseSensitivity:F1}x");
            DanilController.MouseSensitivity = GUILayout.HorizontalSlider(DanilController.MouseSensitivity, 0.4f, 3.0f);

            GUILayout.Space(8);
            GUILayout.Label("Качество графики:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Низкое")) QualitySettings.SetQualityLevel(0);
            if (GUILayout.Button("Среднее")) QualitySettings.SetQualityLevel(Mathf.Min(1, QualitySettings.names.Length - 1));
            if (GUILayout.Button("Высокое")) QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1);
            GUILayout.EndHorizontal();

            GUILayout.Space(12);
            if (GUILayout.Button("⬅  Назад", GUILayout.Height(36)))
            {
                settingsOpen = false;
                pauseOpen = true;
            }
            GUILayout.EndArea();
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material MakeMat(Color col, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = col;
            m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
