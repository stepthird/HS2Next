// UndressTest.play: «Quick tear» (73f package Q) through the Drape panel's button and ui.input, on BR-Chan added through the UI with the app's defaults:
//   OPQ1  her top made cloth through the panel: one click on «Quick tear» - a visible change (the first tear in the garment) within one second; the click's entry
//         «Quick tear» within 3 s (QW7's bar; the lead's restatement after R3's pace set, 2026-11-13: a damage click is spread over frames and its entry is its own
//         work), judged only when the CPU of the minute before the click is under 15 %, else printed "under load, not judged", with the record's frames by kind,
//         its longest frame and the rows that failed every place (73f's "the entry within 1 s" was for 3 + 1 operations made at once); the status line (7.3a: «Quick tear (50 %): tears n, holes m, small holes k, pieces torn away p», the lead's ruling of 2026-11-12, with tears =
//         rips + tears); a second click adds its operations in one more entry (7.3a: rips + tears + holes + 2 x pieces, a piece being a cut and a removal)
//   OPQ2  her bottom, not cloth: one click runs «Make cloth» (its entries «Cloth» and, when its inner flaps are removed, «Inner flaps»), then the tear: the entries
//         in that order ending with «Quick tear», the bottom torn, the status line
// Judged by the cloth part, the history and the section's line; nothing is captured.
using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

public static partial class UndressTest
{
    /// <summary>(the lead's restatement after R3's pace set) The click's entry bar, QW7's (seconds); the last click's timestamp (the CPU's minute before it).</summary>
    const double PlQuickEntry = 3.0;
    static long plLastClickTs;

