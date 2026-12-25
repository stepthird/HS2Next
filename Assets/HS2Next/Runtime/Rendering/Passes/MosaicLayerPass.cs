// The opacity of a character's blended layers over its mosaic members (the 73f section: the wide
// mosaic follows what is visible; the owner's decision of 2026-11-11). Enqueued by MosaicWideFeature at AfterRenderingTransparents for a
// camera whose wide pass runs, only when a group has blended renderers of its own character over its members' screen rectangle. Each
// such renderer is drawn again with its own forward passes, inside that rectangle (scissor), against the camera's depth (read only:
// the members are in it, so only the layers in front of them pass), once over a target cleared to black and once over one cleared to
// white; then pass 17 of HS2Next/Hidden/HS2MosaicWide writes the opacity 1 - max(white - black) per pixel (whatever the layers' shaders
// compute as their alpha, layers multiplied). MosaicWidePass drops a member pixel from the seeds of method (b) where the opacity is at
// least Theta. Method (a) does not read it. Another character's or an item's layer is not counted (more cover, never less); a camera
// whose depth cannot be attached here (a multisampled one without a single-sample depth texture) gets no layer data (more cover).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HS2Next
{
    /// <summary>The layer opacity of the frame (MosaicLayerPass -> MosaicWidePass).</summary>
    public sealed class MosaicLayerData : ContextItem
    {
        public TextureHandle Opacity;
        public bool Valid;
        public override void Reset() { Opacity = TextureHandle.nullHandle; Valid = false; }
    }

    public sealed class MosaicLayerPass : ScriptableRenderPass
    {
        /// <summary>A member pixel under layers at least this opaque seeds no wide block (the lead's ruling, 73f D2).</summary>
        public const float Theta = 0.75f;
        public const int PassLayer = 17;

        static readonly ShaderTagId LightMode = new ShaderTagId("LightMode");
        static readonly ShaderTagId[] Drawn = { new ShaderTagId("UniversalForward"), new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalForwardOnly") };
        static readonly int LayerBId = Shader.PropertyToID("_HS2MWLayerB");
        static readonly int LayerWId = Shader.PropertyToID("_HS2MWLayerW");
        static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");

        readonly Material material;
        readonly List<(Renderer r, Material m, int sub, int pass, int rect)> draws = new List<(Renderer, Material, int, int, int)>();
        readonly List<Rect> rects = new List<Rect>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly List<Material> mats = new List<Material>();

        /// <summary>Draws (renderer, submesh, pass) of the last recorded frame per colour, and whether it recorded (tests).</summary>
        public int LastDraws { get; private set; }
        public bool LastRecorded { get; private set; }

        /// <summary>The scissor rectangle of a group's layer draws (render-target pixels, y from the bottom): the anchor +/- (0.55 D + 4) px,
        /// floored / ceiled and clamped to the target; false when nothing is left.</summary>
        public static bool Rectangle(Vector2 anchor, float diameter, int width, int height, out Rect r)
        {
            float half = 0.5f * diameter * 1.1f + 4f;
            float x0 = Mathf.Clamp(Mathf.Floor(anchor.x - half), 0, width), x1 = Mathf.Clamp(Mathf.Ceil(anchor.x + half), 0, width);
            float y0 = Mathf.Clamp(Mathf.Floor(anchor.y - half), 0, height), y1 = Mathf.Clamp(Mathf.Ceil(anchor.y + half), 0, height);
            r = new Rect(x0, y0, Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
            return x1 > x0 && y1 > y0;
        }

        public MosaicLayerPass(Material material)
        {
            this.material = material;
            profilingSampler = new ProfilingSampler("HS2 Mosaic Layers");
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        /// <summary>The frame's layer draws (false: no group has a blended layer over its members: nothing to enqueue).</summary>
        public bool Setup(List<MosaicWideGroup> groups, int width, int height)
        {
            draws.Clear();
            rects.Clear();
            foreach (var g in groups)
            {
                if (g.Layers == null || g.Layers.Count == 0) continue;
                if (!Rectangle(g.Anchor, g.Diameter, width, height, out var rect)) continue;
                int ri = rects.Count;
                int before = draws.Count;
                foreach (var r in g.Layers)
                {
                    if (!r) continue;
                    int subs = SubMeshes(r);
                    mats.Clear();
                    r.GetSharedMaterials(mats);
                    for (int k = 0; k < mats.Count; k++)
                    {
                        var m = mats[k];
                        if (!m || !m.shader) continue;
                        int sub = Mathf.Min(k, subs - 1);
                        for (int p = 0; p < m.passCount; p++)
                        {
                            var tag = m.shader.FindPassTagValue(p, LightMode);
                            string tagName = tag.name;
                            bool drawn = string.IsNullOrEmpty(tagName);
                            foreach (var d in Drawn) drawn |= tag == d;
                            if (!drawn || (!string.IsNullOrEmpty(tagName) && !m.GetShaderPassEnabled(tagName))) continue;
                            draws.Add((r, m, sub, p, ri));
                        }
                    }
                }
                if (draws.Count > before) rects.Add(rect);
            }
            return draws.Count > 0;
        }

        static int SubMeshes(Renderer r)
        {
            Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            return m ? Mathf.Max(1, m.subMeshCount) : 1;
        }

        static bool DepthFits(RenderGraph rg, TextureHandle cand, int w, int h)
        {
            if (!cand.IsValid()) return false;
            var d = rg.GetTextureDesc(cand);
            return d.width == w && d.height == h && (int)d.msaaSamples <= 1 && GraphicsFormatUtility.IsDepthFormat(d.format);
        }

        sealed class LayerData
        {
            internal readonly List<(Renderer r, Material m, int sub, int pass, int rect)> draws = new List<(Renderer, Material, int, int, int)>();
            internal readonly List<Rect> rects = new List<Rect>();
        }

        sealed class ResolveData
        {
            internal Material material;
            internal MaterialPropertyBlock block;
            internal TextureHandle black, white;
        }

        static TextureDesc Desc(int w, int h, GraphicsFormat f, string name, Color clear) => new TextureDesc(Mathf.Max(1, w), Mathf.Max(1, h))
        {
            format = f, name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, clearBuffer = true, clearColor = clear,
        };

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            LastRecorded = false;
            LastDraws = 0;
            if (!material || draws.Count == 0) return;
            var resources = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer) return;
            int w = Mathf.Max(1, cameraData.cameraTargetDescriptor.width), h = Mathf.Max(1, cameraData.cameraTargetDescriptor.height);
            // the depth the members are in, single-sampled and of the target's size
            TextureHandle depth = TextureHandle.nullHandle;
            if (DepthFits(renderGraph, resources.activeDepthTexture, w, h)) depth = resources.activeDepthTexture;
            else if (DepthFits(renderGraph, resources.cameraDepthTexture, w, h)) depth = resources.cameraDepthTexture;
            if (!depth.IsValid()) return;
            var black = renderGraph.CreateTexture(Desc(w, h, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicLayerB", Color.clear));
            var white = renderGraph.CreateTexture(Desc(w, h, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicLayerW", Color.white));
            for (int t = 0; t < 2; t++)
                using (var builder = renderGraph.AddRasterRenderPass<LayerData>("HS2 Mosaic Layers", out var data, profilingSampler))
                {
                    data.draws.Clear(); data.draws.AddRange(draws);
                    data.rects.Clear(); data.rects.AddRange(rects);
                    builder.SetRenderAttachment(t == 0 ? black : white, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (LayerData d, RasterGraphContext ctx) =>
                    {
                        for (int ri = 0; ri < d.rects.Count; ri++)
                        {
                            ctx.cmd.EnableScissorRect(d.rects[ri]);
                            foreach (var (r, m, sub, pass, rect) in d.draws)
                                if (rect == ri && r) ctx.cmd.DrawRenderer(r, m, sub, pass);
                        }
                        ctx.cmd.DisableScissorRect();
                    });
                }
            var opacity = renderGraph.CreateTexture(Desc(w, h, GraphicsFormat.R8_UNorm, "_HS2MosaicLayerOpacity", Color.clear));
            using (var builder = renderGraph.AddRasterRenderPass<ResolveData>("HS2 Mosaic Layer Opacity", out var data, profilingSampler))
            {
                data.material = material; data.block = block; data.black = black; data.white = white;
                builder.UseTexture(black, AccessFlags.Read);
                builder.UseTexture(white, AccessFlags.Read);
                builder.SetRenderAttachment(opacity, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (ResolveData d, RasterGraphContext ctx) =>
                {
                    d.block.Clear();
                    d.block.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                    d.block.SetTexture(LayerBId, (Texture)d.black);
                    d.block.SetTexture(LayerWId, (Texture)d.white);
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, PassLayer, MeshTopology.Triangles, 3, 1, d.block);
                });
            }
            var item = frameData.GetOrCreate<MosaicLayerData>();
            item.Opacity = opacity;
            item.Valid = true;
            LastRecorded = true;
            LastDraws = draws.Count;
        }
    }
}
