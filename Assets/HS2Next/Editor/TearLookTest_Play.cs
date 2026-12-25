// TearLookTest.play (Phase 7.3a package U, 16, 17.2: QP1-QP10, QU3 and the lead's checks of 2026-11-12): the Drape panel's «Damage»
// and «Quick tear», its section «Tear look», the drape tool's modes «Mend» and «Weak spots» and the small «Cut» click, and the Ragdoll panel's shot holes, in
// Editor play with the app and the UI (port 17977), on BR-Chan of Tools/targets.json added by the UI's op with the app's defaults (physics and the look on, her
// animation as loaded, standing still by the measured stillness of 7.2 trial 2); input through ui.input, the panel through its widgets; judged by the cloth
// part, the blocks, the history, the panel's lines and pixel counts of the view camera's frame at a full-length framing (1920 x 1080, about 0.6 px a mm), held
// in memory and never written. Every group starts from scene.new, inherits nothing and makes its garments cloth through the panel's «Make cloth» (the
// product's way, 7.3's rule). The one-second rule binds every control: each changes something visible within about a second at its default.
//   QP1   «Quick tear» at the default «Damage» (50 %) on her top: the first tear lands within 1 s; the look's own change (the frame with the tear mark on against
//         the same frame with the mark off) >= 300 px with «Bold»; the mesh tear's own change printed; the status line says what was made at 50 %
//   QP2   «Heavy» (85 %), then «Quick tear»: the first tear within 1 s, the heavy set (10 small holes, a mesh hole, a piece torn away, >= 3 tears), one entry
//         (QP1 and QP2's entry: printed in OPQ1's form - QW7's 3 s, the CPU of the minute before, the record's frames by kind, its longest frame, the rows
//         that failed every place; not judged here)
//   QPD   the lead's ruling 4: «Damage» on a garment that is not cloth shows the line that «Make cloth» comes first and what a click uses now; after «Make cloth»
//         the line is gone and the slider works
//   QP3   (with QU3) «Fray width» dragged from 3 to 6 mm on a torn top: the look's pixel count changes >= 20 % and >= 100 px within 1 s; the drag is one entry
//   QP4   «Show the frayed look» off: within 1 s the frame equals the frame with the mark forced off (the mesh's own cut); on again: the look back within 1 s
//   QP5   «Mend» mode, a stroke over a tear made by the «Tear» mode: within 1 s the garment's triangles are back, one entry «Mend tears», the status line
//   QP6   «Weak spots» mode: a stroke paints the definition's section 6 (one entry «Weak spots») and the paint shows in the view; a right drag paints it back
//   QP7   the lead's ruling 1: a «Cut» click at the default size on her top (radius 0.2 under 1.5 of its mean edges): a small hole within 1 s (holes + 1, the
//         look's pixels > 0, the triangles unchanged, one entry «Hole», the status line); its dot in the view; «Remove small holes» takes it back
//   QP8   the Ragdoll panel's «Shots make holes in clothes» and «Shot hole size (mm)» mirror the options both ways; a shot through her top holes it within 1 s
//         and the line «Shot holes: n» counts it; with the switch off a shot makes no hole
//   QP9   (with QU3) «Fine», «Bold» and «Same look for all garments of {0}»: one entry «Tear look» each; the values of spec 7.4; the copy reaches her bottom
//   QP10  a 6.4 shader item moves her torn top off the garment shaders: the section's weak-point line names it within 1 s (empty before)
//   QPF   (the lead's third small set, after R3's aa571e33) the no-flap sentence: on the masked sports pants in QD9's plain fixture (the masked outfit, kinds
//         3-7 off, cloth.use still, the field, masks at coverage, cloth.cut's 0.5 hole over the member's region) cloth.damage 0.85 with the first seed of
//         NoFlapSeeds whose click names no place for a hole with flaps (a fresh fixture a seed; Present: one of them does) and the status line holds the
//         sentence after the click's own line; on the trial skirt (DmTarget's plain fixture, the same seed) the record names none and the line has no such
//         sentence
//   QF6   (the owner's trial fix F1, the lead's ruling R2 of 2026-11-13; terms set before the first run) «Mend all tears» on her top made cloth: disabled with no
//         operation, no small hole and «Fray the hems» off; enabled with only «Fray the hems» (its switch in «Tear look»), with only a small hole (cloth.holes),
//         with only an operation (cloth.cut's hole); its press with only «Fray the hems» goes through the op: one entry «Mend tears», «Fray the hems» off, no
//         look row, the button disabled again
//   QF9P  (the owner's trial fix F3, the lead's rulings of 2026-11-14; terms set before the first run) her top torn by «Quick tear» at the defaults: the slider
//         «Edge band (mm)» shows 0 and the top's values hold band 0; after «Fine» and after «Bold» the same. Control: the slider dragged to 1.5 mm sets the band
//         (1.5 mm +- 0.1, the slider shows it)
// The bars above were set before the first run (the package's notes). -only QP1+QP3 picks groups; -report <path> keeps a run apart.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Api.Unity;
using HS2Next.App;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Gizmos;
using HS2Next.UI.Panels;
using HS2Next.UI.Viewport;
using HS2Next.UI.Widgets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

/// <summary>
/// (U's second stretch, the lead's request of 2026-11-12) The way of a «Quick tear» click through the UI to its first cut, timed: the click sent through ui.input,
/// the command's return, then the «Quick tear» record's stamps (R3's: the drape's begin entered, the session made after the stillness wait, the pose read, the
/// field there, the settle's start, the solver's start, the first frame of work, the first cut), each with its milliseconds from the click and from the stamp
/// before, the engine frame it fell in and the frames between; the stillness at the click and the CPU load beside. Print only (no check reads it).
/// </summary>
public static class QuickClickTiming
{
    static readonly List<(int frame, long ts)> frames = new List<(int, long)>();
    static int clicks;

    /// <summary>The play session's clicks timed so far.</summary>
    public static int Clicks => clicks;

    /// <summary>A new click's frame log (call right before the click is sent).</summary>
    public static void Begin()
    {
        clicks++;
        frames.Clear();
        Mark();
    }

    /// <summary>The engine frame now (call once a frame while the click runs).</summary>
    public static void Mark()
    {
        if (frames.Count == 0 || frames[frames.Count - 1].frame != Time.frameCount) frames.Add((Time.frameCount, Stopwatch.GetTimestamp()));
    }

    static double Ms(long from, long to) => (to - from) * 1000.0 / Stopwatch.Frequency;

    static int FrameOf(long ts)
    {
        foreach (var f in frames) if (f.ts >= ts) return f.frame;
        return frames.Count > 0 ? frames[frames.Count - 1].frame : -1;
    }

    static string F1(double v) => v.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The click's table, one line: each stamp as "name +ms from the click (+ms from the stamp before, frame f, frames between)", then the frames' times.</summary>
    public static string Table(string label, long click, long returned, DrapeQuickTear q, string state)
    {
        var rows = new List<(string name, long ts)> { ("ui.input returned", returned) };
        if (q != null)
        {
            rows.Add(("the op's begin entered", q.EnterTs));
            rows.Add(("session made (after the stillness wait)", q.BeginTs));
            rows.Add(("pose read", q.PosedTs));
            rows.Add(("field there" + (q.FieldReady ? " (ready at the begin)" : " (after " + q.FieldWaited + " frames of a bake)"), q.FieldTs));
            rows.Add(("settle's start", q.SettledTs));
            rows.Add(("solver's start", q.StartedTs));
            rows.Add(("first frame of work", q.FirstWorkTs));
            rows.Add(("first cut", q.FirstCutTs));
        }
        else rows.Add(("no «Quick tear» record", 0));
        var sb = new StringBuilder();
        int clickFrame = FrameOf(click);
        sb.Append(label).Append(": click sent at frame ").Append(clickFrame).Append("; ");
        long prev = click;
        int prevFrame = clickFrame;
        foreach (var r in rows)
        {
            if (r.ts == 0) { sb.Append(r.name).Append(" not reached; "); continue; }
            int f = FrameOf(r.ts);
            sb.Append(r.name).Append(" +").Append(F1(Ms(click, r.ts))).Append(" ms (+").Append(F1(Ms(prev, r.ts))).Append(", frame ").Append(f).Append(", ")
              .Append(f - prevFrame).Append(" frames); ");
            prev = r.ts;
            prevFrame = f;
        }
        long end = q != null && q.FirstCutTs != 0 ? q.FirstCutTs : (frames.Count > 0 ? frames[frames.Count - 1].ts : click);
        var dts = new List<double>();
        for (int i = 1; i < frames.Count; i++) if (frames[i].ts > click && frames[i - 1].ts <= end) dts.Add(Ms(frames[i - 1].ts, frames[i].ts));
        if (dts.Count > 0)
            sb.Append("frames from the click to the first cut ").Append(dts.Count).Append(", their ms mean ").Append(F1(dts.Average())).Append(", max ").Append(F1(dts.Max())).Append("; ");
        // the whole click: every logged frame up to the entry (the last one logged)
        var all = new List<double>();
        for (int i = 1; i < frames.Count; i++) if (frames[i].ts > click) all.Add(Ms(frames[i - 1].ts, frames[i].ts));
        if (all.Count > 0)
            sb.Append("frames from the click to the entry ").Append(all.Count).Append(" (").Append(F1(Ms(click, frames[frames.Count - 1].ts))).Append(" ms), their ms mean ")
              .Append(F1(all.Average())).Append(", max ").Append(F1(all.Max())).Append(q != null ? ", the click's own work frames " + q.Frames : "").Append("; ");
        sb.Append(state);
        return sb.ToString();
    }

    /// <summary>
    /// (the lead's restatement after R3's pace set, 228131c0) The click's own work as its record counts it (R3's fields of 6f6cdacf / 228131c0): its frames by
    /// kind (ended at a cut, at the budget, otherwise), the frames over 35 ms, the longest frame and the budget, the start, the openings and the first operation's
    /// time, the piece stage's end, and each row that failed every place with its places, tries, time and frames.
    /// </summary>
    public static string Pace(DrapeQuickTear q)
    {
        if (q == null) return "no «Quick tear» record";
        var sb = new StringBuilder();
        sb.Append("the click's work ").Append(F1(q.Ms)).Append(" ms in ").Append(q.Frames).Append(" frames (").Append(q.CutFrames).Append(" ended at a cut, ")
          .Append(q.BudgetFrames).Append(" at the budget, ").Append(q.Frames - q.CutFrames - q.BudgetFrames).Append(" otherwise; ").Append(q.FramesOver35)
          .Append(" over 35 ms), the longest frame ").Append(F1(q.MaxFrameMs)).Append(" ms (budget ").Append(F1(q.BudgetMs)).Append(" ms); start ").Append(F1(q.StartMs))
          .Append(" ms, openings ").Append(F1(q.RingsMs)).Append(" ms, the begin to the first cut ").Append(F1(q.FirstOpMs)).Append(" ms");
        if (q.PieceStageEnd != null)
            sb.Append("; the piece stage ").Append(F1(q.PieceStageMs)).Append(" ms (its longest step ").Append(F1(q.PieceStepMaxMs)).Append(" ms), ended by '").Append(q.PieceStageEnd).Append("'");
        var failed = new List<string>();
        for (int i = 0; i < q.Ops.Count; i++)
        {
            var r = q.Ops[i];
            if (r == null || r.Made) continue;
            failed.Add("#" + i + " " + r.Kind + (r.Piece != null ? " (" + r.Piece + ")" : "") + ": places " + r.Places + ", tries " + r.Tries + ", " + F1(r.Ms) + " ms in " + r.Frames + " frame(s)");
        }
        sb.Append("; rows that failed every place: ").Append(failed.Count == 0 ? "none" : string.Join("; ", failed));
        return sb.ToString();
    }
}

/// <summary>
/// (the lead's restatement of OPQ1's entry line after R3's pace set) The machine's CPU over the minute before a moment: a counter of the processors' total time
/// sampled once a second on a timer thread from the row's start (Ensure); <see cref="Before"/> is the mean of the samples within the 60 s before a timestamp.
/// A timed line on the click's entry is judged only when that minute was measured in full and its mean is under <see cref="QuietPercent"/>.
/// </summary>
public static class CpuMinute
{
    public const double QuietPercent = 15.0, WindowSeconds = 60.0;
    static System.Threading.Timer timer;
    static PerformanceCounter counter;
    static readonly List<(long ts, float v)> samples = new List<(long, float)>();
    static long startTs;
    static string failed;

