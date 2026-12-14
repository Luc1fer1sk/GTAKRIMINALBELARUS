using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BaranovichiGTA.Editor
{
    [InitializeOnLoad]
    public static class URPGraphicsSetup
    {
        static URPGraphicsSetup()
        {
            EditorApplication.delayCall += EnsureSSAOAndShadows;
        }

        [MenuItem("GTA Belarus/Enable URP SSAO & Shadows")]
        public static void EnsureSSAOAndShadows()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/URP_Renderer.asset");
            if (rendererData != null)
            {
                bool hasSSAO = false;
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                    {
                        hasSSAO = true;
                        break;
                    }
                }

                if (!hasSSAO)
                {
                    var ssaoType = Type.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion, Unity.RenderPipelines.Universal.Runtime");
                    if (ssaoType != null)
                    {
                        var ssao = ScriptableObject.CreateInstance(ssaoType) as ScriptableRendererFeature;
                        if (ssao != null)
                        {
                            ssao.name = "ScreenSpaceAmbientOcclusion";
                            AssetDatabase.AddObjectToAsset(ssao, rendererData);
                            rendererData.rendererFeatures.Add(ssao);
                            rendererData.SetDirty();
                            EditorUtility.SetDirty(rendererData);
                            AssetDatabase.SaveAssets();
                        }
                    }
                }
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/URP_Baranovichi.asset");
            if (urpAsset != null)
            {
                bool changed = false;
                if (urpAsset.shadowDistance < 180f) { urpAsset.shadowDistance = 200f; changed = true; }
                if (urpAsset.shadowCascadeCount < 4) { urpAsset.shadowCascadeCount = 4; changed = true; }
                if (changed)
                {
                    EditorUtility.SetDirty(urpAsset);
                    AssetDatabase.SaveAssets();
                }
            }
        }
    }
}
