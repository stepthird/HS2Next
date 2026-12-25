// C51: the commands of cloth and hair physics and the cloth services of plugins (Phase 7.1 package C) in an edit-mode test host,
// headless: the clothed SFW target BR-Chan with her top as cloth, the fallback item, the host's own garment store (Spike/out/bridge/userdata/garments, emptied before
// and after). EH1 the 19 names, groups, Since 1.4.0, experimental, flags, the help texts; EH2 arguments, defaults, replies and their order, one entry per operation
// with its label, undo and redo; EH3 the errors; EH4 a settle that does not wait and cloth.status while it runs; EH5 timed commands of a Timeline leave the history
// alone; EH6 the store; EH7 hair physics on BR-Chan's back hair; EH8 every command answered with no graphics device (counted). EY2, EY3 and EC11 through the test
// plugin stp3.test.clothprobe, built with dotnet against the Api and loaded by the real plugin host: a sphere that follows a node moves a settled garment, dispose
// and unload take it off, the read of instances and positions and the settle events against cloth.status. Every check that compares no difference prints what
// shows the compared thing is there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    const string ClothProbeGuid = "stp3.test.clothprobe";
    static readonly string[] C51Cloth =
    {
        "cloth.parts", "cloth.use", "cloth.status", "cloth.set", "cloth.settle", "cloth.reset", "cloth.pin", "cloth.unpin", "cloth.grab", "cloth.release", "cloth.seam",
        "cloth.bake", "cloth.obstacle", "cloth.def.save", "cloth.def.list", "cloth.def.delete",
    };
    static readonly string[] C51Hair = { "hair.use", "hair.status", "hair.set" };
    static readonly string[] C51Reads = { "cloth.parts", "cloth.status", "cloth.def.list", "hair.status" };
    static readonly string[] C51Defers = { "cloth.bake", "cloth.settle" };
    /// <summary>Commands, experimental ones and parity names of the registry with this phase's commands in.</summary>
    const int C51Total = 313, C51Experimental = 155, C51Parity = 111;
    const int C51Steps = 120;
    /// <summary>BR-Chan's top as the rest of 7.1 takes it (Step 0's Z5 garment): the piece t of the top in the state on.</summary>
    const string C51TopRenderer = "o_top_h2main_2_t_a";

    /// <summary>The name and the default of each argument, in order (the spec's table; cloth.seam's renderer added by the lead's ruling).</summary>
    static readonly Dictionary<string, (string name, object value)[]> C51Args = new Dictionary<string, (string, object)[]>
    {
        ["cloth.parts"] = new (string, object)[] { ("key", null) },
        ["cloth.use"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("on", true), ("mode", "still"), ("settle", false) },
        ["cloth.status"] = new (string, object)[] { ("key", null), ("part", null) },
        ["cloth.set"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("values", null), ("scope", "part") },
        ["cloth.settle"] = new (string, object)[] { ("key", null), ("parts", null), ("steps", null), ("wait", true) },
        ["cloth.reset"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null) },
        ["cloth.pin"] = new (string, object)[] { ("key", null), ("part", null), ("at", null), ("radius", null), ("renderer", null) },
        ["cloth.unpin"] = new (string, object)[] { ("key", null), ("part", null), ("at", null), ("radius", 0.05f), ("renderer", null) },
        ["cloth.grab"] = new (string, object)[] { ("key", null), ("part", null), ("at", null), ("to", null), ("radius", 0.05f), ("compliance", null), ("renderer", null) },
        ["cloth.release"] = new (string, object)[] { ("key", null), ("part", null), ("grab", null) },
        ["cloth.seam"] = new (string, object)[] { ("key", null), ("part", null), ("a", null), ("b", null), ("break", 1.5f), ("kind", "seam"), ("op", null), ("renderer", null) },
        ["cloth.bake"] = new (string, object)[] { ("key", null), ("voxel", null) },
        ["cloth.obstacle"] = new (string, object)[] { ("key", null), ("on", null), ("shape", "box") },
        ["cloth.def.save"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("name", null) },
        ["cloth.def.list"] = new (string, object)[] { ("ref", null) },
        ["cloth.def.delete"] = new (string, object)[] { ("no", null) },
        ["hair.use"] = new (string, object)[] { ("key", null), ("part", null), ("parts", null), ("on", true) },   // (7.4) parts
        ["hair.status"] = new (string, object)[] { ("key", null), ("part", null) },   // (7.4) part
        ["hair.set"] = new (string, object)[] { ("key", null), ("part", null), ("values", null) },
    };

    /// <summary>The reply members of each command, in order.</summary>
    static readonly Dictionary<string, string[]> C51Returns = new Dictionary<string, string[]>
    {
        ["cloth.parts"] = new[] { "parts" },
        ["cloth.use"] = new[] { "instances" },
        ["cloth.status"] = new[] { "burst", "rows", "chains", "sharedChainBones" },   // (7.4) sharedChainBones
        ["cloth.set"] = new[] { "changed" },
        ["cloth.settle"] = new[] { "instances", "started" },
        ["cloth.reset"] = new[] { "reset" },
        ["cloth.pin"] = new[] { "pinned" },
        ["cloth.unpin"] = new[] { "unpinned" },
        ["cloth.grab"] = new[] { "grab" },
        ["cloth.release"] = new[] { "released" },
        ["cloth.seam"] = new[] { "seams", "broken" },
        ["cloth.bake"] = new[] { "ms", "nodes", "bytes", "cached" },
        ["cloth.obstacle"] = new[] { "obstacles" },
        ["cloth.def.save"] = new[] { "no" },
        ["cloth.def.list"] = new[] { "rows" },
        ["cloth.def.delete"] = new[] { "deleted" },
        ["hair.use"] = new[] { "chains", "particles", "neighbours", "findings", "parts" },   // (7.4)
        ["hair.status"] = new[] { "rows", "wind" },   // (7.4)
        ["hair.set"] = new[] { "changed" },
    };
    static readonly string[] C51Required =
    {
        "cloth.parts:key", "cloth.use:key", "cloth.use:part", "cloth.set:values", "cloth.settle:key", "cloth.reset:key", "cloth.reset:part", "cloth.pin:key", "cloth.pin:part",
        "cloth.pin:at", "cloth.pin:radius", "cloth.unpin:key", "cloth.unpin:part", "cloth.grab:key", "cloth.grab:part", "cloth.grab:at", "cloth.grab:to", "cloth.release:key",
        "cloth.seam:key", "cloth.seam:part", "cloth.seam:a", "cloth.seam:b", "cloth.seam:op", "cloth.bake:key", "cloth.obstacle:key", "cloth.obstacle:on", "cloth.def.save:key",
        "cloth.def.save:part", "cloth.def.delete:no", "hair.use:key", "hair.set:key", "hair.set:part", "hair.set:values",   // (7.4) hair.use takes part or parts
    };
    static readonly string[] C51PartRow = { "part", "renderer", "ref", "category", "vertices", "readable", "chains", "instance" };
    static readonly string[] C51UseRow = { "part", "renderer", "particles", "constraints", "def" };
    static readonly string[] C51StatusRow = { "key", "part", "renderer", "mode", "particles", "constraints", "broken", "grabs", "settled", "settling", "lastSettle", "field", "layer", "missing", "findings" };
    static readonly string[] C51ChainRow = { "key", "part", "chains", "particles", "active" };
    /// <summary>(7.4) hair.status's row.</summary>
    static readonly string[] C51HairRow = { "key", "part", "ref", "chains", "particles", "active", "missing", "body", "garments", "insideGarment", "neighbours", "lastCarry", "carries", "values", "findings" };
    static readonly string[] C51SettleRow = { "part", "renderer", "steps", "settled", "ms", "maxMove" };
    static readonly string[] C51Constraints = { "stretch", "bend", "longRange", "seams", "islands" };
    static readonly string[] C51ListRow = { "no", "key", "name", "created" };

    sealed class C51Fix
    {
        public AppCore App;
        public string Chara, Item, Folder, Renderer;
        public string Part = "clothes:top";
        public readonly HashSet<string> Answered = new HashSet<string>(StringComparer.Ordinal);
        public ClothPart Cloth => App.Runtime.GetPart<ClothPart>();
        public StudioOps Ops => StudioOps.For(App.Runtime);
    }

    static string C51StoreDir(Ctx c) => Path.Combine(c.UserDataDir, GarmentStore.FolderName);

    static void C51ClearStore(Ctx c)
    {
        string d = C51StoreDir(c);
        if (Directory.Exists(d)) Directory.Delete(d, true);
    }

    static void C51(Ctx c)
    {
        c.Info("C51: graphics device " + SystemInfo.graphicsDeviceType + ", Burst for cloth " + ClothPart.BurstEnabled);
        C51ClearStore(c);
        try
        {
            C51Registration(c);
            var app = c.Host();
            var x = new C51Fix { App = app };
            x.Chara = C30Load(c, c.FemaleRel, "female", "EH: BR-Chan");
            x.Item = W1AddItem(c, "EH: the fallback item");
            x.Folder = app.Session.AddFolder().NewIds[0];
            app.Runtime.ApplyNow();
            if (!c.Check(x.Chara != null && x.Item != null && x.Folder != null, "EH: the fixture (a character, an item, a folder)")) return;
            if (!C51Parts(c, x)) return;
            C51Replies(c, x);
            C51Errors(c, x);
            C51Settling(c, x);
            C51Timed(c, x);
            C51Store(c, x);
            C51HairChains(c, x);
            C51Headless(c, x);
            c.Dispose(app);
            C51Plugin(c);
        }
        finally { C51ClearStore(c); }
    }

    static List<string> C51Members(JObject r) => C47Members(r);

    static bool C51Order(Ctx c, JObject r, string cmd, string what)
    {
        var got = C51Members(r);
        return c.Check(got.SequenceEqual(C51Returns[cmd]), what + ": the reply's members in the order of the spec", string.Join(", ", got));
    }

    static JObject C51Ok(Ctx c, C51Fix x, object req, string what)
    {
        var r = c.Ok(req, what);
        if (r.Value<bool?>("ok") == true) x.Answered.Add((string)r["cmd"] ?? JObject.FromObject(req).Value<string>("cmd"));
        return r;
    }

    /// <summary>
    /// A request that may answer later (cloth.settle with wait, cloth.bake): executed, then frames pumped with a 1 ms sleep each until the reply or
    /// <paramref name="seconds"/> of real time - an edit-mode host's frame costs microseconds, while the body field's jobs need real time. The real time is printed.
    /// </summary>
    static JObject C51Wait(Ctx c, C51Fix x, object req, string what, double seconds = 120)
    {
        string json = JsonConvert.SerializeObject(req);
        var t = x.App.Bridge.Execute(json);
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed.TotalSeconds < seconds)
        {
            x.App.Frame(Dt);
            Thread.Sleep(1);
        }
        string text = t.IsCompleted && !t.IsFaulted ? t.Result : "{\"ok\":false,\"code\":\"timeout\",\"error\":\"no reply within " + seconds + " s\"}";
        var r = JObject.Parse(text);
        c.Check(r.Value<bool?>("ok") == true, what + " (answered in " + sw.Elapsed.TotalSeconds.ToString("F2") + " s of real time)", r.Value<bool?>("ok") == true ? "" : Ctx.Short(text));
        if (r.Value<bool?>("ok") == true) x.Answered.Add((string)r["cmd"] ?? JObject.Parse(json).Value<string>("cmd"));
        return r;
    }

    static string C51BlockJson(C51Fix x, string key) => x.Ops.ClothBlock(key)?.ToJson();
    static string C51WorldJson(C51Fix x) => x.Ops.ClothWorldBlock?.ToJson() ?? "";

    // one entry with its label; undo gives both blocks back to the byte, redo again
    static JObject C51Entry(Ctx c, C51Fix x, object req, string label, string what)
    {
        int n = W1UndoCount(c);
        string block = C51BlockJson(x, x.Chara), world = C51WorldJson(x);
        var r = C51Ok(c, x, req, what);
        c.Check(W1UndoCount(c) == n + 1 && W1TopLabel(c) == label, what + ": one entry «" + label + "»", (W1UndoCount(c) - n) + " " + W1TopLabel(c));
        string done = C51BlockJson(x, x.Chara), doneWorld = C51WorldJson(x);
        c.Check(done != block || doneWorld != world, what + ": a block changed", Ctx.Short(done));
        c.Ok(new { cmd = "undo" }, what + ": undo");
        c.Check(C51BlockJson(x, x.Chara) == block && C51WorldJson(x) == world, what + ": undo gives the blocks back to the byte");
        c.Ok(new { cmd = "redo" }, what + ": redo");
        c.Check(C51BlockJson(x, x.Chara) == done && C51WorldJson(x) == doneWorld, what + ": redo gives the blocks again to the byte");
        return r;
    }

    // a refusal: the code, no entry, the document as it was
    static void C51Refused(Ctx c, object req, string code, string word, string what)
    {
        string sha = W1DocSha(c);
        int n = W1UndoCount(c);
        var r = c.Fails(req, code, what);
        if (word != null) c.Check(((string)r["error"] ?? "").Contains(word), what + ": the message names " + word, Ctx.Short(c.LastText));
        c.Check(W1UndoCount(c) == n && W1DocSha(c) == sha, what + ": nothing stored, no entry");
    }

    static ClothGarmentKey C51Key(C51Fix x) => x.Ops.ClothBlock(x.Chara).Parts.First(e => e.Part == x.Part && e.Renderer == x.Renderer).Key;

    static Vector3[] C51Positions(C51Fix x)
    {
        var key = C51Key(x);
        int n = x.Cloth.Instance(x.Chara, key)?.Particles ?? 0;
        var p = new Vector3[n];
        int got = x.Cloth.ReadPositions(x.Chara, key, p);
        return got == n ? p : p.Take(got).ToArray();
    }

    static double C51MaxMove(Vector3[] a, Vector3[] b)
    {
        if (a.Length != b.Length) return double.PositiveInfinity;
        double m = 0;
        for (int i = 0; i < a.Length; i++) m = Math.Max(m, (a[i] - b[i]).magnitude);
        return m;
    }

    static bool C51Same(Vector3[] a, Vector3[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (BitConverter.SingleToInt32Bits(a[i].x) != BitConverter.SingleToInt32Bits(b[i].x) || BitConverter.SingleToInt32Bits(a[i].y) != BitConverter.SingleToInt32Bits(b[i].y)
                || BitConverter.SingleToInt32Bits(a[i].z) != BitConverter.SingleToInt32Bits(b[i].z)) return false;
        return true;
    }

    // ---------------------------------------------------------------- EH1, EH2: registration

    static void C51Registration(Ctx c)
    {
        var app = c.Host();
        var reg = app.BridgeServices.Commands;
        var all71 = CoreCommands.Phase71Names.ToList();
        c.Check(all71.SequenceEqual(C51Cloth.Concat(C51Hair).Concat(C55Names)), "EH1: Phase71Names = the 19 commands of the spec, in order, then 7.4's 5 (C55)", string.Join(", ", all71));
        var names = C51Cloth.Concat(C51Hair).ToList();   // the 19 of 7.1 (7.4's 5 are C55's)
        c.Check(names.All(CoreCommands.AllNames.Contains) && names.All(n => !CoreCommands.ParityNames.Contains(n)), "EH1: all in CoreCommands.AllNames, none a parity name");
        var groups = CoreCommands.Groups.ToList();
        c.Check(groups.Contains("cloth") && groups.Contains("hair") && groups.IndexOf("hair") == groups.IndexOf("cloth") + 1 && CkGroups.Contains("cloth") && CkGroups.Contains("hair"),
            "EH1: the groups cloth and hair follow each other in CoreCommands.Groups and are convention groups", string.Join(", ", groups));
        var bad = new List<string>();
        foreach (var n in names)
        {
            var s = reg.Find(n);
            if (s == null) { bad.Add(n + ": not registered"); continue; }
            bool read = C51Reads.Contains(n);
            string group = n.Substring(0, n.IndexOf('.'));
            if (s.Owner != BridgeOwners.Core) bad.Add(n + ": owner " + s.Owner);
            if (s.Group != group) bad.Add(n + ": group " + s.Group);
            if (s.Since != "1.4.0") bad.Add(n + ": since " + s.Since);
            if ((s.Flags & CommandFlags.Experimental) == 0) bad.Add(n + ": not experimental");
            if (((s.Flags & CommandFlags.ReadOnly) != 0) != read) bad.Add(n + ": read flag");
            if (((s.Flags & CommandFlags.Mutates) != 0) == read) bad.Add(n + ": mutates flag");
            if (((s.Flags & CommandFlags.Defers) != 0) != C51Defers.Contains(n)) bad.Add(n + ": defers flag");
            if (string.IsNullOrEmpty(s.Summary) || !s.Summary.EndsWith(".", StringComparison.Ordinal)) bad.Add(n + ": summary");
            if (s.Args.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": an argument without a doc");
            if (s.Returns.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": a reply member without a doc");
            if (s.Examples.Count == 0 || s.Examples.Any(e => (string)JObject.Parse(e)["cmd"] != n)) bad.Add(n + ": example");
            if (s.Aliases.Count > 0) bad.Add(n + ": an alias");
            if (s.Name != n) bad.Add(n + ": found as " + s.Name);
        }
        c.Check(bad.Count == 0, "EH1: owner core, groups cloth and hair, Since 1.4.0, experimental, read and write flags, defers on cloth.bake and cloth.settle, a summary, argument and reply docs, an example, no alias", string.Join("; ", bad));
        var timeouts = C51Defers.Select(n => reg.Find(n)?.DefaultTimeoutSec ?? 0).ToList();
        c.Check(timeouts.All(t => t == 180), "EH1: cloth.settle and cloth.bake wait up to 180 s", string.Join(", ", timeouts));
        foreach (var kv in C51Args)
        {
            var got = reg.Find(kv.Key)?.Args.ToList() ?? new List<FieldSpec>();
            c.Check(got.Select(a => a.Name).SequenceEqual(kv.Value.Select(a => a.name)), "EH2: " + kv.Key + ": the arguments of the spec, in order", string.Join(", ", got.Select(a => a.Name)));
            string defaults = JsonConvert.SerializeObject(got.Select(a => a.Default)), want = JsonConvert.SerializeObject(kv.Value.Select(a => a.value));
            c.Check(defaults == want, "EH2: " + kv.Key + ": the defaults of the spec", defaults);
        }
        foreach (var kv in C51Returns)
        {
            var got = reg.Find(kv.Key)?.Returns.Select(a => a.Name).ToList() ?? new List<string>();
            c.Check(got.SequenceEqual(kv.Value), "EH2: " + kv.Key + ": the reply's members of the spec, in order", string.Join(", ", got));
        }
        var required = names.SelectMany(n => reg.Find(n).Args.Where(a => a.Required).Select(a => n + ":" + a.Name)).ToList();
        c.Check(required.SequenceEqual(C51Required), "EH2: the required arguments", string.Join(", ", required));
        var live = reg.Specs.Where(s => s.Owner == BridgeOwners.Core || s.Owner == BridgeOwners.Bridge).ToList();
        int exp = live.Count(s => (s.Flags & CommandFlags.Experimental) != 0);
        c.Check(live.Count == C51Total && exp == C51Experimental && CoreCommands.ParityNames.Count == C51Parity,
            "EH1: " + C51Total + " commands, " + C51Experimental + " experimental, " + C51Parity + " parity", live.Count + " / " + exp + " / " + CoreCommands.ParityNames.Count);
        foreach (var n in names)
        {
            var h = c.Call(app, new { cmd = "help", name = n });
            c.Check(h.Value<bool?>("ok") == true && (string)h["command"]?["name"] == n, "EH1: help describes " + n, Ctx.Short(c.LastText));
        }
        // the group cloth also lists the 10 commands of Phase 7.2 (CoreCommands.Phase72Names, the lead's ruling 11:3x), the 10 of Phase 7.3 (Phase73Names) and the 4 of Phase 7.3a (Phase73aNames); the 16 of 7.1 stay named one by one
        foreach (var (g, want, more) in new[] { ("cloth", C51Cloth, CoreCommands.Phase72Names.Concat(CoreCommands.Phase73Names).Concat(CoreCommands.Phase73aNames).ToArray()), ("hair", C51Hair, C55Names) })
        {
            var hg = c.Call(app, new { cmd = "help", group = g });
            var listed = (hg["commands"] as JArray)?.OfType<JObject>().Select(o => (string)o["name"]).ToList() ?? new List<string>();
            c.Check(want.All(listed.Contains) && more.All(listed.Contains) && listed.Count == want.Length + more.Length,
                "EH1: help {group: " + g + "} lists its " + want.Length + " commands" + (more.Length > 0 ? " and the " + more.Length + (g == "hair" ? " of Phase 7.4" : " of Phases 7.2, 7.3 and 7.3a") : ""), string.Join(", ", listed));
        }
        c.Dispose(app);

        // the history labels: the operations', the UI's mirror and the strings in three languages (block #U71)
        var tb = HS2Next.UI.Core.L10nTable.Parse(File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, "Assets", "HS2Next", "Resources", "UI", "L10n", "strings.tsv")));
        var labels = new[]
        {
            ("history.cloth.edit", StudioOps.Labels.Cloth, HS2Next.UI.Core.OpLabels.Cloth, ClothEditCommand.LabelCloth, "布の物理", "布料物理"),
            ("history.cloth.drape", StudioOps.Labels.ClothDrape, HS2Next.UI.Core.OpLabels.ClothDrape, ClothEditCommand.LabelDrape, "着付け", "着装"),
            ("history.hair.physics", StudioOps.Labels.HairPhysics, HS2Next.UI.Core.OpLabels.HairPhysics, ClothEditCommand.LabelHair, "髪の物理", "头发物理"),
        };
        foreach (var (key, op, ui, cmd, ja, zh) in labels)
            c.Check(op == ui && op == cmd && StudioOps.Labels.All.Contains(op) && HS2Next.UI.Core.OpLabels.All.Contains(op) && tb.Cell(key, "en") == op && tb.Cell(key, "ja") == ja && tb.Cell(key, "zh-Hans") == zh
                && tb.Unreviewed(key, "zh-Hans"), "EH1: «" + op + "»: the operations', the UI's and the edit command's label, " + key + " in en, ja and zh-Hans (zh awaits its review)",
                tb.Cell(key, "en") + " / " + tb.Cell(key, "ja") + " / " + tb.Cell(key, "zh-Hans"));
        c.Check(tb.Problems.Count == 0, "EH1: strings.tsv parses without a problem", string.Join("; ", tb.Problems.Take(5)));
    }

    // ---------------------------------------------------------------- the worn parts

    static bool C51Parts(Ctx c, C51Fix x)
    {
        var parts = C51Ok(c, x, new { cmd = "cloth.parts", key = x.Chara }, "EH2: cloth.parts of BR-Chan");
        C51Order(c, parts, "cloth.parts", "EH2: cloth.parts");
        var rows = (parts["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        c.Check(rows.Count >= 2 && rows.All(p => C51Members(p).SequenceEqual(C51PartRow)), "EH2: cloth.parts: Present: " + rows.Count + " rows, each " + string.Join(", ", C51PartRow), Ctx.Short(c.LastText));
        var top = rows.FirstOrDefault(p => (string)p["part"] == x.Part && (string)p["renderer"] == C51TopRenderer);
        if (!c.Check(top != null && top.Value<bool?>("readable") == true, "EH2: cloth.parts: BR-Chan's top renderer " + C51TopRenderer + " is worn and readable", Ctx.Short(c.LastText))) return false;
        x.Renderer = (string)top["renderer"];
        c.Check((int?)top["vertices"] > 0 && ((string)top["ref"] ?? "").Contains("#") && top["instance"]?.Type == JTokenType.Null, "EH2: cloth.parts: the top's key (vertices, ref) and no instance yet",
            Ctx.Short(top.ToString(Formatting.None)));
        c.Info("C51: the top is " + x.Renderer + " (" + (int?)top["vertices"] + " vertices); parts " + string.Join(", ", rows.Select(p => (string)p["part"] + "/" + (string)p["renderer"] + " chains " + (int?)p["chains"])));
        return true;
    }

    // ---------------------------------------------------------------- EH2: replies, one entry each

    static void C51Replies(Ctx c, C51Fix x)
    {
        string k = x.Chara, part = x.Part, ren = x.Renderer;
        var st = C51Ok(c, x, new { cmd = "cloth.status", key = k }, "EH2: cloth.status before");
        C51Order(c, st, "cloth.status", "EH2: cloth.status");
        c.Check((st["rows"] as JArray)?.Count == 0 && (st["chains"] as JArray)?.Count == 0 && st["burst"]?.Type == JTokenType.Boolean, "EH2: cloth.status: no rows before cloth.use", Ctx.Short(c.LastText));
        var none = C51Ok(c, x, new { cmd = "cloth.status" }, "EH2: cloth.status of every character");
        c.Check((none["rows"] as JArray)?.Count == 0, "EH2: cloth.status with no key: no character with cloth yet");

        var use = C51Entry(c, x, new { cmd = "cloth.use", key = k, part, renderer = ren }, StudioOps.Labels.Cloth, "EH2: cloth.use of the top");
        C51Order(c, use, "cloth.use", "EH2: cloth.use");
        var inst = (use["instances"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        c.Check(inst.Count == 1 && C51Members(inst[0]).SequenceEqual(C51UseRow) && (string)inst[0]["part"] == part && (string)inst[0]["renderer"] == ren && (string)inst[0]["def"] == "default"
            && (int?)inst[0]["particles"] > 0 && C51Members((JObject)inst[0]["constraints"]).SequenceEqual(C51Constraints), "EH2: cloth.use: Present: one instance of " + (int?)inst.FirstOrDefault()?["particles"] + " particles, its constraints, def default",
            Ctx.Short(c.LastText));
        c.Info("C51: " + ren + " is cloth with " + (int?)inst.FirstOrDefault()?["particles"] + " particles");

        st = C51Ok(c, x, new { cmd = "cloth.status", key = k }, "EH2: cloth.status with the top");
        var row = (st["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(row != null && C51Members(row).SequenceEqual(C51StatusRow) && (string)row["mode"] == "still" && row.Value<bool?>("missing") == false && (int?)row["particles"] == (int?)inst.FirstOrDefault()?["particles"]
            && C51Members((JObject)row["field"]).SequenceEqual(new[] { "state", "voxel", "ms", "bytes" }), "EH2: cloth.status: the row's members, still, worn, its particles", Ctx.Short(row?.ToString(Formatting.None)));
        var every = C51Ok(c, x, new { cmd = "cloth.status" }, "EH2: cloth.status of every character");
        c.Check((every["rows"] as JArray)?.Count == 1, "EH2: cloth.status with no key: BR-Chan's row");

        // values
        var set = C51Entry(c, x, new { cmd = "cloth.set", key = k, part, values = new { maxDistance = 0.8, thickness = 0.01 } }, StudioOps.Labels.Cloth, "EH2: cloth.set maxDistance");
        C51Order(c, set, "cloth.set", "EH2: cloth.set");
        c.Check((set["changed"] as JArray)?.Select(t => (string)t).SequenceEqual(new[] { "maxDistance" }) == true, "EH2: cloth.set: changed names what changed (thickness at its default does not)", Ctx.Short(c.LastText));
        var back = c.Ok(new { cmd = "cloth.set", key = k, part, values = new Dictionary<string, object> { ["maxDistance"] = null } }, "EH2: cloth.set back to the default");
        c.Check((back["changed"] as JArray)?.Count == 1 && x.Ops.ClothBlock(k).Parts[0].Values.IsEmpty, "EH2: cloth.set null: the value leaves the block", Ctx.Short(c.LastText));
        var scene = C51Entry(c, x, new { cmd = "cloth.set", scope = "scene", values = new { voxel = 0.035 } }, StudioOps.Labels.Cloth, "EH2: cloth.set of the scene");
        c.Check((scene["changed"] as JArray)?.Select(t => (string)t).SequenceEqual(new[] { "voxel" }) == true && x.Ops.ClothWorldBlock?.Voxel == 0.035f, "EH2: cloth.set scope scene: the scene's block", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "cloth.set", scope = "scene", values = new Dictionary<string, object> { ["voxel"] = null } }, "EH2: the scene's voxel back");
        c.Check(x.Ops.ClothWorldBlock == null, "EH2: a scene block back at its defaults is no block");

        // a settle: one entry «Drape» at its end
        int before = W1UndoCount(c);
        var settle = C51Wait(c, x, new { cmd = "cloth.settle", key = k, steps = C51Steps }, "EH2: cloth.settle " + C51Steps + " steps");
        c.Check(C51Members(settle).SequenceEqual(new[] { "instances" }), "EH2: cloth.settle (wait): the reply holds instances alone (one of its two members)", string.Join(", ", C51Members(settle)));
        var sr = (settle["instances"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(sr != null && C51Members(sr).SequenceEqual(C51SettleRow) && (int?)sr["steps"] >= 1 && (int?)sr["steps"] <= C51Steps && settle["started"] == null,
            "EH2: cloth.settle: per instance {part, renderer, steps, settled, ms, maxMove}, no started with wait", Ctx.Short(c.LastText));
        c.Check(W1UndoCount(c) == before + 1 && W1TopLabel(c) == StudioOps.Labels.ClothDrape && x.Ops.ClothBlock(k).Parts[0].Drape != null, "EH2: the settle's end is one entry «Drape» and the drape is in the block",
            (W1UndoCount(c) - before) + " " + W1TopLabel(c));
        var lastSettle = (C51Ok(c, x, new { cmd = "cloth.status", key = k }, "EH2: cloth.status after the settle")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["lastSettle"] as JObject;
        c.Check(lastSettle != null && (int?)lastSettle["steps"] == (int?)sr?["steps"], "EH2: cloth.status: lastSettle is the settle's", Ctx.Short(lastSettle?.ToString(Formatting.None)));

        // pins, grabs, seams
        var at = new { key = k, bone = "cf_J_Spine03" };
        var pin = C51Entry(c, x, new { cmd = "cloth.pin", key = k, part, at, radius = 0.2 }, StudioOps.Labels.Cloth, "EH2: cloth.pin at the spine");
        C51Order(c, pin, "cloth.pin", "EH2: cloth.pin");
        int pinned = (int?)pin["pinned"] ?? 0;
        c.Check(pinned > 0 && x.Ops.ClothBlock(k).Parts[0].Def != null, "EH2: cloth.pin: Present: " + pinned + " particles pinned, the definition is in the block", Ctx.Short(c.LastText));
        var unpin = C51Entry(c, x, new { cmd = "cloth.unpin", key = k, part }, StudioOps.Labels.Cloth, "EH2: cloth.unpin every pin");
        C51Order(c, unpin, "cloth.unpin", "EH2: cloth.unpin");
        c.Check((int?)unpin["unpinned"] == pinned && x.Ops.ClothBlock(k).Parts[0].Def == null, "EH2: cloth.unpin: as many as were pinned, the definition back at its defaults (none in the block)", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "cloth.pin", key = k, part, at, radius = 0.2 }, "EH2: pin again");
        var unAt = c.Ok(new { cmd = "cloth.unpin", key = k, part, at, radius = 0.2 }, "EH2: cloth.unpin at the point");
        c.Check((int?)unAt["unpinned"] == pinned, "EH2: cloth.unpin at the same point frees the same particles", Ctx.Short(c.LastText));

        var grab = C51Entry(c, x, new { cmd = "cloth.grab", key = k, part, at = new { key = k, bone = "cf_J_Spine02", offset = new[] { 0, 0, 1 } }, to = new { key = k, bone = "cf_J_Hand_R" } },
            StudioOps.Labels.Cloth, "EH2: cloth.grab to the right hand");
        C51Order(c, grab, "cloth.grab", "EH2: cloth.grab");
        var g = x.Ops.ClothBlock(k).Parts[0].Grabs.FirstOrDefault();
        c.Check((string)grab["grab"] == "g1" && g != null && g.To.Key == k && g.To.Bone == "cf_J_Hand_R" && g.Radius == ClothGrab.DefaultRadius && g.Compliance == ClothValues.DefaultGrabCompliance,
            "EH2: cloth.grab: g1, its target kept as given, the radius and the part's grabCompliance", Ctx.Short(c.LastText));
        var g2 = c.Ok(new { cmd = "cloth.grab", key = k, part, at = new { key = k, bone = "cf_J_Spine02" }, to = new[] { 0, 12, 3 }, radius = 0.1, compliance = 0.001 }, "EH2: a second grab to a world point");
        c.Check((string)g2["grab"] == "g2" && x.Ops.ClothBlock(k).Parts[0].Grabs[1].To.IsWorld, "EH2: g2, a world point");
        var rel = C51Entry(c, x, new { cmd = "cloth.release", key = k, grab = "g1" }, StudioOps.Labels.Cloth, "EH2: cloth.release g1");
        C51Order(c, rel, "cloth.release", "EH2: cloth.release");
        c.Check((int?)rel["released"] == 1 && x.Ops.ClothBlock(k).Parts[0].Grabs.Select(q => q.Id).SequenceEqual(new[] { "g2" }), "EH2: cloth.release: g1 went, g2 stays", Ctx.Short(c.LastText));
        var relAll = c.Ok(new { cmd = "cloth.release", key = k }, "EH2: cloth.release every grab");
        c.Check((int?)relAll["released"] == 1 && x.Ops.ClothBlock(k).Parts[0].Grabs.Count == 0, "EH2: cloth.release with no grab: the rest");

        var seam = C51Entry(c, x, new { cmd = "cloth.seam", key = k, part, a = 0, b = 1, op = "add" }, StudioOps.Labels.Cloth, "EH2: cloth.seam add");
        C51Order(c, seam, "cloth.seam", "EH2: cloth.seam");
        c.Check((int?)seam["seams"] == 1 && (int?)seam["broken"] == 0, "EH2: cloth.seam add: one seam, none broken", Ctx.Short(c.LastText));
        var button = c.Ok(new { cmd = "cloth.seam", key = k, part, a = 2, b = 3, op = "add", kind = "button", @break = 2.5 }, "EH2: cloth.seam add a button");
        var def = ClothEdits.DefinitionOf(x.Ops.ClothBlock(k).Parts[0], x.App.Session.Model.File.Res, out _);
        c.Check((int?)button["seams"] == 2 && def?.Seams.Count == 2 && def.Seams[1].Kind == ClothSeam.KindButton && def.Seams[1].Break == 2.5f, "EH2: a button with its break", Ctx.Short(c.LastText));
        var mend = c.Ok(new { cmd = "cloth.seam", key = k, part, a = 1, b = 0, op = "mend" }, "EH2: cloth.seam mend (either way round)");
        c.Check((int?)mend["seams"] == 2 && (int?)mend["broken"] == 0, "EH2: cloth.seam mend of a whole seam: nothing to do", Ctx.Short(c.LastText));
        var rem = c.Ok(new { cmd = "cloth.seam", key = k, part, a = 0, b = 1, op = "remove" }, "EH2: cloth.seam remove");
        c.Ok(new { cmd = "cloth.seam", key = k, part, a = 2, b = 3, op = "remove" }, "EH2: cloth.seam remove the button");
        c.Check((int?)rem["seams"] == 1 && x.Ops.ClothBlock(k).Parts[0].Def == null, "EH2: cloth.seam remove: the definition back at its defaults", Ctx.Short(c.LastText));

        // the field, obstacles, reset
        var bake = C51Wait(c, x, new { cmd = "cloth.bake", key = k }, "EH2: cloth.bake");
        C51Order(c, bake, "cloth.bake", "EH2: cloth.bake");
        var again = C51Wait(c, x, new { cmd = "cloth.bake", key = k }, "EH2: cloth.bake again");
        c.Check((long?)bake["nodes"] > 0 && (long?)bake["bytes"] > 0 && again.Value<bool?>("cached") == true, "EH2: cloth.bake: Present: a field of " + (long?)bake["nodes"] + " nodes, " + (long?)bake["bytes"] + " B; the same pose again: cached",
            Ctx.Short(c.LastText));
        var fine = C51Wait(c, x, new { cmd = "cloth.bake", key = k, voxel = 0.035 }, "EH2: cloth.bake at 0.035");
        c.Check((long?)fine["nodes"] > (long?)bake["nodes"], "EH2: cloth.bake at 0.035: more nodes", Ctx.Short(c.LastText));

        var obs = C51Entry(c, x, new { cmd = "cloth.obstacle", key = x.Item, on = true }, StudioOps.Labels.Cloth, "EH2: cloth.obstacle on");
        C51Order(c, obs, "cloth.obstacle", "EH2: cloth.obstacle");
        c.Check((int?)obs["obstacles"] == 1 && x.Ops.ClothWorldBlock?.Obstacles.Count == 1 && x.Ops.ClothWorldBlock.Obstacles[0].Shape == "box", "EH2: cloth.obstacle: one, a box");
        var mesh = c.Ok(new { cmd = "cloth.obstacle", key = x.Item, on = true, shape = "mesh" }, "EH2: cloth.obstacle mesh");
        c.Check((int?)mesh["obstacles"] == 1 && x.Ops.ClothWorldBlock.Obstacles[0].Shape == "mesh", "EH2: cloth.obstacle: the shape changes, still one");
        var off = c.Ok(new { cmd = "cloth.obstacle", key = x.Item, on = false }, "EH2: cloth.obstacle off");
        c.Check((int?)off["obstacles"] == 0 && x.Ops.ClothWorldBlock == null, "EH2: cloth.obstacle off: none, no scene block");

        var reset = C51Entry(c, x, new { cmd = "cloth.reset", key = k, part }, StudioOps.Labels.Cloth, "EH2: cloth.reset");
        C51Order(c, reset, "cloth.reset", "EH2: cloth.reset");
        c.Check((int?)reset["reset"] == 1 && x.Ops.ClothBlock(k).Parts[0].Drape == null, "EH2: cloth.reset: the drape went", Ctx.Short(c.LastText));
        var twice = c.Ok(new { cmd = "cloth.reset", key = k, part }, "EH2: cloth.reset again");
        c.Check((int?)twice["reset"] == 0, "EH2: cloth.reset with no drape: 0");
    }

    // ---------------------------------------------------------------- EH3: errors

    static void C51Errors(Ctx c, C51Fix x)
    {
        string k = x.Chara, part = x.Part;
        C51Refused(c, new { cmd = "cloth.use", key = k, part = "clothes:nope" }, "bad_args", "clothes:", "EH3: cloth.use of a part key that names no part");
        C51Refused(c, new { cmd = "cloth.use", key = x.Item, part }, "wrong_kind", null, "EH3: cloth.use on an item");
        C51Refused(c, new { cmd = "cloth.use", key = k, part = "acc:" + new string('0', 32) }, "not_found", null, "EH3: cloth.use of a part the character does not wear");
        C51Refused(c, new { cmd = "cloth.use", key = k, part, renderer = "no such renderer" }, "not_found", null, "EH3: cloth.use of a renderer the part does not have");
        C51Refused(c, new { cmd = "cloth.pin", key = k, part, at = new { key = k, bone = "cf_J_Spine03" }, radius = 2 }, "bad_args", ClothFindings.Limit, "EH3: cloth.pin over the radius limit");
        C51Refused(c, new { cmd = "cloth.settle", key = k, steps = 5000 }, "bad_args", ClothFindings.Limit, "EH3: cloth.settle over the step limit");
        C51Refused(c, new { cmd = "cloth.set", key = k, part, values = new { maxDistance = 9 } }, "bad_args", ClothFindings.Limit, "EH3: cloth.set over a value's limit");
        C51Refused(c, new { cmd = "cloth.set", key = k, part, values = new { voxel = 0.035 } }, "bad_args", null, "EH3: cloth.set of a scene value with scope part");
        C51Refused(c, new { cmd = "cloth.bake", key = k, voxel = 0.1 }, "bad_args", ClothFindings.Limit, "EH3: cloth.bake at a voxel that is not offered");
        C51Refused(c, new { cmd = "cloth.release", key = k, grab = "g9" }, "not_found", null, "EH3: cloth.release of no such grab");
        C51Refused(c, new { cmd = "cloth.seam", key = k, part, a = 0, b = 1, op = "mend" }, "not_found", null, "EH3: cloth.seam mend of no such seam");
        C51Refused(c, new { cmd = "cloth.seam", key = k, part, a = 0, b = 0, op = "add" }, "bad_args", null, "EH3: cloth.seam of a vertex to itself");
        C51Refused(c, new { cmd = "cloth.obstacle", key = k, on = true }, "wrong_kind", null, "EH3: cloth.obstacle of a character");
        C51Refused(c, new { cmd = "cloth.def.delete", no = 1 }, "not_found", null, "EH3: cloth.def.delete of no such row");
        C51Refused(c, new { cmd = "hair.set", key = k, part = "hair:back", values = new { shape = 1.5 } }, "not_found", null, "EH3: hair.set of a part not under hair physics");
        c.Fails(new { cmd = "cloth.status", key = x.Item }, "wrong_kind", "EH3: cloth.status of an item");

        // a live instance is not settled
        c.Ok(new { cmd = "cloth.use", key = k, part, renderer = x.Renderer, mode = "live" }, "EH3: the top live");
        C51Refused(c, new { cmd = "cloth.settle", key = k, parts = new[] { part } }, "bad_args", "live", "EH3: cloth.settle of a live instance");
        C51Refused(c, new { cmd = "cloth.use", key = k, part, renderer = x.Renderer, mode = "live", settle = true }, "bad_args", "live", "EH3: cloth.use live with settle");
        c.Ok(new { cmd = "cloth.use", key = k, part, renderer = x.Renderer, mode = "still" }, "EH3: the top still again");

        // a mesh that cannot be read: the renderer draws a copy made unreadable, for this check only
        var r = x.App.Runtime.FindChara(k);
        var smr = r?.Root ? r.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == x.Renderer) : null;
        if (!c.Check(smr != null && smr.sharedMesh != null, "EH3: the top's renderer is found", x.Renderer)) return;
        c.Ok(new { cmd = "cloth.use", key = k, part, on = false }, "EH3: the top back to its mesh");
        var source = smr.sharedMesh;
        var copy = UnityEngine.Object.Instantiate(source);
        copy.UploadMeshData(true);
        try
        {
            smr.sharedMesh = copy;
            if (copy.isReadable) c.Warn("EH3: a mesh made unreadable still reads as readable without a graphics device: the refusal is not checked");
            else C51Refused(c, new { cmd = "cloth.use", key = k, part, renderer = x.Renderer }, "unsupported", ClothFindings.MeshUnreadable, "EH3: cloth.use of an unreadable mesh");
        }
        finally
        {
            smr.sharedMesh = source;
            UnityEngine.Object.DestroyImmediate(copy);
        }
        c.Ok(new { cmd = "cloth.use", key = k, part, renderer = x.Renderer }, "EH3: the top as cloth again");
    }

    // ---------------------------------------------------------------- EH4: a settle that does not wait

    static void C51Settling(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        int before = W1UndoCount(c);
        var s = C51Ok(c, x, new { cmd = "cloth.settle", key = k, steps = C51Steps * 2, wait = false }, "EH4: cloth.settle wait false");
        c.Check((int?)s["started"] == 1 && s["instances"] == null, "EH4: started 1, no instances", Ctx.Short(c.LastText));
        c.Check(C51Members(s).SequenceEqual(new[] { "started" }), "EH4: cloth.settle (wait false): the reply holds started alone (one of its two members)", string.Join(", ", C51Members(s)));
        int reads = 0, frames = 0;
        bool settling = true;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 60)
        {
            var row = (c.Call(new { cmd = "cloth.status", key = k })["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
            settling = row?.Value<bool?>("settling") == true;
            if (!settling) break;
            reads++;
            c.Frames(1);
            Thread.Sleep(2);
            frames++;
        }
        c.Check(reads >= 2 && !settling, "EH4: cloth.status showed settling in " + reads + " reads (Present: at least 2), then not", frames + " frames, " + sw.Elapsed.TotalSeconds.ToString("F2") + " s of real time");
        c.Check(W1UndoCount(c) == before + 1 && W1TopLabel(c) == StudioOps.Labels.ClothDrape, "EH4: its end is one entry «Drape»", (W1UndoCount(c) - before) + " " + W1TopLabel(c));

        // a settle cancelled by a reset makes no entry and keeps the drape as it was before the reset's own entry
        c.Ok(new { cmd = "cloth.reset", key = k, part = x.Part }, "EH4: a reset first");
        int n = W1UndoCount(c);
        C51Ok(c, x, new { cmd = "cloth.settle", key = k, steps = C51Steps * 4, wait = false }, "EH4: a long settle");
        c.Frames(1);
        var mid = (c.Call(new { cmd = "cloth.status", key = k })["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(mid?.Value<bool?>("settling") == true, "EH4: it runs", Ctx.Short(mid?.ToString(Formatting.None)));
        var reset = c.Ok(new { cmd = "cloth.reset", key = k, part = x.Part }, "EH4: cloth.reset while it runs");
        c.Frames(3);
        var after = (c.Call(new { cmd = "cloth.status", key = k })["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check((int?)reset["reset"] == 1 && after?.Value<bool?>("settling") == false && W1UndoCount(c) == n && x.Ops.ClothBlock(k).Parts[0].Drape == null,
            "EH4: the reset cancels it: no entry, no drape", Ctx.Short(after?.ToString(Formatting.None)) + " entries " + (W1UndoCount(c) - n));
    }

    // ---------------------------------------------------------------- EH5: timed commands

    static void C51Timed(Ctx c, C51Fix x)
    {
        var pb = x.App.Runtime.GetPart<TimelinePlayback>();
        if (!c.Check(pb != null, "EH5: the playback")) return;
        string k = x.Chara;
        c.Ok(new { cmd = "obj.transform", key = x.Item, pos = new[] { 0f, 10f, 12f } }, "EH5: something on the history");
        c.Ok(new
        {
            cmd = "timeline.build", duration = 1, tracks = new object[0], play = false,
            events = new object[]
            {
                new { t = 0.1, @do = (object)new { cmd = "cloth.grab", key = k, part = x.Part, at = new { key = k, bone = "cf_J_Spine02" }, to = new { key = k, bone = "cf_J_Hand_R" } } },
                new { t = 0.3, @do = (object)new { cmd = "cloth.set", key = k, part = x.Part, values = new { damping = 3 } } },
                new { t = 0.5, @do = (object)new { cmd = "cloth.release", key = k } },
            },
        }, "EH5: a Timeline with three timed commands");
        int entries = W1UndoCount(c);
        long fired = pb.EventsFired;
        bool grabbed = false;
        c.Ok(new { cmd = "timeline.play" }, "EH5: play");
        int frames = 0;
        while (pb.Player.Time < 0.95 && frames < 400)
        {
            x.App.Frame(Dt);
            frames++;
            grabbed |= x.Ops.ClothBlock(k).Parts.Any(e => e.Grabs.Count > 0);
        }
        x.App.Frame(Dt);
        x.App.Frame(Dt);
        pb.CollectReplies();
        c.Check(pb.EventErrors == 0 && pb.EventsFired - fired >= 3, "EH5: the three fired, no error", (pb.EventsFired - fired) + " " + pb.LastEventError?.Message);
        c.Check(grabbed && x.Ops.ClothBlock(k).Parts[0].Grabs.Count == 0 && x.Ops.ClothBlock(k).Parts[0].Values.Has("damping"), "EH5: Present: the grab was there and went, the value stays");
        c.Check(W1UndoCount(c) == entries, "EH5: timed commands leave the history alone", (W1UndoCount(c) - entries) + "");
        c.Ok(new { cmd = "timeline.stop" }, "EH5: stop");
        c.Ok(new { cmd = "timeline.clear", undo = false }, "(the Timeline goes)");
        c.Ok(new { cmd = "cloth.set", key = k, part = x.Part, values = new Dictionary<string, object> { ["damping"] = null }, undo = false }, "(damping back)");
    }

    // ---------------------------------------------------------------- EH6: the store

    static void C51Store(Ctx c, C51Fix x)
    {
        string k = x.Chara, part = x.Part;
        var empty = C51Ok(c, x, new { cmd = "cloth.def.list" }, "EH6: cloth.def.list of an empty store");
        C51Order(c, empty, "cloth.def.list", "EH6: cloth.def.list");
        c.Check((empty["rows"] as JArray)?.Count == 0 && !Directory.Exists(C51StoreDir(c)), "EH6: no row, nothing on disk before the first save");
        c.Ok(new { cmd = "cloth.pin", key = k, part, at = new { key = k, bone = "cf_J_Spine03" }, radius = 0.2 }, "EH6: a pin to keep");
        int n = W1UndoCount(c);
        var save = C51Ok(c, x, new { cmd = "cloth.def.save", key = k, part, name = "c51 top" }, "EH6: cloth.def.save");
        C51Order(c, save, "cloth.def.save", "EH6: cloth.def.save");
        c.Check((int?)save["no"] == GarmentStore.FirstNumber && W1UndoCount(c) == n, "EH6: the first row " + GarmentStore.FirstNumber + ", no entry", Ctx.Short(c.LastText));
        var list = C51Ok(c, x, new { cmd = "cloth.def.list" }, "EH6: cloth.def.list");
        bool utc = Regex.IsMatch(c.LastText, "\"created\":\"[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z\"");   // the raw text: a parse would turn the date into a DateTime
        var row = (list["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(row != null && C51Members(row).SequenceEqual(C51ListRow) && (string)row["name"] == "c51 top" && (string)row["key"]?["renderer"] == x.Renderer && utc,
            "EH6: the row {no, key, name, created}, the garment's key, UTC", Ctx.Short(c.LastText));
        string itemRef = (string)row?["key"]?["ref"];
        c.Check((c.Ok(new { cmd = "cloth.def.list", @ref = itemRef }, "EH6: by ref")["rows"] as JArray)?.Count == 1
            && (c.Ok(new { cmd = "cloth.def.list", @ref = "illusion.hs2#1" }, "EH6: another ref")["rows"] as JArray)?.Count == 0, "EH6: cloth.def.list ref filters");
        string savedDef = x.Ops.ClothBlock(k).Parts[0].Def;
        c.Ok(new { cmd = "cloth.use", key = k, part, on = false }, "EH6: the top back");
        var use = c.Ok(new { cmd = "cloth.use", key = k, part, renderer = x.Renderer }, "EH6: cloth.use takes the store's definition");
        c.Check((string)use["instances"]?[0]?["def"] == "store" && x.Ops.ClothBlock(k).Parts[0].Def == savedDef && savedDef != null, "EH6: def store, the same definition as saved (a copy in the scene)", Ctx.Short(c.LastText));
        var del = C51Ok(c, x, new { cmd = "cloth.def.delete", no = GarmentStore.FirstNumber }, "EH6: cloth.def.delete");
        C51Order(c, del, "cloth.def.delete", "EH6: cloth.def.delete");
        var store = GarmentStore.Open(C51StoreDir(c));
        c.Check(del.Value<bool?>("deleted") == true && store.Rows().Count == 0 && !store.HasBlob(ClothBlobs.ShaOf(savedDef)) && x.App.Session.Model.File.Res.Contains(savedDef),
            "EH6: the row and its blob went from the store; the scene keeps its copy");
        c.Ok(new { cmd = "cloth.unpin", key = k, part }, "(the pins go)");
    }

    // ---------------------------------------------------------------- EH7: hair physics

    static void C51HairChains(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var parts = (c.Ok(new { cmd = "cloth.parts", key = k }, "EH7: cloth.parts")["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        int chains = parts.Where(p => (string)p["part"] == "hair:back").Select(p => (int?)p["chains"] ?? 0).DefaultIfEmpty(0).Max();
        if (!c.Check(chains > 0, "EH7: BR-Chan's back hair has dynamic-bone chains (Present: " + chains + ")")) return;
        var use = C51Entry(c, x, new { cmd = "hair.use", key = k, part = "hair:back" }, StudioOps.Labels.HairPhysics, "EH7: hair.use of the back hair");
        C51Order(c, use, "hair.use", "EH7: hair.use");
        c.Check((int?)use["chains"] == chains && (int?)use["particles"] > chains, "EH7: hair.use: the part's chains and their particles", Ctx.Short(c.LastText));
        var hs = C51Ok(c, x, new { cmd = "hair.status", key = k }, "EH7: hair.status");
        C51Order(c, hs, "hair.status", "EH7: hair.status");
        var row = (hs["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(row != null && C51Members(row).SequenceEqual(C51HairRow) && (int?)row["chains"] == chains, "EH7: hair.status: the row's members and counts", Ctx.Short(c.LastText));
        var cs = c.Ok(new { cmd = "cloth.status", key = k }, "EH7: cloth.status lists the chains too");
        c.Check((cs["chains"] as JArray)?.Count == 1, "EH7: cloth.status chains: one");
        var set = C51Entry(c, x, new { cmd = "hair.set", key = k, part = "hair:back", values = new { shape = 1.5 } }, StudioOps.Labels.HairPhysics, "EH7: hair.set");
        C51Order(c, set, "hair.set", "EH7: hair.set");
        c.Check((set["changed"] as JArray)?.Select(t => (string)t).SequenceEqual(new[] { "shape" }) == true, "EH7: hair.set: changed", Ctx.Short(c.LastText));
        C51Refused(c, new { cmd = "cloth.use", key = k, part = "hair:back" }, "bad_args", "hair", "EH7: cloth.use of a part under hair physics");
        var off = c.Ok(new { cmd = "hair.use", key = k, part = "hair:back", on = false }, "EH7: hair.use off");
        c.Check((int?)off["chains"] == 0 && x.Ops.ClothBlock(k).Chains.Count == 0, "EH7: off: no chain entry", Ctx.Short(c.LastText));
    }

    // ---------------------------------------------------------------- EH8: every command with no graphics device

    static void C51Headless(Ctx c, C51Fix x)
    {
        var missing = C51Cloth.Concat(C51Hair).Where(n => !x.Answered.Contains(n)).ToList();
        c.Check(missing.Count == 0, "EH8: every one of the 19 answered ok in this run (graphics device " + SystemInfo.graphicsDeviceType + "; Present: " + x.Answered.Count(n => n.StartsWith("cloth.") || n.StartsWith("hair.")) + " answered)",
            string.Join(", ", missing));
    }

    // ---------------------------------------------------------------- EY2, EY3, EC11: the cloth services of a plugin

    static bool C51ClothProbe(Ctx c)
    {
        string tool = Path.Combine(ContentSettings.ProjectRoot, "Tools", "plugins.ps1");
        var psi = new ProcessStartInfo("pwsh", "-NoProfile -File \"" + tool + "\" -Build \"" + Path.Combine("Tests", "Plugins", "ClothProbe") + "\" -Stage \"" + C37Dir + "\"")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = ContentSettings.ProjectRoot,
        };
        bool exited = RunTool(psi, 300000, out int code, out string o);
        return c.Check(exited && code == 0, "EY: the cloth probe is built and staged", Ctx.Short(o));
    }

    static JObject C51ProbeEntry(Ctx c) => (c.Call(new { cmd = "plugin.list" })["plugins"] as JArray)?.OfType<JObject>().FirstOrDefault(x => (string)x["guid"] == ClothProbeGuid);

    static Vector3[] C51Settled(Ctx c, C51Fix x, string what)
    {
        c.Ok(new { cmd = "cloth.reset", key = x.Chara, part = x.Part, undo = false }, what + ": reset");
        C51Wait(c, x, new { cmd = "cloth.settle", key = x.Chara, steps = C51Steps, undo = false }, what + ": settle " + C51Steps + " steps");
        return C51Positions(x);
    }

    static void C51Plugin(Ctx c)
    {
        if (!C37Stage(c)) return;
        if (!File.Exists(Path.Combine(C37Dir, ClothProbeGuid, "manifest.json")) && !C51ClothProbe(c)) return;
        var (app, _) = C37Host(c);
        try
        {
            var entry = C51ProbeEntry(c);
            if (!c.Check((string)entry?["state"] == "loaded" && (string)entry?["apiVersion"] == "1.4", "EY4: the probe of Api 1.4 is loaded", Ctx.Short(entry?.ToString()))) return;
            var st = c.Ok(new { cmd = "clothprobe.state" }, "EY: clothprobe.state");
            c.Check((bool?)st["unity"] == true && (bool?)st["cloth"] == true, "EY: the plugin reaches the cloth services", Ctx.Short(st.ToString()));
            var x = new C51Fix { App = app };
            x.Chara = C30Load(c, c.FemaleRel, "female", "EY: chara.load");
            x.Folder = app.Session.AddFolder().NewIds[0];
            app.Runtime.ApplyNow();
            if (x.Chara == null || !C51Parts(c, x)) return;
            c.Ok(new { cmd = "cloth.use", key = x.Chara, part = x.Part, renderer = x.Renderer }, "EY: the top as cloth");

            // EY3 the read against cloth.status
            var row = (c.Ok(new { cmd = "cloth.status", key = x.Chara }, "EY3: cloth.status")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
            var inst = (c.Ok(new { cmd = "clothprobe.instances", key = x.Chara }, "EY3: clothprobe.instances")["instances"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            c.Check(inst.Count == 1 && row != null && (string)inst[0]["part"] == (string)row["part"] && (string)inst[0]["renderer"] == (string)row["renderer"] && (string)inst[0]["mode"] == (string)row["mode"]
                && (int?)inst[0]["particles"] == (int?)row["particles"] && (int?)row["particles"] > 0, "EY3: Instances equals cloth.status (Present: " + (int?)row?["particles"] + " particles)", Ctx.Short(inst.FirstOrDefault()?.ToString(Formatting.None)));
            var rd = c.Ok(new { cmd = "clothprobe.read", key = x.Chara, part = x.Part, renderer = x.Renderer }, "EY3: clothprobe.read");
            var few = c.Ok(new { cmd = "clothprobe.read", key = x.Chara, part = x.Part, renderer = x.Renderer, size = 10 }, "EY3: clothprobe.read into 10");
            var nobody = c.Ok(new { cmd = "clothprobe.read", key = x.Chara, part = x.Part, renderer = "no such renderer" }, "EY3: clothprobe.read of no instance");
            c.Check((int?)rd["count"] == (int?)row?["particles"] && (int?)few["count"] == 10 && (int?)nobody["count"] == 0, "EY3: ReadPositions writes every particle, as many as fit, 0 for no instance",
                (int?)rd["count"] + " / " + (int?)few["count"] + " / " + (int?)nobody["count"]);
            var ownPos = C51Positions(x);
            var first = rd["first"] as JArray;
            c.Check(first != null && ownPos.Length > 0 && Mathf.Abs((float)first[0] - ownPos[0].x) == 0f && Mathf.Abs((float)first[2] - ownPos[0].z) == 0f, "EY3: the plugin reads what the part holds", Ctx.Short(first?.ToString(Formatting.None)));

            // the settle events
            c.Ok(new { cmd = "clothprobe.listen" }, "EY3: clothprobe.listen");
            c.Ok(new { cmd = "clothprobe.clear" }, "EY3: clothprobe.clear");
            var a = C51Settled(c, x, "EC11: without a collider");
            var last = (c.Ok(new { cmd = "cloth.status", key = x.Chara }, "EY3: cloth.status")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["lastSettle"];
            var events = (c.Ok(new { cmd = "clothprobe.state" }, "EY3: state")["events"] as JArray)?.Select(t => (string)t).ToList() ?? new List<string>();
            string want = x.Chara + " " + x.Part + " " + ((bool?)last?["settled"] == true ? "true" : "false");
            c.Check(events.SequenceEqual(new[] { want }), "EY3: one Settled event, as cloth.status says it", string.Join(" | ", events));
            c.Ok(new { cmd = "clothprobe.clear" }, "EY3: clear");
            c.Ok(new { cmd = "cloth.settle", key = x.Chara, steps = C51Steps * 4, wait = false, undo = false }, "EY3: a settle to cancel");
            c.Frames(1);
            c.Ok(new { cmd = "cloth.reset", key = x.Chara, part = x.Part, undo = false }, "EY3: cancelled by a reset");
            c.Frames(3);
            c.Check(((c.Ok(new { cmd = "clothprobe.state" }, "EY3: state")["events"] as JArray)?.Count ?? -1) == 0, "EY3: a cancelled settle raises no event");

            // EC11, EY2: a sphere that follows a node moves the settled garment; dispose and unload take it off
            int far = 0;
            for (int i = 1; i < a.Length; i++) if (a[i].z > a[far].z) far = i;
            var at = a.Length > 0 ? a[far] : Vector3.zero;
            c.Ok(new { cmd = "obj.transform", key = x.Folder, pos = new[] { at.x, at.y, at.z }, undo = false }, "EC11: the folder at the top's front");
            var part = app.Runtime.GetPart<ClothPart>();
            var bad = c.Ok(new { cmd = "clothprobe.collider", shape = "Sphere", radius = -1 }, "EY2: a collider with a radius below 0");
            c.Check((bool?)bad["added"] == false && (string)bad["why"] == "ArgumentException" && part.ExtraColliderCount == 0, "EY2: refused with ArgumentException, nothing added", Ctx.Short(c.LastText));
            var add = c.Ok(new { cmd = "clothprobe.collider", shape = "Sphere", radius = 0.3, follow = x.Folder }, "EY2: a sphere that follows the folder");
            c.Check((bool?)add["added"] == true && part.ExtraColliderCount == 1, "EY2: added, one collider in the part", Ctx.Short(c.LastText) + " " + part.ExtraColliderCount);
            c.Check((int?)C51ProbeEntry(c)?["clothColliders"] == 1, "EY2: plugin.list counts the collider (clothColliders 1)", Ctx.Short(c.LastText));
            var b = C51Settled(c, x, "EC11: with the sphere");
            double moved = C51MaxMove(a, b);
            c.Check(moved > 0.02, "EC11: the plugin's sphere moves the settled garment by more than 0.02 (Present: " + moved.ToString("R") + ")", a.Length + " particles");
            var rem = c.Ok(new { cmd = "clothprobe.remove" }, "EY2: clothprobe.remove (dispose twice)");
            c.Check((int?)rem["removed"] == 1 && part.ExtraColliderCount == 0, "EY2: dispose takes it off", Ctx.Short(c.LastText));
            c.Check((int?)C51ProbeEntry(c)?["clothColliders"] == 0, "EY2: plugin.list counts no collider after the dispose (clothColliders 0)", Ctx.Short(c.LastText));
            var cc = C51Settled(c, x, "EY2: after the dispose");
            c.Check(C51Same(a, cc), "EY2: the same settle without the collider gives the garment of before bit for bit (Present: " + a.Length + " particles; the sphere moved them " + moved.ToString("R") + ")",
                "max " + C51MaxMove(a, cc).ToString("R"));
            c.Ok(new { cmd = "clothprobe.collider", shape = "Capsule", radius = 0.2, length = 1, axis = new[] { 0, 1, 0 }, follow = x.Folder }, "EY2: a capsule");
            c.Check(part.ExtraColliderCount == 1, "EY2: one collider before the disable");
            c.Ok(new { cmd = "plugin.disable", guid = ClothProbeGuid }, "EY2: plugin.disable");
            c.Check(part.ExtraColliderCount == 0, "EY2: the plugin's unload takes its collider off", part.ExtraColliderCount + "");
            c.Ok(new { cmd = "plugin.enable", guid = ClothProbeGuid }, "EY2: plugin.enable");
            c.Check(part.ExtraColliderCount == 0 && (string)C51ProbeEntry(c)?["state"] == "loaded", "EY2: an enable adds nothing by itself");
        }
        finally { c.Dispose(app); }
    }
}
