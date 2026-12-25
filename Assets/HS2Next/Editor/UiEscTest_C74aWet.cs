// UiEscTest.play group FE6b (Phase 7.4a package C, the lead's follow-up to FE6): the wet panel's number row when its drag's edit is
// taken back while the pointer still holds the slider. Esc through the router lets the pointer go at once, so the panel's refresh
// after the cancel already finds the slider released (FE6 passes with and without 676b5468's change to WetRows.cs). Here another
// edit begins during the drag (UiEdit.Begin cancels the open one, as any edit started meanwhile does) and the pointer is released
// later: the release must show the document's value at once. The release is made right after one of the panel's periodic reads
// (WetPanel.RefreshSeconds), so only the end of the drag can refresh the row within the next frames (676b5468: the drag's end marks
// the panel dirty also when its edit was cancelled). Judged by the row's value, ui.query's field, the document and the history.
using System;
using System.Collections;
using System.Linq;
using HS2Next.Scenes.Wet;
using HS2Next.UI;
using HS2Next.UI.Binding;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiEscTest
{
    static IEnumerator FE6b()
    {
        yield return AddUiChara();
        if (uiChara == null) yield break;
        Ui.Ops.Select(new[] { uiChara });
        yield return Frames(2);
        if (!WetUiModule.PanelShown(Ui)) yield return OkCall(new { cmd = "ui.action", action = ActionIds.WetPanel }, "ui.action wet.panel");
        Ui.Shell.MovePanel(WetUiModule.PanelId, LayoutRegions.Left);
        Ui.Shell.ShowPanel(WetUiModule.PanelId);
        Ui.Shell.SetSize(Ui.Shell.Regions[LayoutRegions.Left], 420f);
        yield return Frames(4);
        // the reopened panel reads the selection at its next read (every RefreshSeconds while shown): until then it may still name
        // the character of an earlier group (seen once in a full run: FE6's, deleted); a second is the user's bound
        var shownOk = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => WetPanel.Current is WetPanel cur && cur.panel != null && cur.Node == uiChara, 1, shownOk);
        var wp = WetPanel.Current;
        if (!Check("the wet panel is shown for the character within a second", shownOk[0] && wp != null && wp.panel != null && wp.Node == uiChara, wp?.Node + " / " + uiChara)) yield break;
        if (Ui.Ops.WetBlock(uiChara)?.CurrentStain == null)
        {
            var add = wp.Q("wet-add");
            yield return Open(add);
            if (add != null) yield return Input(Pt(add.worldBound.center, "click"));
            yield return Frames(3);
        }
        var stain = Ui.Ops.WetBlock(uiChara)?.CurrentStain;
        if (!Check("a current stain", stain != null, TopLabel)) yield break;
        string sid = stain.Id;
        const string path = "look.amount";
        float Doc() => WetEdits.Get(Ui.Ops.WetBlock(uiChara), Ui.Ops.WetBlock(uiChara)?.Find(sid), path) is float f ? f : float.NaN;
        var row = wp.Rows.OfType<WetNumberRow>().FirstOrDefault(r => r.name == "wet-field-" + path);
        if (!Check("the row wet-field-" + path, row != null && row.Slider?.Slider != null)) yield break;
        var ns = row.Slider;
        yield return Open(ns.Slider);
        var grip = ns.Slider.Q("unity-drag-container") ?? ns.Slider;
        Vector2 at = grip.worldBound.center;
        var picked = Panel.Pick(at) as VisualElement;
        if (!Check("the slider is under the pointer", picked != null && (picked == grip || grip.Contains(picked)), Name(picked) + " at " + at)) yield break;
        var shown = new JObject[1];

        float v0 = Doc();
        int u0 = Undos;
        Raw(EventType.MouseDown, at);
        for (int i = 1; i <= 3; i++) { Raw(EventType.MouseDrag, at + new Vector2(i * 9, 0), new Vector2(9, 0)); yield return Frames(1); }
        double dragged = ns.Value;
        Check("FE6b: the drag runs and moves the row's value", ns.Dragging && Capturing() != null && Math.Abs(dragged - v0) > 1e-3, ns.Dragging + ", " + Name(Capturing()) + ", " + v0 + " -> " + dragged);
        // another edit begins: the drag's edit is cancelled, the pointer stays held
        var other = UiEdit.Begin(Ui, "FE6b another edit");
        other.Cancel();
        Check("FE6b: another edit cancelled the drag's edit; the document's value; the pointer still held", Mathf.Abs(Doc() - v0) < 1e-6f && (Ui.ActiveEdit == null || !Ui.ActiveEdit.IsOpen) && Capturing() != null && ns.Dragging,
            Doc() + " / " + v0 + ", " + Name(Capturing()) + ", dragging " + ns.Dragging);
        // the panel reads while the slider is held: the row keeps the dragged number (the moment this group is about)
        var ok = new bool[1];
        int reads0 = wp.Reads;
        yield return PlayModeHarness.WaitUntil(() => wp.Reads > reads0, 2, ok);
        Check("FE6b control: a panel read while the pointer holds the slider leaves the dragged number on the row", ok[0] && Math.Abs(ns.Value - dragged) < 1e-6, "reads " + reads0 + " -> " + wp.Reads + ", row " + ns.Value + ", dragged " + dragged);
        // the release right after a periodic read: the next one is RefreshSeconds away
        int reads1 = wp.Reads;
        yield return PlayModeHarness.WaitUntil(() => wp.Reads > reads1, 2, ok);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Raw(EventType.MouseUp, at + new Vector2(27, 0));
        yield return Frames(2);
        double ms = sw.Elapsed.TotalMilliseconds;
        double rowNow = ns.Value;
        bool inWindow = ok[0] && ms < WetPanel.RefreshSeconds * 1000 * 0.8;
        if (!inWindow) Warn($"FE6b: the release and its check took {ms:F0} ms (the periodic read every {WetPanel.RefreshSeconds * 1000:F0} ms may have refreshed the row): not judged");
        else Check($"FE6b: {ms:F0} ms after the release (before the panel's next periodic read) the row shows the document's value", Math.Abs(rowNow - v0) < 1e-3 && !ns.Dragging,
            "row " + rowNow + ", document " + v0 + ", dragged " + dragged);
        yield return QueryInside("wet-field-" + path, "field", shown);
        double fe = shown[0]?.Value<double?>("value") ?? double.NaN;
        Check("FE6b: afterwards ui.query's field reads the document's value; no entry", Math.Abs(fe - v0) < 1e-3 && Mathf.Abs(Doc() - v0) < 1e-6f && Undos == u0, "field " + fe + ", document " + Doc() + ", entries " + (Undos - u0));

        if (WetUiModule.PanelShown(Ui)) yield return OkCall(new { cmd = "ui.action", action = ActionIds.WetPanel }, "the wet panel closed");
        Ui.Shell.ResetLayout();
        yield return RemoveUiChara();
        yield return Frames(3);
    }
}
