using UnityEngine;

namespace BaranovichiGTA
{
    /// <summary>
    /// Процедурная аудиосистема GTA Барановичи (без внешних аудиофайлов):
    /// - Звук мотора авто (pitch от скорости), звук удара/ДТП, выстрел ПМ, удар кулаком
    /// - Сирена ГОВД при розыске
    /// - Авторадио (переключение на Q в машине: Барановичи FM / Пацанский Басс / Выкл)
    /// </summary>
    public class BaranovichiAudioSystem : MonoBehaviour
    {
        public static BaranovichiAudioSystem Instance { get; private set; }

        public static float MasterVolume = 0.85f;
        public static float RadioVolume = 0.55f;

        private AudioSource sfxSource;
        private AudioSource engineSource;
        private AudioSource sirenSource;
        private AudioSource radioSource;

        private AudioClip clipPunch;
        private AudioClip clipPistol;
        private AudioClip clipCrash;
        private AudioClip clipSplash;
        private AudioClip[] radioTracks;
        private readonly string[] radioNames = { "Радио ВЫКЛ", "Барановичи FM (Synth)", "Пацанский Басс 90-х" };
        public int currentStation = 1;

        private DanilController player;
        private PoliceSystem police;

        public static void EnsureExists(Transform parent)
        {
            if (Instance != null) return;
            var go = new GameObject("Baranovichi_AudioSystem");
            if (parent != null) go.transform.SetParent(parent, false);
            Instance = go.AddComponent<BaranovichiAudioSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            // Убедимся, что на сцене есть AudioListener
            if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
            {
                Camera.main.gameObject.AddComponent<AudioListener>();
            }

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;

            engineSource = gameObject.AddComponent<AudioSource>();
            engineSource.loop = true;
            engineSource.playOnAwake = false;
            engineSource.clip = MakeEngineLoop();

            sirenSource = gameObject.AddComponent<AudioSource>();
            sirenSource.loop = true;
            sirenSource.playOnAwake = false;
            sirenSource.clip = MakeSirenLoop();

            radioSource = gameObject.AddComponent<AudioSource>();
            radioSource.loop = true;
            radioSource.playOnAwake = false;

            clipPunch = MakePunchClip();
            clipPistol = MakePistolClip();
            clipCrash = MakeCrashClip();
            clipSplash = MakeSplashClip();
            radioTracks = new[] { null, MakeSynthRadioLoop(110f, 0), MakeSynthRadioLoop(82f, 1) };
        }

        private void Update()
        {
            AudioListener.volume = MasterVolume;
            if (player == null)
            {
                player = FindAnyObjectByType<DanilController>();
                police = FindAnyObjectByType<PoliceSystem>();
            }
            if (player == null) return;

            bool inCar = player.IsInCar && player.CurrentCar != null;
            if (inCar && !player.CurrentCar.IsTwoWheeler)
            {
                if (!engineSource.isPlaying) engineSource.Play();
                float spdNorm = Mathf.Clamp01(player.CurrentCar.CurrentSpeedKmh / 140f);
                engineSource.pitch = Mathf.Lerp(0.75f, 2.05f, spdNorm);
                engineSource.volume = Mathf.Lerp(0.18f, 0.42f, spdNorm);

                if (Input.GetKeyDown(KeyCode.Q))
                {
                    currentStation = (currentStation + 1) % radioNames.Length;
                    if (currentStation == 0) radioSource.Stop();
                    else
                    {
                        radioSource.clip = radioTracks[currentStation];
                        radioSource.Play();
                    }
                    police?.ShowBanner($"Радио: {radioNames[currentStation]}", 2f);
                }

                if (currentStation > 0)
                {
                    if (!radioSource.isPlaying && radioTracks[currentStation] != null)
                    {
                        radioSource.clip = radioTracks[currentStation];
                        radioSource.Play();
                    }
                    radioSource.volume = RadioVolume * 0.45f;
                }
            }
            else
            {
                if (engineSource.isPlaying) engineSource.Stop();
                if (radioSource.isPlaying) radioSource.Stop();
            }

            if (police != null && police.wantedLevel > 0 && !police.isHiddenFromPolice)
            {
                if (!sirenSource.isPlaying) sirenSource.Play();
                sirenSource.volume = 0.22f;
            }
            else
            {
                if (sirenSource.isPlaying) sirenSource.Stop();
            }
        }

