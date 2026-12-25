// C53: the commands and the operations of undressing, tearing and grabbing (Phase 7.3 package C) in an edit-mode test host,
// headless: the clothed SFW target BR-Chan with her top and her bottom as cloth, standing still (physics and look off, the idle row stopped), plain animations
// only. OH1 the 10 names, group cloth, Since 1.4.0, experimental, flags, timeouts, the help texts, the totals and the nine history labels; OH2 arguments, defaults,
// replies and their order; OU1 one entry per operation with its label, undo and redo giving the scene document back to the byte and the garment's particles and
// vertices back to the bit; OH3 the errors (limits, a garment that is not cloth, a live one, no such opening, piece or grab, busy while a slide runs, busy while
// the character plays); OC3 a take-off of a part whose clothes state is off; OT13 (its command side) the flaps of a torn garment refused; OH4 the commands that run
// over frames are waited for by real time; OH5 every command answered with no graphics device (a take-off then makes no item); OH7 the Api's listing holds none
// of them; OH8 timed commands of a Timeline leave the history alone; OU4 dragged values of the new names merge into one entry. The panel's operations through
// StudioOps (a slide by the panel's step, «Release», «Put back on») each make their one entry. Every check that compares no difference prints what shows the
// compared thing is there. C judges what the commands answer and store, not how far the cloth moves (R's rows do).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HS2Next.Api.Bridge;
using HS2Next.App;
using HS2Next.App.Commands;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class BridgeCoreTest
{
    static readonly string[] C53Names =
    {
        "cloth.openings", "cloth.slide", "cloth.takeoff", "cloth.tear", "cloth.cut", "cloth.untear", "cloth.tears", "cloth.grab.move", "cloth.follow", "cloth.grabs",
    };
    static readonly string[] C53Reads = { "cloth.openings", "cloth.tears", "cloth.grabs" };
    static readonly string[] C53Defers = { "cloth.slide", "cloth.takeoff", "cloth.tear", "cloth.cut", "cloth.grab.move", "cloth.follow" };
    const int C53Total = 313, C53Experimental = 155, C53Parity = 111;

    static readonly Dictionary<string, (string name, object value)[]> C53Args = new Dictionary<string, (string, object)[]>
    {
        ["cloth.openings"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null) },
        ["cloth.slide"] = new (string, object)[]
        {
            ("key", null), ("part", null), ("renderer", null), ("opening", null), ("by", null), ("to", null), ("whole", null), ("stage", 0.05f), ("stepsPer", 4), ("relax", true),
        },
        ["cloth.takeoff"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("item", true), ("at", null), ("piece", null) },
        ["cloth.tear"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("points", null), ("open", null) },
        ["cloth.cut"] = new (string, object)[]
        {
            ("key", null), ("part", null), ("renderer", null), ("kind", null), ("points", null), ("at", null), ("radius", 0.2f), ("normal", null), ("open", null), ("seed", null),
        },
        ["cloth.untear"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("last", false) },
        ["cloth.tears"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null) },
        ["cloth.grab.move"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("grab", null), ("to", null), ("steps", null) },
        ["cloth.follow"] = new (string, object)[] { ("key", null), ("steps", null) },
        ["cloth.grabs"] = new (string, object)[] { ("key", null) },
    };

    static readonly Dictionary<string, string[]> C53Returns = new Dictionary<string, string[]>
    {
        ["cloth.openings"] = new[] { "openings" },
        ["cloth.slide"] = new[] { "opening", "steps", "relaxSteps", "settled", "moved", "stuck", "stuckAt", "atEnd", "crossed", "tore" },
        ["cloth.takeoff"] = new[] { "steps", "settled", "forced", "openingsForced", "crossed", "renderers", "leftOut", "item", "unavailable", "states", "accessory" },
        ["cloth.tear"] = new[] { "splits", "added", "pieces", "relaxSteps" },
        ["cloth.cut"] = new[] { "clipped", "added", "removed", "pieces", "relaxSteps" },
        ["cloth.untear"] = new[] { "operations" },
        ["cloth.tears"] = new[] { "rows" },
        ["cloth.grab.move"] = new[] { "grab", "steps", "relaxSteps", "settled", "reach" },
        ["cloth.follow"] = new[] { "grabs", "steps", "relaxSteps", "settled", "reach" },
        ["cloth.grabs"] = new[] { "rows" },
    };
    static readonly string[] C53Required =
    {
        "cloth.openings:key", "cloth.openings:part", "cloth.slide:key", "cloth.slide:part", "cloth.takeoff:key", "cloth.takeoff:part", "cloth.tear:key", "cloth.tear:part",
        "cloth.tear:points", "cloth.cut:key", "cloth.cut:part", "cloth.cut:kind", "cloth.untear:key", "cloth.untear:part", "cloth.grab.move:key", "cloth.grab.move:part",
        "cloth.grab.move:grab", "cloth.follow:key",
    };
    static readonly string[] C53Opening = { "index", "name", "kind", "particles", "centre", "radius", "axis", "limbEnd", "left" };
    static readonly string[] C53TearRow = { "part", "renderer", "operations", "added", "pieces", "tearable", "tearLimit" };
    static readonly string[] C53GrabRow = { "key", "part", "renderer", "grab", "vertex", "to", "target", "at", "reach", "force" };

    sealed class C53Fix
    {
        public AppCore App;
        public string Chara, Top, Bottom;
        public string Part = "clothes:top", BottomPart = "clothes:bottom";
        public readonly HashSet<string> Answered = new HashSet<string>(StringComparer.Ordinal);
        public ClothPart Cloth => App.Runtime.GetPart<ClothPart>();
        public StudioOps Ops => StudioOps.For(App.Runtime);
        public ClothGarmentKey Key(string part, string renderer) => Ops.ClothBlock(Chara).Parts.First(e => e.Part == part && e.Renderer == renderer).Key;
        public ClothGarmentKey TopKey => Key(Part, Top);
        public ClothGarmentKey BottomKey => Key(BottomPart, Bottom);
        public ExecuteOptions User => new ExecuteOptions { Source = CommandSource.User };
        public ExecuteOptions NoEntry => new ExecuteOptions { Source = CommandSource.User, Record = HistoryMode.None };
    }

    static void C53(Ctx c)
    {
        c.Info("C53: graphics device " + SystemInfo.graphicsDeviceType + ", Burst for cloth " + ClothPart.BurstEnabled);
        C53Registration(c);
        C53Surface(c);
        var app = c.Host();
        var x = new C53Fix { App = app };
        x.Chara = C30Load(c, c.FemaleRel, "female", "OH: BR-Chan");
        app.Runtime.ApplyNow();
        if (!c.Check(x.Chara != null, "OH: the fixture (BR-Chan)")) return;
        if (!C53Parts(c, x)) return;
        try
        {
            C53Errors(c, x);
            C53Reads2(c, x);
            C53Slide(c, x);
            C53TakeOff(c, x);
            C53Busy(c, x);
            C53Merge(c, x);
            // the probes of tearing (tear, cut, hole, pieces, mending) and of grabs and the follow; their groups run when the probe began
            bool tears = C53Probe(c, x, "4b: tear, cut, hole, pieces, mending",
                () => x.Ops.UndressTear(x.Chara, x.Part, x.Top, C53Stroke(x, x.TopKey, C53Front(x, x.TopKey, 0.45f), 0.6f, 4).Select(a => new Vector3((float)a[0], (float)a[1], (float)a[2])).ToList(),
                    null, x.NoEntry));
            if (tears) C53Tears(c, x);
            var front = C53Front(x, x.TopKey, 0.3f);
            c.Ok(new { cmd = "cloth.grab", key = x.Chara, part = x.Part, at = C52Arr(front), to = C52Arr(front), undo = false }, "(a grab for the probe of the follow)");
            bool grabs = C53Probe(c, x, "4c: grabs and the follow", () => x.Ops.UndressFollow(x.Chara, 1, x.NoEntry));
            c.Ok(new { cmd = "cloth.release", key = x.Chara, undo = false }, "(the probe's grab goes)");
            if (grabs)
            {
                C53Grabs(c, x);
                C53Timed(c, x);
            }
            C53Plays(c, x);
            C53Headless(c, x);
        }
        finally
        {
            var b = x.Cloth?.Busy(x.Chara) ?? ClothBusy.None;
            if (b == ClothBusy.Session || b == ClothBusy.Relax) x.Cloth.CancelSession(x.Chara);
            c.Dispose(app);
        }
    }

    // ---------------------------------------------------------------- helpers

    static JObject C53Ok(Ctx c, C53Fix x, object req, string what)
    {
        var r = c.Ok(req, what);
        if (r.Value<bool?>("ok") == true) x.Answered.Add((string)r["cmd"] ?? JObject.FromObject(req).Value<string>("cmd"));
        return r;
    }

    /// <summary>A request that runs over frames, waited for by real time (OH4: frames pumped with a 1 ms sleep each); ok checked, the real time printed.</summary>
    static JObject C53Wait(Ctx c, C53Fix x, object req, string what, double limit = 120)
    {
        var r = C53Finish(x, x.App.Bridge.Execute(JsonConvert.SerializeObject(req)), out double s, out string text, limit);
        bool ok = r.Value<bool?>("ok") == true;
        c.Check(ok, what + " (answered in " + s.ToString("F2") + " s of real time)", ok ? "" : Ctx.Short(text));
        if (ok) x.Answered.Add((string)r["cmd"] ?? JObject.FromObject(req).Value<string>("cmd"));
        return r;
    }

    static JObject C53Finish(C53Fix x, System.Threading.Tasks.Task<string> t, out double seconds, out string text, double limit = 120)
    {
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed.TotalSeconds < limit)
        {
            x.App.Frame(Dt);
            Thread.Sleep(1);
        }
        seconds = sw.Elapsed.TotalSeconds;
        text = t.IsCompleted && !t.IsFaulted ? t.Result : "{\"ok\":false,\"code\":\"timeout\",\"error\":\"no reply within " + limit + " s\"}";
        return JObject.Parse(text);
    }

    /// <summary>A request that runs over frames and must be refused with <paramref name="code"/> (and the word): waited for by real time.</summary>
    static JObject C53Refused(Ctx c, C53Fix x, object req, string code, string word, string what)
    {
        string sha = W1DocSha(c);
        int n = W1UndoCount(c);
        var r = C53Finish(x, x.App.Bridge.Execute(JsonConvert.SerializeObject(req)), out double s, out string text);
        c.Check(r.Value<bool?>("ok") == false && r.Value<string>("code") == code, what + " (" + s.ToString("F2") + " s)", "code " + r.Value<string>("code") + " (" + Ctx.Short(text) + ")");
        if (word != null) c.Check(((string)r["error"] ?? "").Contains(word), what + ": the message names " + word, Ctx.Short(text));
        c.Check(W1UndoCount(c) == n && W1DocSha(c) == sha, what + ": nothing stored, no entry");
        return r;
    }

    /// <summary>
    /// Begins one operation of <paramref name="part"/> without an entry through <paramref name="start"/> and cancels it at once: the probe began, and left nothing
    /// (the shape back, no entry). False when it did not begin (a FAIL).
    /// </summary>
    static bool C53Probe(Ctx c, C53Fix x, string part, Func<OpResult> start)
    {
        string doc = W1DocSha(c);
        var r = start();
        if (!c.Check(r != null && r.Ok, "OH: the probe of " + part + " began", r == null ? "no result" : r.Code + " " + r.Message)) return false;
        if (r.Value is DrapeRun run && !run.Done) x.Cloth.CancelSession(x.Chara);
        var sw = Stopwatch.StartNew();
        while (x.Cloth.Busy(x.Chara) != ClothBusy.None && sw.Elapsed.TotalSeconds < 30) { x.App.Frame(Dt); Thread.Sleep(1); }
        x.App.Runtime.ApplyNow();
        c.Check(W1DocSha(c) == doc && x.Cloth.Busy(x.Chara) == ClothBusy.None, "OH: the probe of " + part + " left nothing (cancelled, no entry)");
        return true;
    }

    /// <summary>An operation's run (DrapeRun, TakeOffRun, or none) waited for by real time; true when it ended without an error.</summary>
    static bool C53Run(C53Fix x, OpResult o, out string error, double limit = 120)
    {
        error = null;
        if (o == null || !o.Ok) { error = o == null ? "no result" : o.Code + " " + o.Message; return false; }
        Func<bool> done = () => true;
        Func<string> err = () => null;
        if (o.Value is DrapeRun d) { done = () => d.Done; err = () => d.ErrorCode == null ? null : d.ErrorCode + " " + d.Error; }
        else if (o.Value is TakeOffRun t) { done = () => t.Done; err = () => t.ErrorCode == null ? null : t.ErrorCode + " " + t.Error; }
        var sw = Stopwatch.StartNew();
        while (!done() && sw.Elapsed.TotalSeconds < limit) { x.App.Frame(Dt); Thread.Sleep(1); }
        if (!done()) { error = "not done within " + limit + " s"; return false; }
        error = err();
        x.App.Runtime.ApplyNow();
        return error == null;
    }

    static string C53Block(C53Fix x) => x.Ops.ClothBlock(x.Chara)?.ToJson();

    static int C53Vertices(C53Fix x, ClothGarmentKey key) => x.Cloth.Instance(x.Chara, key)?.Vertices ?? -1;

    static Vector3[] C53World(C53Fix x, ClothGarmentKey key)
    {
        int n = x.Cloth.Instance(x.Chara, key)?.Particles ?? 0;
        var p = new Vector3[n];
        int got = x.Cloth.WorldNow(x.Chara, key, p);
        return got == n ? p : p.Take(got).ToArray();
    }

    /// <summary>
    /// OU1: a request (or an operation) that makes one entry with <paramref name="label"/>; undo gives the scene document back to the byte and the garment's particles
    /// and render vertices (as read now) back to the bit; redo gives them again. <paramref name="wait"/>: the request runs over frames.
    /// </summary>
    static JObject C53Entry(Ctx c, C53Fix x, ClothGarmentKey key, object req, string label, string what, bool wait = false, Func<OpResult> op = null, bool wholeDoc = true)
    {
        // wholeDoc false: the character's cloth block stands for the document (an operation that also moves something without an entry, as the follow's item)
        Func<string> docOf = () => wholeDoc ? W1DocSha(c) : C53Block(x);
        int n = W1UndoCount(c);
        string doc = docOf();
        var world = C53World(x, key);
        int verts = C53Vertices(x, key);
        JObject r = null;
        if (op != null)
        {
            bool ok = C53Run(x, op(), out string err);
            c.Check(ok, what, err ?? "");
        }
        else r = wait ? C53Wait(c, x, req, what) : C53Ok(c, x, req, what);
        x.App.Runtime.ApplyNow();
        c.Check(W1UndoCount(c) == n + 1 && W1TopLabel(c) == label, what + ": one entry «" + label + "»", (W1UndoCount(c) - n) + " " + W1TopLabel(c));
        string done = docOf();
        var doneWorld = C53World(x, key);
        int doneVerts = C53Vertices(x, key);
        c.Check(done != doc, what + ": the document changed (Present: vertices " + verts + " -> " + doneVerts + ")");
        c.Ok(new { cmd = "undo" }, what + ": undo");
        x.App.Runtime.ApplyNow();
        c.Check(docOf() == doc && C52SameBits(C53World(x, key), world) && C53Vertices(x, key) == verts,
            what + ": undo gives the document back to the byte, the particles to the bit and the vertices (Present: " + world.Length + " particles, " + verts + " vertices)");
        c.Ok(new { cmd = "redo" }, what + ": redo");
        x.App.Runtime.ApplyNow();
        c.Check(docOf() == done && C52SameBits(C53World(x, key), doneWorld) && C53Vertices(x, key) == doneVerts, what + ": redo gives them again");
        return r;
    }

    static bool C53Order(Ctx c, JObject r, string cmd, string what, string[] want = null)
    {
        var got = C47Members(r);
        return c.Check(got.SequenceEqual(want ?? C53Returns[cmd]), what + ": the reply's members in the order of the spec", string.Join(", ", got));
    }

    /// <summary>The garment's particle nearest to the middle of its front (largest z of its upper half), where it is now.</summary>
    static Vector3 C53Front(C53Fix x, ClothGarmentKey key, float up = 0.5f)
    {
        var p = C53World(x, key);
        if (p.Length == 0) return Vector3.zero;
        float y = p.Min(v => v.y) + (p.Max(v => v.y) - p.Min(v => v.y)) * up;
        return p.Where(v => v.y >= y).OrderByDescending(v => v.z).ThenBy(v => v.x).First();
    }

    /// <summary>A stroke across the garment's front: <paramref name="count"/> points from left to right at the height of <paramref name="at"/>, each on the garment's front.</summary>
    static double[][] C53Stroke(C53Fix x, ClothGarmentKey key, Vector3 at, float half, int count)
    {
        var p = C53World(x, key);
        var l = new List<double[]>();
        for (int i = 0; i < count; i++)
        {
            float px = at.x - half + 2 * half * i / (count - 1);
            var near = p.Where(v => Mathf.Abs(v.y - at.y) < 0.3f && v.z > at.z - 0.6f).OrderBy(v => Mathf.Abs(v.x - px)).FirstOrDefault();
            l.Add(C52Arr(near == Vector3.zero ? new Vector3(px, at.y, at.z) : near));
        }
        return l.ToArray();
    }

    // ---------------------------------------------------------------- OH1, OH2: registration

    static void C53Registration(Ctx c)
    {
        var app = c.Host();
        var reg = app.BridgeServices.Commands;
        var names = CoreCommands.Phase73Names.ToList();
        c.Check(names.SequenceEqual(C53Names), "OH1: Phase73Names = the 10 commands of the spec, in order", string.Join(", ", names));
        c.Check(names.All(CoreCommands.AllNames.Contains) && names.All(n => !CoreCommands.ParityNames.Contains(n)) && !names.Any(CoreCommands.Phase71Names.Contains)
            && !names.Any(CoreCommands.Phase72Names.Contains), "OH1: all in CoreCommands.AllNames, none a parity name, none of 7.1's or 7.2's");
        var bad = new List<string>();
        foreach (var n in names)
        {
            var s = reg.Find(n);
            if (s == null) { bad.Add(n + ": not registered"); continue; }
            bool read = C53Reads.Contains(n);
            if (s.Owner != BridgeOwners.Core) bad.Add(n + ": owner " + s.Owner);
            if (s.Group != "cloth") bad.Add(n + ": group " + s.Group);
            if (s.Since != "1.4.0") bad.Add(n + ": since " + s.Since);
            if ((s.Flags & CommandFlags.Experimental) == 0) bad.Add(n + ": not experimental");
            if (((s.Flags & CommandFlags.ReadOnly) != 0) != read) bad.Add(n + ": read flag");
            if (((s.Flags & CommandFlags.Mutates) != 0) == read) bad.Add(n + ": mutates flag");
            if (((s.Flags & CommandFlags.Defers) != 0) != C53Defers.Contains(n)) bad.Add(n + ": defers flag");
            if (string.IsNullOrEmpty(s.Summary) || !s.Summary.EndsWith(".", StringComparison.Ordinal)) bad.Add(n + ": summary");
            if (s.Args.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": an argument without a doc");
            if (s.Returns.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": a reply member without a doc");
            if (s.Examples.Count == 0 || s.Examples.Any(e => (string)JObject.Parse(e)["cmd"] != n)) bad.Add(n + ": example");
            if (s.Aliases.Count > 0) bad.Add(n + ": an alias");
            if (s.Name != n) bad.Add(n + ": found as " + s.Name);
        }
        c.Check(bad.Count == 0, "OH1: owner core, group cloth, Since 1.4.0, experimental, read and write flags, defers on slide, takeoff, tear, cut, grab.move and follow, a summary, argument and reply docs, an example, no alias",
            string.Join("; ", bad));
        var timeouts = C53Defers.Select(n => reg.Find(n)?.DefaultTimeoutSec ?? 0).ToList();
        c.Check(timeouts.All(t => t == 180), "OH1: the six that run over frames wait up to 180 s", string.Join(", ", timeouts));
        foreach (var kv in C53Args)
        {
            var got = reg.Find(kv.Key)?.Args.ToList() ?? new List<FieldSpec>();
            c.Check(got.Select(a => a.Name).SequenceEqual(kv.Value.Select(a => a.name)), "OH2: " + kv.Key + ": the arguments of the spec, in order", string.Join(", ", got.Select(a => a.Name)));
            string defaults = JsonConvert.SerializeObject(got.Select(a => a.Default)), want = JsonConvert.SerializeObject(kv.Value.Select(a => a.value));
            c.Check(defaults == want, "OH2: " + kv.Key + ": the defaults of the spec", defaults);
        }
        foreach (var kv in C53Returns)
        {
            var got = reg.Find(kv.Key)?.Returns.Select(a => a.Name).ToList() ?? new List<string>();
            c.Check(got.SequenceEqual(kv.Value), "OH2: " + kv.Key + ": the reply's members of the spec, in order", string.Join(", ", got));
        }
        var required = names.SelectMany(n => reg.Find(n).Args.Where(a => a.Required).Select(a => n + ":" + a.Name)).ToList();
        c.Check(required.SequenceEqual(C53Required), "OH2: the required arguments", string.Join(", ", required));
        var live = reg.Specs.Where(s => s.Owner == BridgeOwners.Core || s.Owner == BridgeOwners.Bridge).ToList();
        int exp = live.Count(s => (s.Flags & CommandFlags.Experimental) != 0);
        c.Check(live.Count == C53Total && exp == C53Experimental && CoreCommands.ParityNames.Count == C53Parity,
            "OH1: " + C53Total + " commands, " + C53Experimental + " experimental, " + C53Parity + " parity", live.Count + " / " + exp + " / " + CoreCommands.ParityNames.Count);
        foreach (var n in names)
        {
            var h = c.Call(app, new { cmd = "help", name = n });
            c.Check(h.Value<bool?>("ok") == true && (string)h["command"]?["name"] == n, "OH1: help describes " + n, Ctx.Short(c.LastText));
        }
        var hg = c.Call(app, new { cmd = "help", group = "cloth" });
        var listed = (hg["commands"] as JArray)?.OfType<JObject>().Select(o => (string)o["name"]).ToList() ?? new List<string>();
        // (7.3a) the group also lists the 4 of Phase 7.3a (CoreCommands.Phase73aNames)
        c.Check(C53Names.All(listed.Contains) && C52Names.All(listed.Contains) && C51Cloth.All(listed.Contains) && CoreCommands.Phase73aNames.All(listed.Contains)
            && listed.Count == C53Names.Length + C52Names.Length + C51Cloth.Length + CoreCommands.Phase73aNames.Count,
            "OH1: help {group: cloth} lists the 10, 7.2's 10, 7.1's 16 and 7.3a's 4 (Present: " + listed.Count + ")", string.Join(", ", listed));
        c.Dispose(app);

        // the nine history labels: the operations', the UI's mirror; distinct from every label before them (the cloth cut is «Cut cloth», not 6.8's «Cut»)
        var labels = new[]
        {
            (StudioOps.Labels.ClothSlide, HS2Next.UI.Core.OpLabels.ClothSlide, "Slide"), (StudioOps.Labels.ClothTakeOff, HS2Next.UI.Core.OpLabels.ClothTakeOff, "Take off"),
            (StudioOps.Labels.ClothTear, HS2Next.UI.Core.OpLabels.ClothTear, "Tear"), (StudioOps.Labels.ClothCut, HS2Next.UI.Core.OpLabels.ClothCut, "Cut cloth"),
            (StudioOps.Labels.ClothHole, HS2Next.UI.Core.OpLabels.ClothHole, "Hole"), (StudioOps.Labels.ClothMend, HS2Next.UI.Core.OpLabels.ClothMend, "Mend tears"),
            (StudioOps.Labels.ClothGrab, HS2Next.UI.Core.OpLabels.ClothGrab, "Grab"), (StudioOps.Labels.ClothRelease, HS2Next.UI.Core.OpLabels.ClothRelease, "Release grab"),
            (StudioOps.Labels.ClothFollow, HS2Next.UI.Core.OpLabels.ClothFollow, "Grab follows"),
        };
        var nine = labels.Select(l => l.Item1).ToList();
        var before = StudioOps.Labels.All.Where(l => !nine.Contains(l)).ToList();
        foreach (var (op, ui, en) in labels)
            c.Check(op == ui && op == en && StudioOps.Labels.All.Count(l => l == op) == 1 && HS2Next.UI.Core.OpLabels.All.Count(l => l == op) == 1 && !before.Contains(op),
                "OH1: «" + op + "»: the operations' and the UI's label, once in each table, distinct from the " + before.Count + " labels before 7.3");
        c.Check(StudioOps.Labels.ClothCut != StudioOps.Labels.CutMake, "OH1: the cloth cut «" + StudioOps.Labels.ClothCut + "» is not 6.8's «" + StudioOps.Labels.CutMake + "»");

        // OH6 (T, the lead's ruling Q6 at seam 3: added after seam 6): in strings.tsv each key history.cloth.<name> of the nine labels once, in block #U73 (from its
        // head to the next block's, or to the file's end), en = the label, ja and zh-Hans not empty; every other key of block #U73 (U's) with en, ja and zh-Hans not
        // empty; the file parses without a problem (a duplicate key is one). Present: the nine rows found in #U73, the block's rows and the keys of the file
        string tsv = File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, "Assets", "HS2Next", "Resources", "UI", "L10n", "strings.tsv"));
        var tb = HS2Next.UI.Core.L10nTable.Parse(tsv);
        if (tsv.Length > 0 && tsv[0] == '﻿') tsv = tsv.Substring(1);
        var tsvLines = tsv.Split('\n');
        int u73 = Array.FindIndex(tsvLines, l => l.StartsWith("#U73", StringComparison.Ordinal)) + 1;   // 1-based, as L10nTable.LineOf
        int u73End = u73 <= 0 ? 0 : Array.FindIndex(tsvLines, u73, l => l.StartsWith("#", StringComparison.Ordinal)) + 1;
        if (u73 > 0 && u73End <= 0) u73End = tsvLines.Length + 1;
        var keys73 = new[] { "slide", "takeoff", "tear", "cut", "hole", "mend", "grab", "release", "follow" };
        var rowsBad = new List<string>();
        int rowsFound = 0;
        for (int i = 0; i < keys73.Length; i++)
        {
            string key = "history.cloth." + keys73[i], en = labels[i].Item3;
            int at = tb.LineOf(key);
            bool inBlock = u73 > 0 && at > u73 && at < u73End;
            if (inBlock) rowsFound++;
            if (!tb.Has(key) || !inBlock || tb.Cell(key, "en") != en || string.IsNullOrWhiteSpace(tb.Cell(key, "ja")) || string.IsNullOrWhiteSpace(tb.Cell(key, "zh-Hans")))
                rowsBad.Add(key + " (line " + at + ", en " + tb.Cell(key, "en") + ", ja " + tb.Cell(key, "ja") + ", zh-Hans " + tb.Cell(key, "zh-Hans") + ")");
        }
        var blockKeys = new List<string>();
        for (int i = u73; u73 > 0 && i < u73End - 1 && i < tsvLines.Length; i++)
        {
            string row = tsvLines[i].TrimEnd('\r');
            if (row.Trim().Length == 0 || row.StartsWith("#", StringComparison.Ordinal)) continue;
            blockKeys.Add(row.Split('\t')[0]);
        }
        var cellsBad = blockKeys.Where(k => !tb.Has(k) || tb.LineOf(k) <= u73 || tb.LineOf(k) >= u73End || string.IsNullOrWhiteSpace(tb.Cell(k, "en"))
            || string.IsNullOrWhiteSpace(tb.Cell(k, "ja")) || string.IsNullOrWhiteSpace(tb.Cell(k, "zh-Hans"))).ToList();
        c.Check(rowsBad.Count == 0 && rowsFound == keys73.Length && cellsBad.Count == 0 && blockKeys.Count > keys73.Length && tb.Problems.Count == 0,
            "OH6: strings.tsv: history.cloth.{" + string.Join(", ", keys73) + "} each once in block #U73 (lines " + u73 + "-" + (u73End - 1) + ") with en = the label, ja and zh-Hans not "
            + "empty; every key of the block with en, ja and zh-Hans not empty; the file parses without a problem, duplicate keys included (Present: " + rowsFound + " of " + keys73.Length
            + " history rows in #U73, " + blockKeys.Count + " rows in the block, " + tb.Count + " keys)",
            string.Join("; ", rowsBad) + (cellsBad.Count > 0 ? "; empty cells: " + string.Join(", ", cellsBad.Take(10)) : "") + (tb.Problems.Count > 0 ? "; " + string.Join("; ", tb.Problems.Take(5)) : ""));
    }

    /// <summary>The commit 7.3 starts from (Phase 7.2 closed): the surface listings are diffed against it.</summary>
    const string C53SurfaceBase = "5898be3e";

    /// <summary>The lines a listing gained and lost since <see cref="C53SurfaceBase"/> (git diff of the working file, no context); null when git cannot answer.</summary>
    static (List<string> added, List<string> removed)? C53SurfaceDiff(string rel)
    {
        var psi = new ProcessStartInfo("git", "diff --no-color --no-ext-diff -U0 " + C53SurfaceBase + " -- " + rel)
        {
            WorkingDirectory = ContentSettings.ProjectRoot, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = new System.Text.UTF8Encoding(false),
        };
        try
        {
            if (!RunTool(psi, 30000, out int code, out string text) || code != 0) return null;
            var added = new List<string>();
            var removed = new List<string>();
            foreach (var l in text.Split('\n'))
            {
                if (l.StartsWith("+++", StringComparison.Ordinal) || l.StartsWith("---", StringComparison.Ordinal)) continue;
                if (l.StartsWith("+", StringComparison.Ordinal)) added.Add(l.Substring(1));
                else if (l.StartsWith("-", StringComparison.Ordinal)) removed.Add(l.Substring(1));
            }
            return (added, removed);
        }
        catch (Exception) { return null; }
    }

    // OH7 (the lead's ruling 04:5x: judged by the surface diff): since 7.2's close, the Api's two listings gained and lost nothing, and the commands' listing gained
    // exactly the 10 lines of Phase73Names ((7.3a) and the 4 of Phase73aNames) and lost none. (7.4, the lead's closed list F5) The Unity listing gained exactly the
    // lines of the read of chains (ICloth.Chains, ICloth.ReadChain, ChainInfo and its fields) and the commands' listing the 5 names of 7.4 (C55Names)
    static void C53Surface(Ctx c)
    {
        foreach (var name in new[] { "HS2Next.Api.surface.txt", "HS2Next.Api.Unity.surface.txt" })
        {
            string rel = "Tools/api/" + name;
            int lines = File.Exists(Path.Combine(ContentSettings.ProjectRoot, rel)) ? File.ReadAllLines(Path.Combine(ContentSettings.ProjectRoot, rel)).Length : 0;
            var d = C53SurfaceDiff(rel);
            bool unity = name == "HS2Next.Api.Unity.surface.txt";
            int want = unity ? C55ApiAdded : 0;
            int chainLines = d == null ? 0 : d.Value.added.Count(l => C55ApiLines.Any(k => l.StartsWith(k, StringComparison.Ordinal)));
            c.Check(lines > 0 && d != null && d.Value.added.Count == want && chainLines == want && d.Value.removed.Count == 0,
                "OH7: " + name + " since " + C53SurfaceBase + ": " + (unity ? "exactly the " + want + " lines of 7.4's read of chains added" : "0 lines added") + ", 0 removed (Present: " + lines + " lines)",
                d == null ? "git diff gave no answer" : "added " + d.Value.added.Count + ", removed " + d.Value.removed.Count + ": " + string.Join(" | ", d.Value.added.Concat(d.Value.removed).Take(3)));
        }
        var cd = C53SurfaceDiff("Tools/api/commands.surface.json");
        var all = C53Names.Concat(CoreCommands.Phase73aNames).Concat(C55Names).ToList();
        var named = cd == null ? new List<string>() : all.Where(n => cd.Value.added.Count(l => l.Contains("\"" + n + "\"")) == 1).ToList();
        c.Check(cd != null && cd.Value.removed.Count == 0 && cd.Value.added.Count == all.Count && named.Count == all.Count,
            "OH7: commands.surface.json since " + C53SurfaceBase + ": exactly " + all.Count + " lines added, one for each of Phase73Names, Phase73aNames and 7.4's C55Names, 0 removed (Present: " + named.Count + " names in the added lines)",
            cd == null ? "git diff gave no answer" : "added " + cd.Value.added.Count + ", removed " + cd.Value.removed.Count + ": " + string.Join(" | ", cd.Value.added.Take(3)));
    }

    // ---------------------------------------------------------------- the worn parts

    static bool C53Parts(Ctx c, C53Fix x)
    {
        // standing still (spec 9.6: a character that plays is refused; the repeatability scenes' form, 7.1 EK): physics and look off, the idle row stopped
        c.Ok(new { cmd = "chara.motion", key = x.Chara, physics = false, look = false, undo = false }, "OH: physics and look off");
        c.Ok(new { cmd = "chara.anime", key = x.Chara, group = 19, category = 0, no = 0, time = 0f, speed = 0f, undo = false }, "OH: the idle row at t 0, stopped");
        var parts = c.Ok(new { cmd = "cloth.parts", key = x.Chara }, "OH: cloth.parts of BR-Chan");
        var rows = (parts["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var top = rows.FirstOrDefault(p => (string)p["part"] == x.Part && (string)p["renderer"] == C52TopRenderer && p.Value<bool?>("readable") == true);
        var bottom = rows.FirstOrDefault(p => (string)p["part"] == x.BottomPart && (string)p["renderer"] == C52BottomRenderer && p.Value<bool?>("readable") == true);
        if (!c.Check(top != null && bottom != null, "OH: BR-Chan wears the top " + C52TopRenderer + " and the bottom " + C52BottomRenderer, Ctx.Short(c.LastText))) return false;
        x.Top = (string)top["renderer"];
        x.Bottom = (string)bottom["renderer"];
        c.Ok(new { cmd = "cloth.use", key = x.Chara, part = x.Part, renderer = x.Top, undo = false }, "OH: the top as cloth (7.1's cloth.use)");
        c.Ok(new { cmd = "cloth.use", key = x.Chara, part = x.BottomPart, renderer = x.Bottom, undo = false }, "OH: the bottom as cloth");
        x.App.Runtime.ApplyNow();
        return c.Check(x.Cloth.Instance(x.Chara, x.TopKey) != null && x.Cloth.Instance(x.Chara, x.BottomKey) != null, "OH: both instances are built");
    }

    // ---------------------------------------------------------------- OH3: errors that need no session, OC3

    static void C53Errors(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part, bot = x.BottomPart;
        var at = C52Arr(C53Front(x, x.TopKey));
        var two = new[] { at, at };
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = "clothes:nope", by = 0.5 }, "bad_args", "clothes:", "OH3: cloth.slide of a part key that names no part");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = "clothes:shoes", by = 0.5 }, "not_found", null, "OH3: cloth.slide of a part that is not cloth");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot }, "bad_args", null, "OH3: cloth.slide with neither by nor to");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5, to = at }, "bad_args", null, "OH3: cloth.slide with by and to");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 21 }, "bad_args", ClothFindings.Limit, "OH3: cloth.slide over the by limit");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5, stage = 0.2 }, "bad_args", ClothFindings.Limit, "OH3: cloth.slide over the stage limit (0.1)");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5, stepsPer = 0 }, "bad_args", ClothFindings.Limit, "OH3: cloth.slide with stepsPer 0");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5, opening = "elbow" }, "bad_args", null, "OH3: cloth.slide of an opening name that is none");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5, opening = 99 }, "not_found", ClothFindings.NoOpening, "OH3: cloth.slide of opening 99");
        C52Refused(c, new { cmd = "cloth.tear", key = k, part = top, points = new[] { at } }, "bad_args", null, "OH3: cloth.tear with one point");
        C52Refused(c, new { cmd = "cloth.tear", key = k, part = top, points = Enumerable.Repeat(at, 1025).ToArray() }, "bad_args", ClothFindings.Limit, "OH3: cloth.tear with 1025 points");
        C52Refused(c, new { cmd = "cloth.tear", key = k, part = top, points = two, open = ClothValues.MaxTearOpen + 0.1 }, "bad_args", ClothFindings.Limit, "OH3: cloth.tear over the open limit (" + (ClothValues.MaxTearOpen + 0.1) + ")");
        C52Refused(c, new { cmd = "cloth.cut", key = k, part = top, kind = "slice", points = two }, "bad_args", null, "OH3: cloth.cut of a kind that is none");
        C52Refused(c, new { cmd = "cloth.cut", key = k, part = top, kind = "hole" }, "bad_args", null, "OH3: cloth.cut hole without at");
        C52Refused(c, new { cmd = "cloth.cut", key = k, part = top, kind = "hole", at, radius = 2 }, "bad_args", ClothFindings.Limit, "OH3: cloth.cut hole over the radius limit");
        C52Refused(c, new { cmd = "cloth.cut", key = k, part = top, kind = "line", points = two, normal = new[] { 0, 0, 0 } }, "bad_args", null, "OH3: cloth.cut with a zero normal");
        C52Refused(c, new { cmd = "cloth.cut", key = k, part = top, kind = "line", points = two, seed = 0 }, "bad_args", null, "OH3: cloth.cut with seed 0");
        C52Refused(c, new { cmd = "cloth.grab.move", key = k, part = top, grab = "g9" }, "not_found", null, "OH3: cloth.grab.move of no such grab");
        C52Refused(c, new { cmd = "cloth.grab.move", key = k, part = top, grab = "g9", steps = 0 }, "bad_args", ClothFindings.Limit, "OH3: cloth.grab.move with steps 0");
        C52Refused(c, new { cmd = "cloth.follow", key = k, steps = 5000 }, "bad_args", ClothFindings.Limit, "OH3: cloth.follow over the step limit");
        C52Refused(c, new { cmd = "cloth.follow", key = k }, "not_found", null, "OH3: cloth.follow with no grab");
        C52Refused(c, new { cmd = "cloth.takeoff", key = k, part = bot, renderer = x.Bottom }, "bad_args", null, "OH3: cloth.takeoff with renderer and no piece");
        C52Refused(c, new { cmd = "cloth.takeoff", key = k, part = bot, piece = 7 }, "not_found", null, "OH3: cloth.takeoff of a piece the garment has not");
        C52Refused(c, new { cmd = "cloth.takeoff", key = k, part = "hair:back" }, "bad_args", null, "OH3: cloth.takeoff of hair");
        string item = W1AddItem(c, "OH3: an item");
        c.Fails(new { cmd = "cloth.tears", key = item }, "wrong_kind", "OH3: cloth.tears of an item");
        c.Fails(new { cmd = "cloth.grabs", key = item }, "wrong_kind", "OH3: cloth.grabs of an item");
        C52Refused(c, new { cmd = "cloth.slide", key = item, part = bot, by = 0.5 }, "wrong_kind", null, "OH3: cloth.slide of an item");
        c.Ok(new { cmd = "delete", keys = new[] { item }, undo = false }, "(the item goes)");

        // a live garment is not slid
        c.Ok(new { cmd = "cloth.use", key = k, part = bot, renderer = x.Bottom, mode = "live", undo = false }, "OH3: the bottom live");
        C52Refused(c, new { cmd = "cloth.slide", key = k, part = bot, by = 0.5 }, "bad_args", "live", "OH3: cloth.slide of a live garment");
        c.Ok(new { cmd = "cloth.use", key = k, part = bot, renderer = x.Bottom, mode = "still", undo = false }, "OH3: the bottom still again");
        x.App.Runtime.ApplyNow();

        // OC3: a take-off of a part whose clothes state is off
        int kind = ClothPartKeys.ClothesIndex(bot);
        var off = x.Ops.SetClothesStates(new[] { k }, new[] { (kind, 2) }, true, new ExecuteOptions { Record = HistoryMode.None });
        x.App.Runtime.ApplyNow();
        int offState = (x.App.Session.Model.Find(k).State as CharaNodeState)?.State.Clothes?[kind] ?? -1;
        c.Check(off.Ok && offState == 2, "OC3: the bottom's state off (Present: the state " + offState + ")");
        C52Refused(c, new { cmd = "cloth.takeoff", key = k, part = bot }, "bad_args", "is not worn now (its clothes state is off)", "OC3: cloth.takeoff of an off slot");
        x.Ops.SetClothesStates(new[] { k }, new[] { (kind, 0) }, true, new ExecuteOptions { Record = HistoryMode.None });
        x.App.Runtime.ApplyNow();
    }

    // ---------------------------------------------------------------- OH2: the reads

    static void C53Reads2(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        var op = C53Ok(c, x, new { cmd = "cloth.openings", key = k, part = x.BottomPart }, "OH2: cloth.openings of the bottom");
        C53Order(c, op, "cloth.openings", "OH2: cloth.openings");
        var rows = (op["openings"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var first = rows.FirstOrDefault();
        c.Check(first != null && C47Members(first).SequenceEqual(C53Opening) && rows.Select(r => (int?)r["index"]).SequenceEqual(rows.Select((r, i) => (int?)i))
            && (first["centre"] as JArray)?.Count == 3 && (first["axis"] as JArray)?.Count == 3 && first["limbEnd"]?.Type == JTokenType.Float && (int?)first["particles"] >= 8
            && rows.Count(r => (string)r["kind"] == "band") == 1,
            "OH2: cloth.openings: {index, name, kind, particles, centre, radius, axis, limbEnd, left}, indices in order (Present: " + rows.Count + " openings: "
            + string.Join(", ", rows.Select(r => (string)r["name"] + " " + (string)r["kind"] + " " + (int?)r["particles"])) + "; one band, the main)", Ctx.Short(c.LastText));
        var tears = C53Ok(c, x, new { cmd = "cloth.tears", key = k }, "OH2: cloth.tears before any tear");
        C53Order(c, tears, "cloth.tears", "OH2: cloth.tears");
        var tr = (tears["rows"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        c.Check(tr.Count == 2 && C47Members(tr[0]).SequenceEqual(C53TearRow) && tr.All(r => (int?)r["operations"] == 0 && (int?)r["added"] == 0 && r.Value<bool?>("tearable") == false
            && (double?)r["tearLimit"] == (double)ClothValues.DefaultTearLimit), "OH2: cloth.tears: the two garments, no operation, tearable false, tearLimit " + ClothValues.DefaultTearLimit
            + " (ClothValues' default; Present: " + tr.Count + " rows)", Ctx.Short(c.LastText));
        var every = C53Ok(c, x, new { cmd = "cloth.tears" }, "OH2: cloth.tears with no key");
        c.Check((every["rows"] as JArray)?.Count == 2, "OH2: cloth.tears with no key: BR-Chan's two rows", Ctx.Short(c.LastText));
        var grabs = C53Ok(c, x, new { cmd = "cloth.grabs", key = k }, "OH2: cloth.grabs before any grab");
        C53Order(c, grabs, "cloth.grabs", "OH2: cloth.grabs");
        c.Check((grabs["rows"] as JArray)?.Count == 0, "OH2: cloth.grabs: no row", Ctx.Short(c.LastText));
        var untear = C53Ok(c, x, new { cmd = "cloth.untear", key = k, part = x.Part }, "OH2: cloth.untear of a garment without a tear");
        C53Order(c, untear, "cloth.untear", "OH2: cloth.untear");
        c.Check((int?)untear["operations"] == 0, "OH2: cloth.untear with nothing to mend: 0 operations", Ctx.Short(c.LastText));
    }

    // ---------------------------------------------------------------- OH2, OU1: the slide

    static void C53Slide(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        var key = x.BottomKey;
        var s = C53Entry(c, x, key, new { cmd = "cloth.slide", key = k, part = x.BottomPart, by = 0.5 }, StudioOps.Labels.ClothSlide, "OU1: cloth.slide of the bottom's main opening by 0.5", true);
        C53Order(c, s, "cloth.slide", "OH2: cloth.slide");
        c.Check((int?)s["opening"] >= 0 && (int?)s["steps"] >= 1 && (double?)s["moved"] > 1e-3 && s.Value<bool?>("tore") == false && (int?)s["relaxSteps"] <= ClothPart.ToolRelaxSteps,
            "OH2: cloth.slide: Present: opening " + (int?)s["opening"] + ", " + (int?)s["steps"] + " steps, moved " + (double?)s["moved"] + ", stuck " + s.Value<bool?>("stuck") + "; not torn; the relax within its cap",
            Ctx.Short(s.ToString(Formatting.None)));
        var by = C53Wait(c, x, new { cmd = "cloth.slide", key = k, part = x.BottomPart, opening = (string)((C53Ok(c, x, new { cmd = "cloth.openings", key = k, part = x.BottomPart }, "(the openings)")["openings"] as JArray)?.OfType<JObject>().FirstOrDefault(o => (int?)o["index"] == (int?)s["opening"])?["name"]),
            by = -0.2, relax = false, undo = false }, "OH2: cloth.slide by name, back on, without the relax");
        c.Check((int?)by["opening"] == (int?)s["opening"] && (int?)by["relaxSteps"] == 0, "OH2: the opening by its name is the same; relax false: 0 relax steps", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "undo" }, "(the first slide undone)");
        // the panel's step through StudioOps (the actions' 16 ms a frame)
        C53Entry(c, x, key, null, StudioOps.Labels.ClothSlide, "OU1: the panel's 5 cm step through StudioOps", false,
            () => x.Ops.UndressSlide(k, x.BottomPart, x.Bottom, null, StudioOps.UndressSlideStep, null, null, StudioOps.UndressStage, StudioOps.DrapeStepsPer, true, true, x.User));
        c.Ok(new { cmd = "undo" }, "(the panel's step undone)");
    }

    // ---------------------------------------------------------------- OH2, OU1, OT13: tear, cut, hole, mend

    static void C53Tears(Ctx c, C53Fix x)
    {
        string k = x.Chara, part = x.Part;
        var key = x.TopKey;
        var front = C53Front(x, key, 0.45f);
        var stroke = C53Stroke(x, key, front, 0.6f, 10);
        // the lead's rule (06:3x): one user operation is one log operation; cloth.tears' count is read after each command (printed in the mend's line)
        Func<int> opsNow = () => (int?)(c.Call(new { cmd = "cloth.tears", key = k, part })["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["operations"] ?? -1;
        var t = C53Entry(c, x, key, new { cmd = "cloth.tear", key = k, part, points = stroke }, StudioOps.Labels.ClothTear, "OU1: cloth.tear along 10 points across the top's front", true);
        int opsTear = opsNow();
        C53Order(c, t, "cloth.tear", "OH2: cloth.tear");
        c.Check((int?)t["splits"] > 0 && (int?)t["added"] > 0 && (int?)t["pieces"] >= 0, "OH2: cloth.tear: Present: " + (int?)t["splits"] + " splits, " + (int?)t["added"] + " vertices added, "
            + (int?)t["pieces"] + " pieces", Ctx.Short(t.ToString(Formatting.None)));
        var tr = (C53Ok(c, x, new { cmd = "cloth.tears", key = k, part }, "OH2: cloth.tears after the tear")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check((int?)tr?["operations"] == 1 && (int?)tr?["added"] == (int?)t["added"] && C53Vertices(x, key) > 0 && (tr?["pieces"] as JArray) != null,
            "OH2: cloth.tears: 1 operation, the vertices added (Present: the copy's " + C53Vertices(x, key) + " vertices)", Ctx.Short(tr?.ToString(Formatting.None)));

        // OT13 (its command side): the flaps of a torn garment are refused
        C52Refused(c, new { cmd = "cloth.flaps", key = k, part, op = "remove" }, "bad_args", "is torn", "OT13: cloth.flaps remove on a torn garment");

        // a cut line and a hole
        var line = C53Stroke(x, key, C53Front(x, key, 0.25f), 0.5f, 4);
        int loopsBefore = x.Cloth.Openings(k, key, true)?.Count ?? -1;
        var cut = C53Entry(c, x, key, new { cmd = "cloth.cut", key = k, part, kind = "line", points = line }, StudioOps.Labels.ClothCut, "OU1: cloth.cut line across the top's front", true);
        int opsCut = opsNow();
        C53Order(c, cut, "cloth.cut", "OH2: cloth.cut line");
        c.Check((int?)cut["clipped"] > 0 && (int?)cut["added"] > 0, "OH2: cloth.cut line: Present: " + (int?)cut["clipped"] + " triangles clipped, " + (int?)cut["added"] + " vertices added",
            Ctx.Short(cut.ToString(Formatting.None)));
        c.Info("C53: the cut line across BR-Chan's top (report only; the cut's geometry is R's OT6): pieces " + (int?)cut["pieces"] + ", the garment's boundary loops " + loopsBefore + " -> "
            + (x.Cloth.Openings(k, key, true)?.Count ?? -1));
        var p = C53World(x, key);
        var back = p.Length == 0 ? Vector3.zero : p.Where(v => v.y >= front.y - 0.5f && v.y <= front.y + 0.5f).OrderBy(v => v.z).First();
        var hole = C53Entry(c, x, key, new { cmd = "cloth.cut", key = k, part, kind = "hole", at = C52Arr(back), radius = 0.2 }, StudioOps.Labels.ClothHole, "OU1: cloth.cut hole on the top's back", true);
        int opsHole = opsNow();
        C53Order(c, hole, "cloth.cut", "OH2: cloth.cut hole");
        c.Check((int?)hole["removed"] > 0, "OH2: cloth.cut hole: Present: " + (int?)hole["removed"] + " triangles removed, " + (int?)hole["added"] + " vertices added", Ctx.Short(hole.ToString(Formatting.None)));

        // a stroke, a line and a hole that touch nothing (the lead's ruling 06:45 (4)): ok, nothing made, the warning says so, no operation, no entry
        var far = new[] { C52Arr(front + new Vector3(0, 30f, 0)), C52Arr(front + new Vector3(0.5f, 30f, 0)) };
        foreach (var (req, what, member) in new (object, string, string)[]
        {
            (new { cmd = "cloth.tear", key = k, part, points = far }, "cloth.tear far from the cloth", "splits"),
            (new { cmd = "cloth.cut", key = k, part, kind = "line", points = far }, "cloth.cut line far from the cloth", "clipped"),
            (new { cmd = "cloth.cut", key = k, part, kind = "hole", at = far[0], radius = 0.2 }, "cloth.cut hole far from the cloth", "removed"),
        })
        {
            string doc0 = W1DocSha(c);
            int n0 = W1UndoCount(c), opsBeforeFar = opsNow();
            var rf = C53Wait(c, x, req, "OH2: " + what);
            var warns = (rf["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
            c.Check((int?)rf[member] == 0 && (int?)rf["added"] == 0 && warns.Any(w => w.StartsWith("nothing touched: ", StringComparison.Ordinal)) && W1UndoCount(c) == n0 && W1DocSha(c) == doc0
                && opsNow() == opsBeforeFar, "OH2: " + what + ": " + member + " 0, nothing added, the warning says nothing was touched, no entry, the log unchanged (Present: " + opsBeforeFar + " operations)",
                Ctx.Short(rf.ToString(Formatting.None)));
        }

        // mend the last, then all
        var last = C53Entry(c, x, key, new { cmd = "cloth.untear", key = k, part, last = true }, StudioOps.Labels.ClothMend, "OU1: cloth.untear last");
        int opsMend = opsNow();
        c.Check((int?)last["operations"] == 2, "OH2: cloth.untear last: 2 operations left (cloth.tears read after the tear " + opsTear + ", the cut " + opsCut + ", the hole " + opsHole
            + ", the mend " + opsMend + ")", Ctx.Short(last.ToString(Formatting.None)));
        int vertsBefore = x.Cloth.Instance(k, key) == null ? -1 : C53Vertices(x, key);
        var all = C53Entry(c, x, key, new { cmd = "cloth.untear", key = k, part }, StudioOps.Labels.ClothMend, "OU1: cloth.untear all");
        c.Check((int?)all["operations"] == 0 && C53Vertices(x, key) < vertsBefore, "OH2: cloth.untear all: 0 left, the copy's vertices back (Present: " + vertsBefore + " -> " + C53Vertices(x, key) + ")",
            Ctx.Short(all.ToString(Formatting.None)));
    }

    // ---------------------------------------------------------------- OH2, OU1: grabs, the move, the follow, the release

    static void C53Grabs(Ctx c, C53Fix x)
    {
        string k = x.Chara, part = x.Part;
        var key = x.TopKey;
        var front = C53Front(x, key, 0.3f);
        // an item to hold the garment, at the garment's front
        string item = W1AddItem(c, "OH2: an item to hold the top");
        x.App.Session.Set(item, "transform.pos", UnityObjects.V(front), new ExecuteOptions { Record = HistoryMode.None });
        x.App.Runtime.ApplyNow();
        var g = c.Ok(new { cmd = "cloth.grab", key = k, part, at = C52Arr(front), to = new { key = item, offset = new[] { 0, 0, 0 } }, undo = false }, "OH2: 7.1's cloth.grab of the top's front to the item");
        string gi = (string)g["grab"];
        var rows = C53Ok(c, x, new { cmd = "cloth.grabs", key = k }, "OH2: cloth.grabs with a grab");
        var row = (rows["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(row != null && C47Members(row).SequenceEqual(C53GrabRow) && (string)row["grab"] == gi && (string)row["key"] == k && (string)row["renderer"] == x.Top
            && ((string)row["target"] ?? "").EndsWith("(item)", StringComparison.Ordinal) && (row["at"] as JArray)?.Count == 3 && (string)row["to"]?["key"] == item,
            "OH2: cloth.grabs: {key, part, renderer, grab, vertex, to, target, at, reach, force}, the item named (Present: grab " + gi + ", reach " + (double?)row?["reach"] + ")", Ctx.Short(c.LastText));
        var all = C53Ok(c, x, new { cmd = "cloth.grabs" }, "OH2: cloth.grabs with no key");
        c.Check((all["rows"] as JArray)?.Count == 1, "OH2: cloth.grabs with no key: one row", Ctx.Short(c.LastText));

        // the follow: the item moved and the follow asked in the same call (no frame between them: the follow begins before the watch would see the move)
        var follow = C53Entry(c, x, key, null, StudioOps.Labels.ClothFollow, "OU1: the item moved 0.3, then cloth.follow's op with 40 steps", false, () =>
        {
            x.App.Session.Set(item, "transform.pos", UnityObjects.V(front + new Vector3(0, 0, 0.3f)), new ExecuteOptions { Record = HistoryMode.None });
            return x.Ops.UndressFollow(k, 40, x.User);
        }, false);
        var f = C53Wait(c, x, new { cmd = "cloth.follow", key = k, steps = 20, undo = false }, "OH2: cloth.follow 20 steps (the item where it is)");
        C53Order(c, f, "cloth.follow", "OH2: cloth.follow");
        c.Check((int?)f["grabs"] == 1 && (int?)f["steps"] == 20 && (double?)f["reach"] >= 0, "OH2: cloth.follow: 1 grab, 20 steps, Present: reach " + (double?)f["reach"], Ctx.Short(f.ToString(Formatting.None)));

        // OG11's command-level case (the lead's ruling 09:19 (5)): cloth.follow's op while an AUTOMATIC follow runs takes it over, and its drape equals the same
        // command's after the same move without a frame. The item moves P1 -> P2; (A) the follow asked with no frame between, undone; (B) frames pumped until the
        // automatic follow runs, then the same follow.
        C53Takeover(c, x, item, front + new Vector3(0, 0, 0.3f), front + new Vector3(0, 0, 0.6f));

        // the move to a point, fixed steps
        var to = front + new Vector3(0, -0.2f, 0.5f);
        var mv = C53Entry(c, x, key, new { cmd = "cloth.grab.move", key = k, part, grab = gi, to = C52Arr(to), steps = 40 }, StudioOps.Labels.ClothGrab, "OU1: cloth.grab.move to a point, 40 steps", true);
        C53Order(c, mv, "cloth.grab.move", "OH2: cloth.grab.move");
        var moved = x.Ops.ClothBlock(k).Parts.First(e => e.Key.Equals(key)).Grabs.FirstOrDefault(gr => gr.Id == gi);
        c.Check((string)mv["grab"] == gi && (int?)mv["steps"] == 40 && moved != null && moved.To.IsWorld && Mathf.Abs(moved.To.At.Value.Z - to.z) < 1e-5f,
            "OH2: cloth.grab.move: the grab re-targeted to the point in its block, 40 steps, Present: reach " + (double?)mv["reach"], Ctx.Short(mv.ToString(Formatting.None)));
        var grabs = C53Ok(c, x, new { cmd = "cloth.grabs", key = k }, "OH2: cloth.grabs after the move");
        c.Check((string)(grabs["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["target"] == "a point in space", "OH2: cloth.grabs: the target is a point", Ctx.Short(c.LastText));

        // the panel's «Release»: the grab leaves, the cloth rests where it is
        C53Entry(c, x, key, null, StudioOps.Labels.ClothRelease, "OU1: the panel's «Release» through StudioOps", false, () => x.Ops.UndressGrabRelease(k, part, x.Top, gi, x.User));
        c.Check(!x.Ops.ClothBlock(k).Parts.Any(e => e.Grabs.Count > 0), "OH2: «Release»: no grab left");
        c.Ok(new { cmd = "delete", keys = new[] { item }, undo = false }, "(the item goes)");
    }

    // ---------------------------------------------------------------- OH2, OH5, OU1: the take-off, «Put back on»

    static void C53TakeOff(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        var key = x.BottomKey;
        int kind = ClothPartKeys.ClothesIndex(x.BottomPart);
        var t = C53Entry(c, x, key, new { cmd = "cloth.takeoff", key = k, part = x.BottomPart }, StudioOps.Labels.ClothTakeOff, "OU1: cloth.takeoff of the bottom", true);
        bool device = StudioOps.BakeHasDevice;
        C53Order(c, t, "cloth.takeoff", "OH2: cloth.takeoff", device ? C53Returns["cloth.takeoff"].Where(m => m != "unavailable").ToArray() : null);
        int fell = (t["renderers"] as JArray)?.Count ?? 0;
        c.Check(C47Members((JObject)t["steps"]).SequenceEqual(new[] { "slide", "lift", "fall" }) && (int?)t["steps"]?["fall"] >= 1 && fell >= 1 && (int?)(t["states"] as JObject)?["bottom"] == 2
            && t["accessory"]?.Type == JTokenType.Null && t["tore"] == null,
            "OH2: cloth.takeoff: steps {slide, lift, fall}, the renderers that fell, states {bottom: 2} (Present: " + fell + " renderers, steps " + Ctx.Short(t["steps"]?.ToString(Formatting.None)) + "); no tore",
            Ctx.Short(t.ToString(Formatting.None)));
        if (device) c.Check((string)t["item"] != null, "OH2: with a graphics device the take-off made an item", Ctx.Short(c.LastText));
        else c.Check(t["item"]?.Type == JTokenType.Null && ((string)t["unavailable"] ?? "").Contains("graphics device"), "OH5: with no graphics device: item null, unavailable says why", Ctx.Short(c.LastText));
        var state = (x.App.Session.Model.Find(k).State as CharaNodeState)?.State.Clothes;
        c.Check(state != null && state[kind] == 2, "OH2: the bottom's clothes state is off after the take-off");
        // «Put back on»
        C53Entry(c, x, key, null, StudioOps.Labels.Clothes, "OU1: «Put back on» through StudioOps", false, () => x.Ops.UndressPutBackOn(k, x.BottomPart, x.User));
        state = (x.App.Session.Model.Find(k).State as CharaNodeState)?.State.Clothes;
        c.Check(state != null && state[kind] == 0, "OH2: «Put back on»: the bottom's state on");
        c.Ok(new { cmd = "undo" }, "(«Put back on» undone)");
        c.Ok(new { cmd = "undo" }, "(the take-off undone)");
        x.App.Runtime.ApplyNow();
        state = (x.App.Session.Model.Find(k).State as CharaNodeState)?.State.Clothes;
        c.Check(state != null && state[kind] == 0, "OH2: after the undos the bottom is worn again");
    }

    // ---------------------------------------------------------------- OH3 busy, OH4: a running slide

    // The bridge runs one request at a time and a deferred one holds the queue (7.2 C52Busy): the slide starts through StudioOps, the refusals go through the bridge.
    static void C53Busy(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        string doc = W1DocSha(c);
        int n = W1UndoCount(c);
        try
        {
            var started = x.Ops.UndressSlide(k, x.BottomPart, x.Bottom, null, 2f, null, null, 0.01f, 120, true, false, x.User);
            var run = started.Value as DrapeRun;
            if (!c.Check(started.Ok && run != null && !run.Done, "OH3: a long slide (200 stages x 120 steps) runs, started through StudioOps", started.Code + " " + started.Message)) return;
            var sw = Stopwatch.StartNew();
            while (x.Cloth.Busy(k) == ClothBusy.None && !run.Done && sw.Elapsed.TotalSeconds < 10) { x.App.Frame(Dt); Thread.Sleep(1); }
            var at = C52Arr(C53Front(x, x.TopKey));
            foreach (var req in new object[]
            {
                new { cmd = "cloth.slide", key = k, part = x.Part, by = 0.5 }, new { cmd = "cloth.takeoff", key = k, part = x.Part }, new { cmd = "cloth.tear", key = k, part = x.Part, points = new[] { at, at } },
                new { cmd = "cloth.cut", key = k, part = x.Part, kind = "hole", at }, new { cmd = "cloth.untear", key = k, part = x.Part },
            })
            {
                string cmd = (string)JObject.FromObject(req)["cmd"];
                var r = c.Fails(req, "busy", "OH3: " + cmd + " while a slide runs: busy");
                c.Check(((string)r["error"] ?? "").Contains(DrapeFindings.BusyTool), "OH3: " + cmd + ": the message names " + DrapeFindings.BusyTool, Ctx.Short(c.LastText));
            }
            foreach (var req in new object[] { new { cmd = "cloth.openings", key = k, part = x.BottomPart }, new { cmd = "cloth.tears", key = k }, new { cmd = "cloth.grabs", key = k } })
                c.Ok(req, "OH3: " + (string)JObject.FromObject(req)["cmd"] + " reads while a slide runs");
            c.Check(!run.Done && x.Cloth.SessionOf(k)?.Mode == DrapeModes.Slide, "OH3: Present: the slide still runs after the refusals", x.Cloth.SessionOf(k)?.Steps + " steps");
            var cancel = c.Ok(new { cmd = "cloth.cancel", key = k, what = "session" }, "OH3: cloth.cancel of the slide");
            x.App.Frame(Dt);
            c.Check((int?)cancel["cancelled"] == 1 && run.Done && run.ErrorCode == "unavailable" && (run.Error ?? "").StartsWith("cancelled", StringComparison.Ordinal),
                "OH3: cancelled 1; the slide's run ends unavailable \"cancelled: ...\"", (int?)cancel["cancelled"] + " " + run.ErrorCode + " " + run.Error);
            x.App.Runtime.ApplyNow();
            c.Check(W1UndoCount(c) == n && W1DocSha(c) == doc && x.Cloth.Busy(k) == ClothBusy.None, "OH3: no entry, the document as before, nothing runs");
        }
        finally { if (x.Cloth.Busy(k) == ClothBusy.Session || x.Cloth.Busy(k) == ClothBusy.Relax) x.Cloth.CancelSession(k); }
    }

    // ---------------------------------------------------------------- OH8: timed commands

    static void C53Timed(Ctx c, C53Fix x)
    {
        var pb = x.App.Runtime.GetPart<TimelinePlayback>();
        if (!c.Check(pb != null, "OH8: the playback")) return;
        string k = x.Chara;
        var front = C53Front(x, x.TopKey, 0.3f);
        var g = c.Ok(new { cmd = "cloth.grab", key = k, part = x.Part, at = C52Arr(front), to = C52Arr(front), undo = false }, "OH8: a grab to a point (undo false)");
        string gi = (string)g["grab"];
        var to = front + new Vector3(0, 0, 0.3f);
        c.Ok(new
        {
            cmd = "timeline.build", duration = 4, tracks = new object[0], play = false,
            events = new object[]
            {
                new { t = 0.1, @do = (object)new { cmd = "cloth.grab.move", key = k, part = x.Part, grab = gi, to = C52Arr(to), steps = 8 } },
                new { t = 2.5, @do = (object)new { cmd = "cloth.untear", key = k, part = x.Part } },
                new { t = 3.5, @do = (object)new { cmd = "cloth.release", key = k, grab = gi } },
            },
        }, "OH8: a Timeline with a timed cloth.grab.move (8 steps), cloth.untear and cloth.release");
        int entries = W1UndoCount(c);
        long fired = pb.EventsFired;
        bool moved = false;
        c.Ok(new { cmd = "timeline.play" }, "OH8: play");
        int frames = 0;
        while (pb.Player.Time < 3.9 && frames < 1200)
        {
            x.App.Frame(Dt);
            Thread.Sleep(5);
            frames++;
            var e = x.Ops.ClothBlock(k).Parts.First(p => p.Part == x.Part && p.Renderer == x.Top);
            var gr = e.Grabs.FirstOrDefault(q => q.Id == gi);
            moved |= gr != null && gr.To.IsWorld && Mathf.Abs(gr.To.At.Value.Z - to.z) < 1e-5f;
        }
        x.App.Frame(Dt);
        x.App.Frame(Dt);
        pb.CollectReplies();
        c.Check(pb.EventErrors == 0 && pb.EventsFired - fired >= 3, "OH8: the three fired, no error", (pb.EventsFired - fired) + " " + pb.LastEventError?.Message);
        c.Check(moved && !x.Ops.ClothBlock(k).Parts.Any(e => e.Grabs.Count > 0), "OH8: Present: the grab was moved to its point, then released");
        c.Check(W1UndoCount(c) == entries, "OH8: timed commands leave the history alone", (W1UndoCount(c) - entries) + "");
        c.Ok(new { cmd = "timeline.stop" }, "OH8: stop");
        c.Ok(new { cmd = "timeline.clear", undo = false }, "(the Timeline goes)");
    }

    // ---------------------------------------------------------------- OU4: the new values dragged

    static void C53Merge(Ctx c, C53Fix x)
    {
        string k = x.Chara, part = x.Part;
        foreach (var (name, a, b) in new[] { (ClothValues.TearLimit, 7.0, 8.0), (ClothValues.TearOpen, 0.03, 0.04), (ClothValues.MaxDistance, 0.8, 1.0) })
        {
            int m = W1UndoCount(c);
            var o = new ExecuteOptions { Source = CommandSource.User, MergeKey = "c53." + name };
            var r1 = x.Ops.ClothSet(k, part, x.Top, new JObject { [name] = a }, StudioOps.ClothScopePart, o);
            var r2 = x.Ops.ClothSet(k, part, x.Top, new JObject { [name] = b }, StudioOps.ClothScopePart, o);
            var e = x.Ops.ClothBlock(k).Parts.First(p => p.Part == part && p.Renderer == x.Top);
            c.Check(r1.Ok && r2.Ok && W1UndoCount(c) == m + 1 && W1TopLabel(c) == StudioOps.Labels.Cloth && e.Values.Has(name), "OU4: " + name + " dragged twice: one entry «Cloth»",
                (W1UndoCount(c) - m) + " " + W1TopLabel(c));
            c.Ok(new { cmd = "undo" }, "OU4: one undo takes " + name + " back");
            c.Check(!x.Ops.ClothBlock(k).Parts.First(p => p.Part == part && p.Renderer == x.Top).Values.Has(name), "OU4: " + name + " back at its default");
        }
        int n = W1UndoCount(c);
        var on = x.Ops.ClothSet(k, part, x.Top, new JObject { [ClothValues.Tearable] = true }, StudioOps.ClothScopePart, x.User);
        c.Check(on.Ok && W1UndoCount(c) == n + 1 && W1TopLabel(c) == StudioOps.Labels.Cloth, "OU4: «Tears when pulled» on: one entry «Cloth»", (W1UndoCount(c) - n) + " " + W1TopLabel(c));
        c.Ok(new { cmd = "undo" }, "(tearable back)");
    }

    // ---------------------------------------------------------------- OH3: a character that plays (cloth.followPlays)

    static void C53Plays(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        var front = C53Front(x, x.TopKey, 0.3f);
        c.Ok(new { cmd = "cloth.grab", key = k, part = x.Part, at = C52Arr(front), to = C52Arr(front), undo = false }, "(a grab to follow)");
        // the fixture of R's OD14 (the lead's ruling after c53c): Idle_00 (19/0/0) at speed 1 and each request sent within 10 frames; the Present shows she moves:
        // the hips' and the right hand's travel over each request's wait, against 1e-3 units
        C53Playing(c, x, "cloth.follow");
        var h0 = C53Bones(x);
        bool playsF = x.Cloth.Plays(k);
        var fr = C53Refused(c, x, new { cmd = "cloth.follow", key = k, steps = 10 }, "busy", ClothFindings.FollowPlays, "OH3: cloth.follow of a character that plays (Plays " + playsF + ")");
        C53Moved(c, x, h0, "cloth.follow");
        c.Check(((string)fr["error"] ?? "").Contains("the grab follows when the motion stops"), "OH3: cloth.follow's text: the grab follows when the motion stops", Ctx.Short(fr.ToString(Formatting.None)));
        C53Playing(c, x, "cloth.slide");
        var b0 = C53Bones(x);
        bool plays = x.Cloth.Plays(k);
        var r = C53Refused(c, x, new { cmd = "cloth.slide", key = k, part = x.BottomPart, by = 0.5 }, "busy", ClothFindings.FollowPlays, "OH3: cloth.slide of a character that plays (Plays " + plays + ")");
        C53Moved(c, x, b0, "cloth.slide");
        c.Check(((string)r["error"] ?? "").Contains("pause it first"), "OH3: cloth.slide's text: pause it first", Ctx.Short(r.ToString(Formatting.None)));
        c.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0f, speed = 0f, undo = false }, "(the idle row stopped)");
        c.Ok(new { cmd = "chara.motion", key = k, paused = true, undo = false }, "(her motion paused again, as C30Load left it)");
        c.Ok(new { cmd = "cloth.release", key = k, undo = false }, "(the grab goes)");
    }

    /// <summary>
    /// OD14's form: her motion running (C30Load, the shared loader, pauses it for C30's bone checks; the lead's ruling after c53e), Idle_00 (19/0/0) from t 0 at
    /// speed 1, then 10 frames; the request follows at once.
    /// </summary>
    static void C53Playing(Ctx c, C53Fix x, string what)
    {
        c.Ok(new { cmd = "chara.motion", key = x.Chara, paused = false, undo = false }, "OH3: her motion runs (C30Load paused it) before " + what);
        c.Ok(new { cmd = "chara.anime", key = x.Chara, group = 19, category = 0, no = 0, time = 0f, speed = 1f, undo = false }, "OH3: Idle_00 (19/0/0) plays at speed 1 before " + what);
        c.Frames(10);
    }

    /// <summary>The world positions of the hips (cf_J_Hips) and the right hand (cf_J_Hand_R) now; null for a bone not found.</summary>
    static Vector3?[] C53Bones(C53Fix x)
    {
        var bones = x.App.Runtime.FindChara(x.Chara)?.Context?.BodyBones;
        var r = new Vector3?[2];
        string[] names = { "cf_J_Hips", "cf_J_Hand_R" };
        for (int i = 0; i < names.Length; i++)
            if (bones != null && bones.TryGetValue(names[i], out var t) && t) r[i] = t.position;
        return r;
    }

    /// <summary>The Present of a request refused while she plays: the hips and the right hand moved over its wait by more than 1e-3 units (she was not still).</summary>
    static void C53Moved(Ctx c, C53Fix x, Vector3?[] before, string what)
    {
        var after = C53Bones(x);
        float hips = before[0] != null && after[0] != null ? Vector3.Distance(before[0].Value, after[0].Value) : -1f;
        float hand = before[1] != null && after[1] != null ? Vector3.Distance(before[1].Value, after[1].Value) : -1f;
        c.Check(Mathf.Max(hips, hand) > 1e-3f, "OH3: Present: she moved over " + what + "'s wait: hips " + hips.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)
            + ", right hand " + hand.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) + " units (the larger above 1e-3)");
    }

    /// <summary>The garment's drape blob as the block names it (content-addressed: equal names, equal bytes).</summary>
    static string C53Drape(C53Fix x) => x.Ops.ClothBlock(x.Chara)?.Parts.FirstOrDefault(e => e.Key.Equals(x.TopKey))?.Drape;

    /// <summary>OG11 through StudioOps (see the call): one entry «Grab follows» each, (B) took the automatic follow over, (B)'s drape = (A)'s, both differ from before.</summary>
    static void C53Takeover(Ctx c, C53Fix x, string item, Vector3 p1, Vector3 p2)
    {
        string k = x.Chara;
        var none = new ExecuteOptions { Record = HistoryMode.None };
        x.App.Session.Set(item, "transform.pos", UnityObjects.V(p1), none);
        x.App.Runtime.ApplyNow();
        string d0 = C53Drape(x);
        // (A) the move and the command with no frame between
        int n = W1UndoCount(c);
        x.App.Session.Set(item, "transform.pos", UnityObjects.V(p2), none);
        bool okA = C53Run(x, x.Ops.UndressFollow(k, 20, x.User), out string errA);
        string dA = C53Drape(x);
        bool oneA = W1UndoCount(c) == n + 1 && W1TopLabel(c) == StudioOps.Labels.ClothFollow;
        // back to the start: the item at P1 and the follow undone in the same frame-less step (the undo re-bases the watch where the item is)
        x.App.Session.Set(item, "transform.pos", UnityObjects.V(p1), none);
        x.App.Session.Commands.Undo();
        x.App.Runtime.ApplyNow();
        c.Frames(5);
        bool back = C53Drape(x) == d0 && x.Cloth.SessionOf(k) == null;
        // (B) the move, frames until the automatic follow runs, then the same command
        n = W1UndoCount(c);
        x.App.Session.Set(item, "transform.pos", UnityObjects.V(p2), none);
        var sw = Stopwatch.StartNew();
        DrapeSessionInfo auto = null;
        int frames = 0;
        while (sw.Elapsed.TotalSeconds < 10)
        {
            x.App.Frame(Dt);
            Thread.Sleep(1);
            frames++;
            auto = x.Cloth.SessionOf(k);
            if (auto != null && auto.Mode == DrapeModes.Follow && auto.Automatic) break;
        }
        bool running = auto != null && auto.Mode == DrapeModes.Follow && auto.Automatic;
        var rB = x.Ops.UndressFollow(k, 20, x.User);
        bool okB = C53Run(x, rB, out string errB);
        string dB = C53Drape(x);
        bool oneB = W1UndoCount(c) == n + 1 && W1TopLabel(c) == StudioOps.Labels.ClothFollow;
        c.Check(running, "OG11: Present: the automatic follow's session runs after the item moved with frames pumped (" + frames + " frames)", auto == null ? "no session" : auto.Mode + " automatic " + auto.Automatic);
        c.Check(okA && oneA && back, "OG11: (A) cloth.follow's op after the move with no frame: ok, one entry «Grab follows»; undone, the drape back", errA ?? "");
        c.Check(okB && oneB, "OG11: (B) cloth.follow's op while the automatic follow runs: not busy, ok, one entry «Grab follows»", (rB?.Code ?? "") + " " + (rB?.Message ?? "") + " " + (errB ?? ""));
        c.Check(dB != null && dB == dA && dA != d0, "OG11: (B)'s drape equals (A)'s and differs from before the move (Present: " + d0 + " -> " + dA + ")", dB ?? "null");
    }

    static void C53Headless(Ctx c, C53Fix x)
    {
        var missing = C53Names.Where(n => !x.Answered.Contains(n)).ToList();
        c.Check(missing.Count == 0, "OH5: every one of the 10 answered ok in this run (graphics device " + SystemInfo.graphicsDeviceType + "; Present: " + C53Names.Count(x.Answered.Contains)
            + " of " + C53Names.Length + " answered)", string.Join(", ", missing));
    }
}
