using System.Collections.Generic;
using UnityEngine;

namespace BaranovichiGTA
{
    public enum WeatherType { Clear, Rain, Snow }

    /// <summary>
    /// Автоматическая смена времени суток (1 реальная минута = 1 игровой час)
    /// и динамическая погода Барановичей (Ясно / Дождь с лужами / Снег с сугробами).
    /// </summary>
    public class WeatherAndTimeSystem : MonoBehaviour
    {
        public static WeatherAndTimeSystem Instance { get; private set; }

        public float gameHour = 13.5f; // Старт в 13:30
        public WeatherType currentWeather = WeatherType.Clear;

        private float weatherTimer = 95f;
        private Light sunLight;
        private DanilController player;

        private ParticleSystem rainPS;
        private ParticleSystem snowPS;
        private readonly List<GameObject> puddles = new List<GameObject>();
        private readonly List<GameObject> snowPatches = new List<GameObject>();

        public static void EnsureExists(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("Weather_And_Time");
            if (parent != null) go.transform.SetParent(parent, false);
            Instance = go.AddComponent<WeatherAndTimeSystem>();
        }

        private void Awake()
        {
            Instance = this;
            sunLight = FindAnyObjectByType<Light>();
            BuildWeatherEffects();
            ApplyWeatherVisuals();
        }

        private void BuildWeatherEffects()
        {
            // Система частиц дождя
            var rGo = new GameObject("RainParticles");
            rGo.transform.SetParent(transform, false);
            rainPS = rGo.AddComponent<ParticleSystem>();
            var rMain = rainPS.main;
            rMain.maxParticles = 900;
            rMain.startLifetime = 1.1f;
            rMain.startSpeed = 24f;
            rMain.startSize = 0.08f;
            rMain.startColor = new Color(0.75f, 0.85f, 0.96f, 0.65f);
            var rEm = rainPS.emission;
            rEm.rateOverTime = 550f;
            var rShape = rainPS.shape;
            rShape.shapeType = ParticleSystemShapeType.Box;
            rShape.scale = new Vector3(36f, 1f, 36f);
            rGo.transform.rotation = Quaternion.Euler(95f, 0f, 0f);
            var rRen = rGo.GetComponent<ParticleSystemRenderer>();
            rRen.material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")) { color = new Color(0.7f, 0.82f, 0.95f, 0.6f) };
            rainPS.Stop();

            // Система частиц снега
            var sGo = new GameObject("SnowParticles");
            sGo.transform.SetParent(transform, false);
            snowPS = sGo.AddComponent<ParticleSystem>();
            var sMain = snowPS.main;
            sMain.maxParticles = 700;
            sMain.startLifetime = 4.2f;
            sMain.startSpeed = 3.2f;
            sMain.startSize = 0.16f;
            sMain.startColor = new Color(0.96f, 0.98f, 1.0f, 0.9f);
            var sEm = snowPS.emission;
            sEm.rateOverTime = 220f;
            var sShape = snowPS.shape;
            sShape.shapeType = ParticleSystemShapeType.Box;
            sShape.scale = new Vector3(38f, 1f, 38f);
            sGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var sRen = sGo.GetComponent<ParticleSystemRenderer>();
            sRen.material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")) { color = Color.white };
            snowPS.Stop();

            // Пул луж для дождя
            var puddleMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            puddleMat.color = new Color(0.12f, 0.22f, 0.30f, 0.85f);
            puddleMat.SetFloat("_Smoothness", 0.96f);
            puddleMat.SetFloat("_Metallic", 0.45f);
            for (int i = 0; i < 8; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(p.GetComponent<Collider>());
                p.name = $"Weather_Puddle_{i}";
                p.transform.SetParent(transform, false);
                p.transform.localScale = new Vector3(Random.Range(3.2f, 6.2f), 0.02f, Random.Range(2.8f, 5.2f));
                p.GetComponent<Renderer>().sharedMaterial = puddleMat;
                p.SetActive(false);
                puddles.Add(p);
            }

            // Пул снежных пятен/сугробов для снега
            var snowMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            snowMat.color = new Color(0.93f, 0.96f, 0.99f);
            snowMat.SetFloat("_Smoothness", 0.15f);
            for (int i = 0; i < 10; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(s.GetComponent<Collider>());
                s.name = $"Weather_SnowPatch_{i}";
                s.transform.SetParent(transform, false);
                s.transform.localScale = new Vector3(Random.Range(4.5f, 8.5f), 0.28f, Random.Range(4.5f, 8.5f));
                s.GetComponent<Renderer>().sharedMaterial = snowMat;
                s.SetActive(false);
                snowPatches.Add(s);
            }
        }

        public void AdvanceHours(float hours)
        {
            gameHour = (gameHour + hours) % 24f;
        }

        public void CycleWeather()
        {
            currentWeather = (WeatherType)(((int)currentWeather + 1) % 3);
            weatherTimer = 110f;
            ApplyWeatherVisuals();
            var pol = FindAnyObjectByType<PoliceSystem>();
            pol?.ShowBanner($"Погода в Барановичах: {GetWeatherName()}", 2.4f);
        }