        public void PlayPunch() { if (clipPunch != null) sfxSource.PlayOneShot(clipPunch, 0.7f); }
        public void PlayPistol() { if (clipPistol != null) sfxSource.PlayOneShot(clipPistol, 0.85f); }
        public void PlayCrash(float strength = 1f) { if (clipCrash != null) sfxSource.PlayOneShot(clipCrash, Mathf.Clamp(strength, 0.25f, 1f)); }
        public void PlaySplash() { if (clipSplash != null) sfxSource.PlayOneShot(clipSplash, 0.9f); }

        private static AudioClip MakeEngineLoop()
        {
            int sr = 22050, len = sr;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float f = 52f;
                float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.28f + Mathf.Sin(2f * Mathf.PI * f * 3f * t) * 0.14f;
                data[i] = Mathf.Clamp(s * 0.65f, -1f, 1f);
            }
            var c = AudioClip.Create("EngineLoop", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeSirenLoop()
        {
            int sr = 22050, len = sr * 2;
            float[] data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float freq = 580f + Mathf.Sin(t * Mathf.PI) * 260f;
                phase += 2f * Mathf.PI * freq / sr;
                data[i] = Mathf.Sin(phase) * 0.35f;
            }
            var c = AudioClip.Create("PoliceSiren", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakePunchClip()
        {
            int sr = 22050, len = sr / 6;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 28f);
                float noise = Random.Range(-0.5f, 0.5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 115f * t) * 0.7f + noise * 0.4f) * env;
            }
            var c = AudioClip.Create("PunchSFX", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakePistolClip()
        {
            int sr = 22050, len = sr / 3;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 18f);
                float crack = Random.Range(-1f, 1f) * Mathf.Exp(-t * 32f);
                data[i] = Mathf.Clamp((crack + Mathf.Sin(2f * Mathf.PI * 160f * t) * env * 0.6f), -1f, 1f);
            }
            var c = AudioClip.Create("PistolSFX", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeCrashClip()
        {
            int sr = 22050, len = sr / 2;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 9f);
                float thud = Mathf.Sin(2f * Mathf.PI * 68f * t) * 0.6f + Random.Range(-0.8f, 0.8f) * 0.5f;
                data[i] = Mathf.Clamp(thud * env, -1f, 1f);
            }
            var c = AudioClip.Create("CrashSFX", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeSplashClip()
        {
            int sr = 22050, len = (int)(sr * 0.6f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 5.5f);
                float bubble = Mathf.Sin(2f * Mathf.PI * (140f + Mathf.Sin(t * 35f) * 65f) * t);
                data[i] = (Random.Range(-0.6f, 0.6f) * 0.6f + bubble * 0.4f) * env;
            }
            var c = AudioClip.Create("SplashSFX", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip MakeSynthRadioLoop(float rootHz, int style)
        {
            int sr = 22050, len = sr * 4;
            float[] data = new float[len];
            float[] notes = style == 0
                ? new[] { 1f, 1.25f, 1.5f, 1.25f, 1.125f, 1.5f, 1.33f, 1f }
                : new[] { 1f, 1f, 1.189f, 1f, 1.334f, 1.189f, 0.89f, 1f };
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                int step = Mathf.FloorToInt(t * 4f) % notes.Length;
                float beatT = (t * 2f) % 1f;
                float kick = Mathf.Sin(2f * Mathf.PI * 58f * beatT) * Mathf.Exp(-beatT * 14f) * 0.55f;
                float bass = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * rootHz * notes[step] * t)) * 0.16f;
                float lead = Mathf.Sin(2f * Mathf.PI * (rootHz * 2f * notes[(step + 2) % notes.Length]) * t) * 0.14f;
                data[i] = Mathf.Clamp(kick + bass + lead, -1f, 1f);
            }
            var c = AudioClip.Create("RadioLoop_" + style, len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
