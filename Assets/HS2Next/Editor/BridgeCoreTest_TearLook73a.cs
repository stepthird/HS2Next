// C54: the commands and the operations of the look of torn clothes (Phase 7.3a package C, QH1, QH4's listing, QH5) in an
// edit-mode test host, headless: the clothed SFW target BR-Chan with her top as cloth and her bottom not, standing still (physics and look off, the idle row
// stopped), plain animations only. QH1 the 4 names, group cloth, Since 1.4.0, experimental, flags, the timeout, the help texts, the totals and the two new history
// labels; the arguments, defaults, replies and their order; one entry per operation with its label, undo and redo giving the scene document back to the byte;
// the refusals (limits, part keys, a garment that is not cloth for cloth.damage and cloth.mend, add / remove / clear together, a point off the garment, busy while
// a damage set runs, busy while the character plays); every command answered with no graphics device. QH4's listing: the commands' listing gained exactly the 4
// lines of Phase73aNames since 73f's close, the Api's two listings nothing. QH5: the settings cloth.lookRefreshMs and cloth.shotRayMs in the key list, the key
// table and their defaults, the options studio.shotHoles and studio.shotHoleSize (millimetres) and their label rows. The operations of the panel and the tool
// through StudioOps (a preset, «Same look for all garments», the «Weak spots» stroke, the tool's small «Cut» click) each make their one entry. Every check that
// compares no difference prints what shows the compared thing is there. C judges what the commands answer and store; how the look draws and where a damage set
// tears are R's rows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using HS2Next.Api.Bridge;
using HS2Next.App;
using HS2Next.App.Commands;
using HS2Next.App.Setup;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using OptionDefs = HS2Next.UI.Core.OptionDefs;
using OptionKind = HS2Next.UI.Core.OptionKind;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class BridgeCoreTest
{
    static readonly string[] C54Names = { "cloth.look", "cloth.damage", "cloth.holes", "cloth.mend" };
    static readonly string[] C54Defers = { "cloth.damage" };
    const int C54Total = 313, C54Experimental = 155, C54Parity = 111;
    /// <summary>The commit 7.3a starts from (73f closed): the surface listings are diffed against it.</summary>
    const string C54SurfaceBase = "099b605b";

    static readonly Dictionary<string, (string name, object value)[]> C54Args = new Dictionary<string, (string, object)[]>
    {
        ["cloth.look"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("values", null), ("on", null) },
        ["cloth.damage"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("amount", null), ("level", null), ("seed", null) },
        ["cloth.holes"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("add", null), ("remove", null), ("clear", false) },
        ["cloth.mend"] = new (string, object)[] { ("key", null), ("part", null), ("renderer", null), ("points", null), ("radius", null) },
    };

    static readonly Dictionary<string, string[]> C54Returns = new Dictionary<string, string[]>
    {
        ["cloth.look"] = new[] { "part", "renderer", "on", "values", "holes", "torn", "mark" },
        // (F1, the lead's ruling R1 of 2026-11-13, a restated pin) the reply lost frayHems: a click never changes «Fray the hems»
        ["cloth.damage"] = new[] { "seed", "rips", "tears", "holes", "pieces", "smallHoles", "skipped", "open" },
        ["cloth.holes"] = new[] { "holes", "merged" },
        ["cloth.mend"] = new[] { "mended", "holes", "dependents" },
    };
    static readonly string[] C54Required =
    {
        "cloth.look:key", "cloth.look:part", "cloth.damage:key", "cloth.damage:part", "cloth.holes:key", "cloth.holes:part", "cloth.mend:key", "cloth.mend:part",
        "cloth.mend:points", "cloth.mend:radius",
    };
    static readonly string[] C54LookValues = { "frayWidth", "threads", "threadPitch", "threadLength", "ragged", "raggedSize", "edgeTint", "edgeBand", "frayHems", "seed" };
    static readonly string[] C54Hole = { "at", "r", "seed", "from" };
    static readonly string[] C54Marks = { "on", "off", ClothFindings.LookShader, ClothFindings.LookSubstitute, ClothFindings.LookUnreadable };

    static void C54(Ctx c)
    {
        c.Info("C54: graphics device " + SystemInfo.graphicsDeviceType + ", Burst for cloth " + ClothPart.BurstEnabled);
        C54Registration(c);
        C54Surface(c);
        C54Settings(c);
        var app = c.Host();
        var x = new C53Fix { App = app };
        x.Chara = C30Load(c, c.FemaleRel, "female", "QH: BR-Chan");
        app.Runtime.ApplyNow();
        if (!c.Check(x.Chara != null, "QH: the fixture (BR-Chan)")) return;
        if (!C54Parts(c, x)) return;
        try
        {
            C54Errors(c, x);
            C54Look(c, x);
            C54Holes(c, x);
            C54Damage(c, x);
            C54Mend(c, x);
            C54WeakSpots(c, x);
            C54Busy(c, x);
            C54Plays(c, x);
            C54Headless(c, x);
        }
        finally
        {
            var b = x.Cloth?.Busy(x.Chara) ?? ClothBusy.None;
            if (b == ClothBusy.Session || b == ClothBusy.Relax) x.Cloth.CancelSession(x.Chara);
            c.Dispose(app);
        }
        C54FirstHole(c);
    }

    // ---------------------------------------------------------------- helpers

    static string C54N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>A raggedness that is not the default (the default moved to 0.10 with G's bench; the lead's ruling after C54's second run).</summary>
    static double C54Ragged => Math.Round(ClothValues.DefaultRagged + 0.02, 4);

    /// <summary>The worn renderer's key (cloth or not) from the runtime's worn list.</summary>
    static ClothGarmentKey C54Worn(C53Fix x, string part, string renderer) =>
        x.Cloth.Worn(x.Chara).First(p => p.Part == part).Renderers.First(r => r.Renderer == renderer).Key;

    /// <summary>
    /// A point on a garment that is not cloth: its renderer's vertices skinned on the CPU (the graphics device is Null here, so BakeMesh does not skin), the one of
    /// the largest z among those within the middle third of its height (its front).
    /// </summary>
    static Vector3 C54SkinnedFront(C53Fix x, string renderer)
    {
        var root = x.App.Runtime.FindChara(x.Chara)?.Root;
        var r = root == null ? null : root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == renderer);
        var m = r?.sharedMesh;
        if (m == null || !m.isReadable) return Vector3.zero;
        var v = m.vertices;
        var bw = m.boneWeights;
        var bp = m.bindposes;
        var bones = r.bones;
        var mats = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++) mats[i] = bones[i] != null && i < bp.Length ? bones[i].localToWorldMatrix * bp[i] : r.transform.localToWorldMatrix;
        var w = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            if (bw.Length != v.Length) { w[i] = r.transform.TransformPoint(v[i]); continue; }
            var b = bw[i];
            w[i] = mats[b.boneIndex0].MultiplyPoint3x4(v[i]) * b.weight0 + mats[b.boneIndex1].MultiplyPoint3x4(v[i]) * b.weight1
                + mats[b.boneIndex2].MultiplyPoint3x4(v[i]) * b.weight2 + mats[b.boneIndex3].MultiplyPoint3x4(v[i]) * b.weight3;
        }
        float lo = w.Min(p => p.y), hi = w.Max(p => p.y);
        return w.Where(p => p.y >= lo + (hi - lo) / 3 && p.y <= lo + 2 * (hi - lo) / 3).OrderByDescending(p => p.z).ThenBy(p => p.x).First();
    }

    static JObject C54Read(Ctx c, C53Fix x, string part, string what) =>
        C53Ok(c, x, new { cmd = "cloth.look", key = x.Chara, part, renderer = part == x.BottomPart ? x.Bottom : x.Top }, what);

    static int C54HoleCount(Ctx c, C53Fix x, string part) =>
        (int?)c.Call(new { cmd = "cloth.look", key = x.Chara, part, renderer = part == x.BottomPart ? x.Bottom : x.Top })["holes"] ?? -1;

    static int C54Ops(Ctx c, C53Fix x) =>
        (int?)(c.Call(new { cmd = "cloth.tears", key = x.Chara, part = x.Part })["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["operations"] ?? -1;

    // ---------------------------------------------------------------- QH1: registration

    static void C54Registration(Ctx c)
    {
        var app = c.Host();
        var reg = app.BridgeServices.Commands;
        var names = CoreCommands.Phase73aNames.ToList();
        c.Check(names.SequenceEqual(C54Names), "QH1: Phase73aNames = the 4 commands of the spec, in order", string.Join(", ", names));
        c.Check(names.All(CoreCommands.AllNames.Contains) && names.All(n => !CoreCommands.ParityNames.Contains(n)) && !names.Any(CoreCommands.Phase71Names.Contains)
            && !names.Any(CoreCommands.Phase72Names.Contains) && !names.Any(CoreCommands.Phase73Names.Contains), "QH1: all in CoreCommands.AllNames, none a parity name, none of 7.1's, 7.2's or 7.3's");
        var bad = new List<string>();
        foreach (var n in names)
        {
            var s = reg.Find(n);
            if (s == null) { bad.Add(n + ": not registered"); continue; }
            if (s.Owner != BridgeOwners.Core) bad.Add(n + ": owner " + s.Owner);
            if (s.Group != "cloth") bad.Add(n + ": group " + s.Group);
            if (s.Since != "1.4.0") bad.Add(n + ": since " + s.Since);
            if ((s.Flags & CommandFlags.Experimental) == 0) bad.Add(n + ": not experimental");
            if ((s.Flags & CommandFlags.ReadOnly) != 0) bad.Add(n + ": read flag");
            if ((s.Flags & CommandFlags.Mutates) == 0) bad.Add(n + ": mutates flag");
            if (((s.Flags & CommandFlags.Defers) != 0) != C54Defers.Contains(n)) bad.Add(n + ": defers flag");
            if (string.IsNullOrEmpty(s.Summary) || !s.Summary.EndsWith(".", StringComparison.Ordinal)) bad.Add(n + ": summary");
            if (s.Args.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": an argument without a doc");
            if (s.Returns.Any(a => string.IsNullOrEmpty(a.Doc))) bad.Add(n + ": a reply member without a doc");
            if (s.Examples.Count == 0 || s.Examples.Any(e => (string)JObject.Parse(e)["cmd"] != n)) bad.Add(n + ": example");
            if (s.Aliases.Count > 0) bad.Add(n + ": an alias");
            if (s.Name != n) bad.Add(n + ": found as " + s.Name);
            string text = s.Summary + " " + string.Join(" ", s.Args.Select(a => a.Doc)) + " " + string.Join(" ", s.Returns.Select(a => a.Doc));
            if (text.Contains("_HS2Tear") || text.Contains("_HS2_TEAR")) bad.Add(n + ": a shader name in its help");
        }
        c.Check(bad.Count == 0, "QH1: owner core, group cloth, Since 1.4.0, experimental, mutates, defers on cloth.damage only, a summary, argument and reply docs, an example, no alias, no shader name",
            string.Join("; ", bad));
        c.Check(reg.Find("cloth.damage")?.DefaultTimeoutSec == 180, "QH1: cloth.damage, which runs over frames, waits up to 180 s", (reg.Find("cloth.damage")?.DefaultTimeoutSec ?? 0) + "");
        foreach (var kv in C54Args)
        {
            var got = reg.Find(kv.Key)?.Args.ToList() ?? new List<HS2Next.Api.Bridge.FieldSpec>();
            c.Check(got.Select(a => a.Name).SequenceEqual(kv.Value.Select(a => a.name)), "QH1: " + kv.Key + ": the arguments of the spec, in order", string.Join(", ", got.Select(a => a.Name)));
            string defaults = JsonConvert.SerializeObject(got.Select(a => a.Default)), want = JsonConvert.SerializeObject(kv.Value.Select(a => a.value));
            c.Check(defaults == want, "QH1: " + kv.Key + ": the defaults of the spec", defaults);
        }
        foreach (var kv in C54Returns)
        {
            var got = reg.Find(kv.Key)?.Returns.Select(a => a.Name).ToList() ?? new List<string>();
            c.Check(got.SequenceEqual(kv.Value), "QH1: " + kv.Key + ": the reply's members of the spec, in order", string.Join(", ", got));
        }
        var required = names.SelectMany(n => reg.Find(n).Args.Where(a => a.Required).Select(a => n + ":" + a.Name)).ToList();
        c.Check(required.SequenceEqual(C54Required), "QH1: the required arguments", string.Join(", ", required));
        var live = reg.Specs.Where(s => s.Owner == BridgeOwners.Core || s.Owner == BridgeOwners.Bridge).ToList();
        int exp = live.Count(s => (s.Flags & CommandFlags.Experimental) != 0);
        c.Check(live.Count == C54Total && exp == C54Experimental && CoreCommands.ParityNames.Count == C54Parity,
            "QH1: " + C54Total + " commands, " + C54Experimental + " experimental, " + C54Parity + " parity", live.Count + " / " + exp + " / " + CoreCommands.ParityNames.Count);
        foreach (var n in names)
        {
            var h = c.Call(app, new { cmd = "help", name = n });
            c.Check(h.Value<bool?>("ok") == true && (string)h["command"]?["name"] == n, "QH1: help describes " + n, Ctx.Short(c.LastText));
        }
        var hg = c.Call(app, new { cmd = "help", group = "cloth" });
        var listed = (hg["commands"] as JArray)?.OfType<JObject>().Select(o => (string)o["name"]).ToList() ?? new List<string>();
        c.Check(C54Names.All(listed.Contains) && C53Names.All(listed.Contains) && C52Names.All(listed.Contains) && C51Cloth.All(listed.Contains)
            && listed.Count == C54Names.Length + C53Names.Length + C52Names.Length + C51Cloth.Length,
            "QH1: help {group: cloth} lists the 4, 7.3's 10, 7.2's 10 and 7.1's 16 (Present: " + listed.Count + ")", string.Join(", ", listed));
        c.Dispose(app);

        // the two new history labels: the operations', the UI's mirror; distinct from every label before them
        var labels = new[]
        {
            (StudioOps.Labels.ClothLook, HS2Next.UI.Core.OpLabels.ClothLook, "Tear look"), (StudioOps.Labels.ClothWeakSpots, HS2Next.UI.Core.OpLabels.ClothWeakSpots, "Weak spots"),
        };
        var two = labels.Select(l => l.Item1).ToList();
        var before = StudioOps.Labels.All.Where(l => !two.Contains(l)).ToList();
        foreach (var (op, ui, en) in labels)
            c.Check(op == ui && op == en && StudioOps.Labels.All.Count(l => l == op) == 1 && HS2Next.UI.Core.OpLabels.All.Count(l => l == op) == 1 && !before.Contains(op),
                "QH1: «" + op + "»: the operations' and the UI's label, once in each table, distinct from the " + before.Count + " labels before 7.3a");
    }

    // QH4's listing (the surface diff, 7.3's OH7 form): since 73f's close the Api's two listings gained and lost nothing, the commands' listing gained exactly the
    // 4 lines of Phase73aNames and lost none. (7.4, as C53's OH7) The Unity listing gained exactly the lines of the read of chains (C55ApiLines) and the commands'
    // listing the 5 names of 7.4 (C55Names)
    static void C54Surface(Ctx c)
    {
        foreach (var name in new[] { "HS2Next.Api.surface.txt", "HS2Next.Api.Unity.surface.txt" })
        {
            string rel = "Tools/api/" + name;
            int lines = File.Exists(Path.Combine(ContentSettings.ProjectRoot, rel)) ? File.ReadAllLines(Path.Combine(ContentSettings.ProjectRoot, rel)).Length : 0;
            var d = C54SurfaceDiff(rel);
            bool unity = name == "HS2Next.Api.Unity.surface.txt";
            int want = unity ? C55ApiAdded : 0;
            int chainLines = d == null ? 0 : d.Value.added.Count(l => C55ApiLines.Any(k => l.StartsWith(k, StringComparison.Ordinal)));
            c.Check(lines > 0 && d != null && d.Value.added.Count == want && chainLines == want && d.Value.removed.Count == 0,
                "QH4: " + name + " since " + C54SurfaceBase + ": " + (unity ? "exactly the " + want + " lines of 7.4's read of chains added" : "0 lines added") + ", 0 removed (Present: " + lines + " lines)",
                d == null ? "git diff gave no answer" : "added " + d.Value.added.Count + ", removed " + d.Value.removed.Count + ": " + string.Join(" | ", d.Value.added.Concat(d.Value.removed).Take(3)));
        }
        var cd = C54SurfaceDiff("Tools/api/commands.surface.json");
        var all = C54Names.Concat(C55Names).ToList();
        var named = cd == null ? new List<string>() : all.Where(n => cd.Value.added.Count(l => l.Contains("\"" + n + "\"")) == 1).ToList();
        c.Check(cd != null && cd.Value.removed.Count == 0 && cd.Value.added.Count == all.Count && named.Count == all.Count,
            "QH4: commands.surface.json since " + C54SurfaceBase + ": exactly " + all.Count + " lines added, one for each of Phase73aNames and 7.4's C55Names, 0 removed (Present: " + named.Count + " names in the added lines)",
            cd == null ? "git diff gave no answer" : "added " + cd.Value.added.Count + ", removed " + cd.Value.removed.Count + ": " + string.Join(" | ", cd.Value.added.Take(3)));
    }

    static (List<string> added, List<string> removed)? C54SurfaceDiff(string rel)
    {
        var psi = new ProcessStartInfo("git", "diff --no-color --no-ext-diff -U0 " + C54SurfaceBase + " -- " + rel)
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

    // ---------------------------------------------------------------- QH5: settings and options

    static void C54Settings(Ctx c)
    {
        foreach (var (key, def, lo, hi, below, above) in new (string, JToken, JToken, JToken, JToken, JToken)[]
        {
            ("cloth.lookRefreshMs", 250, 50, 2000, 49, 2001), ("cloth.shotRayMs", 1.0, 0.2, 10.0, 0.19, 10.5),
        })
        {
            bool listed = SettingsKeys.App.Contains(key);
            bool row = SettingsSchema.TryGet(key, out var d);
            bool Bad(JToken v) { try { SettingsSchema.Validate(d, v); return false; } catch (FormatException) { return true; } }
            c.Check(listed && row && d.Default != null && JToken.DeepEquals(d.Default, def) && !Bad(def) && !Bad(lo) && !Bad(hi) && Bad(below) && Bad(above),
                "QH5: " + key + ": in the keys the runtime reads and in the key table, default " + def + ", " + lo + " to " + hi + " (" + below + " and " + above + " refused)",
                listed + " " + row + " " + d?.Default);
        }
        c.Check(AppSettings.ClothLookRefreshMsDefault == 250 && AppSettings.ClothShotRayMsDefault == 1f && ClothLook.RefreshMs == AppSettings.ClothLookRefreshMsDefault,
            "QH5: cloth.lookRefreshMs's default reaches the runtime (ClothLook.RefreshMs " + ClothLook.RefreshMs + ")");
        string ex = File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, "Config", "settings.example.json"));
        var o = JObject.Parse(ex);
        c.Check((int?)o.SelectToken("cloth.lookRefreshMs") == 250 && (double?)o.SelectToken("cloth.shotRayMs") == 1.0 && o.SelectToken("ui.studio.shotHoles")?.Type == JTokenType.Boolean
            && (bool)o.SelectToken("ui.studio.shotHoles") && (double?)o.SelectToken("ui.studio.shotHoleSize") == 5 && ((string)o["_comment_cloth"]).Contains("cloth.lookRefreshMs")
            && ((string)o["_comment_cloth"]).Contains("cloth.shotRayMs") && ((string)o["_comment_ui"]).Contains("studio.shotHoleSize (the radius of a shot's hole in millimetres"),
            "QH5: Config/settings.example.json: cloth.lookRefreshMs 250, cloth.shotRayMs 1.0, ui.studio.shotHoles true, ui.studio.shotHoleSize 5 (mm), each named in its comment line");
        var holes = OptionDefs.TryGet(OptionDefs.StudioShotHoles, out var h) ? h : null;
        var size = OptionDefs.TryGet(OptionDefs.StudioShotHoleSize, out var z) ? z : null;
        c.Check(holes != null && holes.Kind == OptionKind.Bool && Equals(holes.Default, true) && holes.Section == "rendering"
            && size != null && size.Kind == OptionKind.Float && Convert.ToDouble(size.Default, CultureInfo.InvariantCulture) == 5 && size.Min == 1 && size.Max == 20 && size.Section == "rendering",
            "QH5: the options studio.shotHoles (bool, true) and studio.shotHoleSize (millimetres, 5, 1 to 20), both on the Options page's rendering section");
        string tsv = File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, "Assets", "HS2Next", "Resources", "UI", "L10n", "strings.tsv"));
        var tb = HS2Next.UI.Core.L10nTable.Parse(tsv);
        c.Check(tb.Cell("option.studio.shotHoles", "en") == "Shots make holes in clothes" && tb.Cell("option.studio.shotHoleSize", "en") == "Shot hole size (mm)"
            && !string.IsNullOrWhiteSpace(tb.Cell("option.studio.shotHoles", "ja")) && !string.IsNullOrWhiteSpace(tb.Cell("option.studio.shotHoleSize", "zh-Hans")),
            "QH5: the two options' label rows (en «Shots make holes in clothes», «Shot hole size (mm)»; ja and zh-Hans not empty)");
        C54ShotSettings(c);
    }

    /// <summary>QH5's runtime side of the shot holes: cloth.shotRayMs's default in ClothShotHoles.RayMs; without the UI the options' defaults (on, 5 mm = 0.05 units).</summary>
    static void C54ShotSettings(Ctx c)
    {
        c.Check(ClothShotHoles.RayMs == AppSettings.ClothShotRayMsDefault, "QH5: cloth.shotRayMs's default reaches the runtime (ClothShotHoles.RayMs " + C54N(ClothShotHoles.RayMs) + ")");
        c.Check(ClothShotHoles.On && Math.Abs(ClothShotHoles.Size - 0.05f) < 1e-6f, "QH5: without the UI the shot holes keep their defaults: on, radius 0.05 units (5 mm); that a shot makes holes or not with the option on or off is R2's QG rows",
            ClothShotHoles.On + " " + C54N(ClothShotHoles.Size));
    }

    // ---------------------------------------------------------------- the worn parts

    static bool C54Parts(Ctx c, C53Fix x)
    {
        c.Ok(new { cmd = "chara.motion", key = x.Chara, physics = false, look = false, undo = false }, "QH: physics and look off");
        c.Ok(new { cmd = "chara.anime", key = x.Chara, group = 19, category = 0, no = 0, time = 0f, speed = 0f, undo = false }, "QH: the idle row at t 0, stopped");
        var parts = c.Ok(new { cmd = "cloth.parts", key = x.Chara }, "QH: cloth.parts of BR-Chan");
        var rows = (parts["parts"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
        var top = rows.FirstOrDefault(p => (string)p["part"] == x.Part && (string)p["renderer"] == C52TopRenderer && p.Value<bool?>("readable") == true);
        var bottom = rows.FirstOrDefault(p => (string)p["part"] == x.BottomPart && (string)p["renderer"] == C52BottomRenderer && p.Value<bool?>("readable") == true);
        if (!c.Check(top != null && bottom != null, "QH: BR-Chan wears the top " + C52TopRenderer + " and the bottom " + C52BottomRenderer, Ctx.Short(c.LastText))) return false;
        x.Top = (string)top["renderer"];
        x.Bottom = (string)bottom["renderer"];
        c.Ok(new { cmd = "cloth.use", key = x.Chara, part = x.Part, renderer = x.Top, undo = false }, "QH: the top as cloth (7.1's cloth.use); the bottom stays a plain garment");
        x.App.Runtime.ApplyNow();
        return c.Check(x.Cloth.Instance(x.Chara, x.TopKey) != null && x.Ops.ClothBlock(x.Chara).Parts.All(e => e.Part != x.BottomPart), "QH: the top's instance is built, the bottom has no cloth entry");
    }

    // ---------------------------------------------------------------- QH1: refusals that need no session

    static void C54Errors(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part, bot = x.BottomPart;
        var at = C52Arr(C53Front(x, x.TopKey));
        var far = C52Arr(C53Front(x, x.TopKey) + new Vector3(0, 30f, 0));
        C52Refused(c, new { cmd = "cloth.look", key = k, part = "clothes:nope" }, "bad_args", "clothes:", "QH1: cloth.look of a part key that names no part");
        C52Refused(c, new { cmd = "cloth.look", key = k, part = "hair:back" }, "bad_args", "hair", "QH1: cloth.look of hair");
        C52Refused(c, new { cmd = "cloth.look", key = k, part = top, renderer = "nope" }, "not_found", null, "QH1: cloth.look of a renderer the part has not");
        var unnamed = c.Fails(new { cmd = "cloth.look", key = k, part = top }, "bad_args", "QH1: cloth.look of a part with several worn renderers and none named");
        var cands = (unnamed["detail"]?["candidates"] as JArray)?.Select(t => (string)t).ToList() ?? new List<string>();
        c.Check(((string)unnamed["error"] ?? "").Contains("name one") && cands.Contains(x.Top) && cands.Count > 1, "QH1: the refusal asks to name one and lists the renderers (Present: "
            + cands.Count + " candidates)", Ctx.Short(c.LastText));
        C52Refused(c, new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { ["nope"] = 1 } }, "bad_args", null, "QH1: cloth.look of a value that is none");
        C52Refused(c, new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { [ClothValues.FrayWidth] = ClothValues.MaxFrayWidth + 0.1 } }, "bad_args", ClothFindings.Limit,
            "QH1: cloth.look over the frayWidth limit (" + C54N(ClothValues.MaxFrayWidth + 0.1) + ")");
        C52Refused(c, new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { [ClothValues.TearRuns] = false } }, "bad_args", null, "QH1: cloth.look of a cloth part's value (tearRuns)");
        C52Refused(c, new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, on = true, values = new JObject { [ClothValues.LookOn] = true } }, "bad_args", null, "QH1: cloth.look with on and values.look");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at } }, clear = true }, "bad_args", null, "QH1: cloth.holes with add and clear");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new object[0] }, "bad_args", ClothFindings.Limit, "QH1: cloth.holes with an empty add");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = Enumerable.Repeat(new { at }, 65).ToArray() }, "bad_args", ClothFindings.Limit, "QH1: cloth.holes adding 65");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at, radius = 0.5 } } }, "bad_args", ClothFindings.Limit, "QH1: cloth.holes over the radius limit (0.3)");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at, seed = 0 } } }, "bad_args", ClothFindings.Limit, "QH1: cloth.holes with seed 0");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at, size = 1 } } }, "bad_args", null, "QH1: cloth.holes with a member a hole has not");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at = far } } }, "bad_args", "no surface", "QH1: cloth.holes at a point off the garment");
        C52Refused(c, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, remove = new[] { 5 } }, "not_found", null, "QH1: cloth.holes removing a hole the garment has not");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = top, amount = 0 }, "bad_args", ClothFindings.Limit, "QH1: cloth.damage of amount 0");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = top, amount = 1.5 }, "bad_args", ClothFindings.Limit, "QH1: cloth.damage of amount 1.5");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = top, amount = 0.5, level = "heavy" }, "bad_args", null, "QH1: cloth.damage with amount and level");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = top, level = "extreme" }, "bad_args", null, "QH1: cloth.damage of a level that is none");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = top, seed = 0 }, "bad_args", null, "QH1: cloth.damage with seed 0");
        C52Refused(c, new { cmd = "cloth.damage", key = k, part = bot }, "not_found", "has no cloth on", "QH1: cloth.damage of a garment that is not cloth (cloth.tear's refusal)");
        C52Refused(c, new { cmd = "cloth.mend", key = k, part = top, radius = 0.3 }, "bad_args", "points", "QH1: cloth.mend without points");
        C52Refused(c, new { cmd = "cloth.mend", key = k, part = top, points = new[] { at } }, "bad_args", "radius", "QH1: cloth.mend without radius");
        C52Refused(c, new { cmd = "cloth.mend", key = k, part = top, points = new[] { at }, radius = 3 }, "bad_args", ClothFindings.Limit, "QH1: cloth.mend over the radius limit (2)");
        C52Refused(c, new { cmd = "cloth.mend", key = k, part = top, points = Enumerable.Repeat(at, 1025).ToArray(), radius = 0.3 }, "bad_args", ClothFindings.Limit, "QH1: cloth.mend with 1025 points");
        C52Refused(c, new { cmd = "cloth.mend", key = k, part = bot, points = new[] { at }, radius = 0.3 }, "not_found", "has no cloth on", "QH1: cloth.mend of a garment that is not cloth");
        string item = W1AddItem(c, "QH1: an item");
        foreach (var req in new object[]
        {
            new { cmd = "cloth.look", key = item, part = top }, new { cmd = "cloth.damage", key = item, part = top }, new { cmd = "cloth.holes", key = item, part = top },
            new { cmd = "cloth.mend", key = item, part = top, points = new[] { at }, radius = 0.3 },
        })
            C52Refused(c, req, "wrong_kind", null, "QH1: " + (string)JObject.FromObject(req)["cmd"] + " of an item");
        c.Ok(new { cmd = "delete", keys = new[] { item }, undo = false }, "(the item goes)");
    }

    // ---------------------------------------------------------------- QH1: cloth.look, the presets, «Same look for all»

    static void C54Look(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part;
        var r = C54Read(c, x, top, "QH1: cloth.look of the top (a read)");
        C53Order(c, r, "cloth.look", "QH1: cloth.look", C54Returns["cloth.look"]);
        var v = r["values"] as JObject;
        c.Check(v != null && C47Members(v).SequenceEqual(C54LookValues) && (double?)v["frayWidth"] == (double)ClothValues.DefaultFrayWidth && (double?)v["edgeTint"] == (double)ClothValues.DefaultEdgeTint
            && (int?)v["seed"] == ClothValues.LookSeedOf(top, x.Top) && r.Value<bool?>("on") == true && (int?)r["holes"] == 0 && r.Value<bool?>("torn") == false && (string)r["mark"] == "off",
            "QH1: cloth.look: {part, renderer, on, values, holes, torn, mark}; values in the spec's order at the «Bold» defaults, the seed the renderer's own (Present: frayWidth "
            + (double?)v?["frayWidth"] + ", seed " + (int?)v?["seed"] + "); on; 0 holes; not torn; mark off (no tear state)", Ctx.Short(r.ToString(Formatting.None)));

        var set = new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { [ClothValues.FrayWidth] = 0.15, [ClothValues.EdgeTint] = -0.3 } };
        var s = C53Entry(c, x, x.TopKey, set, StudioOps.Labels.ClothLook, "QH1: cloth.look sets frayWidth 0.15 and edgeTint -0.3");
        c.Check(Math.Abs(((double?)s["values"]?["frayWidth"] ?? 0) - 0.15) < 1e-6 && Math.Abs(((double?)s["values"]?["edgeTint"] ?? 0) + 0.3) < 1e-6,
            "QH1: cloth.look: the reply holds the values set", Ctx.Short(s.ToString(Formatting.None)));
        int n = W1UndoCount(c);
        string doc = W1DocSha(c);
        C53Ok(c, x, set, "QH1: cloth.look of the same values again");
        c.Check(W1UndoCount(c) == n && W1DocSha(c) == doc, "QH1: the same values again: no entry, the document unchanged (Present: " + n + " entries)");
        var off = C53Entry(c, x, x.TopKey, new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, on = false }, StudioOps.Labels.ClothLook, "QH1: cloth.look on false");
        c.Check(off.Value<bool?>("on") == false, "QH1: cloth.look on false: the reply's on is false", Ctx.Short(off.ToString(Formatting.None)));
        c.Ok(new { cmd = "undo" }, "(on back)");
        c.Ok(new { cmd = "undo" }, "(the values back)");
        // a garment that is not cloth takes a look too
        var b = C53Entry(c, x, x.TopKey, new { cmd = "cloth.look", key = k, part = x.BottomPart, renderer = x.Bottom, values = new JObject { [ClothValues.Ragged] = C54Ragged } }, StudioOps.Labels.ClothLook,
            "QH1: cloth.look sets ragged " + C54N(C54Ragged) + " (not the default) on the bottom, which is not cloth");
        c.Check((string)b["renderer"] == x.Bottom && Math.Abs(((double?)b["values"]?["ragged"] ?? 0) - C54Ragged) < 1e-6 && (string)b["mark"] == "off",
            "QH1: the bottom's look holds the value; mark off (no tear state)", Ctx.Short(b.ToString(Formatting.None)));
        c.Ok(new { cmd = "undo" }, "(the bottom's value back)");

        // the panel's «Fine» and «Bold», «Same look for all garments of {0}» (StudioOps)
        var tk = C54Worn(x, top, x.Top);
        C53Entry(c, x, tk, null, StudioOps.Labels.ClothLook, "QH1: «Fine» through StudioOps", false, () => x.Ops.UndressLookPreset(k, top, x.Top, ClothValues.PresetFine, x.User));
        var fine = x.Ops.UndressLookRead(k, top, x.Top).Value as UndressLookRow;
        c.Check(fine != null && fine.Values.FrayWidth == ClothValues.FineFrayWidth && fine.Values.ThreadPitch == ClothValues.FineThreadPitch && fine.Values.EdgeBand == ClothValues.FineEdgeBand,
            "QH1: «Fine» sets the preset's values (Present: frayWidth " + C54N(fine?.Values.FrayWidth ?? -1) + ")");
        var copied = x.Ops.UndressLookCopy(k, top, x.Top, x.User);
        x.App.Runtime.ApplyNow();
        var bl = x.Ops.UndressLookRead(k, x.BottomPart, x.Bottom).Value as UndressLookRow;
        c.Check(copied.Ok && copied.Value is int changedN && changedN >= 1 && W1TopLabel(c) == StudioOps.Labels.ClothLook && bl != null && bl.Values.FrayWidth == ClothValues.FineFrayWidth
            && bl.Values.Seed == ClothValues.LookSeedOf(x.BottomPart, x.Bottom), "QH1: «Same look for all garments»: one entry «Tear look», the bottom takes the top's values and keeps its own seed (Present: "
            + (copied.Value ?? "null") + " garments changed)", copied.Code + " " + copied.Message);
        c.Ok(new { cmd = "undo" }, "(the copy undone)");
        c.Ok(new { cmd = "undo" }, "(«Fine» undone)");
        var back = C54Read(c, x, top, "QH1: cloth.look after the undos");
        c.Check((double?)back["values"]?["frayWidth"] == (double)ClothValues.DefaultFrayWidth && x.Ops.ClothBlock(k).Looks.Count == 0,
            "QH1: the undos leave no look entry (Present: frayWidth " + (double?)back["values"]?["frayWidth"] + ")");
    }

    // ---------------------------------------------------------------- QH1: cloth.holes and the tool's small «Cut» click

    static void C54Holes(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part, bot = x.BottomPart;
        var front = C53Front(x, x.TopKey, 0.45f);
        var add = C53Entry(c, x, x.TopKey, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at = C52Arr(front) } } }, StudioOps.Labels.ClothHole, "QH1: cloth.holes adds one on the top");
        C53Order(c, add, "cloth.holes", "QH1: cloth.holes", C54Returns["cloth.holes"]);
        var h0 = (add["holes"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check((add["holes"] as JArray)?.Count == 1 && h0 != null && C47Members(h0).SequenceEqual(C54Hole) && (h0["at"] as JArray)?.Count == 3 && Math.Abs(((double?)h0["r"] ?? 0) - 0.05) < 1e-6
            && (long?)h0["seed"] == 1 && (string)h0["from"] == ClothSmallHole.FromTool && add.Value<bool?>("merged") == false,
            "QH1: cloth.holes: {holes: [{at, r, seed, from}], merged}: one hole of radius 0.05 (the default), seed 1 (1 + its index), from tool, not merged", Ctx.Short(add.ToString(Formatting.None)));
        var look = C54Read(c, x, top, "QH1: cloth.look after the hole");
        c.Check((int?)look["holes"] == 1 && C54Marks.Contains((string)look["mark"]), "QH1: cloth.look counts the hole; its mark is one of " + string.Join(", ", C54Marks) + " (Present: mark "
            + (string)look["mark"] + ")", Ctx.Short(look.ToString(Formatting.None)));
        c.Info("C54: the top's mark with a small hole: " + (string)look["mark"] + "; warnings " + Ctx.Short((look["warnings"] as JArray)?.ToString(Formatting.None) ?? "none"));
        var rm = C53Entry(c, x, x.TopKey, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, remove = new[] { 0 } }, StudioOps.Labels.ClothMend, "QH1: cloth.holes removes it");
        c.Check((rm["holes"] as JArray)?.Count == 0, "QH1: cloth.holes remove: no hole left", Ctx.Short(rm.ToString(Formatting.None)));
        int n = W1UndoCount(c);
        string doc = W1DocSha(c);
        var none = C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, clear = true }, "QH1: cloth.holes clear with no hole");
        c.Check(W1UndoCount(c) == n && W1DocSha(c) == doc && (none["holes"] as JArray)?.Count == 0, "QH1: clear with no hole: no entry, the document unchanged (Present: " + n + " entries)");

        // the bottom, which is not cloth: a hole of its own size and seed, read back, cleared
        var bf = C54SkinnedFront(x, x.Bottom);
        if (!c.Check(bf != Vector3.zero, "QH1: Present: a point on the bottom's front, skinned on the CPU (" + C54N(bf.x) + ", " + C54N(bf.y) + ", " + C54N(bf.z) + ")")) return;
        var bk = C54Worn(x, bot, x.Bottom);
        var bh = C53Entry(c, x, bk, new { cmd = "cloth.holes", key = k, part = bot, renderer = x.Bottom, add = new[] { new { at = C52Arr(bf), radius = 0.03, seed = 9 } } }, StudioOps.Labels.ClothHole,
            "QH1: cloth.holes adds one on the bottom, which is not cloth");
        var b0 = (bh["holes"] as JArray)?.OfType<JObject>().FirstOrDefault();
        c.Check((bh["holes"] as JArray)?.Count == 1 && Math.Abs(((double?)b0?["r"] ?? 0) - 0.03) < 1e-6 && (long?)b0?["seed"] == 9, "QH1: the bottom's hole: radius 0.03 and seed 9 as asked",
            Ctx.Short(bh.ToString(Formatting.None)));
        c.Ok(new { cmd = "undo" }, "(the bottom's hole undone)");

        // 64 a garment: the 65th merges the two nearest (in two requests: 40, then 25)
        var many = Enumerable.Range(0, 40).Select(i => new { at = C52Arr(front) }).ToArray();
        C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = many, undo = false }, "QH1: cloth.holes adds 40");
        var more = C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = Enumerable.Range(0, 25).Select(i => new { at = C52Arr(front) }).ToArray(), undo = false },
            "QH1: cloth.holes adds 25 more");
        var warns = (more["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
        c.Check((more["holes"] as JArray)?.Count == ClothLimits.MaxHoles && more.Value<bool?>("merged") == true && warns.Any(w => w.StartsWith(ClothFindings.HolesMerged + ": ", StringComparison.Ordinal)),
            "QH1: the 65th hole: the two nearest merged, " + ClothLimits.MaxHoles + " held, merged true, the warning " + ClothFindings.HolesMerged + " (Present: " + (more["holes"] as JArray)?.Count + " holes)",
            Ctx.Short(more.ToString(Formatting.None)));
        var cl = C53Entry(c, x, x.TopKey, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, clear = true }, StudioOps.Labels.ClothMend, "QH1: cloth.holes clear of the 64");
        c.Check((cl["holes"] as JArray)?.Count == 0 && x.Ops.ClothBlock(k).Looks.Count == 0, "QH1: clear: no hole, the emptied look entry taken out", Ctx.Short(cl.ToString(Formatting.None)));

        // the tool's small «Cut» click (StudioOps): a radius under 1.5 mean edges is a small hole, one entry «Hole»
        float me = StudioOps.UndressMeanEdge(x.Cloth.SourceMesh(k, x.TopKey));
        int ops = C54Ops(c, x);
        C53Entry(c, x, x.TopKey, null, StudioOps.Labels.ClothHole, "QH1: the tool's small «Cut» click (radius 0.02, the mean edge " + C54N(me) + ")", false,
            () => x.Ops.UndressCutClick(k, x.TopKey, front, 0.02f, x.User));
        c.Check(C54HoleCount(c, x, top) == 1 && C54Ops(c, x) == ops && 0.02f < StudioOps.UndressMeshHoleEdges * me, "QH1: the small click made a small hole and no mesh operation (Present: mean edge " + C54N(me)
            + ", the log's operations " + ops + ")");
        c.Ok(new { cmd = "undo" }, "(the small click undone)");
    }

    // ---------------------------------------------------------------- QH1f: the first small hole of a character with nothing cloth

    /// <summary>
    /// (The lead's ruling of 2026-11-13, after the player's QW3 / QW4 / QW2 met it) cloth.holes {add} on a character whose cloth block is empty was refused
    /// ("character ... is not built", unavailable, NotRealized): the cloth part held no state of her, and the add read the garment through that state. The add
    /// now makes the state as cloth.bake does. A fresh BR-Chan in a host of its own (after the main group): the add answers ok at once and the hole is listed;
    /// her top (not cloth) draws a look copy and no cloth instance is made; undo and clear each give the source mesh back and leave her block empty; a save and
    /// a load keep the hole. The tool's small «Cut» click on a garment that is not cloth takes the same path (StudioOps.UndressCutClick -> UndressHoles).
    /// </summary>
    static void C54FirstHole(Ctx c)
    {
        var app = c.Host();
        try
        {
            var x = new C53Fix { App = app, Top = C52TopRenderer, Bottom = C52BottomRenderer };
            x.Chara = C30Load(c, c.FemaleRel, "female", "QH1f: a fresh BR-Chan in a host of its own");
            app.Runtime.ApplyNow();
            if (!c.Check(x.Chara != null, "QH1f: the fixture (a fresh BR-Chan, nothing of hers cloth)")) return;
            string k = x.Chara, top = x.Part;
            var b0 = x.Ops.ClothBlock(k);
            var st0 = c.Call(new { cmd = "cloth.status", key = k });
            bool state0 = x.Cloth.CharaState(k) != null;
            if (!c.Check(b0 != null && b0.IsEmpty && !state0 && (st0["rows"] as JArray)?.Count == 0,
                    "QH1f: Present: her cloth block is empty, cloth.status has no row and the cloth part holds no state of her (the state the add was refused in)",
                    "block " + (b0 == null ? "null" : "empty " + b0.IsEmpty) + ", state " + state0 + ", " + Ctx.Short(st0.ToString(Formatting.None))))
                return;
            var smr = C54Smr(x, x.Top);
            var src = smr ? smr.sharedMesh : null;
            var front = C54SkinnedFront(x, x.Top);
            if (!c.Check(smr && src && front != Vector3.zero, "QH1f: Present: her top " + x.Top + " (source mesh " + (src ? src.name : "none") + ") and a point on its front, skinned on the "
                    + "CPU (" + C54N(front.x) + ", " + C54N(front.y) + ", " + C54N(front.z) + ")"))
                return;
            var add = c.Call(new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at = C52Arr(front) } } });
            if (!c.Check(add.Value<bool?>("ok") == true && (add["holes"] as JArray)?.Count == 1, "QH1f: cloth.holes {add} on her top (not cloth) answers ok on the first try with one hole",
                    Ctx.Short(c.LastText)))
                return;
            app.Runtime.ApplyNow();
            c.Frames(3);
            var list = c.Ok(new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top }, "QH1f: cloth.holes lists her top's holes");
            var held = (list["holes"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            c.Check(held.Count == 1 && (string)held[0]["from"] == ClothSmallHole.FromTool, "QH1f: the hole is listed (one, from tool)", Ctx.Short(list.ToString(Formatting.None)));
            var tk = C54Worn(x, top, x.Top);
            var row = x.Cloth.LookNow(k)?.RowOf(tk);
            smr = C54Smr(x, x.Top);
            c.Check(row != null && row.LookCopy != null && smr && smr.sharedMesh == row.LookCopy && row.LookCopy != src && row.Holes.Count == 1,
                "QH1f: her top draws a look copy that holds the hole (the renderer's mesh is the copy, not the source)",
                "row " + (row != null) + ", copy " + (row != null && row.LookCopy ? row.LookCopy.name : "none") + ", drawn " + (smr && smr.sharedMesh ? smr.sharedMesh.name : "none"));
            var st1 = c.Ok(new { cmd = "cloth.status", key = k }, "QH1f: cloth.status after the hole");
            c.Check((st1["rows"] as JArray)?.Count == 0 && x.Cloth.Instance(k, tk) == null, "QH1f: no cloth instance was made (cloth.status' rows stay empty)", Ctx.Short(st1.ToString(Formatting.None)));
            // undo, then redo and clear: the source mesh back each time, the block empty
            c.Ok(new { cmd = "undo" }, "QH1f: undo the hole");
            app.Runtime.ApplyNow();
            c.Frames(3);
            C54FirstHoleGone(c, x, tk, src, "undo");
            c.Info("QH1f: the cloth part's state of her after the undo: " + (x.Cloth.CharaState(k) != null ? "kept" : "dropped"));
            c.Ok(new { cmd = "redo" }, "QH1f: redo the hole");
            app.Runtime.ApplyNow();
            c.Frames(3);
            row = x.Cloth.LookNow(k)?.RowOf(tk);
            smr = C54Smr(x, x.Top);
            c.Check(row != null && row.LookCopy != null && smr && smr.sharedMesh == row.LookCopy && C54FirstHoleCount(c, k, top, x.Top) == 1, "QH1f: redo: the hole and its look copy back");
            c.Ok(new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, clear = true }, "QH1f: cloth.holes {clear}");
            app.Runtime.ApplyNow();
            c.Frames(3);
            C54FirstHoleGone(c, x, tk, src, "clear");
            c.Ok(new { cmd = "undo" }, "QH1f: undo the clear (the hole back for the save)");
            app.Runtime.ApplyNow();
            c.Frames(3);
            // a save and a load keep the hole
            var saved = c.Ok(new { cmd = "scene.save", name = "c54_first_hole", overwrite = true, thumb = "placeholder" }, "QH1f: scene.save");
            c.Ok(new { cmd = "scene.new" }, "QH1f: scene.new");
            c.Ok(new { cmd = "scene.load", name = "c54_first_hole" }, "QH1f: scene.load");
            DropSavedScene(saved);
            app.Runtime.ApplyNow();
            c.Frames(5);
            var after = c.Call(new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top });
            var kept = (after["holes"] as JArray)?.OfType<JObject>().ToList() ?? new List<JObject>();
            bool same = kept.Count == 1 && held.Count == 1 && (long?)kept[0]["seed"] == (long?)held[0]["seed"] && (string)kept[0]["from"] == (string)held[0]["from"]
                && Math.Abs(((double?)kept[0]["r"] ?? -1) - ((double?)held[0]["r"] ?? -2)) < 1e-6
                && Enumerable.Range(0, 3).All(i => Math.Abs(((double?)kept[0]["at"]?[i] ?? -1e9) - ((double?)held[0]["at"]?[i] ?? 1e9)) < 1e-6);
            c.Check(after.Value<bool?>("ok") == true && same, "QH1f: a save and a load keep the hole (at, r within 1e-6; seed and from equal)",
                "before " + (held.Count > 0 ? held[0].ToString(Formatting.None) : "none") + ", after " + Ctx.Short(c.LastText));
        }
        finally
        {
            c.Dispose(app);
        }
    }

    static SkinnedMeshRenderer C54Smr(C53Fix x, string renderer)
    {
        var root = x.App.Runtime.FindChara(x.Chara)?.Root;
        return root == null ? null : root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == renderer);
    }

    static int C54FirstHoleCount(Ctx c, string k, string part, string renderer) =>
        (c.Call(new { cmd = "cloth.holes", key = k, part, renderer })["holes"] as JArray)?.Count ?? -1;

    /// <summary>QH1f: after an undo or a clear the renderer draws its source mesh again (the look copy released), the look has no row of it, the block is empty.</summary>
    static void C54FirstHoleGone(Ctx c, C53Fix x, ClothGarmentKey tk, Mesh src, string how)
    {
        var smr = C54Smr(x, x.Top);
        var b = x.Ops.ClothBlock(x.Chara);
        var row = x.Cloth.LookNow(x.Chara)?.RowOf(tk);
        c.Check(smr && src && smr.sharedMesh == src && row == null && b != null && b.IsEmpty,
            "QH1f: " + how + " gives the source mesh back to the renderer (the look copy released) and leaves her block empty",
            "drawn " + (smr && smr.sharedMesh ? smr.sharedMesh.name : "none") + ", source " + (src ? src.name : "none") + ", look row " + (row != null) + ", block "
            + (b == null ? "null" : "empty " + b.IsEmpty));
    }

    // ---------------------------------------------------------------- QH1: cloth.damage

    static void C54Damage(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part;
        int ops0 = C54Ops(c, x);
        var req = new { cmd = "cloth.damage", key = k, part = top, level = "medium", seed = 7 };
        var d = C53Entry(c, x, x.TopKey, req, StudioOps.Labels.ClothQuickTear, "QH1: cloth.damage medium, seed 7, on the top", true);
        C53Order(c, d, "cloth.damage", "QH1: cloth.damage", C54Returns["cloth.damage"]);
        int made = ((int?)d["rips"] ?? 0) + ((int?)d["tears"] ?? 0) + ((int?)d["holes"] ?? 0);
        // (F1, the lead's ruling R1 of 2026-11-13, restated terms: they read "frayHems true at medium" in the reply and in the garment's look values)
        c.Check((long?)d["seed"] == 7 && made > 0 && (int?)d["smallHoles"] >= 0 && (int?)d["skipped"] >= 0 && d["frayHems"] == null && (double?)d["open"] >= 0 && (double?)d["open"] <= 1,
            "QH1: cloth.damage: the seed given, no frayHems in the reply; Present: " + (int?)d["rips"] + " rips, " + (int?)d["tears"] + " tears, " + (int?)d["holes"] + " holes, " + (int?)d["pieces"] + " pieces, "
            + (int?)d["smallHoles"] + " small holes, " + (int?)d["skipped"] + " skipped, open " + (double?)d["open"], Ctx.Short(d.ToString(Formatting.None)));
        var look = C54Read(c, x, top, "QH1: cloth.look after the damage set");
        int opsSet = C54Ops(c, x);
        c.Check((int?)look["holes"] == (int?)d["smallHoles"] && look.Value<bool?>("torn") == true && look["values"]?.Value<bool?>("frayHems") == false && opsSet > ops0,
            "QH1: the click's small holes and tears are the garment's and «Fray the hems» stays off (Present: " + (int?)look["holes"] + " holes, " + ops0 + " -> " + opsSet + " operations)", Ctx.Short(look.ToString(Formatting.None)));

        // the same seed and amount again from the same state: the same block (QD5's command side; R's QD5 reads the log)
        string blockA = C53Block(x);
        c.Ok(new { cmd = "undo" }, "(the click undone)");
        C53Wait(c, x, req, "QH1: cloth.damage medium, seed 7, again");
        c.Check(C53Block(x) == blockA, "QH1: the same seed and amount on the same garment give the same cloth block (drape and holes; Present: " + opsSet + " operations)");

        // «Mend the last tear» takes the whole click back: its operations and its small holes
        var m = C53Entry(c, x, x.TopKey, new { cmd = "cloth.untear", key = k, part = top, last = true }, StudioOps.Labels.ClothMend, "QH1: cloth.untear last after the click");
        c.Check((int?)m["operations"] == ops0 && C54HoleCount(c, x, top) == 0, "QH1: cloth.untear last: the click's operations and small holes gone (Present: " + opsSet + " operations and "
            + (int?)d["smallHoles"] + " small holes before)", Ctx.Short(m.ToString(Formatting.None)));
        c.Ok(new { cmd = "undo" }, "(the mend undone)");
        c.Ok(new { cmd = "undo" }, "(the click undone)");
        c.Check(C54Ops(c, x) == ops0 && x.Ops.ClothBlock(k).Looks.Count == 0, "QH1: the undos leave the garment untorn and without a look entry");

        // a click on a garment that holds 64 small holes: the nearest merge; the reply warns each time, the finding is written once per renderer
        var hf = C53Front(x, x.TopKey, 0.45f);
        C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = Enumerable.Range(0, 40).Select(i => new { at = C52Arr(hf) }).ToArray(), undo = false }, "QH1: cloth.holes adds 40");
        var full = C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = Enumerable.Range(0, 24).Select(i => new { at = C52Arr(hf) }).ToArray(), undo = false },
            "QH1: cloth.holes adds 24 more");
        int MergedFindings() => x.App.Runtime.Findings.Count(f => f.Code == ClothFindings.HolesMerged && f.NodeId == k);
        int merged0 = MergedFindings();
        c.Check((full["holes"] as JArray)?.Count == ClothLimits.MaxHoles && full.Value<bool?>("merged") == false && merged0 == 0,
            "QH1: Present: the top holds " + ClothLimits.MaxHoles + " small holes, none merged, no finding " + ClothFindings.HolesMerged + " yet (" + merged0 + ")", Ctx.Short(full.ToString(Formatting.None)));
        string mergedWarn = ClothFindings.HolesMerged + ": " + x.Top;
        var dm1 = C53Wait(c, x, new { cmd = "cloth.damage", key = k, part = top, level = "medium", seed = 7, undo = false }, "QH1: cloth.damage medium, seed 7, on the full top");
        var dw1 = (dm1["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
        c.Check((int?)dm1["smallHoles"] > 0 && dw1.Any(w => w != null && w.StartsWith(mergedWarn, StringComparison.Ordinal)) && MergedFindings() == 1,
            "QH1: a damage click past 64 small holes: the reply's warning " + mergedWarn + " and one finding " + ClothFindings.HolesMerged + " (Present: " + (int?)dm1["smallHoles"] + " small holes made)",
            "findings " + MergedFindings() + ", warnings " + string.Join(" | ", dw1));
        var dm2 = C53Wait(c, x, new { cmd = "cloth.damage", key = k, part = top, level = "medium", seed = 8, undo = false }, "QH1: cloth.damage medium, seed 8, on the full top");
        var dw2 = (dm2["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
        c.Check(dw2.Any(w => w != null && w.StartsWith(mergedWarn, StringComparison.Ordinal)) && MergedFindings() == 1,
            "QH1: a second such click warns again; the finding stays one for the renderer", "findings " + MergedFindings() + ", warnings " + string.Join(" | ", dw2));
        c.Ok(new { cmd = "cloth.untear", key = k, part = top, undo = false }, "(mend all)");
        c.Ok(new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, clear = true, undo = false }, "(the small holes cleared)");

        // amount absent: the garment's damage value (cloth.set's part value); amount and level reach the click
        var heavy = C53Wait(c, x, new { cmd = "cloth.damage", key = k, part = top, amount = 0.85, seed = 11, undo = false }, "QH1: cloth.damage amount 0.85 (heavy), seed 11");
        c.Info("C54: heavy, seed 11: " + Ctx.Short(heavy.ToString(Formatting.None)));
        // (R3, the lead's ruling of 2026-11-12) the named behaviour's warning "no place for a hole with flaps": absent on a garment with a place for one
        var heavyWarns = (heavy["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
        c.Check(heavy.Value<bool?>("ok") == true && !heavyWarns.Any(w => w != null && w.StartsWith("no place for a hole with flaps", StringComparison.Ordinal)),
            "QH1: cloth.damage 0.85 on the top, a garment with a place for a hole with flaps: no warning \"no place for a hole with flaps\" (Present: " + (int?)heavy["holes"] + " holes)",
            "warnings " + string.Join(" | ", heavyWarns));
        c.Ok(new { cmd = "cloth.untear", key = k, part = top, undo = false }, "(mend all)");
        c.Ok(new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { [ClothValues.FrayHems] = null }, undo = false }, "(frayHems back)");
        c.Ok(new { cmd = "cloth.set", key = k, part = top, values = new JObject { [ClothValues.Damage] = 0.25 }, undo = false }, "QH1: the top's damage value 0.25 (cloth.set)");
        var light = C53Wait(c, x, new { cmd = "cloth.damage", key = k, part = top, seed = 7, undo = false }, "QH1: cloth.damage with no amount (the garment's 0.25)");
        // (F1, the lead's ruling R1, a restated term: it read "frayHems false below 0.4", a member the reply no longer has) the amount 0.25 shows in spec 9.1's
        // rows asked at 25 %: 1 rip, 1 tear, 0 mesh holes, 3 small holes, each made or counted skipped (5; at 50 % they are 10), no piece
        int lightRows = ((int?)light["rips"] ?? 0) + ((int?)light["tears"] ?? 0) + ((int?)light["holes"] ?? 0) + ((int?)light["smallHoles"] ?? 0) + ((int?)light["skipped"] ?? 0);
        c.Check(lightRows == 5 && (int?)light["pieces"] == 0 && light["frayHems"] == null,
            "QH1: no amount: the garment's damage 0.25 is taken (spec 9.1's 5 rows at 25 %: rips + tears + holes + small holes + skipped = " + lightRows + "; Present: " + Ctx.Short(light.ToString(Formatting.None)) + ")");
        c.Ok(new { cmd = "cloth.untear", key = k, part = top, undo = false }, "(mend all)");
        c.Ok(new { cmd = "cloth.set", key = k, part = top, values = new JObject { [ClothValues.Damage] = null }, undo = false }, "(the damage value back)");
        c.Ok(new { cmd = "cloth.look", key = k, part = top, renderer = x.Top, values = new JObject { [ClothValues.FrayHems] = null }, undo = false }, "(frayHems back)");
    }

    // ---------------------------------------------------------------- QH1: cloth.mend

    static void C54Mend(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part;
        var front = C53Front(x, x.TopKey, 0.45f);
        var stroke = C53Stroke(x, x.TopKey, front, 0.6f, 10);
        int ops0 = C54Ops(c, x);
        C53Wait(c, x, new { cmd = "cloth.tear", key = k, part = top, points = stroke, undo = false }, "QH1: a tear across the top's front to mend");
        int ops1 = C54Ops(c, x);
        var mid = stroke[stroke.Length / 2];
        // the probe brushes far from the garment: it touches nothing (no change, no entry)
        var probe = x.Ops.UndressMend(k, top, x.Top, new[] { front + new Vector3(0, 30f, 0) }, 0.3f, x.NoEntry);
        c.Check(probe.Ok && C54Ops(c, x) == ops1, "QH1: the probe of the «Mend» brush far from the garment answered and changed nothing (Present: " + ops1 + " operations)",
            probe.Code + " " + probe.Message);
        var m = C53Entry(c, x, x.TopKey, new { cmd = "cloth.mend", key = k, part = top, points = new[] { mid }, radius = 0.3 }, StudioOps.Labels.ClothMend, "QH1: cloth.mend over the tear's middle");
        C53Order(c, m, "cloth.mend", "QH1: cloth.mend", C54Returns["cloth.mend"]);
        c.Check((int?)m["mended"] == 1 && (int?)m["holes"] == 0 && (int?)m["dependents"] >= 0 && C54Ops(c, x) == ops0,
            "QH1: cloth.mend: the tear mended (Present: operations " + ops0 + " -> " + ops1 + " -> " + C54Ops(c, x) + ")", Ctx.Short(m.ToString(Formatting.None)));
        int n = W1UndoCount(c);
        string doc = W1DocSha(c);
        var far = C53Ok(c, x, new { cmd = "cloth.mend", key = k, part = top, points = new[] { C52Arr(front + new Vector3(0, 30f, 0)) }, radius = 0.3 }, "QH1: cloth.mend far from the garment");
        var warns = (far["warnings"] as JArray)?.Select(w => (string)w).ToList() ?? new List<string>();
        c.Check((int?)far["mended"] == 0 && (int?)far["holes"] == 0 && warns.Any(w => w.StartsWith(StudioOps.UndressNothingMended, StringComparison.Ordinal)) && W1UndoCount(c) == n && W1DocSha(c) == doc,
            "QH1: cloth.mend far away: nothing mended, the warning says nothing was touched, no entry (Present: " + n + " entries)", Ctx.Short(far.ToString(Formatting.None)));
        // a small hole under the brush
        C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = top, renderer = x.Top, add = new[] { new { at = C52Arr(front) } }, undo = false }, "(a small hole to mend)");
        var mh = C53Entry(c, x, x.TopKey, new { cmd = "cloth.mend", key = k, part = top, points = new[] { C52Arr(front) }, radius = 0.1 }, StudioOps.Labels.ClothMend, "QH1: cloth.mend over the small hole");
        c.Check((int?)mh["holes"] == 1 && C54HoleCount(c, x, top) == 0, "QH1: cloth.mend: the small hole removed (Present: 1 hole before)", Ctx.Short(mh.ToString(Formatting.None)));
        c.Ok(new { cmd = "cloth.untear", key = k, part = top, undo = false }, "(mend all)");
    }

    // ---------------------------------------------------------------- the «Weak spots» stroke (StudioOps)

    static void C54WeakSpots(Ctx c, C53Fix x)
    {
        string k = x.Chara, top = x.Part;
        var front = C53Front(x, x.TopKey, 0.45f);
        Func<byte[]> spots = () =>
        {
            var e = x.Ops.ClothBlock(k).Parts.First(p => p.Key.Equals(x.TopKey));
            return ClothEdits.DefinitionOf(e, x.App.Session.Model.File?.Res, out _)?.WeakSpots;
        };
        var before = spots();
        C53Entry(c, x, x.TopKey, null, StudioOps.Labels.ClothWeakSpots, "QH1: a «Weak spots» stroke over the top's front through StudioOps", false,
            () => x.Ops.UndressWeakSpots(k, top, x.Top, new[] { front }, 0.3f, 0.5f, true, x.User));
        var after = spots();
        c.Check(before == null && after != null && after.Length == x.TopKey.Vertices && after.Any(b => b > ClothWeakSpots.Neutral),
            "QH1: the stroke paints the definition's weak spots (Present: " + (after?.Count(b => b > ClothWeakSpots.Neutral) ?? 0) + " of " + x.TopKey.Vertices + " vertices raised)");
        c.Ok(new { cmd = "undo" }, "(the stroke undone)");
        c.Check(spots() == null, "QH1: undo takes the paint back");
    }

    // ---------------------------------------------------------------- QH1: busy while a damage set runs; the character plays

    static void C54Busy(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        string doc = W1DocSha(c);
        int n = W1UndoCount(c);
        try
        {
            var started = x.Ops.UndressDamage(k, x.Part, x.Top, StudioOps.UndressDamageHeavy, 13, false, x.User);
            var run = started.Value as DrapeRun;
            if (!c.Check(started.Ok && run != null && !run.Done, "QH1: a heavy damage set runs, started through StudioOps", started.Code + " " + started.Message)) return;
            var sw = Stopwatch.StartNew();
            while (x.Cloth.Busy(k) == ClothBusy.None && !run.Done && sw.Elapsed.TotalSeconds < 10) { x.App.Frame(Dt); Thread.Sleep(1); }
            var at = C52Arr(C53Front(x, x.TopKey));
            foreach (var req in new object[]
            {
                new { cmd = "cloth.look", key = k, part = x.Part, renderer = x.Top, values = new JObject { [ClothValues.FrayWidth] = 0.2 } }, new { cmd = "cloth.holes", key = k, part = x.Part, renderer = x.Top, add = new[] { new { at } } },
                new { cmd = "cloth.damage", key = k, part = x.Part }, new { cmd = "cloth.mend", key = k, part = x.Part, points = new[] { at }, radius = 0.3 },
            })
            {
                string cmd = (string)JObject.FromObject(req)["cmd"];
                bool runs = !run.Done;
                var r = c.Fails(req, "busy", "QH1: " + cmd + " while a damage set runs: busy (Present: the set runs " + runs + ")");
                c.Check(((string)r["error"] ?? "").Contains(DrapeFindings.BusyTool), "QH1: " + cmd + ": the message names " + DrapeFindings.BusyTool, Ctx.Short(c.LastText));
            }
            c.Ok(new { cmd = "cloth.look", key = k, part = x.Part, renderer = x.Top }, "QH1: cloth.look reads while a damage set runs");
            var cancel = c.Ok(new { cmd = "cloth.cancel", key = k, what = "session" }, "QH1: cloth.cancel of the damage set");
            x.App.Frame(Dt);
            c.Check((int?)cancel["cancelled"] == 1 && run.Done && run.ErrorCode == "unavailable", "QH1: cancelled 1; the set's run ends unavailable", (int?)cancel["cancelled"] + " " + run.ErrorCode + " " + run.Error);
            x.App.Runtime.ApplyNow();
            c.Check(W1UndoCount(c) == n && W1DocSha(c) == doc && x.Cloth.Busy(k) == ClothBusy.None, "QH1: no entry, the document as before, nothing runs");
        }
        finally { if (x.Cloth.Busy(k) == ClothBusy.Session || x.Cloth.Busy(k) == ClothBusy.Relax) x.Cloth.CancelSession(k); }
    }

    static void C54Plays(Ctx c, C53Fix x)
    {
        string k = x.Chara;
        C53Playing(c, x, "cloth.damage");
        var b0 = C53Bones(x);
        bool plays = x.Cloth.Plays(k);
        var r = C53Refused(c, x, new { cmd = "cloth.damage", key = k, part = x.Part, seed = 5 }, "busy", ClothFindings.FollowPlays, "QH1: cloth.damage of a character that plays (Plays " + plays + ")");
        C53Moved(c, x, b0, "cloth.damage");
        c.Check(((string)r["error"] ?? "").Contains("pause it first"), "QH1: cloth.damage's text: pause it first", Ctx.Short(r.ToString(Formatting.None)));
        // holes and the look work while she plays (rest space, no topology)
        var at = C54SkinnedFront(x, x.Bottom);
        var h = C53Ok(c, x, new { cmd = "cloth.holes", key = k, part = x.BottomPart, renderer = x.Bottom, add = new[] { new { at = C52Arr(at) } }, undo = false }, "QH1: cloth.holes on the bottom while she plays");
        c.Check((h["holes"] as JArray)?.Count == 1, "QH1: the hole is made while she plays (Present: Plays " + x.Cloth.Plays(k) + ")", Ctx.Short(h.ToString(Formatting.None)));
        c.Ok(new { cmd = "cloth.holes", key = k, part = x.BottomPart, renderer = x.Bottom, clear = true, undo = false }, "(the hole goes)");
        c.Ok(new { cmd = "chara.anime", key = k, group = 19, category = 0, no = 0, time = 0f, speed = 0f, undo = false }, "(the idle row stopped)");
        c.Ok(new { cmd = "chara.motion", key = k, paused = true, undo = false }, "(her motion paused again, as C30Load left it)");
    }

    static void C54Headless(Ctx c, C53Fix x)
    {
        var missing = C54Names.Where(n => !x.Answered.Contains(n)).ToList();
        c.Check(missing.Count == 0, "QH1: every one of the 4 answered ok in this run (graphics device " + SystemInfo.graphicsDeviceType + "; Present: " + C54Names.Count(x.Answered.Contains)
            + " of 4)", string.Join(", ", missing));
    }
}
