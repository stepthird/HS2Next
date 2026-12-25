// The render-graph passes of MosaicWideFeature (method (b); package R of 5.M), drawn with
// HS2Next/Hidden/HS2MosaicWide (see the shader's header for what each pass computes):
//   mask       the groups' drawn members (DrawRenderer, every submesh) into an RGBA8 mask, group g in channel g, with the
//              view-projection URP's camera setup gives the frame's draws (cmd.SetViewProjectionMatrices with the camera data's
//              view and projection matrices, jitter included; UNITY_MATRIX_VP in the shader) and the member's depth placement,
//              depth-tested LEqual against the camera's depth buffer: the mask holds exactly the member pixels that won the depth
//              test in the frame (none under clothes); a multisampled camera compares with the depth texture instead (tight tolerance);
//              Seeds (the 73f section of the spec, the owner's decision of 2026-11-11: the wide mosaic follows what is visible): the 3D
//              members go into the mask, the members on the body's surface (o_mnpa, o_mnpb) into a second one (0.5 on every pixel of the
//              member, no depth test; 1 on a visible pixel; blended by max); a visible pixel under the character's blended layers at least
//              MosaicLayerPass.Theta opaque (MosaicLayerPass, the frame's MosaicLayerData) is not written;
//   quarter    the mask and the surface members' full mask reduced 4 x 4 by max;
//   per group  occupancy (a block holding a 3D member, or whose visible surface-member pixels are at least SeedK of its
//              surface-member pixels), dilation (two blocks) and the block means at block resolution;
//   composite  the camera colour with every covered block replaced by its mean (largest block first); the result becomes the
//              camera colour.
// Every full-screen draw carries its own MaterialPropertyBlock (recorded with the draw).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HS2Next
{
    public sealed class MosaicWidePass : ScriptableRenderPass
    {
        public const int PassMask = 0, PassQuarter = 4, PassOccupancy = 5, PassDilate = 6, PassMean = 7, PassComposite = 8, PassMaskDepth = 9, PassFoot = 13;
        /// <summary>A block of a surface member seeds the wide mosaic when its visible pixels are at least this share of the member's
        /// pixels in it (the lead's ruling, 73f D3); a 3D member's block seeds with one visible pixel.</summary>
        public const float SeedK = 0.25f;

        /// <summary>The last recorded frame tested the mask against the camera's depth buffer (false: the depth texture).</summary>
        public bool LastMaskByDepthBuffer { get; private set; }

#if UNITY_EDITOR
        static readonly int MatrixVPId = Shader.PropertyToID("unity_MatrixVP");
#endif
        static readonly int ViewId = Shader.PropertyToID("_HS2MWView");
        static readonly int DepthId = Shader.PropertyToID("_HS2MWDepth");
        static readonly int SizeId = Shader.PropertyToID("_HS2MWSize");
        static readonly int DepthParamsId = Shader.PropertyToID("_HS2MWDepthParams");
        static readonly int MaskId = Shader.PropertyToID("_HS2MWMask");
        static readonly int QuarterId = Shader.PropertyToID("_HS2MWQuarter");
        static readonly int OccId = Shader.PropertyToID("_HS2MWOcc");
        static readonly int GroupId = Shader.PropertyToID("_HS2MWGroup");
        static readonly int GridId = Shader.PropertyToID("_HS2MWGrid");
        static readonly int CountId = Shader.PropertyToID("_HS2MWCount");
        static readonly int DebugId = Shader.PropertyToID("_HS2MWDebug");
        static readonly int BlitTextureId = Shader.PropertyToID("_BlitTexture");
        static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        static readonly int MaskSId = Shader.PropertyToID("_HS2MWMaskS");
        static readonly int QuarterFId = Shader.PropertyToID("_HS2MWQuarterF");
        static readonly int LayerId = Shader.PropertyToID("_HS2MWLayer");
        static readonly int SeedKId = Shader.PropertyToID("_HS2MWSeedK");
        static readonly int ThetaId = Shader.PropertyToID("_HS2MWLayerTheta");
        static readonly int[] DilIds = { Shader.PropertyToID("_HS2MWDil0"), Shader.PropertyToID("_HS2MWDil1"), Shader.PropertyToID("_HS2MWDil2"), Shader.PropertyToID("_HS2MWDil3") };
        static readonly int[] MeanIds = { Shader.PropertyToID("_HS2MWMean0"), Shader.PropertyToID("_HS2MWMean1"), Shader.PropertyToID("_HS2MWMean2"), Shader.PropertyToID("_HS2MWMean3") };
        static readonly int[] GroupIds = { Shader.PropertyToID("_HS2MWGroup0"), Shader.PropertyToID("_HS2MWGroup1"), Shader.PropertyToID("_HS2MWGroup2"), Shader.PropertyToID("_HS2MWGroup3") };
        static readonly int[] GridIds = { Shader.PropertyToID("_HS2MWGrid0"), Shader.PropertyToID("_HS2MWGrid1"), Shader.PropertyToID("_HS2MWGrid2"), Shader.PropertyToID("_HS2MWGrid3") };
        static readonly string[] OccNames = { "_HS2MosaicWideOcc0", "_HS2MosaicWideOcc1", "_HS2MosaicWideOcc2", "_HS2MosaicWideOcc3" };
        static readonly string[] DilNames = { "_HS2MosaicWideDil0", "_HS2MosaicWideDil1", "_HS2MosaicWideDil2", "_HS2MosaicWideDil3" };
        static readonly string[] MeanNames = { "_HS2MosaicWideMean0", "_HS2MosaicWideMean1", "_HS2MosaicWideMean2", "_HS2MosaicWideMean3" };

        readonly Material material;
        readonly List<MosaicWideGroup> groups = new List<MosaicWideGroup>();
        Matrix4x4 view, proj;
#if UNITY_EDITOR
        Matrix4x4 viewProj;
#endif
        Vector4 depthParams;
        bool debug;
        // per group of the recorded frame (an entry past the groups reads as a fresh array would)
        readonly TextureHandle[] dilH = new TextureHandle[4], meanH = new TextureHandle[4];
        readonly Vector4[] gridsF = new Vector4[4], gvecF = new Vector4[4];

        /// <summary>The last recorded frame read the blended layers' opacity (MosaicLayerPass ran for it).</summary>
        public bool LastLayers { get; private set; }

        /// <summary>What RecordRenderGraph did with an enqueued pass, in the order of its returns (tests: the change of the counts over one
        /// capture says whether its renders recorded the pass or returned before drawing).</summary>
        public enum Record { Recorded, NoMaterialOrGroups, BackBuffer, InvalidTarget }
        static readonly int[] recordCounts = new int[4];
        /// <summary>Calls of RecordRenderGraph that ended with <paramref name="r"/> since start (tests).</summary>
        public static int RecordCount(Record r) => recordCounts[(int)r];
        /// <summary>The last recorded frame (tests): its camera, its size, the quarter pass's scissor (quarter texels, y from the bottom),
        /// the visible-pixel draws (submeshes of the 3D and surface members) and the surface members' every-pixel draws.</summary>
        public Camera LastCamera { get; private set; }
        public Vector2Int LastSize { get; private set; }
        public Rect LastQuarterRect { get; private set; }
        public int LastVisibleDraws { get; private set; }
        public int LastFootDraws { get; private set; }
#if UNITY_EDITOR
        /// <summary>Editor tests only (not in a build): while set, every recorded frame also copies its two member masks and the blended
        /// layers' opacity into DiagMask, DiagMaskS and DiagLayer (the image is not changed; DiagLayer is not written when no layer
        /// opacity was read), and draws the members once more into DiagMembers; DiagCopies counts those frames.</summary>
        public static bool DiagnosticCopy;
        public static int DiagCopies { get; private set; }
        public static bool DiagLayerCopied { get; private set; }
        static RTHandle diagMask, diagMaskS, diagLayer;
        public static RenderTexture DiagMask => diagMask?.rt;
        public static RenderTexture DiagMaskS => diagMaskS?.rt;
        public static RenderTexture DiagLayer => diagLayer?.rt;
        static RTHandle diagMembers;
        /// <summary>While DiagnosticCopy is set: every drawn member of the recorded frame's groups (3D and surface alike), drawn once more
        /// into a cleared RGBA8 target of the frame's size (copied here; group g in channel g): 0.5 on every pixel of the member (the
        /// foot passes, ZTest Always) and 1 on a pixel that passes the mask's depth test (the mask passes, the same depth source as the
        /// frame's masks) with no layer opacity read (_HS2MWLayer black); null when the frame drew no member.</summary>
        public static RenderTexture DiagMembers => diagMembers?.rt;
        public static bool DiagMembersCopied { get; private set; }
        /// <summary>Editor tests only (not in a build): while set, the member masks (and the diagnostic members) are drawn with
        /// unity_MatrixVP set to GL.GetGPUProjectionMatrix(projection, true) * view formed as a managed Matrix4x4 product in C#
        /// instead of the one cmd.SetViewProjectionMatrices forms natively; the camera's matrices are set again after the draws.</summary>
        public static bool DiagnosticManagedMatrix;
        /// <summary>The last recorded frame's view matrix and projection (the inputs of the mask's cmd.SetViewProjectionMatrices) and
        /// the managed product GL.GetGPUProjectionMatrix(projection, true) * view (set in the Editor only).</summary>
        public static Matrix4x4 LastView { get; private set; }
        public static Matrix4x4 LastProjection { get; private set; }
        public static Matrix4x4 LastManagedViewProj { get; private set; }

        sealed class DiagCopyData { internal TextureHandle source; }

        // the copy target of the source's size and format (made again when either changes)
        static RTHandle DiagTarget(ref RTHandle h, TextureDesc d, string name)
        {
            var rt = h?.rt;
            if (rt && rt.width == d.width && rt.height == d.height && rt.graphicsFormat == d.format) return h;
            if (h != null) { RTHandles.Release(h); h = null; }
            if (rt) { rt.Release(); Object.DestroyImmediate(rt); }
            var nrt = new RenderTexture(new RenderTextureDescriptor(d.width, d.height, d.format, 0)) { name = name, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            nrt.Create();
            h = RTHandles.Alloc(nrt);
            return h;
        }

        static void DiagCopy(RenderGraph rg, TextureHandle source, ref RTHandle h, string name)
        {
            var target = rg.ImportTexture(DiagTarget(ref h, rg.GetTextureDesc(source), name));
            using (var b = rg.AddRasterRenderPass<DiagCopyData>("HS2 Mosaic Wide Diagnostic Copy", out var d))
            {
                d.source = source;
                b.UseTexture(source, AccessFlags.Read);
                b.SetRenderAttachment(target, 0, AccessFlags.Write);
                b.AllowPassCulling(false);
                b.SetRenderFunc(static (DiagCopyData data, RasterGraphContext ctx) => Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), 0f, false));
            }
        }
#endif

        /// <summary>The groups of the last recorded frame.</summary>
        public IReadOnlyList<MosaicWideGroup> Groups => groups;

        public MosaicWidePass(Material material)
        {
            this.material = material;
            profilingSampler = new ProfilingSampler("HS2 Mosaic Wide");
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }

        /// <summary>The frame's groups (the matrices are the camera data's, taken when the pass records).</summary>
        public void Setup(List<MosaicWideGroup> g, Camera cam, bool debugView)
        {
            groups.Clear();
            groups.AddRange(g);
            depthParams = new Vector4(cam.orthographic ? 1f : 0f, cam.nearClipPlane, cam.farClipPlane, 0f);
            debug = debugView;
        }

        /// <summary>The block grid of a group: first block index (x, y) and the number of blocks (x, y) over the frame.</summary>
        public static Vector4 Grid(MosaicWideGroup g, int w, int h)
        {
            float b = Mathf.Max(1f, g.Block);
            float k0x = Mathf.Floor((0f - g.Anchor.x) / b), k0y = Mathf.Floor((0f - g.Anchor.y) / b);
            float k1x = Mathf.Floor((w - 1f - g.Anchor.x) / b), k1y = Mathf.Floor((h - 1f - g.Anchor.y) / b);
            return new Vector4(k0x, k0y, Mathf.Max(1f, k1x - k0x + 1f), Mathf.Max(1f, k1y - k0y + 1f));
        }

        /// <summary>The quarter pass's scissor in quarter texels: the union of the groups' Bounds / 4, clamped to qw x qh (an empty
        /// rectangle when nothing is left).</summary>
        public static Rect QuarterRect(List<MosaicWideGroup> groups, int qw, int qh)
        {
            float rx0 = qw, ry0 = qh, rx1 = 0, ry1 = 0;
            foreach (var g in groups)
            {
                rx0 = Mathf.Min(rx0, g.Bounds.xMin / 4f); ry0 = Mathf.Min(ry0, g.Bounds.yMin / 4f);
                rx1 = Mathf.Max(rx1, g.Bounds.xMax / 4f); ry1 = Mathf.Max(ry1, g.Bounds.yMax / 4f);
            }
            rx0 = Mathf.Clamp(Mathf.Floor(rx0), 0, qw); ry0 = Mathf.Clamp(Mathf.Floor(ry0), 0, qh); rx1 = Mathf.Clamp(Mathf.Ceil(rx1), 0, qw); ry1 = Mathf.Clamp(Mathf.Ceil(ry1), 0, qh);
            return rx1 > rx0 && ry1 > ry0 ? new Rect(rx0, ry0, rx1 - rx0, ry1 - ry0) : new Rect(0, 0, 0, 0);
        }

        sealed class MaskData
        {
            internal Material material;
            internal TextureHandle depth;
            internal Matrix4x4 viewProj, view, proj;
            internal Vector4 size, depthParams;
            internal bool byBuffer, managedVP;
            internal TextureHandle layer;
            internal readonly List<(Renderer r, int sub, int pass)> draws = new List<(Renderer, int, int)>();
        }

        sealed class DrawData
        {
            internal Material material;
            internal int pass;
            internal MaterialPropertyBlock block;
            internal TextureHandle source, mask, quarter, occ, target2, maskS, quarterF;
            internal TextureHandle[] dil = new TextureHandle[4], mean = new TextureHandle[4];
            internal Vector4 size, group, grid, count;
            internal Rect scissor;
            internal Vector4[] groups = new Vector4[4], grids = new Vector4[4];
        }

        readonly List<MaterialPropertyBlock> blocks = new List<MaterialPropertyBlock>();
        int blockNext;
        MaterialPropertyBlock NextBlock()
        {
            if (blockNext >= blocks.Count) blocks.Add(new MaterialPropertyBlock());
            return blocks[blockNext++];
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (!material || groups.Count == 0) { recordCounts[(int)Record.NoMaterialOrGroups]++; return; }
            var resources = frameData.Get<UniversalResourceData>();
            var cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer) { recordCounts[(int)Record.BackBuffer]++; return; }
            TextureHandle source = resources.cameraColor, depth = resources.cameraDepthTexture;
            if (!source.IsValid() || !depth.IsValid()) { recordCounts[(int)Record.InvalidTarget]++; return; }
            blockNext = 0;
            int w = Mathf.Max(1, cameraData.cameraTargetDescriptor.width), h = Mathf.Max(1, cameraData.cameraTargetDescriptor.height);
            int qw = (w + 3) / 4, qh = (h + 3) / 4;
            var size = new Vector4(w, h, 1f / w, 1f / h);
            // the inputs of URP's cmd.SetViewProjectionMatrices for the camera (ScriptableRenderer.SetCameraMatrices: the view matrix and
            // the jittered, non-GPU projection); the native call forms the GPU projection and the product the frame's draws read
            view = cameraData.GetViewMatrix();
            proj = cameraData.GetProjectionMatrix();
#if UNITY_EDITOR
            viewProj = GL.GetGPUProjectionMatrix(proj, true) * view;
            LastView = view; LastProjection = proj; LastManagedViewProj = viewProj;
#endif
            var depthBuffer = resources.cameraDepth;
            bool byBuffer = false;
            if (depthBuffer.IsValid())
            {
                var dd = renderGraph.GetTextureDesc(depthBuffer);
                byBuffer = dd.width == w && dd.height == h && (int)dd.msaaSamples <= 1;
            }
            LastMaskByDepthBuffer = byBuffer;

            // the blended layers' opacity (MosaicLayerPass), else none
            TextureHandle layer = TextureHandle.nullHandle;
            if (frameData.Contains<MosaicLayerData>())
            {
                var ld = frameData.Get<MosaicLayerData>();
                if (ld.Valid && ld.Opacity.IsValid()) layer = ld.Opacity;
                ld.Valid = false;
            }
            LastLayers = layer.IsValid();

            // masks: 3D members (visible), surface members (visible), surface members (every pixel)
            // a kind the frame does not draw (no 3D member, or no surface member) gets a 1 x 1 cleared mask: its loads read 0
            bool any3D = false, anySurface = false;
            foreach (var g in groups)
                for (int ri = 0; ri < g.Renderers.Count; ri++)
                {
                    var r = g.Renderers[ri];
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (g.Surface != null && ri < g.Surface.Count && g.Surface[ri]) anySurface = true; else any3D = true;
                }
            int visibleDraws = 0, footDraws = 0;
            var mask = renderGraph.CreateTexture(Desc(any3D ? w : 1, any3D ? h : 1, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicWideMask", true));
            var maskS = renderGraph.CreateTexture(Desc(anySurface ? w : 1, anySurface ? h : 1, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicWideMaskS", true));
            for (int kind = 0; kind < 2; kind++)
                using (var builder = renderGraph.AddRasterRenderPass<MaskData>(kind == 0 ? "HS2 Mosaic Wide Mask" : "HS2 Mosaic Wide Mask Surface", out var data, profilingSampler))
                {
                    data.material = material;
                    bool useDepth = kind == 0 ? any3D : anySurface;
                    data.depth = useDepth ? depth : TextureHandle.nullHandle;
                    if (useDepth)
                    {
                        if (byBuffer) builder.SetRenderAttachmentDepth(depthBuffer, AccessFlags.Read);
                        else builder.UseTexture(depth, AccessFlags.Read);
                    }
                    data.layer = layer;
                    if (layer.IsValid()) builder.UseTexture(layer, AccessFlags.Read);
                    data.byBuffer = byBuffer;
                    data.view = view; data.proj = proj; data.size = size; data.depthParams = depthParams;
                    data.managedVP = false;
#if UNITY_EDITOR
                    data.viewProj = viewProj;
                    data.managedVP = DiagnosticManagedMatrix;
#endif
                    data.draws.Clear();
                    foreach (var g in groups)
                        for (int ri = 0; ri < g.Renderers.Count; ri++)
                        {
                            var r = g.Renderers[ri];
                            if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                            bool surface = g.Surface != null && ri < g.Surface.Count && g.Surface[ri];
                            if (kind == 0 ? surface : !surface) continue;
                            int pass = (byBuffer ? PassMaskDepth : PassMask) + g.Channel;
                            int subs = SubMeshes(r);
                            for (int sIdx = 0; sIdx < subs; sIdx++) data.draws.Add((r, sIdx, pass));
                            if (kind == 1) for (int sIdx = 0; sIdx < subs; sIdx++) data.draws.Add((r, sIdx, PassFoot + g.Channel));
                            visibleDraws += subs;
                            if (kind == 1) footDraws += subs;
                        }
                    builder.SetRenderAttachment(kind == 0 ? mask : maskS, 0, AccessFlags.Write);
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) =>
                    {
                        var m = d.material;
                        m.SetMatrix(ViewId, d.view);
                        if (!d.byBuffer && d.depth.IsValid()) m.SetTexture(DepthId, (Texture)d.depth);
                        m.SetTexture(LayerId, d.layer.IsValid() ? (Texture)d.layer : Texture2D.blackTexture);
                        m.SetFloat(ThetaId, MosaicLayerPass.Theta);
                        m.SetVector(SizeId, d.size);
                        m.SetVector(DepthParamsId, d.depthParams);
                        DrawMembers(d, ctx.cmd);
                    });
                }

#if UNITY_EDITOR
            if (DiagnosticCopy)
            {
                DiagCopy(renderGraph, mask, ref diagMask, "hs2next_mosaic_wide_diag_mask");
                DiagCopy(renderGraph, maskS, ref diagMaskS, "hs2next_mosaic_wide_diag_masks");
                DiagLayerCopied = layer.IsValid();
                if (DiagLayerCopied) DiagCopy(renderGraph, layer, ref diagLayer, "hs2next_mosaic_wide_diag_layer");
                DiagMembersCopied = any3D || anySurface;
                if (DiagMembersCopied)
                {
                    var members = renderGraph.CreateTexture(Desc(w, h, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicWideDiagMembers", true));
                    using (var builder = renderGraph.AddRasterRenderPass<MaskData>("HS2 Mosaic Wide Diagnostic Members", out var data))
                    {
                        data.material = material;
                        data.depth = depth;
                        if (byBuffer) builder.SetRenderAttachmentDepth(depthBuffer, AccessFlags.Read);
                        else builder.UseTexture(depth, AccessFlags.Read);
                        data.layer = TextureHandle.nullHandle;
                        data.byBuffer = byBuffer;
                        data.viewProj = viewProj; data.view = view; data.proj = proj; data.size = size; data.depthParams = depthParams;
                        data.managedVP = DiagnosticManagedMatrix;
                        data.draws.Clear();
                        foreach (var g in groups)
                            for (int ri = 0; ri < g.Renderers.Count; ri++)
                            {
                                var r = g.Renderers[ri];
                                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                                int subs = SubMeshes(r);
                                for (int sIdx = 0; sIdx < subs; sIdx++) data.draws.Add((r, sIdx, (byBuffer ? PassMaskDepth : PassMask) + g.Channel));
                                for (int sIdx = 0; sIdx < subs; sIdx++) data.draws.Add((r, sIdx, PassFoot + g.Channel));
                            }
                        builder.SetRenderAttachment(members, 0, AccessFlags.Write);
                        builder.AllowPassCulling(false);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) =>
                        {
                            var m = d.material;
                            m.SetMatrix(ViewId, d.view);
                            if (!d.byBuffer) m.SetTexture(DepthId, (Texture)d.depth);
                            m.SetTexture(LayerId, Texture2D.blackTexture);
                            m.SetFloat(ThetaId, MosaicLayerPass.Theta);
                            m.SetVector(SizeId, d.size);
                            m.SetVector(DepthParamsId, d.depthParams);
                            DrawMembers(d, ctx.cmd);
                        });
                    }
                    DiagCopy(renderGraph, members, ref diagMembers, "hs2next_mosaic_wide_diag_members");
                }
                DiagCopies++;
            }
#endif

            // quarter
            var quarter = renderGraph.CreateTexture(Desc(qw, qh, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicWideQuarter", true));
            var quarterF = renderGraph.CreateTexture(Desc(qw, qh, GraphicsFormat.R8G8B8A8_UNorm, "_HS2MosaicWideQuarterF", true));
            // the groups' rectangles (the projected sphere and two blocks around it, a merged group's included) in quarter texels:
            // nothing else can hold a member
            var qrect = QuarterRect(groups, qw, qh);
            LastCamera = cameraData.camera;
            LastSize = new Vector2Int(w, h);
            LastQuarterRect = qrect;
            LastVisibleDraws = visibleDraws;
            LastFootDraws = footDraws;
            using (var b = Begin(renderGraph, "HS2 Mosaic Wide Quarter", PassQuarter, out var d))
            {
                d.mask = mask; d.maskS = maskS; d.target2 = quarterF; d.size = size; d.scissor = qrect;
                Finish(b, d, quarter);
            }

            // per group
            for (int i = 0; i < 4; i++) { dilH[i] = default; meanH[i] = default; gridsF[i] = default; gvecF[i] = default; }
            for (int i = 0; i < groups.Count && i < 4; i++)
            {
                var g = groups[i];
                var grid = Grid(g, w, h);
                gridsF[i] = grid;
                gvecF[i] = new Vector4(g.Block, g.Anchor.x, g.Anchor.y, g.Channel);
                int nx = (int)grid.z, ny = (int)grid.w;
                var occ = renderGraph.CreateTexture(Desc(nx, ny, GraphicsFormat.R8_UNorm, OccNames[i], false));
                var gv = gvecF[i];
                using (var b = Begin(renderGraph, "HS2 Mosaic Wide Occupancy", PassOccupancy, out var d))
                {
                    d.quarter = quarter; d.quarterF = quarterF; d.maskS = maskS; d.size = size; d.group = gv; d.grid = grid;
                    Finish(b, d, occ);
                }
                dilH[i] = renderGraph.CreateTexture(Desc(nx, ny, GraphicsFormat.R8_UNorm, DilNames[i], false));
                using (var b = Begin(renderGraph, "HS2 Mosaic Wide Dilate", PassDilate, out var d))
                {
                    d.occ = occ; d.size = size; d.group = gv; d.grid = grid;
                    Finish(b, d, dilH[i]);
                }
                meanH[i] = renderGraph.CreateTexture(Desc(nx, ny, GraphicsFormat.R16G16B16A16_SFloat, MeanNames[i], false));
                using (var b = Begin(renderGraph, "HS2 Mosaic Wide Mean", PassMean, out var d))
                {
                    d.source = source; d.size = size; d.group = gv; d.grid = grid;
                    Finish(b, d, meanH[i]);
                }
            }

            // composite
            var colorDesc = renderGraph.GetTextureDesc(source);
            colorDesc.name = "_HS2MosaicWideResult";
            colorDesc.clearBuffer = false;
            var destination = renderGraph.CreateTexture(colorDesc);
            int count = Mathf.Min(groups.Count, 4);
            using (var b = Begin(renderGraph, debug ? "HS2 Mosaic Wide Debug" : "HS2 Mosaic Wide Composite", PassComposite, out var d))
            {
                d.source = source; d.size = size;
                d.count = new Vector4(count, debug ? 1f : 0f, 0f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    d.dil[i] = i < count ? dilH[i] : dilH[0];
                    d.mean[i] = i < count ? meanH[i] : meanH[0];
                    d.groups[i] = gvecF[i]; d.grids[i] = gridsF[i];
                }
                Finish(b, d, destination);
            }
            resources.cameraColor = destination;
            recordCounts[(int)Record.Recorded]++;
        }

        // A mask pass's member draws under the camera's view-projection: cmd.SetViewProjectionMatrices with the inputs of URP's
        // ScriptableRenderer.SetCameraMatrices (a render texture is bound there and here), so UNITY_MATRIX_VP holds the bits the frame's
        // draws of the members read.
        static void DrawMembers(MaskData d, RasterCommandBuffer cmd)
        {
            cmd.SetViewProjectionMatrices(d.view, d.proj);
#if UNITY_EDITOR
            if (d.managedVP) cmd.SetGlobalMatrix(MatrixVPId, d.viewProj);
#endif
            foreach (var (r, sub, pass) in d.draws)
                if (r) cmd.DrawRenderer(r, d.material, sub, pass);
#if UNITY_EDITOR
            if (d.managedVP) cmd.SetViewProjectionMatrices(d.view, d.proj);
#endif
        }

        static int SubMeshes(Renderer r)
        {
            Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            return m ? Mathf.Max(1, m.subMeshCount) : 1;
        }

        static TextureDesc Desc(int w, int h, GraphicsFormat format, string name, bool clear) => new TextureDesc(Mathf.Max(1, w), Mathf.Max(1, h))
        {
            format = format,
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            clearBuffer = clear,
            clearColor = Color.clear,
        };

        // A full-screen draw: Begin adds the pass with its data reset, the caller fills the data and calls Finish, which declares
        // the textures and the render function; the caller disposes the builder.
        IRasterRenderGraphBuilder Begin(RenderGraph rg, string name, int pass, out DrawData data)
        {
            var builder = rg.AddRasterRenderPass<DrawData>(name, out data, profilingSampler);
            data.material = material;
            data.pass = pass;
            data.block = NextBlock();
            data.source = TextureHandle.nullHandle; data.mask = TextureHandle.nullHandle; data.quarter = TextureHandle.nullHandle; data.occ = TextureHandle.nullHandle;
            data.target2 = TextureHandle.nullHandle; data.maskS = TextureHandle.nullHandle; data.quarterF = TextureHandle.nullHandle;
            for (int i = 0; i < 4; i++) { data.dil[i] = TextureHandle.nullHandle; data.mean[i] = TextureHandle.nullHandle; }
            data.count = Vector4.zero;
            data.scissor = new Rect(-1, -1, 0, 0);
            return builder;
        }

        static void Use(IRasterRenderGraphBuilder b, TextureHandle t) { if (t.IsValid()) b.UseTexture(t, AccessFlags.Read); }

        // True when t is valid and is none of the first n entries of a and none of the first m entries of b.
        static bool FirstUse(TextureHandle t, TextureHandle[] a, int n, TextureHandle[] b, int m)
        {
            if (!t.IsValid()) return false;
            for (int i = 0; i < n; i++) if (a[i].Equals(t)) return false;
            for (int i = 0; i < m; i++) if (b[i].Equals(t)) return false;
            return true;
        }

        static void Finish(IRasterRenderGraphBuilder builder, DrawData data, TextureHandle target)
        {
            Use(builder, data.source); Use(builder, data.mask); Use(builder, data.quarter); Use(builder, data.occ); Use(builder, data.maskS); Use(builder, data.quarterF);
            // each dil / mean handle once, in the order dil[0], mean[0], dil[1], mean[1], ...
            for (int i = 0; i < 4; i++)
            {
                if (FirstUse(data.dil[i], data.dil, i, data.mean, i)) Use(builder, data.dil[i]);
                if (FirstUse(data.mean[i], data.dil, i + 1, data.mean, i)) Use(builder, data.mean[i]);
            }
            builder.SetRenderAttachment(target, 0, AccessFlags.Write);
            if (data.target2.IsValid()) builder.SetRenderAttachment(data.target2, 1, AccessFlags.Write);
            builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
            {
                var b = d.block;
                b.Clear();
                b.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                b.SetVector(SizeId, d.size);
                b.SetVector(GroupId, d.group);
                b.SetVector(GridId, d.grid);
                b.SetFloat(CountId, d.count.x);
                b.SetFloat(DebugId, d.count.y);
                if (d.source.IsValid()) b.SetTexture(BlitTextureId, (Texture)d.source);
                if (d.mask.IsValid()) b.SetTexture(MaskId, (Texture)d.mask);
                if (d.quarter.IsValid()) b.SetTexture(QuarterId, (Texture)d.quarter);
                if (d.occ.IsValid()) b.SetTexture(OccId, (Texture)d.occ);
                if (d.maskS.IsValid()) b.SetTexture(MaskSId, (Texture)d.maskS);
                if (d.quarterF.IsValid()) b.SetTexture(QuarterFId, (Texture)d.quarterF);
                b.SetFloat(SeedKId, SeedK);
                for (int i = 0; i < 4; i++)
                {
                    if (d.dil[i].IsValid()) b.SetTexture(DilIds[i], (Texture)d.dil[i]);
                    if (d.mean[i].IsValid()) b.SetTexture(MeanIds[i], (Texture)d.mean[i]);
                    b.SetVector(GroupIds[i], d.groups[i]);
                    b.SetVector(GridIds[i], d.grids[i]);
                }
                if (d.scissor.x >= 0f)
                {
                    if (d.scissor.width <= 0f || d.scissor.height <= 0f) return;
                    ctx.cmd.EnableScissorRect(d.scissor);
                }
                ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, d.pass, MeshTopology.Triangles, 3, 1, b);
                if (d.scissor.x >= 0f) ctx.cmd.DisableScissorRect();
            });
        }
    }
}
