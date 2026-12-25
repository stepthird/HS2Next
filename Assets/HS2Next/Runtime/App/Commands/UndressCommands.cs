// The commands of undressing, tearing and grabbing (group "cloth", owner core, Since 1.4.0, experimental): a garment's openings, an opening slid along the
// body, a garment taken off (slid off, lifted off, dropped on the floor, baked into an item there, its clothes state off), a slit torn, a line cut or a hole
// cut, the tears mended, the tears and the grabs read, a grab moved to a new target and the cloth following its grabs.
//   cloth.openings, .slide, .takeoff, .tear, .cut, .untear, .tears, .grab.move, .follow, .grabs
// `key` names a built character, `part` a part key as cloth.use takes it, `renderer` one worn renderer of the part (absent: the part's only still cloth instance,
// else bad_args listing them; cloth.takeoff acts on the part as a whole and takes renderer only with piece); a point is [x, y, z] (world) or {key, bone, offset},
// taken where it is when the request arrives, except cloth.grab.move's `to`, which the grab keeps as given (7.1's cloth.grab). What lasts goes through
// StudioOps.Undress (one history entry each; `undo: false` and a client's batch as every property command). A slide, a take-off, a tear, a cut, a grab's move and
// a follow run over frames from the inputs of the request's frame (the body field baked first when the pose has none) and answer when they end; a cancel, an
// undo, a new scene or a rebuild ends them without an entry (unavailable, "cancelled: ..."). While a session, a settle or a re-settle of the character runs, the
// commands that change its cloth answer busy (cloth.busyTool); while the character plays, those that solve answer busy (cloth.followPlays). A take-off never
// tears. Over a limit: bad_args
// with cloth.limit. Every command works without a graphics device; a take-off then makes no item (item null, unavailable says why).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.App.Commands
{
    public static class UndressCommands
    {
        /// <summary>The commands of this file (CoreCommands.Phase73Names), in the order of the spec's table.</summary>
        public static readonly string[] Names =
        {
            "cloth.openings", "cloth.slide", "cloth.takeoff", "cloth.tear", "cloth.cut", "cloth.untear", "cloth.tears", "cloth.grab.move", "cloth.follow", "cloth.grabs",
        };

        /// <summary>CommandSpec.Since of these commands (the Api's version, as 7.1's and 7.2's cloth commands).</summary>
        public const string Since73 = "1.4.0";
        /// <summary>The timeout of the commands that run over frames, seconds.</summary>
        public const double RunTimeoutSec = 180;

        const string KeyDoc = "a built character";
        const string PartDoc = "clothes:<kind or 0..7> or acc:<id>, a still cloth part worn now";
        const string RendererDoc = "one worn renderer of the part; absent: the part's only still cloth instance";
        const string PointDoc = "[x, y, z] or {key, bone, offset}";
        static readonly string OpenDoc = "units, 0 to " + ClothValues.MaxTearOpen.ToString("0.###", CultureInfo.InvariantCulture)
            + ": the gap between the two sides; absent: the garment's tearOpen (" + ClothValues.DefaultTearOpen.ToString("0.###", CultureInfo.InvariantCulture) + " unless set)";
        /// <summary>How far from the cloth a stroke's or a line's given point may lie (the runtime's ClothTopology.TearSnapReach), as the help writes it.</summary>
        static readonly string Reach = ClothTopology.TearSnapReach.ToString("0.###", CultureInfo.InvariantCulture);

        static CommandSpec Spec(string name, string summary, CommandFlags flags) =>
            CommandKit.Spec(name, summary, ClothCommands.GroupName).WithSince(Since73).WithFlags(flags | CommandFlags.Experimental);

        /// <summary>Registers undressing's, tearing's and grabbing's cloth.* (group cloth, after 7.2's).</summary>
        public static void Register(ICommandRegistry r, AppCore app)
        {
            CommandKit.Register(r, app, Spec("cloth.openings", "Lists a draped garment's openings (waist, hem, neck, sleeves, legs): where each lies now, the way it leaves the body and whether the limb has come out of it.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Return("openings", ArgTypes.ArrayOf(ArgTypes.Object), "{index, name, kind, particles, centre, radius, axis, limbEnd, left}: name waist, hem, neck, sleeve_L, sleeve_R, leg_L or leg_R; kind band (the garment's main opening: its rim around the body) or loop (an edge of the garment the body passes through); particles its count; centre and radius where the garment is now (units); axis the unit direction it leaves the body along; limbEnd the units left along the body to the end of the limb it must pass; left true when the limb has come out of it")
                    .Example("{\"cmd\":\"cloth.openings\",\"key\":\"<id>\",\"part\":\"clothes:bottom\"}"),
                Openings);
            CommandKit.Register(r, app, Spec("cloth.slide", "Slides a draped garment's opening along the body (down off the legs, up over the head, out of a sleeve) with the whole garment weakly held, then lets it rest; one history entry «Slide».", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("opening", ArgTypes.Any, "the opening's index or name (cloth.openings); absent: the garment's main opening (its waist or hem; socks, shoes and gloves have none: name one)")
                    .Arg("by", ArgTypes.Float, "units along the body (down the legs, up over the head, along an arm), -20 to 20: positive out of the body, negative back on; or to")
                    .Arg("to", ArgTypes.Any, "a point (" + PointDoc + ") for the opening's centre; or by")
                    .Arg("whole", ArgTypes.Bool, "true: the rest of the garment (or of the opening's own piece) is weakly held and comes along; false: the ring moves alone; absent: true for a main opening and for an opening of a part without one (a sock, a boot), false for the others (a sleeve, a neck, a leg of shorts)")
                    .Arg("stage", ArgTypes.Float, "units the ring moves a stage, 0.005 to 0.1", false, StudioOps.UndressStage)
                    .Arg("stepsPer", ArgTypes.Int, "steps each stage is held, 1 to 120", false, StudioOps.DrapeStepsPer)
                    .Arg("relax", ArgTypes.Bool, "false: the shape is kept at the last stage without the rest after it", false, true)
                    .Return("opening", ArgTypes.Int, "the opening slid (its index)")
                    .Return("steps", ArgTypes.Int, "the steps of the slide")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Return("settled", ArgTypes.Bool, "true when the garment came to rest before the rest's last step")
                    .Return("moved", ArgTypes.Float, "the opening's progress along its axis, units")
                    .Return("stuck", ArgTypes.Bool, "true when the opening stopped short on the body and the slide kept what it reached")
                    .Return("stuckAt", ArgTypes.String, "the body part it stopped at, or null")
                    .Return("atEnd", ArgTypes.Bool, "true when the opening reached the end of its way along the body and by was cut there (a waist ends at the feet)")
                    .Return("crossed", ArgTypes.ArrayOf(ArgTypes.String), "the body parts the opening passed through on its way (a forearm lying across it); empty when none")
                    .Return("tore", ArgTypes.Bool, "true when a garment that tears when pulled tore")
                    .Example("{\"cmd\":\"cloth.slide\",\"key\":\"<id>\",\"part\":\"clothes:bottom\",\"by\":3}")
                    .WithTimeout(RunTimeoutSec),
                Slide);
            CommandKit.Register(r, app, Spec("cloth.takeoff", "Takes a worn cloth garment off: slides it off the body, lifts what still holds, lets it fall to the floor, bakes it into an item there and sets its clothes state off; one history entry «Take off».", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, "clothes:<kind or 0..7> or acc:<id>, a still cloth part worn now (the part goes off as a whole)", true)
                    .Arg("renderer", ArgTypes.String, "with piece: the garment the piece belongs to; absent: the part's only still cloth instance")
                    .Arg("item", ArgTypes.Bool, "bake the fallen garment into an item (needs the graphics device)", false, true)
                    .Arg("at", ArgTypes.Any, "where to drop it (" + PointDoc + "); absent: in front of the character")
                    .Arg("piece", ArgTypes.Int, "a loose piece (cloth.tears): it alone falls, becomes its own item and leaves the garment; the clothes state stays")
                    .Return("steps", ArgTypes.Object, "{slide, lift, fall}: the steps of each stage")
                    .Return("settled", ArgTypes.Bool, "true when the fall came to rest before its last step")
                    .Return("forced", ArgTypes.Int, "particles lifted off with the body's contact off because their limb had not left the opening")
                    .Return("openingsForced", ArgTypes.ArrayOf(ArgTypes.String), "the openings those particles held (\"<renderer>: <opening>\")")
                    .Return("crossed", ArgTypes.ArrayOf(ArgTypes.String), "the body parts the garment passed through while it slid off (a forearm lying across its way); empty when none")
                    .Return("renderers", ArgTypes.ArrayOf(ArgTypes.String), "the renderers that fell")
                    .Return("leftOut", ArgTypes.ArrayOf(ArgTypes.String), "renderers of the part that are not cloth: they did not fall and are not in the item")
                    .Return("item", ArgTypes.String, "the item node the fallen garment became, or null")
                    .Return("unavailable", ArgTypes.String, "why no item was made when one was asked (no graphics device); absent otherwise", false)
                    .Return("states", ArgTypes.Object, "{kind: state}: every clothes kind whose state changed (2 off), the coupled ones included")
                    .Return("accessory", ArgTypes.Object, "an accessory part: {id, shown: false}, the accessory hidden; null for clothes")
                    .Example("{\"cmd\":\"cloth.takeoff\",\"key\":\"<id>\",\"part\":\"clothes:bottom\"}")
                    .WithTimeout(RunTimeoutSec),
                TakeOff);
            CommandKit.Register(r, app, Spec("cloth.tear", "Tears a draped garment open along a stroke: the stroke is moved onto the garment's surface near it (points farther than " + Reach + " units from the cloth are dropped) and opens every layer under it down to the skin; the two sides stand apart, then the garment rests; one history entry «Tear», saved with the drape. A stroke that touches nothing makes nothing.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("points", ArgTypes.ArrayOf(ArgTypes.Any), "the stroke on or near the garment (" + PointDoc + "), 2 to 1024 points; the stroke is moved onto the garment's surface", true)
                    .Arg("open", ArgTypes.Float, OpenDoc)
                    .Return("splits", ArgTypes.Int, "the vertices split")
                    .Return("added", ArgTypes.Int, "the render vertices added")
                    .Return("pieces", ArgTypes.Int, "the loose pieces of the garment after it")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Example("{\"cmd\":\"cloth.tear\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"points\":[[0,12,0.9],[0.4,11.6,0.9]]}")
                    .WithTimeout(RunTimeoutSec),
                Tear);
            CommandKit.Register(r, app, Spec("cloth.cut", "Cuts a draped garment along a line or cuts a round hole in it, by the bake cutter's rule (a new vertex on each crossed edge, every attribute kept): the line is moved onto the garment's surface near it (points farther than " + Reach + " units from the cloth are dropped) and the cut opens every layer under it down to the skin; then the garment rests; one history entry «Cut cloth» or «Hole», saved with the drape. A line or a hole that touches nothing makes nothing.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("kind", ArgTypes.Enum(StudioOps.UndressCutKinds), "line or hole", true)
                    .Arg("points", ArgTypes.ArrayOf(ArgTypes.Any), "line: the line (" + PointDoc + "), 2 to 1024 points")
                    .Arg("at", ArgTypes.Any, "hole: its centre (" + PointDoc + ")")
                    .Arg("radius", ArgTypes.Float, "hole: units, 0.005 to 1", false, StudioOps.UndressHoleRadius)
                    .Arg("normal", ArgTypes.Any, "line: a direction [x, y, z] the cut contains besides the line (the view's); absent: the surface's normal at the first point")
                    .Arg("open", ArgTypes.Float, OpenDoc)
                    .Arg("seed", ArgTypes.Int, "the operation's seed for the tear's look, 1 to 2147483647; absent: 1 + the operation's number")
                    .Return("clipped", ArgTypes.Int, "the triangles the cut crossed")
                    .Return("added", ArgTypes.Int, "the render vertices added")
                    .Return("removed", ArgTypes.Int, "the triangles removed (a hole's inside)")
                    .Return("pieces", ArgTypes.Int, "the loose pieces of the garment after it")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Example("{\"cmd\":\"cloth.cut\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"kind\":\"hole\",\"at\":[0,11,-0.8]}")
                    .WithTimeout(RunTimeoutSec),
                Cut);
            CommandKit.Register(r, app, Spec("cloth.untear", "Mends a draped garment's tears and cuts: the last one, or all of them; one history entry «Mend tears».", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("last", ArgTypes.Bool, "true: only the last tear, cut or hole", false, false)
                    .Return("operations", ArgTypes.Int, "the tears, cuts and holes left")
                    .Example("{\"cmd\":\"cloth.untear\",\"key\":\"<id>\",\"part\":\"clothes:top\"}"),
                Untear);
            CommandKit.Register(r, app, Spec("cloth.tears", "Lists the tears of a character's draped garments: the tears, cuts and holes each holds, the vertices they added, its loose pieces and whether it tears when pulled; with no key every character's.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, "a character; absent: every character with cloth")
                    .Arg("part", ArgTypes.String, "one part; absent: every part")
                    .Arg("renderer", ArgTypes.String, "one renderer of the part; absent: every one")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), "{part, renderer, operations, added, pieces, tearable, tearLimit}: pieces [{index, particles, triangles}] (empty while the instance is not built); tearLimit the stretch ratio at which it tears when pulled")
                    .Example("{\"cmd\":\"cloth.tears\",\"key\":\"<id>\"}"),
                Tears);
            CommandKit.Register(r, app, Spec("cloth.grab.move", "Gives a grab of a draped garment a new target, or none to keep its own, and lets the cloth follow it there in fixed steps; one history entry «Grab».", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, PartDoc, true)
                    .Arg("renderer", ArgTypes.String, RendererDoc)
                    .Arg("grab", ArgTypes.String, "the grab (cloth.grabs)", true)
                    .Arg("to", ArgTypes.Any, "the new target: [x, y, z] (world) or {key, bone, offset}, kept as given; absent: its target where it is now")
                    .Arg("steps", ArgTypes.Int, "fixed steps, 1 to 4800 (the same steps give the same drape); absent: as many as the stages need")
                    .Return("grab", ArgTypes.String, "the grab")
                    .Return("steps", ArgTypes.Int, "the steps of the follow")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Return("settled", ArgTypes.Bool, "true when the garment came to rest before the rest's last step")
                    .Return("reach", ArgTypes.Float, "the grabbed centre's distance to its target at the end, units")
                    .Example("{\"cmd\":\"cloth.grab.move\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"grab\":\"g1\",\"to\":[0,9,2],\"steps\":80}")
                    .WithTimeout(RunTimeoutSec),
                GrabMove);
            CommandKit.Register(r, app, Spec("cloth.follow", "Lets every grab of a character's draped garments bring the cloth to where its target is now (a hand, an item or a point that moved), in fixed steps; one history entry «Grab follows».", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("steps", ArgTypes.Int, "fixed steps, 1 to 4800; absent: as many as the stages need")
                    .Return("grabs", ArgTypes.Int, "the grabs that followed")
                    .Return("steps", ArgTypes.Int, "the steps of the follow")
                    .Return("relaxSteps", ArgTypes.Int, "the steps of the rest after it")
                    .Return("settled", ArgTypes.Bool, "true when the garments came to rest before the rest's last step")
                    .Return("reach", ArgTypes.Float, "the largest distance of a grabbed centre to its target at the end, units")
                    .Example("{\"cmd\":\"cloth.follow\",\"key\":\"<id>\",\"steps\":80}")
                    .WithTimeout(RunTimeoutSec),
                Follow);
            CommandKit.Register(r, app, Spec("cloth.grabs", "Lists the grabs of a character's draped garments with what each holds (a hand, a bone, an item or a point), where that is now and how far the cloth is from it; with no key every character's.", CommandFlags.ReadOnly)
                    .Arg("key", ArgTypes.Node, "a character; absent: every character with cloth")
                    .Return("rows", ArgTypes.ArrayOf(ArgTypes.Object), "{key, part, renderer, grab, vertex, to, target, at, reach, force}: to as kept; target its words, \"missing\" when it does not resolve now; at its point now or null; reach the grabbed centre's distance to it (null while not built); force the last solve's")
                    .Example("{\"cmd\":\"cloth.grabs\",\"key\":\"<id>\"}"),
                Grabs);
        }

        // ------------------------------------------------------------ arguments

        static string Part(CoreContext c)
        {
            string p = CommandKit.OptString(c, "part");
            if (p == null) throw new BridgeException(BridgeError.Missing("part", ArgTypes.String));
            return p;
        }

        static Vector3 Point(CoreContext c, string arg)
        {
            var t = WetCommands.Raw(c, arg);
            if (t == null) throw new BridgeException(BridgeError.Missing(arg, ArgTypes.Any));
            return WetCommands.PointOf(c, arg, t, false);
        }

        static Vector3? OptPoint(CoreContext c, string arg) => CommandKit.Absent(c, arg) ? (Vector3?)null : Point(c, arg);

        // an array of points, each where it is now; not an array, or an element that is no point: bad_args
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

        // a grab's target as the block keeps it (7.1's cloth.grab): [x, y, z] (world) or {key, bone, offset}
        static ClothPoint To(CoreContext c)
        {
            var t = WetCommands.Raw(c, "to");
            if (t == null) return null;
            if (t is JArray) return ClothPoint.World(AdvancedPoseCommands.JsonVec3(t, "to").Value);
            if (!(t is JObject o)) throw CommandKit.BadArgs("to", PointDoc);
            WetCommands.PointOf(c, "to", t, false, out var n);   // the node, the bone and the offset are checked where they stand now
            string bone = o["bone"] != null && o["bone"].Type == JTokenType.String ? (string)o["bone"] : "";
            return ClothPoint.Of(n.Id, bone, AdvancedPoseCommands.JsonVec3(o["offset"], "to.offset") ?? Vec3.Zero);
        }

        // cloth.slide's opening: an index or a name; absent: null
        static string Opening(CoreContext c)
        {
            var t = WetCommands.Raw(c, "opening");
            if (t == null) return null;
            if (t.Type == JTokenType.Integer && (long)t >= 0 && (long)t <= int.MaxValue) return ((long)t).ToString(CultureInfo.InvariantCulture);
            if (t.Type == JTokenType.String) return (string)t;
            throw CommandKit.BadArgs("opening", "an index or " + string.Join(", ", StudioOps.UndressOpeningNames));
        }

        static int Int(CoreContext c, string arg, int def) => CommandKit.OptInt(c, arg) ?? def;

        static float Float(CoreContext c, string arg, float def) => WetCommands.Number(c, arg) ?? def;

        static object Vec(Vector3 v) => CommandKit.D3(v);

        /// <summary>The warning's word when a slide or a take-off passed through a body part (named finding ON9; a plain text, no finding constant).</summary>
        const string CrossedWarning = "cloth.crossed: ";

        static List<string> Crossed(IEnumerable<string> parts) => parts == null ? new List<string>() : new List<string>(parts);

        static object PointReply(ClothPoint p)
        {
            if (p == null) return null;
            if (p.IsWorld) return CommandKit.D3(p.At.Value);
            var o = new BridgeReply { ["key"] = p.Key };
            if (!string.IsNullOrEmpty(p.Bone)) o["bone"] = p.Bone;
            o["offset"] = CommandKit.D3(p.Offset);
            return o;
        }

        // a reply's warnings (the dispatcher reads them when it writes the reply, a deferred one included)
        static void Warn(CoreContext c, IEnumerable<string> warnings)
        {
            if (warnings == null) return;
            foreach (var w in warnings) c.Ctx.Warn(w);
        }

        // the end of a session run: its error, or the reply (with the session's warnings)
        static void Answer(CoreContext c, IDeferredReply d, DrapeRun run, Func<CoreContext, DrapeRun, object> reply)
        {
            try
            {
                if (run.ErrorCode != null) d.Fail(new BridgeError(run.ErrorCode, run.Error));
                else d.Complete(reply(c, run));
            }
            catch (Exception e) { d.Fail(e); }
        }

        // ------------------------------------------------------------ cloth.openings

        static object Openings(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressOpenings(n.Id, part, CommandKit.OptString(c, "renderer")));
            var list = new List<object>();
            foreach (var o in (List<ClothOpeningRow>)r.Value)
                list.Add(new BridgeReply
                {
                    ["index"] = o.Index, ["name"] = o.Name, ["kind"] = o.Kind, ["particles"] = o.Particles?.Length ?? 0, ["centre"] = Vec(o.Centre), ["radius"] = (double)o.Radius,
                    ["axis"] = Vec(o.Axis), ["limbEnd"] = float.IsNaN(o.Remaining) ? (double?)null : o.Remaining, ["left"] = o.Left,
                });
            return new BridgeReply().With("openings", list);
        }

        // ------------------------------------------------------------ cloth.slide

        static object SlideReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            var r = new BridgeReply().With("opening", s.Opening).With("steps", s.Steps).With("relaxSteps", s.RelaxSteps).With("settled", s.Settled).With("moved", (double)s.Moved)
                .With("stuck", s.Stuck).With("stuckAt", s.StuckAt).With("atEnd", s.AtEnd).With("crossed", Crossed(s.Crossed)).With("tore", s.Splits > 0);
            if (s.Crossed != null && s.Crossed.Any()) c.Ctx.Warn(CrossedWarning + s.Key.Renderer + " passed through " + string.Join(", ", s.Crossed));
            Warn(c, StudioOps.UndressWarnings(s));
            return r;
        }

        static object Slide(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string opening = Opening(c);
            float? by = WetCommands.Number(c, "by");
            var to = OptPoint(c, "to");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressSlide(n.Id, part, CommandKit.OptString(c, "renderer"), opening, by, to, CommandKit.OptBool(c, "whole"),
                Float(c, "stage", StudioOps.UndressStage), Int(c, "stepsPer", StudioOps.DrapeStepsPer), CommandKit.OptBool(c, "relax") ?? true, false,
                CommandKit.Exec(c, StudioOps.Labels.ClothSlide)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return SlideReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x, SlideReply));
            return null;
        }

        // ------------------------------------------------------------ cloth.takeoff

        /// <summary>The cloth.takeoffForced warning of a take-off that forced particles: it names the openings the limb had not come
        /// out of, or the renderers when no opening was classified on the garment (OpeningsForced empty).</summary>
        public static string TakeOffForcedWarning(TakeOffResult t) =>
            ClothFindings.TakeoffForced + ": " + t.Forced + " particles were lifted off through the body ("
            + (t.OpeningsForced.Count > 0 ? "the limb had not come out of " + string.Join(", ", t.OpeningsForced)
                                          : "no opening was classified on " + string.Join(", ", t.Renderers)) + ")";

        static object TakeOffReply(CoreContext c, TakeOffRun run)
        {
            var t = run.Result ?? new TakeOffResult();
            var made = t.StageD?.Value as TakeOffMade ?? new TakeOffMade();
            var states = new BridgeReply();
            foreach (var kv in made.States) states[kv.Key] = kv.Value;
            var r = new BridgeReply()
                .With("steps", new BridgeReply { ["slide"] = t.SlideSteps, ["lift"] = t.LiftSteps, ["fall"] = t.FallSteps })
                .With("settled", t.Settled).With("forced", t.Forced).With("openingsForced", new List<string>(t.OpeningsForced)).With("crossed", Crossed(t.Crossed))
                .With("renderers", new List<string>(t.Renderers))
                .With("leftOut", new List<string>(t.LeftOut)).With("item", made.Item);
            if (made.Unavailable != null) r.With("unavailable", made.Unavailable);
            r.With("states", states).With("accessory", made.Accessory == null ? null : new BridgeReply { ["id"] = made.Accessory, ["shown"] = false });
            var warnings = new List<string>();
            if (t.Forced > 0) warnings.Add(TakeOffForcedWarning(t));
            foreach (var x in t.LeftOut) warnings.Add(ClothFindings.TakeoffLeftOut + ": " + x + ": not cloth, so it did not fall and is not in the item");
            if (t.Crossed != null && t.Crossed.Any()) warnings.Add(CrossedWarning + string.Join(", ", t.Renderers) + " passed through " + string.Join(", ", t.Crossed));
            if (t.StageD != null) warnings.AddRange(t.StageD.Warnings);
            Warn(c, warnings);
            return r;
        }

        static object TakeOff(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            int? piece = CommandKit.OptInt(c, "piece");
            if (piece != null && piece.Value < 0) throw CommandKit.BadArgs("piece", "a piece's index (cloth.tears), 0 or more");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressTakeOff(n.Id, part, CommandKit.OptString(c, "renderer"), CommandKit.OptBool(c, "item") ?? true, OptPoint(c, "at"),
                piece ?? -1, false, null, CommandKit.Exec(c, StudioOps.Labels.ClothTakeOff)));
            var run = (TakeOffRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return TakeOffReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x =>
            {
                try
                {
                    if (x.ErrorCode != null) d.Fail(new BridgeError(x.ErrorCode, x.Error));
                    else d.Complete(TakeOffReply(c, x));
                }
                catch (Exception e) { d.Fail(e); }
            });
            return null;
        }

        // ------------------------------------------------------------ cloth.tear, cloth.cut, cloth.untear

        static object TearReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            if (Untouched(s)) c.Ctx.Warn(NothingTouched + "no part of " + s.Key.Renderer + " lies under the stroke (its points are farther than " + Reach + " units from the cloth); nothing was torn and no history entry was made");
            return new BridgeReply().With("splits", s.Splits).With("added", s.Added).With("pieces", s.Pieces).With("relaxSteps", s.RelaxSteps);
        }

        /// <summary>The warning's words when a stroke, a line or a hole touched nothing (the lead's ruling 06:45 (4): no operation, no entry, the reply says so).</summary>
        const string NothingTouched = "nothing touched: ";

        static bool Untouched(DrapeSessionResult s) => !s.Committed && s.Splits == 0 && s.Added == 0 && s.Clipped == 0 && s.Removed == 0;

        static object Tear(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var points = Points(c, "points");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressTear(n.Id, part, CommandKit.OptString(c, "renderer"), points,
                WetCommands.Number(c, "open"), CommandKit.Exec(c, StudioOps.Labels.ClothTear)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return TearReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x, TearReply));
            return null;
        }

        static object CutReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            if (Untouched(s))
                c.Ctx.Warn(NothingTouched + (s.Mode == DrapeModes.Hole ? "the hole reaches no triangle of " + s.Key.Renderer
                    : "no part of " + s.Key.Renderer + " lies under the line (its points are farther than " + Reach + " units from the cloth)") + "; nothing was cut and no history entry was made");
            return new BridgeReply().With("clipped", s.Clipped).With("added", s.Added).With("removed", s.Removed).With("pieces", s.Pieces).With("relaxSteps", s.RelaxSteps);
        }

        static object Cut(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string kind = CommandKit.OptString(c, "kind");
            if (kind == null) throw new BridgeException(BridgeError.Missing("kind", ArgTypes.String));
            if (Array.IndexOf(StudioOps.UndressCutKinds, kind) < 0) throw CommandKit.BadArgs("kind", string.Join(", ", StudioOps.UndressCutKinds));
            bool hole = kind == StudioOps.UndressCutHole;
            var points = hole ? null : Points(c, "points");
            Vector3? at = hole ? Point(c, "at") : (Vector3?)null;
            Vector3? normal = null;
            if (!hole && !CommandKit.Absent(c, "normal"))
            {
                var v = AdvancedPoseCommands.JsonVec3(WetCommands.Raw(c, "normal"), "normal");
                if (v == null) throw CommandKit.BadArgs("normal", "a direction [x, y, z]");
                normal = new Vector3(v.Value.X, v.Value.Y, v.Value.Z);
            }
            int? seed = CommandKit.OptInt(c, "seed");
            if (seed != null && seed.Value < 1) throw CommandKit.BadArgs("seed", "1 to 2147483647");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressCut(n.Id, part, CommandKit.OptString(c, "renderer"), kind, points, at, WetCommands.Number(c, "radius"), normal,
                WetCommands.Number(c, "open"), (uint)(seed ?? 0), CommandKit.Exec(c, hole ? StudioOps.Labels.ClothHole : StudioOps.Labels.ClothCut)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return CutReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x, CutReply));
            return null;
        }

        static object Untear(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressUntear(n.Id, part, CommandKit.OptString(c, "renderer"), CommandKit.OptBool(c, "last") ?? false,
                CommandKit.Exec(c, StudioOps.Labels.ClothMend)));
            return new BridgeReply().With("operations", r.Value is int k ? k : 0);
        }

        static object Tears(CoreContext c)
        {
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressTears(key?.Id, CommandKit.OptString(c, "part"), CommandKit.OptString(c, "renderer")));
            var rows = new List<object>();
            foreach (var x in (List<UndressTearRow>)r.Value)
            {
                var pieces = new List<object>();
                foreach (var p in x.Pieces) pieces.Add(new BridgeReply { ["index"] = p.Index, ["particles"] = p.Particles, ["triangles"] = p.Triangles });
                rows.Add(new BridgeReply
                {
                    ["part"] = x.Part, ["renderer"] = x.Renderer, ["operations"] = x.Operations, ["added"] = x.Added, ["pieces"] = pieces, ["tearable"] = x.Tearable,
                    ["tearLimit"] = (double)x.TearLimit,
                });
            }
            return new BridgeReply().With("rows", rows);
        }

        // ------------------------------------------------------------ cloth.grab.move, cloth.follow, cloth.grabs

        static object GrabMoveReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            var r = new BridgeReply().With("grab", s.Grab).With("steps", s.Steps).With("relaxSteps", s.RelaxSteps).With("settled", s.Settled).With("reach", (double)s.Reach);
            Warn(c, StudioOps.UndressWarnings(s));
            return r;
        }

        static object GrabMove(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            string grab = CommandKit.OptString(c, "grab");
            if (grab == null) throw new BridgeException(BridgeError.Missing("grab", ArgTypes.String));
            var to = To(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressGrabMove(n.Id, part, CommandKit.OptString(c, "renderer"), grab, to, CommandKit.OptInt(c, "steps"),
                CommandKit.Exec(c, StudioOps.Labels.ClothGrab)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return GrabMoveReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x, GrabMoveReply));
            return null;
        }

        static object FollowReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            var r = new BridgeReply().With("grabs", s.Grabs).With("steps", s.Steps).With("relaxSteps", s.RelaxSteps).With("settled", s.Settled).With("reach", (double)s.Reach);
            Warn(c, StudioOps.UndressWarnings(s));
            return r;
        }

        static object Follow(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressFollow(n.Id, CommandKit.OptInt(c, "steps"), CommandKit.Exec(c, StudioOps.Labels.ClothFollow)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return FollowReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x, FollowReply));
            return null;
        }

        static object Grabs(CoreContext c)
        {
            var key = CommandKit.OptionalNode(c, "key");
            if (key != null) CommandKit.KeyKind.Chara.Check(key, "key");
            var ops = CommandKit.Ops(c);
            var r = CommandKit.Check(c, ops.UndressGrabs(key?.Id));
            var rows = new List<object>();
            foreach (var g in (List<DrapeGrabRow>)r.Value)
            {
                var at = g.Target?.At;
                rows.Add(new BridgeReply
                {
                    ["key"] = g.NodeId, ["part"] = g.Part, ["renderer"] = g.Renderer, ["grab"] = g.Grab, ["vertex"] = g.Vertex, ["to"] = PointReply(g.Target?.To),
                    ["target"] = ops.UndressTargetText(g.Target), ["at"] = at == null ? null : Vec(at.Value), ["reach"] = g.Reach == null ? (double?)null : g.Reach.Value,
                    ["force"] = (double)g.Force,
                });
            }
            return new BridgeReply().With("rows", rows);
        }
    }
}