        public string GetWeatherName()
        {
            return currentWeather == WeatherType.Rain ? "Дождь (лужи)"
                 : currentWeather == WeatherType.Snow ? "Снег"
                 : "Ясно";
        }

        public string GetFormattedTime()
        {
            int hh = Mathf.FloorToInt(gameHour) % 24;
            int mm = Mathf.FloorToInt((gameHour - Mathf.Floor(gameHour)) * 60f);
            return $"{hh:00}:{mm:00}";
        }

        private void ApplyWeatherVisuals()
        {
            if (rainPS != null)
            {
                if (currentWeather == WeatherType.Rain) rainPS.Play(); else rainPS.Stop();
            }
            if (snowPS != null)
            {
                if (currentWeather == WeatherType.Snow) snowPS.Play(); else snowPS.Stop();
            }
            foreach (var p in puddles) p.SetActive(currentWeather == WeatherType.Rain);
            foreach (var s in snowPatches) s.SetActive(currentWeather == WeatherType.Snow);

            if (player != null) RepositionGroundPatches(player.transform.position);
        }

        private void RepositionGroundPatches(Vector3 center)
        {
            for (int i = 0; i < puddles.Count; i++)
            {
                float ang = i * (Mathf.PI * 2f / puddles.Count);
                float dist = 7f + (i % 3) * 6.5f;
                float px = center.x + Mathf.Cos(ang) * dist;
                float pz = center.z + Mathf.Sin(ang) * dist;
                float py = BaranovichiCityLoader.SampleTerrainHeight(px, pz) + 0.35f;
                puddles[i].transform.position = new Vector3(px, py, pz);
            }
            for (int i = 0; i < snowPatches.Count; i++)
            {
                float ang = i * (Mathf.PI * 2f / snowPatches.Count) + 0.3f;
                float dist = 6f + (i % 4) * 5.5f;
                float sx = center.x + Mathf.Cos(ang) * dist;
                float sz = center.z + Mathf.Sin(ang) * dist;
                float sy = BaranovichiCityLoader.SampleTerrainHeight(sx, sz) + 0.28f;
                snowPatches[i].transform.position = new Vector3(sx, sy, sz);
            }
        }

        private void Update()
        {
            // 1 реальная минута = 1 игровой час
            gameHour = (gameHour + Time.deltaTime / 60f) % 24f;

            weatherTimer -= Time.deltaTime;
            if (weatherTimer <= 0f)
            {
                weatherTimer = Random.Range(85f, 145f);
                currentWeather = (WeatherType)Random.Range(0, 3);
                ApplyWeatherVisuals();
            }

            if (player == null) player = FindAnyObjectByType<DanilController>();
            if (player != null)
            {
                Vector3 p = player.transform.position;
                if (rainPS != null) rainPS.transform.position = p + Vector3.up * 16f;
                if (snowPS != null) snowPS.transform.position = p + Vector3.up * 15f;

                // Если игрок уехал далеко от текущих луж/сугробов — переносим их ближе
                if (currentWeather == WeatherType.Rain && puddles.Count > 0 && Vector3.Distance(p, puddles[0].transform.position) > 36f)
                {
                    RepositionGroundPatches(p);
                }
                else if (currentWeather == WeatherType.Snow && snowPatches.Count > 0 && Vector3.Distance(p, snowPatches[0].transform.position) > 36f)
                {
                    RepositionGroundPatches(p);
                }
            }

            UpdateDayNightLighting();
        }

        private void UpdateDayNightLighting()
        {
            bool isNight = gameHour >= 20.5f || gameHour < 5.5f;
            TrafficLightsAndNightSystem.IsNightMode = isNight;

            if (sunLight == null) sunLight = FindAnyObjectByType<Light>();
            if (sunLight == null) return;

            // Плавная кривая яркости дня/вечера/ночи
            float sunElev = Mathf.Sin(((gameHour - 6f) / 12f) * Mathf.PI); // +1 в полдень, -1 в полночь
            float dayFactor = Mathf.Clamp01(sunElev * 0.85f + 0.25f);
            float weatherDim = currentWeather == WeatherType.Rain ? 0.65f : currentWeather == WeatherType.Snow ? 0.78f : 1.0f;

            sunLight.intensity = Mathf.Lerp(0.16f, 1.08f, dayFactor) * weatherDim;
            Color dayCol = new Color(1.0f, 0.92f, 0.82f);
            Color duskCol = new Color(1.0f, 0.66f, 0.44f);
            Color nightCol = new Color(0.42f, 0.52f, 0.78f);
            sunLight.color = dayFactor > 0.55f ? dayCol : Color.Lerp(nightCol, duskCol, dayFactor / 0.55f);
            sunLight.transform.rotation = Quaternion.Euler(Mathf.Lerp(14f, 52f, dayFactor), -35f + gameHour * 6f, 0f);

            Color fogDay = currentWeather == WeatherType.Rain ? new Color(0.48f, 0.54f, 0.60f)
                         : currentWeather == WeatherType.Snow ? new Color(0.80f, 0.85f, 0.90f)
                         : new Color(0.76f, 0.83f, 0.91f);
            Color fogNight = new Color(0.06f, 0.09f, 0.15f);
            RenderSettings.fogColor = Color.Lerp(fogNight, fogDay, dayFactor);
        }
    }
}
