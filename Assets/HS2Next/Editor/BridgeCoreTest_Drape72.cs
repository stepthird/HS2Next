// C52: the commands and the operations of the drape tools (Phase 7.2 package C) in an edit-mode test host, headless: the clothed SFW
// target BR-Chan with her top (and, for the panel's operations and a store row of another garment, her bottom) as cloth, plain animations only, the host's own
// garment store (emptied before and after). DH1 the 10 names, group cloth, Since 1.4.0, experimental, flags, timeouts, the help texts, the totals and the history
// labels; DH2 arguments, defaults, replies and their order; DU1 one entry per operation with its label, undo and redo giving the block back to the byte and the
// garment's particles back to the bit; DH3 the errors (limits, a garment that is not cloth, a live one, busy while a drag runs, a store row of another garment);
// DH4 cloth.cancel on a field bake, a drag and a settle; DH5 the commands that run over frames are waited for by real time; DH6 every command answered with no
// graphics device (the coverage then reads unavailable); DH7 the Api's listing holds no documentation text; DH8 timed commands of a Timeline leave the history
// alone; DS8 a store row applied to its own garment and refused on another (cloth.defMismatch); DU4 dragged values of the new names merge into one entry. The
// panel's operations through StudioOps («Make cloth», buttons, double-sided, layers, mend all, the tool's press, move and release) each make their one entry.
// Every check that compares no difference prints what shows the compared thing is there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    static readonly string[] C52Names =
    {
        "cloth.drag", "cloth.stroke", "cloth.freeze", "cloth.flaps", "cloth.weights", "cloth.masks", "cloth.resettle", "cloth.def.apply", "cloth.inspect", "cloth.cancel",
    };
    static readonly string[] C52Reads = { "cloth.inspect" };
    static readonly string[] C52Defers = { "cloth.drag", "cloth.stroke", "cloth.flaps", "cloth.resettle" };
    const int C52Total = 313, C52Experimental = 155, C52Parity = 111;
    /// <summary>BR-Chan's top and bottom as Step 0 of 7.2 takes them.</summary>
    const string C52TopRenderer = "o_top_h2main_2_t_a", C52BottomRenderer = "o_bot_h2mcon_a";
    /// <summary>The reference rows of a female character (spec 9.7: category 240 / 241 by name, the lowest id), as C52's first runs found them.</summary>
    const string C52FemaleTopRef = "illusion.hs2#221", C52FemaleBottomRef = "illusion.hs2#212";
    /// <summary>The reference rows of a male character (spec 9.7: category 140 / 141 by name, the lowest id), as C52's runs found them on HERO107.</summary>
    const string C52MaleTopRef = "illusion.hs2#2", C52MaleBottomRef = "illusion.hs2#3";

    static readonly Dictionary<string, (string name, object value)[]> C52Args = new Dictionary<string, (string, object)[]>
    {
        ["cloth.drag"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("at", null), ("path", null), ("radius", 0.4f), ("strength", 0.8f), ("stepsPer", 4), ("relax", true) },
        // cloth.stroke's amount: 0.005 a point since the 7.2 trial (the lead's ruling 2026-11-10 23:0x: the tool's new rate, 0.3 units a second, at a point's 1/60 s)
        ["cloth.stroke"] = new (string, object)[]
        {
            ("key", null), ("part", null), ("renderer", null), ("tool", null), ("points", null), ("radius", 0.4f), ("strength", 0.35f), ("from", null), ("amount", 0.005f), ("relax", true),
        },
        ["cloth.freeze"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("all", null) },
        ["cloth.flaps"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("op", null) },
        ["cloth.weights"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("source", null) },
        ["cloth.masks"] = new (string, object)[] { ("key", null), ("upper", null), ("lower", null), ("bra", null) },
        ["cloth.resettle"] = new (string, object)[] { ("key", null), ("parts", null), ("steps", null), ("wait", true) },
        ["cloth.def.apply"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("no", null) },
        ["cloth.inspect"] = new (string, object)[] { ("key", null), ("part", null) },
        ["cloth.cancel"] = new (string, object)[] { ("key", null), ("what", null) },
    };

    static readonly Dictionary<string, string[]> C52Returns = new Dictionary<string, string[]>
    {
        ["cloth.drag"] = new[] { "centre", "steps", "relaxSteps", "settled", "moved" },
        ["cloth.stroke"] = new[] { "touched", "relaxSteps" },
        ["cloth.freeze"] = new[] { "frozen" },
        ["cloth.flaps"] = new[] { "removed", "triangles" },
        ["cloth.weights"] = new[] { "changed", "addedBones", "dropped", "meanDistance", "maxDistance", "filled" },
        ["cloth.masks"] = new[] { "masks", "coverage" },
        ["cloth.resettle"] = new[] { "instances", "field", "started" },
        ["cloth.def.apply"] = new[] { "applied", "def" },
        ["cloth.inspect"] = new[] { "session", "field", "rows", "masks", "coverage", "resettle" },
        ["cloth.cancel"] = new[] { "cancelled" },
    };
    static readonly string[] C52Required =
    {
        "cloth.drag:key", "cloth.drag:part", "cloth.drag:at", "cloth.drag:path", "cloth.stroke:key", "cloth.stroke:part", "cloth.stroke:tool", "cloth.stroke:points",
        "cloth.freeze:key", "cloth.freeze:part", "cloth.freeze:all", "cloth.flaps:key", "cloth.flaps:part", "cloth.flaps:op", "cloth.weights:key", "cloth.weights:part",
        "cloth.masks:key", "cloth.resettle:key", "cloth.def.apply:key", "cloth.def.apply:part", "cloth.def.apply:no", "cloth.cancel:key", "cloth.cancel:what",
    };
    static readonly string[] C52InspectRow = { "key", "part", "renderer", "frozen", "pinned", "removedTriangles", "doubleSided", "weights", "seams", "buttons", "broken", "avoidOthers" };
    static readonly string[] C52Field = { "state", "progress", "voxel", "ms", "bytes" };
    static readonly string[] C52CoverageRow = { "state", "vertices", "revealed", "texels" };
    static readonly string[] C52Session = { "mode", "target", "steps", "relaxing" };

    sealed class C52Fix
    {
        public AppCore App;
        public string Chara, Top, Bottom;
        public string Part = "clothes:top", BottomPart = "clothes:bottom";
        public readonly HashSet<string> Answered = new HashSet<string>(StringComparer.Ordinal);
        public ClothPart Cloth => App.Runtime.GetPart<ClothPart>();
        public StudioOps Ops => StudioOps.For(App.Runtime);
        public ClothGarmentKey Key(string part, string renderer) => Ops.ClothBlock(Chara).Parts.First(e => e.Part == part && e.Renderer == renderer).Key;
        public ClothGarmentKey TopKey => Key(Part, Top);
    }

    static void C52(Ctx c)
    {
        c.Info("C52: graphics device " + SystemInfo.graphicsDeviceType + ", Burst for cloth " + ClothPart.BurstEnabled);
        C51ClearStore(c);
        try
        {
            C52Registration(c);
            C52Surface(c);
            var app = c.Host();
            var x = new C52Fix { App = app };
            x.Chara = C30Load(c, c.FemaleRel, "female", "DH: BR-Chan");
            app.Runtime.ApplyNow();
            if (!c.Check(x.Chara != null, "DH: the fixture (BR-Chan)")) return;
            if (!C52Parts(c, x)) return;
            C52Errors(c, x);
            C52Replies(c, x);
            C52Busy(c, x);
            C52Timed(c, x);
            C52Store(c, x);
            C52Ops(c, x);
            C52ResettleField(c, x);
            C52Headless(c, x);
            c.Dispose(app);
        }
        finally { C51ClearStore(c); }
    }

    // ---------------------------------------------------------------- helpers

    static JObject C52Ok(Ctx c, C52Fix x, object req, string what)
    {
        var r = c.Ok(req, what);
        if (r.Value<bool?>("ok") == true) x.Answered.Add((string)r["cmd"] ?? JObject.FromObject(req).Value<string>("cmd"));
        return r;
    }

    static bool C52Order(Ctx c, JObject r, string cmd, string what, string[] want = null)
    {
        var got = C47Members(r);
        return c.Check(got.SequenceEqual(want ?? C52Returns[cmd]), what + ": the reply's members in the order of the spec", string.Join(", ", got));
    }

    /// <summary>A request handed to the bridge without pumping a frame (it starts at the next frame); the reply's task.</summary>
    static Task<string> C52Start(C52Fix x, object req) => x.App.Bridge.Execute(JsonConvert.SerializeObject(req));

    /// <summary>Frames pumped with a 1 ms sleep each until <paramref name="t"/> completes or <paramref name="seconds"/> of real time pass (7.1's ruling: Burst jobs need real time).</summary>
    static JObject C52Finish(C52Fix x, Task<string> t, out double seconds, out string text, double limit = 120)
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

    /// <summary>A request that runs over frames, waited for by real time (DH5); ok checked, the real time printed.</summary>
    static JObject C52Wait(Ctx c, C52Fix x, object req, string what, double limit = 120)
    {
        var r = C52Finish(x, C52Start(x, req), out double s, out string text, limit);
        bool ok = r.Value<bool?>("ok") == true;
        c.Check(ok, what + " (answered in " + s.ToString("F2") + " s of real time)", ok ? "" : Ctx.Short(text));
        if (ok) x.Answered.Add((string)r["cmd"] ?? JObject.FromObject(req).Value<string>("cmd"));
        return r;
    }

    static string C52Block(C52Fix x) => x.Ops.ClothBlock(x.Chara)?.ToJson();

    static Vector3[] C52World(C52Fix x, ClothGarmentKey key)
    {
        int n = x.Cloth.Instance(x.Chara, key)?.Particles ?? 0;
        var p = new Vector3[n];
        int got = x.Cloth.WorldNow(x.Chara, key, p);
        return got == n ? p : p.Take(got).ToArray();
    }

    static bool C52SameBits(Vector3[] a, Vector3[] b) => a.Length == b.Length && C51Same(a, b);

    /// <summary>
    /// DU1: a request (or an operation) that makes one entry with <paramref name="label"/>; undo gives the block back to the byte and the garment's particles (as read now)
    /// back to the bit; redo gives both again. <paramref name="wait"/>: the request runs over frames.
    /// </summary>
    static JObject C52Entry(Ctx c, C52Fix x, object req, string label, string what, bool wait = false, Func<OpResult> op = null)
    {
        var key = x.TopKey;
        int n = W1UndoCount(c);
        string block = C52Block(x);
        var world = C52World(x, key);
        JObject r = null;
        if (op != null)
        {
            var o = op();
            c.Check(o != null && o.Ok, what, o == null ? "no result" : o.Code + " " + o.Message);
        }
        else r = wait ? C52Wait(c, x, req, what) : C52Ok(c, x, req, what);
        x.App.Runtime.ApplyNow();
        c.Check(W1UndoCount(c) == n + 1 && W1TopLabel(c) == label, what + ": one entry «" + label + "»", (W1UndoCount(c) - n) + " " + W1TopLabel(c));
        string done = C52Block(x);
        var doneWorld = C52World(x, key);
        c.Check(done != block, what + ": the block changed", Ctx.Short(done));
        c.Ok(new { cmd = "undo" }, what + ": undo");
        x.App.Runtime.ApplyNow();
        var back = C52World(x, key);
        c.Check(C52Block(x) == block && C52SameBits(back, world), what + ": undo gives the block back to the byte and the particles to the bit (Present: " + world.Length + " particles)");
        c.Ok(new { cmd = "redo" }, what + ": redo");
        x.App.Runtime.ApplyNow();
        c.Check(C52Block(x) == done && C52SameBits(C52World(x, key), doneWorld), what + ": redo gives both again");
        return r;
    }

    static void C52Refused(Ctx c, object req, string code, string word, string what)
    {
        string sha = W1DocSha(c);
        int n = W1UndoCount(c);
        var r = c.Fails(req, code, what);
        if (word != null) c.Check(((string)r["error"] ?? "").Contains(word), what + ": the message names " + word, Ctx.Short(c.LastText));
        c.Check(W1UndoCount(c) == n && W1DocSha(c) == sha, what + ": nothing stored, no entry");
    }

    static double[] C52Arr(Vector3 v) => new double[] { v.x, v.y, v.z };

    /// <summary>The garment's particle nearest to the middle of its front (largest z of the upper half), where it is now.</summary>
    static Vector3 C52Front(C52Fix x, ClothGarmentKey key)
    {
        var p = C52World(x, key);
        if (p.Length == 0) return Vector3.zero;
        float yMid = (p.Max(v => v.y) + p.Min(v => v.y)) * 0.5f;
        return p.Where(v => v.y >= yMid).OrderByDescending(v => v.z).ThenBy(v => v.x).First();
    }

    // ---------------------------------------------------------------- DH1, DH2: registration

    static void C52Registration(Ctx c)
    {
        var app = c.Host();
        var reg = app.BridgeServices.Commands;
        var names = CoreCommands.Phase72Names.ToList();
        c.Check(names.SequenceEqual(C52Names), "DH1: Phase72Names = the 10 commands of the spec, in order", string.Join(", ", names));
        c.Check(names.All(CoreCommands.AllNames.Contains) && names.All(n => !CoreCommands.ParityNames.Contains(n)) && !names.Any(CoreCommands.Phase71Names.Contains),
            "DH1: all in CoreCommands.AllNames, none a parity name, none of 7.1's");
        var bad = new List<string>();
        foreach (var n in names)
        {
            var s = reg.Find(n);
            if (s == null) { bad.Add(n + ": not registered"); continue; }
            bool read = C52Reads.Contains(n);
            if (s.Owner != BridgeOwners.Core) bad.Add(n + ": owner " + s.Owner);
            if (s.Group != "cloth") bad.Add(n + ": group " + s.Group);
            if (s.Since != "1.4.0") bad.Add(n + ": since " + s.Since);
            if ((s.Flags & CommandFlags.Experimental) == 0) bad.Add(n + ": not experimental");
            if (((s.Flags & CommandFlags.ReadOnly) != 0) != read) bad.Add(n + ": read flag");
            if (((s.Flags & CommandFlags.Mutates) != 0) == read) bad.Add(n + ": mutates flag");
            if (((s.Flags & CommandFlags.Defers) != 0) != C52Defers.Contains(n)) bad.Add(n + ": defers flag");
            if (string.IsNullOrEmpty(s.Summary) || !s.Summary.EndsWith(".", StringComparison.Ordinal)) bad.Add(n + ": summary");
            if (s.Args.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": an argument without a doc");
            if (s.Returns.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": a reply member without a doc");
            if (s.Examples.Count == 0 || s.Examples.Any(e => (string)JObject.Parse(e)["cmd"] != n)) bad.Add(n + ": example");
            if (s.Aliases.Count > 0) bad.Add(n + ": an alias");
            if (s.Name != n) bad.Add(n + ": found as " + s.Name);
        }
        c.Check(bad.Count == 0, "DH1: owner core, group cloth, Since 1.4.0, experimental, read and write flags, defers on drag, stroke, flaps and resettle, a summary, argument and reply docs, an example, no alias",
            string.Join("; ", bad));
        var timeouts = C52Defers.Select(n => reg.Find(n)?.DefaultTimeoutSec ?? 0).ToList();
        c.Check(timeouts.All(t => t == 180), "DH1: the four that run over frames wait up to 180 s", string.Join(", ", timeouts));
        foreach (var kv in C52Args)
        {
            var got = reg.Find(kv.Key)?.Args.ToList() ?? new List<FieldSpec>();
            c.Check(got.Select(a => a.Name).SequenceEqual(kv.Value.Select(a => a.name)), "DH2: " + kv.Key + ": the arguments of the spec, in order", string.Join(", ", got.Select(a => a.Name)));
            string defaults = JsonConvert.SerializeObject(got.Select(a => a.Default)), want = JsonConvert.SerializeObject(kv.Value.Select(a => a.value));
            c.Check(defaults == want, "DH2: " + kv.Key + ": the defaults of the spec", defaults);
        }
        foreach (var kv in C52Returns)
        {
            var got = reg.Find(kv.Key)?.Returns.Select(a => a.Name).ToList() ?? new List<string>();
            c.Check(got.SequenceEqual(kv.Value), "DH2: " + kv.Key + ": the reply's members of the spec, in order", string.Join(", ", got));
        }
        var required = names.SelectMany(n => reg.Find(n).Args.Where(a => a.Required).Select(a => n + ":" + a.Name)).ToList();
        c.Check(required.SequenceEqual(C52Required), "DH2: the required arguments", string.Join(", ", required));
        var live = reg.Specs.Where(s => s.Owner == BridgeOwners.Core || s.Owner == BridgeOwners.Bridge).ToList();
        int exp = live.Count(s => (s.Flags & CommandFlags.Experimental) != 0);
        c.Check(live.Count == C52Total && exp == C52Experimental && CoreCommands.ParityNames.Count == C52Parity,
            "DH1: " + C52Total + " commands, " + C52Experimental + " experimental, " + C52Parity + " parity", live.Count + " / " + exp + " / " + CoreCommands.ParityNames.Count);
        foreach (var n in names)
        {
            var h = c.Call(app, new { cmd = "help", name = n });
            c.Check(h.Value<bool?>("ok") == true && (string)h["command"]?["name"] == n, "DH1: help describes " + n, Ctx.Short(c.LastText));
        }
        var hg = c.Call(app, new { cmd = "help", group = "cloth" });
        var listed = (hg["commands"] as JArray)?.OfType<JObject>().Select(o => (string)o["name"]).ToList() ?? new List<string>();
        // the group cloth also lists the 10 commands of Phase 7.3 (CoreCommands.Phase73Names) and the 4 of Phase 7.3a (Phase73aNames)
        c.Check(C52Names.All(listed.Contains) && C51Cloth.All(listed.Contains) && CoreCommands.Phase73Names.All(listed.Contains) && CoreCommands.Phase73aNames.All(listed.Contains)
            && listed.Count == C52Names.Length + C51Cloth.Length + CoreCommands.Phase73Names.Count + CoreCommands.Phase73aNames.Count,
            "DH1: help {group: cloth} lists the 10, 7.1's 16, 7.3's 10 and 7.3a's 4 (Present: " + listed.Count + ")", string.Join(", ", listed));
        c.Dispose(app);

        // the history labels: the operations', the UI's mirror; distinct from every label before them; a pin stroke's «Pin» is the ragdoll pin's text
        var labels = new[]
        {
            (StudioOps.Labels.ClothDrag, HS2Next.UI.Core.OpLabels.ClothDrag, "Drag"), (StudioOps.Labels.ClothFreeze, HS2Next.UI.Core.OpLabels.ClothFreeze, "Freeze"),
            (StudioOps.Labels.ClothPush, HS2Next.UI.Core.OpLabels.ClothPush, "Push"), (StudioOps.Labels.ClothSmooth, HS2Next.UI.Core.OpLabels.ClothSmooth, "Smooth"),
            (StudioOps.Labels.ClothRestore, HS2Next.UI.Core.OpLabels.ClothRestore, "Restore"), (StudioOps.Labels.ClothButton, HS2Next.UI.Core.OpLabels.ClothButton, "Button"),
            (StudioOps.Labels.ClothFlaps, HS2Next.UI.Core.OpLabels.ClothFlaps, "Inner flaps"), (StudioOps.Labels.ClothWeights, HS2Next.UI.Core.OpLabels.ClothWeights, "Weights"),
            (StudioOps.Labels.ClothMasks, HS2Next.UI.Core.OpLabels.ClothMasks, "Body masks"), (StudioOps.Labels.ClothDoubleSided, HS2Next.UI.Core.OpLabels.ClothDoubleSided, "Double-sided"),
        };
        var ten = labels.Select(l => l.Item1).ToList();
        var before = StudioOps.Labels.All.Where(l => !ten.Contains(l)).ToList();
        foreach (var (op, ui, en) in labels)
            c.Check(op == ui && op == en && StudioOps.Labels.All.Count(l => l == op) == 1 && HS2Next.UI.Core.OpLabels.All.Count(l => l == op) == 1 && !before.Contains(op),
                "DH1: «" + op + "»: the operations' and the UI's label, once in each table, distinct from the " + before.Count + " labels before 7.2");
        c.Check(StudioOps.Labels.ClothPin == StudioOps.Labels.RagdollPin && StudioOps.Labels.ClothPin == "Pin" && StudioOps.DrapeLabel(DrapeModes.Unpin) == "Pin",
            "DH1: a pin or unpin stroke's entry is «Pin», the ragdoll pin's text (labels stay distinct)");
        c.Check(StudioOps.DrapeLabel(DrapeModes.Drag) == "Drag" && StudioOps.DrapeLabel(DrapeModes.Thaw) == "Freeze" && StudioOps.DrapeLabel(DrapeModes.Pull) == "Push"
            && StudioOps.DrapeLabel(DrapeModes.Smooth) == "Smooth" && StudioOps.DrapeLabel(DrapeModes.Restore) == "Restore", "DH1: each mode's label (thaw «Freeze», pull «Push»)");

        // the ten labels in strings.tsv (T, the lead's ruling after seam 6): each key history.cloth.<name> once, in block #U72 (between its head and the next
        // block's), en = the label, ja and zh-Hans not empty; no history.cloth.pin (a pin stroke's entry is the ragdoll pin's «Pin»); the file parses without a
        // problem (a duplicate key is one). Present: the rows found in #U72 and the keys of the file
        string tsv = File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, "Assets", "HS2Next", "Resources", "UI", "L10n", "strings.tsv"));
        var tb = HS2Next.UI.Core.L10nTable.Parse(tsv);
        if (tsv.Length > 0 && tsv[0] == '﻿') tsv = tsv.Substring(1);
        var tsvLines = tsv.Split('\n');
        int u72 = Array.FindIndex(tsvLines, l => l.StartsWith("#U72", StringComparison.Ordinal)) + 1;   // 1-based, as L10nTable.LineOf
        int u72End = u72 <= 0 ? 0 : Array.FindIndex(tsvLines, u72, l => l.StartsWith("#", StringComparison.Ordinal)) + 1;
        if (u72 > 0 && u72End <= 0) u72End = tsvLines.Length + 1;
        var keys72 = new[] { "drag", "freeze", "push", "smooth", "restore", "button", "flaps", "weights", "masks", "doubleSided" };
        var rowsBad = new List<string>();
        int rowsFound = 0;
        for (int i = 0; i < keys72.Length; i++)
        {
            string key = "history.cloth." + keys72[i], en = labels[i].Item3;
            int at = tb.LineOf(key);
            bool inBlock = u72 > 0 && at > u72 && at < u72End;
            if (inBlock) rowsFound++;
            if (!tb.Has(key) || !inBlock || tb.Cell(key, "en") != en || string.IsNullOrWhiteSpace(tb.Cell(key, "ja")) || string.IsNullOrWhiteSpace(tb.Cell(key, "zh-Hans")))
                rowsBad.Add(key + " (line " + at + ", en " + tb.Cell(key, "en") + ", ja " + tb.Cell(key, "ja") + ", zh-Hans " + tb.Cell(key, "zh-Hans") + ")");
        }
        c.Check(rowsBad.Count == 0 && rowsFound == keys72.Length && !tb.Has("history.cloth.pin") && tb.Problems.Count == 0,
            "DH1: strings.tsv: history.cloth.{" + string.Join(", ", keys72) + "} each once in block #U72 (lines " + u72 + "-" + (u72End - 1) + ") with en = the label, ja and zh-Hans not empty; " +
            "no history.cloth.pin; the file parses without a problem, duplicate keys included (Present: " + rowsFound + " of " + keys72.Length + " rows in #U72, " + tb.Count + " keys)",
            string.Join("; ", rowsBad) + (tb.Has("history.cloth.pin") ? "; history.cloth.pin present" : "") + (tb.Problems.Count > 0 ? "; " + string.Join("; ", tb.Problems.Take(5)) : ""));
    }

    // DH7: the Api's listing is signatures only: no documentation text (the EN11 sentence of ICloth.ReadPositions left it unchanged)
    static void C52Surface(Ctx c)
    {
        string f = Path.Combine(ContentSettings.ProjectRoot, "Tools", "api", "HS2Next.Api.Unity.surface.txt");
        if (!c.Check(File.Exists(f), "DH7: the Api.Unity listing exists", f)) return;
        var lines = File.ReadAllLines(f);
        var read = lines.Where(l => l.Contains("ICloth::ReadPositions")).ToList();
        var doc = lines.Where(l => l.Contains("<summary>") || l.Contains("///") || l.Contains("as last solved") || l.Contains("skinned with the bones")).ToList();
        c.Check(read.Count == 1 && doc.Count == 0, "DH7: the listing holds ICloth.ReadPositions' signature (Present: " + read.Count + " line of " + lines.Length + ") and no documentation text",
            string.Join(" | ", doc.Take(3)));
    }

    // ---------------------------------------------------------------- the worn parts

    static bool C52Parts(Ctx c, C52Fix x)
    {
        var parts = c.Ok(new { cmd = "cloth.parts", key = x.Chara }, "DH: cloth.parts of BR-Chan");
        var rows = (parts["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var top = rows.FirstOrDefault(p => (string)p["part"] == x.Part && (string)p["renderer"] == C52TopRenderer && p.Value<bool?>("readable") == true);
        var bottom = rows.FirstOrDefault(p => (string)p["part"] == x.BottomPart && (string)p["renderer"] == C52BottomRenderer && p.Value<bool?>("readable") == true)
            ?? rows.FirstOrDefault(p => (string)p["part"] == x.BottomPart && p.Value<bool?>("readable") == true);
        if (!c.Check(top != null && bottom != null, "DH: BR-Chan wears the top " + C52TopRenderer + " and a readable bottom", Ctx.Short(c.LastText))) return false;
        x.Top = (string)top["renderer"];
        x.Bottom = (string)bottom["renderer"];
        c.Info("C52: top " + x.Top + " (" + (int?)top["vertices"] + " vertices), bottom " + x.Bottom + " (" + (int?)bottom["vertices"] + " vertices)");
        c.Ok(new { cmd = "cloth.use", key = x.Chara, part = x.Part, renderer = x.Top }, "DH: the top as cloth (7.1's cloth.use)");
        x.App.Runtime.ApplyNow();
        return c.Check(x.Cloth.Instance(x.Chara, x.TopKey) != null, "DH: the top's instance is built");
    }

    // ---------------------------------------------------------------- DH3: errors that need no session

    static void C52Errors(Ctx c, C52Fix x)
    {
        string k = x.Chara, part = x.Part, ren = x.Top;
        var at = C52Arr(C52Front(x, x.TopKey));
        var path = new[] { at };
        C52Refused(c, new { cmd = "cloth.drag", key = k, part = "clothes:nope", at, path }, "bad_args", "clothes:", "DH3: cloth.drag of a part key that names no part");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part = x.BottomPart, at, path }, "not_found", null, "DH3: cloth.drag of a part that is not cloth");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, renderer = "no such renderer", at, path }, "not_found", null, "DH3: cloth.drag of a renderer that is not cloth");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path = Enumerable.Repeat(at, 257).ToArray() }, "bad_args", ClothFindings.Limit, "DH3: cloth.drag with 257 points");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path = new double[0][] }, "bad_args", null, "DH3: cloth.drag with no point");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path, radius = 0.9 }, "bad_args", ClothFindings.Limit, "DH3: cloth.drag over the radius limit");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path, strength = 1.5 }, "bad_args", ClothFindings.Limit, "DH3: cloth.drag over the strength limit");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path, stepsPer = 0 }, "bad_args", ClothFindings.Limit, "DH3: cloth.drag with stepsPer 0");
        C52Refused(c, new { cmd = "cloth.stroke", key = k, part, tool = "paint", points = path }, "bad_args", null, "DH3: cloth.stroke with a tool that is none");
        C52Refused(c, new { cmd = "cloth.stroke", key = k, part, tool = "freeze", points = Enumerable.Repeat(at, 1025).ToArray() }, "bad_args", ClothFindings.Limit, "DH3: cloth.stroke with 1025 points");
        C52Refused(c, new { cmd = "cloth.stroke", key = k, part, tool = "push", points = path, amount = 0.2 }, "bad_args", ClothFindings.Limit, "DH3: cloth.stroke over the amount limit");
        C52Refused(c, new { cmd = "cloth.stroke", key = k, part, tool = "smooth", points = path, strength = 0.01 }, "bad_args", ClothFindings.Limit, "DH3: cloth.stroke under the strength limit");
        C52Refused(c, new { cmd = "cloth.flaps", key = k, part, op = "cut" }, "bad_args", null, "DH3: cloth.flaps with an op that is none");
        C52Refused(c, new { cmd = "cloth.weights", key = k, part, source = "hair" }, "bad_args", null, "DH3: cloth.weights from a source that is none");
        C52Refused(c, new { cmd = "cloth.masks", key = k, upper = "half" }, "bad_args", null, "DH3: cloth.masks with a state that is none");
        C52Refused(c, new { cmd = "cloth.resettle", key = k, steps = 5000 }, "bad_args", ClothFindings.Limit, "DH3: cloth.resettle over the step limit");
        C52Refused(c, new { cmd = "cloth.cancel", key = k, what = "all" }, "bad_args", null, "DH3: cloth.cancel of a thing that is none");
        C52Refused(c, new { cmd = "cloth.def.apply", key = k, part, no = 1 }, "not_found", null, "DH3: cloth.def.apply of no such store row");
        string item = W1AddItem(c, "DH3: an item");
        c.Fails(new { cmd = "cloth.inspect", key = item }, "wrong_kind", "DH3: cloth.inspect of an item");
        C52Refused(c, new { cmd = "cloth.masks", key = item, upper = "off" }, "wrong_kind", null, "DH3: cloth.masks of an item");

        // a live garment is not draped by hand
        c.Ok(new { cmd = "cloth.use", key = k, part, renderer = ren, mode = "live", undo = false }, "DH3: the top live");
        C52Refused(c, new { cmd = "cloth.drag", key = k, part, at, path }, "bad_args", "live", "DH3: cloth.drag of a live garment");
        C52Refused(c, new { cmd = "cloth.resettle", key = k, parts = new[] { part } }, "bad_args", "live", "DH3: cloth.resettle of a live garment");
        c.Ok(new { cmd = "cloth.use", key = k, part, renderer = ren, mode = "still", undo = false }, "DH3: the top still again");
        x.App.Runtime.ApplyNow();
    }

    // ---------------------------------------------------------------- DH2, DU1: replies, one entry each

    static void C52Replies(Ctx c, C52Fix x)
    {
        string k = x.Chara, part = x.Part;
        var key = x.TopKey;

        var ins = C52Ok(c, x, new { cmd = "cloth.inspect", key = k }, "DH2: cloth.inspect before any drape");
        C52Order(c, ins, "cloth.inspect", "DH2: cloth.inspect");
        var row = (ins["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(ins["session"]?.Type == JTokenType.Null && C47Members((JObject)ins["field"]).SequenceEqual(C52Field) && row != null && C47Members(row).SequenceEqual(C52InspectRow)
            && (int?)row["frozen"] == 0 && (int?)row["pinned"] == 0 && row["weights"]?.Type == JTokenType.Null && (string)row["key"] == k
            && C47Members((JObject)ins["masks"]).SequenceEqual(new[] { "upper", "lower", "bra" }) && C47Members((JObject)ins["coverage"]["upper"]).SequenceEqual(C52CoverageRow)
            && C47Members((JObject)ins["resettle"]).SequenceEqual(new[] { "auto", "last" }), "DH2: cloth.inspect: no session, the field's, the row's, the masks', the coverage's and the re-settle's members",
            Ctx.Short(c.LastText));
        var every = C52Ok(c, x, new { cmd = "cloth.inspect" }, "DH2: cloth.inspect with no key");
        c.Check((every["rows"] as JArray)?.Count == 1 && every["field"]?.Type == JTokenType.Null && every["session"]?.Type == JTokenType.Null && every["masks"]?.Type == JTokenType.Null,
            "DH2: cloth.inspect with no key: BR-Chan's row, the other members null (the lead's ruling Q4)", Ctx.Short(c.LastText));

        // a drag: the front of the top pulled out and down
        var front = C52Front(x, key);
        var drag = C52Entry(c, x, new { cmd = "cloth.drag", key = k, part, at = C52Arr(front), path = new[] { C52Arr(front + new Vector3(0, 0, 0.3f)), C52Arr(front + new Vector3(0, -0.2f, 0.6f)) } },
            StudioOps.Labels.ClothDrag, "DU1: cloth.drag", true);
        C52Order(c, drag, "cloth.drag", "DH2: cloth.drag");
        int centre = (int?)drag["centre"] ?? -1;
        // the drag acted (the lead's ruling after run d: C does not judge the drag's outcome; R's DD1, DD1x and DD2 do under spec 7.4a)
        c.Check(centre >= 0 && (double?)drag["moved"] > 1e-3 && (int?)drag["steps"] == 8 && (int?)drag["relaxSteps"] <= ClothPart.ToolRelaxSteps,
            "DH2: cloth.drag: Present: the centre " + centre + " moved " + (double?)drag["moved"] + " units; 2 points x 4 steps; the relax within its cap", Ctx.Short(c.LastText));
        var noRelax = C52Wait(c, x, new { cmd = "cloth.drag", key = k, part, at = C52Arr(front), path = new[] { C52Arr(front + new Vector3(0, 0, 0.1f)) }, relax = false },
            "DH2: cloth.drag without the relax");
        c.Check((int?)noRelax["relaxSteps"] == 0, "DH2: relax false: 0 relax steps", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "undo" }, "(that drag undone)");

        // the strokes, each one entry with its label
        var at = C52Arr(C52Front(x, key));
        var strokes = new (string tool, string label)[]
        {
            ("freeze", StudioOps.Labels.ClothFreeze), ("thaw", StudioOps.Labels.ClothFreeze), ("pin", StudioOps.Labels.ClothPin), ("unpin", StudioOps.Labels.ClothPin),
            ("push", StudioOps.Labels.ClothPush), ("pull", StudioOps.Labels.ClothPush), ("smooth", StudioOps.Labels.ClothSmooth), ("restore", StudioOps.Labels.ClothRestore),
        };
        foreach (var (tool, label) in strokes)
        {
            // a pin point takes 1/6 of a multiplier at full strength (spec 8.3 with dt 1/60): 30 points pin the centre (under 1 is 0)
            int count = tool == "pin" || tool == "unpin" ? 30 : 2;
            var s = C52Entry(c, x, new { cmd = "cloth.stroke", key = k, part, tool, points = Enumerable.Repeat(at, count).ToArray(), strength = 1 }, label, "DU1: cloth.stroke " + tool + " (" + count + " points)", true);
            C52Order(c, s, "cloth.stroke", "DH2: cloth.stroke " + tool);
            // spec 7.4a and 15.1 (a23892e7, 5d8ca210): a stroke solves no step; one that moved particles (push, pull, smooth, restore) rests after it, freeze, thaw, pin and unpin do not
            bool rests = tool == "push" || tool == "pull" || tool == "smooth" || tool == "restore";
            c.Check((int?)s["touched"] > 0 && s["steps"] == null && (rests ? (int?)s["relaxSteps"] >= 1 : (int?)s["relaxSteps"] == 0),
                "DH2: cloth.stroke " + tool + ": Present: " + (int?)s["touched"] + " particles touched; no steps member; relaxSteps " + (int?)s["relaxSteps"] + " (at least 1 for push, pull, smooth and restore; 0 for freeze, thaw, pin and unpin)",
                Ctx.Short(s.ToString(Formatting.None)));
            if (tool == "freeze" || tool == "pin")
            {
                var r2 = (C52Ok(c, x, new { cmd = "cloth.inspect", key = k, part }, "DH2: cloth.inspect after " + tool)["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
                c.Check(tool == "freeze" ? (int?)r2?["frozen"] > 0 : (int?)r2?["pinned"] > 0, "DH2: cloth.inspect counts the " + (tool == "freeze" ? "frozen" : "pinned") + " particles", Ctx.Short(r2?.ToString(Formatting.None)));
            }
        }

        // freeze all, thaw all
        var all = C52Entry(c, x, new { cmd = "cloth.freeze", key = k, part, all = true }, StudioOps.Labels.ClothFreeze, "DU1: cloth.freeze all");
        C52Order(c, all, "cloth.freeze", "DH2: cloth.freeze");
        int particles = x.Cloth.Instance(k, key)?.Particles ?? 0;
        c.Check((int?)all["frozen"] > 0 && (int?)all["frozen"] <= particles, "DH2: cloth.freeze all: Present: " + (int?)all["frozen"] + " of " + particles + " particles frozen", Ctx.Short(c.LastText));
        var thaw = C52Entry(c, x, new { cmd = "cloth.freeze", key = k, part, all = false }, StudioOps.Labels.ClothFreeze, "DU1: cloth.freeze thaw all");
        c.Check((int?)thaw["frozen"] == 0, "DH2: cloth.freeze all false: 0 frozen", Ctx.Short(c.LastText));

        // inner flaps
        var flaps = C52Wait(c, x, new { cmd = "cloth.flaps", key = k, part, op = "remove" }, "DH2: cloth.flaps remove");
        C52Order(c, flaps, "cloth.flaps", "DH2: cloth.flaps");
        int removed = (int?)flaps["removed"] ?? -1, tris = (int?)flaps["triangles"] ?? 0;
        c.Check(removed >= 0 && tris > 0 && removed < tris, "DH2: cloth.flaps remove: " + removed + " of " + tris + " triangles (Present: the triangles)", Ctx.Short(c.LastText));
        c.Info("C52: BR-Chan's top: " + removed + " of " + tris + " triangles are inner flaps");
        if (removed > 0)
        {
            c.Check(W1TopLabel(c) == StudioOps.Labels.ClothFlaps, "DU1: cloth.flaps remove is one entry «Inner flaps»", W1TopLabel(c));
            var rr = (C52Ok(c, x, new { cmd = "cloth.inspect", key = k, part }, "DH2: cloth.inspect after the flaps")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
            c.Check((int?)rr?["removedTriangles"] == removed, "DH2: cloth.inspect: removedTriangles", Ctx.Short(rr?.ToString(Formatting.None)));
            var restore = C52Entry(c, x, new { cmd = "cloth.flaps", key = k, part, op = "restore" }, StudioOps.Labels.ClothFlaps, "DU1: cloth.flaps restore", true);
            c.Check((int?)restore["removed"] == 0 && (int?)restore["triangles"] == tris, "DH2: cloth.flaps restore: 0 removed, the same triangles", Ctx.Short(c.LastText));
        }
        else c.Info("C52: no inner flap on the top: the entry of a removal is not met here (the restore of a definition without removed faces is nothing to do)");

        // weights from each source; the reference rows printed
        foreach (var src in StudioOps.DrapeWeightSources)
        {
            var w = C52Entry(c, x, new { cmd = "cloth.weights", key = k, part, source = src }, StudioOps.Labels.ClothWeights, "DU1: cloth.weights from " + src);
            C52Order(c, w, "cloth.weights", "DH2: cloth.weights " + src);
            c.Check((int?)w["changed"] >= 0 && (double?)w["meanDistance"] >= 0 && (double?)w["maxDistance"] >= (double?)w["meanDistance"], "DH2: cloth.weights " + src + ": changed " + (int?)w["changed"]
                + ", bones added " + (int?)w["addedBones"] + ", dropped " + (int?)w["dropped"] + ", filled " + (int?)w["filled"] + ", mean " + (double?)w["meanDistance"], Ctx.Short(c.LastText));
            var wr = (C52Ok(c, x, new { cmd = "cloth.inspect", key = k, part }, "DH2: cloth.inspect after the re-paint")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
            c.Check((string)wr?["weights"]?["source"] == src, "DH2: cloth.inspect: the weights' source is " + src, Ctx.Short(wr?.ToString(Formatting.None)));
            if (src == StudioOps.DrapeWeightsBody)
            {
                // a later edit that stores a new drape with the same weights keeps the source
                C52Entry(c, x, new { cmd = "cloth.freeze", key = k, part, all = true }, StudioOps.Labels.ClothFreeze, "DU1: cloth.freeze all after the re-paint");
                var fr = (C52Ok(c, x, new { cmd = "cloth.inspect", key = k, part }, "DH2: cloth.inspect after the freeze")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
                c.Check((string)fr?["weights"]?["source"] == src, "DH2: cloth.inspect: the weights' source stays " + src + " after a later freeze all", Ctx.Short(fr?.ToString(Formatting.None)));
                c.Ok(new { cmd = "undo" }, "(the freeze undone)");
            }
            c.Ok(new { cmd = "undo" }, "(the re-paint undone)");
        }
        string refTop = x.Cloth.ReferenceOf(k, StudioOps.DrapeWeightsTop), refBottom = x.Cloth.ReferenceOf(k, StudioOps.DrapeWeightsBottom);
        // spec 9.7's UNVERIFIED item, pinned by the lead's ruling (C52's first runs printed them): the female rows of category 240 / 241 by name, lowest id
        c.Check(refTop == C52FemaleTopRef && refBottom == C52FemaleBottomRef, "DH: the reference garments of a female character: top " + C52FemaleTopRef + ", bottom " + C52FemaleBottomRef,
            refTop + " / " + refBottom);
        // the male rows (category 140 / 141 by name, lowest id) on HERO107, pinned by the same ruling (C52's run of 14:09 printed them)
        string male = C30Load(c, c.MaleRel, "male", "DH: HERO107 for the male reference rows");
        x.App.Runtime.ApplyNow();
        string mTop = male == null ? null : x.Cloth.ReferenceOf(male, StudioOps.DrapeWeightsTop), mBottom = male == null ? null : x.Cloth.ReferenceOf(male, StudioOps.DrapeWeightsBottom);
        c.Check(mTop == C52MaleTopRef && mBottom == C52MaleBottomRef, "DH: the reference garments of a male character: top " + C52MaleTopRef + ", bottom " + C52MaleBottomRef,
            mTop + " / " + mBottom);
        if (male != null) c.Ok(new { cmd = "delete", keys = new[] { male } }, "(HERO107 goes: other characters' shapes would meet BR-Chan's cloth)");
        x.App.Runtime.ApplyNow();

        // masks
        var m = C52Entry(c, x, new { cmd = "cloth.masks", key = k, upper = "coverage", lower = "off" }, StudioOps.Labels.ClothMasks, "DU1: cloth.masks");
        C52Order(c, m, "cloth.masks", "DH2: cloth.masks");
        bool device = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        c.Check((string)m["masks"]?["upper"] == "coverage" && (string)m["masks"]?["lower"] == "off" && (string)m["masks"]?["bra"] == "game"
            && C47Members((JObject)m["coverage"]).SequenceEqual(new[] { "upper", "lower", "bra" }) && C47Members((JObject)m["coverage"]["upper"]).SequenceEqual(C52CoverageRow)
            && (string)m["coverage"]["lower"]?["state"] == "off" && (string)m["coverage"]["bra"]?["state"] == "game"
            && (device || (string)m["coverage"]["upper"]?["state"] == "unavailable"),
            "DH2, DH6: cloth.masks: the switches as set; coverage upper " + (string)m["coverage"]?["upper"]?["state"] + " (unavailable with no graphics device), lower off, bra game", Ctx.Short(c.LastText));
        if (!device) c.Check(((m["warnings"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>()).Any(w => w.Contains(DrapeFindings.CoverageUnavailable)),
            "DH6: the warning names " + DrapeFindings.CoverageUnavailable, Ctx.Short(c.LastText));
        c.Ok(new { cmd = "cloth.masks", key = k, upper = "game", lower = "game", undo = false }, "(the masks back)");

        // a re-settle
        int n0 = W1UndoCount(c);
        var rs = C52Wait(c, x, new { cmd = "cloth.resettle", key = k, steps = 120 }, "DH2: cloth.resettle 120 steps");
        C52Order(c, rs, "cloth.resettle", "DH2: cloth.resettle (wait)", new[] { "instances", "field" });
        var ri = (rs["instances"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(ri != null && C47Members(ri).SequenceEqual(C51SettleRow) && (int?)ri["steps"] >= 1 && (int?)ri["steps"] <= 120 && C47Members((JObject)rs["field"]).SequenceEqual(new[] { "ms", "cached" }),
            "DH2: cloth.resettle: per instance {part, renderer, steps, settled, ms, maxMove} and field {ms, cached}", Ctx.Short(c.LastText));
        c.Check(W1UndoCount(c) <= n0 + 1 && (W1UndoCount(c) == n0 || W1TopLabel(c) == StudioOps.Labels.ClothDrape), "DU1: a re-settle's end is one entry «Drape» (none when nothing moved)",
            (W1UndoCount(c) - n0) + " " + W1TopLabel(c));
        var last = (C52Ok(c, x, new { cmd = "cloth.inspect", key = k }, "DH2: cloth.inspect after the re-settle")["resettle"] as JObject)?["last"] as JObject;
        c.Check(last != null && (int?)last["steps"] == (int?)ri?["steps"], "DH2: cloth.inspect: resettle.last is the re-settle's", Ctx.Short(last?.ToString(Formatting.None)));
        var started = C52Ok(c, x, new { cmd = "cloth.resettle", key = k, steps = 60, wait = false, undo = false }, "DH2: cloth.resettle wait false");
        C52Order(c, started, "cloth.resettle", "DH2: cloth.resettle (wait false)", new[] { "started" });
        c.Check((int?)started["started"] == 1, "DH2: started 1", Ctx.Short(c.LastText));
        var fin = Stopwatch.StartNew();
        while (x.Cloth.Busy(k) != ClothBusy.None && fin.Elapsed.TotalSeconds < 60) { x.App.Frame(Dt); Thread.Sleep(1); }
        c.Check(x.Cloth.Busy(k) == ClothBusy.None, "DH5: the re-settle that did not wait ended (" + fin.Elapsed.TotalSeconds.ToString("F2") + " s of real time)");

        // a cancel with nothing running
        var none = C52Ok(c, x, new { cmd = "cloth.cancel", key = k, what = "session" }, "DH2: cloth.cancel with nothing running");
        C52Order(c, none, "cloth.cancel", "DH2: cloth.cancel");
        c.Check((int?)none["cancelled"] == 0, "DH2: cloth.cancel: 0 when nothing ran");
    }

    // ---------------------------------------------------------------- DH3 busy, DH4 cancels
    // The bridge runs one request at a time and a deferred one holds the queue until it answers (Dispatcher), so a request that has to meet a running drag or
    // field bake starts them through StudioOps (the drape tool's and the panel's way); the requests checked here go through the bridge.

    static void C52Busy(Ctx c, C52Fix x)
    {
        string k = x.Chara, part = x.Part;
        var key = x.TopKey;
        var front = C52Front(x, key);
        var path = Enumerable.Range(1, 256).Select(i => front + new Vector3(0, 0, 0.002f * i)).ToList();
        string block = C52Block(x);
        int n = W1UndoCount(c);
        try
        {
            var started = x.Ops.DrapeDrag(k, part, null, front, path, StudioOps.DrapeRadius, StudioOps.DrapeDragStrength, 120, true, new ExecuteOptions { Source = CommandSource.User });
            var run = started.Value as DrapeRun;
            if (!c.Check(started.Ok && run != null && !run.Done, "DH4: a long drag (256 points x 120 steps) runs, started through StudioOps", started.Code + " " + started.Message)) return;
            x.App.Frame(Dt);
            var ins = c.Call(new { cmd = "cloth.inspect", key = k });
            var s = ins["session"] as JObject;
            c.Check(s != null && C47Members(s).SequenceEqual(C52Session) && (string)s["mode"] == "drag" && (string)s["target"]?["renderer"] == x.Top && x.Cloth.Busy(k) == ClothBusy.Session,
                "DH2: cloth.inspect during a drag: its session {mode drag, target, steps, relaxing}", Ctx.Short(c.LastText));
            foreach (var req in new object[]
            {
                new { cmd = "cloth.freeze", key = k, part, all = true }, new { cmd = "cloth.masks", key = k, upper = "off" }, new { cmd = "cloth.weights", key = k, part },
                new { cmd = "cloth.flaps", key = k, part, op = "restore" }, new { cmd = "cloth.resettle", key = k, wait = false },
                new { cmd = "cloth.set", key = k, part, values = new { damping = 3 } }, new { cmd = "cloth.pin", key = k, part, at = C52Arr(front), radius = 0.1 },
            })
            {
                string cmd = (string)JObject.FromObject(req)["cmd"];
                var r = c.Fails(req, "busy", "DH3: " + cmd + " while a drag runs: busy");
                c.Check(((string)r["error"] ?? "").Contains(DrapeFindings.BusyTool), "DH3: " + cmd + ": the message names " + DrapeFindings.BusyTool, Ctx.Short(c.LastText));
            }
            var settle = c.Fails(new { cmd = "cloth.settle", key = k, steps = 10 }, "busy", "DH3: 7.1's cloth.settle while a drag runs: busy");
            c.Check(((string)settle["error"] ?? "").Contains(DrapeFindings.BusyTool), "DH3: cloth.settle: the message names " + DrapeFindings.BusyTool, Ctx.Short(c.LastText));
            c.Check(!run.Done, "DH3: Present: the drag still runs after the refusals", x.Cloth.SessionOf(k)?.Steps + " steps");
            var cancel = c.Ok(new { cmd = "cloth.cancel", key = k, what = "session" }, "DH4: cloth.cancel of the drag");
            x.App.Frame(Dt);
            c.Check((int?)cancel["cancelled"] == 1 && run.Done && run.ErrorCode == "unavailable" && (run.Error ?? "").StartsWith("cancelled", StringComparison.Ordinal),
                "DH4: cancelled 1; the drag's run ends unavailable \"cancelled: ...\"", (int?)cancel["cancelled"] + " " + run.ErrorCode + " " + run.Error);
            x.App.Runtime.ApplyNow();
            c.Check(W1UndoCount(c) == n && C52Block(x) == block && x.Cloth.Busy(k) == ClothBusy.None, "DH4: no entry, the block as before, nothing runs");
        }
        finally { if (x.Cloth.Busy(k) == ClothBusy.Session || x.Cloth.Busy(k) == ClothBusy.Relax) x.Cloth.CancelSession(k); }

        // a settle cancelled: its instances counted
        var st = c.Ok(new { cmd = "cloth.settle", key = k, steps = 4800, wait = false }, "DH4: a long settle");
        x.App.Frame(Dt);
        var sc = c.Ok(new { cmd = "cloth.cancel", key = k, what = "settle" }, "DH4: cloth.cancel of the settle");
        c.Check((int?)st["started"] == 1 && (int?)sc["cancelled"] == 1 && W1UndoCount(c) == n && x.Cloth.Busy(k) == ClothBusy.None, "DH4: the settle stopped (1 instance), no entry", Ctx.Short(c.LastText));

        // a field bake cancelled: the voxel the field has not got, requested through StudioOps
        var bake = x.Ops.ClothBake(k, 0.035f);
        var brun = bake.Value as ClothRun;
        if (!c.Check(bake.Ok && brun != null && !brun.Done, "DH4: a field bake at 0.035 runs (not cached)", bake.Code + " " + bake.Message + " " + brun?.Done)) return;
        var fc = c.Ok(new { cmd = "cloth.cancel", key = k, what = "field" }, "DH4: cloth.cancel of the field");
        var field = (c.Call(new { cmd = "cloth.inspect", key = k })["field"] as JObject);
        var sw = Stopwatch.StartNew();
        while (!brun.Done && sw.Elapsed.TotalSeconds < 60) { x.App.Frame(Dt); Thread.Sleep(1); }
        c.Check((int?)fc["cancelled"] == 1 && (string)field?["state"] == "cancelled" && brun.Done && brun.ErrorCode == "unavailable",
            "DH4: the bake stopped: the field reads cancelled at once, the bake's run ends unavailable (" + sw.Elapsed.TotalSeconds.ToString("F2") + " s of real time)",
            brun.ErrorCode + " " + brun.Error + " " + Ctx.Short(field?.ToString(Formatting.None)));
        var none = c.Ok(new { cmd = "cloth.cancel", key = k, what = "field" }, "DH4: cloth.cancel of the field again");
        c.Check((int?)none["cancelled"] == 0, "DH4: nothing bakes now: 0");
    }

    // ---------------------------------------------------------------- DH8: timed commands

    static void C52Timed(Ctx c, C52Fix x)
    {
        var pb = x.App.Runtime.GetPart<TimelinePlayback>();
        if (!c.Check(pb != null, "DH8: the playback")) return;
        string k = x.Chara;
        c.Ok(new
        {
            cmd = "timeline.build", duration = 1, tracks = new object[0], play = false,
            events = new object[]
            {
                new { t = 0.1, @do = (object)new { cmd = "cloth.freeze", key = k, part = x.Part, all = true } },
                new { t = 0.3, @do = (object)new { cmd = "cloth.masks", key = k, bra = "off" } },
                new { t = 0.5, @do = (object)new { cmd = "cloth.freeze", key = k, part = x.Part, all = false } },
            },
        }, "DH8: a Timeline with three timed drape commands");
        int entries = W1UndoCount(c);
        long fired = pb.EventsFired;
        bool frozen = false;
        c.Ok(new { cmd = "timeline.play" }, "DH8: play");
        int frames = 0;
        while (pb.Player.Time < 0.95 && frames < 400)
        {
            x.App.Frame(Dt);
            frames++;
            var e = x.Ops.ClothBlock(k).Parts.First(p => p.Part == x.Part && p.Renderer == x.Top);
            frozen |= e.Drape != null && ClothBlobs.TryReadDrape(x.App.Session.Model.File.Res.Get(e.Drape), out var d, out _) && d.FrozenCount > 0;
        }
        x.App.Frame(Dt);
        x.App.Frame(Dt);
        pb.CollectReplies();
        c.Check(pb.EventErrors == 0 && pb.EventsFired - fired >= 3, "DH8: the three fired, no error", (pb.EventsFired - fired) + " " + pb.LastEventError?.Message);
        c.Check(frozen && x.Ops.ClothBlock(k).Masks.Bra == "off", "DH8: Present: the garment was frozen and thawed, the bra's mask is off");
        c.Check(W1UndoCount(c) == entries, "DH8: timed commands leave the history alone", (W1UndoCount(c) - entries) + "");
        c.Ok(new { cmd = "timeline.stop" }, "DH8: stop");
        c.Ok(new { cmd = "timeline.clear", undo = false }, "(the Timeline goes)");
        c.Ok(new { cmd = "cloth.masks", key = k, bra = "game", undo = false }, "(the bra's mask back)");
    }

    // ---------------------------------------------------------------- DS8: a store row applied

    static void C52Store(Ctx c, C52Fix x)
    {
        string k = x.Chara, part = x.Part;
        c.Ok(new { cmd = "cloth.pin", key = k, part, at = new { key = k, bone = "cf_J_Spine03" }, radius = 0.2 }, "DS8: a pin to keep");
        var save = c.Ok(new { cmd = "cloth.def.save", key = k, part, name = "c52 top" }, "DS8: cloth.def.save");
        int no = (int?)save["no"] ?? 0;
        string saved = x.Ops.ClothBlock(k).Parts.First(e => e.Part == part && e.Renderer == x.Top).Def;
        c.Ok(new { cmd = "cloth.unpin", key = k, part }, "DS8: the pins go");
        var apply = C52Entry(c, x, new { cmd = "cloth.def.apply", key = k, part, no }, StudioOps.Labels.Cloth, "DU1, DS8: cloth.def.apply of the top's row");
        C52Order(c, apply, "cloth.def.apply", "DH2: cloth.def.apply");
        c.Check(apply.Value<bool?>("applied") == true && (string)apply["def"] == saved && saved != null, "DS8: applied, the definition saved (Present: row " + no + ")", Ctx.Short(c.LastText));
        var again = c.Ok(new { cmd = "cloth.def.apply", key = k, part, no }, "DS8: the same row again");
        c.Check(again.Value<bool?>("applied") == false, "DS8: the same row again: applied false (nothing to do)", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "cloth.use", key = k, part = x.BottomPart, renderer = x.Bottom }, "DS8: the bottom as cloth");
        C52Refused(c, new { cmd = "cloth.def.apply", key = k, part = x.BottomPart, renderer = x.Bottom, no }, "bad_args", ClothFindings.DefMismatch, "DS8: the top's row on the bottom");
        c.Ok(new { cmd = "cloth.use", key = k, part = x.BottomPart, on = false }, "(the bottom back)");
        c.Ok(new { cmd = "cloth.unpin", key = k, part }, "(the pins go)");
    }

    // ---------------------------------------------------------------- the panel's operations through StudioOps, DU4

    static void C52Ops(Ctx c, C52Fix x)
    {
        string k = x.Chara, part = x.Part;
        var ops = x.Ops;
        var user = new ExecuteOptions { Source = CommandSource.User };

        // «Make cloth» of the bottom: one entry «Cloth» with the use, the masks (coverage, the character has none) and avoidOthers; then «Inner flaps» when the field is ready
        int n = W1UndoCount(c);
        var make = ops.DrapeMakeCloth(k, x.BottomPart, x.Bottom, true, true, user);
        x.App.Runtime.ApplyNow();
        var block = ops.ClothBlock(k);
        var be = block.Parts.FirstOrDefault(e => e.Part == x.BottomPart && e.Renderer == x.Bottom);
        var mr = make.Value as DrapeMakeResult;
        // the newest entries, newest first: «Cloth», or «Inner flaps» then «Cloth» when the field of the pose was there already (the removal ran at once)
        var newest = ((c.Call(new { cmd = "history" })["undo"] as JArray)?.Select(t => (string)t) ?? Enumerable.Empty<string>()).Take(Math.Max(0, W1UndoCount(c) - n)).ToList();
        bool clothFirst = newest.Count >= 1 && newest.Last() == StudioOps.Labels.Cloth && (newest.Count == 1 || (newest.Count == 2 && newest[0] == StudioOps.Labels.ClothFlaps));
        c.Check(make.Ok && clothFirst && be != null && block.Masks.Upper == ClothMaskSet.Coverage && block.Masks.Lower == ClothMaskSet.Coverage
            && block.Masks.Bra == ClothMaskSet.Coverage && be.Values.Has(ClothValues.AvoidOthers) && mr != null && mr.Used.Count == 1,
            "DF4: «Make cloth»: one entry «Cloth» with the use, the masks all coverage (Present: the member) and avoidOthers", make.Code + " " + make.Message + " entries (newest first) " + string.Join(", ", newest));
        var fl = mr?.Flaps.FirstOrDefault();
        var sw = Stopwatch.StartNew();
        while (fl != null && !fl.Done && sw.Elapsed.TotalSeconds < 120) { x.App.Frame(Dt); Thread.Sleep(1); }
        c.Check(fl != null && fl.Done && fl.Result != null && fl.Result.Ok, "DF4: the flap removal ran when the field was ready (" + sw.Elapsed.TotalSeconds.ToString("F2") + " s): "
            + ((fl?.Result?.Value as DrapeFlapsResult)?.Removed ?? -1) + " removed", fl?.Result?.Code + " " + fl?.Result?.Message);
        int afterMake = W1UndoCount(c);
        c.Check(afterMake == n + 1 || (afterMake == n + 2 && W1TopLabel(c) == StudioOps.Labels.ClothFlaps), "DF4: then one entry «Inner flaps» (none when no face was removed)", (afterMake - n) + " " + W1TopLabel(c));
        c.Ok(new { cmd = "cloth.use", key = k, part = x.BottomPart, on = false, undo = false }, "(the bottom back)");
        c.Ok(new { cmd = "cloth.masks", key = k, upper = "game", lower = "game", bra = "game", undo = false }, "(the masks back)");

        // buttons
        C52Entry(c, x, null, StudioOps.Labels.ClothButton, "DU1: a button by the Button mode", false, () => ops.DrapeButtonAdd(k, part, x.Top, 10, 20, false, user));
        var def = ClothEdits.DefinitionOf(ops.ClothBlock(k).Parts.First(e => e.Part == part && e.Renderer == x.Top), x.App.Session.Model.File.Res, out _);
        c.Check(def != null && def.Seams.Any(s => s.A == 10 && s.B == 20 && s.Kind == ClothSeam.KindButton), "DU1: the button is in the definition (kind button)");
        C52Entry(c, x, null, StudioOps.Labels.ClothButton, "DU1: the button removed by a right press", false, () => ops.DrapeButtonRemove(k, part, x.Top, 20, 10, user));
        var mend = ops.DrapeMendAll(k, part, x.Top, user);
        c.Check(mend.Status == CommandStatus.NoOp, "DU1: «Mend all» with nothing broken: nothing to do", mend.Code + " " + mend.Message);

        // double-sided, layers
        C52Entry(c, x, null, StudioOps.Labels.ClothDoubleSided, "DU1: «Double-sided» on", false, () => ops.DrapeDoubleSided(k, part, x.Top, true, user));
        c.Ok(new { cmd = "cloth.set", key = k, part, values = new Dictionary<string, object> { [ClothValues.DoubleSided] = null }, undo = false }, "(double-sided back)");
        C52Entry(c, x, null, StudioOps.Labels.Cloth, "DU1: the Layers list", false, () => ops.DrapeLayers(k, new[] { x.TopKey }, user));
        c.Ok(new { cmd = "cloth.set", key = k, part, values = new Dictionary<string, object> { [ClothValues.Layer] = null }, undo = false }, "(the layer back)");

        // the tool's press, move and release (an interactive drag through StudioOps)
        var key = x.TopKey;
        var front = C52Front(x, key);
        var ready = Stopwatch.StartNew();
        while (x.Cloth.DrapeField(k, true).State != "ready" && ready.Elapsed.TotalSeconds < 60)
        {
            if (x.Cloth.DrapeField(k).State != "baking") ops.ClothBake(k);
            x.App.Frame(Dt);
            Thread.Sleep(1);
        }
        c.Check(x.Cloth.DrapeField(k, true).State == "ready", "DU1: the tool presses with the field ready for the pose now (" + ready.Elapsed.TotalSeconds.ToString("F2") + " s)");
        n = W1UndoCount(c);
        string before = C52Block(x);
        var press = ops.DrapePress(k, key, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, At = front }, user);
        bool moved = press.Ok;
        for (int i = 1; i <= 10 && moved; i++)
        {
            moved &= ops.DrapeMove(k, front + new Vector3(0, 0, 0.03f * i));
            x.App.Frame(Dt);
        }
        bool released = moved && ops.DrapeRelease(k, false);
        x.App.Frame(Dt);
        x.App.Runtime.ApplyNow();
        c.Check(press.Ok && moved && released && W1UndoCount(c) == n + 1 && W1TopLabel(c) == StudioOps.Labels.ClothDrag && C52Block(x) != before && x.Cloth.Busy(k) == ClothBusy.None,
            "DU1: the tool's press, ten moves and a release without the relax: one entry «Drag»", press.Code + " " + press.Message + " " + (W1UndoCount(c) - n) + " " + W1TopLabel(c));
        c.Ok(new { cmd = "undo" }, "(the tool's drag undone)");

        // DU4: values of the new names dragged in the panel merge into one entry
        foreach (var (name, a, b) in new[] { (ClothValues.Shrink, 0.05, 0.06), (ClothValues.ShrinkMoved, 0.03, 0.04), (ClothValues.Compression, 0.8, 0.7), (ClothValues.WeightReach, 0.4, 0.5) })
        {
            int m = W1UndoCount(c);
            var o = new ExecuteOptions { Source = CommandSource.User, MergeKey = "c52." + name };
            var r1 = ops.ClothSet(k, part, x.Top, new JObject { [name] = a }, StudioOps.ClothScopePart, o);
            var r2 = ops.ClothSet(k, part, x.Top, new JObject { [name] = b }, StudioOps.ClothScopePart, o);
            var e = ops.ClothBlock(k).Parts.First(p => p.Part == part && p.Renderer == x.Top);
            c.Check(r1.Ok && r2.Ok && W1UndoCount(c) == m + 1 && W1TopLabel(c) == StudioOps.Labels.Cloth && e.Values.Has(name), "DU4: " + name + " dragged twice: one entry «Cloth»",
                (W1UndoCount(c) - m) + " " + W1TopLabel(c));
            c.Ok(new { cmd = "undo" }, "DU4: one undo takes " + name + " back");
            c.Check(!ops.ClothBlock(k).Parts.First(p => p.Part == part && p.Renderer == x.Top).Values.Has(name), "DU4: " + name + " back at its default");
        }
    }

    // ---------------------------------------------------------------- DH6: every command with no graphics device

    // cloth.resettle's field (the lead's ruling after DrapeCheck.player 20261110-1739's DW6, which read {ms 0, cached false} for every re-settle): after a pose change
    // the re-settle bakes the field of the new pose (cached false, ms > 0); a second re-settle at the same pose takes it from the cache (cached true). Last in C52 (its
    // pose change and re-settles would change what the checks after it read); the look and the physics off for the two (the look moves the pose digest over frames)
    static void C52ResettleField(Ctx c, C52Fix x)
    {
        string k = x.Chara;
        c.Ok(new { cmd = "chara.motion", key = k, physics = false, look = false, undo = false }, "(physics and look off for the field's two re-settles)");
        c.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0.37f, speed = 0f, undo = false }, "(a pose change: the idle row at t 0.37)");
        x.App.Runtime.ApplyNow();
        var f1 = C52Wait(c, x, new { cmd = "cloth.resettle", key = k, parts = new[] { x.Part }, steps = 60, undo = false }, "DH2: cloth.resettle after a pose change");
        var f2 = C52Wait(c, x, new { cmd = "cloth.resettle", key = k, parts = new[] { x.Part }, steps = 60, undo = false }, "DH2: cloth.resettle again at the same pose");
        double ms1 = (double?)f1["field"]?["ms"] ?? -1, ms2 = (double?)f2["field"]?["ms"] ?? -1;
        bool? cached1 = (bool?)f1["field"]?["cached"], cached2 = (bool?)f2["field"]?["cached"];
        c.Check(cached1 == false && ms1 > 0 && cached2 == true, "DH2: cloth.resettle's field: after a pose change cached false with ms > 0, again at the same pose cached true",
            "after the pose change: cached " + cached1 + ", ms " + ms1.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "; again: cached " + cached2 + ", ms " +
            ms2.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
    }

    static void C52Headless(Ctx c, C52Fix x)
    {
        var missing = C52Names.Where(n => !x.Answered.Contains(n)).ToList();
        c.Check(missing.Count == 0, "DH6: every one of the 10 answered ok in this run (graphics device " + SystemInfo.graphicsDeviceType + "; Present: " + C52Names.Count(x.Answered.Contains) + " answered)",
            string.Join(", ", missing));
    }
}
