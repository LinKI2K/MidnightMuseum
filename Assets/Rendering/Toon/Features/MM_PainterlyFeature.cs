using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MidnightMuseum.Rendering
{
    /// <summary>
    /// 夜馆 NPR 全屏后处理：Kuwahara -> 软二分色块/阴影偏色 -> Depth(+Normal) 描边。
    /// 架构修正版：缓存 RTHandle（仅分辨率变化时重分配）、Low 档可关闭 Normal 请求、
    /// 不依赖 URP Asset 的 Opaque Texture（用 Blitter 的 _BlitTexture）。
    /// </summary>
    public class MM_PainterlyFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Material material;
            public bool kuwahara = true;
            public bool posterize = true;
            public bool outline = true;
            public bool useNormals = true;
            public RenderPassEvent evt = RenderPassEvent.BeforeRenderingPostProcessing;

            [Range(0.5f, 4f)] public float lineThickness = 1.8f;
            [Range(10f, 100f)] public float depthFalloff = 45f;
            [Range(0.002f, 0.1f)] public float depthThreshold = 0.08f;
            [Range(0.2f, 4.0f)] public float normalThreshold = 1.4f;
            public Color lineColor = new Color(0.165f, 0.137f, 0.125f, 0.85f);

            [Range(1, 3)] public int kuwaharaRadius = 1;
            [Range(2, 16)] public float posterizeLevels = 8f;
            [Range(0, 0.5f)] public float posterizeAmount = 0.25f;
            public Color shadowTint = new Color(0.141f, 0.196f, 0.290f, 1f);
            [Range(0, 0.5f)] public float shadowTintAmount = 0.2f;
        }

        public Settings settings = new Settings();
        private PainterlyPass _pass;

        public override void Create()
        {
            _pass = new PainterlyPass(settings) { renderPassEvent = settings.evt };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (settings.material == null) return;
            CameraType type = data.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;

            var input = ScriptableRenderPassInput.Color;
            if (settings.outline)
            {
                input |= ScriptableRenderPassInput.Depth;
                if (settings.useNormals) input |= ScriptableRenderPassInput.Normal;
            }
            _pass.ConfigureInput(input);
            _pass.renderPassEvent = settings.evt;
            _pass.settings = settings;
            renderer.EnqueuePass(_pass);
        }

        private class PainterlyPass : ScriptableRenderPass
        {
            public Settings settings;
            private RTHandle _a, _b;
            private int _width, _height;

            public PainterlyPass(Settings s) { settings = s; }

            private void EnsureTargets(RenderingData data)
            {
                var desc = data.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                if (_a != null && _b != null && _width == desc.width && _height == desc.height) return;

                _a?.Release();
                _b?.Release();
                _width = desc.width;
                _height = desc.height;
                _a = RTHandles.Alloc(desc, name: "_PainterlyA");
                _b = RTHandles.Alloc(desc, name: "_PainterlyB");
            }

            private void ApplySettings()
            {
                Material m = settings.material;
                float resScale = Mathf.Clamp(Screen.height / 1080f, 0.5f, 2f);
                m.SetFloat("_LineThickness", settings.lineThickness * resScale);
                m.SetFloat("_DepthFalloff", settings.depthFalloff);
                m.SetFloat("_DepthThreshold", settings.depthThreshold);
                m.SetFloat("_NormalThreshold", settings.normalThreshold);
                m.SetFloat("_UseNormals", settings.useNormals ? 1f : 0f);
                m.SetColor("_LineColor", settings.lineColor);
                m.SetFloat("_KuwaharaRadius", settings.kuwaharaRadius);
                m.SetFloat("_PosterizeLevels", settings.posterizeLevels);
                m.SetFloat("_PosterizeAmount", settings.posterizeAmount);
                m.SetColor("_ShadowTint", settings.shadowTint);
                m.SetFloat("_ShadowTintAmount", settings.shadowTintAmount);
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData data)
            {
                if (settings.material == null) return;
                EnsureTargets(data);
                ApplySettings();

                CommandBuffer cmd = CommandBufferPool.Get("MM_Painterly");
                RTHandle src = data.cameraData.renderer.cameraColorTargetHandle;
                RTHandle cur = src;

                int w = src.rt != null ? src.rt.width : _width;
                int h = src.rt != null ? src.rt.height : _height;
                w = Mathf.Max(w, 1);
                h = Mathf.Max(h, 1);
                settings.material.SetVector("_MM_TexelSize", new Vector4(1f / w, 1f / h, w, h));

                if (settings.kuwahara)
                {
                    Blitter.BlitCameraTexture(cmd, cur, _a, settings.material, 0);
                    cur = _a;
                }
                if (settings.posterize)
                {
                    Blitter.BlitCameraTexture(cmd, cur, _b, settings.material, 1);
                    cur = _b;
                }
                if (settings.outline)
                {
                    RTHandle dst = ReferenceEquals(cur, _a) ? _b : _a;
                    Blitter.BlitCameraTexture(cmd, cur, dst, settings.material, 2);
                    cur = dst;
                }
                if (!ReferenceEquals(cur, src))
                    Blitter.BlitCameraTexture(cmd, cur, src);

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
