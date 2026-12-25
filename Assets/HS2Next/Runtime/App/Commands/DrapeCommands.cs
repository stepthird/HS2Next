// The commands of the drape tools (group "cloth", owner core, Since 1.4.0, experimental): a still garment dragged along a path or brushed (freeze, pin, push,
// smooth, restore) without gravity, every free particle frozen or thawed, its inner flaps removed or restored, its weights re-painted, the body masks, a
// re-settle after a pose change, a store row applied, what the tools hold now, and a cancel.
//   cloth.drag, .stroke, .freeze, .flaps, .weights, .masks, .resettle, .def.apply, .inspect, .cancel
// `key` names a built character, `part` a part key as cloth.use takes it, `renderer` one worn renderer of the part (absent: the part's only still cloth instance,
// else bad_args listing them); a point is [x, y, z] (world) or {key, bone, offset}, taken where it is when the request arrives. What lasts goes through
// StudioOps.Drape (one history entry each; `undo: false` and a client's batch as every property command). A drag, a stroke, a flap removal and a re-settle run
// over frames from the inputs of the request's frame (the body field baked first when the pose has none) and answer when they end; a cancel, an undo, a new scene
// or a rebuild ends them without an entry (unavailable, "cancelled: ..."). While a drag, a stroke, a settle or a re-settle of the character runs, the other
// commands that change its cloth answer busy (cloth.busyTool). Over a limit: bad_args with cloth.limit. Every command works without a graphics device; the masks'
// coverage then answers unavailable and the game's masks act.
using System;
using System.Collections.Generic;
using HS2Next.Api.Bridge;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.App.Commands
{
    public static class DrapeCommands
    {
        /// <summary>The commands of this file (CoreCommands.Phase72Names), in the order of the spec's table.</summary>
        public static readonly string[] Names =
        {
            "cloth.drag", "cloth.stroke", "cloth.freeze", "cloth.flaps", "cloth.weights", "cloth.masks", "cloth.resettle", "cloth.def.apply", "cloth.inspect", "cloth.cancel",
        };

        /// <summary>CommandSpec.Since of these commands (the Api's version, as 7.1's cloth commands).</summary>
        public const string Since72 = "1.4.0";
        /// <summary>The timeout of the commands that run over frames (cloth.drag, cloth.stroke, cloth.flaps, cloth.resettle), seconds.</summary>
        public const double RunTimeoutSec = 180;

        const string KeyDoc = "a built character";
        const string PartDoc = "clothes:<kind or 0..7> or acc:<id>, a still cloth part";
        const string RendererDoc = "one worn renderer of the part; absent: the part's only still cloth instance";
        const string PointDoc = "[x, y, z] or {key, bone, offset}";
        const string CoverageRowDoc = "{state, vertices, revealed, texels}: state game, off, coverage or unavailable (coverage without a graphics device: the game's mask acts); vertices of the masked mesh, those revealed, texels revealed";

        static CommandSpec Spec(string name, string summary, CommandFlags flags) =>
            CommandKit.Spec(name, summary, ClothCommands.GroupName).WithSince(Since72).WithFlags(flags | CommandFlags.Experimental);

        /// <summary>Registers the drape tools' cloth.* (group cloth, after 7.1's).</summary>
        public static void Register(ICommandRegistry r, AppCore app)
        {
            CommandKit.Register(r, app, Spec("cloth.drag", "Drags a draped garment by a point along a path without gravity, then lets it rest; one history entry «Drag». The garment keeps the shape the path leaves.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("at", ArgTypes.Any, "the point (" + PointDoc + "); the garment's particle nearest to it is the grab's centre", true)
                    .Arg("path", ArgTypes.ArrayOf(ArgTypes.Any), "the grab's target, point after point (" + PointDoc + "), 1 to 256 points", true)
                    .Arg("radius", ArgTypes.Float, "units, 0.01 to 0.8: the particles within it follow, less and less", false, StudioOps.DrapeRadius)
                    .Arg("strength", ArgTypes.Float, "0 to 1: how firmly the grab holds", false, StudioOps.DrapeDragStrength)
                    .Arg("stepsPer", ArgTypes.Int, "steps after each point, 1 to 120", false, StudioOps.DrapeStepsPer)
                    .Arg("relax", ArgTypes.Bool, "false: the shape is kept at the last point without the rest after it", false, true)
                    .Return("centre", ArgTypes.Int, "the render vertex of the grab's centre")
                    .Return("steps", ArgTypes.Int, "the steps along the path")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Return("settled", ArgTypes.Bool, "true when the garment came to rest before the rest's last step")
                    .Return("moved", ArgTypes.Float, "the centre's distance from its start, units")
                    .Example("{\"cmd\":\"cloth.drag\",\"key\":\"<id>\",\"part\":\"clothes:bottom\",\"at\":{\"key\":\"<id>\",\"bone\":\"cf_J_Hips\",\"offset\":[0,0,1.2]},\"path\":[[0,9,1.5],[0,8.5,1.6]]}")
                    .WithTimeout(RunTimeoutSec),
                Drag);
            CommandKit.Register(r, app, Spec("cloth.stroke", "Brushes a draped garment at points without gravity: freeze or thaw, pin or unpin, push out or pull in, smooth, or restore towards its own shape; the brush moves the particles and the garment rests after the stroke; one history entry («Freeze», «Pin», «Push», «Smooth», «Restore»).", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("tool", ArgTypes.Enum(DrapeModes.Strokes), "the brush", true)
                    .Arg("points", ArgTypes.ArrayOf(ArgTypes.Any), "points on or near the garment (" + PointDoc + "), 1 to 1024: each a brush centre at its nearest particle", true)
                    .Arg("radius", ArgTypes.Float, "units, 0.01 to 0.8", false, StudioOps.DrapeRadius)
                    .Arg("strength", ArgTypes.Float, "0.05 to 1", false, StudioOps.DrapeStrokeStrength)
                    .Arg("from", ArgTypes.Any, "freeze, thaw, pin, unpin: the eye (" + PointDoc + "); only the particles seen from it are brushed; absent: every particle within the radius")
                    .Arg("amount", ArgTypes.Float, "push, pull: units per point at the centre and full strength, above 0 and at most 0.1", false, StudioOps.DrapeAmount)
                    .Arg("relax", ArgTypes.Bool, "push, pull, smooth, restore: false keeps the shape without the rest after the last point", false, true)
                    .Return("touched", ArgTypes.Int, "the particles the brush reached")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after the stroke (0 for freeze, thaw, pin, unpin)")
                    .Example("{\"cmd\":\"cloth.stroke\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"tool\":\"freeze\",\"points\":[[0,12,0.8]]}")
                    .WithTimeout(RunTimeoutSec),
                Stroke);
            CommandKit.Register(r, app, Spec("cloth.freeze", "Freezes every free particle of a draped garment where it is, or thaws every frozen one; one history entry «Freeze».", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("all", ArgTypes.Bool, "true: every particle that is not pinned is frozen; false: every one thaws", true)
                    .Return("frozen", ArgTypes.Int, "the particles frozen after it")
                    .Example("{\"cmd\":\"cloth.freeze\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"all\":true}"),
                Freeze);
            CommandKit.Register(r, app, Spec("cloth.flaps", "Removes the inner flaps of a garment (the faces that hang inwards from an open or folded edge, found with the body field) or restores every face; one history entry «Inner flaps», saved in the garment's definition.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("op", ArgTypes.Enum(StudioOps.DrapeFlapsRemove, StudioOps.DrapeFlapsRestore), "remove or restore", true)
                    .Return("removed", ArgTypes.Int, "the triangles removed now")
                    .Return("triangles", ArgTypes.Int, "the garment's triangles")
                    .Example("{\"cmd\":\"cloth.flaps\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"op\":\"remove\"}")
                    .WithTimeout(RunTimeoutSec),
                Flaps);
            CommandKit.Register(r, app, Spec("cloth.weights", "Re-paints a draped garment's skin weights from the garment itself, the body, or a reference top or bottom, keeping its shape at the pose now; one history entry «Weights».", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("source", ArgTypes.Enum(StudioOps.DrapeWeightSources), "original, body, top or bottom; absent: bottom for bottoms, pantyhose, socks and shoes, top otherwise")
                    .Return("changed", ArgTypes.Int, "the render vertices whose weights changed")
                    .Return("addedBones", ArgTypes.Int, "bones added to the garment")
                    .Return("dropped", ArgTypes.Int, "influences dropped (their bone is not on the character)")
                    .Return("meanDistance", ArgTypes.Float, "the mean distance to the source, units")
                    .Return("maxDistance", ArgTypes.Float, "the largest distance to the source, units")
                    .Return("filled", ArgTypes.Int, "particles too far from the source, filled from their neighbours")
                    .Example("{\"cmd\":\"cloth.weights\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"source\":\"body\"}"),
                Weights);
            CommandKit.Register(r, app, Spec("cloth.masks", "Sets a character's body masks: upper, lower and bra, each as the game sets it, off, or made from where the draped cloth still covers the skin; one history entry «Body masks».", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, "a character", true)
                    .Arg("upper", ArgTypes.Enum(ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage), "the body's mask from the top; absent: as it is")
                    .Arg("lower", ArgTypes.Enum(ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage), "the body's lower mask; absent: as it is")
                    .Arg("bra", ArgTypes.Enum(ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage), "the bra's mask; absent: as it is")
                    .Return("masks", ArgTypes.Object, "{upper, lower, bra}: game, off or coverage after it")
                    .Return("coverage", ArgTypes.Object, "{upper, lower, bra}: each " + CoverageRowDoc)
                    .Example("{\"cmd\":\"cloth.masks\",\"key\":\"<id>\",\"upper\":\"coverage\"}"),
                Masks);
            CommandKit.Register(r, app, Spec("cloth.resettle", "Lets a character's draped garments settle again after a pose change, without gravity, keeping pins, frozen particles, seams and buttons; over frames, at its end one history entry «Drape».", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("parts", ArgTypes.ArrayOf(ArgTypes.String), "part keys; absent: every still cloth instance of the character")
                    .Arg("steps", ArgTypes.Int, "the most steps, 1 to 4800; absent: each part's settleSteps")
                    .Arg("wait", ArgTypes.Bool, "answer at the end; false: answer at once and read cloth.inspect", false, true)
                    .Return("instances", ArgTypes.ArrayOf(ArgTypes.Object), "with wait: {part, renderer, steps, settled, ms, maxMove}: settled false when it stopped at the most steps", false)
                    .Return("field", ArgTypes.Object, "with wait: {ms, cached}: the body field's time and whether the pose's field was there already", false)
                    .Return("started", ArgTypes.Int, "with wait false: how many instances settle", false)
                    .Example("{\"cmd\":\"cloth.resettle\",\"key\":\"<id>\"}")
                    .WithTimeout(RunTimeoutSec),
                Resettle);
            CommandKit.Register(r, app, Spec("cloth.def.apply", "Puts a definition of the store of garments on a worn garment of the same key; one history entry «Cloth».", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, "clothes:<kind or 0..7> or acc:<id>, a cloth part", true)
                    .Arg("renderer", ArgTypes.String, "one worn renderer of the part; absent: the part's only cloth renderer")
                    .Arg("no", ArgTypes.Int, "the store row's number (cloth.def.list)", true)
                    .Return("applied", ArgTypes.Bool, "true when the garment's definition changed")
                    .Return("def", ArgTypes.String, "the definition's resource in the scene; null: the defaults")
                    .Example("{\"cmd\":\"cloth.def.apply\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"no\":74100001}"),
                DefApply);
            CommandKit.Register(r, app, Spec("cloth.inspect", "What the drape tools hold for a character: its drape in progress, its body field, each garment's frozen and pinned particles, removed faces, seams, buttons and weights, its masks and their coverage, and the last re-settle; with no key the garments of every character with cloth.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, "a character; absent: the garment rows of every character with cloth")
                    .Arg("part", ArgTypes.String, "one part; absent: every part")
                    .Return("session", ArgTypes.Object, "{mode, target {part, renderer}, steps, relaxing}, or null when no drape runs")
                    .Return("field", ArgTypes.Object, "{state, progress, voxel, ms, bytes}: state none, baking, ready, cancelled or stale (ready for another pose); null with no key")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), "{key, part, renderer, frozen, pinned, removedTriangles, doubleSided, weights, seams, buttons, broken, avoidOthers}: frozen and pinned are particles, null while the instance is not built; weights {source, addedBones} or null; source null when not known (a loaded drape)")
                    .Return("masks", ArgTypes.Object, "{upper, lower, bra}: game, off or coverage; null with no key")
                    .Return("coverage", ArgTypes.Object, "{upper, lower, bra}: each " + CoverageRowDoc + "; null with no key")
                    .Return("resettle", ArgTypes.Object, "{auto, last}: auto the scene's re-settle after pose changes; last {steps, settled, ms} of the last re-settle, or null")
                    .Example("{\"cmd\":\"cloth.inspect\",\"key\":\"<id>\"}"),
                Inspect);
            CommandKit.Register(r, app, Spec("cloth.cancel", "Stops a character's body field bake, drape or settle without a history entry; the garment keeps the shape it had before.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("what", ArgTypes.Enum(StudioOps.DrapeCancelWhat), "field, session (a drag or a stroke) or settle (a re-settle too)", true)
                    .Return("cancelled", ArgTypes.Int, "how many stopped: 0 when nothing ran; a settle counts its instances")
                    .Example("{\"cmd\":\"cloth.cancel\",\"key\":\"<id>\",\"what\":\"session\"}"),
                Cancel);
        }

        // ------------------------------------------------------------ arguments

        static string Part(CoreContext c)
        {
            string p = CommandKit.OptString(c, "part");
            if (p == null) throw new BridgeException(BridgeError.Missing("part", ArgTypes.String));
            return p;
        }

        static string Required(CoreContext c, string arg, params string[] allowed)
        {
            string v = CommandKit.OptString(c, arg);
            if (v == null) throw new BridgeException(BridgeError.Missing(arg, ArgTypes.String));
            if (Array.IndexOf(allowed, v) < 0) throw CommandKit.BadArgs(arg, string.Join(", ", allowed));
            return v;
        }

        static string Optional(CoreContext c, string arg, params string[] allowed)
        {
            string v = CommandKit.OptString(c, arg);
            if (v != null && Array.IndexOf(allowed, v) < 0) throw CommandKit.BadArgs(arg, string.Join(", ", allowed));
            return v;
        }

        static Vector3 Point(CoreContext c, string arg)
        {
            var t = WetCommands.Raw(c, arg);
            if (t == null) throw new BridgeException(BridgeError.Missing(arg, ArgTypes.Any));
            return WetCommands.PointOf(c, arg, t, false);
        }

        // an array of points, each where it is now; not an array, no point, or an element that is no point: bad_args
        static List<Vector3> Points(CoreContext c, string arg)
        {
            var t = WetCommands.Raw(c, arg);
            if (t == null) throw new BridgeException(BridgeError.Missing(arg, ArgTypes.ArrayOf(ArgTypes.Any)));
            if (!(t is JArray a)) throw CommandKit.BadArgs(arg, "an array of points (" + PointDoc + ")");
            var l = new List<Vector3>(a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                if (!(a[i] is JArray) && !(a[i] is JObject)) throw CommandKit.BadArgs(arg + "[" + i + "]", PointDoc);
                l.Add(WetCommands.PointOf(c, arg + "[" + i + "]", a[i], false));
            }
            return l;
        }

        static int Int(CoreContext c, string arg, int def) => CommandKit.OptInt(c, arg) ?? def;

        static float Float(CoreContext c, string arg, float def) => WetCommands.Number(c, arg) ?? def;

        // the end of a run of the part: its error, or the reply
        static void Answer<T>(IDeferredReply d, T run, Func<T, string> code, Func<T, string> error, Func<T, object> reply)
        {
            try
            {
                if (code(run) != null) d.Fail(new BridgeError(code(run), error(run)));
                else d.Complete(reply(run));
            }
            catch (Exception e) { d.Fail(e); }
        }

        // ------------------------------------------------------------ cloth.drag, cloth.stroke

        static object DragReply(DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            return new BridgeReply().With("centre", s.Centre).With("steps", s.Steps).With("relaxSteps", s.RelaxSteps).With("settled", s.Settled).With("moved", (double)s.Moved);
        }

        static object StrokeReply(DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            return new BridgeReply().With("touched", s.Touched).With("relaxSteps", s.RelaxSteps);
        }

        static object Drag(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var at = Point(c, "at");
            var path = Points(c, "path");
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeDrag(n.Id, part, CommandKit.OptString(c, "renderer"), at, path, Float(c, "radius", StudioOps.DrapeRadius),
                Float(c, "strength", StudioOps.DrapeDragStrength), Int(c, "stepsPer", StudioOps.DrapeStepsPer), CommandKit.OptBool(c, "relax") ?? true, CommandKit.Exec(c, StudioOps.Labels.ClothDrag)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return DragReply(run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(d, x, y => y.ErrorCode, y => y.Error, DragReply));
            return null;
        }

        static object Stroke(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string tool = Required(c, "tool", DrapeModes.Strokes);
            var points = Points(c, "points");
            Vector3? from = CommandKit.Absent(c, "from") ? (Vector3?)null : Point(c, "from");
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeStroke(n.Id, part, CommandKit.OptString(c, "renderer"), tool, points, Float(c, "radius", StudioOps.DrapeRadius),
                Float(c, "strength", StudioOps.DrapeStrokeStrength), from, Float(c, "amount", StudioOps.DrapeAmount),
                CommandKit.OptBool(c, "relax") ?? true, CommandKit.Exec(c, StudioOps.DrapeLabel(tool))));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return StrokeReply(run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(d, x, y => y.ErrorCode, y => y.Error, StrokeReply));
            return null;
        }

        // ------------------------------------------------------------ cloth.freeze, cloth.flaps, cloth.weights

        static object Freeze(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            bool? all = CommandKit.OptBool(c, "all");
            if (all == null) throw new BridgeException(BridgeError.Missing("all", ArgTypes.Bool));
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeFreeze(n.Id, part, CommandKit.OptString(c, "renderer"), all.Value, CommandKit.Exec(c, StudioOps.Labels.ClothFreeze)));
            return new BridgeReply().With("frozen", r.Value is int k ? k : 0);
        }

        static object FlapsReply(OpResult r)
        {
            var f = r.Value as DrapeFlapsResult;
            return new BridgeReply().With("removed", f?.Removed ?? 0).With("triangles", f?.Triangles ?? 0);
        }

        static object Flaps(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string op = Required(c, "op", StudioOps.DrapeFlapsRemove, StudioOps.DrapeFlapsRestore);
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeFlaps(n.Id, part, CommandKit.OptString(c, "renderer"), op, CommandKit.Exec(c, StudioOps.Labels.ClothFlaps)));
            var p = (DrapePending)r.Value;
            if (p.Done) return FlapsReply(CommandKit.Check(c, p.Result));
            var d = c.Ctx.Defer();
            p.WhenDone(x =>
            {
                try
                {
                    var res = x.Result;
                    if (res == null || !res.Ok) d.Fail(new BridgeError(res?.Code ?? BridgeCodes.Internal, res?.Message ?? "no result"));
                    else d.Complete(FlapsReply(res));
                }
                catch (Exception e) { d.Fail(e); }
            });
            return null;
        }

        static object Weights(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string source = Optional(c, "source", StudioOps.DrapeWeightSources);
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeWeights(n.Id, part, CommandKit.OptString(c, "renderer"), source, CommandKit.Exec(c, StudioOps.Labels.ClothWeights)));
            var w = r.Value as DrapeWeights ?? new DrapeWeights();
            return new BridgeReply().With("changed", w.Changed).With("addedBones", w.AddedBones).With("dropped", w.Dropped)
                .With("meanDistance", (double)w.MeanDistance).With("maxDistance", (double)w.MaxDistance).With("filled", w.Filled);
        }

        // ------------------------------------------------------------ cloth.masks, cloth.resettle, cloth.def.apply

        static object CoverageRow(DrapeCoverageRow x) =>
            new BridgeReply { ["state"] = x?.State ?? ClothMaskSet.Game, ["vertices"] = x?.Vertices ?? 0, ["revealed"] = x?.Revealed ?? 0, ["texels"] = x?.Texels ?? 0 };

        static object Coverage(DrapeCoverage v) =>
            v == null ? null : new BridgeReply { ["upper"] = CoverageRow(v.Upper), ["lower"] = CoverageRow(v.Lower), ["bra"] = CoverageRow(v.Bra) };

        static object MaskSet(ClothMaskSet m) =>
            m == null ? null : new BridgeReply { ["upper"] = m.Upper ?? ClothMaskSet.Game, ["lower"] = m.Lower ?? ClothMaskSet.Game, ["bra"] = m.Bra ?? ClothMaskSet.Game };

        static object Masks(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string[] states = { ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage };
            string upper = Optional(c, "upper", states), lower = Optional(c, "lower", states), bra = Optional(c, "bra", states);
            var ops = CommandKit.Ops(c);
            var r = CommandKit.Check(c, ops.DrapeMasks(n.Id, upper, lower, bra, CommandKit.Exec(c, StudioOps.Labels.ClothMasks)));
            return new BridgeReply().With("masks", MaskSet(ops.ClothBlock(n.Id)?.Masks ?? new ClothMaskSet())).With("coverage", Coverage(r.Value as DrapeCoverage ?? new DrapeCoverage()));
        }

        static object ResettleReply(ClothRun run)
        {
            var list = new List<object>();
            foreach (var s in run.Results)
                list.Add(new BridgeReply { ["part"] = s.Key.Part, ["renderer"] = s.Key.Renderer, ["steps"] = s.Steps, ["settled"] = s.Settled, ["ms"] = Math.Round(s.Ms, 1), ["maxMove"] = (double)s.MaxMove });
            var f = run.Field ?? new ClothFieldInfo();
            return new BridgeReply().With("instances", list).With("field", new BridgeReply { ["ms"] = Math.Round(f.Ms, 1), ["cached"] = run.Cached });
        }

        static object Resettle(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var parts = CommandKit.OptStrings(c, "parts");
            int? steps = CommandKit.OptInt(c, "steps");
            bool wait = CommandKit.OptBool(c, "wait") ?? true;
            var ops = CommandKit.Ops(c);
            var r = CommandKit.Check(c, ops.DrapeResettle(n.Id, parts, steps, CommandKit.Exec(c, StudioOps.Labels.ClothDrape)));
            var run = (ClothRun)r.Value;
            if (!wait)
            {
                int started = run.Done ? run.Results.Count : ops.ClothStatus(n.Id).FindAll(s => s.Instance != null && s.Mode == ClothPartEntry.ModeStill
                    && (parts == null || Array.Exists(parts, p => ClothPartKeys.Same(p, s.Part)))).Count;
                return new BridgeReply().With("started", started);
            }
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return ResettleReply(run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(d, x, y => y.ErrorCode, y => y.Error, ResettleReply));
            return null;
        }

        static object DefApply(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            int? no = CommandKit.OptInt(c, "no");
            if (no == null) throw new BridgeException(BridgeError.Missing("no", ArgTypes.Int));
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeDefApply(n.Id, part, CommandKit.OptString(c, "renderer"), no.Value, CommandKit.Exec(c, StudioOps.Labels.Cloth)));
            var a = r.Value as DrapeApplyResult ?? new DrapeApplyResult();
            return new BridgeReply().With("applied", a.Applied).With("def", a.Def);
        }

        // ------------------------------------------------------------ cloth.inspect, cloth.cancel

        static object InspectRow(DrapeInspectRow x) =>
            new BridgeReply
            {
                ["key"] = x.Key, ["part"] = x.Part, ["renderer"] = x.Renderer, ["frozen"] = x.Frozen, ["pinned"] = x.Pinned, ["removedTriangles"] = x.RemovedTriangles,
                ["doubleSided"] = x.DoubleSided, ["weights"] = x.Weights == null ? null : new BridgeReply { ["source"] = x.Weights.Source, ["addedBones"] = x.Weights.AddedBones },
                ["seams"] = x.Seams, ["buttons"] = x.Buttons, ["broken"] = x.Broken, ["avoidOthers"] = x.AvoidOthers,
            };

        static object Inspect(CoreContext c)
        {
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            string part = CommandKit.OptString(c, "part");
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeInspect(key?.Id, part));
            var x = (DrapeInspect)r.Value;
            var s = x.Session;
            var f = x.Field;
            var rows = new List<object>();
            foreach (var row in x.Rows) rows.Add(InspectRow(row));
            return new BridgeReply()
                .With("session", s == null ? null : new BridgeReply
                {
                    ["mode"] = s.Mode, ["target"] = new BridgeReply { ["part"] = s.Key.Part, ["renderer"] = s.Key.Renderer }, ["steps"] = s.Steps, ["relaxing"] = s.Relaxing,
                })
                .With("field", f == null ? null : new BridgeReply
                {
                    ["state"] = f.State, ["progress"] = Math.Round((double)f.Progress, 3), ["voxel"] = (double)f.Voxel, ["ms"] = Math.Round(f.Ms, 1), ["bytes"] = f.Bytes,
                })
                .With("rows", rows)
                .With("masks", MaskSet(x.Masks))
                .With("coverage", Coverage(x.Coverage))
                .With("resettle", new BridgeReply
                {
                    ["auto"] = x.ResettleAuto,
                    ["last"] = x.Last == null ? null : new BridgeReply { ["steps"] = x.Last.Steps, ["settled"] = x.Last.Settled, ["ms"] = Math.Round(x.Last.Ms, 1) },
                });
        }

        static object Cancel(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string what = Required(c, "what", StudioOps.DrapeCancelWhat);
            var r = CommandKit.Check(c, CommandKit.Ops(c).DrapeCancel(n.Id, what));
            return new BridgeReply().With("cancelled", r.Value is int k ? k : 0);
        }
    }
}
