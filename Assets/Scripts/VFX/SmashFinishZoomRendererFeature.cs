using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Perretes.VFX
{
    /// <summary>
    /// Estado global ligero (0 GC) leido por SmashFinishZoomRendererFeature durante un Special Zoom / Finish Zoom.
    /// Cuando Intensity == 0, el RenderPass hace early-out instantaneo con coste 0 en GPU/CPU.
    /// </summary>
    public static class SmashFinishZoomState
    {
        public static float Intensity;
        public static Vector2 FocusViewport = new Vector2(0.5f, 0.5f);
        public static bool IsLethalRedZoom = true;
    }

    /// <summary>
    /// ScriptableRendererFeature nativo de Unity 6 / URP 17 (Render Graph API) para el efecto
    /// de pantalla completa "Special Zoom / Finish Zoom" de Super Smash Bros. Ultimate.
    /// </summary>
    public class SmashFinishZoomRendererFeature : ScriptableRendererFeature
    {
        public Material FinishZoomMaterial;
        public RenderPassEvent InjectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        private SmashFinishZoomRenderPass pass;
        private Material runtimeFallbackMaterial;

        public override void Create()
        {
            pass = new SmashFinishZoomRenderPass
            {
                renderPassEvent = InjectionPoint
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (SmashFinishZoomState.Intensity <= 0.001f)
                return;

            if (renderingData.cameraData.cameraType != CameraType.Game)
                return;

            Material matToUse = FinishZoomMaterial;
            if (matToUse == null)
            {
                matToUse = Resources.Load<Material>("SmashVFX/Mat_SmashFinishZoomFS");
            }
            if (matToUse == null)
            {
                if (runtimeFallbackMaterial == null)
                {
                    Shader sh = Shader.Find("Perretes/SmashFinishZoomFS");
                    if (sh != null) runtimeFallbackMaterial = CoreUtils.CreateEngineMaterial(sh);
                }
                matToUse = runtimeFallbackMaterial;
            }

            if (matToUse == null) return;

            pass.Setup(
                matToUse,
                SmashFinishZoomState.Intensity,
                SmashFinishZoomState.FocusViewport,
                SmashFinishZoomState.IsLethalRedZoom
            );
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            if (runtimeFallbackMaterial != null)
            {
                CoreUtils.Destroy(runtimeFallbackMaterial);
                runtimeFallbackMaterial = null;
            }
        }

        private class SmashFinishZoomRenderPass : ScriptableRenderPass
        {
            private static readonly int PropZoomIntensity = Shader.PropertyToID("_ZoomIntensity");
            private static readonly int PropFocusViewport = Shader.PropertyToID("_FocusViewport");
            private static readonly int PropLeftColor = Shader.PropertyToID("_LeftColor");
            private static readonly int PropRightColor = Shader.PropertyToID("_RightColor");

            private Material material;
            private float zoomIntensity;
            private Vector2 focusViewport;
            private bool lethalRedMode;

            public void Setup(Material mat, float intensity, Vector2 viewportPos, bool isLethalRed)
            {
                material = mat;
                zoomIntensity = intensity;
                focusViewport = viewportPos;
                lethalRedMode = isLethalRed;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null || zoomIntensity <= 0.001f)
                    return;

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                    return;

                TextureHandle activeColor = resourceData.activeColorTexture;
                if (!activeColor.IsValid())
                    return;

                // Actualizar propiedades del material de este frame
                material.SetFloat(PropZoomIntensity, zoomIntensity);
                material.SetVector(PropFocusViewport, new Vector4(focusViewport.x, focusViewport.y, 0f, 0f));
                if (lethalRedMode)
                {
                    material.SetColor(PropLeftColor, new Color(0.04f, 0.78f, 1.00f, 1f));
                    material.SetColor(PropRightColor, new Color(1.00f, 0.10f, 0.26f, 1f));
                }
                else
                {
                    material.SetColor(PropLeftColor, new Color(0.04f, 0.85f, 1.00f, 1f));
                    material.SetColor(PropRightColor, new Color(0.18f, 0.45f, 1.00f, 1f));
                }

                // Derivar descriptor directamente del recurso activo del RenderGraph (regla oficial URP 17)
                TextureDesc tempDesc = activeColor.GetDescriptor(renderGraph);
                tempDesc.name = "_SmashFinishZoomBuffer";
                tempDesc.depthBufferBits = 0;
                tempDesc.msaaSamples = MSAASamples.None;

                TextureHandle tempCopy = renderGraph.CreateTexture(tempDesc);

                // Copia fuente -> tempCopy y aplica shader tempCopy -> activeColor usando la utilidad nativa de URP 17
                renderGraph.AddBlitPass(activeColor, tempCopy, Vector2.one, Vector2.zero, passName: "SmashFinishZoom_CopyColor");

                var blitParams = new RenderGraphUtils.BlitMaterialParameters(tempCopy, activeColor, material, 0);
                renderGraph.AddBlitPass(blitParams, passName: "SmashFinishZoom_Composite");
            }
        }
    }
}
