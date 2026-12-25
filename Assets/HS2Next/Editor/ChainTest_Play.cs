// ChainTest.play (Phase 7.4 package T, 19.2 IW5): hair physics in Editor play with the app and the UI (port 18021), what
// UiPanelsTest.play's group U74 (package U: IQ1-IQ9 on BR-Chan's short chains, input through the UI panel's pointer events) does not already run: the same
// controls through the bridge's own ui.input command on the chain-rich variant (spec 4.1: BR-Chan with «Straight2», the census's heaviest hair, and the
// pleated skirt), the one-second rule on the heaviest chains, the history and a save / load of the result; and IW5 in play: a timed hair.wind ramp read
// in real frames. Every group starts from scene.new with BR-Chan added by the UI's op with the app's defaults (her two items changed by command: the
// fixture), switched on through the State tab's section «Hair physics» (the product's way). Judged by the chain instances, the blocks, the history and the
// panel's elements; no image is read or written. IQ7 (an accessory with one strand) and IQ8 (the strings) are U74-7 and U74-8.
//   IQ1c  the State tab's «New physics» on «Straight2», then the skirt, through ui.input: the status line and the instance within 1 s each; in dance_00 the
//         tips leave their animated places by > 0.01 within 1 s; one entry «Hair physics» a click
//   IQ2c  the panel's «Compare with the game's swing» on: the back hair's game chains run within 1 s, «Showing the game's swing», no entry; off: back within 1 s
//   IQ3c  «Stiffness» dragged to 4 through ui.input: the value acts within 1 s (the instance's shape), one entry «Hair physics» for the drag
//   IQ4c  the Scene panel's «Wind» on (Idle_00 still): a «Straight2» strand tilts >= 10 degrees within 1 s, one entry «Wind»; off (after 1 s on): the strands'
//         median tilt below half of its on-value within 3 s (the lead's rulings of 2026-11-18 04:1x and 05:0x; a strand thrown over the shoulder may rest there)
//   IQ5c  «Paint stiffness», one stroke along a «Straight2» strand in the view: painted particles > 0, one entry «Paint hair stiffness», the overlay's colours
//         change within 1 s
//   IQ6c  «Game» on the back hair: its game chains run again within 1 s, the instance goes, one entry «Hair physics»
//   IQ9c  undo and redo of the switch and of a value through ui.action (edit.undo, edit.redo), each within 1 s; scene.save and scene.load: the entries come
//         back (parts, values) and run within 1 s of the load's end
//   IW5p  a Timeline event hair.wind {speed: 60, over: 2} at 0.1 s, played in real frames: every frame of the ramp reads 60 (T - T0) / 2 within 1e-3 on the
//         scene clock (T0 the ramp's start), the end 60 exactly, no history entry; control: the speed 0 before
// The bars above were set before the first run. -only IQ1c+IW5p picks groups; -report <path> keeps a run apart.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.App;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using HS2Next.UI.Viewport;
using HS2Next.UI.Widgets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

public static partial class ChainTest
{
    /// <summary>The row ChainTest.play: Editor play with the app and the UI on port 18021 (unity_batch -NoQuit).</summary>
    public static void RunPlay() => ChainPlay.Run();
}

/// <summary>The row ChainTest.play (package T): see the file's head.</summary>
public static class ChainPlay
{
    public const int Port = 18021;
    const double Second = 1.0, Cap = 3.0;
    const string Back = "hair:back", Skirt = "clothes:bottom";

