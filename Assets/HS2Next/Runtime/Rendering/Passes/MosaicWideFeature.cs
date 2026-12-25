// The wide screen-space mosaic, method (b) (package R of 5.M): a URP renderer feature in
// the production renderer (HS2NextURP_Renderer, after HS2DofFeature) that pixelates the screen inside a dilated mask of the
// visible mosaic-set members, so the outline around the parts is covered too. It only adds coverage (method (a) is always
// drawn); the option render.mosaicWide (default on) and app.options {render: {mosaicWide}} switch it; off = the pass is not
// enqueued and the render is byte-identical to one without the feature.
// Cameras: Game cameras (the view, captures, thumbnails) that render at the top level; not preview or reflection-probe
// cameras, not cameras rendered inside another camera's render (map mirrors: MosaicCamera's frame is nested), not depth-only
// renders. Order: AfterRenderingPostProcessing, enqueued after HS2DofFeature (its feature comes first in the renderer's list),
// so DOF, bloom, grading and SMAA / TAA are in the image; the UI draws outside the camera.
// Groups: one per character (and per standalone member) with drawn members; per group
//   B = max(4 px, ceil(L / 100), round(D / 12)) output pixels (x the capture's downscale k in render pixels), L the long side
//   of the output, D the projected diameter of a sphere around the group's members (closer = larger blocks);
//   the grid anchored at the projected centre of that sphere (no crawl when the character or the camera moves). A centre
//   nearer than the near plane is moved onto it and D is at least the long side; a group is left out only when its centre is
//   at or behind the camera and its whole sphere is behind the near plane.
// At most four groups get their own channel; further groups (crowded views) join the group with the largest block (their
// coverage is kept, with blocks at least theirs: the group's rectangle grows to hold theirs; their blended layers are not
// measured). Overlaps: the larger block wins. MosaicWidePass draws it.
// What seeds it (the 73f section of the spec; the owner's decision of 2026-11-11: the wide mosaic follows what is visible): a block
// holding a visible pixel of a 3D member, or one whose visible pixels of the members on the body's surface (o_mnpa, o_mnpb) are at
// least MosaicWidePass.SeedK of those members' pixels in it; a pixel under the character's own blended layers at least
// MosaicLayerPass.Theta opaque is not visible here (MosaicLayerPass measures them at AfterRenderingTransparents, enqueued only when
// a group has such a layer over its members). Method (a) is not changed by any of this.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HS2Next.Chara.Mosaic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HS2Next
{
    /// <summary>The wide mosaic's state (the option render.mosaicWide applies here).</summary>
    public static class MosaicWide
    {
        /// <summary>On by default (a decision).</summary>
        public static bool Enabled = true;
#if UNITY_EDITOR
        /// <summary>Editor tests only (not in a build): the composite writes the coverage instead of the mosaic; covered
        /// pixels stay covered (a flat colour), so no coverage is lost.</summary>
        public static bool DebugView;
#endif
    }

    /// <summary>One group as the pass draws it.</summary>
    public struct MosaicWideGroup
    {
        /// <summary>Block in render pixels and the grid anchor (render-target pixels, x right, y from the bottom).</summary>
        public float Block;
        public Vector2 Anchor;
        /// <summary>The projected diameter (render pixels) the block came from.</summary>
        public float Diameter;
        public int Channel;
        public List<Renderer> Renderers;
        /// <summary>Per renderer: a member on the body's surface (its blocks seed by share, SeedK).</summary>
        public List<bool> Surface;
        /// <summary>The character's own blended renderers near its members (MosaicLayerPass); null or empty: none.</summary>
        public List<Renderer> Layers;
        /// <summary>Render-target pixels the group's members can occupy (the projected sphere and two blocks around it); a merged
        /// group's rectangle is added in.</summary>
        public Rect Bounds;
    }

    public sealed class MosaicWideFeature : ScriptableRendererFeature
    {
        public const string ShaderName = "HS2Next/Hidden/HS2MosaicWide";
        public const int MaxGroups = 4;

        [SerializeField] Shader shader;

        Material material;
        MosaicWidePass pass;
        MosaicLayerPass layerPass;
        // the frame's groups (the pass and LastGroups copy them; the per-group lists are new each frame)
        readonly List<MosaicWideGroup> groupScratch = new List<MosaicWideGroup>();

        public Shader Shader { get => shader; set => shader = value; }
        /// <summary>The pass (tests read its last groups).</summary>
        public MosaicWidePass Pass => pass;
        /// <summary>The layer pass (tests read its last draws).</summary>
        public MosaicLayerPass LayerPass => layerPass;
        /// <summary>Frames in which the pass was enqueued (tests).</summary>
        public static int EnqueuedCount { get; private set; }
        /// <summary>The groups of the last enqueued frame (tests, chara.mosaic).</summary>
        public static readonly List<MosaicWideGroup> LastGroups = new List<MosaicWideGroup>();

        /// <summary>The gates of AddRenderPasses, in their order: a camera render left without the pass is counted under the first gate
        /// it failed (tests: the change of the counts over one capture names the gate its renders took).</summary>
        public enum Skip { Disabled, NoPass, NotGame, OffscreenDepth, NoCamera, NoFrame, Nested, NoFrameGroups, NoGroups }
        static readonly int[] skipCounts = new int[9];
        /// <summary>Camera renders left without the pass at gate <paramref name="s"/> since start (tests).</summary>
        public static int SkipCount(Skip s) => skipCounts[(int)s];
        /// <summary>The last camera render that reached its camera frame (tests): the camera, the frame's nested flag, groups and drawn
        /// members, the groups made from them, their blended layers (all groups) and whether the layer pass was enqueued.</summary>
        public static Camera LastCamera { get; private set; }
        public static bool LastFrameNested { get; private set; }
        public static int LastFrameGroups { get; private set; }
        public static int LastFrameMembers { get; private set; }
        public static int LastGroupCount { get; private set; }
        public static int LastLayerCount { get; private set; }
        public static bool LastLayerPassEnqueued { get; private set; }
#if UNITY_EDITOR
        /// <summary>Editor tests only (not in a build): while set, AddRenderPasses does not enqueue the layer pass (the wide pass then reads
        /// no layer opacity, as for groups without blended layers); DiagNoLayerSkips counts the renders with layers whose layer pass it left out.</summary>
        public static bool DiagnosticNoLayers;
        public static int DiagNoLayerSkips { get; private set; }
#endif

        public override void Create()
        {
            if (!shader) shader = Shader.Find(ShaderName);
            if (material) CoreUtils.Destroy(material);
            material = shader ? CoreUtils.CreateEngineMaterial(shader) : null;
            pass = new MosaicWidePass(material);
            layerPass = new MosaicLayerPass(material);
        }

        /// <summary>How many times a character's layer candidates were gathered (a frame normally gathers none). Read by UndressTest.render
        /// MV10 (gathered again after an item change, not every frame) and printed by MosaicTest.timing ZU3.</summary>
        public static int LayerCacheBuilds { get; private set; }
        static readonly List<Material> matScratch = new List<Material>();

        static bool AllBlended(Renderer r)
        {
            matScratch.Clear();
            r.GetSharedMaterials(matScratch);
            bool any = false;
            foreach (var m in matScratch) { if (!m) continue; any = true; if (m.renderQueue <= 2500) return false; }
            return any;
        }

        // A skinned candidate's box source, taken when the candidates are gathered: per bone, the mesh's bounds (grown on every side by
        // their half-diagonal when the mesh has blend shapes) through the bone's bind pose, as a box in the bone's space. A skinned mesh
        // renderer without bones has one entry, its transform with the identity. Always: no box (no mesh, bones and bind poses of
        // different counts, or bones on a mesh without bone indices).
        sealed class LayerShape
        {
            internal Mesh Mesh;
            internal Transform[] Bones;
            internal Vector3[] Centre, Extent;
            internal bool Always;
        }

        static readonly ConditionalWeakTable<MosaicState, LayerShape[]> layerShapes = new ConditionalWeakTable<MosaicState, LayerShape[]>();

        static LayerShape ShapeOf(Renderer r)
        {
            if (!(r is SkinnedMeshRenderer smr)) return null;
            var sh = new LayerShape { Mesh = smr.sharedMesh };
            if (!sh.Mesh) { sh.Always = true; return sh; }
            var mb = sh.Mesh.bounds;
            if (sh.Mesh.blendShapeCount > 0) mb.Expand(2f * mb.extents.magnitude);
            var bones = smr.bones;
            var bind = sh.Mesh.bindposes;
            if (bones.Length == 0 && bind.Length == 0) { bones = new[] { smr.transform }; bind = new[] { Matrix4x4.identity }; }
            else if (bones.Length != bind.Length || !sh.Mesh.HasVertexAttribute(VertexAttribute.BlendIndices)) { sh.Always = true; return sh; }
            sh.Bones = bones;
            sh.Centre = new Vector3[bones.Length];
            sh.Extent = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                sh.Centre[i] = bind[i].MultiplyPoint3x4(mb.center);
                sh.Extent[i] = AbsMul(bind[i], mb.extents);
            }
            return sh;
        }

        static Vector3 AbsMul(Matrix4x4 m, Vector3 e) => new Vector3(
            Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
            Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
            Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);

        // The world box of a renderer: a skinned one's from its shape (each bone's box through the bone's matrix now, joined), any other
        // renderer's bounds. False (no box) for a skinned renderer with Unity Cloth, a mesh other than its shape's, a mesh of
        // ClothMeshes (a cloth instance's copy), an Always shape or a missing bone.
        static bool WorldBox(Renderer r, LayerShape sh, out Vector3 lo, out Vector3 hi)
        {
            lo = hi = Vector3.zero;
            if (!(r is SkinnedMeshRenderer smr)) { var b = r.bounds; lo = b.min; hi = b.max; return true; }
            if (sh == null || sh.Always || smr.sharedMesh != sh.Mesh || HS2Next.Scenes.Runtime.ClothMeshes.IsOwned(sh.Mesh) || smr.TryGetComponent<Cloth>(out _)) return false;
            lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            hi = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < sh.Bones.Length; i++)
            {
                var t = sh.Bones[i];
                if (!t) return false;
                var m = t.localToWorldMatrix;
                var c = m.MultiplyPoint3x4(sh.Centre[i]);
                var e = AbsMul(m, sh.Extent[i]);
                lo = Vector3.Min(lo, c - e);
                hi = Vector3.Max(hi, c + e);
            }
            return true;
        }

        // True when the projection of the world box [lo, hi] into the render target (pixels, y from the bottom; one pixel added on every
        // side) overlaps the rectangle or its vertical mirror, or when a corner of the box lies nearer than the near plane (perspective).
        static bool OnRectangle(Vector3 lo, Vector3 hi, Matrix4x4 view, Matrix4x4 proj, bool ortho, float near, int width, int height, Rect rect)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                var p = new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z);
                var vp = view.MultiplyPoint(p);
                if (!ortho && -vp.z < near) return true;
                var clip = proj * new Vector4(vp.x, vp.y, vp.z, 1f);
                float w = ortho ? 1f : clip.w;
                float sx = (clip.x / w * 0.5f + 0.5f) * width, sy = (clip.y / w * 0.5f + 0.5f) * height;
                x0 = Mathf.Min(x0, sx); x1 = Mathf.Max(x1, sx); y0 = Mathf.Min(y0, sy); y1 = Mathf.Max(y1, sy);
            }
            x0 -= 1f; y0 -= 1f; x1 += 1f; y1 += 1f;
            if (x1 < rect.xMin || x0 > rect.xMax) return false;
            return !(y1 < rect.yMin || y0 > rect.yMax) || !(y1 < height - rect.yMax || y0 > height - rect.yMin);
        }

        // True when every corner of the world box [lo, hi] lies farther than <far> in view depth (-z of the view matrix; perspective and
        // orthographic alike).
        static bool Behind(Vector3 lo, Vector3 hi, Matrix4x4 view, float far)
        {
            for (int k = 0; k < 8; k++)
            {
                var p = new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z);
                if (-view.MultiplyPoint(p).z <= far) return false;
            }
            return true;
        }

        /// <summary>The character's own renderers drawn blended now (every material in the transparent range), whose bounds come within
        /// the group's sphere (plus 0.5 units), as the camera draws them (enabled, active, its layer in the culling mask), and whose world
        /// box projects onto the group's layer rectangle (MosaicLayerPass.Rectangle) or its vertical mirror and does not lie wholly behind
        /// the group in view depth (every corner farther than the view depth of the group's centre plus its radius plus 0.5 units)
        /// (WorldBox, OnRectangle, Behind; a renderer without a box is kept). The candidates (renderers blended when the mosaic unit last
        /// ran on the character) and their shapes are cached per run, so a frame touches only those; a renderer that turns blended without
        /// a run is not counted.</summary>
        static List<Renderer> Layers(MosaicGroup g, Camera cam, Matrix4x4 view, Matrix4x4 proj, bool ortho, Vector2 anchor, float diameter, int width, int height)
        {
            var s = g.State;
            var ctx = s?.Chara;
            if (ctx == null || !ctx.Root) return null;
            if (s.LayerBlended == null || s.LayerRuns != s.Runs)
            {
                LayerCacheBuilds++;
                var cand = new List<Renderer>();
                foreach (var r in ctx.Root.GetComponentsInChildren<Renderer>(true)) if (r && AllBlended(r)) cand.Add(r);
                s.LayerBlended = cand.ToArray();
                s.LayerRuns = s.Runs;
                layerShapes.Remove(s);
            }
            var blended = s.LayerBlended;
            if (blended.Length == 0) return null;
            if (!layerShapes.TryGetValue(s, out var shapes) || shapes.Length != blended.Length)
            {
                shapes = new LayerShape[blended.Length];
                for (int i = 0; i < blended.Length; i++) shapes[i] = blended[i] ? ShapeOf(blended[i]) : null;
                layerShapes.Remove(s);
                layerShapes.Add(s, shapes);
            }
            if (!MosaicLayerPass.Rectangle(anchor, diameter, width, height, out var rect)) return null;
            List<Renderer> l = null;
            float reach = g.Radius + 0.5f;
            float near = cam.nearClipPlane;
            float far = -view.MultiplyPoint(g.Centre).z + reach;
            for (int i = 0; i < blended.Length; i++)
            {
                var r = blended[i];
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff || (cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (!AllBlended(r)) continue;
                // a sphere around the renderer without SkinnedMeshRenderer.bounds (reading it waits for the skinning): the local bounds
                // at the root bone (or the transform), scaled
                Vector3 rc; float rad;
                if (r is SkinnedMeshRenderer smr)
                {
                    var lb = smr.localBounds;
                    var t = smr.rootBone ? smr.rootBone : smr.transform;
                    var ls = t.lossyScale;
                    rc = t.TransformPoint(lb.center);
                    rad = lb.extents.magnitude * Mathf.Max(Mathf.Abs(ls.x), Mathf.Max(Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                }
                else { var b = r.bounds; rc = b.center; rad = b.extents.magnitude; }
                if ((rc - g.Centre).sqrMagnitude > (rad + reach) * (rad + reach)) continue;
                if (WorldBox(r, shapes[i], out var lo, out var hi) && (Behind(lo, hi, view, far) || !OnRectangle(lo, hi, view, proj, ortho, near, width, height, rect))) continue;
                (l ??= new List<Renderer>()).Add(r);
            }
            return l;
        }

        /// <summary>B in output pixels: max(4, ceil(L / 100), round(D / 12)).</summary>
        public static float BlockPx(int longSideOutput, float diameterOutput) =>
            Mathf.Max(4f, Mathf.Max(Mathf.Ceil(longSideOutput / 100f), Mathf.Round(diameterOutput / 12f)));

        /// <summary>The groups of a camera frame for a render target of <paramref name="width"/> x <paramref name="height"/>
        /// pixels (the camera's pixel size scaled by the render scale), sorted by block (largest first), at most MaxGroups.</summary>
        public static List<MosaicWideGroup> Groups(MosaicCameraFrame f, Camera cam, int width, int height)
        {
            var l = new List<MosaicWideGroup>();
            Groups(f, cam, width, height, l);
            return l;
        }

        /// <summary><see cref="Groups(MosaicCameraFrame, Camera, int, int)"/> into a list the caller keeps (cleared first).</summary>
        internal static void Groups(MosaicCameraFrame f, Camera cam, int width, int height, List<MosaicWideGroup> l)
        {
            l.Clear();
            if (f == null || !cam || f.Groups.Count == 0) return;
            int k = Mathf.Max(1, f.OutputScale);
            // output pixels -> render-target pixels: the capture's downscale k and the render scale
            float toRender = k * (width / (float)Mathf.Max(1, f.Width));
            int longOut = Mathf.CeilToInt(Mathf.Max(f.Width, f.Height) / (float)k);
            var view = cam.worldToCameraMatrix;
            var proj = cam.projectionMatrix;
            bool ortho = cam.orthographic;
            foreach (var g in f.Groups)
            {
                var vp = view.MultiplyPoint(g.Centre);
                float near = cam.nearClipPlane;
                bool atCamera = false;
                if (!ortho && -vp.z < near)
                {
                    // left out only when the centre is at or behind the camera and the whole sphere lies behind the near plane;
                    // otherwise the anchor is the centre moved onto the near plane and the block comes from the whole frame
                    if (-vp.z <= 1e-6f && -vp.z + g.Radius <= near) continue;
                    vp.z = -near;
                    atCamera = true;
                }
                float z = Mathf.Max(-vp.z, near);
                var clip = proj * new Vector4(vp.x, vp.y, vp.z, 1f);
                float w = ortho ? 1f : clip.w;
                var anchor = new Vector2((clip.x / w * 0.5f + 0.5f) * width, (clip.y / w * 0.5f + 0.5f) * height);
                float diameter = 2f * g.Radius * MosaicCamera.PixelsPerUnit(proj, ortho, height, z);
                if (atCamera) diameter = Mathf.Max(diameter, Mathf.Max(width, height));
                float block = toRender * BlockPx(longOut, diameter / toRender);
                float half = 0.5f * diameter * 1.1f + 2f * block + 4f;
                var rs = new List<Renderer>();
                var sf = new List<bool>();
                foreach (var m in g.Members) if (m.Renderer) { rs.Add(m.Renderer); sf.Add(m.BodySurface); }
                l.Add(new MosaicWideGroup
                {
                    Block = block, Anchor = anchor, Diameter = diameter, Renderers = rs, Surface = sf,
                    Layers = Layers(g, cam, view, proj, ortho, anchor, diameter, width, height),
                    Bounds = Rect.MinMaxRect(anchor.x - half, anchor.y - half, anchor.x + half, anchor.y + half),
                });
            }
            l.Sort((a, b) => b.Block.CompareTo(a.Block));
            while (l.Count > MaxGroups)
            {
                var extra = l[l.Count - 1];
                l.RemoveAt(l.Count - 1);
                // the merged group's members are reduced inside its own rectangle; its blended layers are not measured (more cover)
                var g0 = l[0];
                g0.Renderers.AddRange(extra.Renderers);
                g0.Surface.AddRange(extra.Surface);
                g0.Bounds = Rect.MinMaxRect(Mathf.Min(g0.Bounds.xMin, extra.Bounds.xMin), Mathf.Min(g0.Bounds.yMin, extra.Bounds.yMin),
                    Mathf.Max(g0.Bounds.xMax, extra.Bounds.xMax), Mathf.Max(g0.Bounds.yMax, extra.Bounds.yMax));
                l[0] = g0;
            }
            for (int i = 0; i < l.Count; i++) { var g = l[i]; g.Channel = i; l[i] = g; }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!MosaicWide.Enabled) { skipCounts[(int)Skip.Disabled]++; return; }
            if (pass == null || !material) { skipCounts[(int)Skip.NoPass]++; return; }
            ref var cd = ref renderingData.cameraData;
            if (cd.cameraType != CameraType.Game) { skipCounts[(int)Skip.NotGame]++; return; }
            if (UniversalRenderer.IsOffscreenDepthTexture(ref renderingData.cameraData)) { skipCounts[(int)Skip.OffscreenDepth]++; return; }
            var cam = cd.camera;
            if (!cam) { skipCounts[(int)Skip.NoCamera]++; return; }
            var frame = MosaicCamera.FrameOf(cam);
            if (frame == null) { skipCounts[(int)Skip.NoFrame]++; return; }
            LastCamera = cam;
            LastFrameNested = frame.Nested;
            LastFrameGroups = frame.Groups.Count;
            LastFrameMembers = frame.DrawnMembers;
            LastGroupCount = 0;
            LastLayerCount = 0;
            LastLayerPassEnqueued = false;
            if (frame.Nested) { skipCounts[(int)Skip.Nested]++; return; }
            if (frame.Groups.Count == 0) { skipCounts[(int)Skip.NoFrameGroups]++; return; }
            var groups = groupScratch;
            Groups(frame, cam, cd.cameraTargetDescriptor.width, cd.cameraTargetDescriptor.height, groups);
            LastGroupCount = groups.Count;
            if (groups.Count == 0) { skipCounts[(int)Skip.NoGroups]++; return; }
            int layerCount = 0;
            foreach (var g in groups) layerCount += g.Layers?.Count ?? 0;
            LastLayerCount = layerCount;
#if UNITY_EDITOR
            pass.Setup(groups, cam, MosaicWide.DebugView);
#else
            pass.Setup(groups, cam, false);
#endif
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            pass.requiresIntermediateTexture = true;
#if UNITY_EDITOR
            if (DiagnosticNoLayers && layerCount > 0) DiagNoLayerSkips++;
            if (!DiagnosticNoLayers && layerPass.Setup(groups, cd.cameraTargetDescriptor.width, cd.cameraTargetDescriptor.height))
#else
            if (layerPass.Setup(groups, cd.cameraTargetDescriptor.width, cd.cameraTargetDescriptor.height))
#endif
            {
                layerPass.ConfigureInput(ScriptableRenderPassInput.Depth);
                renderer.EnqueuePass(layerPass);
                LastLayerPassEnqueued = true;
            }
            renderer.EnqueuePass(pass);
            LastGroups.Clear();
            LastGroups.AddRange(groups);
            EnqueuedCount++;
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }
    }
}
