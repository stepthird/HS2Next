// UiShellTest.play group HC8 (Phase 7.4a package C): the owner's hand check 8 of the code review of 2026-11-14 turned into a row,
// on the workspace tree, driven with synthesised pointer and key events as ui.input sends them; judged by the focus, the rename
// field's text and selection, the scene's root order, the history and the toasts.
//   rename: F2 on a folder's row opens the rename field with the focus in it and its whole text selected; typed text replaces it;
//     a rebind of the row while the rename is open (a scene edit of another node refreshes the tree) keeps the typed text
//     unselected, so the next key adds to it (review fix P071#10: before, every rebind selected all again and the next key
//     replaced the name); Esc cancels.
//   drop: two selected folders dragged between the rows of their own group (A and B below C; C and D above A) land in the order
//     the drop shows, consecutive at the drop place, in one entry and without a warning (review fix P071#1: the drop index was
//     used unadjusted for every node, an error toast or the wrong order).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiShellTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterC74aGroups()
    {
        if (!Groups.Any(g => g.id == "HC8")) Groups.Add(("HC8", HandCheck8));
    }

    static int HcWarnings(Ctx c) => c.Ui.Toasts?.History.Count(h => h.StartsWith("Warning:", StringComparison.Ordinal) || h.StartsWith("Error:", StringComparison.Ordinal)) ?? 0;

    static string HcRootLabels(Ctx c) => string.Join(",", c.Ui.Model.Roots.Select(n => n.Label));

    static IEnumerator HandCheck8(Ctx c)
    {
        var ui = c.Ui;
        var sh = ui.Shell;
        ui.Ops.NewScene();
        yield return Frames(2);
        sh.ShowPanel("workspace");
        yield return Frames(2);
        var ws = sh.PanelRoot("workspace")?.Q<WorkspacePanel>() ?? WorkspacePanel.Current;
        if (ws == null) { c.Check(false, "HC8: the workspace panel is shown"); yield break; }
        var names = new[] { "HC8 A", "HC8 B", "HC8 C", "HC8 D", "HC8 E" };
        var ids = new List<string>();
        foreach (var n in names)
        {
            var r = ui.Ops.AddFolder(null, null, -1, UiContext.User());
            if (r.Ok && r.NewIds.Count == 1) { ids.Add(r.NewIds[0]); ui.Ops.Rename(r.NewIds[0], n, UiContext.User()); }
        }
        yield return Frames(3);
        c.Check(ids.Count == 5 && HcRootLabels(c) == string.Join(",", names), "HC8: five folders at the root in order (" + HcRootLabels(c) + ")");
        if (ids.Count < 5) yield break;
        var fc = c.Host.Root.panel.focusController;

        // ---------------- rename: the focus and the selection when it starts, and after a rebind of the row
        ws.RebuildNow();
        yield return Frames(3);
        var rowE = TreeRowOf(ws, "HC8 E");
        if (rowE == null) { c.Check(false, "HC8 rename: the row of HC8 E"); yield break; }
        yield return ClickAt(c, rowE.worldBound.center);
        Ev(c, new { type = "key", key = "F2" });
        yield return Frames(4);
        var f = ws.RenameField;
        var leaf = LeafOf(fc);
        c.Check(f != null && Within(leaf, f), "HC8 rename: F2 opens the rename field with the innermost focus in it (" + NameOf(leaf) + ")");
        if (f == null) yield break;
        string label0 = f.text;
        int lo = Math.Min(f.cursorIndex, f.selectIndex), hi = Math.Max(f.cursorIndex, f.selectIndex);
        c.Check(label0 == "HC8 E" && lo == 0 && hi == label0.Length, $"HC8 rename: the whole name is selected when the rename starts (text '{label0}', selection {lo}..{hi})");
        Ev(c, new { type = "text", text = "xy" });
        yield return Frames(2);
        c.Check(f.text == "xy", "HC8 rename: typed text replaces the selected name ('" + f.text + "')");
        // a rebind of the renamed row: a scene edit of another node refreshes the tree while the rename is open
        int u0 = ui.Session.Commands.UndoList.Count;
        ui.Ops.Rename(ids[0], "HC8 A2", UiContext.User());
        yield return Frames(4);
        bool stillOpen = ws.RenameField == f && Within(LeafOf(fc), f);
        // the positive control: the edit did rebind the tree's rows (the other folder's row shows its new name)
        c.Check(TreeRowOf(ws, "HC8 A2") != null && TreeRowOf(ws, "HC8 A") == null, "HC8 rename: the scene edit rebound the tree's rows while the rename was open (the row of HC8 A reads HC8 A2)");
        lo = Math.Min(f.cursorIndex, f.selectIndex); hi = Math.Max(f.cursorIndex, f.selectIndex);
        c.Check(stillOpen, "HC8 rename: a scene edit of another node leaves the rename open with the focus in it (" + NameOf(LeafOf(fc)) + ")");
        c.Check(f.text == "xy" && lo == hi, $"HC8 rename: after the rebind the typed text is kept and not selected (text '{f.text}', selection {lo}..{hi})");
        Ev(c, new { type = "text", text = "z" });
        yield return Frames(2);
        c.Check(f.text == "xyz", "HC8 rename: the next key adds to the typed text ('" + f.text + "')");
        Ev(c, new { type = "key", key = "Escape" });
        yield return Frames(3);
        c.Check(ws.RenameField == null && ui.Model.Find(ids[4]).Label == "HC8 E", "HC8 rename: Esc cancels (name " + ui.Model.Find(ids[4]).Label + ")");
        if (ws.RenameField != null) ws.CommitRename(false);
        while (ui.Session.Commands.UndoList.Count > u0) ui.Session.Commands.Undo();
        yield return Frames(3);
        c.Check(HcRootLabels(c) == string.Join(",", names), "HC8 rename: undo puts the names back (" + HcRootLabels(c) + ")");

        // ---------------- drop: two selected folders between the rows of their own group
        var cases = new (string[] drag, string target, string zone, string[] want)[]
        {
            (new[] { "HC8 A", "HC8 B" }, "HC8 C", "after", new[] { "HC8 C", "HC8 A", "HC8 B", "HC8 D", "HC8 E" }),
            (new[] { "HC8 C", "HC8 D" }, "HC8 A", "before", new[] { "HC8 C", "HC8 D", "HC8 A", "HC8 B", "HC8 E" }),
        };
        foreach (var (drag, target, zone, want) in cases)
        {
            string what = "HC8 drop " + string.Join("+", drag.Select(x => x.Substring(4))) + " " + zone + " " + target.Substring(4);
            ws.RebuildNow();
            yield return Frames(3);
            var r0 = TreeRowOf(ws, drag[0]);
            var r1 = TreeRowOf(ws, drag[1]);
            if (r0 == null || r1 == null) { c.Check(false, what + ": the rows"); continue; }
            yield return ClickAt(c, r0.worldBound.center);
            Ev(c, new { type = "pointer", phase = "down", x = r1.worldBound.center.x, y = r1.worldBound.center.y, button = 0, mods = new[] { "ctrl" } });
            Ev(c, new { type = "pointer", phase = "up", x = r1.worldBound.center.x, y = r1.worldBound.center.y, button = 0, mods = new[] { "ctrl" } });
            yield return Frames(2);
            var dragIds = drag.Select(l => ui.Model.Roots.First(n => n.Label == l).Id).ToList();
            c.Check(ui.Selection.Count == 2 && dragIds.All(ui.Selection.Contains), what + ": the two folders are selected (" + ui.Selection.Count + ")");
            var rt = TreeRowOf(ws, target);
            r0 = TreeRowOf(ws, drag[0]);
            if (rt == null || r0 == null) { c.Check(false, what + ": the target row"); continue; }
            var tb = rt.worldBound;
            Vector2 p = r0.worldBound.center, q = new Vector2(tb.center.x, zone == "after" ? tb.yMax - 0.12f * tb.height : tb.yMin + 0.12f * tb.height);
            int undo0 = ui.Session.Commands.UndoList.Count, warn0 = HcWarnings(c);
            Pointer(c, "down", p);
            yield return Frames(1);
            Pointer(c, "move", p + new Vector2(0, 8));
            yield return Frames(1);
            Pointer(c, "move", q);
            yield return Frames(1);
            Pointer(c, "up", q);
            yield return Frames(3);
            string order = HcRootLabels(c);
            c.Check(DragController.LastOutcome == "dropped" && order == string.Join(",", want), what + ": dropped, the order " + string.Join(",", want) + " (" + DragController.LastOutcome + ": " + order + ")");
            c.Check(ui.Session.Commands.UndoList.Count == undo0 + 1 && HcWarnings(c) == warn0, what + ": one entry, no warning or error toast (entries +" + (ui.Session.Commands.UndoList.Count - undo0) + ", warnings +" + (HcWarnings(c) - warn0) + ")");
            while (ui.Session.Commands.UndoList.Count > undo0) ui.Session.Commands.Undo();
            yield return Frames(3);
            c.Check(HcRootLabels(c) == string.Join(",", names), what + ": undo puts the order back (" + HcRootLabels(c) + ")");
        }
        ui.Ops.Select(Array.Empty<string>());
        ui.Ops.NewScene();
        yield return Frames(2);
    }
}
