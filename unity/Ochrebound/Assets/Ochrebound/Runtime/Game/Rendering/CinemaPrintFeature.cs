using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.Rendering
{
    /// <summary>The print as a renderer feature on the 2D renderer: after URP's post-processing, game cameras only.</summary>
    public sealed class CinemaPrintFeature : ScriptableRendererFeature
    {
        public Shader PrintShader;

        Material mat; Texture2D grain; PrintPass pass;

        public override void Create()
        {
            pass = new PrintPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var cd = renderingData.cameraData;
            if (cd.cameraType != CameraType.Game || !cd.postProcessEnabled || PrintShader == null || !CinemaPrint.Active) return;
            if (mat == null) mat = CoreUtils.CreateEngineMaterial(PrintShader);
            if (grain == null) grain = CinemaPrint.MakeGrain();
            if (Application.isPlaying) CinemaPrint.Tick(Mathf.Min(Time.deltaTime, 0.05f));
            pass.Mat = mat; pass.Grain = grain;
            pass.requiresIntermediateTexture = true;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(mat); mat = null;
            if (grain != null) { CoreUtils.Destroy(grain); grain = null; }
        }

        sealed class PrintPass : ScriptableRenderPass
        {
            public Material Mat; public Texture2D Grain;
            static readonly int SrcTexel = Shader.PropertyToID("_PrintSrcTexel"), Screen = Shader.PropertyToID("_PrintScreen"),
                Key = Shader.PropertyToID("_PrintKey"), Params = Shader.PropertyToID("_PrintParams"), Tint = Shader.PropertyToID("_PrintTint"),
                GrainOffset = Shader.PropertyToID("_PrintGrainOffset"), DreadId = Shader.PropertyToID("_PrintDread"),
                Halo = Shader.PropertyToID("_PrintHalo"), GrainTex = Shader.PropertyToID("_PrintGrain"),
                BlitTex = Shader.PropertyToID("_BlitTexture"), BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");

            sealed class Data
            {
                public Material Mat; public int Pass; public TextureHandle Src, Halo; public Texture Grain;
                public Vector4 SrcTexel, Screen, Key, Params, Tint, GrainOffset, Dread;
                public readonly MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
            }

            void Add(RenderGraph rg, string name, int passIndex, TextureHandle src, Vector2Int srcSize, TextureHandle dst,
                     TextureHandle halo, in Vector4 screen, in Vector4 grainOffset, float dread, float air = 0f, float hWarm = 0f, float hClarity = 0f)
            {
                using (var b = rg.AddRasterRenderPass<Data>(name, out var d))
                {
                    d.Mat = Mat; d.Pass = passIndex; d.Src = src; d.Halo = halo; d.Grain = Grain;
                    d.SrcTexel = new Vector4(1f / srcSize.x, 1f / srcSize.y, srcSize.x, srcSize.y);
                    d.Screen = screen; d.GrainOffset = grainOffset; d.Dread = new Vector4(dread, air, hWarm, hClarity);
                    float nw = Application.isPlaying ? Ochrebound.Game.World.SceneLighting.Night : 0f;   // 0 by day: the print exactly as it was
                    d.Key = new Vector4(Mathf.Lerp(CinemaPrint.HalationFrom, CinemaPrint.NightHalationFrom, nw),
                                        Mathf.Lerp(CinemaPrint.HalationTo, CinemaPrint.NightHalationTo, nw), nw, 0);
                    d.Params = new Vector4(Mathf.Lerp(CinemaPrint.HalationStrength, CinemaPrint.NightHalationStrength, nw), CinemaPrint.PrintS, grainOffset.w, CinemaPrint.GrainColour);
                    d.Tint = CinemaPrint.HalationTint;
                    b.UseTexture(src, AccessFlags.Read);
                    if (halo.IsValid()) b.UseTexture(halo, AccessFlags.Read);
                    b.SetRenderAttachment(dst, 0, AccessFlags.Write);
                    b.AllowPassCulling(false);
                    b.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                    {
                        var m = d.Mpb; m.Clear();
                        m.SetTexture(BlitTex, (RTHandle)d.Src); m.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0));
                        m.SetVector(SrcTexel, d.SrcTexel); m.SetVector(Screen, d.Screen); m.SetVector(Key, d.Key);
                        m.SetVector(Params, d.Params); m.SetVector(Tint, d.Tint); m.SetVector(GrainOffset, d.GrainOffset);
                        m.SetVector(DreadId, d.Dread);
                        if (d.Halo.IsValid()) m.SetTexture(Halo, (RTHandle)d.Halo);
                        if (d.Grain != null) m.SetTexture(GrainTex, d.Grain);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, d.Mat, d.Pass, MeshTopology.Triangles, 3, 1, m);
                    });
                }
            }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                if (Mat == null || res.isActiveTargetBackBuffer || !res.activeColorTexture.IsValid()) return;
                var src = res.activeColorTexture;
                var desc = rg.GetTextureDesc(src);
                var td = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;     // the frame's real size (the desc may be scaled)
                int W = td.width, H = td.height;
                if (W < 8 || H < 8) return;

                var q = new TextureDesc(Mathf.Max(1, W / 4), Mathf.Max(1, H / 4))
                { format = GraphicsFormat.R8G8B8A8_SRGB, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, clearBuffer = false, name = "_PrintHaloA" };
                var qa = rg.CreateTexture(q); q.name = "_PrintHaloB"; var qb = rg.CreateTexture(q);
                var qs = new Vector2Int(q.width, q.height);

                bool still = (SettingsService.Current != null && SettingsService.Current.ReducedMotion) || CinemaPrint.Mode == Ochrebound.Core.Performance.PrintMode.StillGrain;
                float t = Application.isPlaying ? Ochrebound.Game.World.LiveClock.Time : 0f;
                int step = still ? 0 : Mathf.FloorToInt(t * CinemaPrint.GrainRate);
                uint h = (uint)step * 747796405u + 2891336453u; h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                var grainOffset = new Vector4(h & 255u, (h >> 8) & 255u, CinemaPrint.GrainFloor, CinemaPrint.GrainAmp * (still ? 0.5f : 1f));
                var screen = new Vector4(W, H, 1f / Mathf.Max(1f, H / 1080f), W / (float)H);

                Add(rg, "Print halation (key)", 0, src, new Vector2Int(W, H), qa, TextureHandle.nullHandle, screen, grainOffset, 0f);
                Add(rg, "Print halation (across)", 1, qa, qs, qb, TextureHandle.nullHandle, screen, grainOffset, 0f);
                Add(rg, "Print halation (down)", 2, qb, qs, qa, TextureHandle.nullHandle, screen, grainOffset, 0f);

                var outDesc = desc; outDesc.name = "_CinemaPrint"; outDesc.clearBuffer = false;
                // The scene has already resolved its coverage into src. Our full-screen
                // triangle writes the same colour to every sample, with no geometry after
                // it. Keep the camera MSAA, skip a second multisampled colour store/resolve.
                outDesc.msaaSamples = MSAASamples.None;
                outDesc.bindTextureMS = false;
                var dst = rg.CreateTexture(outDesc);
                var cam = frameData.Get<UniversalCameraData>().camera;
                float air = cam != null ? CinemaPrint.AirWarmth(cam.transform.position.x) : 0f;
                var sl = Ochrebound.Game.World.SceneLighting.Instance;
                float hWarm = Application.isPlaying && sl != null ? sl.PrintWarmShift : 0f;
                float hClarity = Application.isPlaying && sl != null ? sl.PrintAirShift : 0f;
                Add(rg, "Cinema print", 3, src, new Vector2Int(W, H), dst, qa, screen, grainOffset, Application.isPlaying ? CinemaPrint.Dread : Mathf.Clamp01(CinemaPrint.StillDread), air, hWarm, hClarity);
                res.cameraColor = dst;
            }
        }
    }
}
