// C55: the commands, operations and Api of hair physics (Phase 7.4 package C, 13, 9, 12; C's contract phase74_C_contract.txt) in an
// edit-mode test host, headless, on the clothed SFW target BR-Chan: IH1 the eight hair.* commands and cloth.status in the registry (names, group, Since 1.4.0,
// experimental, flags, arguments, defaults, replies, required, the counts, help, the four history labels); IH2 hair.use (one part, several parts in one entry,
// off, the neighbours of a saved definition, refusals); IH3 cloth.status's sharedChainBones (= IG5); IH4 hair.set (the table's limits at both ends, null, all or
// nothing, 7.1's names refused, a dragged value merged); IH5 hair.status (rows, values as they act, missing after a part change, wind, filters); IH6 hair.wind
// (limits, one entry «Wind», a timed ramp half-way at t + 1 without an entry (IW5's C half), a recorded ramp, a ramp stopped by an undo, a pause holds it);
// IH7 hair.paint (the radius only, add / set / erase per channel, labels, refusals, the paint tool's list form); IH8 hair.neighbors; IH9 hair.compare, hair.state,
// every command with no graphics device, the reply side of an undo of hair.use (IU2); IY2 the test plugin stp3.test.clothprobe reads the chains and its sphere
// moves them. Every check that compares no difference prints what shows the compared thing is there.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HS2Next.Api.Bridge;
using HS2Next.App;
using HS2Next.App.Commands;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class BridgeCoreTest
{
    /// <summary>The 5 commands of 7.4 (CoreCommands.Phase71Names after 7.1's 19).</summary>
    static readonly string[] C55Names = { "hair.wind", "hair.paint", "hair.neighbors", "hair.compare", "hair.state" };
    /// <summary>The 8 hair.* commands of 7.4 (7.1's three widened) and cloth.status.</summary>
    static readonly string[] C55Hair = { "hair.use", "hair.status", "hair.set", "hair.wind", "hair.paint", "hair.neighbors", "hair.compare", "hair.state" };
    static readonly string[] C55Reads = { "hair.status", "hair.state" };
    /// <summary>The Api.Unity listing's lines of the read of chains (C53's OH7): the prefixes and how many lines they make.</summary>
    static readonly string[] C55ApiLines = { "M HS2Next.Api.Unity.ICloth::Chains(", "M HS2Next.Api.Unity.ICloth::ReadChain(", "T HS2Next.Api.Unity.ChainInfo ", "M HS2Next.Api.Unity.ChainInfo::" };
    const int C55ApiAdded = 7;
    const int C55Total = 313, C55Experimental = 155, C55Parity = 111;
    const string C55Back = "hair:back", C55Front = "hair:front";

    static readonly Dictionary<string, (string name, object value)[]> C55Args = new Dictionary<string, (string, object)[]>
    {
        ["hair.use"] = new (string, object)[] { ("key", null), ("part", null), ("parts", null), ("on", true) },
        ["hair.status"] = new (string, object)[] { ("key", null), ("part", null) },
        ["hair.set"] = new (string, object)[] { ("key", null), ("part", null), ("values", null) },
        ["hair.wind"] = new (string, object)[] { ("speed", null), ("yaw", null), ("pitch", null), ("gust", null), ("gustPeriod", null), ("turbulence", null), ("scale", null), ("seed", null), ("map", null), ("over", 0f) },
        ["hair.paint"] = new (string, object)[] { ("key", null), ("part", null), ("at", null), ("radius", null), ("shape", null), ("angle", null), ("op", null) },
        ["hair.neighbors"] = new (string, object)[] { ("key", null), ("part", null), ("op", null), ("a", null), ("b", null) },
        ["hair.compare"] = new (string, object)[] { ("key", null), ("part", null), ("show", null) },
        ["hair.state"] = new (string, object)[] { ("key", null), ("part", null) },
    };
    static readonly Dictionary<string, string[]> C55Returns = new Dictionary<string, string[]>
    {
        ["hair.use"] = new[] { "chains", "particles", "neighbours", "findings", "parts" },
        ["hair.status"] = new[] { "rows", "wind" },
        ["hair.set"] = new[] { "changed" },
        ["hair.wind"] = new[] { "wind" },
        ["hair.paint"] = new[] { "painted" },
        ["hair.neighbors"] = new[] { "rule", "pairs", "rings" },
        ["hair.compare"] = new[] { "show" },
        ["hair.state"] = new[] { "particles", "asleep", "body", "garments", "insideGarment" },
        ["cloth.status"] = new[] { "burst", "rows", "chains", "sharedChainBones" },
    };
    static readonly string[] C55Required =
    {
        "hair.use:key", "hair.set:key", "hair.set:part", "hair.set:values", "hair.paint:key", "hair.paint:part", "hair.paint:at", "hair.paint:radius", "hair.paint:op",
        "hair.neighbors:key", "hair.neighbors:part", "hair.neighbors:op", "hair.compare:key", "hair.compare:part", "hair.compare:show", "hair.state:key", "hair.state:part",
    };
    static readonly string[] C55UseRow = { "part", "chains", "particles", "neighbours", "findings" };
    static readonly string[] C55SharedRow = { "key", "part", "renderer", "bones" };
    static readonly string[] C55WindMembers = { "speed", "yaw", "pitch", "gust", "gustPeriod", "turbulence", "scale", "seed", "map" };
    static readonly string[] C55ValueNames =
    {
        ClothValues.Shape, ClothValues.Angle, ClothValues.Damping, ClothValues.Inertia, ClothValues.Gravity, ClothValues.Sag, ClothValues.Radius, ClothValues.Lateral,
        ClothValues.LateralBand, ClothValues.LateralReach, ClothValues.WindResponse, ClothValues.MaxSpeed, ClothValues.CollideBody, ClothValues.CollideClothes,
    };
    /// <summary>BR-Chan's top piece whose skirt-bone chains a still drape of the top's t piece holds (IG5).</summary>
    const string C55SharedRenderer = "o_top_h2main_2_b_a";

    static void C55(Ctx c)
    {
        c.Info("C55: graphics device " + SystemInfo.graphicsDeviceType + ", Burst for cloth " + ClothPart.BurstEnabled);
        C51ClearStore(c);
        try
        {
            C55Registration(c);
            var app = c.Host();
            var x = new C51Fix { App = app };
            x.Chara = C30Load(c, c.FemaleRel, "female", "IH: BR-Chan");
            x.Folder = app.Session.AddFolder().NewIds[0];
            app.Runtime.ApplyNow();
            if (!c.Check(x.Chara != null && x.Folder != null, "IH: the fixture (a character, a folder)")) return;
            c.Ok(new { cmd = "chara.motion", key = x.Chara, physics = true, undo = false }, "IH: physics on (C30Load switched it off)");
            if (!C51Parts(c, x)) return;
            C55Use(c, x);
            C55Shared(c, x);
            C55Set(c, x);
            C55Status(c, x);
            C55Wind(c, x);
            C55Paint(c, x);
            C55Neighbours(c, x);
            C55CompareState(c, x);
            C55Riding(c, x);
            C55Headless(c, x);
            c.Dispose(app);
            C55Plugin(c);
        }
        finally { C51ClearStore(c); }
    }

    static List<string> C55Strs(JToken t) => (t as JArray)?.Select(v => (string)v).ToList() ?? new List<string>();

    static bool C55Has(IEnumerable<string[]> pairs, string a, string b) => pairs.Any(p => (p[0] == a && p[1] == b) || (p[0] == b && p[1] == a));

    /// <summary>Two strands of a part to edit: a pair the rule does not make (op add), else the first pair it makes (op remove); null when the part has fewer than 2.</summary>
    static (string a, string b, string op, string back) C55PickPair(ChainInstance ch, out int strandCount, out List<string[]> rule)
    {
        var strands = ch?.Strands.Select(s => s.Name).ToList() ?? new List<string>();
        strandCount = strands.Count;
        rule = ch != null ? ChainNeighbours.PairNames(ch.RuleNeighbours, ch.Strands) : new List<string[]>();
        for (int i = 0; i < strands.Count; i++)
            for (int j = i + 1; j < strands.Count; j++)
                if (!C55Has(rule, strands[i], strands[j])) return (strands[i], strands[j], "add", "remove");
        if (rule.Count > 0) return (rule[0][0], rule[0][1], "remove", "add");
        return (null, null, null, null);
    }

    // ---------------------------------------------------------------- IH1: registration

    static void C55Registration(Ctx c)
    {
        var app = c.Host();
        var reg = app.BridgeServices.Commands;
        var bad = new List<string>();
        foreach (var n in C55Hair)
        {
            var s = reg.Find(n);
            if (s == null) { bad.Add(n + ": not registered"); continue; }
            bool read = C55Reads.Contains(n);
            if (s.Owner != BridgeOwners.Core) bad.Add(n + ": owner " + s.Owner);
            if (s.Group != "hair") bad.Add(n + ": group " + s.Group);
            if (s.Since != "1.4.0") bad.Add(n + ": since " + s.Since);
            if ((s.Flags & CommandFlags.Experimental) == 0) bad.Add(n + ": not experimental");
            if (((s.Flags & CommandFlags.ReadOnly) != 0) != read) bad.Add(n + ": read flag");
            if (((s.Flags & CommandFlags.Mutates) != 0) == read) bad.Add(n + ": mutates flag");
            if ((s.Flags & CommandFlags.Defers) != 0) bad.Add(n + ": defers");
            if (string.IsNullOrEmpty(s.Summary) || !s.Summary.EndsWith(".", StringComparison.Ordinal)) bad.Add(n + ": summary");
            if (s.Args.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": an argument without a doc");
            if (s.Returns.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": a reply member without a doc");
            if (s.Examples.Count == 0 || s.Examples.Any(e => (string)JObject.Parse(e)["cmd"] != n)) bad.Add(n + ": example");
            if (s.Aliases.Count > 0) bad.Add(n + ": an alias");
            string text = s.Summary + " " + string.Join(" ", s.Args.Select(a => a.Doc)) + " " + string.Join(" ", s.Returns.Select(a => a.Doc));
            foreach (var w in new[] { "Dynamic Bone", "DynamicBone", "Magica", "Obi" }) if (text.Contains(w)) bad.Add(n + ": names " + w);
        }
        c.Check(bad.Count == 0 && CoreCommands.Phase71Names.Skip(19).SequenceEqual(C55Names),
            "IH1: the 5 new names follow 7.1's 19 in Phase71Names; the 8 hair.* commands: owner core, group hair, Since 1.4.0, experimental, read / write flags, no defer, docs, an example, no alias, no package name",
            string.Join("; ", bad) + " | " + string.Join(", ", CoreCommands.Phase71Names.Skip(19)));
        foreach (var kv in C55Args)
        {
            var got = reg.Find(kv.Key)?.Args.ToList() ?? new List<FieldSpec>();
            c.Check(got.Select(a => a.Name).SequenceEqual(kv.Value.Select(a => a.name)), "IH1: " + kv.Key + ": the arguments of the contract, in order", string.Join(", ", got.Select(a => a.Name)));
            string defaults = JsonConvert.SerializeObject(got.Select(a => a.Default)), want = JsonConvert.SerializeObject(kv.Value.Select(a => a.value));
            c.Check(defaults == want, "IH1: " + kv.Key + ": the defaults of the contract", defaults);
        }
        foreach (var kv in C55Returns)
        {
            var got = reg.Find(kv.Key)?.Returns.Select(a => a.Name).ToList() ?? new List<string>();
            c.Check(got.SequenceEqual(kv.Value), "IH1: " + kv.Key + ": the reply's members of the contract, in order", string.Join(", ", got));
        }
        var required = C55Hair.SelectMany(n => reg.Find(n)?.Args.Where(a => a.Required).Select(a => n + ":" + a.Name) ?? Enumerable.Empty<string>()).ToList();
        c.Check(required.SequenceEqual(C55Required), "IH1: the required arguments", string.Join(", ", required));
        var live = reg.Specs.Where(s => s.Owner == BridgeOwners.Core || s.Owner == BridgeOwners.Bridge).ToList();
        int exp = live.Count(s => (s.Flags & CommandFlags.Experimental) != 0);
        c.Check(live.Count == C55Total && exp == C55Experimental && CoreCommands.ParityNames.Count == C55Parity,
            "IH1: " + C55Total + " commands, " + C55Experimental + " experimental, " + C55Parity + " parity (308 / 150 / 111 before 7.4)", live.Count + " / " + exp + " / " + CoreCommands.ParityNames.Count);
        var hg = c.Call(app, new { cmd = "help", group = "hair" });
        var listed = (hg["commands"] as JArray)?.OfType<JObject>().Select(o => (string)o["name"]).ToList() ?? new List<string>();
        c.Check(listed.Count == 8 && C55Hair.All(listed.Contains), "IH1: help {group: hair} lists the 8 (Present: " + listed.Count + ")", string.Join(", ", listed));
        foreach (var n in C55Names)
        {
            var h = c.Call(app, new { cmd = "help", name = n });
            c.Check(h.Value<bool?>("ok") == true && (string)h["command"]?["name"] == n, "IH1: help describes " + n, Ctx.Short(c.LastText));
        }
        c.Dispose(app);

        // the four history labels (F2): the operations', the UI's mirror, distinct among every label
        var labels = new[]
        {
            (StudioOps.Labels.HairPaintShape, HS2Next.UI.Core.OpLabels.HairPaintShape, "Paint hair stiffness"),
            (StudioOps.Labels.HairPaintAngle, HS2Next.UI.Core.OpLabels.HairPaintAngle, "Paint movable angle"),
            (StudioOps.Labels.HairWind, HS2Next.UI.Core.OpLabels.HairWind, "Wind"),
            (StudioOps.Labels.HairNeighbours, HS2Next.UI.Core.OpLabels.HairNeighbours, "Hair neighbours"),
        };
        foreach (var (op, ui, en) in labels)
            c.Check(op == en && ui == en && StudioOps.Labels.All.Count(l => l == op) == 1 && HS2Next.UI.Core.OpLabels.All.Count(l => l == ui) == 1,
                "IH1: «" + en + "»: the operations' label, the UI's mirror, once in each list (distinct)", op + " / " + ui);
        c.Check(StudioOps.Labels.All.Distinct().Count() == StudioOps.Labels.All.Length, "IH1: every label of StudioOps.Labels distinct (Present: " + StudioOps.Labels.All.Length + " labels)");
    }

    // ---------------------------------------------------------------- IH2: hair.use

    static JObject C55Part(List<JObject> parts, string part) => parts.FirstOrDefault(p => (string)p["part"] == part);

    static void C55Use(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var parts = (c.Ok(new { cmd = "cloth.parts", key = k }, "IH2: cloth.parts")["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        int back = parts.Where(p => (string)p["part"] == C55Back).Select(p => (int?)p["chains"] ?? 0).DefaultIfEmpty(0).Max();
        int front = parts.Where(p => (string)p["part"] == C55Front).Select(p => (int?)p["chains"] ?? 0).DefaultIfEmpty(0).Max();
        string none = parts.Where(p => ((int?)p["chains"] ?? 0) == 0).Select(p => (string)p["part"]).FirstOrDefault();
        c.Info("IH2: chains: back " + back + ", front " + front + "; a worn part without chains: " + (none ?? "none"));
        if (!c.Check(back > 0 && front > 0, "IH2: BR-Chan's back and front hair have chains (Present: " + back + " and " + front + ")")) return;

        var use = C51Entry(c, x, new { cmd = "hair.use", key = k, part = C55Back }, StudioOps.Labels.HairPhysics, "IH2: hair.use of the back hair");
        var members = C51Members(use);
        c.Check(members.SequenceEqual(C55Returns["hair.use"]), "IH2: hair.use: the reply's members in order", string.Join(", ", members));
        var nb = use["neighbours"] as JObject;
        var row = (use["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        c.Check((int?)use["chains"] == back && (int?)use["particles"] > back && nb != null && new[] { "ring", "bundle", "definition", "none" }.Contains((string)nb["rule"])
            && nb["pairs"] is JArray && use["findings"] is JArray && row.Count == 1 && (string)row[0]["part"] == C55Back && C51Members(row[0]).SequenceEqual(C55UseRow),
            "IH2: hair.use: chains " + (int?)use["chains"] + " = cloth.parts', particles " + (int?)use["particles"] + ", neighbours {rule " + (string)nb?["rule"] + ", " + (nb?["pairs"] as JArray)?.Count + " pairs}, findings, one part row",
            Ctx.Short(c.LastText));
        var inst = x.Cloth.ChainInstanceOf(k, C55Back);
        c.Check(inst != null && inst.Particles == (int?)use["particles"] && inst.Chains.Count == back, "IH2: the reply is the runtime's instance (Present: " + inst?.Particles + " particles)");
        int n0 = W1UndoCount(c);
        var again = c.Ok(new { cmd = "hair.use", key = k, part = C55Back }, "IH2: hair.use again");
        c.Check(W1UndoCount(c) == n0 && (int?)again["chains"] == back, "IH2: again: no entry, the same row");
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false }, "IH2: off");
        c.Check(x.Ops.ClothBlock(k).Chains.Count == 0 && x.Cloth.ChainInstanceOf(k, C55Back) == null, "IH2: off: no entry, no instance");

        n0 = W1UndoCount(c);
        var two = c.Ok(new { cmd = "hair.use", key = k, parts = new[] { C55Back, C55Front } }, "IH2: hair.use parts [back, front]");
        var rows = (two["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        c.Check(W1UndoCount(c) == n0 + 1 && W1TopLabel(c) == StudioOps.Labels.HairPhysics && rows.Count == 2 && (int?)rows[0]["chains"] == back && (int?)rows[1]["chains"] == front
            && (int?)two["chains"] == back + front && two["neighbours"]?.Type == JTokenType.Null && x.Ops.ClothBlock(k).Chains.Count == 2,
            "IH2: two parts: one entry «Hair physics», two rows in the order given, chains summed (" + (int?)two["chains"] + "), neighbours null", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "undo" }, "IH2: undo the two");
        c.Check(x.Ops.ClothBlock(k).Chains.Count == 0 && x.Cloth.ChainInstanceOf(k, C55Back) == null && x.Cloth.ChainInstanceOf(k, C55Front) == null,
            "IH2 (IU2's reply side): after the undo no entry and no instance at once");

        C51Refused(c, new { cmd = "hair.use", key = k, part = C55Back, parts = new[] { C55Front } }, "bad_args", "part or parts", "IH2: part and parts together");
        C51Refused(c, new { cmd = "hair.use", key = k }, "bad_args", "part", "IH2: neither part nor parts");
        C51Refused(c, new { cmd = "hair.use", key = k, parts = new string[0] }, "bad_args", null, "IH2: parts empty");
        C51Refused(c, new { cmd = "hair.use", key = k, part = "hair:nope" }, "bad_args", "hair:", "IH2: a part key that names no part");
        C51Refused(c, new { cmd = "hair.use", key = k, part = "acc:" + new string('0', 32) }, "not_found", null, "IH2: a part the character does not wear");
        if (none != null) C51Refused(c, new { cmd = "hair.use", key = k, part = none }, "not_found", null, "IH2: a worn part without chains (" + none + ")");
        C51Refused(c, new { cmd = "hair.use", key = x.Folder, part = C55Back }, "wrong_kind", null, "IH2: a folder");
        C51Refused(c, new { cmd = "hair.use", key = k, parts = new[] { C55Back, "acc:" + new string('0', 32) } }, "not_found", null, "IH2: two parts, one not worn: all or nothing");
        // a cloth part is refused (the top has chains on the skirt bones)
        int topChains = parts.Where(p => (string)p["part"] == x.Part).Select(p => (int?)p["chains"] ?? 0).DefaultIfEmpty(0).Max();
        c.Ok(new { cmd = "cloth.use", key = k, part = x.Part, renderer = x.Renderer, undo = false }, "IH2: the top as cloth");
        if (topChains > 0) C51Refused(c, new { cmd = "hair.use", key = k, part = x.Part }, "bad_args", "cloth", "IH2: a cloth part (" + x.Part + ", " + topChains + " chains)");
        else c.Warn("IH2: the top has no chains: the refusal of a cloth part is not checked");
        c.Ok(new { cmd = "cloth.use", key = k, part = x.Part, on = false, undo = false }, "IH2: the top back");

        // a saved definition (cloth.def.save of a chain part) gives a new entry its neighbours
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, undo = false }, "IH2: back hair on");
        var ch = x.Cloth.ChainInstanceOf(k, C55Back);
        var pick = C55PickPair(ch, out int strandCount, out var rulePairs);
        if (!c.Check(pick.a != null, "IH2: a pair of strands of the back hair to edit (Present: " + strandCount + " strands, the rule's " + rulePairs.Count + " pairs; op " + pick.op + ")")) return;
        c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op = pick.op, a = pick.a, b = pick.b, undo = false }, "IH2: a pair edited (" + pick.op + ")");
        var save = c.Ok(new { cmd = "cloth.def.save", key = k, part = C55Back, name = "c55 back" }, "IH2: cloth.def.save of the chain part");
        var def = c.Ok(new { cmd = "cloth.def.list" }, "IH2: cloth.def.list");
        var drow = (def["rows"] as JArray)?.OfType<JObject>().FirstOrDefault(r => (int?)r["no"] == (int?)save["no"]);
        c.Check((int?)save["no"] > 0 && drow != null && (string)drow["key"]?["renderer"] == "" && (int?)drow["key"]?["vertices"] == 0,
            "IH2: a part-level row (renderer \"\", vertices 0) in the store (Present: row " + (int?)save["no"] + ")", Ctx.Short(drow?.ToString(Formatting.None)));
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false, undo = false }, "IH2: off");
        var taken = c.Ok(new { cmd = "hair.use", key = k, part = C55Back, undo = false }, "IH2: on again: takes the store's definition");
        var pairs = (taken["neighbours"]?["pairs"] as JArray)?.OfType<JArray>().Select(p => p.Select(v => (string)v).ToArray()).ToList() ?? new List<string[]>();
        c.Check((string)taken["neighbours"]?["rule"] == "definition" && C55Has(pairs, pick.a, pick.b) == (pick.op == "add") && pairs.Count == rulePairs.Count + (pick.op == "add" ? 1 : -1)
            && x.Ops.ClothBlock(k).Chains[0].Neighbours != null,
            "IH2: the new entry holds the store's neighbours: rule definition, the pair " + pick.a + " / " + pick.b + " " + (pick.op == "add" ? "added" : "removed") + " (" + pairs.Count + " pairs; the rule's " + rulePairs.Count + ")", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false, undo = false }, "IH2: off (clean)");
        C51ClearStore(c);
    }

    // ---------------------------------------------------------------- IH3: cloth.status's sharedChainBones (IG5)

    static void C55Shared(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var before = c.Ok(new { cmd = "cloth.status", key = k }, "IH3: cloth.status before");
        c.Check(C51Members(before).SequenceEqual(C55Returns["cloth.status"]) && (before["sharedChainBones"] as JArray)?.Count == 0, "IH3: no cloth: sharedChainBones empty", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "cloth.use", key = k, part = x.Part, renderer = x.Renderer, undo = false }, "IH3: the top's " + x.Renderer + " as cloth");
        var st = c.Ok(new { cmd = "cloth.status", key = k }, "IH3: cloth.status with the top");
        var rows = (st["sharedChainBones"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var b = rows.FirstOrDefault(r => (string)r["renderer"] == C55SharedRenderer);
        c.Check(b != null && C51Members(b).SequenceEqual(C55SharedRow) && (string)b["key"] == k && (string)b["part"] == x.Part && (b["bones"] as JArray)?.Count > 0
            && rows.All(r => (string)r["renderer"] != x.Renderer),
            "IH3 (IG5): sharedChainBones names " + C55SharedRenderer + " for " + x.Part + " (Present: " + rows.Count + " rows; its bones " + string.Join(", ", C55Strs(b?["bones"])) + "); not the cloth's own renderer",
            Ctx.Short(st["sharedChainBones"]?.ToString(Formatting.None)));
        var every = c.Ok(new { cmd = "cloth.status" }, "IH3: cloth.status of every character");
        c.Check((every["sharedChainBones"] as JArray)?.Count == rows.Count, "IH3: without key: the same rows");
        c.Ok(new { cmd = "cloth.use", key = k, part = x.Part, on = false, undo = false }, "IH3: the top back");
        var after = c.Ok(new { cmd = "cloth.status", key = k }, "IH3: cloth.status after");
        c.Check((after["sharedChainBones"] as JArray)?.Count == 0, "IH3: no cloth again: empty");
    }

    // ---------------------------------------------------------------- IH4: hair.set

    static void C55Set(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new { shape = 1.5 } }, "not_found", null, "IH4: a part not under hair physics");
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, undo = false }, "IH4: back hair on");
        var set = C51Entry(c, x, new { cmd = "hair.set", key = k, part = C55Back, values = new { shape = 1.5, damping = 1 } }, StudioOps.Labels.HairPhysics, "IH4: hair.set shape 1.5");
        c.Check(C55Strs(set["changed"]).SequenceEqual(new[] { "shape" }) && x.Cloth.ChainInstanceOf(k, C55Back)?.Values.Shape == 1.5f,
            "IH4: changed names what changed (damping at its default does not); the instance acts with it", Ctx.Short(c.LastText));
        int ends = 0, refused = 0;
        foreach (var name in C55ValueNames)
        {
            var row = ClothValues.Row(name, ClothValueScope.Chain);
            if (!c.Check(row != null, "IH4: " + name + " is a chain value")) continue;
            if (row.Type == ClothValueType.Bool)
            {
                c.Ok(new { cmd = "hair.set", key = k, part = C55Back, values = new Dictionary<string, object> { [name] = false }, undo = false }, "IH4: " + name + " false");
                c.Ok(new { cmd = "hair.set", key = k, part = C55Back, values = new Dictionary<string, object> { [name] = true }, undo = false }, "IH4: " + name + " true");
                C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new Dictionary<string, object> { [name] = 2 } }, "bad_args", name, "IH4: " + name + " 2 (another form)");
                ends += 2; refused++;
                continue;
            }
            foreach (var v in new[] { row.Min, row.Max })
            {
                c.Ok(new { cmd = "hair.set", key = k, part = C55Back, values = new Dictionary<string, object> { [name] = v }, undo = false }, "IH4: " + name + " " + v.ToString(CultureInfo.InvariantCulture) + " (an end)");
                ends++;
            }
            foreach (var v in new[] { row.Min - 0.01f, row.Max + 0.01f })
            {
                C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new Dictionary<string, object> { [name] = v } }, "bad_args", ClothFindings.Limit,
                    "IH4: " + name + " " + v.ToString(CultureInfo.InvariantCulture) + " (past an end)");
                refused++;
            }
        }
        c.Info("IH4: " + ends + " ends accepted, " + refused + " values refused");
        var back = new Dictionary<string, object>();
        foreach (var name in C55ValueNames) back[name] = null;
        c.Ok(new { cmd = "hair.set", key = k, part = C55Back, values = back, undo = false }, "IH4: every value null");
        var e = x.Ops.ClothBlock(k).Chains[0];
        c.Check(e.Values.IsEmpty || C55ValueNames.All(n => !e.Values.Has(n)), "IH4: null takes every value back to its default: none left in the entry", e.Values.ToJObject().ToString(Formatting.None));
        C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new { shape = 2, angle = 9 } }, "bad_args", ClothFindings.Limit, "IH4: all or nothing (shape 2 with angle 9)");
        c.Check(!x.Ops.ClothBlock(k).Chains[0].Values.Has(ClothValues.Shape), "IH4: the shape of a refused call is not kept");
        C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new { chainReach = 0.25 } }, "bad_args", "chainReach", "IH4: 7.1's chainReach is no value");
        C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new { voxel = 0.035 } }, "bad_args", null, "IH4: a scene value");
        C51Refused(c, new { cmd = "hair.set", key = k, part = C55Back, values = new { } }, "bad_args", null, "IH4: no value");
        // a dragged value: two edits with one merge key make one entry (the panel's slider)
        int n0 = W1UndoCount(c);
        var o = new ExecuteOptions { MergeKey = "c55.drag", Label = StudioOps.Labels.HairPhysics };
        var r1 = x.Ops.HairSet(k, C55Back, new JObject { ["shape"] = 1.2 }, o);
        var r2 = x.Ops.HairSet(k, C55Back, new JObject { ["shape"] = 1.4 }, o);
        c.Check(r1.Ok && r2.Ok && W1UndoCount(c) == n0 + 1 && x.Cloth.ChainInstanceOf(k, C55Back)?.Values.Shape == 1.4f,
            "IH4 (IU1): a dragged value (two edits, one merge key): one entry, the last value (Present: 2 edits)", (W1UndoCount(c) - n0) + " entries");
        c.Ok(new { cmd = "undo" }, "IH4: undo the drag");
        c.Check(!x.Ops.ClothBlock(k).Chains[0].Values.Has(ClothValues.Shape), "IH4: one undo takes the whole drag back");
        n0 = W1UndoCount(c);
        c.Ok(new { cmd = "hair.set", key = k, part = C55Back, values = new { shape = 1.3 } }, "IH4: shape 1.3");
        var reset = x.Ops.HairReset(k, C55Back);
        c.Check(reset.Ok && W1UndoCount(c) == n0 + 2 && W1TopLabel(c) == StudioOps.Labels.HairPhysics && !x.Ops.ClothBlock(k).Chains[0].Values.Has(ClothValues.Shape),
            "IH4: «Reset values» (HairReset): one entry «Hair physics», the values gone");
        c.Check(x.Ops.HairReset(k, C55Back).Ok && W1UndoCount(c) == n0 + 2, "IH4: «Reset values» with nothing set: no entry");
    }

    // ---------------------------------------------------------------- IH5: hair.status

    static void C55Status(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        c.Ok(new { cmd = "hair.use", key = k, part = C55Front, undo = false }, "IH5: front hair on (back is on)");
        var hs = C51Ok(c, x, new { cmd = "hair.status", key = k }, "IH5: hair.status");
        c.Check(C51Members(hs).SequenceEqual(C55Returns["hair.status"]), "IH5: hair.status: rows, wind", string.Join(", ", C51Members(hs)));
        var rows = (hs["rows"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var b = rows.FirstOrDefault(r => (string)r["part"] == C55Back);
        var inst = x.Cloth.ChainInstanceOf(k, C55Back);
        c.Check(rows.Count == 2 && b != null && C51Members(b).SequenceEqual(C51HairRow) && (string)b["key"] == k && (string)b["ref"] == inst?.Entry?.Ref && (int?)b["chains"] == inst?.Chains.Count
            && (int?)b["particles"] == inst?.Particles && (bool?)b["missing"] == false && (int?)b["carries"] == inst?.Carries && b["lastCarry"] != null,
            "IH5: two rows; the back hair's members in order, its ref, chains, particles, carries " + (int?)b?["carries"] + " = the instance's", Ctx.Short(b?.ToString(Formatting.None)));
        var values = b?["values"] as JObject;
        c.Check(values != null && C51Members(values).SequenceEqual(C55ValueNames) && (double?)values["shape"] == 1.0 && (double?)values["lateral"] == 0.5 && (double?)values["windResponse"] == 15
            && (bool?)values["collideBody"] == true, "IH5: values: the 14 as they act, in the table's order (defaults shape 1, lateral 0.5, windResponse 15)", Ctx.Short(values?.ToString(Formatting.None)));
        c.Check(new[] { "field", "fitted", "pending", "off" }.Contains((string)b?["body"]) && b?["garments"]?.Type == JTokenType.Integer && b?["insideGarment"]?.Type == JTokenType.Integer
            && b?["findings"] is JArray && (b?["neighbours"] is JObject || b?["neighbours"]?.Type == JTokenType.Null),
            "IH5: body " + (string)b?["body"] + ", garments " + (int?)b?["garments"] + ", insideGarment " + (int?)b?["insideGarment"] + ", findings " + string.Join(", ", C55Strs(b?["findings"])));
        var wind = hs["wind"] as JObject;
        c.Check(wind != null && C51Members(wind).SequenceEqual(C55WindMembers) && (double?)wind["speed"] == 0, "IH5: wind: its 9 members, speed 0 (off)", Ctx.Short(wind?.ToString(Formatting.None)));
        var f = c.Ok(new { cmd = "hair.status", key = k, part = C55Front }, "IH5: hair.status of the front hair");
        c.Check((f["rows"] as JArray)?.Count == 1 && (string)f["rows"]?[0]?["part"] == C55Front, "IH5: part filters the rows");
        var all = c.Ok(new { cmd = "hair.status" }, "IH5: hair.status of every character");
        c.Check((all["rows"] as JArray)?.Count == 2, "IH5: without key: BR-Chan's 2 rows");
        C51Refused(c, new { cmd = "hair.status", key = k, part = "hair:nope" }, "bad_args", "hair:", "IH5: a part key that names no part");
        c.Fails(new { cmd = "hair.status", key = x.Folder }, "wrong_kind", "IH5: a folder");

        // a part change leaves the entry missing (kept), the part back revives it (IS5's command side)
        string cur = (string)C30Value(c, k, "chara.hair.front.item");
        string other = C30OtherRow(c, k, "chara.hair.front.item", cur);
        if (!c.Check(other != null, "IH5: another vanilla front hair (Present: " + other + ")")) return;
        string block = x.Ops.ClothBlock(k).ToJson();
        c.Ok(new { cmd = "chara.edit.item", key = k, path = "chara.hair.front.item", @ref = other }, "IH5: the front hair changed to " + other);
        x.App.Runtime.ApplyNow();
        var m = (c.Ok(new { cmd = "hair.status", key = k, part = C55Front }, "IH5: hair.status after the change")["rows"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var mr = m.FirstOrDefault(r => (string)r["ref"] != other);
        c.Check(mr != null && (bool?)mr["missing"] == true && (int?)mr["chains"] == 0 && C55Strs(mr["findings"]).Contains(ChainFindings.Missing) && x.Ops.ClothBlock(k).ToJson() == block,
            "IH5: the entry of the old ref is missing (kept, chains 0, hair.missing) and the block unchanged (Present: " + m.Count + " rows)", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "undo" }, "IH5: undo the change");
        x.App.Runtime.ApplyNow();
        var back = (c.Ok(new { cmd = "hair.status", key = k, part = C55Front }, "IH5: hair.status after the undo")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check(back != null && (bool?)back["missing"] == false && (int?)back["chains"] > 0, "IH5: the part worn again: the entry acts again (chains " + (int?)back?["chains"] + ")");
        c.Ok(new { cmd = "hair.use", key = k, part = C55Front, on = false, undo = false }, "IH5: front off");
    }

    // ---------------------------------------------------------------- IH6: hair.wind

    static double C55Speed(C51Fix x) => x.Ops.ClothWorldBlock?.Wind?.Speed ?? 0f;

    static void C55Wind(Ctx c, C51Fix x)
    {
        var w = C51Entry(c, x, new { cmd = "hair.wind", speed = 30, yaw = 90 }, StudioOps.Labels.HairWind, "IH6: hair.wind speed 30, yaw 90");
        var wind = w["wind"] as JObject;
        c.Check(C51Members(w).SequenceEqual(new[] { "wind" }) && wind != null && C51Members(wind).SequenceEqual(C55WindMembers) && (double?)wind["speed"] == 30 && (double?)wind["yaw"] == 90
            && x.Ops.ClothWorldBlock?.Wind?.Speed == 30f, "IH6: the reply's wind, the scene's block", Ctx.Short(c.LastText));
        var lim = new (string name, object value)[] { ("speed", 201), ("yaw", 361), ("pitch", -91), ("gust", 1.1), ("gustPeriod", 0.4), ("turbulence", 1.1), ("scale", 0.9), ("seed", 65536), ("over", 61) };
        foreach (var (name, value) in lim)
            C51Refused(c, new Dictionary<string, object> { ["cmd"] = "hair.wind", ["speed"] = 10, [name] = value }, "bad_args", ClothFindings.Limit, "IH6: " + name + " " + value + " (past its limit)");
        C51Refused(c, new { cmd = "hair.wind", map = "yes" }, "bad_args", null, "IH6: map as text");
        C51Refused(c, new { cmd = "hair.wind" }, "bad_args", null, "IH6: nothing to set");
        C51Refused(c, new { cmd = "hair.wind", speed = 50, gust = 2 }, "bad_args", ClothFindings.Limit, "IH6: all or nothing");
        c.Check(x.Ops.ClothWorldBlock?.Wind?.Speed == 30f, "IH6: the refused call kept nothing (speed 30)");
        c.Ok(new Dictionary<string, object> { ["cmd"] = "hair.wind", ["speed"] = null, ["yaw"] = null, ["undo"] = false }, "IH6: speed and yaw null");
        c.Check(x.Ops.ClothWorldBlock == null || x.Ops.ClothWorldBlock.Wind == null || x.Ops.ClothWorldBlock.Wind.IsEmpty, "IH6: null back to the defaults: no wind in the scene's block");

        // a timed ramp (IW5's C half): a Timeline event hair.wind {speed: 60, over: 2}; half-way at t + 1 within 1e-3, no history entry
        var pb = x.App.Runtime.GetPart<TimelinePlayback>();
        if (!c.Check(pb != null, "IH6: the playback")) return;
        c.Ok(new { cmd = "timeline.build", duration = 4, tracks = new object[0], play = false, events = new object[] { new { t = 0.1, @do = (object)new { cmd = "hair.wind", speed = 60, over = 2 } } } },
            "IH6: a Timeline with hair.wind {speed: 60, over: 2} at 0.1");
        int entries = W1UndoCount(c);
        int ended0 = x.Ops.WindRamp?.Ended ?? 0;
        double s0 = C55Speed(x);
        c.Ok(new { cmd = "timeline.play" }, "IH6: play");
        int frames = 0;
        while (x.Ops.WindRamp == null && frames < 200) { x.App.Frame(Dt); frames++; }
        var ramp = x.Ops.WindRamp;
        if (!c.Check(ramp != null, "IH6: the timed call started a ramp (after " + frames + " frames)")) return;
        double t0 = ramp.Start;
        c.Info("IH6: the ramp began at scene time " + t0.ToString("R", CultureInfo.InvariantCulture) + "; the first frame after it reads " + C55Speed(x).ToString("R", CultureInfo.InvariantCulture));
        var clock = x.App.Runtime.Clock;
        while (clock.Time - t0 < 1.0 - 1e-6 && frames < 400) { x.App.Frame(Dt); frames++; }
        double half = C55Speed(x), at = clock.Time - t0;
        c.Check(Math.Abs(half - 30.0) <= 1e-3 && Math.Abs(at - 1.0) < 1e-4 && s0 == 0,
            "IH6 (IW5): at t + " + at.ToString("F6", CultureInfo.InvariantCulture) + " s the speed is " + half.ToString("R", CultureInfo.InvariantCulture) + " (30 within 1e-3; it was " + s0 + " before the call)");
        while (x.Ops.WindRamp != null && frames < 800) { x.App.Frame(Dt); frames++; }
        c.Check(C55Speed(x) == 60.0 && x.Ops.WindRamp == null && ramp.Ended == ended0 + 1 && W1UndoCount(c) == entries,
            "IH6: the ramp ends at 60 exactly; the timed call made no history entry (Present: the speed moved 0 -> 60)", C55Speed(x) + " " + (W1UndoCount(c) - entries) + " entries");
        c.Ok(new { cmd = "timeline.stop" }, "IH6: stop");
        c.Ok(new { cmd = "timeline.clear", undo = false }, "(the Timeline goes)");
        c.Ok(new Dictionary<string, object> { ["cmd"] = "hair.wind", ["speed"] = null, ["undo"] = false }, "(the wind back)");

        // a recorded ramp: one entry «Wind» at the call, the start values at once, the target at its end; a pause holds it, scene.step steps it
        c.Ok(new { cmd = "scene.pause", paused = true }, "IH6: pause (every bridge call runs a frame)");
        int n0 = W1UndoCount(c);
        var rr = c.Ok(new { cmd = "hair.wind", speed = 10, over = 1 }, "IH6: hair.wind {speed: 10, over: 1} (recorded, paused)");
        c.Check(W1UndoCount(c) == n0 + 1 && W1TopLabel(c) == StudioOps.Labels.HairWind && C55Speed(x) == 0 && (double?)rr["wind"]?["speed"] == 10 && x.Ops.WindRamp != null,
            "IH6: one entry «Wind» at the call; the block shows the start (0) while the reply names the target (10)", C55Speed(x) + "");
        x.App.Frame(Dt); x.App.Frame(Dt);
        double held = C55Speed(x);
        c.Ok(new { cmd = "scene.step", n = 30, dt = Dt }, "IH6: scene.step 30");
        double stepped = C55Speed(x);
        c.Check(held == 0 && Math.Abs(stepped - 5.0) <= 0.02, "IH6: a pause holds the ramp (" + held + "), 30 steps of 1/60 s take it half-way (" + stepped.ToString("R", CultureInfo.InvariantCulture) + ")");
        c.Ok(new { cmd = "scene.step", n = 40, dt = Dt }, "IH6: scene.step 40");
        c.Ok(new { cmd = "scene.pause", paused = false }, "IH6: run");
        c.Check(C55Speed(x) == 10 && x.Ops.WindRamp == null && W1UndoCount(c) == n0 + 1, "IH6: the end: 10, still one entry");
        c.Ok(new { cmd = "undo" }, "IH6: undo the ramp's entry");
        c.Check(C55Speed(x) == 0, "IH6: undo gives the wind before the call (0)");
        // an undo stops a running ramp
        int cancelled = ramp.Cancelled;
        c.Ok(new { cmd = "hair.wind", speed = 50, over = 5 }, "IH6: a long ramp");
        x.App.Frame(Dt); x.App.Frame(Dt); x.App.Frame(Dt);
        c.Ok(new { cmd = "undo" }, "IH6: undo while it runs");
        x.App.Frame(Dt); x.App.Frame(Dt);
        c.Check(x.Ops.WindRamp == null && ramp.Cancelled == cancelled + 1 && C55Speed(x) == 0, "IH6: the undo stops the ramp; the wind stays at its value before the call (0)", C55Speed(x) + "");
    }

    // ---------------------------------------------------------------- IH7: hair.paint

    static int[] C55PaintOf(C51Fix x, string root, string channel) => x.Ops.ClothBlock(x.Chara).Chains.FirstOrDefault(e => e.Part == C55Back)?.PaintOf(root)?.Get(channel);

    static void C55Paint(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var ch = x.Cloth.ChainInstanceOf(k, C55Back);
        if (!c.Check(ch != null && ch.Particles > 0, "IH7: the back hair under hair physics (Present: " + ch?.Particles + " particles)")) return;
        var pos = new Vector3[ch.Particles];
        ch.ReadPositions(pos);
        // the particle with the most others within 0.05 (the list form's control), never a root
        int best = -1, bestN = -1;
        for (int q = 0; q < pos.Length; q++)
        {
            if (ch.IsRoot(q)) continue;
            int n = ch.ParticlesNear(pos[q], 0.05f).Count;
            if (n > bestN) { bestN = n; best = q; }
        }
        var p0 = pos[best];
        float r = 0.3f;
        var near = ch.ParticlesNear(p0, r);
        var paint = C51Entry(c, x, new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x, p0.y, p0.z }, radius = r, shape = 150, op = "set" }, StudioOps.Labels.HairPaintShape,
            "IH7: hair.paint shape 150 set, radius 0.3");
        int painted = (int?)paint["painted"] ?? -1;
        var rootsIn = near.Select(t => t.Root).Distinct().ToList();
        bool exact = true;
        foreach (var root in ch.Chains.Select(cc => cc.RootName).Distinct())
        {
            var a = C55PaintOf(x, root, ClothPaintedChain.ShapeName);
            int n = ch.ParticleCountOf(root);
            for (int i = 0; i < n; i++)
            {
                bool want = near.Any(t => t.Root == root && t.Index == i);
                int v = a != null && i < a.Length ? a[i] : 100;
                exact &= want ? v == 150 : v == 100;
            }
        }
        c.Check(painted == near.Count && painted > 0 && exact && C51Members(paint).SequenceEqual(new[] { "painted" }),
            "IH7 (IP1): the radius only: " + painted + " points within 0.3 painted 150, every other point unpainted (" + ch.Particles + " points, " + rootsIn.Count + " chains reached)", Ctx.Short(c.LastText));
        var add = c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x, p0.y, p0.z }, radius = r, shape = 10, op = "add" }, "IH7: shape add 10");
        var t0 = near[0];
        c.Check((int?)add["painted"] == near.Count && C55PaintOf(x, t0.Root, ClothPaintedChain.ShapeName)?[t0.Index] == 160, "IH7: add: 150 + 10 = 160");
        int n1 = W1UndoCount(c);
        var ang = c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x, p0.y, p0.z }, radius = r, angle = 10, op = "add" }, "IH7: angle add 10");
        float mapped = ch.MappedAngle(t0.Particle);
        int want0 = Math.Max(0, Math.Min(180, (int)Math.Round(mapped + 10f, MidpointRounding.AwayFromZero)));
        c.Check(W1UndoCount(c) == n1 + 1 && W1TopLabel(c) == StudioOps.Labels.HairPaintAngle && C55PaintOf(x, t0.Root, ClothPaintedChain.AngleName)?[t0.Index] == want0,
            "IH7: angle add from unpainted starts at the mapped movable angle (" + mapped.ToString("R", CultureInfo.InvariantCulture) + " + 10 -> " + want0 + "); one entry «Paint movable angle»");
        c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x, p0.y, p0.z }, radius = r, angle = 30, op = "set", undo = false }, "IH7: angle set 30");
        c.Check(C55PaintOf(x, t0.Root, ClothPaintedChain.AngleName)?[t0.Index] == 30, "IH7 (IP3): angle set 30");
        c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x, p0.y, p0.z }, radius = r, angle = 0, op = "erase", undo = false }, "IH7: angle erase");
        c.Check(C55PaintOf(x, t0.Root, ClothPaintedChain.AngleName) == null && C55PaintOf(x, t0.Root, ClothPaintedChain.ShapeName)?[t0.Index] == 160,
            "IH7 (IP4): erase takes the angle arrays away; the shape stays (160)");
        // refusals
        var at0 = new[] { p0.x, p0.y, p0.z };
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = 0.01, shape = 150, op = "set" }, "bad_args", ClothFindings.Limit, "IH7: radius 0.01");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = 3, shape = 150, op = "set" }, "bad_args", ClothFindings.Limit, "IH7: radius 3");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, shape = 401, op = "set" }, "bad_args", ClothFindings.Limit, "IH7: shape 401");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, shape = -401, op = "add" }, "bad_args", ClothFindings.Limit, "IH7: shape add -401");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, angle = 181, op = "set" }, "bad_args", ClothFindings.Limit, "IH7: angle 181");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, shape = 150, angle = 30, op = "set" }, "bad_args", "shape or angle", "IH7: both channels");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, op = "set" }, "bad_args", "shape or angle", "IH7: no channel");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = r, shape = 150 }, "bad_args", "op", "IH7: no op");
        C51Refused(c, new { cmd = "hair.paint", key = k, part = C55Front, at = at0, radius = r, shape = 150, op = "set" }, "not_found", null, "IH7: a part not under hair physics");
        int n2 = W1UndoCount(c);
        var far = c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = new[] { p0.x + 50f, p0.y, p0.z }, radius = 0.05, shape = 150, op = "set" }, "IH7: nothing within the radius");
        c.Check((int?)far["painted"] == 0 && W1UndoCount(c) == n2 && (far["warnings"] as JArray)?.Count > 0, "IH7: painted 0, no entry, a warning", Ctx.Short(c.LastText));

        // the paint tool's list form (the lead's 14:5x ruling): exactly the particles named, one entry
        var list = new List<ChainInstance.PaintTarget>();
        foreach (var t in ch.ParticlesNear(p0, 0.05f).OrderBy(t => t.Distance)) { if (list.Count < 3) list.Add(t); }
        if (list.Count < 3) for (int q = 0; q < ch.Particles && list.Count < 3; q++) if (!ch.IsRoot(q) && list.All(t => t.Particle != q)) list.Add(new ChainInstance.PaintTarget { Root = ch.Chains[ch.ChainOf(q)].RootName, Index = ch.LocalIndex(q), Particle = q });
        int at03 = ch.ParticlesNear(p0, 0.3f).Count, at2 = ch.ParticlesNear(p0, 2f).Count;   // the lead's ruling 17:4x: radius 2 (the brush's maximum), 0.05 and 0.3 printed
        c.Check(at2 > 3, "IH7: control: a radius call at the first one's position with radius 2 (the brush's maximum) reaches " + at2 + " points (more than 3; with radius 0.05: " + bestN + ", 0.3: " + at03 + ")");
        c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = 2, shape = 0, op = "erase", undo = false }, "IH7: shape erased everywhere");
        var before = ch.Chains.Select(cc => cc.RootName).Distinct().ToDictionary(root => root, root => (int[])C55PaintOf(x, root, ClothPaintedChain.ShapeName)?.Clone());
        int n3 = W1UndoCount(c);
        var lr = x.Ops.HairPaint(k, C55Back, list, ClothPaintedChain.ShapeName, StudioOps.HairPaintAdd, 10f, new ExecuteOptions { Label = StudioOps.Labels.HairPaintShape });
        int changed = 0, wrong = 0;
        foreach (var root in before.Keys)
        {
            var a = C55PaintOf(x, root, ClothPaintedChain.ShapeName);
            for (int i = 0; i < ch.ParticleCountOf(root); i++)
            {
                int v = a != null && i < a.Length ? a[i] : 100;
                var b0 = before[root];
                int bv = b0 != null && i < b0.Length ? b0[i] : 100;
                bool named = list.Any(t => t.Root == root && t.Index == i);
                if (named) { if (v == Math.Min(400, bv + 10)) changed++; else wrong++; }
                else if (v != bv) wrong++;
            }
        }
        c.Check(lr.Ok && lr.Value is int pc && pc == 3 && changed == 3 && wrong == 0 && W1UndoCount(c) == n3 + 1 && W1TopLabel(c) == StudioOps.Labels.HairPaintShape,
            "IH7 (IP's C part): the list form, 3 points add +10 %: exactly those 3 rose by 10, no other changed, one entry", "painted " + lr.Value + ", changed " + changed + ", others " + wrong);
        var bad = x.Ops.HairPaint(k, C55Back, new List<ChainInstance.PaintTarget> { new ChainInstance.PaintTarget { Root = "no such root", Index = 1 } }, ClothPaintedChain.ShapeName, StudioOps.HairPaintSet, 150f);
        c.Check(!bad.Ok && bad.Code == CommandCodes.BadArgs && W1UndoCount(c) == n3 + 1, "IH7: the list form refuses a root the part has not, nothing stored", bad.Message);
        var empty = x.Ops.HairPaint(k, C55Back, new List<ChainInstance.PaintTarget>(), ClothPaintedChain.ShapeName, StudioOps.HairPaintSet, 150f);
        c.Check(empty.Ok && empty.Value is int e0 && e0 == 0 && W1UndoCount(c) == n3 + 1, "IH7: the list form with no point: painted 0, no entry");
        c.Ok(new { cmd = "hair.paint", key = k, part = C55Back, at = at0, radius = 2, shape = 0, op = "erase", undo = false }, "(the paint goes)");
    }

    // ---------------------------------------------------------------- IH8: hair.neighbors

    static void C55Neighbours(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        int n0 = W1UndoCount(c);
        var list = c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op = "list" }, "IH8: list");
        c.Check(C51Members(list).SequenceEqual(C55Returns["hair.neighbors"]) && W1UndoCount(c) == n0 && list["pairs"] is JArray && list["rings"] is JArray,
            "IH8: list: rule " + (string)list["rule"] + ", " + (list["pairs"] as JArray)?.Count + " pairs, " + (list["rings"] as JArray)?.Count + " rings; no entry", Ctx.Short(c.LastText));
        var ch = x.Cloth.ChainInstanceOf(k, C55Back);
        var (a, b, op, back) = C55PickPair(ch, out int strandCount, out var rule);
        if (!c.Check(a != null, "IH8: a pair to edit (Present: " + strandCount + " strands, the rule's " + rule.Count + " pairs; op " + op + ")")) return;
        var ed = C51Entry(c, x, new { cmd = "hair.neighbors", key = k, part = C55Back, op, a, b }, StudioOps.Labels.HairNeighbours, "IH8: " + op + " " + a + " / " + b);
        var pairs = (ed["pairs"] as JArray)?.OfType<JArray>().Select(p => p.Select(v => (string)v).ToArray()).ToList() ?? new List<string[]>();
        c.Check((string)ed["rule"] == "definition" && pairs.Count == rule.Count + (op == "add" ? 1 : -1) && C55Has(pairs, a, b) == (op == "add")
            && x.Ops.ClothBlock(k).Chains.First(e => e.Part == C55Back).Neighbours != null,
            "IH8 (IL4's command side): rule definition, the rule's " + rule.Count + " pairs " + (op == "add" ? "and the new one" : "less one"), Ctx.Short(c.LastText));
        n0 = W1UndoCount(c);
        c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op, a, b }, "IH8: the same edit again");
        c.Check(W1UndoCount(c) == n0, "IH8: nothing changes: no entry");
        var rem = c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op = back, a, b }, "IH8: the edit taken back (" + back + ")");
        c.Check(W1UndoCount(c) == n0 + 1 && (string)rem["rule"] != "definition" && x.Ops.ClothBlock(k).Chains.First(e => e.Part == C55Back).Neighbours == null,
            "IH8: back: the set equals the rule's, the entry holds no definition (rule " + (string)rem["rule"] + ")");
        c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op, a, b, undo = false }, "IH8: the edit again");
        var reset = c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op = "reset" }, "IH8: reset");
        c.Check((string)reset["rule"] != "definition" && W1TopLabel(c) == StudioOps.Labels.HairNeighbours, "IH8: reset: back to the rule (" + (string)reset["rule"] + ")");
        n0 = W1UndoCount(c);
        c.Ok(new { cmd = "hair.neighbors", key = k, part = C55Back, op = "reset" }, "IH8: reset again");
        c.Check(W1UndoCount(c) == n0, "IH8: reset with no definition: no entry");
        C51Refused(c, new { cmd = "hair.neighbors", key = k, part = C55Back, op = "add", a, b = "no/such#tip" }, "not_found", "no strand", "IH8: an unknown strand");
        C51Refused(c, new { cmd = "hair.neighbors", key = k, part = C55Back, op = "add", a, b = a }, "bad_args", "two different", "IH8: a strand with itself");
        C51Refused(c, new { cmd = "hair.neighbors", key = k, part = C55Back, op = "add", a }, "bad_args", null, "IH8: no b");
        C51Refused(c, new { cmd = "hair.neighbors", key = k, part = C55Back, op = "swap" }, "bad_args", null, "IH8: an op that is none");
        C51Refused(c, new { cmd = "hair.neighbors", key = k, part = C55Front, op = "list" }, "not_found", null, "IH8: a part not under hair physics");
    }

    // ---------------------------------------------------------------- IH9: compare, state, no device

    static void C55CompareState(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var ch = x.Cloth.ChainInstanceOf(k, C55Back);
        if (!c.Check(ch != null, "IH9: the back hair under hair physics")) return;
        string sha = W1DocSha(c);
        int n0 = W1UndoCount(c);
        var g = C51Ok(c, x, new { cmd = "hair.compare", key = k, part = C55Back, show = "game" }, "IH9: hair.compare game");
        x.App.Runtime.ApplyNow();
        int hs2 = ch.Chains.Count(d => !d.Foundation);
        c.Check((string)g["show"] == "game" && ch.ShowGame && !ch.Active && hs2 == ch.Chains.Count && hs2 > 0 && W1UndoCount(c) == n0 && W1DocSha(c) == sha,
            "IH9: game: the part's " + hs2 + " HS2 chains run, the instance stands down; no entry, the document unchanged");
        c.Ok(new { cmd = "hair.compare", key = k, part = C55Back, show = "physics" }, "IH9: hair.compare physics");
        c.Check(!ch.ShowGame && ch.Chains.All(d => d.Foundation), "IH9: physics: the chains back under hair physics");
        c.Ok(new { cmd = "hair.compare", key = k, part = C55Back, show = "game" }, "IH9: game again");
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back }, "IH9: hair.use clears it");
        c.Check(!x.Cloth.ChainInstanceOf(k, C55Back).ShowGame, "IH9: after hair.use the part shows hair physics");
        C51Refused(c, new { cmd = "hair.compare", key = k, part = C55Back, show = "both" }, "bad_args", null, "IH9: a show that is none");
        C51Refused(c, new { cmd = "hair.compare", key = k, part = C55Front, show = "game" }, "not_found", null, "IH9: compare a part not under hair physics");

        x.App.Frame(Dt); x.App.Frame(Dt);
        ch = x.Cloth.ChainInstanceOf(k, C55Back);
        var s = C51Ok(c, x, new { cmd = "hair.state", key = k, part = C55Back }, "IH9: hair.state");
        var pts = (s["particles"] as JArray)?.OfType<JArray>().ToList() ?? new List<JArray>();
        var own = new Vector3[ch.Particles];
        ch.ReadPositions(own);
        bool same = pts.Count == own.Length;
        for (int i = 0; same && i < own.Length; i++)
            same = Math.Abs((double)pts[i][0] - own[i].x) < 1e-6 && Math.Abs((double)pts[i][1] - own[i].y) < 1e-6 && Math.Abs((double)pts[i][2] - own[i].z) < 1e-6;
        c.Check(C51Members(s).SequenceEqual(C55Returns["hair.state"]) && same && pts.Count > 0 && new[] { "field", "fitted", "pending", "off" }.Contains((string)s["body"])
            && s["insideGarment"] is JArray && s["asleep"]?.Type == JTokenType.Boolean,
            "IH9: hair.state: the instance's " + pts.Count + " points as last solved, body " + (string)s["body"] + ", garments " + (int?)s["garments"] + ", insideGarment " + (s["insideGarment"] as JArray)?.Count,
            Ctx.Short(c.LastText));
        C51Refused(c, new { cmd = "hair.state", key = k, part = C55Front }, "not_found", null, "IH9: the state of a part not under hair physics");
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false, undo = false }, "IH9: back off");
    }

    // (R-C, the lead's 17:4x note) hair.riding: points whose rest segment is shorter than their contact distance ride on their parent's target
    static void C55Riding(Ctx c, C51Fix x)
    {
        string k = x.Chara;
        var b = C51Ok(c, x, new { cmd = "hair.use", key = k, part = C55Back }, "IH5r: BR-Chan's back hair on");
        var fb = C55Strs(b["findings"]);
        var chb = x.Cloth.ChainInstanceOf(k, C55Back);
        c.Check(chb != null && chb.Riding == 0 && !fb.Any(f => f.StartsWith(ChainFindings.Riding, StringComparison.Ordinal)),
            "IH5r: BR-Chan's back hair: no point rides (Riding " + chb?.Riding + "), no hair.riding finding", string.Join(", ", fb));
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false, undo = false }, "IH5r: back off");
        string cur = (string)C30Value(c, k, "chara.hair.back.item");
        c.Ok(new { cmd = "chara.edit.item", key = k, path = "chara.hair.back.item", @ref = ChainTest.Straight2 }, "IH5r: the back hair «Straight2»");
        x.App.Runtime.ApplyNow();
        var s = C51Ok(c, x, new { cmd = "hair.use", key = k, part = C55Back }, "IH5r: «Straight2» on");
        var ch = x.Cloth.ChainInstanceOf(k, C55Back);
        var row = (c.Ok(new { cmd = "hair.status", key = k, part = C55Back }, "IH5r: hair.status")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
        string want = ChainFindings.Riding + ": " + (ch?.Riding ?? -1).ToString(CultureInfo.InvariantCulture);
        c.Check(ch != null && ch.Riding > 0 && C55Strs(s["findings"]).Contains(want) && C55Strs(row?["findings"]).Contains(want),
            "IH5r: «Straight2»: " + want + " in hair.use's and hair.status's findings, the instance's count (Present: " + ch?.Particles + " points)", Ctx.Short(c.LastText));
        c.Ok(new { cmd = "hair.use", key = k, part = C55Back, on = false, undo = false }, "IH5r: off");
        c.Ok(new { cmd = "chara.edit.item", key = k, path = "chara.hair.back.item", @ref = cur, undo = false }, "IH5r: the back hair back (" + cur + ")");
        x.App.Runtime.ApplyNow();
    }

    static void C55Headless(Ctx c, C51Fix x)
    {
        var missing = C55Hair.Where(n => !x.Answered.Contains(n)).ToList();
        c.Check(missing.Count == 0, "IH9: every one of the 8 answered ok in this run (graphics device " + SystemInfo.graphicsDeviceType + ")", string.Join(", ", missing));
    }

    // ---------------------------------------------------------------- IY2: the test plugin reads the chains; its sphere moves them

    static Vector3[] C55ReadAll(ChainInstance ch)
    {
        var p = new Vector3[ch.Particles];
        ch.ReadPositions(p);
        return p;
    }

    static void C55Plugin(Ctx c)
    {
        if (!C37Stage(c)) return;
        if (!File.Exists(Path.Combine(C37Dir, ClothProbeGuid, "manifest.json")) && !C51ClothProbe(c)) return;
        var (app, _) = C37Host(c);
        try
        {
            var entry = C51ProbeEntry(c);
            if (!c.Check((string)entry?["state"] == "loaded", "IY2: the cloth probe is loaded", Ctx.Short(entry?.ToString()))) return;
            var x = new C51Fix { App = app };
            x.Chara = C30Load(c, c.FemaleRel, "female", "IY2: chara.load");
            x.Folder = app.Session.AddFolder().NewIds[0];
            app.Runtime.ApplyNow();
            if (x.Chara == null) return;
            c.Ok(new { cmd = "chara.motion", key = x.Chara, physics = true, paused = false, undo = false }, "IY2: physics on, running");
            c.Ok(new { cmd = "hair.use", key = x.Chara, part = C55Back, undo = false }, "IY2: the back hair under hair physics");
            c.Frames(60);
            var hs = (c.Ok(new { cmd = "hair.status", key = x.Chara }, "IY2: hair.status")["rows"] as JArray)?.OfType<JObject>().FirstOrDefault();
            var chains = (c.Ok(new { cmd = "clothprobe.chains", key = x.Chara }, "IY2: clothprobe.chains")["chains"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            c.Check(chains.Count == 1 && (string)chains[0]["part"] == C55Back && (int?)chains[0]["particles"] == (int?)hs?["particles"] && (int?)chains[0]["particles"] > 0
                && (int?)chains[0]["chains"] == (int?)hs?["chains"], "IY2: ICloth.Chains equals hair.status (Present: " + (int?)chains.FirstOrDefault()?["particles"] + " points)", Ctx.Short(c.LastText));
            var ch = app.Runtime.GetPart<ClothPart>().ChainInstanceOf(x.Chara, C55Back);
            var rd = c.Ok(new { cmd = "clothprobe.readchain", key = x.Chara, part = C55Back }, "IY2: clothprobe.readchain");
            var few = c.Ok(new { cmd = "clothprobe.readchain", key = x.Chara, part = C55Back, size = 2 }, "IY2: into 2");
            var nobody = c.Ok(new { cmd = "clothprobe.readchain", key = x.Chara, part = C55Front }, "IY2: a part not under hair physics");
            var own = C55ReadAll(ch);
            var first = rd["first"] as JArray;
            c.Check((int?)rd["count"] == ch.Particles && (int?)few["count"] == 2 && (int?)nobody["count"] == 0 && first != null && (float)first[0] == own[0].x && (float)first[2] == own[0].z,
                "IY2: ReadChain writes every point as the instance holds it, as many as fit, 0 for no instance", (int?)rd["count"] + " / " + (int?)few["count"] + " / " + (int?)nobody["count"]);
            // a sphere following the folder, put at the last point of the first chain, moves the chain
            int tip = 0;
            for (int q = 0; q < ch.Particles; q++) if (ch.ChainOf(q) == 0) tip = q;
            c.Frames(30);
            var a = C55ReadAll(ch);
            double drift = 0;
            c.Frames(30);
            var a2 = C55ReadAll(ch);
            for (int i = 0; i < a.Length; i++) drift = Math.Max(drift, (a2[i] - a[i]).magnitude);
            var at = a2[tip];
            c.Ok(new { cmd = "obj.transform", key = x.Folder, pos = new[] { at.x, at.y, at.z }, undo = false }, "IY2: the folder at the first chain's last point");
            var add = c.Ok(new { cmd = "clothprobe.collider", shape = "Sphere", radius = 0.3, follow = x.Folder }, "IY2: a sphere that follows the folder");
            c.Frames(30);
            var b = C55ReadAll(ch);
            double moved = 0;
            for (int i = 0; i < b.Length; i++) moved = Math.Max(moved, (b[i] - a2[i]).magnitude);
            c.Check((bool?)add["added"] == true && moved > 0.02, "IY2: the plugin's sphere moves the chain by more than 0.02 (Present: " + moved.ToString("R", CultureInfo.InvariantCulture)
                + "; the same 30 frames without it moved it " + drift.ToString("R", CultureInfo.InvariantCulture) + ")", b.Length + " points");
            c.Ok(new { cmd = "clothprobe.remove" }, "IY2: clothprobe.remove");
        }
        finally { c.Dispose(app); }
    }
}
