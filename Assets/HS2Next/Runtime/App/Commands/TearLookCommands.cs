// The commands of the look of torn clothes (group "cloth", owner core, Since 1.4.0, experimental): a garment's tear look read and set, a damage set made in one
// click, small holes drawn on a garment, and tears and small holes mended under a brush.
//   cloth.look, .damage, .holes, .mend
// `key` names a built character, `part` a part key as cloth.use takes it, `renderer` one worn renderer of the part. cloth.look and cloth.holes act on any worn
// garment, cloth or not, still or playing (absent renderer: the part's only worn renderer, else bad_args listing them); cloth.damage and cloth.mend need a still
// cloth instance (absent renderer: the part's only one), as cloth.tear does. A point is [x, y, z] (world) or {key, bone, offset}, taken where it is when the
// request arrives. What lasts goes through StudioOps.Undress (one history entry each: «Tear look», «Quick tear», «Hole», «Mend tears»; `undo: false` and a
// client's batch as every property command). A damage set runs over frames from the inputs of the request's frame and answers when it ends; a cancel, an undo,
// a new scene or a rebuild ends it without an entry. While a session, a settle or a re-settle of the character runs, the commands that change its cloth answer
// busy (cloth.busyTool); while the character plays, cloth.damage answers busy (cloth.followPlays). Over a limit: bad_args with cloth.limit. A small hole is kept
// in the garment's own mesh space, so it moves with the garment. Every command works without a graphics device.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.App.Commands
{
    public static class TearLookCommands
    {
        /// <summary>The commands of this file (CoreCommands.Phase73aNames), in the order of the spec's table.</summary>
        public static readonly string[] Names = { "cloth.look", "cloth.damage", "cloth.holes", "cloth.mend" };

        /// <summary>CommandSpec.Since of these commands (the Api's version, as 7.1's to 7.3's cloth commands).</summary>
        public const string Since73a = "1.4.0";
        /// <summary>The timeout of cloth.damage, which runs over frames, seconds.</summary>
        public const double RunTimeoutSec = 180;

        const string KeyDoc = "a built character";
        const string LookPartDoc = "clothes:<kind or 0..7> or acc:<id>, a part worn now (cloth or not)";
        const string LookRendererDoc = "one worn renderer of the part; absent: the part's only worn renderer";
        const string ClothPartDoc = "clothes:<kind or 0..7> or acc:<id>, a still cloth part worn now";
        const string ClothRendererDoc = "one worn renderer of the part; absent: the part's only still cloth instance";
        const string PointDoc = "[x, y, z] or {key, bone, offset}";

        static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static CommandSpec Spec(string name, string summary, CommandFlags flags) =>
            CommandKit.Spec(name, summary, ClothCommands.GroupName).WithSince(Since73a).WithFlags(flags | CommandFlags.Experimental);

        /// <summary>Registers the tear look's cloth.* (group cloth, after 7.3's).</summary>
        public static void Register(ICommandRegistry r, AppCore app)
        {
            CommandKit.Register(r, app, Spec("cloth.look", "Reads or sets the look of a garment's tears: the frayed fringe of loose threads along every tear, its raggedness, the lighter edge and the band of the cloth's thickness; one history entry «Tear look» when it sets something. Works on any worn garment, cloth or not.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, LookPartDoc, true)
                    .Arg("renderer", ArgTypes.String, LookRendererDoc)
                    .Arg("values", ArgTypes.Object, "name: value, all or nothing (a value at its default leaves the file, null takes it back): frayWidth (units, 0 to " + N(ClothValues.MaxFrayWidth) + "), threads (0 to 1), threadPitch (units, " + N(ClothValues.MinThreadPitch) + " to " + N(ClothValues.MaxThreadPitch) + "), threadLength (the spread of the loose ends' lengths, 0 to 1), ragged (units, 0 to " + N(ClothValues.MaxRagged) + "), raggedSize (units, " + N(ClothValues.MinRaggedSize) + " to " + N(ClothValues.MaxRaggedSize) + "), edgeTint (-1 darker to 1 lighter), edgeBand (the thickness, units, 0 to " + N(ClothValues.MaxEdgeBand) + "), frayHems (the garment's own hems fray too), seed (1 to " + ClothValues.MaxLookSeed + "), look (as on)")
                    .Arg("on", ArgTypes.Bool, "show the frayed look (the value look)")
                    .Return("part", ArgTypes.String, "the part")
                    .Return("renderer", ArgTypes.String, "the renderer")
                    .Return("on", ArgTypes.Bool, "the frayed look is shown")
                    .Return("values", ArgTypes.Object, "{frayWidth, threads, threadPitch, threadLength, ragged, raggedSize, edgeTint, edgeBand, frayHems, seed}: as they act, defaults included")
                    .Return("holes", ArgTypes.Int, "the small holes the garment holds")
                    .Return("torn", ArgTypes.Bool, "the garment's mesh is torn, cut or holed")
                    .Return("mark", ArgTypes.String, "on (the frayed look is drawn), off (no tear, small hole or frayed hem, the look switched off or the garment hidden), or why it cannot be drawn: cloth.look.shader (its shader cannot draw it: tears show as plain cuts, small holes are not drawn), cloth.look.substitute (drawn by the substitute shader), cloth.look.unreadable (its mesh cannot be read)")
                    .Example("{\"cmd\":\"cloth.look\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"values\":{\"frayWidth\":0.15,\"edgeTint\":-0.3}}"),
                Look);
            CommandKit.Register(r, app, Spec("cloth.damage", "Tears a draped garment at plausible places in one click, as the Drape panel's «Quick tear» with its «Damage» amount: rips from its hems, cuffs and other openings, ragged tears and holes (a large hole with flaps hanging out) and small holes, and from an amount of 0.7 pieces torn away; then the garment rests; one history entry «Quick tear», mended as one by cloth.untear with last.", CommandFlags.Mutates | CommandFlags.Defers)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, ClothPartDoc, true)
                    .Arg("renderer", ArgTypes.String, ClothRendererDoc)
                    .Arg("amount", ArgTypes.Float, "how much one click tears, above 0 to 1 (light 0.25, medium 0.5, heavy 0.85); or level; absent: the garment's damage value (0.5 unless set)")
                    .Arg("level", ArgTypes.Enum(StudioOps.UndressDamageLevelNames), "light, medium or heavy; or amount")
                    .Arg("seed", ArgTypes.Int, "the click's seed, 1 to 2147483647 (the same seed and amount on the same garment tear the same way); absent: one is drawn")
                    .Return("seed", ArgTypes.Int, "the click's seed")
                    .Return("rips", ArgTypes.Int, "the rips made from an opening")
                    .Return("tears", ArgTypes.Int, "the tears made in the cloth")
                    .Return("holes", ArgTypes.Int, "the holes cut in the mesh")
                    .Return("pieces", ArgTypes.Int, "the pieces torn away")
                    .Return("smallHoles", ArgTypes.Int, "the small holes drawn")
                    .Return("skipped", ArgTypes.Int, "the rips, tears, holes and pieces for which no place could be found")
                    .Return("open", ArgTypes.Float, "the share of the garment's area the click opened (holes and pieces gone), 0 to 1")
                    .Example("{\"cmd\":\"cloth.damage\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"level\":\"heavy\",\"seed\":7}")
                    .WithTimeout(RunTimeoutSec),
                Damage);
            CommandKit.Register(r, app, Spec("cloth.holes", "Lists, adds or removes the small holes drawn on a garment (a bullet's, the drape tool's small cut, a damage set's): each is a round hole of the frayed look kept in the garment's own mesh space, so it moves with the garment; the mesh is not cut. Adding is one history entry «Hole», removing one «Mend tears». Works on any worn garment, cloth or not, still or playing; at most " + ClothLimits.MaxHoles + " a garment (the two nearest merge before a new one).", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, LookPartDoc, true)
                    .Arg("renderer", ArgTypes.String, LookRendererDoc)
                    .Arg("add", ArgTypes.ArrayOf(ArgTypes.Object), "[{at, radius, seed}], 1 to " + StudioOps.UndressHolesAddMax + ": at a point (" + PointDoc + ") moved onto the garment's surface within " + N(StudioOps.UndressHoleSnap) + " units; radius units, " + N(StudioOps.UndressSmallHoleRadiusMin) + " to " + N(StudioOps.UndressSmallHoleRadiusMax) + " (" + N(StudioOps.UndressSmallHoleRadius) + "); seed 1 to 2147483647 (1 + the hole's index); or remove or clear")
                    .Arg("remove", ArgTypes.ArrayOf(ArgTypes.Int), "the indices of holes to remove, as listed; or add or clear")
                    .Arg("clear", ArgTypes.Bool, "true: remove every small hole of the garment; or add or remove", false, false)
                    .Return("holes", ArgTypes.ArrayOf(ArgTypes.Object), "{at, r, seed, from}: every small hole after the request, in order; at in the garment's own mesh space; r the radius (units); from shot, tool or damage")
                    .Return("merged", ArgTypes.Bool, "the garment held " + ClothLimits.MaxHoles + " small holes and the two nearest merged before a new one")
                    .Example("{\"cmd\":\"cloth.holes\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"add\":[{\"at\":[0,12,0.9],\"radius\":0.05}]}"),
                Holes);
            CommandKit.Register(r, app, Spec("cloth.mend", "Mends a draped garment under a brush: every tear, cut or hole within the brush (with every tear that grew from it later, and the whole click of a «Quick tear») and every small hole within it; one history entry «Mend tears». A brush that touches nothing mends nothing.", CommandFlags.Mutates)
                    .Arg("key", ArgTypes.Node, KeyDoc, true)
                    .Arg("part", ArgTypes.String, ClothPartDoc, true)
                    .Arg("renderer", ArgTypes.String, ClothRendererDoc)
                    .Arg("points", ArgTypes.ArrayOf(ArgTypes.Any), "the brush's stroke (" + PointDoc + "), 1 to " + StudioOps.UndressPointsMax + " points", true)
                    .Arg("radius", ArgTypes.Float, "the brush's radius, units, " + N(StudioOps.UndressMendRadiusMin) + " to " + N(StudioOps.UndressMendRadiusMax), true)
                    .Return("mended", ArgTypes.Int, "the tears, cuts, holes and clicks the brush touched")
                    .Return("holes", ArgTypes.Int, "the small holes removed")
                    .Return("dependents", ArgTypes.Int, "the later tears mended with them because they grew from them")
                    .Example("{\"cmd\":\"cloth.mend\",\"key\":\"<id>\",\"part\":\"clothes:top\",\"points\":[[0,12,0.9]],\"radius\":0.3}"),
                Mend);
        }

        // ------------------------------------------------------------ arguments

        static string Part(CoreContext c)
        {
            string p = CommandKit.OptString(c, "part");
            if (p == null) throw new BridgeException(BridgeError.Missing("part", ArgTypes.String));
            return p;
        }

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

        static object LookValues(ClothLookValues v) => new BridgeReply
        {
            [ClothValues.FrayWidth] = (double)v.FrayWidth, [ClothValues.Threads] = (double)v.Threads, [ClothValues.ThreadPitch] = (double)v.ThreadPitch,
            [ClothValues.ThreadLength] = (double)v.ThreadLength, [ClothValues.Ragged] = (double)v.Ragged, [ClothValues.RaggedSize] = (double)v.RaggedSize,
            [ClothValues.EdgeTint] = (double)v.EdgeTint, [ClothValues.EdgeBand] = (double)v.EdgeBand, [ClothValues.FrayHems] = v.FrayHems, [ClothValues.LookSeed] = v.Seed,
        };

        // ------------------------------------------------------------ cloth.look

        static object Look(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            JObject values = CommandKit.Absent(c, "values") ? null : AdvancedPoseCommands.JsonArg(c, "values");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressLook(n.Id, part, CommandKit.OptString(c, "renderer"), values, CommandKit.OptBool(c, "on"),
                CommandKit.Exec(c, StudioOps.Labels.ClothLook)));
            var row = (UndressLookRow)r.Value;
            return new BridgeReply().With("part", row.Part).With("renderer", row.Renderer).With("on", row.Values.Look).With("values", LookValues(row.Values))
                .With("holes", row.Holes.Count).With("torn", row.Torn).With("mark", row.Mark);
        }

        // ------------------------------------------------------------ cloth.damage

        /// <summary>The warning's words when a damage set placed nothing (73f's «Quick tear» line).</summary>
        const string NothingPlaced = "nothing placed: ";

        static object DamageReply(CoreContext c, DrapeRun run)
        {
            var s = run.Session ?? new DrapeSessionResult();
            var q = s.Quick ?? new DrapeQuickTear();
            if (!s.Committed)
            {
                if (q.NoWeakSpots) c.Ctx.Warn(NothingPlaced + "no weak spots: " + s.Key.Renderer + " takes no damage (its definition's weak spots are all 0); nothing was torn and no history entry was made");
                else c.Ctx.Warn(NothingPlaced + "no place on " + s.Key.Renderer + " could take a tear; nothing was torn and no history entry was made");
            }
            // (R3, the lead's ruling of 2026-11-12) a heavy set's first hole without a place for a hole with flaps on this garment: a named behaviour, warned
            if (q.NoFlapPlace) c.Ctx.Warn(q.NoFlapText + " (" + s.Key.Renderer + "; the set has no flapped hole)");
            // the click's small holes filled the garment's 64 and the nearest merged (the words of cloth.holes' warning)
            if (s.Committed && q.HolesMerged) c.Ctx.Warn(ClothFindings.HolesMerged + ": " + s.Key.Renderer + ": " + ClothLimits.MaxHoles + " small holes; new ones merge with the nearest");
            return new BridgeReply().With("seed", (long)q.Seed).With("rips", q.Rips).With("tears", q.Tears).With("holes", q.Holes).With("pieces", q.Pieces)
                .With("smallHoles", q.SmallHoles).With("skipped", q.Skipped).With("open", (double)q.Open);
        }

        static void Answer(CoreContext c, IDeferredReply d, DrapeRun run)
        {
            try
            {
                if (run.ErrorCode != null) d.Fail(new BridgeError(run.ErrorCode, run.Error));
                else d.Complete(DamageReply(c, run));
            }
            catch (Exception e) { d.Fail(e); }
        }

        static object Damage(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            float? amount = WetCommands.Number(c, "amount");
            string level = CommandKit.OptString(c, "level");
            if (amount != null && level != null) throw CommandKit.BadArgs("level", null, "give amount or level, not both");
            if (level != null)
            {
                amount = StudioOps.UndressDamageLevel(level);
                if (amount == null) throw CommandKit.BadArgs("level", string.Join(", ", StudioOps.UndressDamageLevelNames));
            }
            int? seed = CommandKit.OptInt(c, "seed");
            if (seed != null && seed.Value < 1) throw CommandKit.BadArgs("seed", "1 to 2147483647");
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressDamage(n.Id, part, CommandKit.OptString(c, "renderer"), amount, (uint)(seed ?? 0), false,
                CommandKit.Exec(c, StudioOps.Labels.ClothQuickTear)));
            var run = (DrapeRun)r.Value;
            if (run.Done)
            {
                if (run.ErrorCode != null) throw new BridgeException(run.ErrorCode, run.Error);
                return DamageReply(c, run);
            }
            var d = c.Ctx.Defer();
            run.WhenDone(x => Answer(c, d, x));
            return null;
        }

        // ------------------------------------------------------------ cloth.holes

        static List<UndressHoleAdd> Adds(CoreContext c)
        {
            var t = WetCommands.Raw(c, "add");
            if (t == null) return null;
            if (!(t is JArray a)) throw CommandKit.BadArgs("add", "an array of {at, radius, seed}");
            var l = new List<UndressHoleAdd>(a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                string arg = "add[" + i + "]";
                if (!(a[i] is JObject o)) throw CommandKit.BadArgs(arg, "{at, radius, seed}");
                foreach (var p in o.Properties())
                    if (p.Name != "at" && p.Name != "radius" && p.Name != "seed") throw CommandKit.BadArgs(arg + "." + p.Name, null, "a hole takes at, radius and seed");
                var at = o["at"];
                if (at == null || at.Type == JTokenType.Null) throw new BridgeException(BridgeError.Missing(arg + ".at", ArgTypes.Any));
                if (!(at is JArray) && !(at is JObject)) throw CommandKit.BadArgs(arg + ".at", PointDoc);
                var h = new UndressHoleAdd { At = WetCommands.PointOf(c, arg + ".at", at, false) };
                var rad = o["radius"];
                if (rad != null && rad.Type != JTokenType.Null)
                {
                    if (rad.Type != JTokenType.Float && rad.Type != JTokenType.Integer) throw CommandKit.BadArgs(arg + ".radius", ArgTypes.Float);
                    double v = (double)rad;
                    if (double.IsNaN(v) || double.IsInfinity(v)) throw CommandKit.BadArgs(arg + ".radius", ArgTypes.Float);
                    h.Radius = (float)v;
                }
                var sd = o["seed"];
                if (sd != null && sd.Type != JTokenType.Null)
                {
                    if (sd.Type != JTokenType.Integer) throw CommandKit.BadArgs(arg + ".seed", ArgTypes.Int);
                    h.Seed = (long)sd;
                }
                l.Add(h);
            }
            return l;
        }

        static List<int> Removes(CoreContext c)
        {
            var t = WetCommands.Raw(c, "remove");
            if (t == null) return null;
            if (!(t is JArray a)) throw CommandKit.BadArgs("remove", "an array of hole indices");
            var l = new List<int>(a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Type != JTokenType.Integer || (long)a[i] < 0 || (long)a[i] > int.MaxValue) throw CommandKit.BadArgs("remove[" + i + "]", "a hole's index, 0 or more");
                l.Add((int)(long)a[i]);
            }
            return l;
        }

        static object HoleReply(ClothSmallHole h) => new BridgeReply { ["at"] = CommandKit.D3(h.At), ["r"] = (double)h.R, ["seed"] = h.Seed, ["from"] = h.From };

        static object Holes(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var add = Adds(c);
            var remove = Removes(c);
            bool clear = CommandKit.OptBool(c, "clear") ?? false;
            var label = add != null ? StudioOps.Labels.ClothHole : StudioOps.Labels.ClothMend;
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressHoles(n.Id, part, CommandKit.OptString(c, "renderer"), add, remove, clear, CommandKit.Exec(c, label)));
            var res = (UndressHolesResult)r.Value;
            return new BridgeReply().With("holes", res.Holes.Select(HoleReply).ToList()).With("merged", res.Merged);
        }

        // ------------------------------------------------------------ cloth.mend

        static object Mend(CoreContext c)
        {
            var n = CommandKit.Chara(c);
            string part = Part(c);
            var points = Points(c, "points");
            float? radius = WetCommands.Number(c, "radius");
            if (radius == null) throw new BridgeException(BridgeError.Missing("radius", ArgTypes.Float));
            var r = CommandKit.Check(c, CommandKit.Ops(c).UndressMend(n.Id, part, CommandKit.OptString(c, "renderer"), points, radius.Value, CommandKit.Exec(c, StudioOps.Labels.ClothMend)));
            var res = (UndressMendResult)r.Value;
            return new BridgeReply().With("mended", res.Mended).With("holes", res.Holes).With("dependents", res.Dependents);
        }
    }
}
