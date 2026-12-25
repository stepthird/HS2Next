// The test plugin of the rows UndressCheck.player and UndressRehearsal.player (Phase 7.3, 17.6; CC0-1.0), made from
// Tests/DrapeProbe (7.2): what a command cannot see, by a Stopwatch on the player's main thread and by the app's own classes. One assembly name loads once per
// process: this one is Stp3.Test.UndressPlayerProbe (guid stp3.test.undressplayerprobe, prefix undressplayer.), so it never meets DrapeProbe's.
//   undressplayer.frames      the frame cap: vsync count and target frame rate
//   undressplayer.now         the Stopwatch now (the recorder's clock), the frame
//   undressplayer.rec         the frame recorder (on / off) and undressplayer.rec.take (the rows since the last take): per frame the main thread's time in the
//                             Update phase's scripts, in the LateUpdate phase's scripts (SceneRuntime.LateApply runs there: a session's steps, its commit, the
//                             instance's rebuild after a tear), from the frame's first to its last player-loop system, the follow watch's own time that frame
//                             (ClothPart.WatchTicks), the character's session (mode, steps, stage, ...), the history's count and newest label; with a garment
//                             tracked, its instance (built, torn, tear operations, added vertices), the drawn mesh's triangles and vertices (OW12, 73f) and the
//                             largest particle move from where it was when armed
//   undressplayer.timed       a command run in process (IPluginContext.Request) with a Stopwatch around it
//   undressplayer.garment     a garment's instance and entry: particles, torn, operations, added vertices, native bytes, findings, the entry's drape and grabs
//   undressplayer.frontline   UndressTest's FrontLine: points across the kept garment's front at a height from its centroid (particles, world)
//   undressplayer.pick        UndressTest's particle choices: front, back, bandfront (with the way away), handskin (the right hand's skin), region (o_mnpb), index
//   undressplayer.knees       the main opening's path: where the ring is and where the mid-knees project (OV1's arclength)
//   undressplayer.replay      OW8: ClothTearLog.ReplayOf of the entry's drape on the source arrays and ClothInstance.Rebuild(), each timed, the least of n
//   undressplayer.takeoff     a take-off through StudioOps.UndressTakeOff (cloth.takeoff's own op), the run kept; .state its numbers and its frames
//   undressplayer.makecloth   the panel's «Make cloth» through StudioOps.DrapeMakeCloth (OB7's panel variant); its state in undressplayer.state
//   undressplayer.map.under   MapSurface.Surface at points (the map's height under them)
//   undressplayer.item.lowest an item's lowest drawn point (vertices a triangle references; a skinned renderer baked) and the map's height under it
//   undressplayer.bones       body bones' world positions
//   undressplayer.state       a character's clothes states, items, history, session, still time, grabs and torn garments (the rehearsal's reads)
//   undressplayer.walk.*      OV1p: the five walks' moments in the player with the probe's own cameras, images in memory only: setup, moment (the v / c / m
//                             reading of the lead's 11:30 and 12:07), marks (moments rendered at a take-off's step marks inside the frames, and the frame its
//                             slot turns off), take, end, members (renderers of an item that are or draw a mosaic member); from 73f each v moment also counts the
//                             wide mosaic's seeds itself on the pass's grid (MSeeds: MosaicTest_Seeds' rule) and the seeded pixels' cover and dilation
//   undressplayer.ui.*        the Studio UI: setup, view, panel, el (an element's place and words), spot (a view point on a garment), screen (world -> panel),
//                             ikview / ikgrip (the move gizmo of an IK handle: the axis most perpendicular to the arm and 1 unit of it in panel px), tool,
//                             lasttakeoff (DrapeUndress.LastTakeOff)
// Times are of the calls themselves; nothing here is part of a scene and nothing is saved. Images are never read back to a file; pixels are counted in memory.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.Api.Plugins;
using HS2Next.Api.Unity;
using HS2Next.App;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Panels;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.UIElements;

namespace Stp3.Test.UndressPlayerProbe
{
    public sealed class UndressPlayerProbePlugin : IPlugin
    {
        static SceneRuntime Rt => AppCore.Current.Runtime;
        static StudioOps Ops => AppCore.Current.Ops;
        static ClothPart Part => Rt.GetPart<ClothPart>() ?? throw new InvalidOperationException("no cloth part in this runtime");

        static double Round(double v) => Math.Round(v, 5);
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;
        static float[] A(Vector3 v) => new[] { v.x, v.y, v.z };
        static ExecuteOptions User => new ExecuteOptions { Source = CommandSource.User };

        IPluginContext context;
        PlayerLoopSystem saved;
        bool hooked;

