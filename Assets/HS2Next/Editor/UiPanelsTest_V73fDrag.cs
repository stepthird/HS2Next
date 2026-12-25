// UiPanelsTest.play group V73D (Phase 7.3, the owner's trial fixes, package V): a drag restyles nothing. A drag's ghost used to put the browsers'
// sheet (panels-c.uss) on the panel's root and leave it there, so from the session's first drag every widget that uses one of its classes (or the
// browsers' search field) without a browser around it looked different. Per widget one property the sheet sets, read before and after a drag (the
// sheet taken off the root first when an earlier group's drag left it there, as in a session without a drag): the same both times.
// V73-D2: a press on a tree row released off the row (the source never sees the release) leaves no drag armed: a later move over the
// row with no button held starts none.
// Characters: the SFW female target of Tools/targets.json.
// Run alone: & Tools\unity_batch.ps1 -Method UiPanelsTest.Run -NoQuit -MethodArgs @('-only','V73D')
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterV73DGroup()
    {
        if (!Groups.Any(g => g.id == "V73D")) Groups.Add(("V73D", V73DragGroup));
    }

    static IEnumerator V73DragGroup(Ctx c)
    {
        var ui = c.Ui;
        var sh = ui.Shell;
        yield return NewScene(c);
        var ids = new List<string>();
        yield return AddBuiltChara(c, c.FemaleCard, ids);
        if (ids.Count < 1) yield break;
        string f = ids[0];
        MfOpenEdit(c, f);
        yield return PlayModeHarness.WaitFrames(4);
        var panelsC = Resources.Load<StyleSheet>("UI/C/panels-c");
        var vt = sh.Root.panel?.visualTree;
        bool onRoot = vt != null && panelsC != null && vt.styleSheets.Contains(panelsC);
        c.Info($"V73-D the browsers' sheet was on the panel's root at the start ({onRoot}: a drag ran earlier in this session)");
        // ---------------------------------------------------------------- V73-D: a drag restyles nothing
        // per widget that uses the browsers' classes (or their search field) without a browser around it: one property the browsers'
        // sheet sets, read before and after the session's next drag (the sheet taken off the root first, as in a session without a drag)
        if (onRoot) vt.styleSheets.Remove(panelsC);
        var probes = new List<(string what, Func<UiContext, object> open, Func<VisualElement> find, Func<IResolvedStyle, string> prop, Action close)>
        {
            ("Maker list search field (min-width)", u => { var t = MfOpenEdit(c, f); t?.Reveal("clothes", null, null, -1, 0); return t; }, () => sh.Root.Q("partlist-search"), s => $"{s.minWidth.value:0.#}", null),
            ("Maker list card (right margin)", null, () => sh.Root.Q("partlist-grid")?.Query(className: "hs-card").ToList().FirstOrDefault(x => x.worldBound.width > 0), s => $"{s.marginRight:0.#}", null),
            ("Maker list grid's list (flex-grow)", null, () => sh.Root.Q("partlist-grid-list"), s => $"{s.flexGrow:0.#}", null),
            ("Costume tab card row (direction)", u => { Inspector(c)?.Chara?.ShowTab(CharaCostumeTab.TabId); return null; },
                () => (Inspector(c)?.Chara?.TabBodies.TryGetValue(CharaCostumeTab.TabId, out var cb2) == true ? (cb2 as CharaCostumeTab)?.Browser?.Grid.CellAt(0)?.parent : null), s => s.flexDirection.ToString(), null),
            ("Advanced pose part field (flex-grow)", u => { Inspector(c)?.Chara?.ShowTab(AdvancedPoseTab.TabId); return null; }, () => sh.Root.Q("adv-part"), s => $"{s.flexGrow:0.#}", null),
            ("Advanced pose search field (min-width)", null, () => sh.Root.Q("adv-search"), s => $"{s.minWidth.value:0.#}", null),
            ("Materials search field (min-width)", u => { Inspector(c)?.Chara?.ShowTab(MaterialEditView.TabId); return null; }, () => sh.Root.Q("mat-search"), s => $"{s.minWidth.value:0.#}", null),
            ("Constraints list (flex-shrink)", u => ConstraintsUiModule.Show(u), () => sh.Root.Q("constraints-list"), s => $"{s.flexShrink:0.#}", null),
            ("Chara to Item store search (min-width)", u => BakeUiModule.Show(u), () => sh.Root.Q("bake-store-search"), s => $"{s.minWidth.value:0.#}", null),
            ("Scene scripts store search (min-width)", u => ScriptsUiModule.Show(u), () => sh.Root.Q("scripts-store-search"), s => $"{s.minWidth.value:0.#}", null),
            ("Save as form (min-width)", u => { SceneFiles.Current.SaveAs(); return null; }, () => sh.Root.Q("save-as"), s => $"{s.minWidth.value:0.#}", () => ui.Dialogs.CloseCurrent()),
            ("Screenshot dialog warning (padding)", u => ScreenshotDialog.Show(u), () => sh.Root.Q("capture-warning"), s => $"{s.paddingLeft:0.#}", () => ui.Dialogs.CloseCurrent()),
            ("Scene scripts record dialog problem line (padding)", u => ScriptsDialogs.Record(u, _ => { }), () => sh.Root.Q(ScriptsDialogs.RecordId + "-problem"), s => $"{s.paddingLeft:0.#}", () => ui.Dialogs.CloseCurrent()),
            ("Timeline export problem line (padding)", u => TimelineExportDialog.Show(u), () => sh.Root.Q("timeline-export-problem"), s => $"{s.paddingLeft:0.#}", () => ui.Dialogs.CloseCurrent()),
        };
        var before = new string[probes.Count];
        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 1)
            {
                // the drag: a workspace tree row pressed, moved past the threshold, released on nothing
                sh.ShowPanel(WorkspacePanel.PanelId);
                yield return PlayModeHarness.WaitFrames(4);
                var row = sh.Root.Query(className: "hs-tree-row").ToList().FirstOrDefault(r => r.worldBound.width > 0 && r.worldBound.height > 0);
                int started = 0;
                Action<DragPayload> onStart = _ => started++;
                DragController.Started += onStart;
                if (row != null)
                {
                    var p0 = row.worldBound.center;
                    U2Ev(c, new { type = "pointer", phase = "down", x = p0.x, y = p0.y, button = 0, clicks = 1 });
                    yield return PlayModeHarness.WaitFrames(1);
                    U2Ev(c, new { type = "pointer", phase = "move", x = p0.x + 20, y = p0.y + 4, button = 0 });
                    yield return PlayModeHarness.WaitFrames(1);
                    U2Ev(c, new { type = "pointer", phase = "move", x = -40f, y = -40f, button = 0 });
                    yield return PlayModeHarness.WaitFrames(1);
                    U2Ev(c, new { type = "pointer", phase = "up", x = -40f, y = -40f, button = 0, clicks = 1 });
                    yield return PlayModeHarness.WaitFrames(3);
                }
                DragController.Started -= onStart;
                c.Check(started == 1 && DragController.LastOutcome == "no target", $"V73-D a drag ran ({started} start, outcome {DragController.LastOutcome}); the panel's root then holds {vt.styleSheets.count} sheet(s), the browsers' {(vt.styleSheets.Contains(panelsC) ? "among them" : "not among them")}");
                sh.ShowPanel(UiShell.InspectorId);
                yield return PlayModeHarness.WaitFrames(4);
            }
            for (int i = 0; i < probes.Count; i++)
            {
                var pr = probes[i];
                try { pr.open?.Invoke(ui); } catch (Exception ex) { c.Info($"V73-D {pr.what}: open threw {ex.Message}"); }
                yield return PlayModeHarness.WaitFrames(5);
                var e = pr.find();
                string v = e != null ? pr.prop(e.resolvedStyle) : "absent";
                try { pr.close?.Invoke(); } catch (Exception) { }
                yield return PlayModeHarness.WaitFrames(2);
                if (pass == 0) { before[i] = v; continue; }
                if (v == "absent" && before[i] == "absent") { c.Info($"V73-D {pr.what}: not shown in this scene (not measured)"); continue; }
                c.Check(v != "absent" && v == before[i], $"V73-D {pr.what}: {before[i]} before the drag, {v} after");
            }
        }
        // ---------------------------------------------------------------- V73-D2: a press released off its row leaves no drag armed
        // the source takes no capture before the threshold, so a release off the row never reaches it; a later move over the row
        // with no button held must not start a drag (which the next click would drop)
        {
            sh.ShowPanel(WorkspacePanel.PanelId);
            yield return PlayModeHarness.WaitFrames(4);
            var row = sh.Root.Query(className: "hs-tree-row").ToList().FirstOrDefault(r => r.worldBound.width > 0 && r.worldBound.height > 0);
            int started = 0;
            Action<DragPayload> onStart = _ => started++;
            DragController.Started += onStart;
            if (row != null)
            {
                var p0 = row.worldBound.center;
                U2Ev(c, new { type = "pointer", phase = "down", x = p0.x, y = p0.y, button = 0, clicks = 1 });
                yield return PlayModeHarness.WaitFrames(1);
                U2Ev(c, new { type = "pointer", phase = "up", x = -40f, y = -40f, button = 0, clicks = 1 });
                yield return PlayModeHarness.WaitFrames(1);
                U2Ev(c, new { type = "pointer", phase = "move", x = p0.x + 20, y = p0.y + 4, button = 0 });
                yield return PlayModeHarness.WaitFrames(2);
            }
            DragController.Started -= onStart;
            bool none = DragController.Current == null;
            c.Check(row != null && started == 0 && none, $"V73-D2 a press released off its row leaves no drag armed: a move over the row with no button starts none (row {row != null}, {started} start(s), drag running {!none})");
            if (DragController.Current != null)
            {
                // the capturing source finishes the stray drag on nothing
                U2Ev(c, new { type = "pointer", phase = "down", x = -40f, y = -40f, button = 0, clicks = 1 });
                U2Ev(c, new { type = "pointer", phase = "up", x = -40f, y = -40f, button = 0, clicks = 1 });
                yield return PlayModeHarness.WaitFrames(2);
            }
        }
        if (onRoot && !vt.styleSheets.Contains(panelsC)) vt.styleSheets.Add(panelsC);
        Inspector(c)?.Chara?.ShowTab(CharaEditTab.TabId);
        yield return NewScene(c);
    }
}
