// The test plugin of the rows TearLookCheck.player and TearLookRehearsal.player (Phase 7.3a, 17.8; CC0-1.0), made from
// Tests/UndressProbe (7.3): what a command cannot see, by a Stopwatch on the player's main thread and by the app's own classes. One assembly name loads once per
// process: this one is Stp3.Test.TearLookPlayerProbe (guid stp3.test.tearlookplayerprobe, prefix tearlookplayer.), so it never meets UndressProbe's. Built by
// Tools/tearlook_player_check.py against the Managed folder of the player under test (for the Editor session against Library/ScriptAssemblies over it).
// From 7.3's probe, unchanged in form:
//   tearlookplayer.frames      the frame cap: vsync count and target frame rate
//   tearlookplayer.now         the Stopwatch now (the recorder's clock), the frame
//   tearlookplayer.rec         the frame recorder (on / off) and tearlookplayer.rec.take (the rows since the last take): per frame the main thread's time in the
//                              Update and LateUpdate phases' scripts and from the frame's first to its last player-loop system, the character's session, the
//                              history; with a garment tracked its instance and drawn mesh; (7.3a) with look on: the character's look per frame (rows, marks,
//                              the derivations and their ms, channel-6 / mark writes, look copies made, reveals, the masks' refreshes and their last ms), the
//                              shot-hole part's frame records that ended in the frame (rays ms, longest test, block edit ms, tests, reads) and the holes made;
//                              with gpu on: FrameTimingManager's gpu and cpu frame times of the latest timed frame
//   tearlookplayer.garment, .frontline, .pick, .replay, .makecloth, .bones, .state, .walk.setup / .moment / .end / .members (the walks' moments in
//                              memory, v / c / m as 7.3's OV1p read them), .ui.setup / .view / .panel / .el / .spot / .screen / .tool
// New for 7.3a:
//   tearlookplayer.look        a garment's look row: mark, reach, holes, derivations and the last derivation's ms, marked materials, look copy, and channel 6 as
//                              written (Row.Stream) and as the mesh holds it (UV6), each as a SHA-256 of its float bytes, with the vertices nearer than the far value
//   tearlookplayer.lookall     every look row of a character and the look's reveals; the process's look counters
//   tearlookplayer.rebuild     QW4: ClothInstance.Rebuild() timed (each of n; the derivation follows in the next frame: read it with .look)
//   tearlookplayer.bytes       QW8: a garment's bytes: the instance's (7.3's OW9 measure), its drawn copy and source mesh by their streams, channel 6, the look copy
//   tearlookplayer.s03drag     QR3's tearable drag (UndressTest.S03Drag): the centre particle, its point and the path's 16 points
//   tearlookplayer.backpoints  QW2: points of a garment on its side away from the view camera and behind the hips' plane (holes there are out of the view's sight)
//   tearlookplayer.coverage    QW2: the share of the view's frame the character's clothes cover (two renders of the view camera, clothes hidden in the second)
//   tearlookplayer.cutpx       QP11: the pixels a garment's mark changes in the view's frame (mark on against off in the same frame; images in memory)
//   tearlookplayer.masks       QW6: the character's masks: the last refresh's ms, the look's coverages and revealed vertices, the look's reveals
//   tearlookplayer.shots       QW5, QW10, QG10: the shot-hole part's counters, its frame and shot records, the shared reads; .shots.reset; .shots.rayms
//   tearlookplayer.burst       QW10 / QG10: a burst at the chest of the character's running ragdoll, fired by real time from the frames' start (RagdollShots.Fire)
//   tearlookplayer.quick       QW7: the last drape session's «Quick tear» record (ClothPart.SessionEnded; its stamps and counts read by name)
//   tearlookplayer.weakspots   QS4: weak spots painted through StudioOps.UndressWeakSpots (no command paints them)
//   tearlookplayer.itemmarked  QV5, QP11: the marked materials of an item's renderers
//   tearlookplayer.tearlog     QS4: the entry's tear log: per operation its kind, group and flags; the user operations
//   tearlookplayer.hemsfar     QF7 / QF8 (the owner's trial fix F1): a garment's operations, small holes, «Fray the hems», look row and mark, the row's HemsFrayed, and
//                              its hem vertices (main-island boundary of the untorn drawn mesh) farther than 1.5 x the row's reach from every end of every other
//                              tear edge with how many of them hold a channel-6 distance under the far value; (QF11, trial fix F3) the edge band as stored,
//                              as it acts, in the row and as _HS2TearRag.w on the marked materials
// Members that a set still being finished may rename are read by name (reflection) and answer null when absent. Times are of the calls themselves; nothing
// here is part of a scene and nothing is saved. Images are never read back to a file; pixels are counted in memory.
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

namespace Stp3.Test.TearLookPlayerProbe
{
    public sealed class TearLookPlayerProbePlugin : IPlugin
    {
        static SceneRuntime Rt => AppCore.Current.Runtime;
        static StudioOps Ops => AppCore.Current.Ops;
        static ClothPart Part => Rt.GetPart<ClothPart>() ?? throw new InvalidOperationException("no cloth part in this runtime");

        static double Round(double v) => Math.Round(v, 5);
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;
        static float[] A(Vector3 v) => new[] { v.x, v.y, v.z };
        static ExecuteOptions User => new ExecuteOptions { Source = CommandSource.User };

        PlayerLoopSystem saved;
        bool hooked;

