#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BaranovichiGTA.Editor
{
    public static class CityEditorSetup
    {
        [MenuItem("GTA Belarus/Setup Baranovichi Scene")]
        public static void SetupScene()
        {
            var cityGo = GameObject.Find("BaranovichiCity") ?? new GameObject("BaranovichiCity");
            var loader = cityGo.GetComponent<BaranovichiCityLoader>() ?? cityGo.AddComponent<BaranovichiCityLoader>();

            // Создаём или находим URP-материалы с Poly Haven PBR текстурами
            EnsureMaterialsFolder();
            loader.groundMaterial = GetOrCreateLitMaterial("Mat_Grass", "Assets/Textures/grass_diff.jpg", "Assets/Textures/grass_nor.jpg", new Vector2(800, 800));
            loader.roadMaterial = GetOrCreateLitMaterial("Mat_Asphalt", "Assets/Textures/asphalt_diff.jpg", "Assets/Textures/asphalt_nor.jpg", Vector2.one);
            loader.buildingMaterial = GetOrCreateLitMaterial("Mat_Plaster", "Assets/Textures/plaster_diff.jpg", "Assets/Textures/plaster_nor.jpg", Vector2.one);
            loader.brickMaterial = GetOrCreateLitMaterial("Mat_Brick", "Assets/Textures/brick_diff.jpg", "Assets/Textures/brick_nor.jpg", Vector2.one);
            loader.roofMaterial = GetOrCreateLitMaterial("Mat_Roof", "Assets/Textures/roof_diff.jpg", "Assets/Textures/roof_nor.jpg", Vector2.one);
            loader.greenMaterial = loader.groundMaterial;
            loader.waterMaterial = GetOrCreateWaterMaterial();

            // Создаём игрока (Данил Мельник)
            var playerGo = GameObject.Find("DanilMelnik");
            if (playerGo == null)
            {
                playerGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                playerGo.name = "DanilMelnik";
                playerGo.transform.position = new Vector3(-104f, 1.2f, 20f);
                Object.DestroyImmediate(playerGo.GetComponent<Collider>());
                playerGo.AddComponent<CharacterController>();
                var ctrl = playerGo.AddComponent<DanilController>();
                if (Camera.main != null)
                {
                    Camera.main.transform.SetParent(playerGo.transform);
                    Camera.main.transform.localPosition = new Vector3(0f, 2.2f, -4.8f);
                    Camera.main.transform.LookAt(playerGo.transform.position + Vector3.up * 1.4f);
                    ctrl.cameraTransform = Camera.main.transform;
                }
            }

            EditorUtility.SetDirty(cityGo);
            Debug.Log("Сцена Барановичей настроена! Нажмите Play для генерации города.");
        }

        private static void EnsureMaterialsFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
        }

        private static Material GetOrCreateLitMaterial(string matName, string diffPath, string norPath, Vector2 tiling)
        {
            string path = $"Assets/Materials/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
                if (diff != null) mat.mainTexture = diff;
                if (!string.IsNullOrEmpty(norPath))
                {
                    var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
                    if (nor != null) mat.SetTexture("_BumpMap", nor);
                }
                mat.mainTextureScale = tiling;
                AssetDatabase.CreateAsset(mat, path);
            }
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
                mat.color = new Color(0.10f, 0.35f, 0.55f, 0.88f);
                mat.SetFloat("_Smoothness", 0.92f);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }
    }
}
#endif