    /// <summary>Starts the sampling once (a row's start, in play mode).</summary>
    public static void Ensure()
    {
        if (timer != null || failed != null) return;
        try
        {
            counter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            counter.NextValue();
            startTs = Stopwatch.GetTimestamp();
            timer = new System.Threading.Timer(_ => Sample(), null, 1000, 1000);
        }
        catch (Exception e) { failed = e.GetType().Name + ": " + e.Message; }
    }

    static void Sample()
    {
        try
        {
            float v = counter.NextValue();
            lock (samples)
            {
                samples.Add((Stopwatch.GetTimestamp(), v));
                if (samples.Count > 900) samples.RemoveRange(0, samples.Count - 900);
            }
        }
        catch (Exception) { }
    }

    /// <summary>The mean CPU % of the samples within the minute before <paramref name="at"/>, the seconds that minute was sampled over (at most 60) and the
    /// samples; NaN when nothing was sampled.</summary>
    public static (double mean, double seconds, int n) Before(long at)
    {
        long from = at - (long)(WindowSeconds * Stopwatch.Frequency);
        double sum = 0;
        int n = 0;
        lock (samples)
            foreach (var s in samples)
                if (s.ts > from && s.ts <= at) { sum += s.v; n++; }
        double covered = startTs == 0 ? 0 : Math.Min(WindowSeconds, (at - startTs) / (double)Stopwatch.Frequency);
        return (n == 0 ? double.NaN : sum / n, covered, n);
    }

    /// <summary>True when the minute before <paramref name="at"/> was sampled in full (at least 59 s) and its mean is under 15 %; <paramref name="text"/> says it.</summary>
    public static bool Quiet(long at, out string text)
    {
        var (mean, seconds, n) = Before(at);
        bool full = seconds >= WindowSeconds - 1.0 && n > 0;
        bool quiet = full && mean < QuietPercent;
        string m = double.IsNaN(mean) ? "not measured" : mean.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " %";
        text = failed != null ? "the CPU counter failed (" + failed + ")"
             : $"the CPU of the minute before {m} ({n} samples over {seconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)} s){(full ? "" : ", the minute not sampled in full")}";
        return quiet;
    }
}

/// <summary>
/// The row TearLookTest.play (package U): the Drape panel's tear look, the tool's new modes and the Ragdoll panel's shot holes in Editor play (port 17977). Its own
/// class (TearLookTest's harness is package R's): the row's method is TearLookPlay.Run.
/// </summary>
public static class TearLookPlay
{
    public const int Port = 17977;
    /// <summary>The frame the pixel counts are read from: the full-length framing at 1920 x 1080 (spec 7.4: about 0.6 px a mm).</summary>
    public const int FrameW = 1920, FrameH = 1080;
    public const float FrameFov = 23f, FrameFill = 0.9f;
    // the bars (set before the first run)
    const double Second = 1.0, HeavyEntry = 3.0;
    const int LookPxMin = 300, Qp3PxMin = 100;
    const float Qp3Share = 0.2f;

