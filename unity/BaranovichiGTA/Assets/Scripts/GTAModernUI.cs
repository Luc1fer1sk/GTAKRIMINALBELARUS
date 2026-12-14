using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BaranovichiGTA
{
    /// <summary>
    /// Современный интерфейс в стиле GTA 5/6 на Unity Canvas (uGUI):
    /// - Стеклянная карточка игрока (Район, Время, Погода, полоски HP и Авторитета, BYN, оружие, спидометр)
    /// - Панель розыска ГОВД с мигающим акцентом и шкалой скрытия
    /// - Смартфон с иконками приложений, градиентными шапками, скроллом и кнопками
    /// </summary>
    public class GTAModernUI : MonoBehaviour
    {
        public static GTAModernUI Instance { get; private set; }

        private Font uiFont;
        private Sprite roundedSprite;
        private Sprite gradSprite;

        private DanilController player;
        private PoliceSystem police;
        private UnityPhoneAndDialog phoneCtrl;

        // HUD elements
        private Text hudDistrictText;
        private Text hudMoneyText;
        private Image hpFill;
        private Text hpText;
        private Image authFill;
        private Text authText;
        private Text weaponText;
        private GameObject speedPanel;
        private Text speedText;
        private GameObject wantedPanel;
        private Image wantedAccent;
        private Text wantedStarsText;
        private GameObject escapeBarRoot;
        private Image escapeFill;
        private Text escapeText;

        // Phone Canvas elements
        private GameObject phoneRoot;
        private Text phoneHeaderTime;
        private Text phoneStatusText;
        private Transform phoneContent;
        private ScrollRect phoneScroll;
        private InputField socialInput;
        private string currentTab = "home";
        private bool lastPhoneOpen = false;
        private int lastPostCount = -1;

        public static GTAModernUI EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GTAModernUI");
            Instance = go.AddComponent<GTAModernUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            roundedSprite = CreateRoundedSprite(32, 8);
            gradSprite = CreateGradientSprite();
            EnsureEventSystem();
            BuildCanvas();
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("GTA_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildHudCard(canvasGo.transform);
            BuildWantedCard(canvasGo.transform);
            BuildSmartphone(canvasGo.transform);
        }

        private void BuildHudCard(Transform parent)
        {
            var card = CreatePanel("HUD_Card", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -22f), new Vector2(430f, 178f), new Color(0.06f, 0.08f, 0.13f, 0.86f));

            // Неоновая верхняя полоска в стиле GTA 6
            var topStrip = CreatePanel("AccentStrip", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), new Color(0.75f, 0.32f, 1.0f, 0.95f), gradSprite);
            topStrip.GetComponent<RectTransform>().offsetMin = new Vector2(0f, -4f);
            topStrip.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            hudDistrictText = CreateText("District", card.transform, new Vector2(16f, -14f), new Vector2(280f, 26f),
                "ЦЕНТР • 12:00", 16, FontStyle.Bold, new Color(0.92f, 0.95f, 1f));
            hudMoneyText = CreateText("Money", card.transform, new Vector2(290f, -14f), new Vector2(124f, 26f),
                "500 BYN", 17, FontStyle.Bold, new Color(0.32f, 0.95f, 0.52f), TextAnchor.MiddleRight);

            // Полоска HP
            hpText = CreateText("HPLabel", card.transform, new Vector2(16f, -46f), new Vector2(150f, 20f),
                "ЗДОРОВЬЕ 100%", 13, FontStyle.Bold, new Color(0.80f, 0.85f, 0.92f));
            (_, hpFill) = CreateProgressBar("HPBar", card.transform, new Vector2(16f, -68f), new Vector2(398f, 10f),
                new Color(0.16f, 0.20f, 0.28f), new Color(0.24f, 0.88f, 0.45f));

            // Полоска Авторитета
            authText = CreateText("AuthLabel", card.transform, new Vector2(16f, -86f), new Vector2(260f, 20f),
                "АВТОРИТЕТ 10/100", 13, FontStyle.Bold, new Color(1.0f, 0.78f, 0.28f));
            (_, authFill) = CreateProgressBar("AuthBar", card.transform, new Vector2(16f, -108f), new Vector2(398f, 8f),
                new Color(0.16f, 0.20f, 0.28f), new Color(0.98f, 0.68f, 0.18f));

            // Оружие и подсказка
            weaponText = CreateText("Weapon", card.transform, new Vector2(16f, -126f), new Vector2(398f, 22f),
                "Оружие [1-3]: Кулаки  •  P — Смартфон  •  M — Карта", 13, FontStyle.Normal, new Color(0.75f, 0.82f, 0.92f));

            // Плашка спидометра (показывается только в авто)
            speedPanel = CreatePanel("SpeedPanel", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, -38f), new Vector2(430f, 34f), new Color(0.08f, 0.11f, 0.18f, 0.90f));
            speedText = CreateText("SpeedTxt", speedPanel.transform, new Vector2(14f, -6f), new Vector2(402f, 22f),
                "0 км/ч", 14, FontStyle.Bold, new Color(0.45f, 0.88f, 1.0f));
            speedPanel.SetActive(false);
        }

        private void BuildWantedCard(Transform parent)
        {
            wantedPanel = CreatePanel("Wanted_Card", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-22f, -22f), new Vector2(280f, 82f), new Color(0.08f, 0.06f, 0.11f, 0.90f));
            var wantedAccentGo = CreatePanel("WantedAccent", wantedPanel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 4f), new Color(1f, 0.22f, 0.28f));
            wantedAccent = wantedAccentGo.GetComponent<Image>();
            wantedAccentGo.GetComponent<RectTransform>().offsetMin = new Vector2(0f, -4f);
            wantedAccentGo.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            wantedStarsText = CreateText("WantedStars", wantedPanel.transform, new Vector2(14f, -12f), new Vector2(252f, 28f),
                "РОЗЫСК ГОВД: ★", 16, FontStyle.Bold, new Color(1f, 0.36f, 0.38f));

            escapeBarRoot = new GameObject("EscapeRoot");
            escapeBarRoot.transform.SetParent(wantedPanel.transform, false);
            var ert = escapeBarRoot.AddComponent<RectTransform>();
            ert.anchorMin = new Vector2(0f, 1f); ert.anchorMax = new Vector2(0f, 1f); ert.pivot = new Vector2(0f, 1f);
            ert.anchoredPosition = new Vector2(14f, -44f); ert.sizeDelta = new Vector2(252f, 30f);

            escapeText = CreateText("EscTxt", escapeBarRoot.transform, Vector2.zero, new Vector2(252f, 18f),
                "Скрываемся: 0%", 12, FontStyle.Bold, new Color(0.55f, 0.95f, 0.45f));
            (_, escapeFill) = CreateProgressBar("EscBar", escapeBarRoot.transform, new Vector2(0f, -20f), new Vector2(252f, 7f),
                new Color(0.18f, 0.22f, 0.26f), new Color(0.45f, 0.92f, 0.42f));

            wantedPanel.SetActive(false);
        }

        private void BuildSmartphone(Transform parent)
        {
            phoneRoot = CreatePanel("Smartphone_Frame", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(360f, 620f), new Color(0.05f, 0.06f, 0.10f, 0.96f));

            // Шапка телефона с градиентом
            var hdr = CreatePanel("PhoneHeader", phoneRoot.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 74f), new Color(0.52f, 0.22f, 0.88f, 0.95f), gradSprite);
            hdr.GetComponent<RectTransform>().offsetMin = new Vector2(0f, -74f);
            hdr.GetComponent<RectTransform>().offsetMax = Vector2.zero;

            phoneHeaderTime = CreateText("TopStatus", hdr.transform, new Vector2(14f, -8f), new Vector2(332f, 20f),
                "A1 BY 4G  •  12:00  •  Барановичи", 12, FontStyle.Bold, new Color(0.95f, 0.96f, 1f));
            phoneStatusText = CreateText("SubStatus", hdr.transform, new Vector2(14f, -34f), new Vector2(332f, 26f),
                "500 BYN  •  Авторитет 10/100", 14, FontStyle.Bold, Color.white);

            // Область скролла контента (с прозрачным raycast-фоном и высокой чувствительностью колеса мыши)
            var scrollGo = new GameObject("PhoneScroll");
            scrollGo.transform.SetParent(phoneRoot.transform, false);
            var srt = scrollGo.AddComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(10f, 54f); srt.offsetMax = new Vector2(-18f, -82f);
            var scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.color = new Color(0f, 0f, 0f, 0.01f);
            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.viewport = srt;
            sr.scrollSensitivity = 48f;
            sr.inertia = true;
            sr.decelerationRate = 0.135f;
            sr.movementType = ScrollRect.MovementType.Clamped;
            scrollGo.AddComponent<RectMask2D>();
            phoneScroll = sr;

            // Видимый скроллбар справа внутри экрана смартфона
            var sbGo = CreatePanel("Scrollbar", phoneRoot.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(6f, 0f), new Color(1f, 1f, 1f, 0.08f));
            var sbrt = sbGo.GetComponent<RectTransform>();
            sbrt.offsetMin = new Vector2(-12f, 58f); sbrt.offsetMax = new Vector2(-6f, -86f);
            var sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            var handleGo = CreatePanel("Handle", sbGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.65f, 0.42f, 1f, 0.75f));
            var hrt = handleGo.GetComponent<RectTransform>();
            hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
            sb.handleRect = hrt;
            sb.targetGraphic = handleGo.GetComponent<Image>();
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = contentGo.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 400f);
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(4, 4, 4, 8);
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = crt;
            phoneContent = contentGo.transform;

            // Нижняя панель навигации
            CreateButton("HomeBtn", phoneRoot.transform, new Vector2(14f, -572f), new Vector2(160f, 36f),
                "⌂  Домой", new Color(0.16f, 0.20f, 0.28f), () => { currentTab = "home"; RebuildPhoneTab(); });
            CreateButton("CloseBtn", phoneRoot.transform, new Vector2(186f, -572f), new Vector2(160f, 36f),
                "✕  Убрать [P]", new Color(0.42f, 0.16f, 0.20f), () => { phoneCtrl?.PublicClosePhone(); });

            phoneRoot.SetActive(false);
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<DanilController>();
                police = FindAnyObjectByType<PoliceSystem>();
                phoneCtrl = FindAnyObjectByType<UnityPhoneAndDialog>();
            }
            if (player == null) return;

            UpdateHud();
            UpdatePhoneState();
        }

        private void UpdateHud()
        {
            string timeStr = WeatherAndTimeSystem.Instance != null
                ? $"{WeatherAndTimeSystem.Instance.GetFormattedTime()} ({WeatherAndTimeSystem.Instance.GetWeatherName()})"
                : "";
            hudDistrictText.text = $"{DanilController.GetDistrictName(player.transform.position).ToUpper()}  •  {timeStr}";
            hudMoneyText.text = $"{player.moneyBYN} BYN";

            float hpFrac = Mathf.Clamp01(player.health / 100f);
            hpFill.rectTransform.anchorMax = new Vector2(hpFrac, 1f);
            hpFill.color = hpFrac > 0.45f ? new Color(0.24f, 0.88f, 0.45f) : new Color(0.95f, 0.28f, 0.28f);
            hpText.text = $"ЗДОРОВЬЕ  {Mathf.RoundToInt(player.health)}%";

            float authFrac = Mathf.Clamp01((float)player.authority / DanilController.MaxAuthority);
            authFill.rectTransform.anchorMax = new Vector2(authFrac, 1f);
            authFill.color = player.authority >= DanilController.AuthorityRespectThreshold
                ? new Color(0.45f, 0.90f, 0.35f)
                : new Color(0.98f, 0.68f, 0.18f);
            string respect = player.authority >= DanilController.AuthorityRespectThreshold ? "Уважаемый" : "Без уважения";
            authText.text = $"АВТОРИТЕТ  {player.authority}/{DanilController.MaxAuthority} ({respect})";

            weaponText.text = $"Оружие [1-3]: {player.GetWeaponLabel()}  •  P — Телефон  •  M — Карта";

            bool inCar = player.IsInCar && player.CurrentCar != null;
            speedPanel.SetActive(inCar);
            if (inCar)
            {
                var c = player.CurrentCar;
                speedText.text = $"{Mathf.RoundToInt(c.CurrentSpeedKmh)} км/ч   |   Места: {1 + c.passengers.Count}/{1 + c.MaxPassengers}   |   G — посадить   F — выйти";
            }

            bool wanted = police != null && police.wantedLevel > 0;
            wantedPanel.SetActive(wanted);
            if (wanted)
            {
                wantedStarsText.text = $"РОЗЫСК ГОВД: {new string('★', police.wantedLevel)}";
                bool blink = Mathf.Sin(Time.time * 9f) > 0f;
                wantedAccent.color = blink ? new Color(1f, 0.18f, 0.22f) : new Color(0.18f, 0.52f, 1f);
                escapeBarRoot.SetActive(police.isHiddenFromPolice);
                if (police.isHiddenFromPolice)
                {
                    escapeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(police.escapeProgress), 1f);
                    escapeText.text = $"Скрываемся во дворах: {Mathf.RoundToInt(police.escapeProgress * 100)}%";
                }
            }
        }

        private void UpdatePhoneState()
        {
            if (phoneCtrl == null) return;
            bool open = phoneCtrl.phoneOpen;
            if (open != lastPhoneOpen)
            {
                lastPhoneOpen = open;
                phoneRoot.SetActive(open);
                if (open)
                {
                    currentTab = "home";
                    RebuildPhoneTab();
                }
            }
            if (!open) return;

            string t = WeatherAndTimeSystem.Instance != null ? WeatherAndTimeSystem.Instance.GetFormattedTime() : "12:00";
            phoneHeaderTime.text = $"A1 BY 4G  •  {t}  •  Барановичи";
            string w = (police != null && police.wantedLevel > 0) ? $"Розыск {new string('★', police.wantedLevel)}" : "Чисто";
            phoneStatusText.text = $"{player.moneyBYN} BYN  •  Авторитет {player.authority}/100  •  {w}";

            if (currentTab == "social" && phoneCtrl.PublicPostsCount != lastPostCount)
            {
                RebuildPhoneTab();
            }
        }

        private void RebuildPhoneTab()
        {
            for (int i = phoneContent.childCount - 1; i >= 0; i--)
                Destroy(phoneContent.GetChild(i).gameObject);

            if (phoneCtrl == null) return;

            if (currentTab == "home")
            {
                AddSectionLabel("ПРИЛОЖЕНИЯ");
                AddAppCard("🚗  av.by — Авторынок и Аренда", "Passat B5, BMW E39, Sprinter, Geely", new Color(0.14f, 0.36f, 0.68f), () => { currentTab = "av"; RebuildPhoneTab(); });
                AddAppCard("📱  Барановичи Live", "Лента постов и свежие слухи", new Color(0.46f, 0.20f, 0.68f), () => { currentTab = "social"; RebuildPhoneTab(); });
                AddAppCard("📰  Новости 24", "Сводки ГОВД и события города", new Color(0.18f, 0.45f, 0.48f), () => { currentTab = "news"; RebuildPhoneTab(); });
                AddAppCard("🚓  Службы, ОПГ и Банк", "101/102/103, вызов братвы, решала", new Color(0.62f, 0.18f, 0.24f), () => { currentTab = "services"; RebuildPhoneTab(); });
                AddAppCard("🗺️  Навигатор районов", "Телепорт по районам и подработкам", new Color(0.16f, 0.48f, 0.30f), () => { currentTab = "districts"; RebuildPhoneTab(); });
                AddSectionLabel("УПРАВЛЕНИЕ МИРОМ");
                AddActionButton("🌗  Перемотать время (+6 ч)", new Color(0.18f, 0.22f, 0.30f), () => phoneCtrl.PublicCycleTime());
                AddActionButton("🌦️  Сменить погоду (Ясно/Дождь/Снег)", new Color(0.18f, 0.22f, 0.30f), () => WeatherAndTimeSystem.Instance?.CycleWeather());
                AddActionButton("🎬  Пересмотреть кат-сцену (Психушка)", new Color(0.26f, 0.20f, 0.32f), () =>
                {
                    phoneCtrl.PublicClosePhone();
                    PsychWardAndMenuSystem.Instance?.StartIntroCutscene();
                });
            }
            else if (currentTab == "av")
            {
                AddSectionLabel("av.by / Барановичи — Доставка авто");
                AddActionButton("Аренда VW Passat B5 — 45 BYN", new Color(0.15f, 0.32f, 0.56f), () => phoneCtrl.PublicBuyCar("Аренда VW Passat B5", 45, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[6]));
                AddActionButton("Купить VW Passat B5 — 12 500 BYN", new Color(0.15f, 0.32f, 0.56f), () => phoneCtrl.PublicBuyCar("VW Passat B5", 12500, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[1]));
                AddActionButton("Купить BMW E39 525i — 18 500 BYN", new Color(0.15f, 0.32f, 0.56f), () => phoneCtrl.PublicBuyCar("BMW E39 525i", 18500, VehicleKind.Sedan, RealisticCarBuilder.DiversePaints[3]));
                AddActionButton("Купить Маршрутку Sprinter — 42 000 BYN", new Color(0.15f, 0.32f, 0.56f), () => phoneCtrl.PublicBuyCar("Sprinter", 42000, VehicleKind.Van, RealisticCarBuilder.DiversePaints[7]));
                AddActionButton("Купить Geely Atlas Pro — 68 000 BYN", new Color(0.15f, 0.32f, 0.56f), () => phoneCtrl.PublicBuyCar("Geely Atlas Pro", 68000, VehicleKind.SUV, RealisticCarBuilder.DiversePaints[4]));
            }
            else if (currentTab == "services")
            {
                AddSectionLabel("Службы, ОПГ и Решала ГОВД");
                AddActionButton("🏥  Аптечка (+50 HP) — 18 BYN", new Color(0.18f, 0.45f, 0.28f), () => phoneCtrl.PublicBuyMedkit());
                AddActionButton("👊  Вызвать ОПГ (+2 бойца) — 120 BYN", new Color(0.48f, 0.24f, 0.16f), () => phoneCtrl.PublicCallOPG());
                AddActionButton("🕵️  Решала ГОВД (снять розыск)", new Color(0.32f, 0.22f, 0.48f), () => phoneCtrl.PublicBribePolice());
                AddActionButton("🚓  102 Вызвать наряд ППС", new Color(0.16f, 0.26f, 0.46f), () => phoneCtrl.PublicCallService(VehicleKind.Police));
                AddActionButton("🚑  103 Вызвать Скорую", new Color(0.16f, 0.34f, 0.42f), () => phoneCtrl.PublicCallService(VehicleKind.Ambulance));
                AddActionButton("🚒  101 Вызвать МЧС", new Color(0.52f, 0.18f, 0.18f), () => phoneCtrl.PublicCallService(VehicleKind.Fire));
            }
            else if (currentTab == "districts")
            {
                AddSectionLabel("Микрорайоны Барановичей");
                AddActionButton("Центр (Пл. Ленина)", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Центр", new Vector3(145f, 0f, -22f)));
                AddActionButton("Центр — ГОВД (Чкалова 5)", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("ГОВД", new Vector3(642f, 0f, -180f)));
                AddActionButton("Северный — Ледовый", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Северный", new Vector3(-1017f, 0f, 1680f)));
                AddActionButton("Текстильный — БПХО", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Текстильный", new Vector3(1560f, 0f, 1440f)));
                AddActionButton("Полесский — ЖД Вокзал", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Полесский вокзал", new Vector3(540f, 0f, 295f)));
                AddActionButton("Боровки — Евроопт", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Боровки", new Vector3(3040f, 0f, -1790f)));
                AddActionButton("Южный — Вокзал Центр.", new Color(0.18f, 0.28f, 0.38f), () => phoneCtrl.PublicTeleportTo("Южный", new Vector3(-890f, 0f, -2280f)));
                AddSectionLabel("Места для заработка (BYN)");
                AddActionButton("💼 Курьер Евроопт (+85 BYN)", new Color(0.16f, 0.42f, 0.28f), () => phoneCtrl.PublicTeleportTo("Курьер Евроопт", new Vector3(-45f, 0f, -2f)));
                AddActionButton("💼 СТО Центр (+60 BYN)", new Color(0.16f, 0.42f, 0.28f), () => phoneCtrl.PublicTeleportTo("СТО Центр", new Vector3(210f, 0f, -96f)));
                AddActionButton("💼 Такси Вокзал (+110 BYN)", new Color(0.16f, 0.42f, 0.28f), () => phoneCtrl.PublicTeleportTo("Такси Вокзал", new Vector3(540f, 0f, 304f)));
            }
            else if (currentTab == "news")
            {
                AddSectionLabel("baranovichi24.by — Лента");
                if (police != null && police.wantedLevel > 0)
                    AddInfoCard($"🚨 СРОЧНО ГОВД: Объявлен перехват Данила Мельника ({police.wantedLevel} ★)!", new Color(0.45f, 0.14f, 0.16f));
                AddInfoCard("🚗 На улицах Ленина и Советской обновлён автопарк и включены ночные фонари.", new Color(0.12f, 0.16f, 0.24f));
                AddInfoCard("🚆 БелЖД: Полесский путепровод и ж/д узел работают в штатном режиме.", new Color(0.12f, 0.16f, 0.24f));
            }
            else if (currentTab == "social")
            {
                lastPostCount = phoneCtrl.PublicPostsCount;
                AddSectionLabel("Барановичи Live");
                AddSocialComposer();
                for (int i = 0; i < phoneCtrl.PublicPostsCount; i++)
                {
                    int idx = i;
                    var p = phoneCtrl.PublicGetPost(idx);
                    AddActionButton($"{p.author}: {p.text}\n{(p.liked ? "❤️" : "🤍")} {p.likes}", new Color(0.12f, 0.15f, 0.22f), () =>
                    {
                        phoneCtrl.PublicToggleLike(idx);
                        RebuildPhoneTab();
                    }, 66f);
                }
            }

            Canvas.ForceUpdateCanvases();
            if (phoneContent is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
            if (phoneScroll != null) phoneScroll.verticalNormalizedPosition = 1f;
        }

        private void AddSectionLabel(string text)
        {
            var go = new GameObject("Sec");
            go.transform.SetParent(phoneContent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 22f;
            var txt = go.AddComponent<Text>();
            txt.font = uiFont;
            txt.text = text;
            txt.fontSize = 12;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.65f, 0.72f, 0.85f);
            txt.alignment = TextAnchor.MiddleLeft;
        }

        private void AddAppCard(string title, string sub, Color col, Action onClick)
        {
            var go = CreatePanel("AppCard", phoneContent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0f, 60f), col);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 60f;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText("Title", go.transform, new Vector2(12f, -8f), new Vector2(305f, 24f), title, 15, FontStyle.Bold, Color.white);
            CreateText("Sub", go.transform, new Vector2(12f, -32f), new Vector2(305f, 20f), sub, 12, FontStyle.Normal, new Color(0.88f, 0.92f, 1f, 0.85f));
        }

        private void AddActionButton(string title, Color col, Action onClick, float height = 42f)
        {
            var go = CreatePanel("Btn", phoneContent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0f, height), col);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateText("Txt", go.transform, new Vector2(12f, -4f), new Vector2(304f, height - 8f), title, 13, FontStyle.Bold, Color.white);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void AddInfoCard(string body, Color col)
        {
            var go = CreatePanel("Info", phoneContent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(0f, 64f), col);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 64f;
            var txt = CreateText("Txt", go.transform, new Vector2(10f, -6f), new Vector2(308f, 52f), body, 13, FontStyle.Normal, Color.white);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void AddSocialComposer()
        {
            var row = new GameObject("Composer");
            row.transform.SetParent(phoneContent, false);
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 36f;

            var inputBg = CreatePanel("InputBg", row.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(246f, 34f), new Color(0.14f, 0.17f, 0.24f));
            socialInput = inputBg.AddComponent<InputField>();
            var ph = CreateText("Placeholder", inputBg.transform, new Vector2(8f, -4f), new Vector2(230f, 26f), "Написать пост...", 13, FontStyle.Italic, new Color(0.6f, 0.65f, 0.75f));
            var txt = CreateText("Text", inputBg.transform, new Vector2(8f, -4f), new Vector2(230f, 26f), "", 13, FontStyle.Normal, Color.white);
            socialInput.textComponent = txt;
            socialInput.placeholder = ph;

            CreateButton("PostBtn", row.transform, new Vector2(252f, 0f), new Vector2(74f, 34f), "Пост", new Color(0.48f, 0.24f, 0.78f), () =>
            {
                if (socialInput != null && !string.IsNullOrWhiteSpace(socialInput.text))
                {
                    phoneCtrl.PublicAddPost(socialInput.text);
                    RebuildPhoneTab();
                }
            });
        }

        private GameObject CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col, Sprite customSprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = customSprite != null ? customSprite : roundedSprite;
            img.type = customSprite != null ? Image.Type.Simple : Image.Type.Sliced;
            img.color = col;
            return go;
        }

        private Text CreateText(string name, Transform parent, Vector2 pos, Vector2 size, string text, int fontSize, FontStyle style, Color col, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            return t;
        }

        private (GameObject root, Image fill) CreateProgressBar(string name, Transform parent, Vector2 pos, Vector2 size, Color bgCol, Color fillCol)
        {
            var bg = CreatePanel(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bgCol);
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bg.transform, false);
            var rt = fillGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = fillGo.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = fillCol;
            return (bg, img);
        }

        private void CreateButton(string name, Transform parent, Vector2 pos, Vector2 size, string label, Color bgCol, Action onClick)
        {
            var go = CreatePanel(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bgCol);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText("Lbl", go.transform, Vector2.zero, size, label, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        }

        private static Sprite CreateRoundedSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    int dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius + 0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private static Sprite CreateGradientSprite()
        {
            var tex = new Texture2D(64, 2, TextureFormat.RGBA32, false);
            for (int x = 0; x < 64; x++)
            {
                Color c = Color.Lerp(new Color(0.55f, 0.25f, 1f, 1f), new Color(0.18f, 0.72f, 1f, 1f), x / 63f);
                tex.SetPixel(x, 0, c);
                tex.SetPixel(x, 1, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 64, 2), new Vector2(0.5f, 0.5f));
        }
    }
}
