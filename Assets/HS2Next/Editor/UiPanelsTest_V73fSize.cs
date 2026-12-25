// UiPanelsTest.play group V73S (Phase 7.3, the owner's trial fixes, package V): the coordinate browser's card size. The Costume tab's outfit card
// list (and the coordinate dialog) has a size slider (`coord-zoom`, the card width 63–189 px) and Ctrl + wheel over the cards; the size is the
// view-state option view.thumbSize.coord (126 px by default: the size before the slider), kept when the list is built again; the File page's
// character load dialog follows the character browser's view.thumbSize.chara. Checks: the slider and the wheel change the card width and the
// columns, the option follows, a rebuilt inspector's list and the dialog show the kept size, the load dialog follows its own option.
// (73f package Q, the lead's terms 23:4x) Before anything: the browsers' sheet is not on the panel's root (an earlier group's drag used to leave
// it there; it is taken off when found and that is printed), so the control is judged as before any drag; the default look is HEAD's (126 px
// cards, the columns of 126 px at that width); the card width and the columns are printed at 63 / 126 / 189 px for two widths of the left
// region (300 and 450 px); the option written to options.json reads back as a UI start reads it (OptionsDocument.Parse into new layers).
// Characters: the SFW female target of Tools/targets.json; card images are drawn and counted, never viewed.
// Run alone: & Tools\unity_batch.ps1 -Method UiPanelsTest.Run -NoQuit -MethodArgs @('-only','V73S')
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterV73SGroup()
    {
        if (!Groups.Any(g => g.id == "V73S")) Groups.Add(("V73S", V73SizeGroup));
    }

    static CoordinateBrowser V73Costume(Ctx c)
    {
        var insp = Inspector(c);
        insp?.Chara?.ShowTab(CharaCostumeTab.TabId);
        return insp?.Chara?.TabBodies.TryGetValue(CharaCostumeTab.TabId, out var cb) == true ? (cb as CharaCostumeTab)?.Browser : null;
    }

    static string V73Size(Ctx c, CoordinateBrowser b) => b == null ? "no browser"
        : $"cards {b.Grid.CellWidth:0.#} px, slider {b.ZoomSlider?.value:0.#}, columns {b.Grid.Columns} (list {b.Grid.List.resolvedStyle.width:0} px), {b.SizeKey} = {c.Ui.Options.Int(b.SizeKey)}";

    /// <summary>The first card of the first bound row (the browser keeps its scroll for the app run: position 0 may be out of view).</summary>
    static VisualElement V73Cell(CoordinateBrowser b) => b?.Grid.CellAt(V73FirstRow(b));

    /// <summary>One device pixel in panel px (the layout puts the cards' edges on device pixels: 2 px at the batch panel's 0.5 px per point).</summary>
    static float V73DevicePx(VisualElement e) => e?.panel is IPanel p && p.scaledPixelsPerPoint > 0 ? 1f / p.scaledPixelsPerPoint : 1f;

    /// <summary>A cell's left and right edges in device pixels (worldBound x × scaledPixelsPerPoint; information: whole numbers when the
    /// layout snaps the edges to device pixels).</summary>
    static string V73Edges(VisualElement cell)
    {
        if (cell == null) return "no cell";
        float s = 1f / V73DevicePx(cell);
        var wb = cell.worldBound;
        return $"edges {wb.xMin * s:0.###} / {wb.xMax * s:0.###} dp";
    }

    /// <summary>The part of the grid that is shown (its rect cut by every ancestor's: the left region scrolls, so the grid's lower part may lie
    /// under the status bar).</summary>
    static Rect V73Visible(CoordinateBrowser b)
    {
        var vis = b.Grid.worldBound;
        for (var x = b.Grid.hierarchy.parent; x != null; x = x.hierarchy.parent)
        {
            var wb = x.worldBound;
            float x0 = Mathf.Max(vis.xMin, wb.xMin), y0 = Mathf.Max(vis.yMin, wb.yMin), x1 = Mathf.Min(vis.xMax, wb.xMax), y1 = Mathf.Min(vis.yMax, wb.yMax);
            vis = Rect.MinMaxRect(x0, y0, Mathf.Max(x0, x1), Mathf.Max(y0, y1));
        }
        return vis;
    }

    static bool V73InGrid(VisualElement e, CoordinateBrowser b)
    {
        for (var x = e; x != null; x = x.hierarchy.parent) if (x == b.Grid) return true;
        return false;
    }

    static IEnumerator V73SizeGroup(Ctx c)
    {
        var ui = c.Ui;
        var sh = ui.Shell;
        yield return NewScene(c);
        var ids = new List<string>();
        yield return AddBuiltChara(c, c.FemaleCard, ids);
        if (ids.Count < 1) yield break;
        string f = ids[0];
        ui.Options.Set(OptionDefs.ThumbSizeCoord, null);
        ui.Options.Set(OptionDefs.ThumbSizeChara, null);
        var tab = MfOpenEdit(c, f);
        var left = sh.Regions[LayoutRegions.Left];
        float left0 = sh.SizeOf(left);
        sh.SetSize(left, 450);
        var ok = new bool[1];
        CoordinateBrowser b = null;
        yield return WaitFor(() => (b = V73Costume(c)) != null && b.Ready, 60, ok);
        yield return PlayModeHarness.WaitFrames(6);
        c.Check(ok[0] && b.ZoomSlider != null && U2Shown(b.ZoomSlider) && b.ZoomSlider.name == "coord-zoom" && Mathf.Abs(b.Grid.CellWidth - 126) < 0.5f && Mathf.Abs(b.ZoomSlider.value - 126) < 0.5f
            && b.SizeKey == OptionDefs.ThumbSizeCoord && b.ZoomSlider.lowValue == OptionDefs.CharaThumbMin && b.ZoomSlider.highValue == OptionDefs.CharaThumbMax,
            $"V73-S the Costume tab's list has the size slider at the default 126 px (63–189) — {V73Size(c, b)}");
        if (!ok[0] || b?.ZoomSlider == null) { sh.SetSize(left, left0); yield break; }
        // before any drag (V's finding): the browsers' sheet off the panel's root
        var panelsC = Resources.Load<StyleSheet>("UI/C/panels-c");
        var vt = sh.Root.panel?.visualTree;
        bool onRoot = vt != null && panelsC != null && vt.styleSheets.Contains(panelsC);
        if (onRoot) vt.styleSheets.Remove(panelsC);
        yield return PlayModeHarness.WaitFrames(4);
        float lw = b.Grid.List.resolvedStyle.width;
        c.Check(panelsC != null && vt != null && !vt.styleSheets.Contains(panelsC) && Mathf.Abs(b.Grid.CellWidth - 126) < 0.5f && b.Grid.Columns == b.Grid.ColumnsFor(lw) && b.Grid.Columns >= 1,
            $"V73-S the default look is HEAD's: 126 px cards and the columns of 126 px at this width, the browsers' sheet not on the root (it was there before: {onRoot}) — {V73Size(c, b)}");
        // the card width and the columns at 63 / 126 / 189 px for two widths of the left region. The grid's cell width is the set px; a bound
        // cell's resolved width is within one device pixel of it, because the layout lays the cells' edges on device pixels: at the batch
        // screen's scale 0.5 that is 2 panel px (measured 2026-11-12: 63 -> 64, 126 -> 124 / 126, 189 -> 188 / 190). The edges are printed in
        // device pixels as information. The cell read is the first bound row's (the browser keeps its scroll: position 0 may be unbound).
        var table = new List<string>();
        bool sizesOk = true;
        foreach (float w in new[] { 300f, 450f })
        {
            sh.SetSize(left, w);
            yield return PlayModeHarness.WaitFrames(6);
            var colsAt = new List<int>();
            foreach (float px in new[] { 63f, 126f, 189f })
            {
                b.ZoomSlider.value = px;
                yield return PlayModeHarness.WaitFrames(6);
                var c0 = V73Cell(b);
                colsAt.Add(b.Grid.Columns);
                sizesOk &= Mathf.Abs(b.Grid.CellWidth - px) < 0.5f && c0 != null && Mathf.Abs(c0.resolvedStyle.width - px) <= V73DevicePx(b) + 0.01f && ui.Options.Int(OptionDefs.ThumbSizeCoord) == (int)px;
                table.Add($"region {w:0} px, list {b.Grid.List.resolvedStyle.width:0} px, {px:0} px: cards {b.Grid.CellWidth:0.#} px, bound cell #{V73FirstRow(b)} {c0?.resolvedStyle.width:0.#} px ({V73Edges(c0)}), columns {b.Grid.Columns}");
            }
            sizesOk &= colsAt[0] >= colsAt[1] && colsAt[1] >= colsAt[2] && colsAt[0] > colsAt[2];
        }
        c.Check(sizesOk, $"V73-S the slider sets the card width and the columns follow (63 / 126 / 189 px at two widths; fewer columns as the cards grow; a bound cell within one device pixel, {V73DevicePx(b):0.##} px): " + string.Join("; ", table));
        sh.SetSize(left, 450);
        b.ZoomSlider.value = 126;
        yield return PlayModeHarness.WaitFrames(6);
        int cols0 = b.Grid.Columns;
        b.ZoomSlider.value = 80;
        yield return PlayModeHarness.WaitFrames(6);
        var cell = V73Cell(b);   // within one device pixel, as in the table above
        c.Check(Mathf.Abs(b.Grid.CellWidth - 80) < 0.5f && cell != null && Mathf.Abs(cell.resolvedStyle.width - 80) <= V73DevicePx(b) + 0.01f && b.Grid.Columns > cols0 && ui.Options.Int(OptionDefs.ThumbSizeCoord) == 80,
            $"V73-S the slider sets the cards to 80 px (bound cell #{V73FirstRow(b)} {cell?.resolvedStyle.width:0.#} px, {V73Edges(cell)}; one device pixel {V73DevicePx(b):0.##} px) and more columns ({cols0} → {b.Grid.Columns}) — {V73Size(c, b)}");
        // the wheel at the centre of the grid's shown part (the grid's own centre can lie under the status bar: the left region scrolls)
        var vis = V73Visible(b);
        var wp = vis.center;
        var picked = b.panel?.Pick(wp);
        bool pickedIn = vis.width >= 1 && vis.height >= 1 && V73InGrid(picked, b);
        int cols1 = b.Grid.Columns;
        float w0 = b.Grid.CellWidth;
        U2Ev(c, new { type = "wheel", x = wp.x, y = wp.y, delta = -1f, mods = "ctrl" });
        yield return PlayModeHarness.WaitFrames(4);
        float w1 = b.Grid.CellWidth;
        U2Ev(c, new { type = "wheel", x = wp.x, y = wp.y, delta = -1f, mods = "ctrl" });
        yield return PlayModeHarness.WaitFrames(6);
        c.Check(pickedIn && Mathf.Abs(w1 - 88) < 0.5f && Mathf.Abs(b.Grid.CellWidth - 97) < 0.5f && Mathf.Abs(b.ZoomSlider.value - 97) < 0.5f && b.Grid.Columns < cols1 && ui.Options.Int(OptionDefs.ThumbSizeCoord) == 97,
            $"V73-S two notches of Ctrl + wheel up over the cards at ({wp.x:0},{wp.y:0}), the centre of the grid's shown part {vis.xMin:0},{vis.yMin:0}-{vis.xMax:0},{vis.yMax:0} (picked there: {picked?.GetType().Name}{(picked?.name is string pn && pn.Length > 0 ? "#" + pn : "")}, in the grid {pickedIn}): cards {w0:0.#} → {w1:0.#} → {b.Grid.CellWidth:0.#} px (80 → 88 → 97), fewer columns ({cols1} → {b.Grid.Columns}) — {V73Size(c, b)}");
        // a restart of the UI reads options.json: written (the 1 s save done now), parsed as a start parses it, into new layers
        ui.Options.Save();
        var problems = new List<string>();
        int read = -1;
        try { read = new OptionLayers { File = OptionsDocument.Parse(File.ReadAllText(ui.Options.FilePath), problems) }.GetInt(OptionDefs.ThumbSizeCoord); }
        catch (Exception e) { problems.Add(e.GetType().Name + ": " + e.Message); }
        c.Check(read == 97 && problems.Count == 0, $"V73-S the size survives a restart of the UI: options.json gives {OptionDefs.ThumbSizeCoord} = {read} to a start's reading {(problems.Count > 0 ? "(" + string.Join("; ", problems) + ")" : "")}");
        // the list built again (a rebuilt inspector) and the coordinate dialog take the kept size
        Inspector(c)?.Refresh(true);
        yield return PlayModeHarness.WaitFrames(2);
        CoordinateBrowser b2 = null;
        yield return WaitFor(() => (b2 = V73Costume(c)) != null && b2.Ready, 60, ok);
        yield return PlayModeHarness.WaitFrames(6);
        c.Check(ok[0] && b2 != b && Mathf.Abs(b2.Grid.CellWidth - 97) < 0.5f && Mathf.Abs(b2.ZoomSlider.value - 97) < 0.5f, $"V73-S the list built again keeps 97 px — {V73Size(c, b2)}");
        Inspector(c)?.Chara?.ShowTab(CharaEditTab.TabId);
        tab = MfOpenEdit(c, f);
        tab?.Reveal("clothes", null, null, -1, 0);
        yield return PlayModeHarness.WaitFrames(4);
        var dlg = tab?.OpenCoordinateDialog();
        yield return WaitFor(() => dlg?.Browser != null && dlg.Browser.Ready, 60, ok);
        yield return PlayModeHarness.WaitFrames(4);
        c.Check(ok[0] && Mathf.Abs(dlg.Browser.Grid.CellWidth - 97) < 0.5f, $"V73-S the coordinate dialog shows the same size — {V73Size(c, dlg?.Browser)}");
        // the option set elsewhere (the options panel) moves an open list
        ui.Options.Set(OptionDefs.ThumbSizeCoord, 140);
        yield return PlayModeHarness.WaitFrames(4);
        c.Check(dlg?.Browser != null && Mathf.Abs(dlg.Browser.Grid.CellWidth - 140) < 0.5f && Mathf.Abs(dlg.Browser.ZoomSlider.value - 140) < 0.5f, $"V73-S the option set elsewhere moves the open list — {V73Size(c, dlg?.Browser)}");
        dlg?.Press("cancel");
        yield return PlayModeHarness.WaitFrames(2);
        // the character load dialog follows the character browser's option
        ui.Options.Set(OptionDefs.ThumbSizeChara, 100);
        tab?.Reveal("file");
        yield return PlayModeHarness.WaitFrames(4);
        var ld = tab?.OpenCharaLoadDialog();
        yield return WaitFor(() => ld?.Browser != null && ld.Browser.Ready, 60, ok);
        yield return PlayModeHarness.WaitFrames(4);
        c.Check(ok[0] && ld.Browser.SizeKey == OptionDefs.ThumbSizeChara && ld.Browser.ZoomSlider?.name == "chara-load-zoom" && Mathf.Abs(ld.Browser.Grid.CellWidth - 100) < 0.5f,
            $"V73-S the character load dialog follows {OptionDefs.ThumbSizeChara} — {V73Size(c, ld?.Browser)}");
        while (ui.Dialogs.IsModalOpen) ui.Dialogs.CloseCurrent();
        // the option's label in the options panel (Q's strings row; until it lands the key shows)
        c.Info($"V73-S the option's label: {(L10n.Table != null && L10n.Table.Has("option." + OptionDefs.ThumbSizeCoord) ? L10n.Get("option." + OptionDefs.ThumbSizeCoord) : "(no row yet: option." + OptionDefs.ThumbSizeCoord + ")")}");
        ui.Options.Set(OptionDefs.ThumbSizeCoord, null);
        ui.Options.Set(OptionDefs.ThumbSizeChara, null);
        sh.SetSize(left, left0);
        yield return NewScene(c);
    }
}