    static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "chain");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "chain_play_report.txt");
    const string UserData = "Spike/out/chain/play_userdata";
    static string Launch =>
        "{\"app\":{\"autoStart\":true},\"ui\":{\"enabled\":true,\"language\":\"en\"},\"userData\":\"" + UserData + "\",\"bridge\":{\"port\":" + (Arg("-port") ?? Port.ToString()) +
        ",\"outputDir\":\"Spike/out/chain/play_out\",\"allowQuit\":false}}";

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
    static string G(double v) => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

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
        File.WriteAllText(Report, "SUMMARY: 0 PASS, 1 FAIL\nChainTest.play: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start("ChainPlay.PlayMain", Report, 40, true, Launch);
    }

    static IEnumerator PlayMain()
    {
        rep = new StringBuilder(); passes = fails = warns = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"ChainTest.play (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, screen {Screen.width}x{Screen.height}, port {Arg("-port") ?? Port.ToString()}); {Load()}");
        try { targets = TestTargets.Load(Arg("-targets")); }
        catch (Exception e) { current = "play"; Check("targets", false, e.ToString()); }
        IEnumerator[] groups = { IQ1c(), IQ2c(), IQ3c(), IQ4c(), IQ5c(), IQ6c(), IQ9c(), IW5p() };
        foreach (var g in groups) yield return Safe(g);
        if (Tools != null && Tools.Running) Tools.End(Tools.Current);
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({warns} WARN, {sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine("ChainPlay.Run (ChainTest.play, play mode)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"CHAIN PLAY TEST DONE: {passes} PASS, {fails} FAIL");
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

    static bool Open(string id, string title)
    {
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        return true;
    }

    // ------------------------------------------------------------ the app, the UI, the bridge's ui.input

    static AppCore App => AppCore.Current;
    static UiHost Host => UiHost.Current;
    static UiContext Ui => Host?.Context;
    static ToolHost Tools => Ui?.Tools;
    static ViewportHost Vp => Ui.Viewport;
    static SceneRuntime Rt => App.Runtime;
    static ClothPart Part => Rt.GetPart<ClothPart>();
    static int Undos => App.Session.Commands.UndoList.Count;
    static string TopLabel => App.Session.Commands.UndoList.FirstOrDefault()?.Label;
    static string a;
    static JObject last;
    static string lastText;
    static bool Ok => last?.Value<bool?>("ok") == true;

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

    /// <summary>Pointer events through the bridge's ui.input (the command, as an outside client sends it).</summary>
    static IEnumerator In(params JObject[] events)
    {
        yield return Call(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(events.Cast<object>().ToArray()), ["frames"] = 1 });
        if (!Ok) Check("ui.input", false, Short(lastText));
        yield return Frames(1);
    }

    static JObject Pt(Vector2 p, string phase, int button = 0) =>
        new JObject { ["type"] = "pointer", ["x"] = p.x, ["y"] = p.y, ["phase"] = phase, ["button"] = button, ["clicks"] = 1 };

    /// <summary>A click at an element's centre through ui.input, after opening its folds, scrolling it into view and waiting for anything over it to go.</summary>
    static IEnumerator Click(VisualElement e)
    {
        if (!Check("Present: the element " + (e?.name ?? "null"), e != null && e.panel != null)) yield break;
        // the folds around it open (never the fold whose own toggle this is: opening it first and then clicking its toggle would close it again)
        for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is Foldout f && !f.value && f.Q<Toggle>() != e) f.value = true;
        yield return Frames(2);
        for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is ScrollView sv) sv.ScrollTo(e);
        yield return Frames(3);
        var p = e.worldBound.center;
        for (int i = 0; i < 300; i++)
        {
            var picked = e.panel.Pick(p);
            if (picked == e || (picked != null && picked.FindCommonAncestor(e) == e)) break;
            yield return null;
        }
        yield return In(Pt(p, "click"));
        yield return Frames(1);
    }

    /// <summary>Waits until <paramref name="done"/> holds, at most <see cref="Cap"/> s of real time; the time it took, or -1.</summary>
    static IEnumerator Within(Func<bool> done, double[] took, double cap = Cap)
    {
        var sw = Stopwatch.StartNew();
        took[0] = -1;
        while (sw.Elapsed.TotalSeconds < cap)
        {
            if (done()) { took[0] = sw.Elapsed.TotalSeconds; yield break; }
            yield return null;
        }
    }

    static ChainInstance Inst(string part) => a == null ? null : Part?.ChainInstanceOf(a, part);
    static int Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory cat, int kind = -1) =>
        Rt.FindChara(a)?.Motion?.Get<HS2Next.Motion.DynamicBones.DynamicBoneStage>()?.Chains.Count(c => c.Active && c.Category == cat && (kind < 0 || c.Kind == kind)) ?? 0;

    /// <summary>scene.new; BR-Chan added by the UI's op with the app's defaults, «Straight2» and the pleated skirt by command; built and selected.</summary>
    static IEnumerator Fresh(bool[] ok)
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
        yield return Call(new { cmd = "chara.edit.item", key = a, path = "chara.hair.back.item", @ref = ChainTest.Straight2, undo = false });
        if (!Check("«Straight2» as her back hair (fixture)", Ok, Short(lastText))) yield break;
        yield return Call(new { cmd = "chara.edit.item", key = a, path = "coord.clothes.bottom.item", @ref = ChainTest.PleatSkirt, undo = false });
        if (!Check("the pleated skirt (fixture)", Ok, Short(lastText))) yield break;
        yield return PlayModeHarness.WaitUntil(() => Rt.FindChara(a)?.State == RealizationState.Built, 180, ready);
        ui.Ops.Select(new[] { a });
        yield return Frames(5);
        ok[0] = ready[0];
    }

    /// <summary>The State tab of the selected character with «Hair physics» open.</summary>
    static IEnumerator Section(ChainsSection[] got)
    {
        got[0] = null;
        Ui.Shell.FocusPanel("inspector");
        yield return Frames(3);
        var root = Ui.Shell.PanelRoot("inspector");
        var insp = root as InspectorPanel ?? root?.Q<InspectorPanel>();
        insp?.Chara?.ShowTab("state");
        yield return Frames(4);
        var s = insp?.Q<ChainsSection>();
        if (s != null && !s.Fold.value)
        {
            var t = s.Fold.Q<Toggle>();
            if (t != null) yield return Click(t);
            yield return Frames(3);
        }
        got[0] = s;
    }

    /// <summary>«New physics» of a part through ui.input: the time until the status line shows the instance and the instance stands (or -1).</summary>
    static IEnumerator SwitchOn(ChainsSection s, string part, double[] took)
    {
        took[0] = -1;
        string tag = ChainsCalls.Tag(part);
        var b = s?.Q<Button>("chains-section-" + tag + "-new");
        if (!Check("Present: the section's «New physics» of " + part, b != null)) yield break;
        var status = s.Q<Label>("chains-section-" + tag + "-status");
        var sw = Stopwatch.StartNew();
        yield return Click(b);
        string want = null;
        while (sw.Elapsed.TotalSeconds < Cap)
        {
            // the section rebuilds its rows when a part's switch changes (ChainsSection.Read): the status line is read anew each frame
            status = s.Q<Label>("chains-section-" + tag + "-status");
            var ch = Inst(part);
            want = ch == null ? null : ChainsCalls.StatusText(Ui, new ChainsPartRow { Part = part, On = true }, ch);
            if (ch != null && ch.Particles > 0 && status != null && status.resolvedStyle.display == DisplayStyle.Flex && status.text == want) { took[0] = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        // (print only, after the dry run of 2026-11-17 23:39) what the status line showed against the text the switch should show
        if (took[0] < 0) Info($"{part}: the status line shows «{status?.text}» (display {status?.resolvedStyle.display}); the instance's text «{want}»; instance {(Inst(part) == null ? "none" : Inst(part).Particles + " particles")}");
    }

    /// <summary>The panel shown (by its action) at the part.</summary>
    static IEnumerator Panel(string part, ChainsPanel[] got)
    {
        got[0] = null;
        if (!ChainsUiModule.PanelShown(Ui)) Ui.Registry.Run(ActionIds.ChainsPanel, "test");
        yield return Frames(4);
        var p = ChainsPanel.Current;
        if (p != null && part != null) yield return Click(p.Q<Button>("chains-part-" + ChainsCalls.Tag(part) + "-name"));
        yield return Frames(3);
        got[0] = ChainsPanel.Current;
    }

    static IEnumerator Anime(int group, int category, int no, float time, float speed)
    {
        yield return Call(new { cmd = "chara.anime", key = a, group, category, no, time, speed });
        Check($"the animation {group}/{category}/{no} at {time} speed {speed}", Ok, Short(lastText));
    }

    /// <summary>The largest distance of the instance's particles (as drawn) from their animated places.</summary>
    static double Swing(ChainInstance ch)
    {
        double m = 0;
        if (ch?.State == null) return 0;
        for (int i = 0; i < ch.State.Count; i++) m = Math.Max(m, Unity.Mathematics.math.distance(ch.State.XOut[i], ch.State.A[i]));
        return m;
    }

    /// <summary>Per chain of the instance: its root particle to its deepest particle (world, as drawn).</summary>
    static Dictionary<int, Vector3> Strands(ChainInstance ch)
    {
        var d = new Dictionary<int, Vector3>();
        if (ch == null || ch.Particles == 0) return d;
        var pos = new Vector3[ch.Particles];
        int n = Math.Min(ch.ReadPositions(pos), ch.BoneCount);
        var root = new Dictionary<int, int>();
        var deep = new Dictionary<int, (int k, int local)>();
        for (int k = 0; k < n; k++)
        {
            int ci = ch.ChainOf(k);
            if (ch.IsRoot(k)) root[ci] = k;
            int loc = ch.LocalIndex(k);
            if (!deep.TryGetValue(ci, out var x) || loc > x.local) deep[ci] = (k, loc);
        }
        foreach (var kv in deep) if (root.TryGetValue(kv.Key, out int r) && kv.Value.k != r) d[kv.Key] = pos[kv.Value.k] - pos[r];
        return d;
    }

    /// <summary>The median over the strands of their tilt from <paramref name="before"/> (degrees); NaN with no strand.</summary>
    static double MedianTilt(ChainInstance ch, Dictionary<int, Vector3> before)
    {
        var l = new List<double>();
        foreach (var kv in Strands(ch))
            if (before.TryGetValue(kv.Key, out var v0) && v0.sqrMagnitude > 1e-8 && kv.Value.sqrMagnitude > 1e-8) l.Add(Vector3.Angle(v0, kv.Value));
        if (l.Count == 0) return double.NaN;
        l.Sort();
        return l.Count % 2 == 1 ? l[l.Count / 2] : 0.5 * (l[l.Count / 2 - 1] + l[l.Count / 2]);
    }

    static double Tilt(ChainInstance ch, Dictionary<int, Vector3> before)
    {
        double worst = 0;
        foreach (var kv in Strands(ch))
            if (before.TryGetValue(kv.Key, out var v0) && v0.sqrMagnitude > 1e-8 && kv.Value.sqrMagnitude > 1e-8) worst = Math.Max(worst, Vector3.Angle(v0, kv.Value));
        return worst;
    }

    /// <summary>A fresh chain-rich character with the back hair (and, with <paramref name="skirt"/>, the skirt) switched on through the section.</summary>
    static IEnumerator FreshOn(bool skirt, bool[] ok)
    {
        ok[0] = false;
        yield return Fresh(ok);
        if (!ok[0]) yield break;
        ok[0] = false;
        var sec = new ChainsSection[1];
        yield return Section(sec);
        if (!Check("Present: the State tab's section «Hair physics»", sec[0] != null)) yield break;
        var took = new double[1];
        yield return SwitchOn(sec[0], Back, took);
        if (!Check("«New physics» on «Straight2» (setup; " + G(took[0]) + " s)", took[0] >= 0)) yield break;
        if (skirt)
        {
            yield return SwitchOn(sec[0], Skirt, took);
            if (!Check("«New physics» on the skirt (setup; " + G(took[0]) + " s)", took[0] >= 0)) yield break;
        }
        var cc = Part.CharaState(a);
        var r = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => cc != null && cc.ChainBody == "field" && !cc.ChainFieldBaking, 120, r);
        Info($"the skinned body: {cc?.ChainBody} ({(r[0] ? "ready" : "not ready in 120 s")})");
        ok[0] = true;
    }

    // ------------------------------------------------------------ the groups

    static IEnumerator IQ1c()
    {
        if (!Want("IQ1c") || !Open("IQ1c", "the State tab's «New physics» on «Straight2», then the skirt, through ui.input on the chain-rich variant")) yield break;
        var ok = new bool[1];
        yield return Fresh(ok);
        if (!ok[0]) yield break;
        var sec = new ChainsSection[1];
        yield return Section(sec);
        var s = sec[0];
        if (!Check("Present: the State tab's section «Hair physics», open", s != null && s.Fold.value)) yield break;
        var worn = Part.Worn(a)?.Where(p => p.Chains > 0).Select(p => p.Part).Distinct().ToList() ?? new List<string>();
        var rows = s.Q("chains-section-list")?.Children().Count() ?? 0;
        Check($"the section lists her {worn.Count} parts with chains ({rows} rows; {string.Join(", ", worn)})", rows == worn.Count && worn.Contains(Back) && worn.Contains(Skirt));
        yield return Anime(11, 5, 0, 0f, 1f);
        yield return PlayModeHarness.WaitRealtime(1.0);
        foreach (var part in new[] { Back, Skirt })
        {
            int undos = Undos;
            var took = new double[1];
            yield return SwitchOn(s, part, took);
            var ch = Inst(part);
            Check($"{part}: «New physics»: the status line and the instance within 1 s ({G(took[0])} s; particles {ch?.Particles ?? 0})", took[0] >= 0 && took[0] <= Second && ch != null && ch.Particles > 0);
            Check($"{part}: one entry «Hair physics» ({Undos - undos}, {TopLabel})", Undos == undos + 1 && TopLabel == OpLabels.HairPhysics);
            var w = new double[1];
            double sw = 0;
            yield return Within(() => { sw = Math.Max(sw, Swing(Inst(part))); return sw > 0.01; }, w);
            Check($"{part}: in dance_00 its points leave their animated places by > 0.01 within 1 s ({G(w[0])} s; the largest offset {G(sw)})", w[0] >= 0 && w[0] <= Second);
        }
    }

    static IEnumerator IQ2c()
    {
        if (!Want("IQ2c") || !Open("IQ2c", "the panel's «Compare with the game's swing» through ui.input")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        var pp = new ChainsPanel[1];
        yield return Panel(Back, pp);
        var p = pp[0];
        if (!Check("Present: the panel at the back hair", p != null && p.Part == Back, p?.Part)) yield break;
        var t = p.Q<Toggle>("chains-compare");
        int undos = Undos, hs0 = Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0);
        var w = new double[1];
        yield return Click(t);
        yield return Within(() => Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0) > 0 && Inst(Back)?.ShowGame == true, w);
        int hs1 = Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0);
        var lbl = p.Q<Label>("chains-compare-on");
        var lw = new double[1];
        yield return Within(() => lbl != null && lbl.resolvedStyle.display == DisplayStyle.Flex, lw);
        Check($"on: the back hair's game chains run within 1 s ({G(w[0])} s; active {hs0} -> {hs1}); «Showing the game's swing» shown ({G(lw[0])} s); no entry ({Undos - undos})",
              w[0] >= 0 && w[0] <= Second && hs0 == 0 && hs1 > 0 && lw[0] >= 0 && lw[0] <= Second && Undos == undos);
        yield return Click(t);
        yield return Within(() => Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0) == 0 && Inst(Back)?.ShowGame == false, w);
        Check($"off: back to the new physics within 1 s ({G(w[0])} s); no entry ({Undos - undos})", w[0] >= 0 && w[0] <= Second && Undos == undos);
    }

    static IEnumerator IQ3c()
    {
        if (!Want("IQ3c") || !Open("IQ3c", "«Stiffness» dragged to 4 through ui.input")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        var pp = new ChainsPanel[1];
        yield return Panel(Back, pp);
        var p = pp[0];
        // the value rows are ChainsNumberRow elements named chains-value-<name>; their slider is the row's Slider
        var row = p?.Q<ChainsNumberRow>("chains-value-shape")?.Slider;
        if (!Check("Present: the panel's «Stiffness»", row != null)) yield break;
        for (var x = row.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is Foldout f && !f.value) f.value = true;
        yield return Frames(2);
        for (var x = row.hierarchy.parent; x != null; x = x.hierarchy.parent) if (x is ScrollView sv) sv.ScrollTo(row);
        yield return Frames(3);
        var track = (VisualElement)row.Slider?.Q("unity-drag-container") ?? row.Slider;
        if (!Check("Present: its slider's track", track != null)) yield break;
        var r = track.worldBound;
        double min = row.Min ?? 0, max = row.Max ?? 4;
        float At(double v) => r.xMin + r.width * (float)Math.Max(0, Math.Min(1, (v - min) / (max - min)));
        float y = r.center.y, x0 = At(row.Value), x1 = r.xMax + 30f;
        int undos = Undos;
        var sw = Stopwatch.StartNew();
        yield return In(Pt(new Vector2(x0, y), "down"));
        yield return In(Pt(new Vector2((x0 + x1) / 2f, y), "move"));
        yield return In(Pt(new Vector2(x1, y), "move"));
        yield return In(Pt(new Vector2(x1, y), "up"));
        var w = new double[1];
        yield return Within(() => Math.Abs((Inst(Back)?.Values?.Shape ?? 0f) - 4f) < 1e-4, w);
        double t = w[0] < 0 ? -1 : sw.Elapsed.TotalSeconds;
        Check($"the value acts within 1 s of the release (the instance's shape {G(Inst(Back)?.Values?.Shape ?? -1)}, {G(w[0])} s; the drag took {G(t)} s in all)", w[0] >= 0 && w[0] <= Second);
        Check($"one entry «Hair physics» for the drag ({Undos - undos}, {TopLabel})", Undos == undos + 1 && TopLabel == OpLabels.HairPhysics);
    }

    static IEnumerator IQ4c()
    {
        if (!Want("IQ4c") || !Open("IQ4c", "the Scene panel's «Wind» through ui.input, Idle_00 still")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        yield return Anime(19, 0, 0, 0.5f, 0f);
        yield return PlayModeHarness.WaitRealtime(2.0);
        var ch = Inst(Back);
        var before = Strands(ch);
        if (!Check($"Present: «Straight2»'s strands ({before.Count})", before.Count > 0)) yield break;
        Ui.Shell.ShowPanel("scene");
        yield return Frames(4);
        var scene = Ui.Shell.PanelRoot("scene");
        var fold = scene?.Q<Foldout>("section-" + InspectorSchemas.WindSection);
        var on = fold?.Q<Toggle>(SceneWindSection.Prefix + "-on");
        if (!Check("Present: the Scene panel's «Wind» switch, off", on != null && !on.value && ChainsCalls.Wind(Ui).Speed == 0f)) yield break;
        int undos = Undos;
        double tilt = 0;
        var w = new double[1];
        yield return Click(on);
        var son = Stopwatch.StartNew();
        yield return Within(() => { tilt = Math.Max(tilt, Tilt(Inst(Back), before)); return tilt >= 10.0; }, w);
        Check($"on: a «Straight2» strand tilts >= 10 degrees within 1 s ({G(w[0])} s; the largest {G(tilt)} degrees; the wind {G(ChainsCalls.Wind(Ui).Speed)} units/s)", w[0] >= 0 && w[0] <= Second);
        Check($"one entry «Wind» ({Undos - undos}, {TopLabel})", Undos == undos + 1 && TopLabel == OpLabels.HairWind);
        // the wind held 1 s from the click; off: the strands' median tilt falls below half of its on-value within 3 s (the lead's rulings of 2026-11-18
        // 04:1x and 05:0x: «Straight2» settles slower than short hair, and a strand the gust throws over the shoulder rests there in contact - the
        // diagnostic run of 04:55); the largest strand's tilt printed (at the off click, 3 s, 6 s), the median's time under 5 degrees printed
        while (son.Elapsed.TotalSeconds < 1.0) yield return Frames(1);
        double onMedian = MedianTilt(Inst(Back), before), onLargest = Tilt(Inst(Back), before);
        yield return Click(on);
        var swo = Stopwatch.StartNew();
        double med = double.NaN, halfAt = -1, fiveAt = -1, large3 = double.NaN;
        while (swo.Elapsed.TotalSeconds < 6.0)
        {
            double t = swo.Elapsed.TotalSeconds;
            med = MedianTilt(Inst(Back), before);
            if (halfAt < 0 && med < onMedian / 2) halfAt = t;
            if (fiveAt < 0 && med < 5.0) fiveAt = t;
            if (t <= 3.0) large3 = Tilt(Inst(Back), before);
            yield return null;
        }
        Check($"off: the strands' median tilt falls below half of its on-value ({G(onMedian)} degrees; the wind held 1 s) within 3 s ({G(halfAt)} s); " +
              $"printed: the median under 5 degrees at {G(fiveAt)} s, {G(med)} after 6 s; the largest strand {G(onLargest)} degrees at the off click, {G(large3)} at 3 s, " +
              $"{G(Tilt(Inst(Back), before))} after 6 s", halfAt >= 0 && halfAt <= 3.0);
    }

    static IEnumerator IQ5c()
    {
        if (!Want("IQ5c") || !Open("IQ5c", "«Paint stiffness», one stroke along a «Straight2» strand through ui.input")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        yield return Anime(19, 0, 0, 0.5f, 0f);
        yield return PlayModeHarness.WaitRealtime(1.5);
        var pp = new ChainsPanel[1];
        yield return Panel(Back, pp);
        var p = pp[0];
        if (!Check("Present: the panel at the back hair", p != null && p.Part == Back, p?.Part)) yield break;
        yield return Click(p.Q<Button>("chains-mode-" + ChainsCalls.ModeShape));
        var tool = p.Tool;
        if (!Check("«Paint stiffness» begins the tool", tool != null && Tools.Current == tool && tool.Mode == ChainsCalls.ModeShape)) yield break;
        var ch = Inst(Back);
        var pos = new Vector3[ch.Particles];
        int n = Math.Min(ch.ReadPositions(pos), ch.BoneCount);
        // the longest strand's points below its root, seen from behind 1 m away (the view a user takes to paint long hair)
        var byChain = Enumerable.Range(0, n).Where(k => !ch.IsRoot(k)).GroupBy(k => ch.ChainOf(k)).OrderByDescending(g => g.Count()).FirstOrDefault()?.OrderBy(k => ch.LocalIndex(k)).ToList();
        if (!Check($"Present: a strand of {byChain?.Count ?? 0} points", byChain != null && byChain.Count >= 3)) yield break;
        int mid = byChain[byChain.Count / 2];
        float yaw = Rt.FindChara(a).Root.transform.eulerAngles.y;
        Vp.Camera.SetView(pos[mid], new Vector3(10f, yaw, 0f), 10f, 30f);
        Vp.Camera.Flush();
        yield return Frames(4);
        tool.Draw(new DrawCount());
        double digest0 = tool.ColourDigest;
        int undos = Undos;
        ch.ReadPositions(pos);
        var pts = byChain.Skip(byChain.Count / 3).Take(3).Select(k => Vp.Gizmo.ToPanel(pos[k])).ToList();
        yield return In(Pt(pts[0], "down"));
        for (int i = 1; i < pts.Count; i++) yield return In(Pt(pts[i], "move"));
        yield return In(Pt(pts[pts.Count - 1], "up"));
        yield return Frames(2);
        Check($"one stroke paints {tool.LastPainted} points (bar > 0; strokes {tool.Strokes}, claimed {tool.Claimed}, not claimed {tool.Refused})", tool.Strokes == 1 && tool.LastPainted > 0);
        Check($"one entry «Paint hair stiffness» ({Undos - undos}, {TopLabel})", Undos == undos + 1 && TopLabel == OpLabels.HairPaintShape);
        var w = new double[1];
        yield return Within(() => { tool.Draw(new DrawCount()); return Math.Abs(tool.ColourDigest - digest0) > 1e-3; }, w);
        Check($"the overlay's colours change within 1 s ({G(w[0])} s; {G(digest0)} -> {G(tool.ColourDigest)})", w[0] >= 0 && w[0] <= Second);
        if (Tools.Running) Tools.End(Tools.Current);
    }

    sealed class DrawCount : HS2Next.Api.Unity.IToolDraw
    {
        public int Lines, Markers;
        public void Line(Vector3 x, Vector3 y, Color c) => Lines++;
        public void Marker(Vector3 p, float size, Color c) => Markers++;
        public void Label(Vector3 p, string text) { }
    }

    static IEnumerator IQ6c()
    {
        if (!Want("IQ6c") || !Open("IQ6c", "«Game» on the back hair through ui.input")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        var sec = new ChainsSection[1];
        yield return Section(sec);
        var b = sec[0]?.Q<Button>("chains-section-" + ChainsCalls.Tag(Back) + "-game");
        int undos = Undos;
        var w = new double[1];
        yield return Click(b);
        yield return Within(() => Inst(Back) == null && Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0) > 0, w);
        Check($"the game chains run again within 1 s and the instance goes ({G(w[0])} s; active {Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Hair, 0)})", w[0] >= 0 && w[0] <= Second);
        Check($"one entry «Hair physics» ({Undos - undos}, {TopLabel})", Undos == undos + 1 && TopLabel == OpLabels.HairPhysics);
    }

    static IEnumerator IQ9c()
    {
        if (!Want("IQ9c") || !Open("IQ9c", "undo and redo through ui.action; scene.save and scene.load")) yield break;
        var ok = new bool[1];
        yield return FreshOn(true, ok);
        if (!ok[0]) yield break;
        var w = new double[1];
        yield return Call(new { cmd = "hair.set", key = a, part = Back, values = new { shape = 2.5 } });
        Check("a value (hair.set shape 2.5)", Ok, Short(lastText));
        yield return Within(() => Math.Abs((Inst(Back)?.Values?.Shape ?? 0f) - 2.5f) < 1e-4, w);
        yield return Call(new { cmd = "ui.action", action = "edit.undo" });
        Check("ui.action edit.undo", Ok, Short(lastText));
        yield return Within(() => Math.Abs((Inst(Back)?.Values?.Shape ?? 0f) - 1f) < 1e-4, w);
        Check($"the value's undo acts within 1 s ({G(w[0])} s; shape {G(Inst(Back)?.Values?.Shape ?? -1)})", w[0] >= 0 && w[0] <= Second);
        yield return Call(new { cmd = "ui.action", action = "edit.redo" });
        yield return Within(() => Math.Abs((Inst(Back)?.Values?.Shape ?? 0f) - 2.5f) < 1e-4, w);
        Check($"its redo acts within 1 s ({G(w[0])} s)", w[0] >= 0 && w[0] <= Second);
        yield return Call(new { cmd = "ui.action", action = "edit.undo" });   // the value
        yield return Call(new { cmd = "ui.action", action = "edit.undo" });   // the skirt's switch
        yield return Within(() => Inst(Skirt) == null && Hs2Active(HS2Next.Motion.DynamicBones.DynamicBoneCategory.Clothes) > 0, w);
        Check($"the switch's undo: the skirt's instance goes and its game chains run within 1 s ({G(w[0])} s)", w[0] >= 0 && w[0] <= Second);
        yield return Call(new { cmd = "ui.action", action = "edit.redo" });
        yield return Within(() => Inst(Skirt) != null && Inst(Skirt).Particles > 0, w);
        Check($"its redo: the skirt's instance within 1 s ({G(w[0])} s)", w[0] >= 0 && w[0] <= Second);
        yield return Call(new { cmd = "hair.set", key = a, part = Back, values = new { shape = 2.5, angle = 0.5 } });
        yield return Call(new { cmd = "hair.status", key = a });
        var before = (JArray)last["rows"];
        // the play session's own UserData (Spike/out/chain/play_userdata): scene/chaintest_iq9c.hs2nscene
        yield return Call(new { cmd = "scene.save", name = "chaintest_iq9c", overwrite = true, thumb = "placeholder" });
        Check("scene.save", Ok, Short(lastText));
        yield return Call(new { cmd = "scene.new" });
        yield return Call(new { cmd = "scene.load", name = "chaintest_iq9c" });
        Check("scene.load", Ok, Short(lastText));
        a = Rt.Model.PreOrder().FirstOrDefault(nd => nd.State is CharaNodeState)?.Id;
        var r = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => a != null && Rt.FindChara(a)?.State == RealizationState.Built, 180, r);
        yield return Within(() => Inst(Back) != null && Inst(Skirt) != null && Inst(Back).Particles > 0 && Inst(Skirt).Particles > 0, w);
        yield return Call(new { cmd = "hair.status", key = a });
        var after = (JArray)last["rows"];
        string Key(JToken x) => x.Value<string>("part") + " " + x["values"]?.ToString(Formatting.None);
        var kb = before?.Select(Key).OrderBy(x => x, StringComparer.Ordinal).ToList() ?? new List<string>();
        var ka = after?.Select(Key).OrderBy(x => x, StringComparer.Ordinal).ToList() ?? new List<string>();
        Check($"after the load the entries run within 1 s ({G(w[0])} s) with their parts and values as saved ({kb.Count} rows: {string.Join("; ", kb)})",
              w[0] >= 0 && w[0] <= Second && kb.Count >= 2 && kb.SequenceEqual(ka), "after: " + string.Join("; ", ka));
    }

    static IEnumerator IW5p()
    {
        if (!Want("IW5p") || !Open("IW5p", "a Timeline event hair.wind {speed: 60, over: 2} played in real frames")) yield break;
        var ok = new bool[1];
        yield return FreshOn(false, ok);
        if (!ok[0]) yield break;
        double s0 = ChainsCalls.Wind(Ui).Speed;
        yield return Call(new { cmd = "timeline.build", duration = 4, tracks = new object[0], play = false, loop = false, events = new object[] { new { t = 0.1, @do = (object)new { cmd = "hair.wind", speed = 60, over = 2 } } } });
        if (!Check("a Timeline with hair.wind {speed: 60, over: 2} at 0.1", Ok, Short(lastText))) yield break;
        int undos = Undos;
        // the ramp is a runtime part of the scene (C's HairWindRamp, registered by the first ramp): read where the command bus left it
        HairWindRamp Ramp() { var x = Rt.GetPart<HairWindRamp>(); return x != null && x.Running ? x : null; }
        yield return Call(new { cmd = "timeline.play" });
        var r = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => Ramp() != null, 10, r);
        var ramp = Ramp();
        if (!Check("the event started a ramp", ramp != null)) yield break;
        double t0 = ramp.Start, worst = 0, nearest = 9, atHalf = double.NaN;
        int frames = 0;
        var clock = Rt.Clock;
        // one Unity frame per iteration (a bare `yield return null` is an editor tick, several of them per player frame: the run of 2026-11-18 04:47 saw
        // 2000 of them in 0.035 s, 2 frames), until the ramp ends, at most 10 s of real time (the lead's ruling of 05:0x)
        var real = Stopwatch.StartNew();
        while (Ramp() != null && real.Elapsed.TotalSeconds < 10.0)
        {
            double T = clock.Time - t0, v = ChainsCalls.Wind(Ui).Speed;
            if (T >= 0 && T <= 2.0) worst = Math.Max(worst, Math.Abs(v - 60.0 * T / 2.0));
            if (Math.Abs(T - 1.0) < nearest) { nearest = Math.Abs(T - 1.0); atHalf = v - 30.0 * (T / 1.0); }
            frames++;
            yield return Frames(1);
        }
        double end = ChainsCalls.Wind(Ui).Speed;
        Check($"every frame of the ramp reads 60 (T - T0) / 2 within 1e-3 on the scene clock ({frames} frames; the largest difference {worst:E2}; the frame nearest T0 + 1 at {G(nearest)} s off, its difference {atHalf:E2}); the speed before {G(s0)}",
              ramp != null && frames > 10 && worst <= 1e-3 && s0 == 0);
        Check($"the end is 60 exactly ({end}) and the timed call made no history entry ({Undos - undos})", end == 60.0 && Undos == undos);
        yield return Call(new { cmd = "timeline.stop" });
    }
}
