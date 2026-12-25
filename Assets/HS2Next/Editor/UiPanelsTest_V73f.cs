// UiPanelsTest.play group V73 (Phase 7.3, the owner's trial fixes, package V): two UI faults the owner found, in the app with the UI in Editor
// play mode (same harness and Ctx as UiPanelsTest):
//   V73-4  the regions' tab strips: the shown panel's tab carries the accent line (2 px at the top) and the other tabs none, whether the panel was
//          shown by a click on its tab (the tab keeps the keyboard focus), by its action or by a command (the focus elsewhere); before the fix the
//          selected tab's colours lost to the dark look's `.hs-root .unity-button` rules, and only the theme's focus border of a clicked tab showed;
//   V73-ON every "on" / "active" state written as a class of a button (and two of other elements as controls): the state's own colours resolve
//          (the on and off look of the same element), measured on the real element where the scene shows one, else on a button made for the
//          measure under the UI's root (the rules are written under .hs-root; the made elements lie under the UI's root); it also measures
//          the base colours of labels, the remaining button states (the default dialog button, the history's redo rows, the toolbar
//          button's own background and its disabled text), a disabled menu entry's labels and the X / Y / Z labels of a vector field;
//   V73-3  the coordinate browser (the Costume tab's outfit card list, the coordinate dialog): its card rows lie side by side and the columns
//          follow the panel's width in a session without a drag (the browsers' sheet a drag puts on the panel's root is taken off for the
//          measure); before the fix the rows stacked their cards in one squeezed column until a drag had happened.
// Characters: the SFW female target of Tools/targets.json; card images are drawn and counted, never viewed.
// Run alone: & Tools\unity_batch.ps1 -Method UiPanelsTest.Run -NoQuit -MethodArgs @('-only','V73')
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
    static void RegisterV73Group()
    {
        if (!Groups.Any(g => g.id == "V73")) Groups.Add(("V73", V73Group));
    }

    // the dark tokens (Resources/UI/tokens-dark.uss) the rules under test name
    static readonly Color V73Accent = new Color32(66, 140, 230, 255), V73AccentDim = new Color32(44, 86, 140, 255), V73Text = new Color32(222, 224, 229, 255),
        V73Warning = new Color32(235, 180, 60, 255), V73Bg1 = new Color32(32, 34, 39, 255), V73Dim = new Color32(150, 154, 163, 255), V73Error = new Color32(230, 80, 70, 255),
        V73Disabled = new Color32(100, 103, 110, 255), V73AxisX = new Color32(220, 60, 60, 255), V73AxisY = new Color32(90, 200, 70, 255), V73AxisZ = new Color32(60, 120, 230, 255);

    static bool V73Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.6f / 255 && Mathf.Abs(a.g - b.g) < 0.6f / 255 && Mathf.Abs(a.b - b.b) < 0.6f / 255 && Mathf.Abs(a.a - b.a) < 0.6f / 255;
    static string V73Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    /// <summary>A tab's look: the top line (width and colour), background, text.</summary>
    static string V73Look(VisualElement b)
    {
        if (b == null) return "no tab";
        var s = b.resolvedStyle;
        return $"{b.name}{(b.ClassListContains("hs-tab--active") ? "*" : "")} top {s.borderTopWidth:0.#} px {V73Hex(s.borderTopColor)}, bg {V73Hex(s.backgroundColor)}, text {V73Hex(s.color)}";
    }

    static bool V73Marked(VisualElement b) => b != null && Mathf.Abs(b.resolvedStyle.borderTopWidth - 2f) < 0.01f && V73Same(b.resolvedStyle.borderTopColor, V73Accent);
    static bool V73Unmarked(VisualElement b) => b != null && b.resolvedStyle.borderTopWidth < 0.01f;

    /// <summary>The shown tab of a region carries the accent line and every other tab none.</summary>
    static void V73CheckStrip(Ctx c, string region, string what)
    {
        var r = c.Ui.Shell.Regions[region];
        var tabs = r.Strip.Children().ToList();
        var shown = tabs.FirstOrDefault(t => t.name == "tab-" + r.Active);
        var others = tabs.Where(t => t != shown).ToList();
        var f = c.Host.Router.Focused;
        c.Check(!r.Collapsed && shown != null && V73Marked(shown) && others.Count > 0 && others.All(V73Unmarked),
            $"V73-4 {what}: the {region} region shows {r.Active}; its tab has the accent line, the {others.Count} other tab(s) none (focus {(f == null ? "-" : f.name)}) — " + string.Join("; ", tabs.Select(V73Look)));
    }

    /// <summary>The resolved look of an element with and without a state class (the class put back as it was), read on
    /// <paramref name="read"/> when given (a child the state's rule colours), else on the element itself.</summary>
    static IEnumerator V73OnOff(VisualElement e, string on, Color[] bgFg, VisualElement read = null)
    {
        var r = read ?? e;
        bool was = e.ClassListContains(on);
        e.EnableInClassList(on, false);
        yield return PlayModeHarness.WaitFrames(2);
        bgFg[0] = r.resolvedStyle.backgroundColor; bgFg[1] = r.resolvedStyle.color;
        e.EnableInClassList(on, true);
        yield return PlayModeHarness.WaitFrames(2);
        bgFg[3] = r.resolvedStyle.backgroundColor; bgFg[4] = r.resolvedStyle.color;
        e.EnableInClassList(on, was);
        yield return PlayModeHarness.WaitFrames(1);
    }

    /// <summary>The coordinate browser's first card row: laid out as a row, its cards side by side at one height (count).</summary>
    static (bool row, int sideBySide, string text) V73Cards(CoordinateBrowser b)
    {
        var g = b.Grid;
        var gb = g.worldBound;
        VisualElement first = null;
        int n = 0;
        float lastX = float.NegativeInfinity;
        var sb = new System.Text.StringBuilder();
        // the first bound row (the browser keeps its scroll for the app run: the first cards may be out of view)
        int cols = Math.Max(1, g.Columns), p0 = -1;
        for (int i = 0; i < g.Index.Count && p0 < 0; i++) if (g.CellAt(i) != null) p0 = i;
        int r0 = p0 < 0 ? 0 : (p0 + cols - 1) / cols * cols;
        for (int i = r0; i < Math.Min(r0 + cols, g.Index.Count); i++)
        {
            var ce = g.CellAt(i);
            if (ce == null) break;
            var wb = ce.worldBound;
            if (i < r0 + 4) sb.Append($" #{i}({wb.xMin - gb.xMin:0},{wb.yMin - gb.yMin:0} {wb.width:0}x{wb.height:0})");
            first ??= ce;
            if (Mathf.Abs(wb.yMin - first.worldBound.yMin) > 0.5f || wb.xMin < lastX + wb.width - 0.5f || Mathf.Abs(wb.height - g.CellHeight) > 1f || wb.xMax > gb.xMax + 0.5f) break;
            lastX = wb.xMin;
            n++;
        }
        var row = first?.parent;
        bool isRow = row != null && row.resolvedStyle.flexDirection == FlexDirection.Row;
        return (isRow, n, $"row from position {r0}: rows {(row != null ? row.resolvedStyle.flexDirection.ToString() : "-")}, columns {g.Columns} (list {g.List.resolvedStyle.width:0} px), cells {g.CellWidth:0}x{g.CellHeight:0}:{sb}");
    }

    /// <summary>The first position of the first bound card row.</summary>
    static int V73FirstRow(CoordinateBrowser b)
    {
        var g = b.Grid;
        int cols = Math.Max(1, g.Columns);
        for (int i = 0; i < g.Index.Count; i++) if (g.CellAt(i) != null) return (i + cols - 1) / cols * cols;
        return 0;
    }

    static IEnumerator V73Group(Ctx c)
    {
        var ui = c.Ui;
        var sh = ui.Shell;
        yield return NewScene(c);
        var ids = new List<string>();
        yield return AddBuiltChara(c, c.FemaleCard, ids);
        if (ids.Count < 1) yield break;
        string f = ids[0];

        // ---------------------------------------------------------------- V73-4: the tab strips' mark
        DrapeUiModule.Show(ui);
        CutUiModule.Show(ui);
        ui.Viewport.Element.Focus();
        yield return PlayModeHarness.WaitFrames(4);
        V73CheckStrip(c, LayoutRegions.Bottom, "panels shown by a command (Drape, then Cutter)");
        var bottom = sh.Regions[LayoutRegions.Bottom];
        var tabDrape = bottom.Strip.Q("tab-drape");
        if (tabDrape != null)
        {
            var at = tabDrape.worldBound.center;
            U2Ev(c, new { type = "pointer", phase = "down", x = at.x, y = at.y, button = 0, clicks = 1 });
            yield return PlayModeHarness.WaitFrames(1);
            U2Ev(c, new { type = "pointer", phase = "up", x = at.x, y = at.y, button = 0, clicks = 1 });
            var away = ui.Viewport.Element.worldBound.center;
            U2Ev(c, new { type = "pointer", phase = "move", x = away.x, y = away.y, button = 0 });
            yield return PlayModeHarness.WaitFrames(3);
            V73CheckStrip(c, LayoutRegions.Bottom, "a click on the Drape tab (the tab keeps the focus)");
            ui.Viewport.Element.Focus();
            yield return PlayModeHarness.WaitFrames(3);
            V73CheckStrip(c, LayoutRegions.Bottom, "the focus moved to the viewport after the click");
        }
        else c.Check(false, "V73-4 the bottom region has a Drape tab");
        ui.Registry.RunWith(ActionIds.CutPanel, new ActionInvocation { Source = "test" }, out _);
        yield return PlayModeHarness.WaitFrames(4);
        V73CheckStrip(c, LayoutRegions.Bottom, "the Cutter shown by its action cut.panel");
        var tab = MfOpenEdit(c, f);
        ui.Viewport.Element.Focus();
        yield return PlayModeHarness.WaitFrames(4);
        V73CheckStrip(c, LayoutRegions.Left, "the inspector shown by a selection");

        // ---------------------------------------------------------------- V73-ON: the "on" / "active" states
        tab?.Reveal("clothes", null, null, -1, 0);
        yield return PlayModeHarness.WaitFrames(4);
        yield return MhSettle(c, tab);
        var insp = Inspector(c);
        var made = new List<VisualElement>();
        VisualElement Make<T>(string cls) where T : VisualElement, new()
        {
            var e = new T { name = "v73-probe-" + cls };
            if (e is TextElement te) te.text = "00";
            e.AddToClassList(cls);
            insp.Add(e);
            made.Add(e);
            return e;
        }
        VisualElement Real(string cls) => sh.Root.Query(className: cls).ToList().FirstOrDefault(e => U2Shown(e) && e.worldBound.width > 0);
        var cases = new (string what, Func<VisualElement> el, string on, Color? bg, Color? fg)[]
        {
            ("toolbar button", () => Real("hs-toolbar__button"), "hs-toolbar__button--on", V73AccentDim, null),
            ("inspector tab", () => Real("hs-inspector__tab"), "hs-inspector__tab--active", V73AccentDim, null),
            ("segmented button", () => Real("hs-segmented__button"), "hs-segmented__button--on", V73AccentDim, null),
            ("Maker list button (favourites)", () => Real("hs-partlist__button"), "hs-partlist__button--on", V73AccentDim, null),
            ("accessory slot picker: selected", () => Make<Button>("hs-acc-picker__slot"), "hs-acc-picker__slot--selected", V73Accent, V73Text),
            ("accessory slot picker: occupied", () => Make<Button>("hs-acc-picker__slot"), "hs-acc-picker__slot--occupied", null, V73Warning),
            ("accessory parent key: current", () => Make<Button>("hs-acc-parent__key"), "hs-acc-parent__key--current", V73Accent, V73Text),
            ("accessory slot row (not a button)", () => Make<VisualElement>("hs-acc-slot"), "hs-acc-slot--selected", V73AccentDim, null),
            ("inspector row (not a button)", () => Make<VisualElement>(InspectorUi.RowClass), InspectorUi.RowSelected, V73AccentDim, null),
            ("dialog default button", () => Make<Button>("hs-dialog__button"), "hs-dialog__button--default", V73AccentDim, null),
            ("history redo row", () => Make<Button>("hs-history__row"), "hs-history__row--redo", null, V73Dim),
            ("toolbar button's own background", () => Make<Button>("v73-button"), "hs-toolbar__button", V73Bg1, null),
        };
        var look = new Color[6];
        foreach (var (what, get, on, bg, fg) in cases)
        {
            var e = insp != null ? get() : null;
            if (e == null) { c.Check(false, $"V73-ON {what}: an element with the base class ({on})"); continue; }
            yield return PlayModeHarness.WaitFrames(2);
            yield return V73OnOff(e, on, look);
            bool ok = (!bg.HasValue || V73Same(look[3], bg.Value)) && (!fg.HasValue || V73Same(look[4], fg.Value));
            c.Check(ok, $"V73-ON {what} ({e.name}{(made.Contains(e) ? ", made for the measure" : "")}): {on} gives bg {V73Hex(look[3])}, text {V73Hex(look[4])} (wanted {(bg.HasValue ? V73Hex(bg.Value) : "-")} / {(fg.HasValue ? V73Hex(fg.Value) : "-")}); off: bg {V73Hex(look[0])}, text {V73Hex(look[1])}");
        }
        // the text colours of label states (the dark look's `.hs-root .unity-label` sets every label's colour)
        foreach (var (cls, want) in new (string, Color)[] { (InspectorUi.Dim, V73Dim), ("hs-text--warning", V73Warning), ("hs-text--error", V73Error), ("hs-statusbar__finding", V73Warning), ("hs-partlist__label", V73Dim),
            ("hs-statusbar__item", V73Dim), ("hs-panel__empty", V73Dim), ("hs-menu__shortcut", V73Dim), ("hs-field__label", V73Dim), ("hs-number__label", V73Dim),
            ("hs-row__badge", V73Dim), ("hs-acc-slot__mark", V73Dim), ("hs-acc-picker__label", V73Dim), ("hs-acc-parent__label", V73Dim),
            ("hs-maker-vector__axislabel", V73Dim), ("hs-acc-parent__unknown", V73Warning) })
        {
            if (insp == null) break;
            var l = Make<Label>("v73-label");
            yield return V73OnOff(l, cls, look);
            c.Check(V73Same(look[4], want), $"V73-ON label {cls}: text {V73Hex(look[4])} with the class (wanted {V73Hex(want)}), {V73Hex(look[1])} without");
        }
        // the warning states of a badge and of an accessory mark (on the base label)
        foreach (var (cls, state) in new[] { ("hs-row__badge", "hs-row__badge--warning"), ("hs-acc-slot__mark", "hs-acc-slot__mark--warning") })
        {
            if (insp == null) break;
            var l = Make<Label>(cls);
            yield return V73OnOff(l, state, look);
            c.Check(V73Same(look[4], V73Warning), $"V73-ON label {cls} + {state}: text {V73Hex(look[4])} (wanted {V73Hex(V73Warning)}), {V73Hex(look[1])} without the state");
        }
        if (insp != null)
        {
            // a disabled menu entry: the row carries the state, its labels take the disabled colour
            var menuRow = Make<VisualElement>("hs-menu__item");
            foreach (var cls in new[] { "hs-menu__text", "hs-menu__shortcut" })
            {
                var l = new Label("00") { name = "v73-probe-" + cls };
                l.AddToClassList(cls);
                menuRow.Add(l);
            }
            foreach (var l in menuRow.Children().ToList())
            {
                yield return V73OnOff(menuRow, "hs-menu__item--disabled", look, l);
                c.Check(V73Same(look[4], V73Disabled), $"V73-ON disabled menu entry, its {l.name}: text {V73Hex(look[4])} (wanted {V73Hex(V73Disabled)}), {V73Hex(look[1])} when enabled");
            }
            // the accessory list's «＋» row: the row carries the class, its label is dim
            var addRow = Make<VisualElement>("hs-acc-slot");
            var addLabel = new Label("00") { name = "v73-probe-acc-add-label" };
            addRow.Add(addLabel);
            yield return V73OnOff(addRow, "hs-acc-slot--add", look, addLabel);
            c.Check(V73Same(look[4], V73Dim), $"V73-ON accessory add row's label: text {V73Hex(look[4])} (wanted {V73Hex(V73Dim)}), {V73Hex(look[1])} without hs-acc-slot--add");
            // the X / Y / Z labels of a vector field
            foreach (var (a, want) in new[] { ("x", V73AxisX), ("y", V73AxisY), ("z", V73AxisZ) })
            {
                var vf = new FloatField("X") { name = "v73-probe-axis-" + a };
                vf.AddToClassList("hs-vector__field");
                insp.Add(vf);
                made.Add(vf);
                yield return V73OnOff(vf, "hs-vector__field--" + a, look, vf.labelElement);
                c.Check(V73Same(look[4], want), $"V73-ON vector field axis {a}: label text {V73Hex(look[4])} (wanted {V73Hex(want)}), {V73Hex(look[1])} without hs-vector__field--{a}");
            }
            // a disabled toolbar button's text
            var tb = Make<Button>("hs-toolbar__button");
            tb.SetEnabled(false);
            yield return PlayModeHarness.WaitFrames(2);
            c.Check(V73Same(tb.resolvedStyle.color, V73Disabled), $"V73-ON disabled toolbar button: text {V73Hex(tb.resolvedStyle.color)} (wanted {V73Hex(V73Disabled)})");
        }
        foreach (var e in made) e.RemoveFromHierarchy();

        // ---------------------------------------------------------------- V73-3: the coordinate browser without a drag in the session
        var panelsC = Resources.Load<StyleSheet>("UI/C/panels-c");
        var vt = sh.Root.panel?.visualTree;
        bool onRoot = vt != null && panelsC != null && vt.styleSheets.Contains(panelsC);
        if (onRoot) vt.styleSheets.Remove(panelsC);
        c.Info($"V73-3 the browsers' sheet was on the panel's root ({onRoot}: a drag ran earlier in this session); taken off for the measure");
        insp = Inspector(c);
        insp?.Chara?.ShowTab(CharaCostumeTab.TabId);
        var costume = insp?.Chara?.TabBodies.TryGetValue(CharaCostumeTab.TabId, out var cb) == true ? cb as CharaCostumeTab : null;
        var ok3 = new bool[1];
        yield return WaitFor(() => costume?.Browser != null && costume.Browser.Ready, 60, ok3);
        var left = sh.Regions[LayoutRegions.Left];
        float left0 = sh.SizeOf(left);
        int entries = costume?.Browser?.Grid.Index.Count ?? 0;
        c.Check(ok3[0] && entries >= 4, $"V73-3 the Costume tab lists the outfit cards ({entries}; at least 4 to read a row)");
        if (ok3[0] && entries >= 4)
        {
            int lastCols = 0;
            bool grew = true;
            foreach (float w in new[] { 300f, 450f, 700f })
            {
                sh.SetSize(left, w);
                yield return PlayModeHarness.WaitFrames(6);
                var (isRow, side, text) = V73Cards(costume.Browser);
                int cols = costume.Browser.Grid.Columns;
                if (cols <= lastCols && lastCols > 0) grew = false;
                lastCols = cols;
                c.Check(isRow && side == Math.Min(cols, entries - V73FirstRow(costume.Browser)), $"V73-3 Costume tab, left region {sh.SizeOf(left):0} px: the first row's {side} card(s) lie side by side, one per column — {text}");
            }
            c.Check(grew, $"V73-3 the columns follow the width (last {lastCols})");
            sh.SetSize(left, left0);
            yield return PlayModeHarness.WaitFrames(6);
        }
        insp?.Chara?.ShowTab(CharaEditTab.TabId);
        yield return PlayModeHarness.WaitFrames(2);
        tab = MfOpenEdit(c, f);
        tab?.Reveal("clothes", null, null, -1, 0);
        yield return PlayModeHarness.WaitFrames(4);
        var dlg = tab?.OpenCoordinateDialog();
        yield return WaitFor(() => dlg?.Browser != null && dlg.Browser.Ready, 60, ok3);
        yield return PlayModeHarness.WaitFrames(6);
        if (dlg?.Browser != null && ok3[0] && dlg.Browser.Grid.Index.Count >= 2)
        {
            var (isRow, side, text) = V73Cards(dlg.Browser);
            c.Check(isRow && side == Math.Min(dlg.Browser.Grid.Columns, dlg.Browser.Grid.Index.Count - V73FirstRow(dlg.Browser)), $"V73-3 the coordinate dialog: the first row's {side} card(s) lie side by side — {text}");
        }
        else c.Check(false, "V73-3 the coordinate dialog lists the outfit cards");
        dlg?.Press("cancel");
        yield return PlayModeHarness.WaitFrames(2);
        if (onRoot && !vt.styleSheets.Contains(panelsC)) vt.styleSheets.Add(panelsC);

        yield return NewScene(c);
    }
}
