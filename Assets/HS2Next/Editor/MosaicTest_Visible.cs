// MosaicTest, the views of the 73f group MV (the 73f section: the wide mosaic follows what is visible; run by
// UndressTest.render, whose host wears, changes and slides the garments). Images stay in memory and are judged by numbers; nothing is
// written as an image. The body composite and the members on the body's surface draw a one-texel marker checker inside the patches'
// transferred UV area (1 texel in: MR7's composite), so a marker pixel is the area itself seen without the mosaic. Per view (MR7's five
// and two more from below): markers in the whole frame with (a) and (b) drawn as they are; the control (the members off, (b) off);
// the wide coverage (debug view) and the seeds by the judge's own count (MosaicTest_Seeds.cs) with the seeded pixels' 1.5-block
// dilation against the coverage (RvWide).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next;
using HS2Next.Chara;
using HS2Next.Chara.Mosaic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class MosaicTest
{
    internal struct VisView
    {
        public string Name;
        public int Member, Markers, Control, Cover, Miss, Seeds, Blocks, BelowK, Hidden;
        public float Block;
        public bool Ran;
        public override string ToString() =>
            $"{Name}: member px {Member} (under layers >= {MosaicLayerPass.Theta:0.##}: {Hidden}), markers {Markers}, left out {Control}; (b) " +
            (Ran ? $"block {Block:F1} px, coverage {Cover} px, seeds {Seeds} of {Blocks} blocks ({BelowK} below k), uncovered {Miss} px" : "did not run");
    }

    internal sealed class VisJudge : IDisposable
    {
        public const int W = 600, H = 800;
        readonly Pipeline pipe;
        readonly Camera cam;
        readonly Light light;
        public bool Ok => pipe.Ok;
        public string Device => SystemInfo.graphicsDeviceType.ToString();

        public VisJudge()
        {
            pipe = new Pipeline();
            if (!pipe.Ok) return;
            light = NewLight();
            cam = NewCam(true, AntialiasingMode.None);
        }

        public void Dispose() { Cleanup(); pipe.Dispose(); }

        void Place(CharaContext ctx)
        {
            var s = ctx.Root.scene;
            bool preview = EditorSceneManager.IsPreviewScene(s);
            foreach (var go in new[] { cam.gameObject, light.gameObject })
                if (go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            cam.scene = preview ? s : default;
        }

        /// <summary>MR7's five views and two more from below (60 and 80 degrees).</summary>
        public static List<(string name, Vector3 target, Vector3 dir, float dist)> Views(CharaContext ctx)
        {
            var focus = Member(ctx, "o_mnpb");
            var c = MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid);
            var fwd = ctx.Root.transform.forward; var right = ctx.Root.transform.right;
            var chest = ctx.Root.transform.position + Vector3.up * 9f;
            return new List<(string, Vector3, Vector3, float)>
            {
                ("front full body", chest, fwd, 30f), ("front hips", c, fwd, 12f), ("front close", c, fwd, 5f),
                ("3/4", c, Quaternion.AngleAxis(40f, Vector3.up) * fwd, 12f), ("from below", c, Quaternion.AngleAxis(35f, right) * fwd, 10f),
                ("below 60", c, Quaternion.AngleAxis(60f, right) * fwd, 10f), ("below 80", c, Quaternion.AngleAxis(80f, right) * fwd, 8f),
            };
        }

        /// <summary>The marker checker on the body composite and on the surface members' source, around <paramref name="a"/>.</summary>
        readonly Dictionary<CharaContext, Texture2D> markers = new Dictionary<CharaContext, Texture2D>();

        void WithAreaMarker(CharaContext ctx, Action a)
        {
            if (!markers.TryGetValue(ctx, out var marker) || !marker) markers[ctx] = marker = Composite(ctx, 2048, 1, MarkerTexel, Skin);
            var saved = new List<(Material m, Texture t)>();
            void Set(Material m) { if (m && m.HasProperty("_MainTex") && !saved.Exists(x => x.m == m)) { saved.Add((m, m.GetTexture("_MainTex"))); m.SetTexture("_MainTex", marker); } }
            Set(ctx.BodyDraw);
            foreach (var mm in MosaicSet.StateOf(ctx).Members) if (mm.BodySurface && mm.Renderer) foreach (var m in mm.Renderer.sharedMaterials) Set(m);
            try { a(); }
            finally { foreach (var (m, t) in saved) if (m) m.SetTexture("_MainTex", t); }
        }

        /// <summary>Every view of the character as it stands now.</summary>
        public List<VisView> Measure(CharaContext ctx)
        {
            Place(ctx);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var l = new List<VisView>();
            var members = MosaicSet.StateOf(ctx).Members.Where(m => m.Renderer).Select(m => m.Renderer).ToList();
            WithAreaMarker(ctx, () =>
            {
                foreach (var v in Views(ctx))
                {
                    Aim(cam, v.target, v.dir, v.dist);
                    var r = new VisView { Name = v.name };
                    MosaicWide.Enabled = true;
                    Render(cam, W, H);
                    r.Markers = Markers(Render(cam, W, H), null);
                    MosaicWide.Enabled = false;
                    Off(members, () => r.Control = Markers(Render(cam, W, H), null));
                    var sc = new SeedCount();
                    var wd = RvWideSeeded(cam, W, H, ctx, new bool[W * H], sc);
                    r.Ran = sc.Ran && wd.ran;
                    r.Block = wd.block; r.Cover = wd.cover; r.Miss = wd.miss;
                    r.Seeds = sc.Seeds; r.Blocks = sc.Blocks; r.BelowK = sc.BelowK; r.Hidden = sc.Hidden;
                    r.Member = sc.Visible + sc.Visible3D + sc.Hidden;
                    MosaicWide.Enabled = false;
                    l.Add(r);
                }
            });
            return l;
        }
    }
}
