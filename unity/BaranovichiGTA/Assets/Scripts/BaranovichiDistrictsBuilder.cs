using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Детальная застройка районов и знаковых мест Барановичей 1-в-1 в Unity:
    /// 1. Центр: Площадь Ленина (брусчатка, фонтан, памятник Ленину, Горисполком, кинотеатр Октябрь)
    /// 2. Свято-Покровский собор (белые стены + лазурные/золотые купола + колокольня)
    /// 3. Железнодорожный вокзал «Барановичи-Полесские» (П-образный кирпичный корпус, колонны портика, перрон, паровоз)
    /// 4. Северный: Ледовый дворец спорта (обтекаемая арена + стеклянный фасад + парковка)
    /// 5. ГОВД на Чкалова 5 + 61-я Истребительная авиабаза (КПП, вышка, ангар, истребители)
    /// 6. Евроопты, АЗС Белоруснефть, СТО и остановки по районам
    /// </summary>
    public static class BaranovichiDistrictsBuilder
    {
        public static void BuildAll(Transform parent, Material pavingMat, Material brickMat, Material plasterMat, Material waterMat)
        {
            var root = new GameObject("Baranovichi_Districts_Landmarks").transform;
            root.SetParent(parent, false);

            BuildCenterLeninSquare(root, pavingMat, waterMat);
            BuildPokrovskySobor(root);
            BuildPolesskyStation(root, brickMat);
            BuildSevernyIcePalace(root);
            BuildTextilnyDistrict(root, brickMat, plasterMat);
            BuildBorovkiAndMarket(root, plasterMat);
            BuildYuzhnyAndHospital(root, brickMat, plasterMat);
            BuildTretyakiAndZhlobinskoe(root);
            BuildGOVDAndAirbase(root, plasterMat);
            BuildDistrictVenues(root);
        }

        private static void BuildCenterLeninSquare(Transform parent, Material pavingMat, Material waterMat)
        {
            var sq = new GameObject("District_Center_LeninSquare").transform;
            sq.SetParent(parent, false);
            float sqY = BaranovichiCityLoader.SampleTerrainHeight(167f, 0f);
            sq.position = new Vector3(167f, sqY, 0f);

            // Мощёная площадь
            Box("Plaza_Paving", sq, Vector3.zero + Vector3.up * 0.04f, new Vector3(58f, 0.12f, 44f),
                pavingMat != null ? pavingMat : MakeMat(new Color(0.55f, 0.53f, 0.50f), 0.25f, 0f));

            // Гранитный фонтан
            var basinMat = MakeMat(new Color(0.32f, 0.31f, 0.33f), 0.45f, 0.1f);
            Cyl("Fountain_Rim", sq, new Vector3(8f, 0.35f, 4f), new Vector3(7.2f, 0.35f, 7.2f), basinMat);
            Cyl("Fountain_Water", sq, new Vector3(8f, 0.56f, 4f), new Vector3(6.4f, 0.10f, 6.4f),
                waterMat != null ? waterMat : MakeMat(new Color(0.10f, 0.42f, 0.65f), 0.92f, 0.1f));
            Cyl("Fountain_Center", sq, new Vector3(8f, 1.25f, 4f), new Vector3(1.1f, 0.9f, 1.1f), basinMat);

            // Постамент и памятник Ленину
            var granite = MakeMat(new Color(0.36f, 0.18f, 0.18f), 0.4f, 0.05f);
            var bronze = MakeMat(new Color(0.18f, 0.15f, 0.12f), 0.65f, 0.8f);
            Box("Lenin_Steps", sq, new Vector3(-12f, 0.25f, 0f), new Vector3(6.5f, 0.5f, 6.5f), granite);
            Box("Lenin_Pedestal", sq, new Vector3(-12f, 2.2f, 0f), new Vector3(2.4f, 3.4f, 2.4f), granite);
            Cyl("Lenin_Statue", sq, new Vector3(-12f, 5.1f, 0f), new Vector3(1.1f, 1.4f, 1.1f), bronze);

            // Барановичский горисполком (Советская, 79) — светло-кремовый фасад с колоннами и крышей
            var execMat = MakeMat(new Color(0.86f, 0.83f, 0.74f), 0.20f, 0f);
            var roofMat = MakeMat(new Color(0.22f, 0.24f, 0.26f), 0.3f, 0.2f);
            Box("Gorispolkom_Body", sq, new Vector3(2f, 6.5f, 24f), new Vector3(30f, 14f, 14f), execMat);
            Box("Gorispolkom_Roof", sq, new Vector3(2f, 14.0f, 24f), new Vector3(31f, 1.2f, 15f), roofMat);
            for (float cx = -5f; cx <= 9f; cx += 3.5f)
            {
                Cyl("Gorispolkom_Col", sq, new Vector3(cx, 5.0f, 16.5f), new Vector3(0.75f, 5.0f, 0.75f), execMat);
            }
            Box("Gorispolkom_SignBg", sq, new Vector3(2f, 11.2f, 16.8f), new Vector3(12f, 1.4f, 0.3f), MakeMat(new Color(0.12f, 0.25f, 0.45f), 0.4f, 0.1f));
            AddSignText(sq, new Vector3(2f, 11.2f, 16.6f), Quaternion.identity, "ГОРИСПОЛКОМ", Color.white, 0.08f);

            // Кинотеатр «Октябрь» (ул. Ленина, 2) с бирюзовой вывеской
            var cinemaMat = MakeMat(new Color(0.74f, 0.72f, 0.67f), 0.15f, 0f);
            var glassMat = MakeMat(new Color(0.15f, 0.28f, 0.42f), 0.9f, 0.2f);
            var tealMat = MakeMat(new Color(0.08f, 0.62f, 0.65f), 0.4f, 0.1f);
            Box("Cinema_Oktyabr", sq, new Vector3(-22f, 4.5f, -18f), new Vector3(18f, 9f, 12f), cinemaMat);
            Box("Cinema_Glass", sq, new Vector3(-22f, 3.0f, -11.9f), new Vector3(14f, 4.5f, 0.3f), glassMat);
            Box("Cinema_SignBoard", sq, new Vector3(-22f, 7.2f, -11.8f), new Vector3(11.5f, 1.4f, 0.3f), tealMat);
            AddSignText(sq, new Vector3(-22f, 7.2f, -11.6f), Quaternion.Euler(0, 180f, 0), "Кинотеатр ОКТЯБРЬ", Color.white, 0.07f);
            Box("Cinema_EntranceCanopy", sq, new Vector3(-22f, 3.6f, -10.5f), new Vector3(8f, 0.35f, 2.6f), MakeMat(new Color(0.22f, 0.24f, 0.28f), 0.5f, 0.3f));
            Box("Cinema_Doors", sq, new Vector3(-22f, 1.4f, -11.8f), new Vector3(4.2f, 2.6f, 0.35f), MakeMat(new Color(0.10f, 0.15f, 0.22f), 0.85f, 0.2f));
        }

        private static void BuildPokrovskySobor(Transform parent)
        {
            var sobor = new GameObject("District_Center_PokrovskySobor").transform;
            sobor.SetParent(parent, false);
            float sobY = BaranovichiCityLoader.SampleTerrainHeight(-754.7f, -33.2f);
            sobor.position = new Vector3(-754.7f, sobY, -33.2f);

            var whiteWall = MakeMat(new Color(0.94f, 0.93f, 0.90f), 0.2f, 0f);
            var azureRoof = MakeMat(new Color(0.12f, 0.38f, 0.72f), 0.55f, 0.3f);
            var gold = MakeMat(new Color(0.95f, 0.78f, 0.20f), 0.85f, 0.9f);

            Box("Sobor_Body", sobor, new Vector3(0f, 6f, 0f), new Vector3(18f, 12f, 24f), whiteWall);
            Box("Sobor_BellTower", sobor, new Vector3(0f, 13f, -11f), new Vector3(6.5f, 20f, 6.5f), whiteWall);
            Cyl("Sobor_MainDrum", sobor, new Vector3(0f, 14f, 2f), new Vector3(6f, 3f, 6f), whiteWall);
            Sphere("Sobor_MainDome", sobor, new Vector3(0f, 17.5f, 2f), new Vector3(6.8f, 8.2f, 6.8f), azureRoof);
            Sphere("Sobor_BellDome", sobor, new Vector3(0f, 24.5f, -11f), new Vector3(3.4f, 4.5f, 3.4f), gold);

            foreach (var off in new[] { new Vector3(-5.5f, 15f, -3f), new Vector3(5.5f, 15f, -3f), new Vector3(-5.5f, 15f, 7f), new Vector3(5.5f, 15f, 7f) })
            {
                Sphere("Sobor_SideDome", sobor, off, new Vector3(3.2f, 4.0f, 3.2f), azureRoof);
            }
        }

        private static void BuildPolesskyStation(Transform parent, Material brickMat)
        {
            var st = new GameObject("District_Polessky_Station").transform;
            st.SetParent(parent, false);
            float stY = BaranovichiCityLoader.SampleTerrainHeight(540f, 320f);
            st.position = new Vector3(540f, stY, 320f);

            var redBrick = brickMat != null ? brickMat : MakeMat(new Color(0.62f, 0.27f, 0.20f), 0.18f, 0f);
            var whiteTrim = MakeMat(new Color(0.92f, 0.90f, 0.86f), 0.25f, 0f);
            var darkRoof = MakeMat(new Color(0.18f, 0.22f, 0.20f), 0.35f, 0.2f);

            // П-образное историческое здание вокзала
            Box("Station_Center", st, new Vector3(0f, 4.5f, 0f), new Vector3(32f, 10.2f, 12f), redBrick);
            Box("Station_WingL", st, new Vector3(-13f, 4.3f, 9f), new Vector3(8f, 9.6f, 12f), redBrick);
            Box("Station_WingR", st, new Vector3(13f, 4.3f, 9f), new Vector3(8f, 9.6f, 12f), redBrick);
            Box("Station_Roof", st, new Vector3(0f, 10.1f, 0f), new Vector3(33f, 1.1f, 13f), darkRoof);
            Box("Station_SignBg", st, new Vector3(0f, 8.9f, -6.2f), new Vector3(18f, 1.4f, 0.3f), darkRoof);
            AddSignText(st, new Vector3(0f, 8.9f, -6.45f), Quaternion.Euler(0, 180f, 0), "БАРАНОВИЧИ-ПОЛЕССКИЕ", Color.white, 0.065f);

            // Классический портик с колоннами
            for (float x = -5f; x <= 5f; x += 2f)
            {
                Cyl("Portico_Column", st, new Vector3(x, 3.6f, -6.6f), new Vector3(0.65f, 3.6f, 0.65f), whiteTrim);
            }
            Box("Portico_Pediment", st, new Vector3(0f, 7.8f, -6.6f), new Vector3(12.5f, 1.4f, 1.6f), whiteTrim);
            Box("Station_MainDoors", st, new Vector3(0f, 1.8f, -6.1f), new Vector3(5.2f, 3.4f, 0.4f), MakeMat(new Color(0.12f, 0.20f, 0.28f), 0.85f, 0.2f));
            Box("Station_Steps", st, new Vector3(0f, 0.22f, -7.2f), new Vector3(9.5f, 0.44f, 2.2f), whiteTrim);

            // Надземный пешеходный переход через пути и перрон
            Box("Station_OverpassDeck", st, new Vector3(24f, 6.2f, 24f), new Vector3(4.2f, 0.5f, 34f), whiteTrim);
            Box("Station_OverpassPillar1", st, new Vector3(24f, 3.1f, 8f), new Vector3(1.4f, 6.2f, 1.4f), whiteTrim);
            Box("Station_OverpassPillar2", st, new Vector3(24f, 3.1f, 40f), new Vector3(1.4f, 6.2f, 1.4f), whiteTrim);

            // Перрон и памятник-паровоз рядом
            Box("Station_Platform", st, new Vector3(0f, 0.35f, 18f), new Vector3(55f, 0.7f, 6f), MakeMat(new Color(0.45f, 0.45f, 0.47f), 0.2f, 0f));
            var locoMat = MakeMat(new Color(0.10f, 0.12f, 0.11f), 0.45f, 0.6f);
            Cyl("Monument_Locomotive_Boiler", st, new Vector3(-34f, 2.1f, 14f), new Vector3(2.2f, 4.5f, 2.2f), locoMat, Quaternion.Euler(0, 0, 90));
            Box("Monument_Locomotive_Cab", st, new Vector3(-38.5f, 2.4f, 14f), new Vector3(3.2f, 3.4f, 2.5f), locoMat);
        }

        private static void BuildSevernyIcePalace(Transform parent)
        {
            var ice = new GameObject("District_Severny_IcePalace").transform;
            ice.SetParent(parent, false);
            float iceY = BaranovichiCityLoader.SampleTerrainHeight(-1017.3f, 1716.5f);
            ice.position = new Vector3(-1017.3f, iceY, 1716.5f);

            var metalBlue = MakeMat(new Color(0.18f, 0.45f, 0.78f), 0.72f, 0.65f);
            var silver = MakeMat(new Color(0.78f, 0.82f, 0.86f), 0.78f, 0.75f);
            var glass = MakeMat(new Color(0.20f, 0.42f, 0.62f), 0.92f, 0.25f);
            var paving = MakeMat(new Color(0.45f, 0.46f, 0.48f), 0.2f, 0f);

            Box("Ice_Plaza", ice, new Vector3(0f, -0.3f, -26f), new Vector3(74f, 0.8f, 22f), paving);
            Box("Ice_Base", ice, new Vector3(0f, 4.2f, 0f), new Vector3(64f, 9.6f, 46f), glass);
            Sphere("Ice_DomeRoof", ice, new Vector3(0f, 9.5f, 0f), new Vector3(68f, 15f, 50f), silver);
            Box("Ice_AccentBand", ice, new Vector3(0f, 8.8f, 0f), new Vector3(66f, 1.5f, 48f), metalBlue);
            Box("Ice_EntranceVestibule", ice, new Vector3(0f, 2.4f, -24.5f), new Vector3(14f, 4.8f, 4f), glass);
            Box("Ice_EntranceCanopy", ice, new Vector3(0f, 4.8f, -26.5f), new Vector3(16f, 0.4f, 3.5f), silver);
            Box("Ice_SignBg", ice, new Vector3(0f, 7.2f, -23.5f), new Vector3(18f, 1.8f, 0.35f), metalBlue);
            AddSignText(ice, new Vector3(0f, 7.2f, -23.8f), Quaternion.Euler(0, 180f, 0), "ЛЕДОВЫЙ ДВОРЕЦ", Color.white, 0.09f);

            // Светиловское озеро и благоустроенная набережная рядом с Северным
            var lake = new GameObject("District_Severny_SvetilovskoeLake").transform;
            lake.SetParent(parent, false);
            float lakeY = BaranovichiCityLoader.SampleTerrainHeight(-1180f, 1660f);
            lake.position = new Vector3(-1180f, lakeY, 1660f);
            var sandMat = MakeMat(new Color(0.84f, 0.76f, 0.56f), 0.1f, 0f);
            var waterMat = MakeMat(new Color(0.10f, 0.42f, 0.62f), 0.92f, 0.1f);
            var woodMat = MakeMat(new Color(0.38f, 0.25f, 0.14f), 0.2f, 0f);
            var osvodMat = MakeMat(new Color(0.92f, 0.32f, 0.12f), 0.35f, 0.1f);

            Cyl("Lake_BeachSand", lake, new Vector3(0f, -0.15f, 0f), new Vector3(155f, 0.35f, 125f), sandMat);
            Cyl("Lake_WaterSurface", lake, new Vector3(0f, 0.06f, 0f), new Vector3(132f, 0.12f, 102f), waterMat);
            Box("Lake_Pier", lake, new Vector3(56f, 0.45f, 0f), new Vector3(24f, 0.22f, 4.2f), woodMat);
            Box("Lake_Promenade", lake, new Vector3(72f, 0.25f, 0f), new Vector3(6.5f, 0.35f, 96f), paving);
            Box("Lake_OSVOD_Tower", lake, new Vector3(68f, 2.2f, -22f), new Vector3(3.4f, 4.4f, 3.4f), osvodMat);
        }

        private static void BuildTextilnyDistrict(Transform parent, Material brickMat, Material plasterMat)
        {
            var tx = new GameObject("District_Textilny").transform;
            tx.SetParent(parent, false);
            float baseY = BaranovichiCityLoader.SampleTerrainHeight(1610f, 1490f);
            tx.position = new Vector3(1610f, baseY, 1490f);

            var factoryWall = brickMat != null ? brickMat : MakeMat(new Color(0.58f, 0.30f, 0.22f), 0.18f, 0f);
            var lightWall = plasterMat != null ? plasterMat : MakeMat(new Color(0.84f, 0.82f, 0.77f), 0.2f, 0f);
            var darkRoof = MakeMat(new Color(0.20f, 0.22f, 0.24f), 0.3f, 0.2f);
            var glass = MakeMat(new Color(0.16f, 0.30f, 0.44f), 0.9f, 0.2f);
            var accentBlue = MakeMat(new Color(0.12f, 0.34f, 0.68f), 0.4f, 0.2f);

            // БПХО («Блакит») — производственные цеха, проходная и труба котельной
            Box("BPHO_MainHall", tx, new Vector3(0f, 5.5f, 0f), new Vector3(54f, 12f, 34f), factoryWall);
            Box("BPHO_SawRoof1", tx, new Vector3(-12f, 12.2f, 0f), new Vector3(16f, 2.2f, 32f), darkRoof);
            Box("BPHO_SawRoof2", tx, new Vector3(12f, 12.2f, 0f), new Vector3(16f, 2.2f, 32f), darkRoof);
            Box("BPHO_Gatehouse", tx, new Vector3(0f, 2.2f, -20f), new Vector3(10f, 4.4f, 5f), lightWall);
            Box("BPHO_Sign", tx, new Vector3(0f, 5.2f, -17.4f), new Vector3(18f, 1.8f, 0.35f), accentBlue);
            AddSignText(tx, new Vector3(0f, 5.2f, -17.7f), Quaternion.Euler(0, 180f, 0), "БПХО • БЛАКИТ", Color.white, 0.085f);
            Cyl("BPHO_Chimney", tx, new Vector3(32f, 17f, 12f), new Vector3(2.4f, 17f, 2.4f), factoryWall);

            // Дворец культуры «Текстильщик» (ул. Кирова, 62) — модернистский витраж, колонны и площадь
            float dkY = BaranovichiCityLoader.SampleTerrainHeight(1480f, 1410f) - baseY;
            Box("DK_Plaza", tx, new Vector3(-130f, dkY - 0.1f, -96f), new Vector3(36f, 0.4f, 18f), MakeMat(new Color(0.46f, 0.47f, 0.49f), 0.2f, 0f));
            Box("DK_Body", tx, new Vector3(-130f, dkY + 5.0f, -80f), new Vector3(30f, 10.5f, 18f), lightWall);
            Box("DK_GlassFacade", tx, new Vector3(-130f, dkY + 3.6f, -70.9f), new Vector3(24f, 5.4f, 0.3f), glass);
            Box("DK_Canopy", tx, new Vector3(-130f, dkY + 6.4f, -69.2f), new Vector3(26f, 0.45f, 3.6f), darkRoof);
            for (float cx = -140f; cx <= -120f; cx += 5f)
            {
                Cyl("DK_Col", tx, new Vector3(cx, dkY + 3.2f, -68.2f), new Vector3(0.55f, 3.2f, 0.55f), lightWall);
            }
            Box("DK_SignBg", tx, new Vector3(-130f, dkY + 8.6f, -70.8f), new Vector3(16f, 1.5f, 0.3f), accentBlue);
            AddSignText(tx, new Vector3(-130f, dkY + 8.6f, -70.5f), Quaternion.identity, "ДК ТЕКСТИЛЬЩИК", Color.white, 0.08f);
        }

        private static void BuildBorovkiAndMarket(Transform parent, Material plasterMat)
        {
            // Микрорайон Боровки (молодой жилой массив на юго-востоке: школа/поликлиника, спортплощадка)
            var bor = new GameObject("District_Borovki").transform;
            bor.SetParent(parent, false);
            float bY = BaranovichiCityLoader.SampleTerrainHeight(3040f, -1770f);
            bor.position = new Vector3(3040f, bY, -1770f);

            var lightWall = plasterMat != null ? plasterMat : MakeMat(new Color(0.88f, 0.85f, 0.78f), 0.2f, 0f);
            var coralAccent = MakeMat(new Color(0.86f, 0.42f, 0.28f), 0.35f, 0.1f);
            var pitchGreen = MakeMat(new Color(0.16f, 0.56f, 0.24f), 0.2f, 0f);
            var glass = MakeMat(new Color(0.16f, 0.32f, 0.46f), 0.9f, 0.2f);

            Box("Borovki_SchoolBody", bor, new Vector3(0f, 5.2f, 0f), new Vector3(36f, 10.8f, 18f), lightWall);
            Box("Borovki_SchoolWing", bor, new Vector3(-22f, 4.2f, 8f), new Vector3(14f, 8.8f, 22f), coralAccent);
            Box("Borovki_SchoolGlass", bor, new Vector3(0f, 3.6f, -9.1f), new Vector3(20f, 4.5f, 0.3f), glass);
            AddSignText(bor, new Vector3(0f, 8.2f, -9.4f), Quaternion.Euler(0, 180f, 0), "БОРОВКИ • ШКОЛА", Color.white, 0.08f);
            Box("Borovki_SportField", bor, new Vector3(28f, 0.08f, 6f), new Vector3(24f, 0.16f, 36f), pitchGreen);

            // Центральный рынок и Автовокзал
            var mkt = new GameObject("District_CentralMarket").transform;
            mkt.SetParent(parent, false);
            float mY = BaranovichiCityLoader.SampleTerrainHeight(-240f, 290f);
            mkt.position = new Vector3(-240f, mY, 290f);
            var blueRoof = MakeMat(new Color(0.14f, 0.36f, 0.68f), 0.4f, 0.2f);
            Box("Market_Pavilion", mkt, new Vector3(0f, 2.8f, 0f), new Vector3(28f, 5.6f, 16f), lightWall);
            Box("Market_SignBg", mkt, new Vector3(0f, 5.8f, -8.2f), new Vector3(18f, 1.4f, 0.3f), blueRoof);
            AddSignText(mkt, new Vector3(0f, 5.8f, -8.5f), Quaternion.Euler(0, 180f, 0), "РЫНОК • АВТОВОКЗАЛ", Color.white, 0.07f);
            for (float rx = -10f; rx <= 10f; rx += 5f)
            {
                Box($"Market_Stall_{rx}", mkt, new Vector3(rx, 1.5f, -15f), new Vector3(3.6f, 2.8f, 3.2f), blueRoof);
            }
        }

        private static void BuildYuzhnyAndHospital(Transform parent, Material brickMat, Material plasterMat)
        {
            // Городская больница (ул. Брестская, 133)
            var hosp = new GameObject("District_Zapadny_Hospital").transform;
            hosp.SetParent(parent, false);
            float hY = BaranovichiCityLoader.SampleTerrainHeight(-420f, -420f);
            hosp.position = new Vector3(-420f, hY, -420f);
            var whiteWall = MakeMat(new Color(0.93f, 0.94f, 0.95f), 0.2f, 0f);
            var redCross = MakeMat(new Color(0.84f, 0.12f, 0.12f), 0.3f, 0.1f);
            Box("Hospital_Main", hosp, new Vector3(0f, 7f, 0f), new Vector3(42f, 14f, 16f), whiteWall);
            Box("Hospital_Canopy", hosp, new Vector3(0f, 3.6f, -9.2f), new Vector3(9f, 0.4f, 3.2f), whiteWall);
            Box("Hospital_CrossH", hosp, new Vector3(0f, 11.2f, -8.2f), new Vector3(3.2f, 0.9f, 0.25f), redCross);
            Box("Hospital_CrossV", hosp, new Vector3(0f, 11.2f, -8.2f), new Vector3(0.9f, 3.2f, 0.25f), redCross);
            AddSignText(hosp, new Vector3(0f, 8.6f, -8.4f), Quaternion.Euler(0, 180f, 0), "ГОРОДСКАЯ БОЛЬНИЦА", redCross.color, 0.075f);

            // Микрорайон Южный + Станция Барановичи-Центральные
            var yz = new GameObject("District_Yuzhny").transform;
            yz.SetParent(parent, false);
            float yY = BaranovichiCityLoader.SampleTerrainHeight(-890f, -2260f);
            yz.position = new Vector3(-890f, yY, -2260f);
            var brick = brickMat != null ? brickMat : MakeMat(new Color(0.62f, 0.28f, 0.20f), 0.2f, 0f);
            var light = plasterMat != null ? plasterMat : MakeMat(new Color(0.86f, 0.84f, 0.78f), 0.2f, 0f);
            Box("Yuzhny_CentralStation", yz, new Vector3(0f, 4.2f, 0f), new Vector3(26f, 8.6f, 11f), brick);
            Box("Yuzhny_Platform", yz, new Vector3(0f, 0.35f, 14f), new Vector3(42f, 0.7f, 5f), light);
            AddSignText(yz, new Vector3(0f, 7.2f, -5.8f), Quaternion.Euler(0, 180f, 0), "БАРАНОВИЧИ-ЦЕНТРАЛЬНЫЕ", Color.white, 0.06f);
        }

        private static void BuildTretyakiAndZhlobinskoe(Transform parent)
        {
            // Молодой парк (им. 30-летия ВЛКСМ) и район Третьяки
            var park = new GameObject("District_Tretyaki_YoungPark").transform;
            park.SetParent(parent, false);
            float pY = BaranovichiCityLoader.SampleTerrainHeight(-310f, 380f);
            park.position = new Vector3(-310f, pY, 380f);

            var pave = MakeMat(new Color(0.52f, 0.50f, 0.46f), 0.2f, 0f);
            var wood = MakeMat(new Color(0.36f, 0.22f, 0.12f), 0.2f, 0f);
            var archMat = MakeMat(new Color(0.88f, 0.86f, 0.80f), 0.25f, 0f);
            Box("Park_Alley", park, new Vector3(0f, 0.08f, 0f), new Vector3(12f, 0.16f, 64f), pave);
            Box("Park_ArchL", park, new Vector3(-4.2f, 2.6f, -30f), new Vector3(1.2f, 5.2f, 1.2f), archMat);
            Box("Park_ArchR", park, new Vector3(4.2f, 2.6f, -30f), new Vector3(1.2f, 5.2f, 1.2f), archMat);
            Box("Park_ArchTop", park, new Vector3(0f, 5.1f, -30f), new Vector3(10.5f, 1.1f, 1.4f), archMat);
            AddSignText(park, new Vector3(0f, 5.1f, -30.8f), Quaternion.Euler(0, 180f, 0), "МОЛОДОЙ ПАРК", new Color(0.10f, 0.42f, 0.20f), 0.075f);
            for (float z = -20f; z <= 20f; z += 10f)
            {
                Box($"Park_Bench_{z}", park, new Vector3(-4.5f, 0.45f, z), new Vector3(0.8f, 0.45f, 2.2f), wood);
            }

            // Жлобинское озеро (зона отдыха)
            var zhl = new GameObject("District_ZhlobinskoeLake").transform;
            zhl.SetParent(parent, false);
            float zY = BaranovichiCityLoader.SampleTerrainHeight(780f, -420f);
            zhl.position = new Vector3(780f, zY, -420f);
            Cyl("Zhlobinskoe_Beach", zhl, new Vector3(0f, -0.1f, 0f), new Vector3(110f, 0.3f, 90f), MakeMat(new Color(0.82f, 0.74f, 0.54f), 0.1f, 0f));
            Cyl("Zhlobinskoe_Water", zhl, new Vector3(0f, 0.08f, 0f), new Vector3(92f, 0.12f, 72f), MakeMat(new Color(0.11f, 0.44f, 0.62f), 0.9f, 0.1f));
            Box("Zhlobinskoe_Pier", zhl, new Vector3(-42f, 0.4f, 0f), new Vector3(18f, 0.2f, 3.6f), wood);
        }

        private static void BuildGOVDAndAirbase(Transform parent, Material plasterMat)
        {
            // ГОВД Барановичи (Чкалова 5): светло-бежевый фасад, крыльцо, синяя полоса МВД, КПП и шлагбаум
            var govd = new GameObject("District_Center_GOVD").transform;
            govd.SetParent(parent, false);
            float gY = BaranovichiCityLoader.SampleTerrainHeight(642.8f, -161.5f);
            govd.position = new Vector3(642.8f, gY, -161.5f);
            var wall = plasterMat != null ? plasterMat : MakeMat(new Color(0.86f, 0.83f, 0.76f), 0.2f, 0f);
            var blueBand = MakeMat(new Color(0.10f, 0.28f, 0.62f), 0.5f, 0.2f);
            var darkRoof = MakeMat(new Color(0.20f, 0.22f, 0.24f), 0.35f, 0.2f);
            Box("GOVD_Building", govd, new Vector3(0f, 5.5f, 0f), new Vector3(28f, 12f, 14f), wall);
            Box("GOVD_Roof", govd, new Vector3(0f, 11.9f, 0f), new Vector3(29f, 0.9f, 15f), darkRoof);
            Box("GOVD_Sign", govd, new Vector3(0f, 10.2f, -7.2f), new Vector3(13f, 1.6f, 0.3f), blueBand);
            AddSignText(govd, new Vector3(0f, 10.2f, -7.4f), Quaternion.Euler(0, 180f, 0), "ГОВД БАРАНОВИЧИ", Color.white, 0.08f);
            Box("GOVD_EntranceCanopy", govd, new Vector3(0f, 3.4f, -8.1f), new Vector3(6.5f, 0.3f, 2.4f), blueBand);
            Box("GOVD_Steps", govd, new Vector3(0f, 0.2f, -8.2f), new Vector3(7.0f, 0.4f, 2.6f), MakeMat(new Color(0.5f, 0.5f, 0.52f), 0.2f, 0f));
            Box("GOVD_Doors", govd, new Vector3(0f, 1.5f, -7.1f), new Vector3(3.2f, 2.8f, 0.3f), MakeMat(new Color(0.12f, 0.18f, 0.25f), 0.8f, 0.2f));
            Box("GOVD_KPP", govd, new Vector3(-11f, 1.4f, -12f), new Vector3(3.2f, 2.8f, 3.2f), wall);
            Box("GOVD_Barrier", govd, new Vector3(-6.5f, 1.1f, -12f), new Vector3(5.5f, 0.16f, 0.16f), MakeMat(new Color(0.88f, 0.18f, 0.18f), 0.4f, 0.1f));

            // 61-я Истребительная авиабаза (ул. Войкова, 4) — ВПП, КПП, ангары, вышка и два Су-27
            var ab = new GameObject("District_Airbase_61").transform;
            ab.SetParent(parent, false);
            float abY = BaranovichiCityLoader.SampleTerrainHeight(1550.4f, -1107.4f);
            ab.position = new Vector3(1550.4f, abY, -1107.4f);
            var concrete = MakeMat(new Color(0.46f, 0.48f, 0.46f), 0.2f, 0f);
            var hangarMat = MakeMat(new Color(0.32f, 0.38f, 0.32f), 0.4f, 0.4f);
            var jetMat = MakeMat(new Color(0.45f, 0.52f, 0.58f), 0.75f, 0.6f);
            var canopyMat = MakeMat(new Color(0.14f, 0.26f, 0.36f), 0.9f, 0.2f);

            Box("Airbase_Runway", ab, new Vector3(40f, 0.08f, -35f), new Vector3(160f, 0.16f, 24f), concrete);
            Box("Airbase_Hangar", ab, new Vector3(0f, 5.5f, 0f), new Vector3(36f, 11f, 28f), hangarMat);
            Box("Airbase_Tower", ab, new Vector3(-25f, 10f, -14f), new Vector3(5f, 20f, 5f), concrete);
            Box("Airbase_TowerGlass", ab, new Vector3(-25f, 18.5f, -14f), new Vector3(6.2f, 2.8f, 6.2f), canopyMat);
            Box("Airbase_KPP", ab, new Vector3(-38f, 1.5f, -20f), new Vector3(4.5f, 3.0f, 4.5f), wall);
            AddSignText(ab, new Vector3(-38f, 3.4f, -22.4f), Quaternion.Euler(0, 180f, 0), "61-я ИАБ • В/Ч", Color.white, 0.07f);

            foreach (float jx in new[] { 26f, 54f })
            {
                Box($"Jet_Fuselage_{jx}", ab, new Vector3(jx, 1.8f, -14f), new Vector3(2.2f, 1.4f, 14f), jetMat);
                Box($"Jet_Wings_{jx}", ab, new Vector3(jx, 1.8f, -15f), new Vector3(11.5f, 0.25f, 4.4f), jetMat);
                Box($"Jet_Canopy_{jx}", ab, new Vector3(jx, 2.6f, -10.5f), new Vector3(1.2f, 0.8f, 3.2f), canopyMat);
                Box($"Jet_TailL_{jx}", ab, new Vector3(jx - 1.3f, 3.2f, -20f), new Vector3(0.22f, 2.8f, 2.2f), jetMat);
                Box($"Jet_TailR_{jx}", ab, new Vector3(jx + 1.3f, 3.2f, -20f), new Vector3(0.22f, 2.8f, 2.2f), jetMat);
            }
        }

        private static void BuildDistrictVenues(Transform parent)
        {
            var venues = new GameObject("District_Euroopt_AZS_STO").transform;
            venues.SetParent(parent, false);

            var euroGreen = MakeMat(new Color(0.06f, 0.58f, 0.28f), 0.45f, 0.1f);
            var euroYellow = MakeMat(new Color(0.96f, 0.82f, 0.12f), 0.35f, 0.05f);
            var kopOrange = MakeMat(new Color(0.94f, 0.44f, 0.08f), 0.40f, 0.05f);
            var kopWall = MakeMat(new Color(0.92f, 0.90f, 0.86f), 0.20f, 0f);
            var glassDoor = MakeMat(new Color(0.15f, 0.35f, 0.45f), 0.9f, 0.2f);
            var azsBlue = MakeMat(new Color(0.08f, 0.36f, 0.78f), 0.55f, 0.2f);
            var stoOrange = MakeMat(new Color(0.90f, 0.45f, 0.05f), 0.45f, 0.2f);

            // Ключевые Евроопты по районам (с вывеской и точкой покупки еды [E])
            foreach (var pRaw in new[] {
                new Vector3(-45f, 0f, 15f),       // Центр (возле спавна)
                new Vector3(-980f, 0f, 1620f),    // Северный
                new Vector3(1650f, 0f, 1520f),    // Текстильный
                new Vector3(3102.5f, 0f, -1734.9f),// Боровки
                new Vector3(-880f, 0f, -2380f)    // Южный
            })
            {
                bool isSvetilovsky = Mathf.Abs(pRaw.x - (-980f)) < 10f;
                string label = isSvetilovsky ? "ТЦ СВЕТИЛОВСКИЙ • ЕВРООПТ" : "ЕВРООПТ";
                Vector3 p = new Vector3(pRaw.x, BaranovichiCityLoader.SampleTerrainHeight(pRaw.x, pRaw.z), pRaw.z);
                Box("Euroopt_Store", venues, p + Vector3.up * 2.5f, new Vector3(18f, 6.2f, 14f), euroGreen);
                Box("Euroopt_Frieze", venues, p + new Vector3(0f, 5.1f, -7.1f), new Vector3(18.2f, 1.0f, 0.25f), euroYellow);
                AddSignText(venues, p + new Vector3(0f, 5.1f, -7.3f), Quaternion.Euler(0, 180f, 0), label, new Color(0.05f, 0.35f, 0.14f), isSvetilovsky ? 0.055f : 0.09f);
                Box("Euroopt_EntranceDoors", venues, p + new Vector3(0f, 1.5f, -7.1f), new Vector3(4.8f, 2.8f, 0.3f), glassDoor);
                Box("Euroopt_Canopy", venues, p + new Vector3(0f, 3.4f, -8.2f), new Vector3(7.2f, 0.3f, 2.4f), euroGreen);
                AddShopTrigger(venues, p + new Vector3(0f, 0.8f, -8.8f), isSvetilovsky ? "ТЦ Светиловский" : "Евроопт", 4, 35f);
            }

            // Магазины «Копеечка» в Центре, Северном и Текстильном
            foreach (var kRaw in new[] {
                new Vector3(-165f, 0f, -22f),
                new Vector3(78f, 0f, -35f),
                new Vector3(-1060f, 0f, 1520f), // Северный
                new Vector3(1540f, 0f, 1460f),  // Текстильный
                new Vector3(505f, 0f, 290f),    // Полесский (Вокзал)
                new Vector3(3015f, 0f, -1710f), // Боровки
                new Vector3(-940f, 0f, -2310f)  // Южный
            })
            {
                Vector3 p = new Vector3(kRaw.x, BaranovichiCityLoader.SampleTerrainHeight(kRaw.x, kRaw.z), kRaw.z);
                Box("Kopeechka_Body", venues, p + Vector3.up * 2.2f, new Vector3(14f, 5.2f, 10f), kopWall);
                Box("Kopeechka_Frieze", venues, p + new Vector3(0f, 4.3f, -5.1f), new Vector3(14.2f, 1.2f, 0.25f), kopOrange);
                AddSignText(venues, p + new Vector3(0f, 4.3f, -5.3f), Quaternion.Euler(0, 180f, 0), "КОПЕЕЧКА", Color.white, 0.085f);
                Box("Kopeechka_Doors", venues, p + new Vector3(0f, 1.4f, -5.1f), new Vector3(3.8f, 2.6f, 0.3f), glassDoor);
                Box("Kopeechka_Canopy", venues, p + new Vector3(0f, 3.1f, -6.1f), new Vector3(6.2f, 0.28f, 2.0f), kopOrange);
                AddShopTrigger(venues, p + new Vector3(0f, 0.8f, -6.6f), "Копеечка", 3, 25f);
            }

            // АЗС Белоруснефть
            foreach (var pRaw in new[] {
                new Vector3(1525.4f, 0f, -20.4f),
                new Vector3(-952.5f, 0f, -2781.2f),
                new Vector3(3104.7f, 0f, -1964.1f)
            })
            {
                Vector3 p = new Vector3(pRaw.x, BaranovichiCityLoader.SampleTerrainHeight(pRaw.x, pRaw.z), pRaw.z);
                Box("AZS_Canopy", venues, p + Vector3.up * 4.5f, new Vector3(14f, 0.8f, 10f), azsBlue);
                Cyl("AZS_Pillar", venues, p + new Vector3(-5f, 2.25f, 0f), new Vector3(0.5f, 2.25f, 0.5f), azsBlue);
                Cyl("AZS_Pillar", venues, p + new Vector3(5f, 2.25f, 0f), new Vector3(0.5f, 2.25f, 0.5f), azsBlue);
            }

            // СТО по районам (Центр, Северный, Текстильный, Южный)
            foreach (var pRaw in new[] { new Vector3(210f, 0f, -85f), new Vector3(-920f, 0f, 1580f), new Vector3(1580f, 0f, 1380f), new Vector3(-820f, 0f, -2350f) })
            {
                Vector3 p = new Vector3(pRaw.x, BaranovichiCityLoader.SampleTerrainHeight(pRaw.x, pRaw.z), pRaw.z);
                Box("STO_Garage", venues, p + Vector3.up * 2.8f, new Vector3(12f, 5.6f, 10f), stoOrange);
                Box("STO_BayDoor1", venues, p + new Vector3(-2.8f, 1.8f, -5.1f), new Vector3(3.6f, 3.4f, 0.25f), MakeMat(new Color(0.14f, 0.15f, 0.17f), 0.3f, 0.4f));
                Box("STO_BayDoor2", venues, p + new Vector3(2.8f, 1.8f, -5.1f), new Vector3(3.6f, 3.4f, 0.25f), MakeMat(new Color(0.14f, 0.15f, 0.17f), 0.3f, 0.4f));
            }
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

        private static GameObject Cyl(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject Sphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddSignText(Transform parent, Vector3 localPos, Quaternion rot, string text, Color col, float charSize)
        {
            var go = new GameObject("SignText_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // TextMesh в Unity читается со стороны -Z, поэтому разворачиваем на 180° относительно переданного вектора фасада
            go.transform.localRotation = rot * Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = charSize;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;
        }

        private static void AddShopTrigger(Transform parent, Vector3 worldPos, string shopName, int priceBYN, float healHP)
        {
            var go = new GameObject("ShopTrigger_" + shopName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var sz = go.AddComponent<CenterShopZone>();
            sz.shopName = shopName;
            sz.priceBYN = priceBYN;
            sz.healHP = healHP;
        }

        private static Material MakeMat(Color col, float smoothness, float metallic)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.color = col;
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }
    }

    public class CenterShopZone : MonoBehaviour
    {
        public string shopName = "Копеечка";
        public int priceBYN = 3;
        public float healHP = 25f;
        public bool isRacketeered = false;

        private DanilController player;
        private PoliceSystem police;
        private bool isNear = false;

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<DanilController>();
                police = FindAnyObjectByType<PoliceSystem>();
            }
            if (player == null) return;
            var rack = ShopRacketeeringSystem.EnsureExists();
            if (rack.IsCutscenePlaying) { isNear = false; return; }

            isNear = Vector3.Distance(transform.position, player.transform.position) < 4.8f && !player.IsInCar;
            if (!isNear) return;

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (player.moneyBYN >= priceBYN)
                {
                    player.moneyBYN -= priceBYN;
                    player.health = Mathf.Min(100f, player.health + healHP);
                    police?.ShowBanner($"{shopName}: перекус куплен (-{priceBYN} BYN, +{Mathf.RoundToInt(healHP)} HP)", 2.8f);
                }
                else
                {
                    police?.ShowBanner($"{shopName}: нужно {priceBYN} BYN!", 2f);
                }
            }
            if (Input.GetKeyDown(KeyCode.K))
            {
                rack.TryRacketeerShop(this);
            }
            if (Input.GetKeyDown(KeyCode.H))
            {
                rack.TryCaptureDistrict(transform.position);
            }
        }

        private void OnGUI()
        {
            if (!isNear || player == null) return;
            var rack = ShopRacketeeringSystem.Instance;
            if (rack != null && rack.IsCutscenePlaying) return;

            float w = 520f, h = isRacketeered ? 36f : 58f;
            GUI.Box(new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height - h - 78f, w, h), "");
            string rackTxt = isRacketeered
                ? "<color=#8bc34a><b>ПОД КРЫШЕЙ (+45 BYN/35с)</b></color>"
                : "<color=#ffeb3b><b>[K] Крышануть магазин</b></color>";
            GUI.Label(new Rect(Screen.width * 0.5f - w * 0.5f + 12f, Screen.height - h - 72f, w - 24f, 22f),
                $"<b>{shopName}</b>: [E] Перекус ({priceBYN} BYN)  |  {rackTxt}");

            if (!isRacketeered && rack != null)
            {
                string dist = DanilController.GetDistrictName(transform.position);
                int opg = rack.CountNearbyOpg(player.transform.position);
                bool hasDist = rack.controlledDistricts.Contains(dist);
                string distStatus = hasDist ? "<color=#8bc34a>Под контролем</color>" : "<color=#ff9800>Чужой [H — отжать]</color>";
                GUI.Label(new Rect(Screen.width * 0.5f - w * 0.5f + 12f, Screen.height - h - 49f, w - 24f, 22f),
                    $"Авторитет: {player.authority}/{ShopRacketeeringSystem.RequiredShopAuthority} | ОПГ рядом: {opg}/{ShopRacketeeringSystem.RequiredOpgCount} | Район «{dist}»: {distStatus}");
            }
        }
    }
}