    /// <summary>A click on «Quick tear» timed from the input: the seconds to the first tear in the garment and to the entry (-1: not within the cap).</summary>
    static IEnumerator PlQuickClick(ClothGarmentKey key, int undosBefore, int entries, double cap, double[] times)
    {
        times[0] = times[1] = -1;
        yield return PlShowPanel();
        var e = PlP?.Q("drape-quick-tear");
        yield return PlReveal(e);
        if (!Check("the element drape-quick-tear", e != null && e.panel != null && e.worldBound.width > 0)) yield break;
        int ops0 = PlPart.Instance(plA, key)?.TearOperations ?? 0;
        // (7.3a, U's second stretch) the click's way timed, print only (TearLookTest_Play.cs's QuickClickTiming): the stillness, the field and the panel at the
        // click; the «Quick tear» record's stamps after it
        var cs = PlPart.CharaState(plA);
        double nowS = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        string state = $"at the click: still for {G(cs == null ? double.NaN : nowS - cs.StillSince)} s (the tracker's own time, read without a sample), the field " +
                       $"{PlPart.DrapeField(plA, true).State}, the panel shown {PlVisible(PlP)}, a drape tool {(PlTool != null ? PlTool.Mode : "none")}";
        QuickClickTiming.Begin();
        long tClick = Stopwatch.GetTimestamp();
        plLastClickTs = tClick;
        var sw = Stopwatch.StartNew();
        yield return PlCall(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(PlPt(e.worldBound.center, "click")), ["frames"] = 1 });
        long tReturned = Stopwatch.GetTimestamp();
        if (!PlOk) Check("ui.input", false, Short(plLastText));
        while (sw.Elapsed.TotalSeconds < cap)
        {
            QuickClickTiming.Mark();
            if (times[0] < 0 && (PlPart.Instance(plA, key)?.TearOperations ?? 0) > ops0) times[0] = sw.Elapsed.TotalSeconds;
            if (PlUndos >= undosBefore + entries && PlPart.Busy(plA) == ClothBusy.None) { times[1] = sw.Elapsed.TotalSeconds; break; }
            yield return null;
        }
        if (times[0] < 0 && (PlPart.Instance(plA, key)?.TearOperations ?? 0) > ops0) times[0] = sw.Elapsed.TotalSeconds;
        QuickClickTiming.Mark();
        var deadline = Stopwatch.StartNew();
        while (plEnded?.Quick == null && deadline.Elapsed.TotalSeconds < 5) yield return null;   // the session's end (its record) after the entry
        Measure(QuickClickTiming.Table($"TIMING [{current}] the play session's click #{QuickClickTiming.Clicks}", tClick, tReturned, plEnded?.Quick,
            state + $"; the first tear seen at {G(times[0])} s, the entry at {G(times[1])} s; {Load()}"));
    }

    /// <summary>(7.3a, the lead's ruling of 2026-11-12) The status line of a click at the default «Damage» (50 %): tears = rips + tears, holes = mesh holes.</summary>
    static string QuickLine(UiContext ui, DrapeQuickTear q) =>
        ui.L10n.Format(DrapeUndress.StatusQuickLevel, DrapeUndress.Percent(ClothValues.DefaultDamage), q.Rips + q.Tears, q.Holes, q.SmallHoles, q.Pieces);

    /// <summary>(7.3a) The log operations of a click: its rips, tears and mesh holes, and two a piece torn away (its cut and its removal).</summary>
    static int QuickOps(DrapeQuickTear q) => q.Rips + q.Tears + q.Holes + 2 * q.Pieces;

    static IEnumerator Play_U7q_QuickTear()
    {
        if (!Want("OPQ1") && !Want("OPQ2")) yield break;
        current = "OPQ setup";
        var ok = new bool[1];
        yield return PlFresh(ok, "clothes:top");   // the bottom stays not cloth for OPQ2
        if (!ok[0]) yield break;
        var ui = PlUi;
        var times = new double[2];

        if (PlOpen("OPQ1", "«Quick tear» on the top (cloth): a visible change within one second, the entry within 3 s (judged when quiet); the status line; a second click adds"))
        {
            yield return PlIdle();
            int gi = PlP.Garments.ToList().FindIndex(g => g.Key.Equals(plTop));
            yield return PlClick("drape-garment-" + gi);
            yield return PlayModeHarness.WaitRealtime(2 * DrapePanel.RefreshSeconds);
            var btn = PlP.Q<Button>("drape-quick-tear");
            if (Check("Present: «Quick tear» shown and enabled for the top", btn != null && PlShown(btn), btn == null ? "none" : "enabled " + btn.enabledInHierarchy))
            {
                int undos = PlUndos;
                int v0 = PlPart.Instance(plA, plTop)?.Vertices ?? -1;
                plEnded = null;
                yield return PlQuickClick(plTop, undos, 1, 10, times);
                var q = plEnded?.Quick;
                int ops1 = PlPart.Instance(plA, plTop)?.TearOperations ?? -1;
                yield return PlIdle();
                string want = q == null ? "?" : QuickLine(ui, q);
                yield return PlUntil(() => PlLine == want, 1.0, ok);
                Measure($"OPQ1 the first click: first tear at {G(times[0])} s, the entry at {G(times[1])} s; {QuickText(q)}; operations {ops1}, vertices {v0} -> {PlPart.Instance(plA, plTop)?.Vertices}; " +
                        $"relax {plEnded?.RelaxSteps}; entries {PlUndos - undos} «{PlTop}»; the line '{PlLine}'; free RAM {PlFreeRam()}");
                Check("OPQ1 a visible change within 1 s: the first tear lands in the top", times[0] >= 0 && times[0] <= PlSecond, G(times[0]) + " s");
                // (the lead's restatement after R3's pace set, changed after a result by ruling) the click's entry within 3 s (QW7's bar), judged only when the CPU
                // of the minute before the click is under 15 %; otherwise printed "under load, not judged"; the record's frames by kind, its longest frame and the
                // rows that failed every place beside it
                bool quiet = CpuMinute.Quiet(plLastClickTs, out string cpu);
                string entry = G(times[1]) + " s, entries " + (PlUndos - undos) + " «" + PlTop + "»; " + cpu + "; " + QuickClickTiming.Pace(q);
                if (quiet)
                    Check("OPQ1 the click's entry «Quick tear» within 3 s (QW7's bar; the minute before under 15 % CPU) (one entry)",
                          times[1] >= 0 && times[1] <= PlQuickEntry && PlUndos == undos + 1 && PlTop == OpLabels.ClothQuickTear, entry);
                else Measure("OPQ1 the click's entry «Quick tear» within 3 s: under load, not judged - " + entry);
                Check("OPQ1 the status line says what was made", q != null && q.Rips + q.Tears + q.Holes > 0 && ok[0], "'" + PlLine + "' (want '" + want + "')");
                // a second click adds
                undos = PlUndos;
                plEnded = null;
                yield return PlQuickClick(plTop, undos, 1, 10, times);
                var q2 = plEnded?.Quick;
                yield return PlIdle();
                int ops2 = PlPart.Instance(plA, plTop)?.TearOperations ?? -1;
                Measure($"OPQ1 the second click: first tear at {G(times[0])} s, the entry at {G(times[1])} s; {QuickText(q2)}; rips {q2?.Rips}, small holes {q2?.SmallHoles}, pieces {q2?.Pieces}; operations {ops1} -> {ops2}; entries {PlUndos - undos} «{PlTop}»; {QuickClickTiming.Pace(q2)}");
                Check("OPQ1 a second click adds its operations in one more entry «Quick tear»",
                      q2 != null && q2.Rips + q2.Tears + q2.Holes > 0 && ops2 == ops1 + QuickOps(q2) && PlUndos == undos + 1 && PlTop == OpLabels.ClothQuickTear,
                      $"{ops1} -> {ops2}, placed {q2?.Rips} + {q2?.Tears} + {q2?.Holes} + 2 x {q2?.Pieces}, entries {PlUndos - undos} «{PlTop}»");
            }
        }

        if (PlOpen("OPQ2", "«Quick tear» on the bottom, not cloth: «Make cloth» first (its own entries), then the tear"))
        {
            yield return PlIdle();
            int gi = PlP.Garments.ToList().FindIndex(g => g.Key.Equals(plBottom));
            yield return PlClick("drape-garment-" + gi);
            yield return PlayModeHarness.WaitRealtime(2 * DrapePanel.RefreshSeconds);
            var row = PlP.Garments.FirstOrDefault(g => g.Key.Equals(plBottom));
            var btn = PlP.Q<Button>("drape-quick-tear");
            if (Check("Present: the bottom is not cloth and «Quick tear» is enabled for it", row != null && row.State == StudioOps.DrapeStateNotCloth && btn != null && PlShown(btn),
                      "state " + row?.State + ", enabled " + btn?.enabledInHierarchy))
            {
                int undos = PlUndos;
                plEnded = null;
                yield return PlQuickClick(plBottom, undos, 2, 60, times);
                var deadline = Stopwatch.StartNew();
                while (plEnded == null && deadline.Elapsed.TotalSeconds < 30) yield return null;
                yield return PlIdle();
                var q = plEnded?.Quick;
                var made = ui.Session.Commands.UndoList.Take(PlUndos - undos).Select(x => x.Label).Reverse().ToList();
                string want = q == null ? "?" : QuickLine(ui, q);
                yield return PlUntil(() => PlLine == want, 1.0, ok);
                bool order = made.Count >= 2 && made[0] == OpLabels.Cloth && made[made.Count - 1] == OpLabels.ClothQuickTear
                             && (made.Count == 2 || (made.Count == 3 && made[1] == OpLabels.ClothFlaps));
                int ops = PlPart.Instance(plA, plBottom)?.TearOperations ?? -1;
                Measure($"OPQ2 not cloth: the entries in order «{string.Join("», «", made)}» (remove flaps {DrapePanel.RemoveFlaps}); first tear at {G(times[0])} s, all entries at {G(times[1])} s; {QuickText(q)}; operations {ops}; the line '{PlLine}'");
                Check("OPQ2 one click: «Make cloth»'s entries («Cloth», «Inner flaps» when its flaps went), then one entry «Quick tear»; the bottom torn",
                      order && q != null && q.Rips + q.Tears + q.Holes > 0 && ops == QuickOps(q), "entries «" + string.Join("», «", made) + "», operations " + ops);
                Check("OPQ2 the status line says what was made", q != null && ok[0], "'" + PlLine + "' (want '" + want + "')");
            }
        }
    }
}