        public void Load(IPluginContext ctx)
        {
            context = ctx;
            var c = ctx.Commands;
            c.Register(new CommandSpec("undressplayer.frames", "The frame cap: vsync count and target frame rate.")
                .Arg("vsync", ArgTypes.Int, "QualitySettings.vSyncCount").Arg("fps", ArgTypes.Int, "Application.targetFrameRate"), a =>
            {
                if (a.Args.Has("vsync")) QualitySettings.vSyncCount = a.Args.Get("vsync", 0);
                if (a.Args.Has("fps")) Application.targetFrameRate = a.Args.Get("fps", -1);
                return new Dictionary<string, object>
                {
                    ["vsync"] = QualitySettings.vSyncCount, ["fps"] = Application.targetFrameRate, ["screen"] = Screen.width + "x" + Screen.height,
                    ["device"] = SystemInfo.graphicsDeviceType.ToString(),
                };
            });
            c.Register(new CommandSpec("undressplayer.now", "The recorder's clock now (Stopwatch ticks) and the frame.").WithFlags(CommandFlags.ReadOnly),
                _ => new Dictionary<string, object> { ["t"] = Stopwatch.GetTimestamp(), ["frequency"] = Stopwatch.Frequency, ["frame"] = Time.frameCount });
            c.Register(new CommandSpec("undressplayer.rec", "Arms (on) or disarms the frame recorder; arming clears its rows.")
                .Arg("on", ArgTypes.Bool, "on or off", required: true).Arg("key", ArgTypes.String, "the character whose session is recorded")
                .Arg("part", ArgTypes.String, "a garment tracked (its part)").Arg("renderer", ArgTypes.String, "the tracked garment's renderer"),
                a => Rec(a.Args.Get("on", false), a.Args.Get("key", ""), a.Args.Get("part", ""), a.Args.Get("renderer", "")));
            c.Register(new CommandSpec("undressplayer.rec.take", "The recorder's rows since the last take, oldest first (then cleared).").WithFlags(CommandFlags.ReadOnly), _ => Take());
            c.Register(new CommandSpec("undressplayer.timed", "Runs a command in process with a Stopwatch around it.")
                .Arg("command", ArgTypes.String, "the command", required: true).Arg("args", ArgTypes.Any, "its arguments (an object)"),
                a => Timed(a.Args.Require<string>("command"), a.Args.Get<object>("args", null)));
            c.Register(GarmentSpec("undressplayer.garment", "A garment's instance and entry: particles, torn, tear operations, added vertices, native bytes, findings, drape, grabs.")
                .WithFlags(CommandFlags.ReadOnly), a => Garment(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(GarmentSpec("undressplayer.frontline", "Points across the kept garment's front at dy from its centroid (UndressTest.FrontLine).")
                .Arg("dy", ArgTypes.Float, "height from the centroid").Arg("half", ArgTypes.Float, "half the line's length").Arg("count", ArgTypes.Int, "points").WithFlags(CommandFlags.ReadOnly),
                a => FrontLine(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("dy", 0f), a.Args.Get("half", 0.5f), a.Args.Get("count", 8)));
            c.Register(GarmentSpec("undressplayer.pick", "A particle by UndressTest's rules: front, back, bandfront, handskin, region, index.")
                .Arg("rule", ArgTypes.String, "front, back, bandfront, handskin, region or index", required: true).Arg("index", ArgTypes.Int, "rule index: the particle")
                .Arg("atLeast", ArgTypes.Float, "handskin: the particle at least this far from the skin point").WithFlags(CommandFlags.ReadOnly),
                a => Pick(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Require<string>("rule"), a.Args.Get("index", -1), a.Args.Get("atLeast", 0f)));
            c.Register(GarmentSpec("undressplayer.knees", "The main opening's path: the ring's arclength and the mid-knees' (OV1).").WithFlags(CommandFlags.ReadOnly),
                a => Knees(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(GarmentSpec("undressplayer.replay", "OW8: the entry's tear log replayed on the source arrays, and the instance rebuilt, each timed (the least of n).")
                .Arg("n", ArgTypes.Int, "repeats"), a => Replay(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("n", 3)));
            c.Register(new CommandSpec("undressplayer.takeoff", "A take-off through StudioOps.UndressTakeOff (cloth.takeoff's op); the run kept for undressplayer.takeoff.state.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true).Arg("item", ArgTypes.Bool, "bake the item")
                .Arg("at", ArgTypes.ArrayOf(ArgTypes.Float), "where to drop it (world)").Arg("action", ArgTypes.Bool, "the panel's action (16 ms a frame)")
                .Arg("settleFrameMs", ArgTypes.Int, "ClothPart.SettleFrameMs while it runs (0: as it is)"),
                a => TakeOff(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("item", true), a.Args.Get("at", new List<float>()), a.Args.Get("action", false),
                             a.Args.Get("settleFrameMs", 0)));
            c.Register(new CommandSpec("undressplayer.takeoff.state", "The kept take-off's numbers, its item and its frames.").WithFlags(CommandFlags.ReadOnly), _ => TakeOffState());
            c.Register(new CommandSpec("undressplayer.makecloth", "The panel's «Make cloth» through StudioOps.DrapeMakeCloth (masks, avoidOthers, the inner flaps when the field is ready).")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true).Arg("renderer", ArgTypes.String, "the renderer"),
                a => MakeCloth(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(new CommandSpec("undressplayer.map.under", "The map's surface under points (MapSurface.Surface).")
                .Arg("points", ArgTypes.ArrayOf(ArgTypes.Float), "x, y, z per point", required: true).Arg("above", ArgTypes.Float, "units above").Arg("below", ArgTypes.Float, "units below")
                .WithFlags(CommandFlags.ReadOnly), a => MapUnder(a.Args.Get("points", new List<float>()), a.Args.Get("above", 0f), a.Args.Get("below", 60f)));
            c.Register(new CommandSpec("undressplayer.item.lowest", "An item's lowest drawn point and the map's height under it.")
                .Arg("item", ArgTypes.String, "the item node", required: true).WithFlags(CommandFlags.ReadOnly), a => ItemLowest(a.Args.Require<string>("item")));
            c.Register(new CommandSpec("undressplayer.bones", "Body bones' world positions.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("names", ArgTypes.ArrayOf(ArgTypes.String), "bone names", required: true).WithFlags(CommandFlags.ReadOnly),
                a => Bones(a.Args.Require<string>("key"), a.Args.Get("names", new List<string>())));
            c.Register(new CommandSpec("undressplayer.state", "A character's clothes states, items, history, session, still time, grabs and torn garments.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => State(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("undressplayer.walk.setup", "OV1p: the character's accessories hidden, the marker checker on the mosaic members' textures, the probe's cameras and light.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => WalkSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("undressplayer.walk.moment", "OV1p: one moment (v, c or m as the lead's 11:30 / 12:07 read them; images in memory).")
                .Arg("label", ArgTypes.String, "the moment's name").Arg("hide", ArgTypes.String, "locate: a renderer name prefix hidden for a second capture of the same frame"),
                a => { var r = Moment(a.Args.Get("label", ""), a.Args.Get("hide", "")); return r; });
            c.Register(new CommandSpec("undressplayer.walk.marks", "OV1p: moments rendered inside the frames of the kept take-off at its step marks, then in the frame its slot turns off.")
                .Arg("marks", ArgTypes.ArrayOf(ArgTypes.String), "label|stage (0 slide, 1 lift, 2 fall)|steps", required: true).Arg("kind", ArgTypes.Int, "the clothes kind (0-7)", required: true)
                .Arg("off", ArgTypes.String, "the label of the moment in the frame the slot turns off"),
                a => WalkMarks(a.Args.Get("marks", new List<string>()), a.Args.Get("kind", 0), a.Args.Get("off", "off")));
            c.Register(new CommandSpec("undressplayer.walk.take", "OV1p: the moments the frames rendered since the last take.").WithFlags(CommandFlags.ReadOnly), _ => WalkTake());
            c.Register(new CommandSpec("undressplayer.walk.end", "OV1p: the members' textures back, the probe's cameras, light and textures destroyed."), _ => WalkEnd());
            c.Register(new CommandSpec("undressplayer.walk.members", "OV5 / OV7: renderers under an item that are a mosaic member of the character, draw a member's material or carry a member's name.")
                .Arg("item", ArgTypes.String, "the item node", required: true).Arg("key", ArgTypes.String, "the character", required: true).WithFlags(CommandFlags.ReadOnly),
                a => Members(a.Args.Require<string>("item"), a.Args.Require<string>("key")));
            c.Register(new CommandSpec("undressplayer.ui.setup", "The layout reset, the character selected, the Drape panel in the left region (420 px), the view on the character's chest.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => UiSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("undressplayer.ui.view", "The view on a bone of the character (default its chest) from a yaw, at a distance.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("bone", ArgTypes.String, "the bone").Arg("yaw", ArgTypes.Float, "180: from the front, 0: from behind")
                .Arg("pitch", ArgTypes.Float, "degrees").Arg("dist", ArgTypes.Float, "units"),
                a => UiView(a.Args.Require<string>("key"), a.Args.Get("bone", ""), a.Args.Get("yaw", 180f), a.Args.Get("pitch", 8f), a.Args.Get("dist", 30f)));
            c.Register(new CommandSpec("undressplayer.ui.panel", "The Drape panel: shown, its garments, the section's status line, the last «Make cloth», the garment's tear values.").WithFlags(CommandFlags.ReadOnly),
                _ => UiPanel());
            c.Register(new CommandSpec("undressplayer.ui.el", "An element (by name, the Drape panel first, then the whole UI; a child by name): shown, its centre in panel px, its text.")
                .Arg("name", ArgTypes.String, "the element's name", required: true).Arg("child", ArgTypes.String, "a child's name").Arg("reveal", ArgTypes.Bool, "unfold its foldouts and scroll to it"),
                a => UiEl(a.Args.Require<string>("name"), a.Args.Get("child", ""), a.Args.Get("reveal", false)));
            c.Register(GarmentSpec("undressplayer.ui.spot", "A view point where the view's pick meets the garment (its particles as candidates, nearest the view's centre first).")
                .Arg("near", ArgTypes.ArrayOf(ArgTypes.Float), "only particles within `within` of this point").Arg("ring", ArgTypes.Bool, "only particles within `within` of the main opening's ring")
                .Arg("within", ArgTypes.Float, "units").Arg("cap", ArgTypes.Int, "view points tried at most").WithFlags(CommandFlags.ReadOnly),
                a => UiSpot(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("near", new List<float>()), a.Args.Get("ring", false),
                            a.Args.Get("within", 0.15f), a.Args.Get("cap", int.MaxValue)));
            c.Register(new CommandSpec("undressplayer.ui.screen", "World points in panel px (the view's projection) and whether the view's element holds them.")
                .Arg("points", ArgTypes.ArrayOf(ArgTypes.Float), "x, y, z per point", required: true).WithFlags(CommandFlags.ReadOnly), a => UiScreen(a.Args.Get("points", new List<float>())));
            c.Register(new CommandSpec("undressplayer.ui.ikview", "The view centred on the selected IK handle's move gizmo at distance 6 (ConstraintTest's path)."), _ => UiIkView());
            c.Register(new CommandSpec("undressplayer.ui.ikgrip", "The move gizmo's axis most perpendicular to the arm: a grip point on it and 1 unit of it in panel px.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("units", ArgTypes.Float, "the drag's length (units)").WithFlags(CommandFlags.ReadOnly),
                a => UiIkGrip(a.Args.Require<string>("key"), a.Args.Get("units", 1f)));
            c.Register(new CommandSpec("undressplayer.ui.tool", "The drape tool's counters and its last result.").WithFlags(CommandFlags.ReadOnly), _ => UiTool());
            c.Register(new CommandSpec("undressplayer.ui.lasttakeoff", "DrapeUndress.LastTakeOff: the panel's last take-off, per instance.").WithFlags(CommandFlags.ReadOnly), _ => LastTakeOff());
            Hook();
        }

        static CommandSpec GarmentSpec(string name, string what) =>
            new CommandSpec(name, what).Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true)
                                       .Arg("renderer", ArgTypes.String, "the renderer; absent: the part's cloth instance with the most particles");

        public void Unload()
        {
            if (hooked) { PlayerLoop.SetPlayerLoop(saved); hooked = false; }
            RestoreSettle();
            try { WalkEnd(); } catch { }
            armed = false;
        }

        // ------------------------------------------------------------ garments

        static ClothInstance Inst(string node, ClothGarmentKey key) => Part.CharaState(node)?.Instances.FirstOrDefault(i => i.Key.Equals(key));

        /// <summary>The garment key of a worn renderer of a part; no renderer: the part's cloth instance with the most particles, else its readable renderer with the most vertices.</summary>
        static ClothGarmentKey KeyOf(string node, string part, string renderer)
        {
            var worn = Part.Worn(node) ?? throw new InvalidOperationException("no worn parts on " + node);
            var p = worn.FirstOrDefault(w => ClothPartKeys.Same(w.Part, part)) ?? throw new InvalidOperationException("no worn part " + part + " on " + node);
            if (!string.IsNullOrEmpty(renderer))
            {
                foreach (var r in p.Renderers) if (string.Equals(r.Renderer, renderer, StringComparison.Ordinal)) return r.Key;
                throw new InvalidOperationException("no worn renderer " + renderer + " of " + part + " on " + node);
            }
            var cs = Part.CharaState(node);
            var built = p.Renderers.Where(r => cs != null && cs.Instances.Any(i => i.Key.Equals(r.Key))).OrderByDescending(r => Inst(node, r.Key)?.Sim?.Graph.ParticleCount ?? 0).FirstOrDefault();
            if (built != null) return built.Key;
            var readable = p.Renderers.Where(r => r.Readable).OrderByDescending(r => r.Vertices).FirstOrDefault();
            return readable?.Key ?? throw new InvalidOperationException("no readable renderer of " + part + " on " + node);
        }

        static ClothInstance Need(string node, ClothGarmentKey key) => Inst(node, key) ?? throw new InvalidOperationException("no cloth instance of " + key.Part + " " + key.Renderer + " on " + node);

        /// <summary>A still instance's world positions now (EN11; a session's while one runs).</summary>
        static Vector3[] Here(string node, ClothGarmentKey key)
        {
            var inst = Need(node, key);
            var x = new Vector3[inst.Sim.Graph.ParticleCount];
            Part.WorldNow(node, key, x);
            return x;
        }

        static bool[] Kept(ClothInstance inst)
        {
            var g = inst.Sim.Graph;
            var r = new bool[g.ParticleCount];
            for (int i = 0; i < r.Length; i++) r[i] = (g.BuildFlags[i] & HS2Next.ClothKernel.ClothFlags.Stray) == 0;
            return r;
        }

        static bool FreeKept(ClothInstance inst, int i)
        {
            var st = inst.Sim.State;
            return (st.Flags[i] & (HS2Next.ClothKernel.ClothFlags.Stray | HS2Next.ClothKernel.ClothFlags.Frozen)) == 0 && st.InvMass[i] > 0f;
        }

        static CharaRealization Chara(string node) => Rt.FindChara(node) ?? throw new InvalidOperationException("no character " + node);

        static (Vector3 fwd, Vector3 right) Axes(string node)
        {
            var t = Chara(node).Root.transform;
            return (t.forward, t.right);
        }

        static ClothPartEntry Entry(string node, ClothGarmentKey key) => Ops.ClothBlock(node)?.Find(key);

        static ClothDrape DrapeOf(string node, ClothGarmentKey key)
        {
            var e = Entry(node, key);
            var b = e?.Drape != null ? Rt.Model.File?.Res?.Get(e.Drape) : null;
            return b != null && ClothBlobs.TryReadDrape(b, out var d, out _) ? d : null;
        }

        static object Garment(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Inst(node, key);
            var e = Entry(node, key);
            var r = new Dictionary<string, object>
            {
                ["part"] = key.Part, ["renderer"] = key.Renderer, ["built"] = inst?.Sim != null, ["drape"] = e?.Drape, ["grabs"] = e?.Grabs.Count ?? 0, ["frame"] = Time.frameCount,
            };
            if (inst != null)
            {
                r["particles"] = inst.Sim?.Graph.ParticleCount ?? 0;
                r["torn"] = inst.IsTorn;
                r["operations"] = inst.TearOperations;
                r["added"] = inst.AddedVertices;
                r["sourceVertices"] = inst.SourceVertexCount;
                // (7.3a, the lead's ruling of 2026-11-13) the garment's source mean edge as the «Cut» click's rule reads it (StudioOps.UndressCutClick: a mesh
                // hole when the hole's radius >= UndressMeshHoleEdges x this), for OP13_4c's size
                r["meanEdge"] = StudioOps.UndressMeanEdge(Part.SourceMesh(node, key));
                r["meshHoleEdges"] = StudioOps.UndressMeshHoleEdges;
                r["bytes"] = inst.Bytes;
                r["simBytes"] = inst.Sim?.Bytes ?? 0;
                r["copyVertices"] = inst.Copy ? inst.Copy.vertexCount : 0;
                long tris = 0;
                if (inst.Copy) for (int s = 0; s < inst.Copy.subMeshCount; s++) tris += (long)inst.Copy.GetIndexCount(s) / 3;
                r["copyTriangles"] = tris;
                r["findings"] = inst.Findings.ToList();
            }
            return r;
        }

        static object FrontLine(string node, string part, string renderer, float dy, float half, int count)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var x = Here(node, key);
            var (fwd, right) = Axes(node);
            var kc = Kept(inst);
            var cen = Vector3.zero;
            int n = 0;
            for (int i = 0; i < x.Length; i++) if (kc[i]) { cen += x[i]; n++; }
            cen /= Math.Max(1, n);
            int front = 0;
            float best = float.NegativeInfinity;
            for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - (cen.y + dy)) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; front = i; } }
            // SurfaceLine: the kept particle nearest each of count points from a to b, each once in a row
            var a = x[front] - right * half;
            var b = x[front] + right * half;
            var pts = new List<float[]>();
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                var q = Vector3.Lerp(a, b, i / (float)(count - 1));
                int bi = -1;
                float bd = float.PositiveInfinity;
                for (int p = 0; p < x.Length; p++) { if (!kc[p]) continue; float d = (x[p] - q).sqrMagnitude; if (d < bd) { bd = d; bi = p; } }
                if (bi < 0 || bi == last) continue;
                last = bi;
                pts.Add(A(x[bi]));
            }
            return new Dictionary<string, object> { ["points"] = pts, ["front"] = front, ["renderer"] = key.Renderer, ["particles"] = x.Length };
        }

        static Vector3 SkinNear(string node, string bone, out Vector3 bonePos)
        {
            var t = AdvancedPoseResolver.Resolve(Chara(node), bone);
            bonePos = t ? t.position : Vector3.zero;
            var f = Part.CharaState(node)?.Field;
            Vector3 p = bonePos;
            for (int i = 0; i < 12 && f != null; i++)
            {
                if (!f.Sample(p, out float d, out var g) || Mathf.Abs(d) < 1e-3f) break;
                float gl = Unity.Mathematics.math.length(g);
                if (gl < 1e-9f) break;
                p -= (Vector3)(g / gl) * d;
            }
            return p;
        }

        static object Pick(string node, string part, string renderer, string rule, int index, float atLeast)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var x = Here(node, key);
            var kc = Kept(inst);
            var (fwd, _) = Axes(node);
            var r = new Dictionary<string, object> { ["rule"] = rule, ["renderer"] = key.Renderer, ["particles"] = x.Length };
            int best = -1;
            switch (rule)
            {
                case "front":
                {
                    // UndressTest.FrontParticle: the free kept particle farthest along +z at 30-60 % of the garment's height
                    float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                    for (int i = 0; i < x.Length; i++) { lo = Math.Min(lo, x[i].y); hi = Math.Max(hi, x[i].y); }
                    float y0 = lo + 0.3f * (hi - lo), y1 = lo + 0.6f * (hi - lo), bz = float.NegativeInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!FreeKept(inst, i) || x[i].y < y0 || x[i].y > y1) continue; if (x[i].z > bz) { bz = x[i].z; best = i; } }
                    break;
                }
                case "back":
                {
                    float bb = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f < bb) { bb = f; best = i; } }
                    break;
                }
                case "bandfront":
                {
                    var row = Part.Openings(node, key)?.FirstOrDefault(o => o.Main) ?? throw new InvalidOperationException("no main opening of " + key.Renderer);
                    var hips = Chara(node).Context.BodyBones["cf_J_Hips"].position;
                    best = row.Particles.OrderByDescending(i => Vector3.Dot(x[i] - hips, fwd)).First();
                    r["away"] = A(Vector3.ProjectOnPlane(x[best] - hips, Vector3.up).normalized);
                    r["band"] = row.Particles.Length;
                    break;
                }
                case "handskin":
                {
                    var skin = SkinNear(node, ClothPart.HandR, out var hand);
                    float bd = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!FreeKept(inst, i)) continue; float d = Vector3.Distance(x[i], skin); if (d >= atLeast && d < bd) { bd = d; best = i; } }
                    var ht = AdvancedPoseResolver.Resolve(Chara(node), ClothPart.HandR);
                    r["skin"] = A(skin);
                    r["hand"] = A(hand);
                    r["skinOffset"] = ht ? A(ht.InverseTransformPoint(skin)) : null;
                    r["start"] = Round(bd);
                    break;
                }
                case "region":
                {
                    var focus = Focus(Chara(node).Context) ?? throw new InvalidOperationException("no mosaic member o_mnpb");
                    var c = HS2Next.Chara.Mosaic.MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid);
                    float bd = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i]) continue; float d = Vector3.Distance(x[i], c); if (d < bd) { bd = d; best = i; } }
                    r["centre"] = A(c);
                    r["distance"] = Round(bd);
                    break;
                }
                case "index":
                    best = index >= 0 && index < x.Length ? index : -1;
                    break;
                default:
                    throw new ArgumentException("rule is front, back, bandfront, handskin, region or index");
            }
            if (best < 0) throw new InvalidOperationException("no particle for the rule " + rule);
            r["particle"] = best;
            r["at"] = A(x[best]);
            return r;
        }

        static object Knees(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var row = Part.Openings(node, key)?.FirstOrDefault(o => o.Main) ?? throw new InvalidOperationException("no main opening of " + key.Renderer);
            var cr = Chara(node);
            var kl = AdvancedPoseResolver.Resolve(cr, "cf_J_LegLow01_L");
            var kr = AdvancedPoseResolver.Resolve(cr, "cf_J_LegLow01_R");
            float uk = row.ProjectOnPath((kl.position + kr.position) * 0.5f);
            return new Dictionary<string, object>
            {
                ["name"] = row.Name, ["kind"] = row.Kind, ["index"] = row.Index, ["pathAt"] = Round(row.PathAt), ["knees"] = Round(uk), ["total"] = Round(uk - row.PathAt),
                ["remaining"] = Round(row.Remaining), ["band"] = row.Particles?.Length ?? 0,
            };
        }

        static object Replay(string node, string part, string renderer, int n)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var d = DrapeOf(node, key) ?? throw new InvalidOperationException("no drape on the entry of " + key.Renderer);
            double replay = double.PositiveInfinity, rebuild = double.PositiveInfinity;
            string code = null, why = null;
            int added = -1;
            for (int k = 0; k < Math.Max(1, n); k++)
            {
                var sw = Stopwatch.StartNew();
                var t = ClothTearLog.ReplayOf(d, inst.SourceArrays, out code, out why);
                replay = Math.Min(replay, Ms(sw));
                if (t == null) break;
                added = t.AddedVertices;
            }
            var all = new List<double>();
            for (int k = 0; k < Math.Max(1, n); k++)
            {
                var sw = Stopwatch.StartNew();
                inst.Rebuild();
                double ms = Ms(sw);
                all.Add(Round(ms));
                rebuild = Math.Min(rebuild, ms);
            }
            return new Dictionary<string, object>
            {
                ["replayMs"] = Round(replay), ["code"] = code, ["why"] = why, ["added"] = added, ["operations"] = d.Tear?.Operations.Count ?? 0, ["rebuildMs"] = Round(rebuild), ["rebuilds"] = all,
                ["torn"] = inst.IsTorn, ["particles"] = inst.Sim?.Graph.ParticleCount ?? 0,
            };
        }

        // ------------------------------------------------------------ the frame recorder (player-loop systems around the script phases)

        struct UpdateBegin { }
        struct UpdateEnd { }
        struct LateBegin { }
        struct LateEnd { }
        struct FrameBegin { }
        struct FrameEnd { }

        static bool armed;
        static string recKey = "";
        static ClothGarmentKey? recGarment;
        static Vector3[] recX0, recX;
        static long tFrame, tUpd, tLate, updTicks, lateTicks, watch0;
        static readonly List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();

        void Hook()
        {
            saved = PlayerLoop.GetCurrentPlayerLoop();
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var top = loop.subSystemList;
            for (int i = 0; i < top.Length; i++)
            {
                var phase = top[i];
                var list = new List<PlayerLoopSystem>(phase.subSystemList ?? new PlayerLoopSystem[0]);
                if (i == 0) list.Insert(0, new PlayerLoopSystem { type = typeof(FrameBegin), updateDelegate = OnFrameBegin });
                if (i == top.Length - 1) list.Add(new PlayerLoopSystem { type = typeof(FrameEnd), updateDelegate = OnFrameEnd });
                for (int k = 0; k < list.Count; k++)
                {
                    var t = list[k].type;
                    if (t == typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate))
                    {
                        list.Insert(k, new PlayerLoopSystem { type = typeof(UpdateBegin), updateDelegate = () => { if (armed) tUpd = Stopwatch.GetTimestamp(); } });
                        list.Insert(k + 2, new PlayerLoopSystem { type = typeof(UpdateEnd), updateDelegate = () => { if (armed) updTicks = Stopwatch.GetTimestamp() - tUpd; } });
                        k += 2;
                    }
                    else if (t == typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate))
                    {
                        list.Insert(k, new PlayerLoopSystem { type = typeof(LateBegin), updateDelegate = () => { if (armed) tLate = Stopwatch.GetTimestamp(); } });
                        list.Insert(k + 2, new PlayerLoopSystem { type = typeof(LateEnd), updateDelegate = () => { if (armed) lateTicks = Stopwatch.GetTimestamp() - tLate; } });
                        k += 2;
                    }
                }
                phase.subSystemList = list.ToArray();
                top[i] = phase;
            }
            loop.subSystemList = top;
            PlayerLoop.SetPlayerLoop(loop);
            hooked = true;
        }

        static void OnFrameBegin()
        {
            if (!armed) return;
            tFrame = Stopwatch.GetTimestamp();
            updTicks = lateTicks = 0;
            watch0 = ClothPart.WatchTicks;
        }

        static void OnFrameEnd()
        {
            // the frame's row first (its times end here), then the kept take-off's frame (OV2's moments render there, outside every timed span)
            try { RecordFrame(); }
            finally
            {
                try { TakeOffFrame(); }
                catch (Exception e)
                {
                    toError = e.GetType().Name + ": " + e.Message;
                    if (toRun == null || toRun.Done) RestoreSettle();
                }
            }
        }

        static void RecordFrame()
        {
            if (!armed) return;
            long now = Stopwatch.GetTimestamp();
            var row = new Dictionary<string, object>
            {
                ["f"] = Time.frameCount, ["t"] = now, ["upd"] = Round(Ms(updTicks)), ["late"] = Round(Ms(lateTicks)), ["frame"] = Round(Ms(now - tFrame)),
                ["dt"] = Round(Time.unscaledDeltaTime * 1000.0), ["watch"] = Round(Ms(ClothPart.WatchTicks - watch0)),
            };
            try
            {
                var undo = AppCore.Current.Session?.Commands?.UndoList;
                if (undo != null) { row["undos"] = undo.Count; row["top"] = undo.Count > 0 ? undo[0].Label : null; }
            }
            catch (Exception e) { row["historyError"] = e.GetType().Name; }
            if (!string.IsNullOrEmpty(recKey))
            {
                try
                {
                    var p = Part;
                    var s = p.SessionOf(recKey);
                    if (s != null)
                        row["sess"] = new Dictionary<string, object>
                        {
                            ["mode"] = s.Mode, ["steps"] = s.Steps, ["relaxing"] = s.Relaxing, ["scripted"] = s.Scripted, ["stage"] = s.Stage, ["progress"] = Round(s.Progress),
                            ["catchingUp"] = s.CatchingUp, ["automatic"] = s.Automatic, ["endless"] = s.Endless,
                        };
                    row["busy"] = p.Busy(recKey).ToString();
                    row["takingOff"] = DrapeUndress.TakingOff(recKey);
                    row["follows"] = p.CharaState(recKey)?.FollowsBegun ?? -1;
                    if (recGarment != null)
                    {
                        var inst = Inst(recKey, recGarment.Value);
                        row["built"] = inst?.Sim != null;
                        if (inst?.Sim != null)
                        {
                            row["ops"] = inst.TearOperations;
                            row["added"] = inst.AddedVertices;
                            var drawn = inst.Copy;      // the mesh the renderer draws (OW12, 73f: its triangles and vertices per frame; no allocation)
                            if (drawn)
                            {
                                long tri = 0;
                                for (int sm = 0; sm < drawn.subMeshCount; sm++) tri += (long)drawn.GetIndexCount(sm) / 3;
                                row["tris"] = tri; row["verts"] = drawn.vertexCount;
                            }
                            int n = inst.Sim.Graph.ParticleCount;
                            if (recX == null || recX.Length != n) recX = new Vector3[n];
                            p.WorldNow(recKey, recGarment.Value, recX);
                            float most = 0f;
                            if (recX0 != null) for (int i = 0; i < n && i < recX0.Length; i++) most = Math.Max(most, (recX[i] - recX0[i]).sqrMagnitude);
                            row["moved"] = Round(Math.Sqrt(most));
                        }
                    }
                }
                catch (Exception e) { row["error"] = e.GetType().Name + ": " + e.Message; }
            }
            rows.Add(row);
            if (rows.Count > 20000) rows.RemoveAt(0);
        }

        static object Rec(bool on, string key, string part, string renderer)
        {
            // the garment is resolved first: a bad garment errors with the recorder untouched
            ClothGarmentKey? g = null;
            Vector3[] x0 = null;
            if (on && !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(part))
            {
                var k = KeyOf(key, part, renderer);
                g = k;
                if (Inst(key, k)?.Sim != null) x0 = Here(key, k);
            }
            if (on)
            {
                // the frame's first system already ran unarmed: the baselines start now, so the arming frame's row covers the rest of that frame only
                long now = Stopwatch.GetTimestamp();
                tFrame = tUpd = tLate = now;
                updTicks = lateTicks = 0;
                watch0 = ClothPart.WatchTicks;
                rows.Clear();
            }
            armed = on;
            recKey = key ?? "";
            recGarment = g;
            recX0 = x0;
            recX = null;
            return new Dictionary<string, object> { ["armed"] = armed, ["key"] = recKey, ["garment"] = recGarment?.Renderer, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp() };
        }

        static object Take()
        {
            var l = new List<Dictionary<string, object>>(rows);
            rows.Clear();
            return new Dictionary<string, object> { ["rows"] = l, ["frame"] = Time.frameCount, ["frequency"] = Stopwatch.Frequency, ["now"] = Stopwatch.GetTimestamp() };
        }

        // ------------------------------------------------------------ a command timed in process

        object Timed(string cmd, object args)
        {
            var sw = Stopwatch.StartNew();
            var reply = context.Request(cmd, args);
            double ms = Ms(sw);
            return new Dictionary<string, object> { ["ms"] = Round(ms), ["ok"] = reply.Ok, ["reply"] = reply.Json, ["code"] = reply.Code };
        }

        // ------------------------------------------------------------ take-offs (OB7, OV2's marks) and «Make cloth»

        static TakeOffRun toRun;
        static string toKey, toError;
        static int toSettleSaved = -1, toKind = -1, toAfterDone;
        static long toT0;
        static readonly List<Dictionary<string, object>> toFrames = new List<Dictionary<string, object>>();
        static readonly List<(string label, int stage, int at)> marks = new List<(string, int, int)>();
        static int markNext;
        static string markOff;
        static bool markArmed, markOffDone;
        static readonly List<Dictionary<string, object>> markRows = new List<Dictionary<string, object>>();

        static object TakeOff(string node, string part, bool item, List<float> at, bool action, int settleMs)
        {
            if (toRun != null && !toRun.Done) throw new InvalidOperationException("a take-off of the probe runs already");
            Vector3? at3 = at != null && at.Count == 3 ? new Vector3(at[0], at[1], at[2]) : (Vector3?)null;
            RestoreSettle();
            if (settleMs > 0) { toSettleSaved = ClothPart.SettleFrameMs; ClothPart.SettleFrameMs = settleMs; }
            toFrames.Clear();
            toError = null;
            toAfterDone = 0;
            OpResult r;
            try { r = Ops.UndressTakeOff(node, part, null, item, at3, -1, action, null, User); }
            catch { RestoreSettle(); throw; }
            if (!r.Ok || !(r.Value is TakeOffRun run))
            {
                RestoreSettle();
                return new Dictionary<string, object> { ["started"] = false, ["code"] = r.Code, ["error"] = r.Message };
            }
            toRun = run;
            toKey = node;
            toT0 = Stopwatch.GetTimestamp();
            return new Dictionary<string, object> { ["started"] = true, ["frame"] = Time.frameCount, ["t"] = toT0, ["done"] = run.Done };
        }

        static void RestoreSettle()
        {
            if (toSettleSaved >= 0) { ClothPart.SettleFrameMs = toSettleSaved; toSettleSaved = -1; }
        }

        static int ClothesState(string node, int kind) =>
            (Rt.Model.Find(node)?.State as CharaNodeState)?.State.Clothes is int[] c && kind >= 0 && kind < c.Length ? c[kind] : -1;

        /// <summary>Each frame's end: the kept take-off's counters and stage; OV2's moments at their marks and in the frame the slot turns off.</summary>
        static void TakeOffFrame()
        {
            if (toRun == null) return;
            var rs = toRun.Result;
            if (toFrames.Count < 20000 && (toAfterDone == 0 || !toRun.Done))
                toFrames.Add(new Dictionary<string, object>
                {
                    ["f"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(), ["stage"] = toKey != null ? Part.SessionOf(toKey)?.Stage : null, ["slide"] = rs?.SlideSteps ?? 0,
                    ["lift"] = rs?.LiftSteps ?? 0, ["fall"] = rs?.FallSteps ?? 0, ["done"] = toRun.Done,
                });
            if (markArmed && rs != null)
            {
                while (markNext < marks.Count && (marks[markNext].stage == 0 ? rs.SlideSteps : marks[markNext].stage == 1 ? rs.LiftSteps : rs.FallSteps) >= marks[markNext].at)
                {
                    markRows.Add(Moment($"{marks[markNext].label} (steps {rs.SlideSteps}/{rs.LiftSteps}/{rs.FallSteps}{(toRun.Done ? ", after D" : "")})"));
                    markNext++;
                }
            }
            if (!toRun.Done) return;
            toAfterDone++;
            if (markArmed && !markOffDone)
            {
                if (ClothesState(toKey, toKind) == 2 || toAfterDone > 30)
                {
                    for (; markNext < marks.Count; markNext++) markRows.Add(Moment(marks[markNext].label + " (not reached before the end)"));
                    var m = Moment(markOff + (ClothesState(toKey, toKind) == 2 ? "" : " (the slot not off after 30 frames)"));
                    m["offFrame"] = toAfterDone;
                    markRows.Add(m);
                    markOffDone = true;
                    markArmed = false;
                }
                else return;
            }
            RestoreSettle();
        }

        static object TakeOffState()
        {
            var run = toRun;
            if (run == null) return new Dictionary<string, object> { ["run"] = false };
            var rs = run.Result;
            var made = rs?.StageD?.Value as TakeOffMade;
            var inst = new List<object>();
            if (rs != null)
                foreach (var x in rs.Instances)
                    inst.Add(new Dictionary<string, object>
                    {
                        ["renderer"] = x.Renderer, ["slide"] = x.Slide, ["lift"] = x.Lift, ["fall"] = x.Fall, ["stuck"] = x.Stuck, ["stuckAt"] = x.StuckAt, ["settled"] = x.Settled,
                        ["forced"] = x.Forced, ["asideForward"] = Round(x.AsideForward), ["fallFrom"] = Round(x.FallFrom), ["fallTo"] = Round(x.FallTo), ["lowest"] = Round(x.Lowest),
                        ["moves"] = x.Moves.ToList(),
                    });
            return new Dictionary<string, object>
            {
                ["run"] = true, ["done"] = run.Done, ["code"] = run.ErrorCode, ["error"] = run.Error, ["probeError"] = toError, ["t0"] = toT0, ["frequency"] = Stopwatch.Frequency,
                ["slide"] = rs?.SlideSteps ?? 0, ["lift"] = rs?.LiftSteps ?? 0, ["fall"] = rs?.FallSteps ?? 0, ["settled"] = rs?.Settled ?? false, ["stuck"] = rs?.Stuck ?? false,
                ["stuckAt"] = rs?.StuckAt, ["forced"] = rs?.Forced ?? 0, ["openingsForced"] = rs?.OpeningsForced.ToList(), ["renderers"] = rs?.Renderers.ToList(),
                ["leftOut"] = rs?.LeftOut.ToList(), ["crossed"] = rs?.Crossed?.ToList(), ["cancelled"] = rs?.Cancelled ?? false, ["instances"] = inst,
                ["item"] = made?.Item, ["itemName"] = made?.Name, ["unavailable"] = made?.Unavailable, ["stageD"] = rs?.StageD == null ? null : (rs.StageD.Ok ? "ok" : rs.StageD.Code + " " + rs.StageD.Message),
                ["frames"] = toFrames.ToList(),
            };
        }

        static DrapeMakeResult lastMake;

        static object MakeCloth(string node, string part, string renderer)
        {
            var r = Ops.DrapeMakeCloth(node, part, string.IsNullOrEmpty(renderer) ? null : renderer, true, true, User);
            lastMake = r.Value as DrapeMakeResult;
            if (!r.Ok) throw new BridgeException(r.Code ?? BridgeCodes.Internal, "«Make cloth» refused: " + r.Message);
            return new Dictionary<string, object> { ["flaps"] = lastMake?.Flaps.Count ?? 0 };
        }

        // ------------------------------------------------------------ the map and items (OB7)

        static object MapUnder(List<float> pts, float above, float below)
        {
            var ms = HS2Next.Scenes.Runtime.MapSurface.Of(Rt);
            var outRows = new List<object>();
            for (int i = 0; i + 2 < pts.Count; i += 3)
            {
                bool ok = ms.Surface(new Vector3(pts[i], pts[i + 1], pts[i + 2]), out var hit, above, below);
                outRows.Add(new Dictionary<string, object> { ["hit"] = ok, ["height"] = ok ? Round(hit.Height) : (double?)null, ["source"] = hit.Source });
            }
            return new Dictionary<string, object> { ["loaded"] = ms.Loaded, ["rows"] = outRows };
        }

        /// <summary>UndressTest.ItemDrawn: the drawn points (vertices a triangle references) of an item's renderers, world, as drawn now; the lowest.</summary>
        static object ItemLowest(string item)
        {
            var holder = Rt.FindItem(item)?.HolderObject ?? throw new InvalidOperationException("no item " + item);
            int triangles = 0;
            var lowest = new Vector3(float.NaN, float.PositiveInfinity, float.NaN);
            var names = new List<string>();
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                Mesh m = null;
                bool baked = false;
                if (r is SkinnedMeshRenderer s && s.sharedMesh) { m = new Mesh(); s.BakeMesh(m, true); baked = true; }
                else if (r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh) m = mf.sharedMesh;
                if (!m) continue;
                names.Add(r.name);
                var v = m.vertices;
                var used = new bool[v.Length];
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var t = m.GetTriangles(sm);
                    triangles += t.Length / 3;
                    foreach (int i in t) used[i] = true;
                }
                var M = baked ? Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one) : r.transform.localToWorldMatrix;
                for (int i = 0; i < v.Length; i++)
                {
                    if (!used[i]) continue;
                    var w = M.MultiplyPoint3x4(v[i]);
                    if (w.y < lowest.y) lowest = w;
                }
                if (baked) UnityEngine.Object.Destroy(m);
            }
            var res = new Dictionary<string, object> { ["renderers"] = names, ["triangles"] = triangles, ["holder"] = A(holder.transform.position) };
            if (float.IsPositiveInfinity(lowest.y)) { res["lowest"] = null; return res; }
            res["lowest"] = A(lowest);
            bool ok = HS2Next.Scenes.Runtime.MapSurface.Of(Rt).Surface(lowest + Vector3.up, out var hit, 0f, 60f);
            res["mapHit"] = ok;
            res["mapHeight"] = ok ? Round(hit.Height) : (double?)null;
            res["mapSource"] = hit.Source;
            return res;
        }

        static object Bones(string node, List<string> names)
        {
            var cr = Chara(node);
            var r = new Dictionary<string, object>();
            foreach (var n in names)
            {
                var t = AdvancedPoseResolver.Resolve(cr, n);
                r[n] = t ? A(t.position) : null;
            }
            r["feet"] = Round(ClothFloor.FeetOf(cr));
            r["root"] = A(cr.Root.transform.position);
            r["forward"] = A(cr.Root.transform.forward);
            return r;
        }

        static object State(string node)
        {
            var model = Rt.Model;
            var items = model.PreOrder().Where(n => n.Kind == NodeKind.Item).Select(n => n.Id).ToList();
            var undo = AppCore.Current.Session?.Commands?.UndoList;
            var redo = AppCore.Current.Session?.Commands?.RedoList;
            var p = Part;
            var s = p.SessionOf(node);
            var grabs = new List<object>();
            foreach (var g in p.Grabs(node) ?? new List<DrapeGrabRow>())
                grabs.Add(new Dictionary<string, object> { ["renderer"] = g.Renderer, ["grab"] = g.Grab, ["target"] = g.Target?.Kind, ["bone"] = g.Target?.Bone, ["reach"] = g.Reach, ["vertex"] = g.Vertex });
            var inst = new List<object>();
            foreach (var i in p.CharaState(node)?.Instances ?? new List<ClothInstance>())
                inst.Add(new Dictionary<string, object> { ["part"] = i.Key.Part, ["renderer"] = i.Key.Renderer, ["operations"] = i.TearOperations, ["added"] = i.AddedVertices, ["torn"] = i.IsTorn });
            return new Dictionary<string, object>
            {
                ["clothes"] = (model.Find(node)?.State as CharaNodeState)?.State.Clothes, ["items"] = items, ["undos"] = undo?.Count ?? -1, ["top"] = undo != null && undo.Count > 0 ? undo[0].Label : null,
                ["redos"] = redo?.Count ?? -1, ["session"] = s == null ? null : new Dictionary<string, object> { ["mode"] = s.Mode, ["stage"] = s.Stage, ["steps"] = s.Steps, ["automatic"] = s.Automatic },
                ["busy"] = p.Busy(node).ToString(), ["takingOff"] = DrapeUndress.TakingOff(node), ["still"] = Round(p.StillFor(node)), ["plays"] = p.Plays(node),
                ["field"] = p.DrapeField(node, true).State, ["grabs"] = grabs, ["instances"] = inst, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(),
                ["makeDone"] = lastMake == null ? (bool?)null : lastMake.Flaps.All(x => x.Done),
            };
        }

        // ------------------------------------------------------------ OV1p: the walks in the player's real frames, images in memory only
        // The procedure of MosaicTest_Undress.cs (UndressRender.Moment) with DrapeProbe's cameras: the member o_mnpb seen from the best of nine directions at 16 units,
        // 960 x 540, its footprint; the reading of the lead's 11:30 and 12:07: (c) covered: footprint 0 in all nine views and 0 marker pixels in the whole frame;
        // (m) marker only: a footprint above 0 and under 150 px and 0 marker pixels in the whole frame; (v) visible: footprint >= 150 px, the marker pixels in
        // the footprint with the mosaic drawn and the positive control (the members on a plain unlit material), and (b) the wide pass off against on (blocks and
        // mixed cells on the group's grid; the coverage view is Editor-only). A moment that is none of these is not judged.

        const int MW = 960, MH = 540, MLeast = 150;
        const float MView = 16f, MFov = 23f;
        static readonly int UnlitId = Shader.PropertyToID("_HS2MosaicUnlit");
        static readonly List<UnityEngine.Object> mTrash = new List<UnityEngine.Object>();
        static readonly List<(Material m, Texture t)> mSaved = new List<(Material, Texture)>();
        static Camera camA, camB;
        static Light mLight;
        static Texture2D mMarker, mYellow;
        static string mKey;
        static bool mWide = true;
        static Vector3 mLocalView;
        static int mMoments;

        static T MKeep<T>(T o) where T : UnityEngine.Object { mTrash.Add(o); return o; }

        static HS2Next.Chara.CharaContext Ctx(string key) => Rt.FindChara(key)?.Context ?? throw new InvalidOperationException("no built character " + key);

        static HS2Next.Chara.Mosaic.MosaicMember Focus(HS2Next.Chara.CharaContext ctx) =>
            HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx)?.Members.FirstOrDefault(m => m.Renderer && m.Renderer.name == "o_mnpb");

        static Camera MCam(bool post)
        {
            var go = MKeep(new GameObject("undressprobe_mosaic_cam"));
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = MFov; cam.nearClipPlane = 0.3f; cam.farClipPlane = 2000f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.25f, 0.3f, 1f);
            cam.allowHDR = true; cam.allowMSAA = false;
            var urp = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urp.renderPostProcessing = post;
            urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            urp.renderShadows = false;
            return cam;
        }

        static Texture2D MFlat(Color32 c)
        {
            var t = MKeep(new Texture2D(4, 4, TextureFormat.RGBA32, false));
            t.SetPixels32(Enumerable.Repeat(c, 16).ToArray());
            t.Apply();
            return t;
        }

        static Texture2D MChecker(int size, int shift)
        {
            var skin = new Color32(222, 170, 150, 255);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = ((x >> shift) & 1) == 0 && ((y >> shift) & 1) == 0 ? new Color32(0, 255, 0, 255) : skin;
            var t = MKeep(new Texture2D(size, size, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear });
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Renders the camera into a linear half-float target and reads it back in memory.</summary>
        static Color[] MRender(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            cam.targetTexture = null;
            var req = UnityEngine.Rendering.AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAHalf);
            req.WaitForCompletion();
            try
            {
                // a failed read-back is an error, not a black image the judges would count as data
                if (req.hasError) throw new InvalidOperationException("the read-back failed");
                var px = new Color[w * h];
                var d = req.GetData<ushort>();
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(Mathf.HalfToFloat(d[4 * i]), Mathf.HalfToFloat(d[4 * i + 1]), Mathf.HalfToFloat(d[4 * i + 2]), Mathf.HalfToFloat(d[4 * i + 3]));
                return px;
            }
            finally
            {
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        static void MAim(Camera cam, Vector3 target, Vector3 dir)
        {
            cam.transform.position = target + dir.normalized * MView;
            cam.transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
            if (mLight) mLight.transform.rotation = cam.transform.rotation * Quaternion.Euler(10f, 0f, 0f);
        }

        /// <summary>The members drawn flat with <paramref name="tex"/> (texture mode, the unlit test view; post-processing and the wide pass off).</summary>
        static Color[] MFlatRender(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, Texture tex)
        {
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = urp.renderPostProcessing, wide = HS2Next.MosaicWide.Enabled;
            urp.renderPostProcessing = false; HS2Next.MosaicWide.Enabled = false;
            var keep = new List<(Material m, Texture t, Vector2 sc, Vector2 of, float mode, Color c)>();
            foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                {
                    if (!mat || keep.Exists(x => x.m == mat)) continue;
                    keep.Add((mat, mat.GetTexture("_MainTex"), mat.GetTextureScale("_MainTex"), mat.GetTextureOffset("_MainTex"), mat.GetFloat("_MosaicMode"), mat.GetColor("_Color")));
                    mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero);
                    mat.SetFloat("_MosaicMode", 1f); mat.SetColor("_Color", Color.white);
                }
            Shader.SetGlobalFloat(UnlitId, 1f);
            try { return MRender(cam, w, h); }
            finally
            {
                foreach (var x in keep)
                {
                    x.m.SetTexture("_MainTex", x.t); x.m.SetTextureScale("_MainTex", x.sc); x.m.SetTextureOffset("_MainTex", x.of);
                    x.m.SetFloat("_MosaicMode", x.mode); x.m.SetColor("_Color", x.c);
                }
                Shader.SetGlobalFloat(UnlitId, 0f); urp.renderPostProcessing = post; HS2Next.MosaicWide.Enabled = wide;
            }
        }

        static Texture2D sYellow, sCyan, sBlack, sWhite;

        /// <summary>The 73f rule's constants as the player has them (MosaicLayerPass.Theta, MosaicWidePass.SeedK; read by name so the probe builds against any
        /// player; -1 when the player has none).</summary>
        static float MConst(string type, string field)
        {
            var t = typeof(HS2Next.MosaicWideFeature).Assembly.GetType("HS2Next." + type);
            var f = t?.GetField(field, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return f != null ? Convert.ToSingle(f.GetValue(null)) : -1f;
        }

        /// <summary>The members drawn flat, each with the texture <paramref name="of"/> gives it (the unlit test view; post-processing and the wide pass off).</summary>
        static Color[] MKindRender(Camera cam, int w, int h, List<HS2Next.Chara.Mosaic.MosaicMember> members, Func<HS2Next.Chara.Mosaic.MosaicMember, Texture> of)
        {
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = urp.renderPostProcessing, wide = HS2Next.MosaicWide.Enabled;
            urp.renderPostProcessing = false; HS2Next.MosaicWide.Enabled = false;
            var keep = new List<(Material m, Texture t, Vector2 sc, Vector2 of, float mode, Color c)>();
            foreach (var mm in members)
            {
                var tex = of(mm);
                foreach (var mat in mm.Renderer.sharedMaterials)
                {
                    if (!mat || keep.Exists(x => x.m == mat)) continue;
                    keep.Add((mat, mat.GetTexture("_MainTex"), mat.GetTextureScale("_MainTex"), mat.GetTextureOffset("_MainTex"), mat.GetFloat("_MosaicMode"), mat.GetColor("_Color")));
                    mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero);
                    mat.SetFloat("_MosaicMode", 1f); mat.SetColor("_Color", Color.white);
                }
            }
            Shader.SetGlobalFloat(UnlitId, 1f);
            try { return MRender(cam, w, h); }
            finally
            {
                foreach (var x in keep)
                {
                    x.m.SetTexture("_MainTex", x.t); x.m.SetTextureScale("_MainTex", x.sc); x.m.SetTextureOffset("_MainTex", x.of);
                    x.m.SetFloat("_MosaicMode", x.mode); x.m.SetColor("_Color", x.c);
                }
                Shader.SetGlobalFloat(UnlitId, 0f); urp.renderPostProcessing = post; HS2Next.MosaicWide.Enabled = wide;
            }
        }

        static void MOff(List<Renderer> rs, Action a)
        {
            var saved = rs.Select(r => r.forceRenderingOff).ToList();
            foreach (var r in rs) r.forceRenderingOff = true;
            try { a(); }
            finally { for (int i = 0; i < rs.Count; i++) rs[i].forceRenderingOff = saved[i]; }
        }

        /// <summary>(73f) The judge's classification as MosaicTest.SurfaceBySpec has it: o_mnpa or o_mnpb as a skinned member of the character's body
        /// object (not the body renderer itself) is on the body's surface; every other member is 3D (not the product's BodySurface flag).</summary>
        static bool MSurfaceBySpec(HS2Next.Chara.Mosaic.MosaicMember m, HS2Next.Chara.CharaContext owner)
        {
            if (owner == null || !owner.Body || m == null || !(m.Renderer is SkinnedMeshRenderer s) || s == owner.BodyRenderer) return false;
            if (!s.transform.IsChildOf(owner.Body.transform)) return false;
            string n = s.name.Replace("(Clone)", "").Replace("(Instance)", "").Trim();
            return n == "o_mnpa" || n == "o_mnpb";
        }

        /// <summary>(73f, M's "For the integration" (1)) The seeds of the wide mosaic by the judge's own count, as MosaicTest_Seeds.SeededPixels counts them, on
        /// the grid (block, anchor) of the pass's first group: the members flat with the character's blended renderers off (surface yellow, 3D cyan), flat black
        /// and flat white with them on (opacity 1 - the largest channel of white - black; at least Theta = not visible), the surface members alone (every other
        /// renderer and the 3D members off). A block seeds when it holds a visible 3D member pixel, or when its visible surface-member pixels are at least SeedK
        /// of the surface members' own pixels in it.</summary>
        static Dictionary<string, object> MSeeds(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, float block, Vector2 anchor, out bool[] seededPx)
        {
            seededPx = null;
            float theta = MConst("MosaicLayerPass", "Theta"), k = MConst("MosaicWidePass", "SeedK");
            var res = new Dictionary<string, object> { ["theta"] = theta, ["k"] = k };
            if (theta < 0 || k < 0) { res["error"] = "the player has no 73f constants (MosaicLayerPass.Theta / MosaicWidePass.SeedK)"; return res; }
            if (!sYellow) { sYellow = MFlat(new Color32(255, 255, 0, 255)); sCyan = MFlat(new Color32(0, 255, 255, 255)); sBlack = MFlat(new Color32(0, 0, 0, 255)); sWhite = MFlat(new Color32(255, 255, 255, 255)); }
            var members = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Where(m => m != null && m.Renderer).ToList();
            var blended = ctx.Root.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m) && r.sharedMaterials.Where(m => m).All(m => m.renderQueue > 2500)).ToList();
            Color[] kinds = null, alone = null;
            MOff(blended, () => kinds = MKindRender(cam, w, h, members, m => MSurfaceBySpec(m, ctx) ? sYellow : sCyan));
            var black = MKindRender(cam, w, h, members, m => sBlack);
            var white = MKindRender(cam, w, h, members, m => sWhite);
            var memberRs = new HashSet<Renderer>(members.Select(m => m.Renderer));
            var others = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => !memberRs.Contains(r)).ToList();
            others.AddRange(members.Where(m => !MSurfaceBySpec(m, ctx)).Select(m => m.Renderer));
            MOff(others, () => alone = MKindRender(cam, w, h, members, m => sYellow));
            bool Yellow(Color c) => c.r > 0.9f && c.g > 0.9f && c.b < 0.1f;
            bool Cyan(Color c) => c.r < 0.1f && c.g > 0.9f && c.b > 0.9f;
            float B = Mathf.Max(1f, block);
            var vis = new Dictionary<long, int>(); var all = new Dictionary<long, int>(); var v3 = new Dictionary<long, int>();
            var keyOf = new long[w * h];
            var visibleAt = new bool[w * h];
            int hidden = 0, visible = 0, visible3 = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    long key = ((long)Mathf.FloorToInt((x + 0.5f - anchor.x) / B) << 32) ^ (uint)Mathf.FloorToInt((y + 0.5f - anchor.y) / B);
                    keyOf[i] = key;
                    bool s = Yellow(kinds[i]), t = Cyan(kinds[i]);
                    if (Yellow(alone[i])) all[key] = all.TryGetValue(key, out var a0) ? a0 + 1 : 1;
                    if (!s && !t) continue;
                    float opacity = 1f - Mathf.Max(white[i].r - black[i].r, Mathf.Max(white[i].g - black[i].g, white[i].b - black[i].b));
                    if (opacity >= theta) { hidden++; continue; }
                    visibleAt[i] = true;
                    if (t) { visible3++; v3[key] = v3.TryGetValue(key, out var a1) ? a1 + 1 : 1; }
                    else { visible++; vis[key] = vis.TryGetValue(key, out var a2) ? a2 + 1 : 1; }
                }
            int blocks = 0, seeds = 0, seeds3 = 0, below = 0;
            var seededKeys = new HashSet<long>();
            foreach (var key in vis.Keys.Concat(v3.Keys).Distinct())
            {
                blocks++;
                if (v3.ContainsKey(key)) { seeds++; seeds3++; seededKeys.Add(key); continue; }
                int f = all.TryGetValue(key, out var ff) ? ff : 0;
                if (vis[key] >= k * f) { seeds++; seededKeys.Add(key); } else below++;
            }
            seededPx = new bool[w * h];
            for (int i = 0; i < seededPx.Length; i++) seededPx[i] = visibleAt[i] && seededKeys.Contains(keyOf[i]);
            res["memberBlocks"] = blocks; res["seeds"] = seeds; res["seeds3D"] = seeds3; res["belowK"] = below;
            res["visible"] = visible; res["visible3D"] = visible3; res["hidden"] = hidden; res["layers"] = blended.Count;
            return res;
        }

        static bool[] MErode(bool[] m, int w, int h, int r)
        {
            var o = new bool[m.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool all = true;
                    for (int dy = -r; dy <= r && all; dy++)
                        for (int dx = -r; dx <= r && all; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            all = xx >= 0 && yy >= 0 && xx < w && yy < h && m[yy * w + xx];
                        }
                    o[y * w + x] = all;
                }
            return o;
        }

        static bool[] MFootprint(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, int erode)
        {
            var fp = MFlatRender(cam, w, h, ctx, mYellow).Select(c => c.r > 0.9f && c.g > 0.9f && c.b < 0.1f).ToArray();
            return erode > 0 ? MErode(fp, w, h, erode) : fp;
        }

        static bool IsMarker(Color c) => c.g > 0.08f && c.g > 1.5f * Mathf.Max(c.r, c.b);
        static int Markers(Color[] px, bool[] mask) { int n = 0; for (int i = 0; i < px.Length; i++) if ((mask == null || mask[i]) && IsMarker(px[i])) n++; return n; }

        static void HideAccessories(HS2Next.Chara.CharaContext ctx)
        {
            if (ctx?.Accessories == null) return;
            foreach (var a in ctx.Accessories) if (a?.Object && a.Object.activeSelf) a.Object.SetActive(false);
        }

        static object WalkSetup(string key)
        {
            WalkEnd();
            var ctx = Ctx(key);
            HideAccessories(ctx);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var focus = Focus(ctx) ?? throw new InvalidOperationException("no mosaic member o_mnpb");
            mKey = key;
            mMoments = 0;
            mWide = HS2Next.MosaicWide.Enabled;
            var hips = ctx.BodyBones["cf_J_Hips"];
            mLocalView = Quaternion.Inverse(hips.rotation) * new Vector3(0f, -.8f, .6f).normalized;
            mYellow = MFlat(new Color32(255, 255, 0, 255));
            mMarker = MChecker(2048, 5);
            MarkerOn(ctx);
            var lg = MKeep(new GameObject("undressprobe_mosaic_light"));
            mLight = lg.AddComponent<Light>();
            mLight.type = LightType.Directional; mLight.intensity = 1f; mLight.color = Color.white; mLight.shadows = LightShadows.None;
            HS2Next.RenderingLayers.ApplyToLight(mLight);
            lg.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            camA = MCam(false);
            camB = MCam(true);
            return new Dictionary<string, object> { ["members"] = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Count, ["focus"] = focus.Renderer.name, ["materials"] = mSaved.Count };
        }

        /// <summary>The marker checker on the members' own textures (again at each moment: a rebuild between moments brings its own materials).</summary>
        static void MarkerOn(HS2Next.Chara.CharaContext ctx)
        {
            foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != mMarker)
                    {
                        if (!mSaved.Exists(x => x.m == mat)) mSaved.Add((mat, mat.GetTexture("_MainTex")));
                        mat.SetTexture("_MainTex", mMarker);
                    }
        }

        static object WalkEnd()
        {
            foreach (var (m, t) in mSaved) if (m) m.SetTexture("_MainTex", t);
            mSaved.Clear();
            if (mKey != null) HS2Next.MosaicWide.Enabled = mWide;
            Shader.SetGlobalFloat(UnlitId, 0f);
            foreach (var o in mTrash) if (o) UnityEngine.Object.Destroy(o);
            mTrash.Clear();
            camA = camB = null; mLight = null; mMarker = mYellow = null; mKey = null;
            markArmed = false;
            return new Dictionary<string, object> { ["ended"] = true };
        }

        static object WalkMarks(List<string> list, int kind, string off)
        {
            if (mKey == null || !camA) throw new InvalidOperationException("undressplayer.walk.setup first");
            if (toRun != null && !toRun.Done) throw new InvalidOperationException("a take-off of the probe runs: the marks belong to the next one");
            // the marks belong to the next undressplayer.takeoff: the last run is let go so that its final counters meet no mark
            RestoreSettle();
            toRun = null;
            marks.Clear();
            foreach (var s in list)
            {
                var p = s.Split('|');
                if (p.Length != 3) throw new ArgumentException("a mark is label|stage|steps: " + s);
                marks.Add((p[0], int.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), int.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)));
            }
            markNext = 0;
            markOff = off;
            markOffDone = false;
            markArmed = true;
            toKind = kind;
            return new Dictionary<string, object> { ["marks"] = marks.Count, ["kind"] = kind };
        }

        static object WalkTake()
        {
            var l = new List<Dictionary<string, object>>(markRows);
            markRows.Clear();
            return new Dictionary<string, object> { ["rows"] = l, ["armed"] = markArmed, ["offDone"] = markOffDone, ["next"] = markNext };
        }

        static Dictionary<string, object> Moment(string label, string hide = "")
        {
            if (mKey == null || !camA) throw new InvalidOperationException("undressplayer.walk.setup first");
            var ctx = Ctx(mKey);
            HideAccessories(ctx);
            MarkerOn(ctx);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var row = new Dictionary<string, object> { ["frame"] = Time.frameCount, ["label"] = label, ["i"] = mMoments++ };
            var focus = Focus(ctx);
            if (focus == null) { row["kind"] = "n"; row["why"] = "no member o_mnpb"; return row; }
            var hips = ctx.BodyBones["cf_J_Hips"];
            bool wide0 = HS2Next.MosaicWide.Enabled;
            try
            {
                var c = HS2Next.Chara.Mosaic.MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid);
                var n = (hips.rotation * mLocalView).normalized;
                var ax = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
                var ay = Vector3.Cross(n, ax);
                float c4 = Mathf.Cos(40f * Mathf.Deg2Rad), s4 = Mathf.Sin(40f * Mathf.Deg2Rad), c7 = Mathf.Cos(70f * Mathf.Deg2Rad), s7 = Mathf.Sin(70f * Mathf.Deg2Rad);
                var views = new[] { n, (c4 * n + s4 * ax).normalized, (c4 * n - s4 * ax).normalized, (c4 * n + s4 * ay).normalized, (c4 * n - s4 * ay).normalized,
                                    (c7 * n + s7 * ax).normalized, (c7 * n - s7 * ax).normalized, (c7 * n + s7 * ay).normalized, (c7 * n - s7 * ay).normalized };
                int best = 0, most = -1;
                for (int v = 0; v < views.Length; v++)
                {
                    MAim(camA, c, views[v]);
                    int half = MFootprint(camA, MW / 2, MH / 2, ctx, 0).Count(b => b);
                    if (half > most) { most = half; best = v; }
                }
                MAim(camA, c, views[best]);
                MAim(camB, c, views[best]);
                HS2Next.MosaicWide.Enabled = false;
                MRender(camA, MW, MH);
                var fp = MFootprint(camA, MW, MH, ctx, 1);
                int fpn = fp.Count(b => b);
                row["view"] = best; row["footprint"] = fpn; row["most"] = most;
                if (fpn == 0 && most == 0)
                {
                    // (c) covered in all nine views: the whole frame read with the marker on the members
                    int mk0 = Markers(MRender(camA, MW, MH), null);
                    row["kind"] = "c"; row["markers"] = mk0;
                    return row;
                }
                if (fpn < MLeast)
                {
                    // (m) marker only: the member shows but too small for the control; the whole frame read
                    int mk1 = Markers(MRender(camA, MW, MH), null);
                    row["kind"] = mk1 == 0 ? "m" : "n"; row["markers"] = mk1;
                    if (mk1 != 0) row["why"] = "a footprint under 150 px with marker pixels in the frame";
                    return row;
                }
                row["kind"] = "v";
                // (a) the marker in the footprint; the positive control with the members on a plain unlit material
                int mk = Markers(MRender(camA, MW, MH), fp);
                var plainShader = Shader.Find("HS2Next/Unlit/Texture") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("no unlit shader for the control");
                var plain = MKeep(new Material(plainShader));
                plain.SetTexture("_MainTex", mMarker);
                if (plain.HasProperty("_BaseMap")) { plain.SetTexture("_BaseMap", mMarker); plain.SetColor("_BaseColor", Color.white); }
                var keep = new List<(Renderer r, Material[] m)>();
                foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                {
                    keep.Add((mm.Renderer, mm.Renderer.sharedMaterials));
                    mm.Renderer.sharedMaterials = Enumerable.Repeat(plain, mm.Renderer.sharedMaterials.Length).ToArray();
                }
                int ctrl;
                HS2Next.MosaicWide.Enabled = false;
                try { ctrl = Markers(MRender(camA, MW, MH), fp); }
                finally { foreach (var (r, m) in keep) r.sharedMaterials = m; }
                row["markers"] = mk; row["control"] = ctrl;
                // (b) the wide pass off against on in camB's view (post-processing on)
                var fpb = MFootprint(camB, MW, MH, ctx, 0);
                row["visible"] = fpb.Count(v => v);
                HS2Next.MosaicWide.Enabled = false;
                var offPx = MRender(camB, MW, MH);
                HS2Next.MosaicWide.Enabled = true;
                int e0 = HS2Next.MosaicWideFeature.EnqueuedCount;
                var onPx = MRender(camB, MW, MH);
                bool ran = HS2Next.MosaicWideFeature.EnqueuedCount > e0 && HS2Next.MosaicWideFeature.LastGroups.Count > 0;
                row["ran"] = ran;
                row["groups"] = HS2Next.MosaicWideFeature.LastGroups.Count;
                if (!ran) { row["blocks"] = 0; row["mixed"] = 0; row["changed"] = 0; return row; }
                var g = HS2Next.MosaicWideFeature.LastGroups[0];
                float B = g.Block;
                var sets = new Dictionary<long, HashSet<Color>>();
                var changedAt = new bool[offPx.Length];
                int changed = 0;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        int i = y * MW + x;
                        if (offPx[i] == onPx[i]) continue;
                        changed++;
                        changedAt[i] = true;
                        long kx = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        long k = kx * 1000000 + ky;
                        if (!sets.TryGetValue(k, out var set)) sets[k] = set = new HashSet<Color>();
                        set.Add(onPx[i]);
                    }
                int ir = Mathf.CeilToInt(1.5f * B), dil = 0, dilChanged = 0;
                float r2 = 1.5f * B * 1.5f * B;
                var seen = new bool[offPx.Length];
                int fpCovered = 0;
                for (int i = 0; i < fpb.Length; i++) if (fpb[i] && changedAt[i]) fpCovered++;
                row["fpCovered"] = fpCovered;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        if (!fpb[y * MW + x]) continue;
                        for (int dy = -ir; dy <= ir; dy++)
                            for (int dx = -ir; dx <= ir; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                int j = yy * MW + xx;
                                if (seen[j]) continue;
                                seen[j] = true;
                                dil++;
                                if (changedAt[j]) dilChanged++;
                            }
                    }
                row["block"] = Math.Round(B, 3); row["blocks"] = sets.Count; row["mixed"] = sets.Values.Count(s => s.Count > 1); row["changed"] = changed;
                row["dilated"] = dil; row["dilatedChanged"] = dilChanged;
                // 73f: the judge's own seeds on the pass's grid; the seeded member px and their 1.5-block dilation against the wide pass's changed px
                var sd = MSeeds(camB, MW, MH, ctx, B, g.Anchor, out var seededPx);
                if (seededPx != null)
                {
                    int sPx = 0, sCov = 0, sDil = 0, sDilCov = 0;
                    var sSeen = new bool[seededPx.Length];
                    for (int y = 0; y < MH; y++)
                        for (int x = 0; x < MW; x++)
                        {
                            if (!seededPx[y * MW + x]) continue;
                            sPx++;
                            if (changedAt[y * MW + x]) sCov++;
                            for (int dy = -ir; dy <= ir; dy++)
                                for (int dx = -ir; dx <= ir; dx++)
                                {
                                    int xx = x + dx, yy = y + dy;
                                    if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                    int j = yy * MW + xx;
                                    if (sSeen[j]) continue;
                                    sSeen[j] = true; sDil++;
                                    if (changedAt[j]) sDilCov++;
                                }
                        }
                    sd["seededPx"] = sPx; sd["seededCovered"] = sCov; sd["seededDilated"] = sDil; sd["seededDilatedCovered"] = sDilCov;
                }
                row["seeds"] = sd;
                if (!string.IsNullOrEmpty(hide)) row["hide"] = Locate(ctx, hide, fpb, seen, changedAt, offPx);
                return row;
            }
            catch (Exception e) { row["kind"] = "n"; row["why"] = e.GetType().Name + ": " + e.Message; return row; }
            finally { HS2Next.MosaicWide.Enabled = wide0; }
        }

        /// <summary>(the lead's ruling on OV1p, locate) The same frame captured again in camB with the renderers whose name starts with <paramref name="prefix"/>
        /// hidden (forceRenderingOff, put back at once; images in memory only): the dilated footprint of that capture and its coverage, the first capture's dilated
        /// set covered in it, and of the first capture's uncovered margin px (dilated, not footprint, not changed) how many the hidden renderers had drawn (their
        /// colour with the wide pass off differs) and their distance to the first footprint (px).</summary>
        static Dictionary<string, object> Locate(HS2Next.Chara.CharaContext ctx, string prefix, bool[] fp1, bool[] dil1, bool[] changed1, Color[] off1)
        {
            var hidden = ctx.Root.GetComponentsInChildren<Renderer>(true).Where(r => r && r.name.StartsWith(prefix, StringComparison.Ordinal) && !r.forceRenderingOff).ToList();
            var res = new Dictionary<string, object> { ["prefix"] = prefix, ["hidden"] = hidden.Select(r => r.name).ToList() };
            bool wide0 = HS2Next.MosaicWide.Enabled;
            try
            {
                foreach (var r in hidden) r.forceRenderingOff = true;
                var fp2 = MFootprint(camB, MW, MH, ctx, 0);
                HS2Next.MosaicWide.Enabled = false;
                var off2 = MRender(camB, MW, MH);
                HS2Next.MosaicWide.Enabled = true;
                int e0 = HS2Next.MosaicWideFeature.EnqueuedCount;
                var on2 = MRender(camB, MW, MH);
                bool ran2 = HS2Next.MosaicWideFeature.EnqueuedCount > e0 && HS2Next.MosaicWideFeature.LastGroups.Count > 0;
                var ch2 = new bool[off2.Length];
                for (int i = 0; i < off2.Length; i++) ch2[i] = off2[i] != on2[i];
                float B = ran2 ? HS2Next.MosaicWideFeature.LastGroups[0].Block : 0f;
                int ir = Mathf.CeilToInt(1.5f * B), dil2 = 0, dil2Ch = 0, fp2n = 0, fp2Cov = 0;
                float r2 = 1.5f * B * 1.5f * B;
                var seen2 = new bool[off2.Length];
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        if (!fp2[y * MW + x]) continue;
                        fp2n++;
                        if (ch2[y * MW + x]) fp2Cov++;
                        for (int dy = -ir; dy <= ir; dy++)
                            for (int dx = -ir; dx <= ir; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                int j = yy * MW + xx;
                                if (seen2[j]) continue;
                                seen2[j] = true; dil2++;
                                if (ch2[j]) dil2Ch++;
                            }
                    }
                int dil1n = 0, dil1In2 = 0, fp1Unc = 0;
                var fpPts = new List<(int x, int y)>();
                for (int i = 0; i < fp1.Length; i++)
                {
                    if (fp1[i]) { fpPts.Add((i % MW, i / MW)); if (!changed1[i]) fp1Unc++; }
                    if (dil1[i]) { dil1n++; if (ch2[i]) dil1In2++; }
                }
                int margin = 0, drawn = 0;
                var dist = new List<double>();
                for (int i = 0; i < fp1.Length; i++)
                {
                    if (!dil1[i] || fp1[i] || changed1[i]) continue;
                    margin++;
                    if (off1[i] != off2[i]) drawn++;
                    int x = i % MW, y = i / MW;
                    double best = double.MaxValue;
                    foreach (var (fx, fy) in fpPts) { double d = (fx - x) * (fx - x) + (fy - y) * (fy - y); if (d < best) best = d; }
                    dist.Add(Math.Sqrt(best));
                }
                dist.Sort();
                res["ran"] = ran2; res["block"] = Math.Round(B, 3);
                res["footprint"] = fp2n; res["fpCovered"] = fp2Cov; res["dilated"] = dil2; res["dilatedChanged"] = dil2Ch;
                res["firstDilated"] = dil1n; res["firstDilatedCovered"] = dil1In2; res["firstFootprintUncovered"] = fp1Unc;
                res["margin"] = margin; res["marginDrawnByHidden"] = drawn;
                res["marginDist"] = dist.Count == 0 ? null : new List<double> { Math.Round(dist[0], 2), Math.Round(dist[dist.Count / 2], 2), Math.Round(dist[dist.Count - 1], 2) };
            }
            finally
            {
                foreach (var r in hidden) if (r) r.forceRenderingOff = false;
                HS2Next.MosaicWide.Enabled = wide0;
            }
            return res;
        }

        /// <summary>MosaicTest.UndressMembersIn: renderers under the item that are a member of the character's set, draw a member's material or carry a member's name.</summary>
        static object Members(string item, string key)
        {
            var root = Rt.FindItem(item)?.HolderObject;
            var l = new List<string>();
            var ctx = Ctx(key);
            var set = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members;
            if (root)
            {
                var names = new HashSet<string>(set.Where(m => m.Renderer).Select(m => m.Renderer.name), StringComparer.Ordinal) { "o_mnpa", "o_mnpb", "cm_o_dan00", "cm_o_dan_f", "o_dankon", "o_dan_f", "o_gomu" };
                var mats = new HashSet<Material>(set.Where(m => m.Renderer).SelectMany(m => m.Renderer.sharedMaterials).Where(x => x));
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (set.Any(m => m.Renderer == r) || names.Contains(r.name) || r.sharedMaterials.Any(x => x && mats.Contains(x))) l.Add(r.name);
            }
            return new Dictionary<string, object> { ["item"] = item, ["found"] = (bool)root, ["members"] = l, ["setSize"] = set.Count };
        }

        // ------------------------------------------------------------ the UI (session U and the rehearsal)

        static UiContext Ui => UiHost.Current?.Context ?? throw new InvalidOperationException("no UI in this player (started with -noUi?)");
        static DrapeTool Tool => UiHost.Current?.Context?.Tools?.Current as DrapeTool;

        static void View(UiContext ui, string key, string bone, float yaw, float pitch, float dist)
        {
            var bones = Rt.FindChara(key).Context.BodyBones;
            Vector3 at;
            if (!string.IsNullOrEmpty(bone) && bones.TryGetValue(bone, out var bt)) at = bt.position;
            else at = bones.TryGetValue("cf_J_Spine02", out var b) ? b.position : bones["cf_J_Hips"].position;
            ui.Viewport.Camera.SetView(at, new Vector3(pitch, yaw, 0), dist, 23);
            ui.Viewport.Camera.Flush();
        }

        static object UiSetup(string key)
        {
            var ui = Ui;
            ui.Shell.ResetLayout();
            ui.Ops.Select(new[] { key });
            ui.Tool = GizmoTool.Select;
            DrapeUiModule.Show(ui);
            ui.Shell.MovePanel(DrapeUiModule.PanelId, HS2Next.UI.Core.LayoutRegions.Left);
            ui.Shell.ShowPanel(DrapeUiModule.PanelId);
            ui.Shell.SetSize(ui.Shell.Regions[HS2Next.UI.Core.LayoutRegions.Left], 420f);
            View(ui, key, "", 180f, 8f, 30f);
            return new Dictionary<string, object> { ["panel"] = DrapePanel.Current != null, ["frame"] = Time.frameCount };
        }

        static object UiView(string key, string bone, float yaw, float pitch, float dist)
        {
            View(Ui, key, bone, yaw, pitch, dist);
            return new Dictionary<string, object> { ["frame"] = Time.frameCount };
        }

        static bool Visible(UnityEngine.UIElements.VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            for (var x = e; x != null; x = x.hierarchy.parent) if (x.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None) return false;
            return e.worldBound.width > 0;
        }

        static object UiPanel()
        {
            var ui = Ui;
            var p = DrapePanel.Current;
            var r = new Dictionary<string, object> { ["exists"] = p != null, ["shown"] = DrapeUiModule.PanelShown(ui), ["visible"] = Visible(p) };
            if (p == null) return r;
            r["garments"] = p.Garments.Select(g => g.Key.Part + " " + g.Key.Renderer).ToList();
            r["status"] = p.Undress?.StatusText;
            r["statusChanges"] = p.Undress?.StatusChanges ?? -1;
            r["makeDone"] = p.LastMake == null ? (bool?)null : p.LastMake.Flaps.All(x => x.Done);
            r["tearable"] = p.GarmentValues?.Tearable;
            r["tearLimit"] = p.GarmentValues?.TearLimit;
            return r;
        }

        static object UiEl(string name, string child, bool reveal)
        {
            var root = UiHost.Current?.Root ?? throw new InvalidOperationException("no UI");
            UnityEngine.UIElements.VisualElement e = DrapePanel.Current?.Q(name) ?? root.Q(name);
            if (e != null && !string.IsNullOrEmpty(child)) e = e.Q(child);
            if (e != null && reveal)
            {
                for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent)
                {
                    if (x is UnityEngine.UIElements.Foldout f && !f.value) f.value = true;
                    if (x is UnityEngine.UIElements.ScrollView sv) sv.ScrollTo(e);
                }
            }
            var r = new Dictionary<string, object> { ["name"] = name, ["found"] = e != null };
            if (e == null) return r;
            var wb = e.worldBound;
            r["visible"] = Visible(e);
            r["enabled"] = e.enabledInHierarchy;
            r["display"] = e.style.display.value != UnityEngine.UIElements.DisplayStyle.None;
            r["x"] = wb.center.x; r["y"] = wb.center.y; r["w"] = wb.width; r["h"] = wb.height;
            r["text"] = (e as UnityEngine.UIElements.TextElement)?.text ?? e.Q<UnityEngine.UIElements.TextElement>()?.text;
            if (e is UnityEngine.UIElements.Toggle t) r["value"] = t.value;
            return r;
        }

        static object UiSpot(string node, string part, string renderer, List<float> near, bool ring, float within, int cap)
        {
            var ui = Ui;
            var vp = ui.Viewport;
            var key = KeyOf(node, part, renderer);
            var x = Here(node, key);
            int[] ringIdx = null;
            if (ring) ringIdx = Part.Openings(node, key)?.FirstOrDefault(o => o.Main)?.Particles ?? throw new InvalidOperationException("no main opening of " + key.Renderer);
            Vector3? nearP = near != null && near.Count == 3 ? new Vector3(near[0], near[1], near[2]) : (Vector3?)null;
            bool Where(Vector3 p)
            {
                if (nearP != null && Vector3.Distance(p, nearP.Value) > within) return false;
                if (ringIdx != null && !ringIdx.Any(i => i < x.Length && (x[i] - p).magnitude < within)) return false;
                return true;
            }
            var wb = vp.Element.worldBound;
            var panel = UiHost.Current.Root.panel;
            var filter = new ToolPickFilter { CharactersOnly = true };
            int stride = Math.Max(1, x.Length / 400);
            var pts = new List<Vector3>();
            for (int i = 0; i < x.Length; i += stride) if (Where(x[i])) pts.Add(x[i]);
            var centre = wb.center;
            int inView = 0;
            var hits = new Dictionary<string, int>();
            foreach (var w in pts.OrderBy(w => (((Vector2)vp.Gizmo.ToPanel(w)) - centre).sqrMagnitude))
            {
                var p = (Vector2)vp.Gizmo.ToPanel(w);
                if (!wb.Contains(p) || panel.Pick(p) != vp.Element) continue;
                if (++inView > cap) break;
                var hit = ui.Tools.Pick(vp.RayAt(p), filter);
                string hn = !hit.Hit ? "miss" : hit.Renderer ? hit.Renderer.name : "?";
                hits[hn] = hits.TryGetValue(hn, out int hk) ? hk + 1 : 1;
                if (!hit.Hit || !Part.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) || !h.Key.Equals(key)) continue;
                if (!Where(hit.Point)) continue;
                return new Dictionary<string, object> { ["found"] = true, ["x"] = p.x, ["y"] = p.y, ["world"] = A(hit.Point), ["tried"] = inView, ["hits"] = hits, ["candidates"] = pts.Count };
            }
            var top = panel.Pick(centre);
            int inRect = 0, onView = 0;
            Vector2 first = pts.Count > 0 ? (Vector2)vp.Gizmo.ToPanel(pts[0]) : Vector2.zero;
            foreach (var w in pts) { var p = (Vector2)vp.Gizmo.ToPanel(w); if (wb.Contains(p)) { inRect++; if (panel.Pick(p) == vp.Element) onView++; } }
            var cam = vp.Camera;
            return new Dictionary<string, object> { ["found"] = false, ["tried"] = inView, ["hits"] = hits, ["candidates"] = pts.Count,
                                                    ["centreElement"] = top == null ? null : (top.name + " (" + top.GetType().Name + ")"), ["viewport"] = vp.Element.name,
                                                    ["rect"] = new[] { wb.x, wb.y, wb.width, wb.height }, ["inRect"] = inRect, ["onView"] = onView,
                                                    ["first"] = new[] { first.x, first.y }, ["firstWorld"] = pts.Count > 0 ? A(pts[0]) : null,
                                                    ["camera"] = cam == null ? null : cam.ToString() };
        }

        static object UiScreen(List<float> pts)
        {
            var vp = Ui.Viewport;
            var wb = vp.Element.worldBound;
            var l = new List<object>();
            for (int i = 0; i + 2 < pts.Count; i += 3)
            {
                var p = (Vector2)vp.Gizmo.ToPanel(new Vector3(pts[i], pts[i + 1], pts[i + 2]));
                l.Add(new Dictionary<string, object> { ["x"] = p.x, ["y"] = p.y, ["inView"] = wb.Contains(p) });
            }
            return new Dictionary<string, object> { ["points"] = l };
        }

        static object UiIkView()
        {
            var ui = Ui;
            var vp = ui.Viewport;
            var gz = vp.Gizmo;
            var cam = vp.ViewCamera;
            gz.Build(UiHost.Current.GizmoPass, cam);
            var cv = vp.Camera.Current;
            vp.Camera.SetView(gz.PivotWorld, new Vector3(cv.Rot.X, cv.Rot.Y, cv.Rot.Z), 6, cv.Fov);
            vp.Camera.Flush();
            return new Dictionary<string, object> { ["pivot"] = A(gz.PivotWorld), ["frame"] = Time.frameCount };
        }

        static object UiIkGrip(string key, float units)
        {
            var ui = Ui;
            var vp = ui.Viewport;
            var gz = vp.Gizmo;
            var cam = vp.ViewCamera;
            gz.Build(UiHost.Current.GizmoPass, cam);
            var cr = Chara(key);
            var hand = AdvancedPoseResolver.Resolve(cr, "cf_J_Hand_R");
            var armUp = AdvancedPoseResolver.Resolve(cr, "cf_J_ArmUp00_R");
            var arm = armUp && hand ? hand.position - armUp.position : Vector3.right;
            var armDir = arm.sqrMagnitude > 1e-8f ? arm.normalized : Vector3.right;
            int axisIndex = -1;
            float bestDot = 2f;
            for (int i = 0; i < 3; i++)
            {
                var ax = gz.Axes * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
                float dd = Mathf.Abs(Vector3.Dot(ax, armDir));
                if (dd < bestDot) { bestDot = dd; axisIndex = i; }
            }
            var axisW = gz.Axes * (axisIndex == 0 ? Vector3.right : axisIndex == 1 ? Vector3.up : Vector3.forward);
            bool vertical = Mathf.Abs(axisW.y) >= Mathf.Abs(axisW.x) && Mathf.Abs(axisW.y) >= Mathf.Abs(axisW.z);
            float sgn = vertical ? (axisW.y > 0f ? -1f : 1f) : (Vector3.Dot(axisW, cam.transform.position - gz.PivotWorld) >= 0f ? 1f : -1f);
            var dir = axisW * sgn;
            Vector2 grip = default;
            bool found = false;
            var vb = vp.Element.worldBound;
            foreach (float f in new[] { 0.9f, 0.75f, 0.6f, 0.45f, 0.3f })
            {
                Vector2 q = vp.Gizmo.ToPanel(gz.PivotWorld + axisW * (gz.LengthWorld * f));
                var hh = gz.HitTest(q);
                if (hh.Kind != HS2Next.UI.Gizmos.HandleKind.MoveAxis || hh.Axis != axisIndex || !vb.Contains(q)) continue;
                grip = q;
                found = true;
                break;
            }
            Vector2 d1 = (Vector2)vp.Gizmo.ToPanel(gz.PivotWorld + dir * units) - (Vector2)vp.Gizmo.ToPanel(gz.PivotWorld);
            return new Dictionary<string, object>
            {
                ["found"] = found, ["x"] = grip.x, ["y"] = grip.y, ["dx"] = d1.x, ["dy"] = d1.y, ["axis"] = axisIndex, ["cosToArm"] = Round(bestDot), ["dir"] = A(dir),
                ["pivot"] = A(gz.PivotWorld), ["hand"] = hand ? A(hand.position) : null, ["dragging"] = gz.Dragging,
            };
        }

        static object UiTool()
        {
            var t = Tool;
            if (t == null) return new Dictionary<string, object> { ["running"] = false };
            var lr = t.LastResult;
            return new Dictionary<string, object>
            {
                ["running"] = true, ["mode"] = t.Mode, ["pressing"] = t.Pressing, ["claimed"] = t.Claimed, ["depth"] = Round(t.Depth), ["status"] = t.StatusText, ["refusal"] = t.RefusalText,
                ["grabTarget"] = t.LastGrabTarget, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(),
                ["last"] = lr == null ? null : new Dictionary<string, object>
                {
                    ["mode"] = lr.Mode, ["steps"] = lr.Steps, ["moved"] = Round(lr.Moved), ["splits"] = lr.Splits, ["added"] = lr.Added, ["clipped"] = lr.Clipped, ["removed"] = lr.Removed,
                    ["pieces"] = lr.Pieces, ["committed"] = lr.Committed, ["cancelled"] = lr.Cancelled,
                },
            };
        }

        static object LastTakeOff()
        {
            var rs = DrapeUndress.LastTakeOff;
            if (rs == null) return new Dictionary<string, object> { ["last"] = false };
            return new Dictionary<string, object>
            {
                ["last"] = true, ["slide"] = rs.SlideSteps, ["lift"] = rs.LiftSteps, ["fall"] = rs.FallSteps, ["forced"] = rs.Forced, ["renderers"] = rs.Renderers.ToList(), ["leftOut"] = rs.LeftOut.ToList(),
                ["instances"] = rs.Instances.Select(x => (object)(x.Renderer + " " + x.Slide + "/" + x.Lift + "/" + x.Fall)).ToList(),
            };
        }
    }
}
