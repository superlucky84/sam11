using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Sam11.View
{
    /// <summary>화면의 화풍</summary>
    public enum Look { Real, Tinted, Ink }

    /// <summary>다 그린 화면을 붓과 먹으로 덧그린다 (RQ-39, DC-49). 사실적인 화풍이면 아무 일도 하지 않는다.</summary>
    public sealed class Brushwork : IDisposable
    {
        private const string Key = "sam11.look";
        private static readonly string[] Names = { "사실", "담채", "수묵" };

        private sealed class Pass : ScriptableRenderPass
        {
            private sealed class Data
            {
                public TextureHandle Source;
                public Material Material;
            }

            private static readonly int Dabs = Shader.PropertyToID("_InkDabs");
            private readonly Material _material;

            public Pass(Material material)
            {
                _material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = graph.GetTextureDesc(source);
                desc.name = "_InkColor";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                TextureHandle target = graph.CreateTexture(desc);
                // 붓 자국은 세로 900점이면 넉넉하다.
                float scale = Mathf.Clamp(900f / desc.height, .5f, 1);
                desc.name = "_InkDabs";
                desc.width = Mathf.CeilToInt(desc.width * scale);
                desc.height = Mathf.CeilToInt(desc.height * scale);
                desc.format = GraphicsFormat.R8G8B8A8_UNorm;
                TextureHandle dabs = graph.CreateTexture(desc);
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("붓 자국", out Data data))
                {
                    data.Source = source;
                    data.Material = _material;
                    builder.UseTexture(source);
                    builder.UseTexture(resources.cameraDepthTexture);
                    builder.SetRenderAttachment(dabs, 0);
                    builder.SetGlobalTextureAfterPass(dabs, Dabs);
                    builder.SetRenderFunc((Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, 0));
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("수묵", out Data data))
                {
                    data.Source = source;
                    data.Material = _material;
                    builder.UseTexture(source);
                    builder.UseTexture(dabs);
                    builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseTexture(resources.cameraNormalsTexture);
                    builder.SetRenderAttachment(target, 0);
                    builder.SetRenderFunc((Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1, 1, 0, 0), d.Material, 1));
                }
                resources.cameraColor = target;
            }
        }

        private readonly Camera _camera;
        private readonly Material _material = Art.Load("Ink");
        private readonly Pass _pass;

        /// <summary>처음에는 담채다 (DC-49).</summary>
        public Look Look { get; private set; } = Look.Tinted;
        public string Name => Names[(int)Look];

        public Brushwork(Camera camera)
        {
            _camera = camera;
            _pass = new Pass(_material);
            if (CommandDesk.Remember) Look = (Look)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)Look.Tinted), 0, Names.Length - 1);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        /// <summary>사실, 담채, 수묵을 차례로 바꾼다.</summary>
        public void Next()
        {
            Look = (Look)(((int)Look + 1) % Names.Length);
            if (CommandDesk.Remember) PlayerPrefs.SetInt(Key, (int)Look);
        }

        /// <summary>전국 지도를 볼수록 산줄기 같은 큰 윤곽을 살린다.</summary>
        public void Follow(float distance)
        {
            if (Look == Look.Real) return;
            // 전국 지도에서는 나라마다 색이 달라야 하므로 수묵에서도 색을 더 남긴다.
            bool tinted = Look == Look.Tinted;
            float wide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(500, 2200, distance));
            _material.SetFloat("_Chroma", tinted ? Mathf.Lerp(.95f, .9f, wide) : Mathf.Lerp(.25f, .5f, wide));
            // 담채는 밝기를 덜 올리고 먼 곳도 덜 지워 맑게 한다. 여백은 수묵의 몫이다 (DC-49).
            _material.SetVector("_Tone", tinted ? new Vector3(.05f, .76f, .88f) : new Vector3(.09f, .64f, .76f));
            _material.SetFloat("_Mist", tinted ? .5f : .78f);
            _material.SetFloat("_Reach", distance);
            _material.SetFloat("_Wide", wide);
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (Look != Look.Real && camera == _camera) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            CoreUtils.Destroy(_material);
        }
    }
}
