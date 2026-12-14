#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BaranovichiGTA.Editor
{
    public static class CityEditorSetup
    {
        [MenuItem("GTA Belarus/Setup Baranovichi Scene")]
        public static void SetupScene()
        {
            EnsureURPAsset();
            var cityGo = GameObject.Find("BaranovichiCity") ?? new GameObject("BaranovichiCity");
            var loader = cityGo.GetComponent<BaranovichiCityLoader>() ?? cityGo.AddComponent<BaranovichiCityLoader>();

            // Создаём или обновляем URP PBR-материалы с Poly Haven текстурами
            EnsureMaterialsFolder();
            loader.groundMaterial = GetOrCreateLitMaterial("Mat_Grass", "Assets/Textures/grass_diff.jpg", "Assets/Textures/grass_nor.jpg", new Vector2(850, 850), 0.12f, 0.8f);
            loader.roadMaterial = GetOrCreateLitMaterial("Mat_Asphalt", "Assets/Textures/asphalt_diff.jpg", "Assets/Textures/asphalt_nor.jpg", new Vector2(12, 12), 0.25f, 1.1f);
            loader.buildingMaterial = GetOrCreateLitMaterial("Mat_Plaster", "Assets/Textures/plaster_diff.jpg", "Assets/Textures/plaster_nor.jpg", new Vector2(2, 2), 0.14f, 0.9f);
            loader.brickMaterial = GetOrCreateLitMaterial("Mat_Brick", "Assets/Textures/brick_diff.jpg", "Assets/Textures/brick_nor.jpg", new Vector2(2, 2), 0.16f, 1.1f);
            loader.roofMaterial = GetOrCreateLitMaterial("Mat_Roof", "Assets/Textures/roof_diff.jpg", "Assets/Textures/roof_nor.jpg", new Vector2(3, 3), 0.22f, 1.0f);
            loader.pavingMaterial = GetOrCreateLitMaterial("Mat_Paving", "Assets/Textures/paving_diff.jpg", "Assets/Textures/paving_nor.jpg", new Vector2(18, 14), 0.25f, 1.0f);
            loader.greenMaterial = loader.groundMaterial;
            loader.waterMaterial = GetOrCreateWaterMaterial();

            // Освещение и атмосфера (тёплое солнце, тени, лёгкий дымчатый туман)
            SetupLightingAndPostFX();

            // Подключаем реальные .fbx машины из Blender и скелетных 3D-персонажей Mixamo (.glb)
            var pop = cityGo.GetComponent<CityPopulator>() ?? cityGo.AddComponent<CityPopulator>();
            string[] realCarNames = { "Passat_B5", "BMW_E39", "Geely_Atlas", "Sprinter_Van", "Ferrari" };
            var loadedRealCars = new List<GameObject>();
            foreach (var rname in realCarNames)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/RealCars/{rname}.fbx");
                if (asset != null) loadedRealCars.Add(asset);
            }
            pop.realCarPrefabs = loadedRealCars.ToArray();

            string[] charNames = { "Soldier", "Michelle", "Xbot" };
            var loadedChars = new List<GameObject>();
            foreach (var ch in charNames)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Characters/{ch}.fbx");
                if (asset != null) loadedChars.Add(asset);
            }
            pop.characterPrefabs = loadedChars.ToArray();
            pop.vehicleCount = 65;
            pop.npcCount = 75;

            // Создаём Main Camera, если её нет в пустой сцене
            var mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                mainCam.farClipPlane = 2500f;
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();
            }

            // Создаём или обновляем игрока (Данил Мельник на базе скелетной модели Mixamo + резервный визуал)
            var playerGo = GameObject.Find("DanilMelnik");
            if (playerGo != null) Object.DestroyImmediate(playerGo);
            playerGo = new GameObject("DanilMelnik");
            playerGo.transform.position = new Vector3(-104f, 0.35f, 20f);
            var danilPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/Soldier.fbx");
            if (danilPrefab != null)
            {
                var vis = (GameObject)PrefabUtility.InstantiatePrefab(danilPrefab, playerGo.transform);
                vis.name = "Visual";
            }
            else
            {
                CharacterVisualBuilder.BuildHumanVisual(playerGo.transform, NPCRole.Civil, true);
            }
            var cc = playerGo.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.height = 1.85f;
            cc.radius = 0.35f;
            var ctrl = playerGo.AddComponent<DanilController>();
            mainCam.transform.SetParent(null);
            mainCam.transform.position = playerGo.transform.position + new Vector3(0f, 2.5f, -5.2f);
            mainCam.transform.LookAt(playerGo.transform.position + Vector3.up * 1.4f);
            ctrl.cameraTransform = mainCam.transform;

            EditorUtility.SetDirty(cityGo);
            EditorUtility.SetDirty(playerGo);
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Baranovichi.unity");
            Debug.Log("Сцена Барановичей обновлена (PBR, постобработка, .glb авто и 3D-персонажи) и сохранена в Assets/Scenes/Baranovichi.unity!");
        }

        private static void SetupLightingAndPostFX()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.83f, 0.91f);
            RenderSettings.fogDensity = 0.0011f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.60f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.22f);

            var sun = Object.FindFirstObjectByType<Light>();
            if (sun == null)
            {
                var sunGo = new GameObject("Directional Light");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            if (sun.type == LightType.Directional)
            {
                sun.color = new Color(1.0f, 0.92f, 0.80f);
                sun.intensity = 1.75f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            }

            var volGo = GameObject.Find("GlobalPostVolume") ?? new GameObject("GlobalPostVolume");
            var vol = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/DefaultVolumeProfile.asset");
            if (profile != null)
            {
                if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
                tone.mode.overrideState = true;
                tone.mode.value = TonemappingMode.ACES;

                if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.35f;
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 1.05f;

                if (!profile.TryGet<ColorAdjustments>(out var col)) col = profile.Add<ColorAdjustments>(true);
                col.postExposure.overrideState = true;
                col.postExposure.value = 0.15f;
                col.contrast.overrideState = true;
                col.contrast.value = 12f;
                col.saturation.overrideState = true;
                col.saturation.value = 10f;

                vol.sharedProfile = profile;
                EditorUtility.SetDirty(profile);
            }
        }

        private static void EnsureURPAsset()
        {
            const string urpPath = "Assets/URP_Baranovichi.asset";
            const string renPath = "Assets/URP_Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, renPath);
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                urp.shadowDistance = 180f;
                urp.msaaSampleCount = 4;
                AssetDatabase.CreateAsset(urp, urpPath);
                AssetDatabase.SaveAssets();
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
        }

        private static void EnsureMaterialsFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
        }

        private static Material GetOrCreateLitMaterial(string matName, string diffPath, string norPath, Vector2 tiling, float smoothness, float bumpScale)
        {
            string path = $"Assets/Materials/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            if (diff != null) mat.mainTexture = diff;
            if (!string.IsNullOrEmpty(norPath))
            {
                var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
                if (nor != null)
                {
                    mat.SetTexture("_BumpMap", nor);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            mat.mainTextureScale = tiling;
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateWaterMaterial()
        {
            string path = "Assets/Materials/Mat_Water.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = new Color(0.08f, 0.34f, 0.52f, 0.88f);
            mat.SetFloat("_Smoothness", 0.94f);
            mat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