    static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "tearlook");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "tearlook_play_report.txt");
    const string UserData = "Spike/out/tearlook/play_userdata";
    static string Launch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":true,\"language\":\"en\"},\"userData\":\"" + UserData + "\",\"bridge\":{\"port\":" + (Arg("-port") ?? Port.ToString()) +
        ",\"outputDir\":\"Spike/out/tearlook/play_out\",\"allowQuit\":false}}";

    // ------------------------------------------------------------ report

    static StringBuilder rep;
    static int passes, fails, warns;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static readonly List<string> measurements = new List<string>();
    static TestOnly only;
    static TestTargets targets;

    static string Arg(string name)
    {
        var a = TestArgs.Get();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static void Info(string s) => rep.AppendLine("   " + s);
    static void Measure(string s) { measurements.Add(s); Info(s); }

    /// <summary>A check that cannot run on this machine (a development input absent): a counted WARN line "NOT RUN", no pass, no fail.</summary>
    static void NotRun(string what, string why)
    {
        warns++;
        rep.AppendLine($"WARN  [{current}] NOT RUN: {what}: {why}");
        measurements.Add("NOT RUN [" + current + "] " + what + ": " + why);
    }

    static bool Check(string name, bool ok, string detail = "")
    {
        rep.AppendLine($"{(ok ? "PASS" : "FAIL")}  [{current}] {name}{(string.IsNullOrEmpty(detail) ? "" : "  " + detail)}");
        if (ok) passes++; else fails++;
        perGroup.TryGetValue(current, out var v);
        perGroup[current] = ok ? (v.pass + 1, v.fail) : (v.pass, v.fail + 1);
        return ok;
    }

    static bool Want(string id) => only == null || only.Contains(id);
    static string Short(string s) => s == null ? "null" : s.Length > 400 ? s.Substring(0, 400) + "..." : s;
    static string G(double v) => v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);

    static string Load()
    {
        try
        {
            using var p = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            p.NextValue(); System.Threading.Thread.Sleep(200);
            return $"cpu {p.NextValue():F0} %";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Report, "SUMMARY: 0 PASS, 1 FAIL\nTearLookTest.play: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start("TearLookPlay.PlayMain", Report, 40, true, Launch);
    }

    static IEnumerator PlayMain()
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        CpuMinute.Ensure();   // the minute before each «Quick tear» click's entry print (the lead's restatement after R3's pace set)
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"TearLookTest.play (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}); {Load()}");
        try { targets = TestTargets.Load(Arg("-targets")); }
        catch (Exception e) { current = "play"; Check("targets", false, e.ToString()); }
        // the look section's rows first (built under every seam), then the tool and «Quick tear», then the heavy set (QP2), QP5 and the shot holes (QP8)
        IEnumerator[] groups = { QP3(), QP4(), QP9(), QP10(), QP7(), QPD(), QP6(), QP1(), QP2(), QP5(), QP8(), QPF(), QF6(), QF9P() };
        // (U's second stretch, the lead's request: a report-only comparison) -spreadOff places a «Quick tear» click's set at once (ClothDamage.SpreadOff), the form
        // before the click was spread over frames; the row's checks are not judged as of record in such a run
        bool spreadOff = Arg("-spreadOff") != null;
        if (spreadOff) { ClothDamage.SpreadOff = true; rep.AppendLine("REPORT-ONLY RUN: -spreadOff (a click's set placed at once)"); }
        foreach (var g in groups) yield return Safe(g);
        if (spreadOff) ClothDamage.SpreadOff = false;
        if (Tools != null && Tools.Running) Tools.End(Tools.Current);
        if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
        if (tex != null) UnityEngine.Object.Destroy(tex);
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine("TearLookPlay.Run (TearLookTest.play, play mode)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"TEARLOOK PLAY TEST DONE: {passes} PASS, {fails} FAIL");
        PlayModeHarness.ExitCode = fails > 0 ? 1 : 0;
    }

    /// <summary>Runs a group's coroutine by hand: an exception is a FAIL of the group, and the row goes on to write its report.</summary>
    static IEnumerator Safe(IEnumerator body)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            object cur;
            try
            {
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                cur = stack.Peek().Current;
            }
            catch (Exception e)
            {
                Check("the group ran without an exception", false, e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                yield break;
            }
            if (cur is IEnumerator inner) stack.Push(inner);
            else yield return cur;
        }
    }

    /// <summary>Opens a group: sets the current group and writes its header; always true (every group checks Want first).</summary>
    static bool Open(string id, string title)
    {
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        return true;
    }

    // ------------------------------------------------------------ the app, the UI, input

    static AppCore App => AppCore.Current;
    static UiHost Host => UiHost.Current;
    static UiContext Ui => Host?.Context;
    static ToolHost Tools => Ui?.Tools;
    static ViewportHost Vp => Ui.Viewport;
    static IPanel Panel => Host?.Root?.panel;
    static SceneRuntime Rt => App.Runtime;
    static ClothPart Part => Rt.GetPart<ClothPart>();
    static DrapePanel P => DrapePanel.Current;
    static DrapeUndressSection Sec => P?.Undress;
    static DrapeLookSection Look => P?.Look;
    static DrapeTool Tool => Tools?.Current as DrapeTool;
    static int Undos => Ui.Session.Commands.UndoList.Count;
    static string TopLabel => Ui.Session.Commands.UndoList.Count > 0 ? Ui.Session.Commands.UndoList[0].Label : null;
    static string a;
    static ClothGarmentKey top, bottom;
    static JObject last;
    static string lastText;
    static bool Ok => last?.Value<bool?>("ok") == true;
    static DrapeSessionResult ended;
    static void OnEnded(string node, DrapeSessionResult r) { if (node == a) ended = r; }
    static string Line => Sec?.StatusText ?? "";

    static IEnumerator Call(object req, double timeoutSec = 300)
    {
        string json = req is string s ? s : JsonConvert.SerializeObject(req);
        var t = App.Bridge.Execute(json);
        float until = Time.realtimeSinceStartup + (float)timeoutSec;
        while (!t.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
        lastText = t.IsCompleted ? (t.IsFaulted ? "{\"ok\":false,\"error\":\"faulted\"}" : t.Result) : "{\"ok\":false,\"code\":\"timeout\"}";
        try { last = JObject.Parse(lastText); }
        catch (Exception) { last = new JObject { ["ok"] = false, ["error"] = "unparsable: " + lastText }; }
    }

    static IEnumerator Frames(int n) => PlayModeHarness.WaitFrames(n);

    static IEnumerator In(params JObject[] events)
    {
        yield return Call(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(events.Cast<object>().ToArray()), ["frames"] = 1 });
        if (!Ok) Check("ui.input", false, Short(lastText));
        yield return Frames(1);
    }

    static JObject Pt(Vector2 p, string phase, int button = 0, string mods = null)
    {
        var o = new JObject { ["type"] = "pointer", ["x"] = p.x, ["y"] = p.y, ["phase"] = phase, ["button"] = button, ["clicks"] = 1 };
        if (mods != null) o["mods"] = mods;
        return o;
    }

    static Vector2 On(Vector3 world) => Vp.Gizmo.ToPanel(world);

    static bool Visible(VisualElement e)
    {
        if (e == null || e.panel == null) return false;
        for (var x = e; x != null; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None) return false;
        return e.worldBound.width > 0;
    }

    static bool Shown(VisualElement e) => e != null && e.style.display.value != DisplayStyle.None && e.enabledInHierarchy;

    static IEnumerator Reveal(VisualElement e)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return Frames(2);
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv) sv.ScrollTo(e);
        yield return Frames(3);
    }

    /// <summary>The Drape panel shown again when a selection or another panel brought something else in front of it (a hidden panel reads nothing).</summary>
    static IEnumerator ShowPanel()
    {
        if (P != null && Visible(P)) yield break;
        Ui.Shell.ShowPanel(DrapeUiModule.PanelId);
        yield return Frames(3);
    }

    /// <summary>A click on an element of the Drape panel by name, through ui.input.</summary>
    static IEnumerator Click(string name)
    {
        yield return ShowPanel();
        var e = P?.Q(name);
        yield return Reveal(e);
        if (!Check("the element " + name, e != null && e.panel != null && e.worldBound.width > 0)) yield break;
        yield return In(Pt(e.worldBound.center, "click"));
        yield return Frames(2);
    }

    static IEnumerator Until(Func<bool> done, double capSeconds, bool[] ok)
    {
        var sw = Stopwatch.StartNew();
        while (!done() && sw.Elapsed.TotalSeconds < capSeconds) yield return null;
        ok[0] = done();
    }

    /// <summary>Waits two of the panel's reads (its lines and rows are read four times a second while it is shown).</summary>
    static IEnumerator PanelRead() => PlayModeHarness.WaitRealtime(2 * DrapePanel.RefreshSeconds + 0.05);

    // ------------------------------------------------------------ the scene: BR-Chan added by the UI's op with the app's defaults

    /// <summary>scene.new; BR-Chan added as the character list adds her; the panel in the tall left region, the view on her chest; three seconds for the look;
    /// then <paramref name="cloth"/> made cloth through the panel's «Make cloth», its field ready and she standing still.</summary>
    static IEnumerator Fresh(bool[] ok, params string[] cloth)
    {
        ok[0] = false;
        a = null;
        var ready = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => AppCore.Current != null && AppCore.Current.Stage != AppStage.Starting && UiHost.Current != null && UiHost.Current.IsReady, 240, ready);
        if (!Check("app and UI ready", ready[0])) yield break;
        if (Tools.Running) Tools.End(Tools.Current);
        HS2Next.Motion.Face.FaceSetup.Seed = 0x5eed;
        yield return Call(new { cmd = "scene.new" });
        if (!Check("scene.new", Ok, Short(lastText))) yield break;
        var ui = Ui;
        var add = ui.ShowResult(ui.Ops.AddChara(TestTargets.Abs(targets.visual.female), null, null, -1,
            new CardAddOptions { UseCardState = ui.Options.Bool(OptionDefs.AddUseCardState) }, UiContext.User()));
        if (!Check("the UI's add of BR-Chan", add.Ok && add.NewIds.Count > 0, add.Message)) yield break;
        a = add.NewIds[0];
        yield return PlayModeHarness.WaitUntil(() => Rt.FindChara(a)?.State == RealizationState.Built, 180, ready);
        if (!Check("built", ready[0])) { a = null; yield break; }
        top = Worn("clothes:top");
        bottom = Worn("clothes:bottom");
        Part.SessionEnded -= OnEnded;
        Part.SessionEnded += OnEnded;
        Check("Present: BR-Chan wears a readable top and bottom", top.Renderer != null && bottom.Renderer != null, top.Renderer + " / " + bottom.Renderer);
        yield return PanelLeft(DrapeUiModule.PanelId);
        yield return PlayModeHarness.WaitRealtime(3.0);   // the look turns to the new view, as a user's would
        foreach (string part in cloth)
        {
            var key = part == "clothes:top" ? top : bottom;
            yield return MakeCloth(key, ready);
            if (!Check("«Make cloth» on " + key.Renderer + " through the panel, the field ready, she stands still", ready[0], Part.DrapeField(a, true).State)) yield break;
        }
        ok[0] = true;
    }

    /// <summary>A panel in the tall left region (its default region is the bottom), A selected, the view on A's chest.</summary>
    static IEnumerator PanelLeft(string panelId)
    {
        var ui = Ui;
        ui.Shell.ResetLayout();
        ui.Ops.Select(new[] { a });   // first: a selection brings the inspector forward in the region the panel shares
        ui.Tool = GizmoTool.Select;
        if (panelId == DrapeUiModule.PanelId) DrapeUiModule.Show(ui);
        else RagdollUiModule.Show(ui);
        yield return Frames(3);
        ui.Shell.MovePanel(panelId, LayoutRegions.Left);
        ui.Shell.ShowPanel(panelId);
        ui.Shell.SetSize(ui.Shell.Regions[LayoutRegions.Left], 420f);
        yield return Frames(4);
        var bones = Rt.FindChara(a).Context.BodyBones;
        var at = bones.TryGetValue("cf_J_Spine02", out var b) ? b.position : bones["cf_J_Hips"].position;
        Vp.Camera.SetView(at, new Vector3(8, 180, 0), 30, 23);
        Vp.Camera.Flush();
        yield return Frames(3);
    }

    /// <summary>The readable worn renderer of a part with the most vertices.</summary>
    static ClothGarmentKey Worn(string part)
    {
        var p = Part.Worn(a)?.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
        var w = p?.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
        return w?.Key ?? default;
    }

    /// <summary>The panel's garment row chosen by a click on it.</summary>
    static IEnumerator Choose(ClothGarmentKey key)
    {
        yield return ShowPanel();
        int gi = P == null ? -1 : P.Garments.ToList().FindIndex(g => g.Key.Equals(key));
        if (!Check("Present: the panel lists " + key.Renderer, gi >= 0, gi.ToString())) yield break;
        yield return Click("drape-garment-" + gi);
        yield return PanelRead();
    }

    /// <summary>«Make cloth» through the panel (its garment row, then the button); the inner flaps' removal ended, the field ready, she standing still.</summary>
    static IEnumerator MakeCloth(ClothGarmentKey key, bool[] ok)
    {
        ok[0] = false;
        yield return Choose(key);
        yield return Click("drape-make");
        var made = P.LastMake;
        yield return Until(() => Part.Instance(a, key) != null && Part.DrapeField(a, true).State == "ready", 30, ok);
        if (!ok[0]) yield break;
        yield return Until(() => made == null || made.Flaps.All(x => x.Done), 120, ok);
        yield return Still();
        yield return Idle();
        ok[0] = Part.Instance(a, key) != null && Part.DrapeField(a, true).State == "ready";
    }

    static IEnumerator Still()
    {
        var ok = new bool[1];
        yield return Until(() => Part.StillFor(a) >= ClothChara.StillSeconds, 10, ok);
        if (!ok[0]) Check("the character comes to stand still within 10 s", false, G(Part.StillFor(a)));
    }

    static IEnumerator Idle(double cap = 60)
    {
        var ok = new bool[1];
        yield return Until(() => Part.Busy(a) == ClothBusy.None && !DrapeUndress.TakingOff(a), cap, ok);
        if (!ok[0]) Check("the cloth comes to rest within " + G(cap) + " s", false, Part.Busy(a).ToString());
    }

    /// <summary>The tool in a mode, by the panel's mode button.</summary>
    static IEnumerator Mode(string mode)
    {
        if (Tool != null && Tool.Mode == mode) yield break;
        if (mode == DrapeTool.ModeOff && Tool == null) yield break;
        yield return Click("drape-mode-" + mode);
        Check("the tool runs in " + mode, mode == DrapeTool.ModeOff ? Tool == null : Tool != null && Tool.Mode == mode, Tool?.Mode);
    }

    // ------------------------------------------------------------ what the checks read

    static Vector3[] Now(ClothGarmentKey key)
    {
        var x = new Vector3[Part.Instance(a, key)?.Particles ?? 0];
        Part.ReadParticles(a, key, x, null, null);
        return x;
    }

    /// <summary>A point of the view where the view's pick meets the garment <paramref name="key"/> of A (its particles where they stand as candidates), within
    /// <paramref name="where"/> when given.</summary>
    static bool OnGarment(ClothGarmentKey key, out Vector2 at, out Vector3 world, Func<Vector3, bool> where = null)
    {
        at = default;
        world = default;
        var wb = Vp.Element.worldBound;
        var filter = new ToolPickFilter { CharactersOnly = true };
        var x = Now(key);
        int stride = Math.Max(1, x.Length / 400);
        var pts = new List<Vector3>();
        for (int i = 0; i < x.Length; i += stride) if (where == null || where(x[i])) pts.Add(x[i]);
        var centre = wb.center;
        int inView = 0;
        var hits = new Dictionary<string, int>();
        foreach (var w in pts.OrderBy(w => (On(w) - centre).sqrMagnitude))
        {
            var p = On(w);
            if (!wb.Contains(p) || Panel.Pick(p) != Vp.Element) continue;
            inView++;
            var hit = Tools.Pick(Vp.RayAt(p), filter);
            string hn = !hit.Hit ? "miss" : hit.Renderer ? hit.Renderer.name : "?";
            hits[hn] = hits.TryGetValue(hn, out int hk) ? hk + 1 : 1;
            if (!hit.Hit || !Part.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) || !h.Key.Equals(key)) continue;
            if (where != null && !where(hit.Point)) continue;
            at = p;
            world = hit.Point;
            find = key.Renderer + ": found after " + inView + " points of the view; the picks hit " + string.Join(", ", hits.Select(kv => kv.Key + " " + kv.Value));
            return true;
        }
        find = key.Renderer + ": " + pts.Count + " candidates, " + inView + " in the view; the picks hit " + string.Join(", ", hits.Select(kv => kv.Key + " " + kv.Value));
        return false;
    }

    static string find = "";

    /// <summary>The garment's look as C's op reads it (values, small holes, mark), or null.</summary>
    static UndressLookRow LookOf(ClothGarmentKey key)
    {
        var r = Ui.Ops.UndressLookRead(a, key.Part, key.Renderer);
        return r != null && r.Ok ? r.Value as UndressLookRow : null;
    }

    static int Holes(ClothGarmentKey key, string from = null) => LookOf(key)?.Holes?.Count(h => from == null || h.From == from) ?? 0;

    /// <summary>The garment's renderer: the look's row's, else by name under A's holder.</summary>
    static SkinnedMeshRenderer Smr(ClothGarmentKey key)
    {
        var row = Part.CharaState(a)?.Look?.RowOf(key);
        if (row?.Smr) return row.Smr;
        return Rt.HolderOf(a)?.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == key.Renderer);
    }

    /// <summary>The triangles the garment's renderer draws now.</summary>
    static long Triangles(ClothGarmentKey key)
    {
        var m = Smr(key)?.sharedMesh;
        if (!m) return -1;
        long n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
        return n;
    }

    // ------------------------------------------------------------ the frame (in memory only, never written)

    static RenderTexture rt;
    static Texture2D tex;

    /// <summary>
    /// The view camera's frame at the full-length framing of A (in front of her, the height from her feet to the top of her head filling 90 % of 1080 px at a
    /// 23-degree field of view), rendered into a 1920 x 1080 8-bit target without the view's overlays; the camera is put back as it was. Pixels in memory only.
    /// </summary>
    static Color32[] Frame()
    {
        var cam = Vp.ViewCamera;
        var bones = Rt.FindChara(a).Context.BodyBones;
        Vector3 hips = bones["cf_J_Hips"].position, head = bones["cf_J_Head"].position;
        float feet = new[] { "cf_J_Toes01_L", "cf_J_Toes01_R", "cf_J_Foot01_L", "cf_J_Foot01_R" }.Where(bones.ContainsKey).Select(n => bones[n].position.y).DefaultIfEmpty(hips.y - 9f).Min() - 0.2f;
        float crown = head.y + 1.6f, height = crown - feet;
        var centre = new Vector3(hips.x, (crown + feet) * 0.5f, hips.z);
        float dist = height / FrameFill * 0.5f / Mathf.Tan(FrameFov * 0.5f * Mathf.Deg2Rad);
        var t = cam.transform;
        Vector3 p0 = t.position;
        Quaternion r0 = t.rotation;
        float f0 = cam.fieldOfView;
        var tt0 = cam.targetTexture;
        var rect0 = cam.rect;
        if (rt == null)
        {
            rt = new RenderTexture(FrameW, FrameH, 24, RenderTextureFormat.ARGB32) { name = "TearLookPlay.frame" };
            rt.Create();
            tex = new Texture2D(FrameW, FrameH, TextureFormat.RGBA32, false);
        }
        var active = RenderTexture.active;
        try
        {
            t.SetPositionAndRotation(centre + new Vector3(0f, 0f, dist), Quaternion.Euler(0f, 180f, 0f));
            cam.fieldOfView = FrameFov;
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, FrameW, FrameH), 0, 0, false);
            return tex.GetPixels32();
        }
        finally
        {
            RenderTexture.active = active;
            t.SetPositionAndRotation(p0, r0);
            cam.fieldOfView = f0;
            cam.targetTexture = tt0;
            cam.rect = rect0;
            cam.ResetAspect();
        }
    }

    static int Diff(Color32[] x, Color32[] y)
    {
        if (x == null || y == null || x.Length != y.Length) return -1;
        int n = 0;
        for (int i = 0; i < x.Length; i++)
            if (x[i].r != y[i].r || x[i].g != y[i].g || x[i].b != y[i].b) n++;
        return n;
    }

    /// <summary>The materials of the garment's renderer whose shader declares the tear mark and has it on now.</summary>
    static List<Material> Marked(ClothGarmentKey key)
    {
        var l = new List<Material>();
        var smr = Smr(key);
        if (!smr) return l;
        foreach (var m in smr.sharedMaterials)
        {
            if (!m || !m.shader) continue;
            var kw = m.shader.keywordSpace.FindKeyword("_HS2_TEAR");
            if (kw.isValid && m.IsKeywordEnabled(kw)) l.Add(m);
        }
        return l;
    }

    static void SetMark(List<Material> mats, bool on)
    {
        foreach (var m in mats)
        {
            var kw = m.shader.keywordSpace.FindKeyword("_HS2_TEAR");
            if (kw.isValid) m.SetKeyword(kw, on);
        }
    }

    /// <summary>
    /// The look's own pixels now: the frame as drawn against the same frame with the tear mark off on the materials given (or those that carry it now), in
    /// one engine frame; with the noise of two renders of the frame as drawn. -1 without a frame.
    /// </summary>
    static int LookPx(ClothGarmentKey key, out int noise, out int marked, List<Material> mats = null)
    {
        mats ??= Marked(key);
        marked = mats.Count;
        var on1 = Frame();
        var on2 = Frame();
        noise = Diff(on1, on2);
        var was = mats.Select(m => m.IsKeywordEnabled(m.shader.keywordSpace.FindKeyword("_HS2_TEAR"))).ToList();
        SetMark(mats, false);
        Color32[] off;
        try { off = Frame(); }
        finally { for (int i = 0; i < mats.Count; i++) if (was[i]) SetMark(new List<Material> { mats[i] }, true); }
        return Diff(on1, off);
    }

    // ------------------------------------------------------------ «Quick tear»

    /// <summary>A click on «Quick tear» timed from the input: the seconds to the first operation in the garment and to the entry (-1: not within the cap).</summary>
    static long lastClickTs;

    /// <summary>(the lead's restatement after R3's pace set) A click's entry as a print in OPQ1's form: its time against QW7's 3 s, the CPU of the minute before
    /// the click (quiet under 15 %), the record's frames by kind, its longest frame and the rows that failed every place. Not judged here.</summary>
    static string EntryPrint(string id, double entry, DrapeQuickTear q)
    {
        bool quiet = CpuMinute.Quiet(lastClickTs, out string cpu);
        return $"{id} the click's entry {G(entry)} s (print; QW7's bar {G(HeavyEntry)} s; {cpu}: " +
               (quiet ? "quiet, " + (entry >= 0 && entry <= HeavyEntry ? "within" : "over") + " the bar" : "under load") + $"); {QuickClickTiming.Pace(q)}";
    }

    static IEnumerator QuickClick(ClothGarmentKey key, double cap, double[] times)
    {
        times[0] = times[1] = -1;
        yield return ShowPanel();
        var e = P?.Q("drape-quick-tear");
        yield return Reveal(e);
        if (!Check("the element drape-quick-tear", e != null && e.panel != null && e.worldBound.width > 0)) yield break;
        int ops0 = Part.Instance(a, key)?.TearOperations ?? 0, undos = Undos;
        ended = null;
        // (the second stretch) the click's way timed, print only: the stillness, the field and the panel at the click; the record's stamps after it
        var cs = Part.CharaState(a);
        double nowS = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        string state = $"at the click: still for {G(cs == null ? double.NaN : nowS - cs.StillSince)} s (the tracker's own time, read without a sample), the field " +
                       $"{Part.DrapeField(a, true).State}, the panel shown {Visible(P)}, a drape tool {(Tool != null ? Tool.Mode : "none")}";
        QuickClickTiming.Begin();
        long tClick = Stopwatch.GetTimestamp();
        lastClickTs = tClick;
        var sw = Stopwatch.StartNew();
        yield return Call(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(Pt(e.worldBound.center, "click")), ["frames"] = 1 });
        long tReturned = Stopwatch.GetTimestamp();
        if (!Ok) Check("ui.input", false, Short(lastText));
        while (sw.Elapsed.TotalSeconds < cap)
        {
            QuickClickTiming.Mark();
            if (times[0] < 0 && (Part.Instance(a, key)?.TearOperations ?? 0) > ops0) times[0] = sw.Elapsed.TotalSeconds;
            if (Undos > undos && Part.Busy(a) == ClothBusy.None) { times[1] = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        if (times[0] < 0 && (Part.Instance(a, key)?.TearOperations ?? 0) > ops0) times[0] = sw.Elapsed.TotalSeconds;
        QuickClickTiming.Mark();
        var deadline = Stopwatch.StartNew();
        while (ended?.Quick == null && deadline.Elapsed.TotalSeconds < 5) yield return null;   // the session's end (its record) after the entry
        Measure(QuickClickTiming.Table($"TIMING [{current}] the play session's click #{QuickClickTiming.Clicks}", tClick, tReturned, ended?.Quick,
            state + $"; the first tear seen at {G(times[0])} s, the entry at {G(times[1])} s; {Load()}"));
    }

    static string QuickText(DrapeQuickTear q) => q == null ? "no quick record" :
        $"amount {G(q.Amount)}, rips {q.Rips}, tears {q.Tears}, holes {q.Holes}, small holes {q.SmallHoles}, pieces {q.Pieces}, skipped {q.Skipped}, open {G(q.Open)}, seed {q.Seed}";

    static IEnumerator QP1()
    {
        if (!Want("QP1")) yield break;
        current = "QP1 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP1", "«Quick tear» at the default «Damage» on her top: visible within 1 s; the look's own change >= 300 px at a full-length view with «Bold»")) yield break;
        yield return Choose(top);
        yield return Idle();
        var btn = P.Q<Button>("drape-quick-tear");
        float dmg = P.GarmentValues?.Damage ?? float.NaN;
        if (!Check("Present: «Quick tear» shown and enabled for the top, «Damage» at its default 50 %", btn != null && Shown(btn) && Math.Abs(dmg - 0.5f) < 1e-6f,
                "enabled " + btn?.enabledInHierarchy + ", damage " + G(dmg))) yield break;
        var before = Frame();
        var beforeAgain = Frame();
        yield return Frames(1);
        var nextFrame = Frame();
        long tri0 = Triangles(top);
        var times = new double[2];
        int undos = Undos;
        yield return QuickClick(top, 10, times);
        yield return Idle();
        yield return Frames(3);
        var q = ended?.Quick;
        int lookPx = LookPx(top, out int noise, out int marked);
        var mats = Marked(top);
        SetMark(mats, false);
        Color32[] afterOff;
        try { afterOff = Frame(); }
        finally { SetMark(mats, true); }
        int meshPx = Diff(before, afterOff);
        var row = LookOf(top);
        string want = q == null ? "?" : Ui.L10n.Format(DrapeUndress.StatusQuickLevel, "50", q.Rips + q.Tears, q.Holes, q.SmallHoles, q.Pieces);
        yield return Until(() => Line == want, 1.0, ok);
        Measure($"QP1 «Quick tear» at 50 %: first tear at {G(times[0])} s, the entry at {G(times[1])} s; {QuickText(q)}; triangles {tri0} -> {Triangles(top)}; " +
                $"the frame (full length, {FrameW} x {FrameH}): the look's own {lookPx} px (two renders differ by {noise}; marked materials {marked}), the mesh tear's own {meshPx} px " +
                $"(two renders of the frame before: {Diff(before, beforeAgain)}, the next engine frame: {Diff(before, nextFrame)}); the mark {row?.Mark}, reach {G(row?.Reach ?? 0)}; the line '{Line}'");
        Measure(EntryPrint("QP1", times[1], q));   // (the lead's restatement after R3's pace set) OPQ1's form, a print
        Check("QP1 the first visible change within 1 s: the first tear lands in the top", times[0] >= 0 && times[0] <= Second, G(times[0]) + " s");
        Check("QP1 one entry «Quick tear»", times[1] >= 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothQuickTear, G(times[1]) + " s, entries " + (Undos - undos) + " «" + TopLabel + "»");
        Check("Present: the mesh tear's own change in the frame (look off) and the mark on", meshPx > 0 && marked > 0, meshPx + " px, marked " + marked);
        Check("QP1 the look's own change at a full-length view with «Bold» >= 300 px (more than the noise)", lookPx >= LookPxMin + Math.Max(0, noise), lookPx + " px (noise " + noise + ")");
        Check("QP1 the status line says what the click made at 50 %", q != null && ok[0], "'" + Line + "' (want '" + want + "')");
    }

    static IEnumerator QP2()
    {
        if (!Want("QP2")) yield break;
        current = "QP2 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP2", "«Heavy» (85 %) then «Quick tear»: the heavy set")) yield break;
        yield return Choose(top);
        yield return Idle();
        int undos = Undos;
        yield return Click("drape-damage-heavy");
        yield return PanelRead();
        float dmg = P.GarmentValues?.Damage ?? float.NaN;
        var slider = Sec?.Damage?.Slider;
        Check("QP2 «Heavy»: the garment's «Damage» 85 % (the slider shows it), one entry «Cloth»", Math.Abs(dmg - 0.85f) < 1e-6f && slider != null && Math.Abs(slider.Value - 85) < 1e-3
            && Undos == undos + 1 && TopLabel == OpLabels.Cloth, G(dmg) + ", slider " + G(slider?.Value ?? double.NaN) + ", entries " + (Undos - undos) + " «" + TopLabel + "»");
        long tri0 = Triangles(top);
        int ops0 = Part.Instance(a, top)?.TearOperations ?? 0;
        var times = new double[2];
        undos = Undos;
        yield return QuickClick(top, 20, times);
        yield return Idle();
        yield return Frames(2);
        var q = ended?.Quick;
        int ops1 = Part.Instance(a, top)?.TearOperations ?? -1;
        string want = q == null ? "?" : Ui.L10n.Format(DrapeUndress.StatusQuickLevel, "85", q.Rips + q.Tears, q.Holes, q.SmallHoles, q.Pieces);
        yield return Until(() => Line == want, 1.0, ok);
        if (!Check("QP2 the heavy click at 85 % made a rip, small hole or piece", q != null && (q.Rips > 0 || q.SmallHoles > 0 || q.Pieces > 0), QuickText(q)))
        {
            Measure($"QP2 «Quick tear» at 85 %: {QuickText(q)}");
            yield break;
        }
        Measure($"QP2 «Quick tear» at 85 %: first tear at {G(times[0])} s, the entry at {G(times[1])} s; {QuickText(q)}; operations {ops0} -> {ops1}; triangles {tri0} -> {Triangles(top)}; " +
                $"small holes held {Holes(top)}; entries {Undos - undos} «{TopLabel}»; the line '{Line}'");
        Check("QP2 the first visible change within 1 s", times[0] >= 0 && times[0] <= Second, G(times[0]) + " s");
        // (the lead's ruling for U's second stretch) the heavy set's counts are R3's (QD1, QD8; open defects at 70-100 %): printed here, not judged beyond the
        // reply - the click made a set (a reply with something placed) in one entry «Quick tear»
        Check("QP2 the heavy click made its set (the reply printed; the counts are R3's QD rows), one entry «Quick tear»",
            q != null && q.Rips + q.Tears + q.Holes + q.SmallHoles + q.Pieces > 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothQuickTear,
            QuickText(q) + "; entries " + (Undos - undos) + " «" + TopLabel + "»");
        Check("QP2 the operations: before + rips + tears + holes + 2 x pieces (the lead's ruling 2)", q != null && ops1 == ops0 + q.Rips + q.Tears + q.Holes + 2 * q.Pieces,
            ops0 + " -> " + ops1);
        Check("QP2 the status line says what the click made at 85 %", q != null && ok[0], "'" + Line + "' (want '" + want + "')");
        // (the lead's ruling after run u73a_c1) the click to the entry is QW7's time, T's bar of record on a quiet machine: printed here with the load, not judged
        // (the lead's restatement after R3's pace set) the entry print in OPQ1's form: the CPU of the minute before, the record's frames by kind, its longest frame,
        // the rows that failed every place; still a print (QW7's bar on a quiet machine is T's row)
        Measure(EntryPrint("QP2", times[1], q));
    }

    static IEnumerator QPD()
    {
        if (!Want("QPD")) yield break;
        current = "QPD setup";
        var ok = new bool[1];
        yield return Fresh(ok);
        if (!ok[0] || !Open("QPD", "«Damage» on a garment that is not cloth: the line says «Make cloth» comes first; gone after «Make cloth»")) yield break;
        yield return Choose(bottom);
        string want = Ui.L10n.Format("drape.damage.notCloth", "50");
        var hint = P.Q<Label>("drape-damage-hint");
        var btn = P.Q<Button>("drape-quick-tear");
        var slider = Sec?.Damage?.Slider;
        yield return Reveal(hint);
        Measure($"QPD not cloth: the line '{Sec?.DamageHintText}' (shown {Visible(hint)}), the slider enabled {slider?.enabledInHierarchy}, «Quick tear» enabled {btn?.enabledInHierarchy}");
        Check("QPD a garment that is not cloth: the line shows what a click uses and that «Make cloth» comes first; «Quick tear» enabled",
            hint != null && Visible(hint) && hint.text == want && btn != null && btn.enabledInHierarchy, "'" + hint?.text + "' (want '" + want + "')");
        yield return MakeCloth(bottom, ok);
        if (!Check("Present: «Make cloth» on the bottom", ok[0])) yield break;
        yield return Until(() => hint.resolvedStyle.display == DisplayStyle.None && slider != null && slider.enabledInHierarchy, Second, ok);
        Check("QPD after «Make cloth»: the line gone and the slider enabled within 1 s", ok[0], "'" + Sec?.DamageHintText + "', slider " + slider?.enabledInHierarchy);
    }

    // ------------------------------------------------------------ the section «Tear look»

    /// <summary>A torn top (a «Quick tear» at the default) with the look's section revealed and read.</summary>
    static IEnumerator TornTop(bool[] ok)
    {
        yield return Fresh(ok, "clothes:top");
        if (!ok[0]) yield break;
        yield return Choose(top);
        yield return Idle();
        var times = new double[2];
        yield return QuickClick(top, 10, times);
        yield return Idle();
        ok[0] = (Part.Instance(a, top)?.TearOperations ?? 0) > 0;
        Check("Present: her top torn by «Quick tear»", ok[0], (Part.Instance(a, top)?.TearOperations ?? 0) + " operations");
        yield return Reveal(P?.Q("drape-look-body"));
        yield return PanelRead();
    }

    /// <summary>The slider of a look value dragged through ui.input from where it stands to <paramref name="shown"/> (the panel's unit).</summary>
    static IEnumerator DragSlider(string value, double shown, bool[] ok)
    {
        ok[0] = false;
        var row = P.Q("drape-look-" + value);
        var slider = row?.Q<Slider>("slider");
        yield return Reveal(row);
        var drag = slider?.Q("unity-dragger");
        var track = slider?.Q("unity-drag-container");
        if (!Check("Present: the slider of " + value, slider != null && drag != null && track != null)) yield break;
        float frac = (float)((shown - slider.lowValue) / (slider.highValue - slider.lowValue));
        var tb = track.worldBound;
        float dw = drag.worldBound.width;
        var from = drag.worldBound.center;
        var to = new Vector2(tb.xMin + dw / 2f + frac * (tb.width - dw), from.y);
        yield return In(Pt(from, "down"), Pt(Vector2.Lerp(from, to, 0.5f), "move"), Pt(to, "move"), Pt(to, "up"));
        ok[0] = true;
    }

    static IEnumerator QP3()
    {
        if (!Want("QP3")) yield break;
        current = "QP3 setup";
        var ok = new bool[1];
        yield return TornTop(ok);
        if (!ok[0] || !Open("QP3", "«Fray width» dragged from 3 to 6 mm: the look's pixels change within 1 s; the drag is one entry (QU3)")) yield break;
        yield return Click("drape-look-fine");
        yield return PanelRead();
        float fw0 = LookOf(top)?.Values?.FrayWidth ?? float.NaN;
        int px3 = LookPx(top, out int noise3, out int marked);
        int undos = Undos;
        yield return DragSlider(ClothValues.FrayWidth, 6.0, ok);
        if (!ok[0]) yield break;
        var sw = Stopwatch.StartNew();
        int px6 = px3, noise6 = 0;
        double at = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            px6 = LookPx(top, out noise6, out _);
            if (Math.Abs(px6 - px3) >= Math.Max(Qp3PxMin, Qp3Share * px3)) { at = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        yield return PanelRead();
        float fw1 = LookOf(top)?.Values?.FrayWidth ?? float.NaN;
        Measure($"QP3 «Fray width» {G(fw0 * 100)} -> {G(fw1 * 100)} mm by a drag: the look's pixels {px3} (noise {noise3}, marked {marked}) -> {px6} (noise {noise6}) at {G(at)} s; " +
                $"entries {Undos - undos} «{TopLabel}»");
        Check("Present: «Fine» set 3 mm and the drag 6 mm (+- 0.3), the look drawn", Math.Abs(fw0 - 0.03f) < 1e-5f && Math.Abs(fw1 - 0.06f) <= 0.003f && px3 > 0 && marked > 0,
            G(fw0 * 100) + " / " + G(fw1 * 100) + " mm, " + px3 + " px");
        Check("QP3 the look's pixels change >= 20 % and >= 100 px within 1 s", at >= 0, px3 + " -> " + px6 + " px at " + G(at) + " s");
        Check("QU3 the drag is one entry «Tear look»", Undos == undos + 1 && TopLabel == OpLabels.ClothLook, "entries " + (Undos - undos) + " «" + TopLabel + "»");
    }

    static IEnumerator QP4()
    {
        if (!Want("QP4")) yield break;
        current = "QP4 setup";
        var ok = new bool[1];
        yield return TornTop(ok);
        if (!ok[0] || !Open("QP4", "«Show the frayed look» off: the frame is the mesh's own within 1 s; on again: the look back within 1 s")) yield break;
        var mats = Marked(top);
        int px0 = LookPx(top, out int noise0, out int marked, mats);
        var toggle = P.Q<Toggle>("drape-look-on");
        yield return Reveal(toggle);
        if (!Check("Present: the switch on, the look drawn (>= 300 px against the mark off)", toggle != null && toggle.value && px0 >= LookPxMin && marked > 0,
                "switch " + toggle?.value + ", " + px0 + " px (noise " + noise0 + "), marked " + marked)) yield break;
        int undos = Undos;
        var sw = Stopwatch.StartNew();
        yield return In(Pt(toggle.worldBound.center, "click"));
        int pxOff = px0;
        double offAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            pxOff = LookPx(top, out _, out _, mats);   // the frame as drawn against the same frame with the mark forced off on the materials that had it
            if (pxOff == 0) { offAt = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        Check("QP4 off: the frame equals the mesh's own cut within 1 s, one entry «Tear look»", offAt >= 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothLook,
            px0 + " -> " + pxOff + " px at " + G(offAt) + " s, entries " + (Undos - undos) + " «" + TopLabel + "»");
        yield return PanelRead();
        sw.Restart();
        yield return In(Pt(toggle.worldBound.center, "click"));
        int pxOn = 0;
        double onAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            pxOn = LookPx(top, out _, out _);
            if (pxOn >= LookPxMin) { onAt = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        Measure($"QP4 the look switched off: {px0} -> {pxOff} px at {G(offAt)} s; on again: {pxOn} px at {G(onAt)} s");
        Check("QP4 on again: the look back (>= 300 px) within 1 s", onAt >= 0, pxOn + " px at " + G(onAt) + " s");
    }

    static IEnumerator QP9()
    {
        if (!Want("QP9")) yield break;
        current = "QP9 setup";
        var ok = new bool[1];
        yield return TornTop(ok);
        if (!ok[0] || !Open("QP9", "«Fine», «Bold», «Same look for all garments»: one entry each, the values of spec 7.4")) yield break;
        int undos = Undos;
        yield return Click("drape-look-fine");
        yield return PanelRead();
        var v = LookOf(top)?.Values;
        bool fine = v != null && Same(v.FrayWidth, ClothValues.FineFrayWidth) && Same(v.Threads, ClothValues.FineThreads) && Same(v.ThreadPitch, ClothValues.FineThreadPitch)
            && Same(v.ThreadLength, ClothValues.FineThreadLength) && Same(v.Ragged, ClothValues.FineRagged) && Same(v.RaggedSize, ClothValues.FineRaggedSize)
            && Same(v.EdgeTint, ClothValues.FineEdgeTint) && Same(v.EdgeBand, ClothValues.FineEdgeBand);
        Check("QP9 «Fine»: the eight values of «Fine», one entry «Tear look»", fine && Undos == undos + 1 && TopLabel == OpLabels.ClothLook, Values(v) + ", entries " + (Undos - undos));
        // the copy while the top holds «Fine»: her bottom (not cloth) takes the nine values
        undos = Undos;
        yield return Click("drape-look-same");
        yield return PanelRead();
        var vb = LookOf(bottom)?.Values;
        bool copied = vb != null && v != null && Same(vb.FrayWidth, v.FrayWidth) && Same(vb.Threads, v.Threads) && Same(vb.ThreadPitch, v.ThreadPitch) && Same(vb.ThreadLength, v.ThreadLength)
            && Same(vb.Ragged, v.Ragged) && Same(vb.RaggedSize, v.RaggedSize) && Same(vb.EdgeTint, v.EdgeTint) && Same(vb.EdgeBand, v.EdgeBand) && vb.FrayHems == v.FrayHems;
        Check("QP9 «Same look for all garments of BR-Chan»: her bottom holds the top's values, one entry «Tear look»", copied && Undos == undos + 1 && TopLabel == OpLabels.ClothLook,
            "bottom " + Values(vb) + ", entries " + (Undos - undos) + " «" + TopLabel + "»");
        undos = Undos;
        yield return Click("drape-look-bold");
        yield return PanelRead();
        v = LookOf(top)?.Values;
        bool bold = v != null && Same(v.FrayWidth, ClothValues.DefaultFrayWidth) && Same(v.Threads, ClothValues.DefaultThreads) && Same(v.ThreadPitch, ClothValues.DefaultThreadPitch)
            && Same(v.ThreadLength, ClothValues.DefaultThreadLength) && Same(v.Ragged, ClothValues.DefaultRagged) && Same(v.RaggedSize, ClothValues.DefaultRaggedSize)
            && Same(v.EdgeTint, ClothValues.DefaultEdgeTint) && Same(v.EdgeBand, ClothValues.DefaultEdgeBand);
        Check("QP9 «Bold»: the eight values of «Bold» (the defaults), one entry «Tear look»", bold && Undos == undos + 1 && TopLabel == OpLabels.ClothLook, Values(v) + ", entries " + (Undos - undos));
        var sliders = Look?.Sliders;
        Check("QP9 the sliders show «Bold» in the panel's unit (fray width 10 mm, threads 55 %)", sliders != null && sliders.Count == 8
            && Math.Abs(sliders[0].Slider.Value - 10) < 1e-3 && Math.Abs(sliders[1].Slider.Value - 55) < 1e-3, sliders == null ? "none" : string.Join(", ", sliders.Select(s => s.Value + " " + G(s.Slider.Value))));
    }

    static bool Same(float x, float y) => Math.Abs(x - y) <= 1e-6f;
    static string Values(ClothLookValues v) => v == null ? "no values" :
        $"fray {G(v.FrayWidth)}, threads {G(v.Threads)}, pitch {G(v.ThreadPitch)}, length {G(v.ThreadLength)}, ragged {G(v.Ragged)}, size {G(v.RaggedSize)}, tint {G(v.EdgeTint)}, band {G(v.EdgeBand)}, hems {v.FrayHems}";

    static IEnumerator QP10()
    {
        if (!Want("QP10")) yield break;
        current = "QP10 setup";
        var ok = new bool[1];
        yield return TornTop(ok);
        if (!ok[0] || !Open("QP10", "a 6.4 shader item moves her torn top off the garment shaders: the weak-point line within 1 s")) yield break;
        var row = LookOf(top);
        Check("Present: the top draws the look (mark on) and its weak-point line is empty", row?.Mark == "on" && Look?.WeakText == "", "mark " + row?.Mark + ", '" + Look?.WeakText + "'");
        // a shader of the 6.4 list that cannot draw the mark, and the top's material names as stored
        yield return Call(new { cmd = "materials.shaders" });
        var listed = (last?["shaders"] as JArray)?.Select(s => (string)s["name"]).Where(n => n != null && Shader.Find(n) is Shader sh && !sh.keywordSpace.FindKeyword("_HS2_TEAR").isValid).ToList()
            ?? new List<string>();
        string shader = listed.FirstOrDefault(n => n.IndexOf("Standard", StringComparison.OrdinalIgnoreCase) >= 0) ?? listed.FirstOrDefault();   // without the mark; Standard's family first
        var smr = Smr(top);
        var names = smr ? smr.sharedMaterials.Where(m => m).Select(m => m.name.Replace(" (Instance)", "")).Distinct().ToList() : new List<string>();
        if (!Check("Present: a shader of the 6.4 list without the mark and the top's materials", shader != null && names.Count > 0, shader + " / " + string.Join(", ", names))) yield break;
        var items = new JArray(names.Select(n => (object)new JObject { ["type"] = "shader", ["material"] = n, ["shader"] = shader }).ToArray());
        var sw = Stopwatch.StartNew();
        yield return Call(new JObject { ["cmd"] = "chara.edit.materials.set", ["key"] = a, ["target"] = "clothes:top", ["items"] = items });
        if (!Check("Present: chara.edit.materials.set", Ok, Short(lastText))) yield break;
        string want = Ui.L10n.Format(DrapeLookSection.WeakShader, top.Renderer);
        yield return Until(() => (Look?.WeakText ?? "").Contains(want), Second + 2 * DrapePanel.RefreshSeconds, ok);
        var weak = P?.Q<Label>("drape-look-weak");
        Measure($"QP10 the top's materials {string.Join(", ", names)} -> {shader}: the line '{Look?.WeakText}' at {G(sw.Elapsed.TotalSeconds)} s (shown {Visible(weak)}); the mark {LookOf(top)?.Mark}");
        Check("QP10 the weak-point line names the top within 1 s (and a panel read)", ok[0] && Visible(weak), "'" + Look?.WeakText + "' (want '" + want + "')");
    }

    // ------------------------------------------------------------ the tool: «Mend», «Weak spots», the small «Cut» click

    static IEnumerator QP5()
    {
        if (!Want("QP5")) yield break;
        current = "QP5 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP5", "«Mend» mode over a tear of the «Tear» mode: the triangles back within 1 s; one entry «Mend tears»; the status line")) yield break;
        long tri0 = Triangles(top);
        yield return Mode(DrapeTool.ModeTear);
        if (!Check("Present: a point of the view on the top", OnGarment(top, out var on, out var w), find)) yield break;
        Vector2 to = On(w + Vp.ViewCamera.transform.right * 1f);
        var path = new List<Vector2>();
        yield return In(Pt(on, "down"));
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < Second)
        {
            var p = Vector2.Lerp(on, to, (float)Math.Min(1.0, sw.Elapsed.TotalSeconds / Second));
            path.Add(p);
            yield return In(Pt(p, "move"));
        }
        yield return In(Pt(to, "up"));
        yield return Idle();
        yield return Frames(2);
        int ops0 = Part.Instance(a, top)?.TearOperations ?? 0;
        long tri1 = Triangles(top);
        if (!Check("Present: the stroke tore the top", ops0 > 0 && tri1 != tri0, ops0 + " operations, triangles " + tri0 + " -> " + tri1)) yield break;
        yield return Mode(DrapeTool.ModeMend);
        var tool = Tool;
        int undos = Undos;
        yield return In(Pt(on, "down"));
        if (!Check("QP5 the press is claimed", tool != null && tool.Pressing, "'" + (tool?.RefusalText ?? tool?.StatusText ?? "") + "'")) { yield return In(Pt(on, "up")); yield break; }
        foreach (var p in path.Where((_, i) => i % 2 == 0)) yield return In(Pt(p, "move"));
        sw.Restart();
        yield return In(Pt(to, "up"));
        double backAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            if ((Part.Instance(a, top)?.TearOperations ?? -1) == 0 && Triangles(top) == tri0) { backAt = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        yield return PanelRead();
        var m = tool.LastMend;
        string want = m == null ? "?" : Ui.L10n.Format(DrapeUndress.StatusMended, m.Mended, m.Holes, m.Dependents);
        Measure($"QP5 «Mend» over the stroke ({tool.StrokePoints} points): operations {ops0} -> {Part.Instance(a, top)?.TearOperations}, triangles {tri1} -> {Triangles(top)} (untorn {tri0}) at {G(backAt)} s; " +
                $"mended {m?.Mended}, operations {m?.Operations}, dependents {m?.Dependents}, holes {m?.Holes}, left {m?.Left}; entries {Undos - undos} «{TopLabel}»; the line '{Line}'");
        Check("QP5 the triangles back within 1 s of the release, one entry «Mend tears»", backAt >= 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothMend,
            G(backAt) + " s, entries " + (Undos - undos) + " «" + TopLabel + "»");
        Check("QP5 the status line says what was mended", m != null && m.Mended >= 1 && Line == want, "'" + Line + "' (want '" + want + "')");
        yield return Mode(DrapeTool.ModeOff);
    }

    /// <summary>The painted vertices of the garment's definition: above neutral, and below it.</summary>
    static (int up, int down, int n) Painted(ClothGarmentKey key)
    {
        var e = Ui.Ops.ClothBlock(a)?.Find(key);
        var d = e == null ? null : ClothEdits.DefinitionOf(e, Ui.Model.File?.Res, out _);
        var b = d?.WeakSpots;
        if (b == null) return (0, 0, -1);
        return (b.Count(x => x > ClothWeakSpots.Neutral), b.Count(x => x < ClothWeakSpots.Neutral), b.Length);
    }

    /// <summary>One render of the view camera with what the gizmo pass holds (the tool's Draw runs); nothing is read back.</summary>
    static void RenderView()
    {
        var cam = Vp.ViewCamera;
        var t = RenderTexture.GetTemporary(Mathf.Max(64, cam.pixelWidth), Mathf.Max(64, cam.pixelHeight), 24, RenderTextureFormat.ARGB32);
        var prevT = cam.targetTexture;
        var prevR = cam.rect;
        Host.GizmosIntoTargets = true;
        try
        {
            cam.targetTexture = t;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
        }
        finally
        {
            cam.targetTexture = prevT;
            cam.rect = prevR;
            Host.GizmosIntoTargets = false;
            RenderTexture.ReleaseTemporary(t);
        }
    }

    static IEnumerator QP6()
    {
        if (!Want("QP6")) yield break;
        current = "QP6 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP6", "«Weak spots» mode: a stroke paints the definition's section 6 and shows; a right drag paints it back")) yield break;
        var p0 = Painted(top);
        yield return Mode(DrapeTool.ModeWeakSpots);
        var tool = Tool;
        if (!Check("Present: a point of the view on the top", OnGarment(top, out var on, out var w), find)) yield break;
        Vector2 to = On(w + Vp.ViewCamera.transform.right * 0.6f);
        int undos = Undos;
        yield return In(Pt(on, "down"));
        if (!Check("QP6 the press is claimed", tool != null && tool.Pressing, "'" + (tool?.RefusalText ?? tool?.StatusText ?? "") + "'")) { yield return In(Pt(on, "up")); yield break; }
        for (int k = 1; k <= 8; k++) yield return In(Pt(Vector2.Lerp(on, to, k / 8f), "move"));
        var sw = Stopwatch.StartNew();
        yield return In(Pt(to, "up"));
        double shownAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            yield return In(Pt(Vector2.Lerp(on, to, 0.5f), "move"));   // the hover: the tool draws the paint of the garment under the pointer
            RenderView();
            if (tool.DrawnWeakSpots > 0) { shownAt = sw.Elapsed.TotalSeconds; break; }
        }
        var p1 = Painted(top);
        Measure($"QP6 a stroke of {tool.StrokePoints} points: painted (above / below neutral of n) {p0.up}/{p0.down}/{p0.n} -> {p1.up}/{p1.down}/{p1.n}; the vertices the op painted {tool.LastPainted}; " +
                $"the overlay's crosses {tool.DrawnWeakSpots} at {G(shownAt)} s; entries {Undos - undos} «{TopLabel}»");
        Check("QP6 the stroke paints the definition's section 6 (vertices above neutral), one entry «Weak spots»", p0.n < 0 && p1.n > 0 && p1.up > 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothWeakSpots,
            p1.up + " of " + p1.n + ", entries " + (Undos - undos) + " «" + TopLabel + "»");
        Check("QP6 the paint shows in the view within 1 s (the tool's crosses)", shownAt >= 0, tool.DrawnWeakSpots + " crosses at " + G(shownAt) + " s");
        undos = Undos;
        yield return In(Pt(on, "down", 1));
        for (int k = 1; k <= 8; k++) yield return In(Pt(Vector2.Lerp(on, to, k / 8f), "move", 1));
        yield return In(Pt(to, "up", 1));
        yield return Frames(2);
        var p2 = Painted(top);
        Measure($"QP6 a right drag over it: above neutral {p1.up} -> {p2.up}, below {p1.down} -> {p2.down}; entries {Undos - undos} «{TopLabel}»");
        Check("QP6 a right drag paints it back (fewer vertices above neutral), one entry «Weak spots»", p2.up < p1.up && Undos == undos + 1 && TopLabel == OpLabels.ClothWeakSpots,
            p1.up + " -> " + p2.up + ", entries " + (Undos - undos));
        yield return Mode(DrapeTool.ModeOff);
    }

    static IEnumerator QP7()
    {
        if (!Want("QP7")) yield break;
        current = "QP7 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP7", "a «Cut» click at the default size on her top: a small hole within 1 s (the lead's ruling 1); «Remove small holes»")) yield break;
        yield return Choose(top);
        yield return Reveal(P?.Q("drape-look-body"));
        long tri0 = Triangles(top);
        int holes0 = Holes(top), px0 = LookPx(top, out _, out int marked0);
        float size = DrapeToolValues.Radius;
        yield return Mode(DrapeTool.ModeCut);
        var tool = Tool;
        if (!Check("Present: a point of the view on the top, the default size " + G(size * 10) + " cm, no small hole and no look before", OnGarment(top, out var on, out _) && holes0 == 0 && px0 == 0
                && Math.Abs(size - StudioOps.DrapeRadius) < 1e-6f, find + "; holes " + holes0 + ", look " + px0 + " px, marked " + marked0)) yield break;
        int undos = Undos;
        var sw = Stopwatch.StartNew();
        yield return In(Pt(on, "down"), Pt(on, "up"));
        double holeAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            if (Holes(top) == holes0 + 1) { holeAt = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        yield return Frames(2);
        int px1 = LookPx(top, out int noise1, out int marked1);
        string want = Ui.L10n.Get(DrapeUndress.StatusSmallHole);
        yield return Until(() => Line == want, 1.0, ok);
        RenderView();
        yield return PanelRead();
        RenderView();
        int dots = Look?.DrawnDots ?? -1;
        var row = LookOf(top);
        Measure($"QP7 a click at {G(size * 5)} units of radius: small hole {LastHole(row)} at {G(holeAt)} s (the tool's small {tool.LastCutSmall}); triangles {tri0} -> {Triangles(top)}; " +
                $"the look's pixels {px0} -> {px1} (noise {noise1}, marked {marked1}); the section's dots {dots}; entries {Undos - undos} «{TopLabel}»; the line '{Line}'");
        Check("QP7 a small hole within 1 s, the triangles unchanged, one entry «Hole»", holeAt >= 0 && tool.LastCutSmall && Triangles(top) == tri0 && Undos == undos + 1 && TopLabel == OpLabels.ClothHole,
            G(holeAt) + " s, triangles " + tri0 + " -> " + Triangles(top) + ", entries " + (Undos - undos) + " «" + TopLabel + "»");
        Check("QP7 the look's pixels > 0 against the mark off (the hole drawn), the line «Small hole: …»", px1 > Math.Max(0, noise1) && marked1 > 0 && ok[0], px1 + " px, '" + Line + "'");
        Check("QP7 its dot in the view while the section is open", dots >= 1, dots.ToString());
        yield return Mode(DrapeTool.ModeOff);
        undos = Undos;
        yield return Click("drape-look-remove-holes");
        yield return Frames(1);
        Check("QP7 «Remove small holes»: no small hole at the next frame, one entry «Mend tears»", Holes(top) == 0 && Undos == undos + 1 && TopLabel == OpLabels.ClothMend,
            "holes " + Holes(top) + ", entries " + (Undos - undos) + " «" + TopLabel + "»");
    }

    static string LastHole(UndressLookRow row)
    {
        var h = row?.Holes?.LastOrDefault();
        return h == null ? "none" : $"at ({G(h.At.X)}, {G(h.At.Y)}, {G(h.At.Z)}) r {G(h.R)} from {h.From}";
    }

    // ------------------------------------------------------------ the Ragdoll panel's shots

    static RagdollPanel R => RagdollPanel.Current;

    /// <summary>The shot holes of every garment of A (the block's look entries).</summary>
    static int ShotHoles() => Ui.Ops.ClothBlock(a)?.Looks?.Sum(e => e?.Holes?.Count(h => h != null && h.From == ClothSmallHole.FromShot) ?? 0) ?? 0;

    static IEnumerator RClick(string name)
    {
        var e = R?.Q(name);
        yield return Reveal(e);
        if (!Check("the element " + name, e != null && e.panel != null && e.worldBound.width > 0)) yield break;
        yield return In(Pt(e.worldBound.center, "click"));
        yield return Frames(2);
    }

    static IEnumerator QP8()
    {
        if (!Want("QP8")) yield break;
        current = "QP8 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QP8", "the Ragdoll panel's switch and size mirror the options; a shot holes her top within 1 s; with the switch off no hole")) yield break;
        var ui = Ui;
        yield return PanelLeft(RagdollUiModule.PanelId);
        var toggle = R?.Q<Toggle>("ragdoll-shot-holes");
        var size = R?.Q<NumberSlider>("ragdoll-shot-hole-size");
        yield return Reveal(toggle);
        yield return PlayModeHarness.WaitRealtime(2 * RagdollPanel.RefreshSeconds + 0.05);
        bool opt0 = ui.Options.Bool(OptionDefs.StudioShotHoles);
        float mm0 = ui.Options.Float(OptionDefs.StudioShotHoleSize);
        if (!Check("Present: the switch and the size show the options (on, 5 mm)", toggle != null && size != null && toggle.value == opt0 && opt0 && Math.Abs(size.Value - mm0) < 1e-3 && Math.Abs(mm0 - 5f) < 1e-3,
                "switch " + toggle?.value + " / option " + opt0 + ", size " + G(size?.Value ?? double.NaN) + " / option " + G(mm0))) yield break;
        yield return In(Pt(toggle.worldBound.center, "click"));
        Check("QP8 the switch sets the option at once", !ui.Options.Bool(OptionDefs.StudioShotHoles) && !toggle.value, "option " + ui.Options.Bool(OptionDefs.StudioShotHoles));
        ui.Options.Set(OptionDefs.StudioShotHoles, true);   // as the Options page writes it
        yield return Until(() => toggle.value, 2 * RagdollPanel.RefreshSeconds + 0.1, ok);
        Check("QP8 the option set elsewhere shows on the switch", ok[0], "switch " + toggle.value);
        ui.Options.Set(OptionDefs.StudioShotHoleSize, 8);
        yield return Until(() => Math.Abs(size.Value - 8) < 1e-3, 2 * RagdollPanel.RefreshSeconds + 0.1, ok);
        Check("QP8 the size set elsewhere shows on the slider", ok[0], G(size.Value));
        ui.Options.Set(OptionDefs.StudioShotHoleSize, mm0);
        // a shot through her top (no ragdoll world: the bullet still holes the clothes): the option must reach the runtime's shot holes first
        ui.Options.Set(OptionDefs.StudioShotHoles, false);
        yield return Frames(2);
        bool follows = !ClothShotHoles.On;
        ui.Options.Set(OptionDefs.StudioShotHoles, true);
        yield return Frames(2);
        follows = follows && ClothShotHoles.On;
        if (!Check("QP8 the option studio.shotHoles reaches ClothShotHoles.On (off, then on)", follows, "On " + ClothShotHoles.On)) yield break;
        yield return RClick("ragdoll-shoot");
        if (!Check("Present: the ragdoll tool shoots", R?.Mode == RagdollPanel.ModeShoot, "mode " + R?.Mode)) yield break;
        if (!Check("Present: a point of the view on the top", OnGarment(top, out var on, out _), find)) yield break;
        int h0 = Holes(top, ClothSmallHole.FromShot), undos = Undos;
        var sw = Stopwatch.StartNew();
        yield return In(Pt(on, "down"), Pt(on, "up"));
        double holeAt = -1;
        while (sw.Elapsed.TotalSeconds < Second)
        {
            if (Holes(top, ClothSmallHole.FromShot) > h0) { holeAt = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        yield return PlayModeHarness.WaitRealtime(0.5);   // (fix 1) the shot's later garments are tested in later frames (R2's frame budget): let them land
        int h1 = Holes(top, ClothSmallHole.FromShot), all1 = ShotHoles();
        // (fix 1) the panel's line counts the shot holes of every garment of the character, not the top's alone
        string want = ui.L10n.Format("ragdoll.status.holes", all1.ToString(System.Globalization.CultureInfo.InvariantCulture));
        yield return Until(() => R?.ShotHolesText == want, 2 * RagdollPanel.RefreshSeconds + 0.1, ok);
        Measure($"QP8 a shot: the top's shot holes {h0} -> {h1} at {G(holeAt)} s ({LastHole(LookOf(top))}), every garment's {all1}; entries {Undos - undos}; the line '{R?.ShotHolesText}'");
        Check("QP8 the shot holes her top within 1 s, no history entry, the line counts the character's shot holes", holeAt >= 0 && Undos == undos && ok[0],
            G(holeAt) + " s, entries " + (Undos - undos) + ", '" + R?.ShotHolesText + "' (want '" + want + "')");
        // (fix 1) the shoot button's reveal scrolled the panel: reveal the switch again before the click, and print the option the click left
        yield return Reveal(toggle);
        yield return In(Pt(toggle.worldBound.center, "click"));
        bool offNow2 = !ui.Options.Bool(OptionDefs.StudioShotHoles);
        int h2 = Holes(top, ClothSmallHole.FromShot), all2 = ShotHoles();
        yield return In(Pt(on, "down"), Pt(on, "up"));
        yield return PlayModeHarness.WaitRealtime(Second);
        Check("QP8 with the switch off a shot makes no hole", offNow2 && !toggle.value && Holes(top, ClothSmallHole.FromShot) == h2 && ShotHoles() == all2,
            "option off " + offNow2 + ", switch " + toggle.value + "; the top " + h2 + " -> " + Holes(top, ClothSmallHole.FromShot) + ", every garment " + all2 + " -> " + ShotHoles());
        ui.Options.Set(OptionDefs.StudioShotHoles, true);
        yield return RClick("ragdoll-mode-off");
    }

    // ------------------------------------------------------------ QPF: the no-flap sentence (the lead's third small set, after R3's aa571e33)

    const string MaskedPants = "o_bot_pants_sports1_a";
    /// <summary>The seeds tried in order on the masked sports pants at 85 %: whether the set's first hole finds a place for its flaps depends on where the
    /// set's tears fall, so the fixture is the first seed whose click names no place (each on a fresh fixture).</summary>
    static readonly uint[] NoFlapSeeds = { 7302u, 7303u, 7304u, 7305u, 7306u, 7307u, 7308u, 7309u, 7310u, 7311u, 7312u, 7313u };
    const float NoFlapAmount = 0.85f;

    /// <summary>A change of A's cloth block, not recorded, applied at once (UndressTest's Edit); null, or why it failed.</summary>
    static string EditBlock(Func<CharaCloth, string> change)
    {
        var b = ((CharaNodeState)Rt.Model.Find(a).State).Cloth.Clone();
        string why = change(b);
        if (why != null) return why;
        var r = Ui.Session.Commands.Execute(new ClothEditCommand(a, b, ClothEditCommand.LabelCloth), ExecuteOptions.NotRecorded);
        Rt.ApplyNow();
        return r.Ok || r.Status == CommandStatus.NoOp ? null : r.Code + ": " + r.Message;
    }

    /// <summary>A drape run of an op waited by real time (UndressTest's Wait), then applied; a refused op as a run done with its code.</summary>
    static IEnumerator WaitRun(OpResult r, DrapeRun[] got, double cap = 60)
    {
        if (!r.Ok) { got[0] = new DrapeRun { Done = true, ErrorCode = r.Code, Error = r.Message }; yield break; }
        var run = r.Value as DrapeRun;
        if (run == null) { got[0] = new DrapeRun { Done = true, ErrorCode = "internal", Error = "no run" }; yield break; }
        var ok = new bool[1];
        yield return Until(() => run.Done, cap, ok);
        Rt.ApplyNow();
        yield return Frames(2);
        got[0] = run;
    }

    /// <summary>
    /// QD9's plain fixture in the app (UndressTest's WalkScene with the masked outfit and kinds 3-7 off, or DmTarget's trial outfit): a fresh scene with BR-Chan
    /// added by the UI, her physics and look off, the idle row at 0 standing still, the outfit put on, cloth.use still on her bottom's readable renderer with the
    /// most vertices, the field at 0.05; the masked outfit also its accessories hidden, its masks at coverage and cloth.cut's hole of radius 0.5 at the kept
    /// particle nearest the member's region. got[0]: the bottom's key (default when the fixture failed or the trial outfit is absent).
    /// </summary>
    static IEnumerator PlainBottom(bool masked, bool[] ok, ClothGarmentKey[] got)
    {
        got[0] = default;
        yield return Fresh(ok);
        if (!ok[0]) yield break;
        ok[0] = false;
        string what = masked ? "the masked outfit" : "the trial outfit";
        yield return Call(new { cmd = "chara.motion", key = a, physics = false, look = false });
        if (!Check("Present: her physics and look off (" + what + ", setup)", Ok, Short(lastText))) yield break;
        yield return Call(new { cmd = "chara.anime", key = a, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
        if (!Check("Present: the idle row at 0, still (" + what + ", setup)", Ok, Short(lastText))) yield break;
        yield return Frames(3);
        int put = 0;
        if (masked)
            foreach (var (path, item) in MosaicTest.MaskedOutfit)
            {
                var op = Ui.Ops.ChangeItem(new[] { a }, path, item);
                if (op != null && !op.Ok) { Check("Present: the masked outfit " + path + " " + item + " (setup)", false, op.Code + " " + op.Message); yield break; }
                put++;
            }
        else
            foreach (var (path, guid, id, item) in UndressTest.TrialOutfit)
            {
                yield return Call(new { cmd = "chara.edit.list", key = a, path, limit = 10000 });
                var rows = (last?["rows"] as JArray) ?? (last?["result"]?["rows"] as JArray);
                string want = "#" + id.ToString(System.Globalization.CultureInfo.InvariantCulture), rf = null;
                foreach (var row in rows ?? new JArray())
                {
                    string s = (string)row["ref"];
                    if (s != null && s.EndsWith(want, StringComparison.Ordinal) && string.Equals(s.Substring(0, s.Length - want.Length), guid, StringComparison.OrdinalIgnoreCase)) { rf = s; break; }
                }
                if (rf == null) { Info($"development input absent: {item} ({guid}#{id}) is not in the catalogue; it is not worn"); continue; }
                var op = Ui.Ops.ChangeItem(new[] { a }, "appearance." + path, rf);
                if (op != null && !op.Ok) { Info($"{item}: {path} {rf}: {op.Code} {op.Message}"); continue; }
                put++;
            }
        Rt.ApplyNow();
        yield return Frames(3);
        if (!masked)
        {
            if (put < 2) { NotRun("QPF's trial skirt", "the trial outfit is not in the catalogue (" + put + " of " + UndressTest.TrialOutfit.Length + " worn)"); yield break; }
            yield return Call(new { cmd = "chara.anime", key = a, group = 19, category = 0, no = 0, time = 0f, speed = 0f });
            yield return Frames(3);
        }
        else
        {
            var st = Ui.Ops.SetClothesStates(new[] { a }, Enumerable.Range(3, 5).Select(k => (k, 2)).ToList(), false, ExecuteOptions.NotRecorded);
            if (!Check("Present: the clothes kinds 3-7 off (setup)", st.Ok, st.Code + " " + st.Message)) yield break;
            Rt.ApplyNow();
            yield return Frames(2);
            var acc = Rt.FindChara(a)?.Context?.Accessories;
            if (acc != null) foreach (var x in acc) if (x?.Object && x.Object.activeSelf) x.Object.SetActive(false);
        }
        var key = Worn("clothes:bottom");
        if (!Check("Present: a readable bottom in " + what + (masked ? " (" + MaskedPants + ")" : ""), key.Renderer != null && (!masked || key.Renderer == MaskedPants), key.Renderer ?? "none")) yield break;
        string why = EditBlock(b => ClothEdits.Use(b, key, ClothPartEntry.ModeStill, null, out string w) == null ? w ?? "no entry" : null);
        if (!Check("Present: cloth.use still on " + key.Renderer + " (setup)", why == null, why)) yield break;
        var bake = Part.Bake(a, 0.05f);
        var baked = new bool[1];
        yield return Until(() => bake.Done, 120, baked);
        if (!Check("Present: the body field at 0.05 (setup)", baked[0] && bake.ErrorCode == null, bake.ErrorCode + " " + bake.Error)) yield break;
        if (masked)
        {
            why = EditBlock(b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
            if (!Check("Present: the three mask switches at coverage (setup)", why == null, why)) yield break;
            yield return Frames(2);
            var c = MosaicTest.UndressRegionCentre(Rt.FindChara(a).Context);
            var inst = Part.CharaState(a)?.Instances.FirstOrDefault(i => i.Key.Equals(key));
            if (!Check("Present: the member's region and the bottom's instance (setup)", c != null && inst != null, "region " + (c != null) + ", instance " + (inst != null))) yield break;
            var x = new Vector3[inst.Sim.Graph.ParticleCount];
            Part.WorldNow(a, key, x);
            var flags = inst.Sim.State.Flags;
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int i = 0; i < x.Length; i++)
            {
                if ((flags[i] & HS2Next.ClothKernel.ClothFlags.Stray) != 0) continue;
                float d = Vector3.Distance(x[i], c.Value);
                if (d < bd) { bd = d; best = i; }
            }
            var hole = new DrapeRun[1];
            if (best >= 0) yield return WaitRun(Ui.Ops.UndressCut(a, "clothes:bottom", key.Renderer, "hole", at: x[best], radius: 0.5f, o: ExecuteOptions.From(CommandSource.User)), hole);
            Info($"QPF the hole: at the kept particle {best}, {G(bd)} from the region's centre, radius 0.5: {hole[0]?.ErrorCode ?? "ok"}; removed {hole[0]?.Session?.Removed}");
            if (!Check("Present: cloth.cut's hole over the member's region removed triangles (setup)", best >= 0 && hole[0]?.ErrorCode == null && (hole[0]?.Session?.Removed ?? 0) > 0,
                    hole[0]?.ErrorCode + " " + hole[0]?.Error)) yield break;
            yield return Frames(8);   // QD9's WalkFrames
        }
        got[0] = key;
        ok[0] = true;
    }

    /// <summary>QD9's click on the fixture's bottom (cloth.damage 0.85 with <paramref name="seed"/>, as QD9 makes it; a click of the button draws its seed); the
    /// record, the status line two panel reads after the session's end, and the click's own line at 85 %.</summary>
    static IEnumerator NoFlapClick(ClothGarmentKey key, uint seed, DrapeQuickTear[] q, bool[] committed, string[] line, string[] own)
    {
        ended = null;
        var run = new DrapeRun[1];
        yield return WaitRun(Ui.Ops.UndressDamage(a, "clothes:bottom", key.Renderer, NoFlapAmount, seed, false, ExecuteOptions.From(CommandSource.User)), run, 120);
        var ok = new bool[1];
        yield return Until(() => ended?.Quick != null, 5, ok);
        yield return ShowPanel();
        var s = run[0]?.Session ?? ended;
        q[0] = s?.Quick;
        committed[0] = s?.Committed == true;
        own[0] = q[0] == null ? "?" : Ui.L10n.Format(DrapeUndress.StatusQuickLevel, DrapeUndress.Percent(NoFlapAmount), q[0].Rips + q[0].Tears, q[0].Holes, q[0].SmallHoles, q[0].Pieces);
        string o = own[0];
        // the note stays NoteSeconds (6 s): read within two of the panel's reads and a margin
        yield return Until(() => Line.StartsWith(o, StringComparison.Ordinal), 2 * DrapePanel.RefreshSeconds + 0.5, ok);
        line[0] = Line;
        Measure($"QPF {key.Renderer} cloth.damage {G(NoFlapAmount)} seed {seed}: {run[0]?.ErrorCode ?? "ok"}; {QuickText(q[0])}; no place for flaps {q[0]?.NoFlapPlace} '{q[0]?.NoFlapText}'; " +
                $"committed {committed[0]}; the line '{line[0]}'");
        yield return Idle();
    }

    static IEnumerator QPF()
    {
        if (!Want("QPF")) yield break;
        current = "QPF setup";
        var ok = new bool[1];
        var key = new ClothGarmentKey[1];
        var q = new DrapeQuickTear[1];
        var committed = new bool[1];
        var line = new string[1];
        var own = new string[1];
        string sentence = Ui.L10n.Get(DrapeUndress.StatusNoFlapPlace);
        DrapeQuickTear qPants = null;
        bool pantsCommitted = false;
        string linePants = null, ownPants = null;
        uint seed = 0u;
        var tried = new List<string>();
        // the first seed of NoFlapSeeds whose click on a fresh fixture names no place for a hole with flaps; a click that fails or does not commit ends the search
        foreach (uint s in NoFlapSeeds)
        {
            if (tried.Count > 0) current = "QPF setup";
            yield return PlainBottom(true, ok, key);
            if (!ok[0]) yield break;
            if (tried.Count > 0) current = "QPF";
            else if (!Open("QPF", "the no-flap sentence: the masked sports pants (QD9's plain fixture at 85 %, the first seed of NoFlapSeeds whose click names no place for a hole with flaps) hold it after the click's own line; the trial skirt does not")) yield break;
            seed = s;
            yield return NoFlapClick(key[0], s, q, committed, line, own);
            qPants = q[0];
            pantsCommitted = committed[0];
            linePants = line[0];
            ownPants = own[0];
            tried.Add(s + (qPants == null ? " no record" : qPants.NoFlapPlace ? " no place" : " a place") + (pantsCommitted ? "" : " (not committed)"));
            if (qPants == null || !pantsCommitted || qPants.NoFlapPlace) break;
        }
        if (!Check("Present: on " + MaskedPants + " a click committed and its record names no place for a hole with flaps (QD9's named line; seed " + seed + "; seeds tried: " + string.Join(", ", tried) + ")",
                qPants != null && pantsCommitted && qPants.NoFlapPlace, QuickText(qPants) + "; committed " + pantsCommitted + ", no place " + qPants?.NoFlapPlace)) yield break;
        yield return PlainBottom(false, ok, key);
        if (!ok[0]) yield break;
        yield return NoFlapClick(key[0], seed, q, committed, line, own);
        DrapeQuickTear qSkirt = q[0];
        bool skirtCommitted = committed[0];
        string lineSkirt = line[0], ownSkirt = own[0];
        if (!Check("Present: on the trial skirt (" + key[0].Renderer + ") the click committed and its record does not name the no-place behaviour",
                qSkirt != null && skirtCommitted && !qSkirt.NoFlapPlace, QuickText(qSkirt) + "; committed " + skirtCommitted + ", no place " + qSkirt?.NoFlapPlace)) yield break;
        Check("QPF the status line: on " + MaskedPants + " the click's own line and then the sentence; on the trial skirt the click's own line without it",
            linePants == ownPants + " · " + sentence && lineSkirt == ownSkirt && !lineSkirt.Contains(sentence),
            "'" + linePants + "' (want '" + ownPants + " · " + sentence + "'); '" + lineSkirt + "' (want '" + ownSkirt + "')");
    }

    // (F1) her top's tear state as the panel's ops read it: operations, small holes, «Fray the hems», a look row
    static int FxOps => Part.Instance(a, top)?.TearOperations ?? -1;
    static bool FxFray => LookOf(top)?.Values?.FrayHems ?? false;
    static bool FxRow => Part.CharaState(a)?.Look?.RowOf(top) != null;

    static IEnumerator QF6()
    {
        if (!Want("QF6")) yield break;
        current = "QF6 setup";
        var ok = new bool[1];
        yield return Fresh(ok, "clothes:top");
        if (!ok[0] || !Open("QF6", "«Mend all tears» is enabled with only «Fray the hems», with only a small hole, with only an operation; disabled with none; its press is the op")) yield break;
        yield return Choose(top);
        yield return Idle();
        yield return PanelRead();
        var btn = P.Q<Button>("drape-mend-tears");
        var sw = P.Q<Toggle>("drape-look-frayHems");
        if (!Check("Present: «Mend all tears» and the switch «Fray the hems» in the panel", btn != null && sw != null)) yield break;
        string State() => $"operations {FxOps}, small holes {Holes(top)}, frayHems {FxFray}, row {FxRow}; the button enabled {btn.enabledSelf}";
        Check("QF6 none: disabled with no operation, no small hole, «Fray the hems» off", FxOps == 0 && Holes(top) == 0 && !FxFray && !btn.enabledSelf, State());
        // only «Fray the hems», by its switch
        yield return Reveal(sw);
        yield return In(Pt(sw.worldBound.center, "click"));
        yield return Idle();
        yield return PanelRead();
        Check("QF6 only «Fray the hems» (its switch): enabled", FxOps == 0 && Holes(top) == 0 && FxFray && btn.enabledSelf, State());
        int undos = Undos;
        yield return Click("drape-mend-tears");
        yield return Idle();
        yield return PanelRead();
        Check("QF6 the press goes through «Mend all tears»: one entry «Mend tears», «Fray the hems» off, no look row, the button disabled again",
            Undos == undos + 1 && TopLabel == OpLabels.ClothMend && !FxFray && !FxRow && FxOps == 0 && !btn.enabledSelf, State() + "; entries +" + (Undos - undos) + " «" + TopLabel + "»");
        // only a small hole (cloth.holes)
        if (!Check("Present: a point of the view on the top", OnGarment(top, out _, out var w), find)) yield break;
        yield return Call(new { cmd = "cloth.holes", key = a, part = top.Part, renderer = top.Renderer, add = new[] { new { at = new[] { w.x, w.y, w.z }, radius = 0.04 } } });
        Check("Present: cloth.holes added one", Ok, Short(lastText));
        yield return Idle();
        yield return PanelRead();
        Check("QF6 only a small hole: enabled", FxOps == 0 && Holes(top) == 1 && !FxFray && btn.enabledSelf, State());
        yield return Call(new { cmd = "undo" });
        yield return Idle();
        yield return PanelRead();
        Check("Present: the hole undone (none again)", FxOps == 0 && Holes(top) == 0 && !FxFray && !btn.enabledSelf, State());
        // only an operation (cloth.cut's hole: a mesh hole, no small hole)
        yield return Call(new { cmd = "cloth.cut", key = a, part = top.Part, renderer = top.Renderer, kind = "hole", at = new[] { w.x, w.y, w.z }, radius = 0.3 });
        Check("Present: cloth.cut made its hole", Ok, Short(lastText));
        yield return Idle();
        yield return PanelRead();
        Check("QF6 only an operation: enabled", FxOps > 0 && Holes(top) == 0 && !FxFray && btn.enabledSelf, State());
    }

    static IEnumerator QF9P()
    {
        if (!Want("QF9P")) yield break;
        current = "QF9P setup";
        var ok = new bool[1];
        yield return TornTop(ok);
        if (!ok[0] || !Open("QF9P", "the slider «Edge band (mm)» shows 0 at the defaults, after «Fine» and after «Bold»; control: a drag to 1.5 mm sets the band")) yield break;
        var row = P.Q("drape-look-" + ClothValues.EdgeBand);
        var slider = row?.Q<Slider>("slider");
        if (!Check("Present: the slider of edgeBand", slider != null)) yield break;
        string State() => $"slider {G(slider.value)} mm, values: {Values(LookOf(top)?.Values)}";
        bool Zero() => Math.Abs(slider.value) < 1e-4 && LookOf(top)?.Values != null && LookOf(top).Values.EdgeBand == 0f;
        Check("QF9P defaults: the slider shows 0 and the band is 0", Zero(), State());
        foreach (var name in new[] { "fine", "bold" })
        {
            yield return Click("drape-look-" + name);
            yield return Idle();
            yield return PanelRead();
            Check("QF9P after «" + name + "»: the slider shows 0 and the band is 0", Zero(), State());
        }
        yield return DragSlider(ClothValues.EdgeBand, 1.5, ok);
        if (!ok[0]) yield break;
        yield return Idle();
        yield return PanelRead();
        float band = LookOf(top)?.Values?.EdgeBand ?? float.NaN;
        Check("QF9P control: the slider dragged to 1.5 mm sets the band (1.5 mm +- 0.1, the slider shows it)", Math.Abs(band - 0.015f) <= 0.001f && Math.Abs(slider.value - band * 100) < 0.05f, State());
    }
}
