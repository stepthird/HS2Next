// UiPanelsTest.play group HC7 (Phase 7.4a package C): the owner's hand check 7 of the code review of 2026-11-14 turned into a row.
// The female SFW target is added through the UI path (ui.action add.female) into a new scene; the Edit tab is opened with
// ui.action edit.show; typing goes through the bridge's ui.input; judged by the grid's height (its style and its layout) against
// the rows its cells need at the columns it shows, the search text and the cells shown.
//   height: the Face › Mole page's layout grid (push-layout:6, fewer than 3 rows of cells) at its first show, a fresh grid of the
//     same row at its first show, and the page's grid after each of several inspector widths: the height is
//     min(3, ceil(cells / columns)) rows (review fix P068#4: the height kept the column count of the build); the widths must give at
//     least two different row counts (else the change was not shown, a WARN).
//   type-ahead: a key typed on a part list's grid goes to its search line (the positive control); on a push grid of at most 24
//     cells, whose search line is hidden, it filters nothing (review fix P068#2: it wrote into the hidden field and filtered).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes;
using HS2Next.UI;
using HS2Next.UI.Binding;
using HS2Next.UI.Bridge;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterC74aGroups()
    {
        if (!Groups.Any(g => g.id == "HC7")) Groups.Add(("HC7", HandCheck7));
    }

    static JObject hcLast;

    /// <summary>One bridge request in process; the reply in <see cref="hcLast"/>.</summary>
    static IEnumerator HcCall(Ctx c, object request, double timeoutSec = 60)
    {
        string json = request is string s ? s : JsonConvert.SerializeObject(request);
        hcLast = null;
        var t = c.App.Bridge.Execute(json);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed.TotalSeconds < timeoutSec) yield return PlayModeHarness.WaitFrames(1);
        try { hcLast = JObject.Parse(t.IsCompleted && !t.IsFaulted ? t.Result : "{\"ok\":false,\"code\":\"timeout\"}"); }
        catch (Exception) { hcLast = new JObject { ["ok"] = false }; }
    }

    static bool HcOk => hcLast?.Value<bool?>("ok") == true;
    static string HcShort => hcLast == null ? "null" : hcLast.ToString(Formatting.None).Length > 300 ? hcLast.ToString(Formatting.None).Substring(0, 300) + "..." : hcLast.ToString(Formatting.None);

    /// <summary>A new scene with the female target added through the UI, built and selected (null on failure).</summary>
    static IEnumerator HcScene(Ctx c, string[] id)
    {
        id[0] = null;
        yield return HcCall(c, new { cmd = "ui.action", action = "file.new", args = new { force = true } });
        if (!HcCheck(c, HcOk, "ui.action file.new {force}")) yield break;
        yield return HcCall(c, new { cmd = "ui.action", action = "add.female", args = new { path = c.FemaleCard } }, 180);
        string a = (string)hcLast?["result"];
        if (!HcCheck(c, HcOk && !string.IsNullOrEmpty(a), "ui.action add.female {path}: a new character (" + HcShort + ")")) yield break;
        var ok = new bool[1];
        yield return WaitFor(() => c.App.Runtime.FindChara(a)?.State == HS2Next.Scenes.Runtime.RealizationState.Built, 180, ok);
        if (!HcCheck(c, ok[0], "the character is built")) yield break;
        yield return HcCall(c, new { cmd = "select", keys = new[] { a } });
        yield return PlayModeHarness.WaitFrames(3);
        id[0] = a;
    }

    static bool HcCheck(Ctx c, bool ok, string what) { c.Check(ok, what); return ok; }

    /// <summary>The rows a grid of <paramref name="cells"/> cells takes at <paramref name="cols"/> columns (inline: at most 3) and its height.</summary>
    static float HcWantHeight(MakerThumbList l, out int rows)
    {
        int cols = Math.Max(1, l.Grid.Columns);
        rows = Math.Min(MakerThumbList.InlineRows, Math.Max(1, (l.Items.Count + cols - 1) / cols));
        return rows * l.Grid.RowHeight + 4;
    }

    static bool HcHeightRight(MakerThumbList l, out string info)
    {
        float want = HcWantHeight(l, out int rows);
        float styled = l.Grid.style.height.value.value, laid = l.Grid.resolvedStyle.height;
        info = $"{l.Items.Count} cells, {l.Grid.Columns} columns, want {rows} rows = {want:0.#} px, style {styled:0.#}, laid out {laid:0.#}";
        return l.Grid.Columns >= 1 && Mathf.Abs(styled - want) < 0.5f && Mathf.Abs(laid - want) < 0.5f;
    }

    static IEnumerator HandCheck7(Ctx c)
    {
        var ui = c.Ui;
        var sh = ui.Shell;
        var id = new string[1];
        yield return HcScene(c, id);
        if (id[0] == null) yield break;
        yield return HcCall(c, new { cmd = "ui.action", action = "edit.show", args = new { node = "face", page = "mole" } });
        HcCheck(c, HcOk, "ui.action edit.show {face, mole} (" + HcShort + ")");
        yield return PlayModeHarness.WaitFrames(4);
        var tab = sh.Root.Q<CharaEditTab>();
        var page = tab != null && tab.SubPages.TryGetValue("face.mole", out var pg) ? pg : null;
        var grid = MfQ<PushGrid>(tab, "push-layout:6");
        if (!HcCheck(c, tab != null && page != null && grid != null && grid.panel != null, "the Face › Mole page shows the mole layout grid (push-layout:6)")) yield break;
        c.Info($"HC7: the mole layout grid has {grid.Items.Count} cells (search line shown above {PushGrid.SearchAbove})");

        // ---------------- the height: first show, a fresh grid's first show, the inspector's widths
        HcCheck(c, HcHeightRight(grid, out var i0), "HC7 height: the page's grid at its first show is as tall as its cells need (" + i0 + ")");
        var fresh = new PushGrid(ui, grid.Spec, TargetSelector.Primary(NodeKind.Chara), grid.Path) { name = "hc7-fresh-grid" };
        grid.parent.Insert(grid.parent.IndexOf(grid) + 1, fresh);
        yield return PlayModeHarness.WaitFrames(4);
        bool freshRight = HcHeightRight(fresh, out var i1);
        HcCheck(c, fresh.Items.Count == grid.Items.Count && freshRight, "HC7 height: a fresh grid of the same row at its first show (" + i1 + ")");
        fresh.RemoveFromHierarchy();
        string regionName = sh.RegionOf(UiShell.InspectorId);
        var region = regionName != null && sh.Regions.TryGetValue(regionName, out var rg) ? rg : null;
        if (!HcCheck(c, region != null && (regionName == LayoutRegions.Left || regionName == LayoutRegions.Right), "HC7 height: the inspector is in a side region (" + regionName + ")")) yield break;
        float size0 = region.Pane.resolvedStyle.width;
        var rowsSeen = new HashSet<int>();
        var lines = new List<string>();
        bool all = true;
        foreach (float w in new[] { 300f, 420f, 560f, 760f, 980f, 300f })
        {
            sh.SetSize(region, w);
            yield return PlayModeHarness.WaitFrames(4);
            bool right = HcHeightRight(grid, out var info);
            HcWantHeight(grid, out int rows);
            rowsSeen.Add(rows);
            all &= right;
            lines.Add($"{w:0} px: {(right ? "ok" : "WRONG")} {info}");
        }
        c.Info("HC7 height after inspector widths: " + string.Join(" | ", lines));
        HcCheck(c, all, "HC7 height: after every change of the inspector's width the grid is as tall as its cells need at its columns");
        if (rowsSeen.Count < 2) c.Warning("HC7 height: the inspector widths gave one row count only (" + string.Join(",", rowsSeen) + "): the change of the rows was not shown");
        else c.Check(true, "HC7 height: the widths gave " + rowsSeen.Count + " different row counts (" + string.Join(",", rowsSeen.OrderBy(x => x)) + "), so the height had to change");
        // a first show at a wide inspector: there the cells need fewer than the 3 rows a grid has before its first layout, so a
        // height kept from the build shows (at the default width both are 3 rows)
        sh.SetSize(region, 560f);
        yield return PlayModeHarness.WaitFrames(4);
        var wide = new PushGrid(ui, grid.Spec, TargetSelector.Primary(NodeKind.Chara), grid.Path) { name = "hc7-fresh-grid-wide" };
        grid.parent.Insert(grid.parent.IndexOf(grid) + 1, wide);
        yield return PlayModeHarness.WaitFrames(4);
        bool wideRight = HcHeightRight(wide, out var i2);
        HcWantHeight(wide, out int wideRows);
        HcCheck(c, wide.Items.Count == grid.Items.Count && wideRows < MakerThumbList.InlineRows && wideRight, "HC7 height: a fresh grid's first show at a 560 px inspector, where its cells need fewer than 3 rows (" + i2 + ")");
        wide.RemoveFromHierarchy();
        sh.SetSize(region, size0 > 1 ? size0 : 360f);
        yield return PlayModeHarness.WaitFrames(3);

        // ---------------- type-ahead: a part list (the control), then the push grid of at most 24 cells
        var list = page.Query<PartList>().ToList().FirstOrDefault(l => l.panel != null && l.resolvedStyle.display == DisplayStyle.Flex && l.Items.Count > 1);
        if (list != null)
        {
            list.Search("");
            list.Grid.Focus();
            yield return PlayModeHarness.WaitFrames(2);
            int n0 = list.Items.Count;
            UiCommands.Send(c.Host, JObject.FromObject(new { type = "text", text = "a" }), out _);
            yield return PlayModeHarness.WaitFrames(2);
            HcCheck(c, list.SearchText == "a", $"HC7 type-ahead (control): a key typed on the part list {list.name} goes to its search line ('{list.SearchText}', {n0} -> {list.Items.Count} cells)");
            list.Search("");
            yield return PlayModeHarness.WaitFrames(2);
        }
        else c.Warning("HC7 type-ahead: no part list shown on the Mole page for the control");
        int cells0 = grid.Items.Count;
        if (!HcCheck(c, cells0 > 0 && cells0 <= PushGrid.SearchAbove, $"HC7 type-ahead: the push grid has {cells0} cells (at most {PushGrid.SearchAbove}: no search line)")) yield break;
        grid.Grid.Focus();
        yield return PlayModeHarness.WaitFrames(2);
        var focused = c.Host.Router.Focused;
        bool onGrid = focused != null && (focused == grid.Grid || grid.Grid.Contains(focused));
        HcCheck(c, onGrid, "HC7 type-ahead: the push grid holds the keys (" + (focused?.name ?? "none") + ")");
        UiCommands.Send(c.Host, JObject.FromObject(new { type = "text", text = "a" }), out _);
        yield return PlayModeHarness.WaitFrames(2);
        var after = c.Host.Router.Focused;
        HcCheck(c, grid.SearchText == "" && grid.Items.Count == cells0,
            $"HC7 type-ahead: a key typed on the push grid filters nothing (search '{grid.SearchText}', {cells0} -> {grid.Items.Count} cells)");
        HcCheck(c, after == null || !(after is TextField) && after.GetFirstAncestorOfType<TextField>() == null,
            "HC7 type-ahead: no hidden search field took the keys (" + (after?.name ?? "none") + ")");
        grid.Search("");
        yield return HcCall(c, new { cmd = "ui.action", action = "file.new", args = new { force = true } });
        yield return PlayModeHarness.WaitFrames(2);
    }
}