        public void Load(IPluginContext ctx)
        {
            var c = ctx.Commands;
            c.Register(new CommandSpec("tearlookplayer.frames", "The frame cap: vsync count and target frame rate.")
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
            c.Register(new CommandSpec("tearlookplayer.now", "The recorder's clock now (Stopwatch ticks) and the frame.").WithFlags(CommandFlags.ReadOnly),
                _ => new Dictionary<string, object> { ["t"] = Stopwatch.GetTimestamp(), ["frequency"] = Stopwatch.Frequency, ["frame"] = Time.frameCount });
            c.Register(new CommandSpec("tearlookplayer.rec", "Arms (on) or disarms the frame recorder; arming clears its rows.")
                .Arg("on", ArgTypes.Bool, "on or off", required: true).Arg("key", ArgTypes.String, "the character whose session is recorded")
                .Arg("part", ArgTypes.String, "a garment tracked (its part)").Arg("renderer", ArgTypes.String, "the tracked garment's renderer")
                .Arg("look", ArgTypes.Bool, "the character's look, the masks and the shot holes per frame").Arg("gpu", ArgTypes.Bool, "FrameTimingManager's times per frame"),
                a => Rec(a.Args.Get("on", false), a.Args.Get("key", ""), a.Args.Get("part", ""), a.Args.Get("renderer", ""), a.Args.Get("look", false), a.Args.Get("gpu", false)));
            c.Register(new CommandSpec("tearlookplayer.rec.take", "The recorder's rows since the last take, oldest first (then cleared).").WithFlags(CommandFlags.ReadOnly), _ => Take());
            c.Register(GarmentSpec("tearlookplayer.garment", "A garment's instance and entry: particles, torn, tear operations, added vertices, native bytes, findings, drape, grabs.")
                .WithFlags(CommandFlags.ReadOnly), a => Garment(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(GarmentSpec("tearlookplayer.frontline", "Points across the kept garment's front at dy from its centroid (UndressTest.FrontLine).")
                .Arg("dy", ArgTypes.Float, "height from the centroid").Arg("half", ArgTypes.Float, "half the line's length").Arg("count", ArgTypes.Int, "points").WithFlags(CommandFlags.ReadOnly),
                a => FrontLine(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("dy", 0f), a.Args.Get("half", 0.5f), a.Args.Get("count", 8)));
            c.Register(GarmentSpec("tearlookplayer.pick", "A particle by UndressTest's rules: front, back, bandfront, handskin, region, index.")
                .Arg("rule", ArgTypes.String, "front, back, bandfront, handskin, region or index", required: true).Arg("index", ArgTypes.Int, "rule index: the particle")
                .Arg("atLeast", ArgTypes.Float, "handskin: the particle at least this far from the skin point").WithFlags(CommandFlags.ReadOnly),
                a => Pick(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Require<string>("rule"), a.Args.Get("index", -1), a.Args.Get("atLeast", 0f)));
            c.Register(GarmentSpec("tearlookplayer.replay", "OW8: the entry's tear log replayed on the source arrays, and the instance rebuilt, each timed (the least of n).")
                .Arg("n", ArgTypes.Int, "repeats"), a => Replay(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("n", 3)));
            c.Register(new CommandSpec("tearlookplayer.makecloth", "The panel's «Make cloth» through StudioOps.DrapeMakeCloth (masks, avoidOthers, the inner flaps when the field is ready).")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true).Arg("renderer", ArgTypes.String, "the renderer"),
                a => MakeCloth(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(new CommandSpec("tearlookplayer.bones", "Body bones' world positions.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("names", ArgTypes.ArrayOf(ArgTypes.String), "bone names", required: true).WithFlags(CommandFlags.ReadOnly),
                a => Bones(a.Args.Require<string>("key"), a.Args.Get("names", new List<string>())));
            c.Register(new CommandSpec("tearlookplayer.state", "A character's clothes states, items, history, session, still time, grabs and torn garments.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => State(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("tearlookplayer.walk.setup", "OV1p: the character's accessories hidden, the marker checker on the mosaic members' textures, the probe's cameras and light.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => WalkSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("tearlookplayer.walk.moment", "OV1p: one moment (v, c or m as the lead's 11:30 / 12:07 read them; images in memory).")
                .Arg("label", ArgTypes.String, "the moment's name").Arg("hide", ArgTypes.String, "locate: a renderer name prefix hidden for a second capture of the same frame")
                .Arg("locate", ArgTypes.Bool, "(report only) every seeded member px the wide pass left unchanged, located"),
                a => { var r = Moment(a.Args.Get("label", ""), a.Args.Get("hide", ""), a.Args.Get("locate", false)); return r; });
            c.Register(new CommandSpec("tearlookplayer.walk.end", "OV1p: the members' textures back, the probe's cameras, light and textures destroyed."), _ => WalkEnd());
            c.Register(new CommandSpec("tearlookplayer.walk.members", "OV5 / OV7: renderers under an item that are a mosaic member of the character, draw a member's material or carry a member's name.")
                .Arg("item", ArgTypes.String, "the item node", required: true).Arg("key", ArgTypes.String, "the character", required: true).WithFlags(CommandFlags.ReadOnly),
                a => Members(a.Args.Require<string>("item"), a.Args.Require<string>("key")));
            c.Register(new CommandSpec("tearlookplayer.ui.setup", "The layout reset, the character selected, the Drape panel in the left region (420 px), the view on the character's chest.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => UiSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("tearlookplayer.ui.view", "The view on a bone of the character (default its chest) from a yaw, at a distance.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("bone", ArgTypes.String, "the bone").Arg("yaw", ArgTypes.Float, "180: from the front, 0: from behind")
                .Arg("pitch", ArgTypes.Float, "degrees").Arg("dist", ArgTypes.Float, "units"),
                a => UiView(a.Args.Require<string>("key"), a.Args.Get("bone", ""), a.Args.Get("yaw", 180f), a.Args.Get("pitch", 8f), a.Args.Get("dist", 30f)));
            c.Register(new CommandSpec("tearlookplayer.ui.panel", "The Drape panel: shown, its garments, the section's status line, the last «Make cloth», the garment's tear values.").WithFlags(CommandFlags.ReadOnly),
                _ => UiPanel());
            c.Register(new CommandSpec("tearlookplayer.ui.el", "An element (by name, the Drape panel first, then the whole UI; a child by name): shown, its centre in panel px, its text.")
                .Arg("name", ArgTypes.String, "the element's name", required: true).Arg("child", ArgTypes.String, "a child's name").Arg("reveal", ArgTypes.Bool, "unfold its foldouts and scroll to it"),
                a => UiEl(a.Args.Require<string>("name"), a.Args.Get("child", ""), a.Args.Get("reveal", false)));
            c.Register(GarmentSpec("tearlookplayer.ui.spot", "A view point where the view's pick meets the garment (its particles as candidates, nearest the view's centre first).")
                .Arg("near", ArgTypes.ArrayOf(ArgTypes.Float), "only particles within `within` of this point").Arg("ring", ArgTypes.Bool, "only particles within `within` of the main opening's ring")
                .Arg("within", ArgTypes.Float, "units").Arg("cap", ArgTypes.Int, "view points tried at most").WithFlags(CommandFlags.ReadOnly),
                a => UiSpot(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("near", new List<float>()), a.Args.Get("ring", false),
                            a.Args.Get("within", 0.15f), a.Args.Get("cap", int.MaxValue)));
            c.Register(GarmentSpec("tearlookplayer.ui.mendspot", "A view point on the garment where the «Mend» brush of the radius touches an operation of its tear log (TouchedOps); with down: the stroke's down point there is on the garment by the view's pick, in the view.")
                .Arg("radius", ArgTypes.Float, "the brush's radius, units").Arg("cap", ArgTypes.Int, "view points tried at most")
                .Arg("start", ArgTypes.Int, "the candidate (particle) to go on from, descending; absent or -1: the last")
                .Arg("down", ArgTypes.ArrayOf(ArgTypes.Float), "dx, dy: the stroke's down point from the point (panel px)")
                .Arg("up", ArgTypes.ArrayOf(ArgTypes.Float), "dx, dy: the stroke's up point from the point (panel px)").WithFlags(CommandFlags.ReadOnly),
                a => UiMendSpot(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("radius", 0.2f), a.Args.Get("cap", 600),
                                a.Args.Get("start", -1), a.Args.Get("down", new List<float>()), a.Args.Get("up", new List<float>())));
            c.Register(new CommandSpec("tearlookplayer.ui.screen", "World points in panel px (the view's projection) and whether the view's element holds them.")
                .Arg("points", ArgTypes.ArrayOf(ArgTypes.Float), "x, y, z per point", required: true).WithFlags(CommandFlags.ReadOnly), a => UiScreen(a.Args.Get("points", new List<float>())));
            c.Register(new CommandSpec("tearlookplayer.ui.tool", "The drape tool's counters and its last result.").WithFlags(CommandFlags.ReadOnly), _ => UiTool());
            // ---- 7.3a
            c.Register(GarmentSpec("tearlookplayer.look", "A garment's look row: mark, reach, holes, derivations, channel 6 as written and as the mesh holds it (SHA-256 of the float bytes).")
                .WithFlags(CommandFlags.ReadOnly), a => Look(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(new CommandSpec("tearlookplayer.lookall", "Every look row of a character, the look's reveals and the process's look counters.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => LookAll(a.Args.Require<string>("key")));
            c.Register(GarmentSpec("tearlookplayer.rebuild", "QW4: ClothInstance.Rebuild() timed n times (the derivation follows in the next frame).")
                .Arg("n", ArgTypes.Int, "repeats"), a => Rebuild(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("n", 3)));
            c.Register(GarmentSpec("tearlookplayer.bytes", "QW8: a garment's bytes: the instance's, its drawn copy and source mesh by their streams, channel 6, the look copy.")
                .WithFlags(CommandFlags.ReadOnly), a => Bytes(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(GarmentSpec("tearlookplayer.s03drag", "QR3's tearable drag (UndressTest.S03Drag): the centre particle, its point and the path.")
                .Arg("top", ArgTypes.Bool, "along her forward (a top) or down (a bottom)").Arg("dist", ArgTypes.Float, "units").WithFlags(CommandFlags.ReadOnly),
                a => S03Drag(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("top", true), a.Args.Get("dist", 1f)));
            c.Register(GarmentSpec("tearlookplayer.backpoints", "QW2: points of the garment away from the view camera and behind the hips' plane.")
                .Arg("n", ArgTypes.Int, "points").Arg("margin", ArgTypes.Float, "units behind the hips' plane at least").WithFlags(CommandFlags.ReadOnly),
                a => BackPoints(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("n", 1), a.Args.Get("margin", 0.3f)));
            c.Register(new CommandSpec("tearlookplayer.coverage", "QW2: the share of the view's frame the character's clothes cover (two renders in memory).")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => Coverage(a.Args.Require<string>("key")));
            c.Register(GarmentSpec("tearlookplayer.cutpx", "QP11: the pixels the garment's mark changes in the view's frame (on against off, the same frame, in memory).")
                .WithFlags(CommandFlags.ReadOnly), a => CutPx(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(new CommandSpec("tearlookplayer.masks", "QW6: the masks' last refresh, the look's coverages and revealed vertices, the look's reveals.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => Masks(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("tearlookplayer.shots", "The shot-hole part's counters, frame and shot records, the shared reads.").WithFlags(CommandFlags.ReadOnly), _ => Shots());
            c.Register(new CommandSpec("tearlookplayer.shots.reset", "The shot-hole part's numbers and the shared reads' counts start again."), _ => ShotsReset());
            c.Register(new CommandSpec("tearlookplayer.shots.set", "Sets ClothShotHoles.RayMs (the garment rays' frame budget) and On (a -noUi player has no Options page to set it); answers the values before.")
                .Arg("rayMs", ArgTypes.Float, "ms").Arg("on", ArgTypes.Bool, "shots make holes"),
                a => ShotsSet(a.Args.Has("rayMs") ? a.Args.Get("rayMs", 1f) : (float?)null, a.Args.Has("on") ? a.Args.Get("on", true) : (bool?)null));
            c.Register(GarmentSpec("tearlookplayer.surfaceline", "The kept particles nearest count points from at - dir x half to at + dir x half, each once in a row (UndressTest.SurfaceLine).")
                .Arg("at", ArgTypes.ArrayOf(ArgTypes.Float), "the line's middle (world)", required: true).Arg("dir", ArgTypes.ArrayOf(ArgTypes.Float), "its direction (world); absent: her right")
                .Arg("half", ArgTypes.Float, "half its length").Arg("count", ArgTypes.Int, "points").WithFlags(CommandFlags.ReadOnly),
                a => SurfaceLine(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("at", new List<float>()), a.Args.Get("dir", new List<float>()),
                                 a.Args.Get("half", 0.4f), a.Args.Get("count", 6)));
            c.Register(new CommandSpec("tearlookplayer.burst", "QW10: shots at the chest of the character's running ragdoll, fired by real time at the frames' start; .take: done and fired.")
                .Arg("key", ArgTypes.String, "a character with a ragdoll body", required: true).Arg("seconds", ArgTypes.Float, "the burst's length").Arg("rate", ArgTypes.Float, "shots a second"),
                a => Burst(a.Args.Require<string>("key"), a.Args.Get("seconds", 3f), a.Args.Get("rate", 20f)));
            c.Register(new CommandSpec("tearlookplayer.burst.take", "The burst's state: done, fired, the shots' times.").WithFlags(CommandFlags.ReadOnly), _ => BurstTake());
            c.Register(new CommandSpec("tearlookplayer.quick", "The last drape session's result and its «Quick tear» record (stamps and counts, read by name); clear: forget it.")
                .Arg("clear", ArgTypes.Bool, "forget the last one"), a => Quick(a.Args.Get("clear", false)));
            c.Register(GarmentSpec("tearlookplayer.weakspots", "QS4: weak spots painted through StudioOps.UndressWeakSpots at world points (one stroke).")
                .Arg("points", ArgTypes.ArrayOf(ArgTypes.Float), "x, y, z per point", required: true).Arg("radius", ArgTypes.Float, "units").Arg("strength", ArgTypes.Float, "0-1")
                .Arg("raise", ArgTypes.Bool, "raise (true) or lower"),
                a => WeakSpots(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", ""), a.Args.Get("points", new List<float>()), a.Args.Get("radius", 0.3f),
                               a.Args.Get("strength", 1f), a.Args.Get("raise", true)));
            c.Register(new CommandSpec("tearlookplayer.itemmarked", "The marked materials of an item's renderers (the look carried into it).")
                .Arg("item", ArgTypes.String, "the item node", required: true).WithFlags(CommandFlags.ReadOnly), a => ItemMarked(a.Args.Require<string>("item")));
            c.Register(GarmentSpec("tearlookplayer.tearlog", "QS4: the entry's tear log: per operation its kind, group and flags; the user operations.").WithFlags(CommandFlags.ReadOnly),
                a => TearLog(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            c.Register(GarmentSpec("tearlookplayer.hemsfar", "QF7 / QF8 (F1): a garment's tear look state and its hems' fray far from every tear (the hem vertices far from every other tear edge and those under the far value).")
                .WithFlags(CommandFlags.ReadOnly), a => HemsFar(a.Args.Require<string>("key"), a.Args.Require<string>("part"), a.Args.Get("renderer", "")));
            Hook();
        }

        static CommandSpec GarmentSpec(string name, string what) =>
            new CommandSpec(name, what).Arg("key", ArgTypes.String, "a character", required: true).Arg("part", ArgTypes.String, "the part", required: true)
                                       .Arg("renderer", ArgTypes.String, "the renderer; absent: the part's cloth instance with the most particles");

        public void Unload()
        {
            if (hooked) { PlayerLoop.SetPlayerLoop(saved); hooked = false; }
            armed = false;
            burstOn = false;
            if (quickHooked) { try { Part.SessionEnded -= OnSessionEnded; } catch (Exception) { } quickHooked = false; }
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
                r["bytes"] = inst.Bytes;
                r["simBytes"] = inst.Sim?.Bytes ?? 0;
                r["copyVertices"] = inst.Copy ? inst.Copy.vertexCount : 0;
                long tris = 0;
                if (inst.Copy) for (int s = 0; s < inst.Copy.subMeshCount; s++) tris += (long)inst.Copy.GetIndexCount(s) / 3;
                r["copyTriangles"] = tris;
                r["findings"] = inst.Findings.ToList();
                // (7.3a) the definition's weak spots (HNCG section 6): painted vertices (not at the neutral 128), read by name
                if (Member(inst.Definition, "WeakSpots") is byte[] ws) { int painted = 0; for (int i = 0; i < ws.Length; i++) if (ws[i] != 128) painted++; r["weakSpots"] = ws.Length; r["weakPainted"] = painted; }
            }
            var lr = RowFor(node, key);
            if (lr != null) { r["mark"] = lr.Mark; r["holes"] = lr.Holes.Count; r["marked"] = lr.MarkedMaterials; }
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
            if (armed)
            {
                tFrame = Stopwatch.GetTimestamp();
                updTicks = lateTicks = 0;
                watch0 = ClothPart.WatchTicks;
            }
            // the burst fires inside the frame it is due in (after the frame's clock started: a shot's own garment rays belong to its frame)
            try { BurstFrame(); }
            catch (Exception e) { burstError = e.GetType().Name + ": " + e.Message; burstOn = false; }
        }

        static void OnFrameEnd()
        {
            try { RecordFrame(); }
            catch (Exception e) { recError = e.GetType().Name + ": " + e.Message; }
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
                if (recLook)
                {
                    try { LookFrame(row); }
                    catch (Exception e) { row["lookError"] = e.GetType().Name + ": " + e.Message; }
                }
            }
            if (recGpu)
            {
                // FrameTimingManager (Z6's GPU timer): the latest frame the driver has timed (a few frames behind this one; a median over hundreds of frames reads it)
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, ftBuf) > 0) { row["gpu"] = Round(ftBuf[0].gpuFrameTime); row["cpu"] = Round(ftBuf[0].cpuFrameTime); }
            }
            if (burstOn || burstJustEnded) { row["shots"] = burstFiredThisFrame; burstJustEnded = false; }
            burstFiredThisFrame = 0;
            rows.Add(row);
            if (rows.Count > 20000) rows.RemoveAt(0);
        }

        static bool recLook, recGpu;
        static string recError;
        static readonly FrameTiming[] ftBuf = new FrameTiming[1];
        static readonly Dictionary<ClothLook.Row, int> lastDerivations = new Dictionary<ClothLook.Row, int>();
        static long lastStreams, lastMarks, lastCopies, lastCoverages;
        static int lastReveals = -1, lastShotFrame = int.MinValue, lastHolesMade;

        /// <summary>The character's look in the frame that ends now: its rows, the derivations that ran in it (their ms summed), the counters' changes, the masks'
        /// refreshes, and the shot-hole part's records of frames that ended since the last row (rays, block edit, tests, reads); the tracked garment's mark.</summary>
        static void LookFrame(Dictionary<string, object> row)
        {
            var cs = Part.CharaState(recKey);
            var look = cs?.Look;
            double derive = 0;
            int derived = 0;
            if (look != null)
                foreach (var r in look.Rows)
                {
                    lastDerivations.TryGetValue(r, out int d0);
                    if (r.Derivations > d0) { derive += r.DeriveMs; derived++; }
                    lastDerivations[r] = r.Derivations;
                }
            row["lookRows"] = look?.Rows.Count ?? 0;
            row["derive"] = Round(derive);
            row["derived"] = derived;
            row["streams"] = ClothLook.StreamWrites - lastStreams; lastStreams = ClothLook.StreamWrites;
            row["marks"] = ClothLook.MarkWrites - lastMarks; lastMarks = ClothLook.MarkWrites;
            row["copies"] = ClothLook.CopiesMade - lastCopies; lastCopies = ClothLook.CopiesMade;
            int rv = look?.Reveals ?? 0;
            row["reveals"] = lastReveals < 0 ? 0 : Math.Max(0, rv - lastReveals);
            lastReveals = rv;
            row["revealPending"] = look?.RevealPending ?? false;
            long cov = ClothMasks.LookCoverages;
            row["coverages"] = cov - lastCoverages;
            if (cov != lastCoverages && cs?.Masks != null) row["masksMs"] = Num(cs.Masks, "LastMs");
            lastCoverages = cov;
            if (recGarment != null && look != null)
            {
                var lr = look.RowOf(recGarment.Value);
                row["mark"] = lr?.Mark;
                row["marked"] = lr?.MarkedMaterials ?? 0;
                row["holes"] = lr?.Holes.Count ?? 0;
            }
            var sh = ClothShotHoles.Of(Rt);
            if (sh != null)
            {
                double ms = 0, longest = 0, edit = 0;
                int tests = 0, reads = 0, recs = 0, last = lastShotFrame;
                foreach (var f in sh.Frames)
                {
                    if (f.Frame <= lastShotFrame) continue;
                    recs++; ms += f.Ms; longest = Math.Max(longest, f.LongestTest); edit += f.EditMs; tests += f.Tests; reads += f.Reads;
                    last = Math.Max(last, f.Frame);
                }
                lastShotFrame = last;
                row["rays"] = Round(ms); row["longestTest"] = Round(longest); row["edit"] = Round(edit); row["tests"] = tests; row["reads"] = reads; row["shotRecords"] = recs;
                row["holesMade"] = sh.HolesMade - lastHolesMade;
                lastHolesMade = sh.HolesMade;
            }
        }

        static void LookBaseline()
        {
            lastDerivations.Clear();
            var look = string.IsNullOrEmpty(recKey) ? null : Part.CharaState(recKey)?.Look;
            if (look != null) foreach (var r in look.Rows) lastDerivations[r] = r.Derivations;
            lastStreams = ClothLook.StreamWrites; lastMarks = ClothLook.MarkWrites; lastCopies = ClothLook.CopiesMade; lastCoverages = ClothMasks.LookCoverages;
            lastReveals = look?.Reveals ?? -1;
            var sh = ClothShotHoles.Of(Rt);
            lastShotFrame = int.MinValue;
            if (sh != null) foreach (var f in sh.Frames) lastShotFrame = Math.Max(lastShotFrame, f.Frame);
            lastHolesMade = sh?.HolesMade ?? 0;
        }

        /// <summary>A member's value read by name (public field or property, instance or static); null when the type has none (a set still being finished).</summary>
        static object Member(object o, string name, Type t = null)
        {
            t ??= o?.GetType();
            if (t == null) return null;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
            var f = t.GetField(name, F);
            if (f != null) return f.GetValue(f.IsStatic ? null : o);
            var p = t.GetProperty(name, F);
            if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(p.GetGetMethod().IsStatic ? null : o);
            return null;
        }

        static double? Num(object o, string name, Type t = null)
        {
            var v = Member(o, name, t);
            if (v == null) return null;
            try { return Round(Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)); }
            catch (Exception) { return null; }
        }

        /// <summary>Every public field and property of a record whose value is a number, a bool, a string or an enum (the «Quick tear» record's stamps and counts).</summary>
        static Dictionary<string, object> Dump(object o)
        {
            var d = new Dictionary<string, object>();
            if (o == null) return d;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            foreach (var f in o.GetType().GetFields(F)) { var v = f.GetValue(o); if (Plain(v)) d[f.Name] = v is Enum ? v.ToString() : v; }
            foreach (var p in o.GetType().GetProperties(F))
            {
                if (p.GetIndexParameters().Length != 0 || !p.CanRead) continue;
                object v;
                try { v = p.GetValue(o); } catch (Exception) { continue; }
                if (Plain(v)) d[p.Name] = v is Enum ? v.ToString() : v;
            }
            return d;
        }

        static bool Plain(object v) => v == null || v is string || v is bool || v is Enum || v is int || v is uint || v is long || v is ulong || v is float || v is double || v is short || v is byte;

        static object Rec(bool on, string key, string part, string renderer, bool look, bool gpu)
        {
            armed = on;
            recKey = key ?? "";
            recGarment = null;
            recX0 = recX = null;
            recLook = on && look && !string.IsNullOrEmpty(key);
            recGpu = on && gpu;
            recError = null;
            if (on && !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(part))
            {
                var g = KeyOf(key, part, renderer);
                recGarment = g;
                if (Inst(key, g)?.Sim != null) recX0 = Here(key, g);
            }
            if (recLook) LookBaseline();
            if (on) rows.Clear();
            return new Dictionary<string, object> { ["armed"] = armed, ["key"] = recKey, ["garment"] = recGarment?.Renderer, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(),
                                                    ["gpuTimer"] = gpu ? FrameTimingManager.IsFeatureEnabled() : (bool?)null };
        }

        static object Take()
        {
            var l = new List<Dictionary<string, object>>(rows);
            rows.Clear();
            return new Dictionary<string, object> { ["rows"] = l, ["frame"] = Time.frameCount, ["frequency"] = Stopwatch.Frequency, ["now"] = Stopwatch.GetTimestamp(), ["recError"] = recError };
        }

        static DrapeMakeResult lastMake;

        static object MakeCloth(string node, string part, string renderer)
        {
            var r = Ops.DrapeMakeCloth(node, part, string.IsNullOrEmpty(renderer) ? null : renderer, true, true, User);
            lastMake = r.Value as DrapeMakeResult;
            if (!r.Ok) throw new BridgeException(r.Code ?? BridgeCodes.Internal, "«Make cloth» refused: " + r.Message);
            return new Dictionary<string, object> { ["flaps"] = lastMake?.Flaps.Count ?? 0 };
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
                ["ragdoll"] = Rt.GetPart<RagdollPart>()?.BodyOf(node) != null,
                ["lookRows"] = p.CharaState(node)?.Look?.Rows.Count ?? 0,
                ["holes"] = p.CharaState(node)?.Look?.Rows.Sum(x => x.Holes.Count) ?? 0,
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
            var go = MKeep(new GameObject("tearlookprobe_mosaic_cam"));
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
            var lg = MKeep(new GameObject("tearlookprobe_mosaic_light"));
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
            return new Dictionary<string, object> { ["ended"] = true };
        }

        /// <summary>(The lead's ruling of 2026-11-13 03:4x, report only) The seeded member px the wide pass left unchanged in this frame (at most 8), each with its
        /// position, its colours with the pass off and on, its block of the pass's grid (the block's changed px and mosaic colours; whether the px's colour with the pass
        /// on is one of them), whether the look draws at the px (two more captures of the same frame with the pass off: the mark off on every marked material of the
        /// character; the character's garments hidden) with the distance to the nearest px the look draws (24 px at most, -1 beyond), whether a garment is in front, and
        /// the member's footprint there. Everything is put back at once; images in memory only.</summary>
        static Dictionary<string, object> LocateSeeds(HS2Next.Chara.CharaContext ctx, bool[] seeded, bool[] changed, Color[] off, Color[] on,
            Dictionary<long, HashSet<Color>> sets, Vector2 anchor, float block, bool[] fp)
        {
            var miss = new List<int>();
            for (int i = 0; i < seeded.Length; i++) if (seeded[i] && !changed[i]) miss.Add(i);
            var res = new Dictionary<string, object> { ["uncovered"] = miss.Count };
            if (miss.Count == 0) return res;
            bool wide0 = HS2Next.MosaicWide.Enabled;
            var marked = new List<(Material m, UnityEngine.Rendering.LocalKeyword kw)>();
            foreach (var r in ctx.Root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (!m) continue;
                    var kw = ClothLook.KeywordOf(m);
                    if (kw.isValid && m.IsKeywordEnabled(kw) && !marked.Exists(x => x.m == m)) marked.Add((m, kw));
                }
            var members = new HashSet<Renderer>(HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Select(mm => mm.Renderer));
            var clothes = ctx.Root.GetComponentsInChildren<Renderer>(true).Where(r => r && r.enabled && !r.forceRenderingOff && !members.Contains(r)
                && r.name.StartsWith("o_", StringComparison.Ordinal) && !r.name.StartsWith("o_body", StringComparison.Ordinal)).ToList();
            Color[] lookOff, noClothes;
            try
            {
                HS2Next.MosaicWide.Enabled = false;
                foreach (var (m, kw) in marked) m.SetKeyword(kw, false);
                try { lookOff = MRender(camB, MW, MH); }
                finally { foreach (var (m, kw) in marked) m.SetKeyword(kw, true); }
                foreach (var r in clothes) r.forceRenderingOff = true;
                try { noClothes = MRender(camB, MW, MH); }
                finally { foreach (var r in clothes) r.forceRenderingOff = false; }
            }
            finally { HS2Next.MosaicWide.Enabled = wide0; }
            string Col(Color c) => $"{c.r:F4},{c.g:F4},{c.b:F4},{c.a:F4}";
            var list = new List<object>();
            foreach (int i in miss.Take(8))
            {
                int x = i % MW, y = i / MW;
                long kx = (long)Mathf.Floor((x + 0.5f - anchor.x) / block), ky = (long)Mathf.Floor((y + 0.5f - anchor.y) / block);
                sets.TryGetValue(kx * 1000000 + ky, out var set);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(anchor.x + kx * block) - 1), x1 = Mathf.Min(MW - 1, Mathf.CeilToInt(anchor.x + (kx + 1) * block) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(anchor.y + ky * block) - 1), y1 = Mathf.Min(MH - 1, Mathf.CeilToInt(anchor.y + (ky + 1) * block) + 1);
                int inBlock = 0, inBlockChanged = 0;
                for (int yy = y0; yy <= y1; yy++)
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        if ((long)Mathf.Floor((xx + 0.5f - anchor.x) / block) != kx || (long)Mathf.Floor((yy + 0.5f - anchor.y) / block) != ky) continue;
                        inBlock++;
                        if (changed[yy * MW + xx]) inBlockChanged++;
                    }
                int dLook = -1;
                for (int rr = 0; rr <= 24 && dLook < 0; rr++)
                    for (int dy = -rr; dy <= rr && dLook < 0; dy++)
                        for (int dx = -rr; dx <= rr; dx++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rr) continue;
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= MW || yy >= MH) continue;
                            int j = yy * MW + xx;
                            if (!Same(lookOff[j], off[j])) { dLook = rr; break; }
                        }
                list.Add(new Dictionary<string, object>
                {
                    ["x"] = x, ["y"] = y, ["off"] = Col(off[i]), ["on"] = Col(on[i]), ["block"] = new[] { kx, ky }, ["blockPx"] = inBlock, ["blockChanged"] = inBlockChanged,
                    ["blockColours"] = set?.Select(Col).ToList() ?? new List<string>(), ["onIsBlockColour"] = set != null && set.Contains(on[i]),
                    ["lookAtPx"] = !Same(lookOff[i], off[i]), ["lookOffColour"] = Col(lookOff[i]), ["lookDistPx"] = dLook,
                    ["garmentInFront"] = !Same(noClothes[i], off[i]), ["noGarmentsColour"] = Col(noClothes[i]), ["memberFootprint"] = fp[i],
                });
            }
            res["px"] = list; res["markedMaterials"] = marked.Count; res["garmentsHidden"] = clothes.Select(r => r.name).ToList();
            return res;
        }

        /// <summary>A capture's colour as its half-float bits (the capture is RGBAHalf, so the values are exact halves).</summary>
        static int[] HalfBits(Color c) => new[] { (int)Mathf.FloatToHalf(c.r), (int)Mathf.FloatToHalf(c.g), (int)Mathf.FloatToHalf(c.b), (int)Mathf.FloatToHalf(c.a) };

        /// <summary>Exact equality of two captured colours (the capture is RGBAHalf, so the values are exact halves; Unity's Color == is approximate).</summary>
        static bool Same(Color a, Color b) => a.Equals(b);

        static Dictionary<string, object> Moment(string label, string hide = "", bool locate = false)
        {
            if (mKey == null || !camA) throw new InvalidOperationException("tearlookplayer.walk.setup first");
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
                var blockChanged = new Dictionary<long, int>();   // (the lead's ruling of 2026-11-13) the changed px of each block
                var changedAt = new bool[offPx.Length];
                int changed = 0;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        int i = y * MW + x;
                        if (Same(offPx[i], onPx[i])) continue;
                        changed++;
                        changedAt[i] = true;
                        long kx = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        long k = kx * 1000000 + ky;
                        if (!sets.TryGetValue(k, out var set)) sets[k] = set = new HashSet<Color>();
                        blockChanged[k] = blockChanged.TryGetValue(k, out int bc) ? bc + 1 : 1;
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
                    // (the lead's ruling of 2026-11-13) the px the pass left unchanged, for the judge's second clause (decided by the script): colour with the pass on as
                    // half-float bits (the capture's own values: the pass writes one value a block) and the block of the pass's grid
                    var unSeeded = new List<object>(); var unDil = new List<object>(); var usedBlocks = new HashSet<(long, long)>();
                    Dictionary<string, object> Un(int x, int y, int i)
                    {
                        long ux = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), uy = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        usedBlocks.Add((ux, uy));
                        return new Dictionary<string, object> { ["x"] = x, ["y"] = y, ["on"] = HalfBits(onPx[i]), ["block"] = new[] { ux, uy } };
                    }
                    for (int y = 0; y < MH; y++)
                        for (int x = 0; x < MW; x++)
                        {
                            if (!seededPx[y * MW + x]) continue;
                            sPx++;
                            if (changedAt[y * MW + x]) sCov++;
                            else if (unSeeded.Count < 400) unSeeded.Add(Un(x, y, y * MW + x));
                            for (int dy = -ir; dy <= ir; dy++)
                                for (int dx = -ir; dx <= ir; dx++)
                                {
                                    int xx = x + dx, yy = y + dy;
                                    if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                    int j = yy * MW + xx;
                                    if (sSeen[j]) continue;
                                    sSeen[j] = true; sDil++;
                                    if (changedAt[j]) sDilCov++;
                                    else if (unDil.Count < 400) unDil.Add(Un(xx, yy, j));
                                }
                        }
                    sd["seededPx"] = sPx; sd["seededCovered"] = sCov; sd["seededDilated"] = sDil; sd["seededDilatedCovered"] = sDilCov;
                    sd["seededUnchanged"] = unSeeded; sd["dilatedUnchanged"] = unDil;
                    var blocksOut = new Dictionary<string, object>();
                    foreach (var (bx, by) in usedBlocks)
                    {
                        long bk = bx * 1000000 + by;
                        int x0 = Mathf.Max(0, Mathf.CeilToInt(g.Anchor.x + bx * B - 0.5f)), x1 = Mathf.Min(MW - 1, Mathf.CeilToInt(g.Anchor.x + (bx + 1) * B - 0.5f) - 1);
                        int y0 = Mathf.Max(0, Mathf.CeilToInt(g.Anchor.y + by * B - 0.5f)), y1 = Mathf.Min(MH - 1, Mathf.CeilToInt(g.Anchor.y + (by + 1) * B - 0.5f) - 1);
                        int bpx = Mathf.Max(0, x1 - x0 + 1) * Mathf.Max(0, y1 - y0 + 1);
                        sets.TryGetValue(bk, out var bset);
                        blocksOut[bx + "," + by] = new Dictionary<string, object> { ["px"] = bpx, ["changed"] = blockChanged.TryGetValue(bk, out int bn) ? bn : 0,
                            ["colours"] = (bset ?? new HashSet<Color>()).Take(3).Select(HalfBits).ToList() };
                    }
                    sd["blocks"] = blocksOut;
                }
                row["seeds"] = sd;
                if (locate && seededPx != null) { row["locate"] = LocateSeeds(ctx, seededPx, changedAt, offPx, onPx, sets, g.Anchor, B, fpb); row["frameEnd"] = Time.frameCount; }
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
                for (int i = 0; i < off2.Length; i++) ch2[i] = !Same(off2[i], on2[i]);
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
                    if (!Same(off1[i], off2[i])) drawn++;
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
            r["damage"] = Num(p.GarmentValues, "Damage");     // (7.3a) the «Damage» amount the panel shows (read by name)
            r["selected"] = p.Garments.Count > 0 ? (object)(Member(p, "Selected")?.ToString()) : null;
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

        /// <summary>(T's dry run dryR, a route) A view point where the view's pick meets the garment and the «Mend» brush of <paramref name="radius"/> at the hit
        /// touches at least one operation of its tear log (ClothLook.TouchedOps); the garment's particles as candidates, the split ones (appended last) first.
        /// (F2's route fix, the lead's ruling of 2026-11-14) The drape tool takes a stroke for the garment its DOWN point's pick meets (a press elsewhere is not
        /// its, or another garment's): with <paramref name="down"/> a point is taken only when the stroke's down point (the point + down) lies on the view's
        /// element, inside its rect, and the view's own pick there (the drape tool's filter) resolves to this garment; with <paramref name="up"/> the up point
        /// lies inside the view's rect too. <paramref name="start"/> / "next" let a caller spread the scan over frames (a frame over 1 s restarts the
        /// stillness watch: the tool then refuses presses for 0.5 s).</summary>
        static object UiMendSpot(string node, string part, string renderer, float radius, int cap, int start, List<float> down, List<float> up)
        {
            var ui = Ui;
            var vp = ui.Viewport;
            var key = KeyOf(node, part, renderer);
            var x = Here(node, key);
            var look = Part.LookNow(node);
            var row = look?.RowOf(key);
            if (row == null) return new Dictionary<string, object> { ["found"] = false, ["why"] = "no look row for " + key.Renderer, ["next"] = -1 };
            var wb = vp.Element.worldBound;
            var panel = UiHost.Current.Root.panel;
            var filter = new ToolPickFilter { CharactersOnly = true };
            bool checkDown = down != null && down.Count == 2, checkUp = up != null && up.Count == 2;
            int tried = 0, onGarment = 0, touching = 0, downOff = 0;
            int i = start >= 0 ? Math.Min(start, x.Length - 1) : x.Length - 1;
            for (; i >= 0 && tried < cap; i--)
            {
                var p = (Vector2)vp.Gizmo.ToPanel(x[i]);
                if (!wb.Contains(p) || panel.Pick(p) != vp.Element) continue;
                tried++;
                var hit = ui.Tools.Pick(vp.RayAt(p), filter);
                if (!hit.Hit || !Part.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) || !h.Key.Equals(key)) continue;
                onGarment++;
                var ops = look.TouchedOps(row, new[] { hit.Point }, radius);
                if (ops.Count == 0) continue;
                touching++;
                var r = new Dictionary<string, object> { ["found"] = true, ["x"] = p.x, ["y"] = p.y, ["world"] = A(hit.Point), ["ops"] = ops.Count, ["particle"] = i,
                                                         ["tried"] = tried, ["onGarment"] = onGarment, ["particles"] = x.Length, ["next"] = i - 1 };
                if (checkDown)
                {
                    var q = new Vector2(p.x + down[0], p.y + down[1]);
                    var el = panel.Pick(q);
                    bool inView = wb.Contains(q) && el == vp.Element;
                    var dh = inView ? ui.Tools.Pick(vp.RayAt(q), filter) : null;
                    bool same = dh != null && dh.Hit && Part.HitOf(dh.Renderer, dh.Triangle, dh.Point, out var dd) && dd.Key.Equals(key);
                    bool upIn = !checkUp || wb.Contains(new Vector2(p.x + up[0], p.y + up[1]));
                    if (!inView || !same || !upIn) { downOff++; continue; }
                    r["down"] = new[] { q.x, q.y };
                    r["downPick"] = dh.Renderer ? dh.Renderer.name : null;
                    r["downPart"] = dh.Part;
                }
                r["touching"] = touching;
                r["downOff"] = downOff;
                return r;
            }
            return new Dictionary<string, object> { ["found"] = false, ["tried"] = tried, ["onGarment"] = onGarment, ["touching"] = touching, ["downOff"] = downOff,
                                                    ["particles"] = x.Length, ["next"] = i };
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

        // ============================================================ 7.3a: the look, its streams and its costs

        static ClothLook.Row RowFor(string node, ClothGarmentKey key) => Part.CharaState(node)?.Look?.RowOf(key);

        static string Sha(byte[] b)
        {
            using (var s = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        static string ShaOf(float[] f)
        {
            var b = new byte[f.Length * 4];
            Buffer.BlockCopy(f, 0, b, 0, b.Length);   // little-endian, the floats' own bits
            return Sha(b);
        }

        static string ShaOf(List<Vector4> l)
        {
            var f = new float[l.Count * 4];
            for (int i = 0; i < l.Count; i++) { f[4 * i] = l[i].x; f[4 * i + 1] = l[i].y; f[4 * i + 2] = l[i].z; f[4 * i + 3] = l[i].w; }
            return ShaOf(f);
        }

        /// <summary>A worn renderer of the character by its garment key (the drawn SkinnedMeshRenderer), or null.</summary>
        static SkinnedMeshRenderer SmrOf(string node, ClothGarmentKey key)
        {
            var inst = Inst(node, key);
            if (inst != null && inst.Smr) return inst.Smr;
            var row = RowFor(node, key);
            if (row != null && row.Smr) return row.Smr;
            foreach (var s in Chara(node).Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s && s.name.Replace("(Clone)", "").Trim() == key.Renderer) return s;
            return null;
        }

        /// <summary>
        /// The garment's look row and its channel 6: as the row wrote it (Row.Stream, 4 floats a front vertex) and as the drawn mesh holds it (UV6 read back from
        /// the copy), each as the SHA-256 of its float bytes; the vertices whose distance is under the far value (ClothLookDerive.Far); the device this process has.
        /// </summary>
        static object Look(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Inst(node, key);
            var r = RowFor(node, key);
            var res = new Dictionary<string, object>
            {
                ["part"] = key.Part, ["renderer"] = key.Renderer, ["row"] = r != null, ["device"] = SystemInfo.graphicsDeviceType.ToString(), ["frame"] = Time.frameCount,
                ["far"] = ClothLookDerive.Far, ["cloth"] = inst != null, ["torn"] = inst?.IsTorn ?? false, ["operations"] = inst?.TearOperations ?? 0,
                ["sourceVertices"] = inst?.SourceVertexCount ?? -1,
            };
            if (r == null) return res;
            res["mark"] = r.Mark; res["reach"] = Round(r.Reach); res["holes"] = r.Holes.Count; res["derivations"] = r.Derivations; res["deriveMs"] = Round(r.DeriveMs);
            res["reached"] = r.Reached; res["marked"] = r.MarkedMaterials; res["backCulled"] = r.BackCulled; res["lookCopy"] = r.LookCopy != null;
            res["edges"] = r.Edges?.Count ?? 0; res["values"] = Dump(r.Values);
            var s = r.Stream;
            if (s != null)
            {
                int near = 0;
                for (int v = 0; v + 3 < s.Length; v += 4) if (s[v + 3] < ClothLookDerive.Far) near++;
                res["streamSha"] = ShaOf(s); res["streamVertices"] = s.Length / 4; res["near"] = near;
            }
            var copy = r.CopyNow;
            if (copy)
            {
                res["copyVertices"] = copy.vertexCount;
                bool has = copy.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord6);
                res["uv6"] = has; res["copyReadable"] = copy.isReadable;
                if (has && copy.isReadable)
                {
                    var l = new List<Vector4>();
                    copy.GetUVs(6, l);
                    res["uv6Sha"] = ShaOf(l); res["uv6Count"] = l.Count;
                    // the front half as the stream holds it (a double-sided copy appends the same values for its back half)
                    if (s != null && l.Count >= s.Length / 4) res["uv6FrontSha"] = ShaOf(l.GetRange(0, s.Length / 4));
                }
            }
            return res;
        }

        /// <summary>
        /// (QF7 / QF8, the owner's trial fix F1) A garment's tear look state - operations, the look entry's small holes and «Fray the hems», the row, its mark and
        /// HemsFrayed - and its hems' fray far from every tear: the hem vertices (render vertices of particles on main-island boundary edges of the untorn drawn
        /// mesh: the row's tear edges with «Fray the hems» less those without, on the arrays the row derives from) whose rest position lies more than 1.5 x the
        /// row's reach from every end of every other tear edge (so no tear edge reaches them), and how many of these hold a channel-6 distance under the far value.
        /// </summary>
        static object HemsFar(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Inst(node, key);
            var le = ClothLooks.Find(Ops.ClothBlock(node), key);
            var lv = ClothValues.Look(le?.Values, key.Part, key.Renderer);
            var r = RowFor(node, key);
            var res = new Dictionary<string, object>
            {
                ["part"] = key.Part, ["renderer"] = key.Renderer, ["cloth"] = inst != null, ["operations"] = inst?.TearOperations ?? 0, ["holes"] = le?.Holes.Count ?? 0,
                ["frayHems"] = lv.FrayHems, ["row"] = r != null, ["mark"] = r?.Mark, ["marked"] = r?.MarkedMaterials ?? 0, ["hemsFrayed"] = r?.Edges?.HemsFrayed ?? 0,
                ["frame"] = Time.frameCount,
            };
            // (QF11, the owner's trial fix F3) the edge band as the entry stores it, as it acts, as the row holds it and on the marked materials (_HS2TearRag.w)
            res["edgeBand"] = lv.EdgeBand;
            res["edgeBandStored"] = le?.Values?.Has(ClothValues.EdgeBand) == true;
            res["rowBand"] = r != null ? (object)r.Values.EdgeBand : null;
            var ragW = new List<float>();
            int ragMarked = 0;
            var smrB = SmrOf(node, key);
            if (smrB)
                foreach (var mat in smrB.sharedMaterials)
                {
                    if (!mat) continue;
                    var kw = ClothLook.KeywordOf(mat);
                    if (!kw.isValid || !mat.IsKeywordEnabled(kw)) continue;
                    ragMarked++;
                    float wv = mat.GetVector("_HS2TearRag").w;
                    if (!ragW.Contains(wv)) ragW.Add(wv);
                }
            res["ragMarked"] = ragMarked; res["ragW"] = ragW;
            if (inst?.Sim == null) { res["why"] = "no cloth instance"; return res; }
            var source = inst.SourceArrays;
            var torn = inst.IsTorn ? inst.Torn : new ClothTornMesh(source);
            var removed = inst.IsTorn ? inst.RemovedSource : inst.Removed;
            var weld = inst.Sim.Graph.RenderToParticle.ToArray();
            int m = torn.VertexCount;
            var s = r?.Stream;
            if (weld.Length != m || (s != null && s.Length != 4 * m)) { res["why"] = "the arrays differ from the stream"; return res; }
            var eNo = ClothLookDerive.TearEdges(source, torn, weld, removed, false);
            var eYes = ClothLookDerive.TearEdges(source, torn, weld, removed, true);
            var tear = new HashSet<long>();
            for (int i = 0; i < eNo.Count; i++) tear.Add(((long)eNo.A[i] << 32) | (uint)eNo.B[i]);
            var hemP = new HashSet<int>();
            for (int i = 0; i < eYes.Count; i++)
            {
                if (tear.Contains(((long)eYes.A[i] << 32) | (uint)eYes.B[i])) continue;
                hemP.Add(eYes.A[i]);
                hemP.Add(eYes.B[i]);
            }
            int np = 0;
            foreach (int p in weld) np = Math.Max(np, p + 1);
            var rep = Enumerable.Repeat(-1, np).ToArray();
            var verts = new List<int>[np];
            for (int v = 0; v < m; v++)
            {
                int p = weld[v];
                if (rep[p] < 0) rep[p] = v;
                (verts[p] ??= new List<int>()).Add(v);
            }
            Vector3 Rest(int v) => new Vector3(torn.Position(v, 0), torn.Position(v, 1), torn.Position(v, 2));
            var ends = new HashSet<int>();
            for (int i = 0; i < eNo.Count; i++) { ends.Add(eNo.A[i]); ends.Add(eNo.B[i]); }
            var endPos = ends.Where(p => rep[p] >= 0).Select(p => Rest(rep[p])).ToList();
            double reach = r != null && r.Reach > 0 ? r.Reach : lv.DMax;
            double lim2 = 2.25 * reach * reach;
            int hemVerts = 0, far = 0, farUnder = 0;
            foreach (int p in hemP)
            {
                if (rep[p] < 0) continue;
                var x = Rest(rep[p]);
                double best = double.PositiveInfinity;
                foreach (var e in endPos) best = Math.Min(best, ((double)x.x - e.x) * (x.x - e.x) + ((double)x.y - e.y) * (x.y - e.y) + ((double)x.z - e.z) * (x.z - e.z));
                foreach (int v in verts[p])
                {
                    hemVerts++;
                    if (best <= lim2) continue;
                    far++;
                    if (s != null && s[4 * v + 3] < ClothLookDerive.Far) farUnder++;
                }
            }
            res["hemVerts"] = hemVerts; res["far"] = far; res["farUnder"] = farUnder; res["reach"] = Round(reach); res["tearEdges"] = eNo.Count;
            return res;
        }

        static object LookAll(string node)
        {
            var look = Part.CharaState(node)?.Look;
            var rows = new List<object>();
            if (look != null)
                foreach (var r in look.Rows)
                    rows.Add(new Dictionary<string, object>
                    {
                        ["part"] = r.Key.Part, ["renderer"] = r.Key.Renderer, ["mark"] = r.Mark, ["holes"] = r.Holes.Count, ["derivations"] = r.Derivations, ["deriveMs"] = Round(r.DeriveMs),
                        ["cloth"] = r.IsCloth, ["lookCopy"] = r.LookCopy != null, ["marked"] = r.MarkedMaterials, ["reach"] = Round(r.Reach),
                    });
            return new Dictionary<string, object>
            {
                ["rows"] = rows, ["reveals"] = look?.Reveals ?? 0, ["revealPending"] = look?.RevealPending ?? false, ["streamWrites"] = ClothLook.StreamWrites, ["markWrites"] = ClothLook.MarkWrites,
                ["copiesMade"] = ClothLook.CopiesMade, ["lookCopiesNow"] = ClothLook.LookCopiesNow, ["holeTexturesNow"] = ClothLook.HoleTexturesNow, ["frame"] = Time.frameCount,
            };
        }

        /// <summary>QW4: ClothInstance.Rebuild() timed n times; the look's derivation of the rebuilt copy runs in the part's next LateApply (read it with .look).</summary>
        static object Rebuild(string node, string part, string renderer, int n)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var r = RowFor(node, key);
            int d0 = r?.Derivations ?? 0;
            var all = new List<double>();
            for (int k = 0; k < Math.Max(1, n); k++)
            {
                var sw = Stopwatch.StartNew();
                inst.Rebuild();
                all.Add(Round(Ms(sw)));
            }
            return new Dictionary<string, object>
            {
                ["rebuilds"] = all, ["least"] = all.Min(), ["derivationsBefore"] = d0, ["torn"] = inst.IsTorn, ["operations"] = inst.TearOperations, ["added"] = inst.AddedVertices,
                ["copyVersion"] = inst.CopyVersion, ["frame"] = Time.frameCount,
            };
        }

        static int FormatSize(UnityEngine.Rendering.VertexAttributeFormat f)
        {
            switch (f)
            {
                case UnityEngine.Rendering.VertexAttributeFormat.Float32:
                case UnityEngine.Rendering.VertexAttributeFormat.UInt32:
                case UnityEngine.Rendering.VertexAttributeFormat.SInt32: return 4;
                case UnityEngine.Rendering.VertexAttributeFormat.Float16:
                case UnityEngine.Rendering.VertexAttributeFormat.UNorm16:
                case UnityEngine.Rendering.VertexAttributeFormat.SNorm16:
                case UnityEngine.Rendering.VertexAttributeFormat.UInt16:
                case UnityEngine.Rendering.VertexAttributeFormat.SInt16: return 2;
                default: return 1;
            }
        }

        /// <summary>A mesh's bytes by its own streams (vertex buffers x vertices, indices, bone weights, bind poses) and the UV6 channel's part of them; the profiler's
        /// figure beside (0 in a player without the profiler).</summary>
        static Dictionary<string, object> MeshBytes(Mesh m)
        {
            var d = new Dictionary<string, object>();
            if (!m) return d;
            long vb = 0, idx = 0, uv6 = 0, weights = 0;
            for (int s = 0; s < m.vertexBufferCount; s++) vb += (long)m.GetVertexBufferStride(s) * m.vertexCount;
            if (m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord6))
                uv6 = (long)m.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord6) * FormatSize(m.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.TexCoord6)) * m.vertexCount;
            for (int sm = 0; sm < m.subMeshCount; sm++) idx += (long)m.GetIndexCount(sm);
            idx *= m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2;
            try { if (m.isReadable) weights = (long)m.GetAllBoneWeights().Length * 8 + m.vertexCount; } catch (Exception) { weights = -1; }
            long bind = (long)m.bindposeCount * 64;
            d["vertices"] = m.vertexCount; d["vertexBuffers"] = vb; d["indices"] = idx; d["weights"] = weights; d["bindposes"] = bind; d["uv6"] = uv6;
            d["blendShapes"] = m.blendShapeCount; d["total"] = vb + idx + Math.Max(0, weights) + bind;
            d["profiler"] = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m);
            return d;
        }

        /// <summary>QW8: the instance's bytes (7.3's OW9 measure, ClothInstance.Bytes), the drawn mesh and the source mesh by their streams, the look's own arrays.</summary>
        static object Bytes(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Inst(node, key);
            var r = RowFor(node, key);
            var smr = SmrOf(node, key);
            var res = new Dictionary<string, object> { ["part"] = key.Part, ["renderer"] = key.Renderer, ["drawn"] = MeshBytes(smr ? smr.sharedMesh : null), ["drawnName"] = smr && smr.sharedMesh ? smr.sharedMesh.name : null };
            if (inst != null)
            {
                res["instance"] = inst.Bytes; res["sim"] = inst.Sim?.Bytes ?? 0; res["copy"] = MeshBytes(inst.Copy); res["torn"] = inst.IsTorn; res["added"] = inst.AddedVertices;
                res["sourceVertices"] = inst.SourceVertexCount;
            }
            if (r != null)
            {
                res["stream"] = (long)(r.Stream?.Length ?? 0) * 4;
                res["edges"] = (long)(r.Edges?.Count ?? 0) * 8;
                res["lookCopy"] = r.LookCopy ? MeshBytes(r.LookCopy) : null;
                res["holeTexture"] = r.Holes.Count > 0 ? 64L * 16 : 0L;
            }
            return res;
        }

        /// <summary>UndressTest.S03Drag: the kept particle nearest the centroid + 1.5 x her forward (a bottom: at the garment's lowest height), the path of 16 points
        /// along her forward (top) or down (bottom) over dist units.</summary>
        static object S03Drag(string node, string part, string renderer, bool top, float dist)
        {
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var x = Here(node, key);
            var kept = Kept(inst);
            var (fwd, _) = Axes(node);
            var f = new Vector3(fwd.x, 0f, fwd.z).normalized;
            var c = Vector3.zero;
            float ymin = float.PositiveInfinity;
            int nk = 0;
            for (int i = 0; i < x.Length; i++) { if (!kept[i]) continue; c += x[i]; ymin = Math.Min(ymin, x[i].y); nk++; }
            c /= Math.Max(1, nk);
            var q = c + 1.5f * f;
            if (!top) q.y = ymin;
            int centre = 0;
            float bd = float.PositiveInfinity;
            for (int i = 0; i < x.Length; i++) { if (!kept[i]) continue; float d = Vector3.Distance(x[i], q); if (d < bd) { bd = d; centre = i; } }
            var dir = top ? f : Vector3.down;
            var pts = new List<float[]>();
            for (int i = 1; i <= 16; i++) pts.Add(A(x[centre] + dir * (dist * i / 16f)));
            return new Dictionary<string, object> { ["centre"] = centre, ["at"] = A(x[centre]), ["path"] = pts, ["particles"] = x.Length };
        }

        /// <summary>The camera the user sees through: the Studio view's, else the scene's view camera (-noUi).</summary>
        static Camera ViewCam()
        {
            var ui = UiHost.Current?.Context;
            if (ui?.Viewport != null && ui.Viewport.ViewCamera) return ui.Viewport.ViewCamera;
            return Rt.GetPart<SceneViewCamera>()?.Camera;
        }

        /// <summary>QW2: points of the garment's surface as drawn now whose normal faces away from the view camera and that lie at least margin behind the plane
        /// through her hips across the view (holes there cannot reach a pixel of the frame), at least 0.05 apart, the farthest first.</summary>
        static object BackPoints(string node, string part, string renderer, int n, float margin)
        {
            var key = KeyOf(node, part, renderer);
            var cam = ViewCam() ?? throw new InvalidOperationException("no view camera");
            var smr = SmrOf(node, key) ?? throw new InvalidOperationException("no renderer " + key.Renderer);
            var hips = Chara(node).Context.BodyBones["cf_J_Hips"].position;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var v = baked.vertices;
            var nr = baked.normals;
            UnityEngine.Object.Destroy(baked);
            var M = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var view = cam.transform.forward;
            var cand = new List<(float depth, Vector3 p)>();
            for (int i = 0; i < v.Length; i++)
            {
                var p = M.MultiplyPoint3x4(v[i]);
                var nw = nr != null && nr.Length == v.Length ? M.MultiplyVector(nr[i]) : Vector3.zero;
                float depth = Vector3.Dot(p - hips, view);
                if (depth < margin || Vector3.Dot(nw, p - cam.transform.position) <= 0f) continue;
                cand.Add((depth, p));
            }
            cand.Sort((a, b) => b.depth.CompareTo(a.depth));
            var chosen = new List<Vector3>();
            foreach (var (_, p) in cand)
            {
                if (chosen.Count >= n) break;
                bool far = true;
                foreach (var q in chosen) if ((q - p).sqrMagnitude < 0.05f * 0.05f) { far = false; break; }
                if (far) chosen.Add(p);
            }
            return new Dictionary<string, object>
            {
                ["points"] = chosen.Select(A).ToList(), ["candidates"] = cand.Count, ["vertices"] = v.Length, ["leastDepth"] = chosen.Count == 0 ? (double?)null : Round(chosen.Min(p => Vector3.Dot(p - hips, view))),
                ["camera"] = cam.name,
            };
        }

        /// <summary>The camera's frame rendered into an 8-bit target and read back in memory (the camera's own target and aspect kept).</summary>
        static Color32[] ViewFrame(Camera cam, out int w, out int h)
        {
            w = cam.pixelWidth; h = cam.pixelHeight;
            if (w <= 0 || h <= 0) { w = 1920; h = 1080; }
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var keep = cam.targetTexture;
            try { cam.targetTexture = rt; cam.Render(); }
            finally { cam.targetTexture = keep; }
            var req = UnityEngine.Rendering.AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
            req.WaitForCompletion();
            if (req.hasError) { RenderTexture.ReleaseTemporary(rt); throw new InvalidOperationException("the read-back failed"); }
            var px = new Color32[w * h];
            req.GetData<Color32>().CopyTo(px);
            RenderTexture.ReleaseTemporary(rt);
            return px;
        }

        static int Differ(Color32[] a, Color32[] b)
        {
            int n = 0;
            for (int i = 0; i < a.Length && i < b.Length; i++) if (a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b) n++;
            return n;
        }

        /// <summary>The worn clothes renderers of a character (parts clothes:*), as drawn now.</summary>
        static List<Renderer> ClothesRenderers(string node)
        {
            var l = new List<Renderer>();
            foreach (var p in Part.Worn(node) ?? new List<ClothWornPart>())
            {
                if (!(p.Part ?? "").StartsWith("clothes:", StringComparison.Ordinal)) continue;
                foreach (var w in p.Renderers) { var s = SmrOf(node, w.Key); if (s && !l.Contains(s)) l.Add(s); }
            }
            return l;
        }

        /// <summary>QW2: the share of the view's frame the character's clothes cover: the frame against the same frame with them hidden (forceRenderingOff, put back at once).</summary>
        static object Coverage(string node)
        {
            var cam = ViewCam() ?? throw new InvalidOperationException("no view camera");
            var cl = ClothesRenderers(node);
            var on = ViewFrame(cam, out int w, out int h);
            Color32[] off = null;
            MOff(cl, () => off = ViewFrame(cam, out _, out _));
            int d = Differ(on, off);
            return new Dictionary<string, object> { ["px"] = d, ["of"] = w * h, ["share"] = Round(d / (double)(w * h)), ["renderers"] = cl.Select(r => r.name).ToList(), ["w"] = w, ["h"] = h };
        }

        /// <summary>QP11: the pixels the garment's mark changes in the view's frame: the frame with the mark against the same frame with the keyword off on the row's
        /// marked materials (put back at once); two renders with the mark for the noise.</summary>
        static object CutPx(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var cam = ViewCam() ?? throw new InvalidOperationException("no view camera");
            var smr = SmrOf(node, key);
            var mats = new List<Material>();
            if (smr) foreach (var m in smr.sharedMaterials) { if (!m) continue; var kw = ClothLook.KeywordOf(m); if (kw.isValid && m.IsKeywordEnabled(kw) && !mats.Contains(m)) mats.Add(m); }
            var a = ViewFrame(cam, out int w, out int h);
            var b = ViewFrame(cam, out _, out _);
            foreach (var m in mats) m.SetKeyword(ClothLook.KeywordOf(m), false);
            Color32[] off;
            try { off = ViewFrame(cam, out _, out _); }
            finally { foreach (var m in mats) if (m) m.SetKeyword(ClothLook.KeywordOf(m), true); }
            return new Dictionary<string, object> { ["cutPx"] = Differ(a, off), ["noise"] = Differ(a, b), ["marked"] = mats.Count, ["w"] = w, ["h"] = h, ["frame"] = Time.frameCount };
        }

        /// <summary>QW6: the masks' last refresh (ClothMasks.LastMs, read by name), the look's coverages so far, the body's upper switch of the last refresh (state,
        /// revealed vertices, texels; filled on the coverage path and on the game column alike), the game columns' revealed vertices (LookRevealed), the look's reveals.</summary>
        static object Masks(string node)
        {
            var cs = Part.CharaState(node);
            var m = cs?.Masks;
            var up = m?.Coverage.Upper;
            return new Dictionary<string, object>
            {
                ["masks"] = m != null, ["lastMs"] = m == null ? null : Num(m, "LastMs"), ["readbackMs"] = m == null ? null : Num(m, "ReadbackMs"), ["lookRevealed"] = m == null ? null : Num(m, "LookRevealed"),
                ["upperState"] = up?.State, ["upperRevealed"] = up?.Revealed, ["upperTexels"] = up?.Texels,
                ["lookCoverages"] = ClothMasks.LookCoverages, ["reveals"] = cs?.Look?.Reveals ?? 0, ["revealPending"] = cs?.Look?.RevealPending ?? false,
                ["coverageDirty"] = cs?.CoverageDirty ?? false, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(),
            };
        }

        static object Shots()
        {
            var s = ClothShotHoles.Of(Rt);
            var r = new Dictionary<string, object>
            {
                ["exists"] = s != null, ["rayMs"] = ClothShotHoles.RayMs, ["on"] = ClothShotHoles.On, ["size"] = ClothShotHoles.Size, ["sharedReads"] = WetTargets.SharedReads,
                ["mostReadsInFrame"] = WetTargets.MostReadsInFrame, ["frame"] = Time.frameCount,
            };
            if (s == null) return r;
            r["shots"] = s.Shots; r["holesMade"] = s.HolesMade; r["holesLate"] = s.HolesLate; r["crossings"] = s.Crossings; r["tests"] = s.Tests; r["carriedTests"] = s.CarriedTests;
            r["mostFramesLate"] = s.MostFramesLate; r["refused"] = s.Refused; r["dropped"] = s.Dropped; r["edits"] = s.Edits; r["noDevice"] = s.NoDevice;
            r["lastShotMs"] = Round(s.LastShotMs); r["lastShotTests"] = s.LastShotTests; r["waiting"] = s.Waiting; r["pendingHoles"] = s.PendingHoles;
            r["frames"] = s.Frames.Select(f => (object)new Dictionary<string, object>
            {
                ["frame"] = f.Frame, ["ms"] = Round(f.Ms), ["longestTest"] = Round(f.LongestTest), ["editMs"] = Round(f.EditMs), ["tests"] = f.Tests, ["reads"] = f.Reads, ["carried"] = f.Carried, ["holes"] = f.Holes,
            }).ToList();
            r["shotsSeen"] = s.ShotsSeen.Select(x => (object)new Dictionary<string, object> { ["id"] = x.Id, ["frame"] = x.Frame, ["candidates"] = x.Candidates, ["mostLate"] = x.MostLate }).ToList();
            r["lateTests"] = s.LateTests.ToList();
            return r;
        }

        static object ShotsReset()
        {
            ClothShotHoles.For(Rt).ResetNumbers();
            WetTargets.ResetReadCounts();
            return new Dictionary<string, object> { ["reset"] = true, ["frame"] = Time.frameCount };
        }

        static object ShotsSet(float? ms, bool? on)
        {
            float before = ClothShotHoles.RayMs;
            bool onBefore = ClothShotHoles.On;
            if (ms != null) ClothShotHoles.RayMs = ms.Value;
            if (on != null) ClothShotHoles.On = on.Value;
            return new Dictionary<string, object> { ["rayMsBefore"] = before, ["rayMs"] = ClothShotHoles.RayMs, ["onBefore"] = onBefore, ["on"] = ClothShotHoles.On };
        }

        static object SurfaceLine(string node, string part, string renderer, List<float> at, List<float> dir, float half, int count)
        {
            if (at == null || at.Count != 3) throw new ArgumentException("at is [x, y, z]");
            var key = KeyOf(node, part, renderer);
            var inst = Need(node, key);
            var x = Here(node, key);
            var kc = Kept(inst);
            var (_, right) = Axes(node);
            var c = new Vector3(at[0], at[1], at[2]);
            var d = dir != null && dir.Count == 3 ? new Vector3(dir[0], dir[1], dir[2]).normalized : right;
            var a = c - d * half;
            var b = c + d * half;
            var pts = new List<float[]>();
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                var q = Vector3.Lerp(a, b, i / (float)Math.Max(1, count - 1));
                int bi = -1;
                float bd = float.PositiveInfinity;
                for (int p = 0; p < x.Length; p++) { if (!kc[p]) continue; float dd = (x[p] - q).sqrMagnitude; if (dd < bd) { bd = dd; bi = p; } }
                if (bi < 0 || bi == last) continue;
                last = bi;
                pts.Add(A(x[bi]));
            }
            return new Dictionary<string, object> { ["points"] = pts, ["renderer"] = key.Renderer, ["particles"] = x.Length };
        }

        // ------------------------------------------------------------ the burst (QW10, QG10)

        static bool burstOn, burstJustEnded;
        static string burstNode, burstError;
        static long burstT0, burstEnd, burstNext, burstEvery;
        static int burstFired, burstMissed, burstFiredThisFrame;
        static Vector3 burstMuzzle;
        static readonly List<double> burstTimes = new List<double>();

        static RagdollBodyPart ChestOf(string node) =>
            (Rt.GetPart<RagdollPart>()?.BodyOf(node) ?? throw new InvalidOperationException("no ragdoll body of " + node)).Part(RagdollParts.Chest)
            ?? throw new InvalidOperationException("no chest part");

        /// <summary>QW10: a burst at the chest of the character's ragdoll (it should be running: knocked down): one shot each 1/rate s of real time, fired at the
        /// start of the first frame it is due in (RagdollShots.Fire as the Editor's QG10: from 6 units in front of the chest, towards the chest's centre of mass).</summary>
        static object Burst(string node, float seconds, float rate)
        {
            if (burstOn) throw new InvalidOperationException("a burst runs");
            var chest = ChestOf(node);
            var (fwd, _) = Axes(node);
            burstNode = node;
            burstMuzzle = chest.Rb.worldCenterOfMass + fwd * 6f;
            burstEvery = (long)(Stopwatch.Frequency / Math.Max(0.1, rate));
            burstT0 = Stopwatch.GetTimestamp();
            burstNext = burstT0;
            burstEnd = burstT0 + (long)(seconds * Stopwatch.Frequency);
            burstFired = burstMissed = 0;
            burstTimes.Clear();
            burstError = null;
            burstOn = true;
            return new Dictionary<string, object> { ["started"] = true, ["muzzle"] = A(burstMuzzle), ["t0"] = burstT0, ["frame"] = Time.frameCount };
        }

        static void BurstFrame()
        {
            if (!burstOn) return;
            long now = Stopwatch.GetTimestamp();
            if (now >= burstEnd) { burstOn = false; burstJustEnded = true; return; }
            if (now < burstNext) return;
            // one shot a frame; a frame that came later than two intervals counts the shots it skipped (the burst keeps real time)
            while (burstNext + burstEvery <= now) { burstNext += burstEvery; burstMissed++; }
            burstNext += burstEvery;
            var chest = ChestOf(burstNode);
            var aim = chest.Rb.worldCenterOfMass;
            RagdollShots.For(Rt).Fire(burstMuzzle, (aim - burstMuzzle).normalized, burstMuzzle, 181f, false);
            burstFired++;
            burstFiredThisFrame++;
            burstTimes.Add(Round(Ms(now - burstT0)));
        }

        static object BurstTake() => new Dictionary<string, object>
        {
            ["on"] = burstOn, ["done"] = !burstOn, ["fired"] = burstFired, ["missed"] = burstMissed, ["times"] = burstTimes.ToList(), ["burstError"] = burstError, ["frame"] = Time.frameCount,
        };

        // ------------------------------------------------------------ the «Quick tear» record (QW7)

        static bool quickHooked;
        static string quickNode;
        static DrapeSessionResult quickLast;
        static long quickTs;
        static int quickFrame;

        static void OnSessionEnded(string node, DrapeSessionResult r) { quickNode = node; quickLast = r; quickTs = Stopwatch.GetTimestamp(); quickFrame = Time.frameCount; }

        static object Quick(bool clear)
        {
            if (!quickHooked) { Part.SessionEnded += OnSessionEnded; quickHooked = true; }
            if (clear) { quickLast = null; quickNode = null; quickTs = 0; }
            var q = quickLast?.Quick;
            var d = new Dictionary<string, object> { ["hooked"] = quickHooked, ["node"] = quickNode, ["endTs"] = quickTs, ["endFrame"] = quickFrame, ["frequency"] = Stopwatch.Frequency };
            if (quickLast != null) d["session"] = Dump(quickLast);
            if (q != null)
            {
                d["quick"] = Dump(q);
                if (Member(q, "Ops") is System.Collections.ICollection ops) d["rows"] = ops.Count;
            }
            return d;
        }

        // ------------------------------------------------------------ QS4, QV5, QP11

        static object WeakSpots(string node, string part, string renderer, List<float> pts, float radius, float strength, bool raise)
        {
            var p = new List<Vector3>();
            for (int i = 0; i + 2 < pts.Count; i += 3) p.Add(new Vector3(pts[i], pts[i + 1], pts[i + 2]));
            var r = Ops.UndressWeakSpots(node, part, string.IsNullOrEmpty(renderer) ? null : renderer, p, radius, strength, raise, User);
            return new Dictionary<string, object> { ["opOk"] = r.Ok, ["opCode"] = r.Code, ["opError"] = r.Message, ["value"] = r.Value is int k ? k : (int?)null, ["points"] = p.Count };
        }

        static object ItemMarked(string item)
        {
            var holder = Rt.FindItem(item)?.HolderObject;
            int marked = 0, materials = 0, renderers = 0, uv6 = 0;
            if (holder)
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    foreach (var m in r.sharedMaterials) { if (!m) continue; materials++; var kw = ClothLook.KeywordOf(m); if (kw.isValid && m.IsKeywordEnabled(kw)) marked++; }
                    var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord6)) uv6++;
                }
            return new Dictionary<string, object> { ["found"] = (bool)holder, ["renderers"] = renderers, ["materials"] = materials, ["marked"] = marked, ["meshesWithChannel6"] = uv6 };
        }

        static object TearLog(string node, string part, string renderer)
        {
            var key = KeyOf(node, part, renderer);
            var log = DrapeOf(node, key)?.Tear;
            var ops = new List<object>();
            if (log != null) foreach (var o in log.Operations) ops.Add(Dump(o));
            return new Dictionary<string, object>
            {
                ["renderer"] = key.Renderer, ["log"] = log != null, ["operations"] = ops, ["groupCount"] = log == null ? null : Num(log, "GroupCount"), ["hasTags"] = log == null ? null : Member(log, "HasTags"),
            };
        }
    }
}
