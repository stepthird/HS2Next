// UiEscTest.play, Phase 7.4a package U (the wet number row, the reference picker's Esc, the Timeline ruler's
// scrub, the 10-minute session's search focus): a part file of UiEscTest. The character is added through the UI (Ops.AddChara).
//   FE6  a wet panel number row's slider drag, Esc: no pointer held, no open edit, the document's value, no entry, the scene as
//        clean as before, and the row shows the document's value again (its field read with ui.query); the moves and the
//        release after Esc do nothing; positive control: the same drag released without Esc changes the value (one entry)
//   FE7  a reference picker (the scene's colour grading LUT row): Esc while its search field has the focus closes the popup and
//        gives the focus back to the button (no entry, the button's text read with ui.query); Down / Up in the search field
//        highlight a row and pick nothing; Enter picks the highlighted row (one entry, the popup closed, the focus on the button)
//   FE8  the Timeline ruler's scrub, Esc: the play head goes back to the time of the press (timeline.status and the time field
//        read with ui.query), the later moves and the release do nothing, no entry; positive control: a scrub released without
//        Esc moves the play head
//   FE9  opt-in (-only FE9, -fe9n <count>): the 10-minute session's search click (Tools/maker_session.py type_search) repeated:
//        a face or body list shown by edit.show after a random wheel over the inspector, a quarter of the times a list view
//        (expand, 20 wheels over the grid, collapse), half of the times the hover's search for a row, chara.edit.item and the
//        search cleared after it; each search point is the field's centre clipped to the window as the session clips it,
//        clicked through ui.input, with what the panel picks there, whether the point lies in the viewport of the list's own
//        scroller, and ui.state's focus after the click
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.Scenes.Wet;
using HS2Next.UI;
using HS2Next.UI.Binding;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiEscTest
{
    static string uiChara;   // the character added through the UI for FE6 / FE9

    static bool Dirty => Ui.Session.Commands.IsDirty;

    static IEnumerator AddUiChara()
    {
        if (uiChara != null && Ui.Model.Find(uiChara) != null) yield break;
        uiChara = null;
        var args = TestArgs.Get();
        int ti = Array.IndexOf(args, "-targets");
        var targets = TestTargets.Load(ti >= 0 && ti + 1 < args.Length ? args[ti + 1] : null);
        var r = Ui.Ops.AddChara(TestTargets.Abs(targets.visual.female), null, null, -1, null, UiContext.User());
        string id = r.Ok && r.NewIds.Count > 0 ? r.NewIds[0] : null;
        var ok = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => id != null && Real(id)?.State == RealizationState.Built, 180, ok);
        if (Check("a character added through the UI (Ops.AddChara) and built", ok[0], r.ToString())) uiChara = id;
    }

    static IEnumerator RemoveUiChara()
    {
        if (uiChara == null) yield break;
        Ui.Ops.Select(Array.Empty<string>());
        Ui.Ops.Delete(new[] { uiChara }, UiContext.User());
        uiChara = null;
        yield return Frames(2);
    }

    /// <summary>Opens the foldouts above an element and scrolls it into view.</summary>
    static IEnumerator Open(VisualElement e)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is Foldout f && !f.value) f.value = true;
        yield return Frames(2);
        yield return Reveal(e);
    }

    static bool Inside(Rect inner, Rect outer) =>
        inner.xMin >= outer.xMin - 1 && inner.yMin >= outer.yMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMax <= outer.yMax + 1;

    static Rect RectOf(JToken wb) => wb is JArray a && a.Count == 4 ? new Rect((float)a[0], (float)a[1], (float)a[2], (float)a[3]) : Rect.zero;

    /// <summary>ui.query: the element named <paramref name="inner"/> inside the first element named <paramref name="outer"/>
    /// (by their bounds), as ui.query describes it; null when none.</summary>
    static IEnumerator QueryInside(string outer, string inner, JObject[] into)
    {
        into[0] = null;
        yield return Call(new { cmd = "ui.query", name = outer });
        var o = (last?["elements"] as JArray)?.FirstOrDefault() as JObject;
        if (o == null) yield break;
        var ob = RectOf(o["worldBound"]);
        yield return Call(new { cmd = "ui.query", name = inner, all = true });
        foreach (var e in (last?["elements"] as JArray ?? new JArray()).OfType<JObject>())
            if (e.Value<bool?>("visible") == true && Inside(RectOf(e["worldBound"]), ob)) { into[0] = e; yield break; }
    }

    // ---------------------------------------------------------------- FE6

    static IEnumerator FE6()
    {
        yield return AddUiChara();
        if (uiChara == null) yield break;
        Ui.Ops.Select(new[] { uiChara });
        yield return Frames(2);
        if (!WetUiModule.PanelShown(Ui)) yield return OkCall(new { cmd = "ui.action", action = ActionIds.WetPanel }, "ui.action wet.panel");
        // the tall left region: the bottom region of the batch's window shows a few rows only
        Ui.Shell.MovePanel(WetUiModule.PanelId, LayoutRegions.Left);
        Ui.Shell.ShowPanel(WetUiModule.PanelId);
        Ui.Shell.SetSize(Ui.Shell.Regions[LayoutRegions.Left], 420f);
        yield return Frames(4);
        var wp = WetPanel.Current;
        if (!Check("the wet panel is shown for the character", wp != null && wp.panel != null && wp.Node == uiChara, wp?.Node)) yield break;
        var add = wp.Q("wet-add");
        yield return Open(add);
        if (add != null) yield return Input(Pt(add.worldBound.center, "click"));
        yield return Frames(3);
        var stain = Ui.Ops.WetBlock(uiChara)?.CurrentStain;
        if (!Check("«Add stain»: a current stain", stain != null, TopLabel)) yield break;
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

        // positive control: the drag released without Esc changes the value, one entry, the field shows it
        float v0 = Doc();
        int u0 = Undos;
        Raw(EventType.MouseDown, at);
        for (int i = 1; i <= 3; i++) { Raw(EventType.MouseDrag, at + new Vector2(i * 9, 0), new Vector2(9, 0)); yield return Frames(1); }
        Raw(EventType.MouseUp, at + new Vector2(27, 0));
        yield return Frames(4);
        float v1 = Doc();
        yield return QueryInside("wet-field-" + path, "field", shown);
        double f1 = shown[0]?.Value<double?>("value") ?? double.NaN;
        Check("FE6 control: the drag released without Esc changes the value, one entry, the field shows it",
            Mathf.Abs(v1 - v0) > 1e-3f && Undos == u0 + 1 && Math.Abs(f1 - v1) < 1e-3, v0 + " -> " + v1 + ", entries " + (Undos - u0) + " \"" + TopLabel + "\", field " + f1);
        while (Undos > u0) { Ui.Session.Commands.Undo(); Ui.Runtime?.ApplyNow(); }
        yield return Frames(4);
        Check("FE6 control: undo brings the value back", Mathf.Abs(Doc() - v0) < 1e-6f, Doc() + " / " + v0);

        // Esc during the drag
        v0 = Doc();
        u0 = Undos;
        bool dirty0 = Dirty;
        Raw(EventType.MouseDown, at);
        for (int i = 1; i <= 3; i++) { Raw(EventType.MouseDrag, at + new Vector2(i * 9, 0), new Vector2(9, 0)); yield return Frames(1); }
        double dragged = ns.Value;
        Check("FE6: the drag runs and moves the row's value", ns.Dragging && Capturing() != null && Math.Abs(dragged - v0) > 1e-3, ns.Dragging + ", " + Name(Capturing()) + ", " + v0 + " -> " + dragged);
        EscNow();
        Check("FE6 Esc: no pointer held, no drag, no open edit", Capturing() == null && !ns.Dragging && (Ui.ActiveEdit == null || !Ui.ActiveEdit.IsOpen), Name(Capturing()) + ", dragging " + ns.Dragging);
        Check("FE6 Esc: the document's value, no entry, the scene as clean as before", Mathf.Abs(Doc() - v0) < 1e-6f && Undos == u0 && Dirty == dirty0,
            Doc() + " / " + v0 + ", entries " + (Undos - u0) + ", dirty " + Dirty + " / " + dirty0);
        yield return Frames(3);
        yield return QueryInside("wet-field-" + path, "field", shown);
        double fe = shown[0]?.Value<double?>("value") ?? double.NaN;
        Check("FE6 Esc: the row shows the document's value again (ui.query)", Math.Abs(fe - v0) < 1e-3 && Math.Abs(ns.Value - v0) < 1e-3,
            "field " + fe + ", row " + ns.Value + ", document " + v0 + ", dragged " + dragged);
        Raw(EventType.MouseDrag, at + new Vector2(40, 0), new Vector2(13, 0));
        Raw(EventType.MouseDrag, at + new Vector2(50, 0), new Vector2(10, 0));
        yield return Frames(1);
        Raw(EventType.MouseUp, at + new Vector2(50, 0));
        yield return Frames(3);
        Check("FE6: the moves and the release after Esc do nothing", Mathf.Abs(Doc() - v0) < 1e-6f && Undos == u0 && !ns.Dragging, Doc() + ", entries " + (Undos - u0));

        if (WetUiModule.PanelShown(Ui)) yield return OkCall(new { cmd = "ui.action", action = ActionIds.WetPanel }, "the wet panel closed");
        Ui.Shell.ResetLayout();
        yield return RemoveUiChara();
        yield return Frames(3);
    }

    // ---------------------------------------------------------------- FE7

    static void DropPopups()
    {
        Panel.visualTree.Q("ref-blocker")?.RemoveFromHierarchy();
        Panel.visualTree.Q("ref-popup")?.RemoveFromHierarchy();
    }

    static IEnumerator FE7()
    {
        Ui.Ops.Select(Array.Empty<string>());
        Ui.Shell.ShowPanel("scene");
        yield return Frames(4);
        var root = Ui.Shell.PanelRoot("scene");
        var row = root?.Q<FieldRow>("field-effects.colorGrading.lut");
        if (row == null || !(row.Control is RefPicker))
            row = root?.Query<FieldRow>().Where(r => r.Control is RefPicker && r.resolvedStyle.display != DisplayStyle.None).First();
        if (!Check("a reference picker row of the scene panel", row != null && row.Control is RefPicker, row?.name)) yield break;
        var rp = (RefPicker)row.Control;
        yield return Open(rp.Button);
        string Doc() => FieldAccessor.TryGet(Ui.Model, row.Targets.FirstOrDefault(), row.Path, out var v, out _) ? v as string ?? InspectorValues.Text(v) : "<none>";
        Info("the picker: " + row.name + ", value " + Doc() + ", " + (rp.Choices?.Invoke()?.Count ?? 0) + " rows");
        var popup = new Func<VisualElement>(() => Panel.visualTree.Q("ref-popup"));
        var bt = new JObject[1];
        IEnumerator ButtonText() { yield return Call(new { cmd = "ui.query", name = "ref", all = true }); bt[0] = (last?["elements"] as JArray ?? new JArray()).OfType<JObject>().FirstOrDefault(e => Inside(RectOf(e["worldBound"]), rp.Button.worldBound) && Inside(rp.Button.worldBound, RectOf(e["worldBound"]))); }
        IEnumerator OpenPopup()
        {
            yield return Input(Pt(rp.Button.worldBound.center, "click"));
            yield return Frames(4);
        }
        bool SearchFocused() { var f = FocusedNow; var s = popup()?.Q<TextField>("ref-search"); return f != null && s != null && (f == s || s.Contains(f)); }

        // Esc with the search field focused
        string d0 = Doc();
        int u0 = Undos;
        bool dirty0 = Dirty;
        yield return ButtonText();
        string text0 = bt[0]?.Value<string>("text");
        yield return OpenPopup();
        if (!Check("FE7: the popup opens with the search field focused", popup() != null && SearchFocused(), Name(FocusedNow))) { DropPopups(); yield break; }
        yield return Key("Escape");
        yield return Frames(2);
        yield return Call(new { cmd = "ui.query", name = "ref-popup" });
        int open = last?.Value<int?>("count") ?? -1;
        yield return Call(new { cmd = "ui.state" });
        string focus = (string)last?["focus"];
        Check("FE7 Esc in the search field: the popup closed (ui.query), the focus back on the picker's button (ui.state)", open == 0 && popup() == null && FocusedNow == rp.Button,
            "popups " + open + ", focus " + focus + " / " + Name(FocusedNow) + ", log " + Log());
        yield return ButtonText();
        Check("FE7 Esc: the document's value, the button shows it, no entry, the scene as clean as before", Doc() == d0 && bt[0]?.Value<string>("text") == text0 && Undos == u0 && Dirty == dirty0,
            Doc() + " / " + d0 + ", text " + bt[0]?.Value<string>("text") + " / " + text0 + ", entries " + (Undos - u0));
        DropPopups();

        // Down / Up highlight, Enter picks
        var choices = rp.Choices?.Invoke() ?? Array.Empty<(string value, string label)>();
        int target = -1;
        // a row with a value (the «None» row's value is null)
        for (int i = 0; i < choices.Count && i < 6; i++) if (!string.IsNullOrEmpty(choices[i].value) && choices[i].value != d0) { target = i; break; }
        if (!Check("FE7: a row other than the current one among the first six", target >= 0 && target + 1 < choices.Count, choices.Count + " rows")) yield break;
        yield return OpenPopup();
        var list = popup()?.Q<ListView>("ref-list");
        for (int i = 0; i <= target + 1; i++) yield return Key("DownArrow");
        yield return Key("UpArrow");
        yield return Frames(2);
        Check("FE7: Down x" + (target + 2) + " and Up in the search field highlight row " + target + ", the popup stays, nothing picked",
            popup() != null && list != null && list.selectedIndex == target && SearchFocused() && Doc() == d0 && Undos == u0,
            "selected " + list?.selectedIndex + ", focus " + Name(FocusedNow) + ", value " + Doc() + ", entries " + (Undos - u0));
        yield return Key("Return");
        yield return Frames(3);
        Check("FE7: Enter picks the highlighted row: one entry, the popup closed, the focus on the button",
            Doc() == choices[target].value && Undos == u0 + 1 && popup() == null && FocusedNow == rp.Button,
            Doc() + " / " + choices[target].value + ", entries " + (Undos - u0) + " \"" + TopLabel + "\", focus " + Name(FocusedNow));
        DropPopups();
        while (Undos > u0) { Ui.Session.Commands.Undo(); Ui.Runtime?.ApplyNow(); }
        yield return Frames(3);
        Check("FE7: undo brings the value back", Doc() == d0, Doc());
        // Enter on the «None» row (its value is null) picks it as well: the document reads null
        int none = -1;
        for (int i = 0; i < choices.Count && i < 6; i++) if (string.IsNullOrEmpty(choices[i].value)) { none = i; break; }
        if (none >= 0 && !string.IsNullOrEmpty(d0))
        {
            yield return OpenPopup();
            for (int i = 0; i <= none; i++) yield return Key("DownArrow");
            yield return Key("Return");
            yield return Frames(3);
            bool isNull = FieldAccessor.TryGet(Ui.Model, row.Targets.FirstOrDefault(), row.Path, out var nv, out _) && nv == null;
            Check("FE7: Enter on the «None» row picks it: the document reads null, one entry, the popup closed", isNull && Undos == u0 + 1 && popup() == null,
                Doc() + ", entries " + (Undos - u0));
            DropPopups();
            while (Undos > u0) { Ui.Session.Commands.Undo(); Ui.Runtime?.ApplyNow(); }
            yield return Frames(3);
            Check("FE7: undo brings the value back after the «None» pick", Doc() == d0, Doc());
        }
        else Info("FE7: no «None» row among the first six, or the value is none already");
        rp.Button.Blur();
        yield return Frames(2);
    }

    // ---------------------------------------------------------------- FE8

    static IEnumerator FE8()
    {
        yield return Call(new { cmd = "item.add", no = 399 });
        Check("item.add 399", LastOk, Short(lastText));
        string item = (string)last?["key"] ?? (string)last?["added"]?[0]?["key"];
        yield return OkCall(new { cmd = "select", keys = new[] { item } }, "select the item");
        if (TimelinePanel.Current == null || TimelinePanel.Current.panel == null)
            yield return OkCall(new { cmd = "ui.action", action = ActionIds.TimelinePanel }, "the Timeline panel");
        yield return Frames(4);
        yield return OkCall(new { cmd = "timeline.track.add", type = "pos", key = item }, "a position track");
        yield return Frames(3);
        // the batch window is small (640 x 480): the panel shown in its region, the region open with a real height, then a setup
        // wait of up to 5 s for the ruler's layout; the ruler is the shown panel's own
        string Diag()
        {
            var pn = TimelinePanel.Current;
            string rn = Ui.Shell.RegionOf(TimelineUiModule.PanelId);
            var rg = rn != null ? Ui.Shell.Regions[rn] : null;
            return "ruler " + pn?.Q("timeline-ruler")?.worldBound + ", rulers in the tree " + Panel.visualTree.Query(name: "timeline-ruler").ToList().Count
                + ", panel " + pn?.worldBound + " attached " + (pn?.panel != null) + " display " + pn?.resolvedStyle.display
                + ", region " + rn + " collapsed " + rg?.Collapsed + " active " + rg?.Active + " size " + (rg != null ? Ui.Shell.SizeOf(rg).ToString("0") : "-")
                + ", screen " + Screen.width + "x" + Screen.height;
        }
        Info("FE8 before showing: " + Diag());
        Ui.Shell.ShowPanel(TimelineUiModule.PanelId);
        string region = Ui.Shell.RegionOf(TimelineUiModule.PanelId);
        if (region != null) Ui.Shell.SetSize(Ui.Shell.Regions[region], 220f);
        yield return Frames(3);
        var laid = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => TimelinePanel.Current?.Q("timeline-ruler")?.worldBound.width > 100, 5, laid);
        var panel = TimelinePanel.Current;
        var ruler = panel?.Q("timeline-ruler");
        if (!Check("the panel and its ruler (the panel shown, its region 220 px, then a setup wait of up to 5 s for its layout)", panel != null && ruler != null && ruler.worldBound.width > 100, Diag())) yield break;
        var st = new double[1];
        IEnumerator Status() { yield return Call(new { cmd = "timeline.status" }); st[0] = last?.Value<double?>("time") ?? double.NaN; }
        Vector2 X(double t) => new Vector2(ruler.worldBound.x + panel.X(t), ruler.worldBound.center.y);
        double tol = 2.0 / panel.Pps;
        var tf = new JObject[1];
        IEnumerator FieldTime() { yield return Call(new { cmd = "ui.query", name = "timeline-time" }); tf[0] = (last?["elements"] as JArray)?.FirstOrDefault() as JObject; }
        double Parsed() => TimelineText.TryParseTime(tf[0]?.Value<string>("value") ?? "", out double s) ? s : double.NaN;

        // positive control: a scrub released without Esc moves the play head
        yield return OkCall(new { cmd = "timeline.seek", t = 1 }, "seek to 1 s");
        yield return Frames(2);
        int u0 = Undos;
        yield return Input(Pt(X(2), "down"), Pt(X(3), "move"), Pt(X(3), "up"));
        yield return Frames(2);
        yield return FieldTime();
        yield return Status();
        double tc = st[0];
        Check("FE8 control: a scrub to 3 s released without Esc moves the play head there (no entry), the time field shows it",
            Math.Abs(tc - 3) <= tol && Undos == u0 && Math.Abs(Parsed() - tc) < 0.01, tc + " s, field " + tf[0]?.Value<string>("value") + ", entries " + (Undos - u0));

        // Esc during the scrub
        yield return OkCall(new { cmd = "timeline.seek", t = 1 }, "seek to 1 s");
        yield return Frames(2);
        yield return Status();
        double t0 = st[0];
        u0 = Undos;
        bool dirty0 = Dirty;
        yield return Input(Pt(X(2), "down"), Pt(X(3), "move"));
        yield return Status();
        double during = st[0];
        Check("FE8: the scrub runs (the ruler holds the pointer, the play head at 3 s)", Capturing() == ruler && Math.Abs(during - 3) <= tol, Name(Capturing()) + ", " + during + " s");
        yield return Key("Escape");
        yield return Frames(2);
        yield return FieldTime();
        yield return Status();
        double te = st[0];
        Check("FE8 Esc: the play head back at the press's time, the field shows it (ui.query), no pointer held, no entry, the scene as clean as before",
            Math.Abs(te - t0) < 1e-6 && Math.Abs(Parsed() - t0) < 0.01 && Capturing() == null && Undos == u0 && Dirty == dirty0,
            te + " / " + t0 + " s, field " + tf[0]?.Value<string>("value") + ", " + Name(Capturing()) + ", entries " + (Undos - u0) + ", dirty " + Dirty + " / " + dirty0);
        yield return Input(Pt(X(4), "move"), Pt(X(4.5), "move"), Pt(X(4.5), "up"));
        yield return Frames(2);
        yield return Status();
        Check("FE8: the moves and the release after Esc do nothing", Math.Abs(st[0] - t0) < 1e-6 && Undos == u0, st[0] + " s");

        if (TimelinePanel.Current != null && TimelinePanel.Current.panel != null)
            yield return OkCall(new { cmd = "ui.action", action = ActionIds.TimelinePanel }, "the Timeline panel closed");
        yield return OkCall(new { cmd = "timeline.seek", t = 0 }, "seek to 0");
        yield return OkCall(new { cmd = "select", keys = new[] { charaA } }, "select the character");
        yield return Frames(2);
    }

    // ---------------------------------------------------------------- FE9 (opt-in)

    // The 10-minute session's Maker lists (Tools/maker_session.py FACE_BODY): member under appearance., node, page, section.
    static readonly (string member, string node, string page, string section)[] Fe9Lists =
    {
        ("chara.face.detail.item", "face", "head", "face.head.detail"),
        ("chara.face.eyebrow.item", "face", "eyebrow", "face.eyebrow.type"),
        ("chara.face.eyes.left.iris.item", "face", "eyes", "face.eyes.iris"),
        ("chara.face.eyes.left.pupil.item", "face", "eyes", "face.eyes.pupil"),
        ("chara.face.eyes.highlight.item", "face", "eyes", "face.eyes.highlight"),
        ("chara.face.eyelashes.item", "face", "eyelashes", "face.eyelashes.type"),
        ("chara.face.makeup.eyeshadow.item", "face", "makeup", "face.makeup.eyeshadow"),
        ("chara.face.makeup.cheek.item", "face", "makeup", "face.makeup.cheek"),
        ("chara.face.makeup.lip.item", "face", "makeup", "face.makeup.lip"),
        ("chara.face.mole.item", "face", "mole", "face.mole.type"),
        ("chara.body.skin.item", "body", "skin", "body.skin.type"),
    };

    static IEnumerator FE9()
    {
        var args = TestArgs.Get();
        int oi = Array.IndexOf(args, "-only");
        if (oi < 0 || oi + 1 >= args.Length || !args[oi + 1].Split('+', ',').Contains("FE9")) { Info("FE9 is opt-in (-only FE9)"); yield break; }
        int ni = Array.IndexOf(args, "-fe9n");
        int n = ni >= 0 && ni + 1 < args.Length && int.TryParse(args[ni + 1], out int nn) ? nn : 300;
        yield return AddUiChara();
        if (uiChara == null) yield break;
        yield return OpenTab(CharaEditTab.TabId, uiChara);
        var rng = new System.Random(5201);
        var root = Host.Root.worldBound;
        // per phase of the session's search (hover: the row's reference typed; clear: "" after the edit): found, on the field,
        // misses inside / outside the scroller's viewport, clicks on the field that took the focus / did not
        var st = new Dictionary<string, int[]>(StringComparer.Ordinal) { ["hover"] = new int[7], ["clear"] = new int[7] };
        var hit = new Dictionary<string, int>(StringComparer.Ordinal);
        var examples = new List<string>();
        int edits = 0, editFails = 0, views = 0, expands = 0;

        // one search as Tools/maker_session.py's type_search does it: the point, a click, ui.state's focus, the text typed
        IEnumerator SearchAs(string member, string text, string phase)
        {
            var t = st[phase];
            yield return Call(new { cmd = "ui.query", name = "field-appearance." + member });
            var lo = (last?["elements"] as JArray)?.OfType<JObject>().FirstOrDefault(e => e.Value<bool?>("visible") == true);
            if (lo == null) yield break;
            var lb = RectOf(lo["worldBound"]);
            yield return Call(new { cmd = "ui.query", name = "partlist-search", all = true });
            var so = (last?["elements"] as JArray ?? new JArray()).OfType<JObject>().FirstOrDefault(e => e.Value<bool?>("visible") == true && Inside(RectOf(e["worldBound"]), lb));
            if (so == null) yield break;
            if ((so.Value<string>("value") ?? "") == text) yield break;   // the session types nothing then
            var b = RectOf(so["worldBound"]);
            float x0 = Mathf.Max(b.xMin, root.xMin), y0 = Mathf.Max(b.yMin, root.yMin), x1 = Mathf.Min(b.xMax, root.xMax), y1 = Mathf.Min(b.yMax, root.yMax);
            if (x1 - x0 < 4 || y1 - y0 < 4) yield break;
            t[0]++;
            var c = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
            var listEl = Panel.visualTree.Q("field-appearance." + member);
            var search = listEl?.Q<TextField>("partlist-search");
            ScrollView sv = null;
            for (var x = listEl?.hierarchy.parent; x != null && sv == null; x = x.hierarchy.parent) sv = x as ScrollView;
            var view = sv != null ? sv.contentViewport.worldBound : root;
            bool inView = view.Contains(c);
            var p = Panel.Pick(c) as VisualElement;
            bool onSearch = p != null && search != null && (p == search || search.Contains(p));
            if (onSearch) t[1]++;
            else
            {
                if (inView) t[2]++; else t[3]++;
                string nm = phase + ": " + Name(p);
                hit[nm] = hit.TryGetValue(nm, out int k) ? k + 1 : 1;
                if (examples.Count < 8) examples.Add(phase + " " + member + " search " + b + " point " + c + " picked " + Name(p) + ", viewport " + view + (inView ? " (inside)" : " (outside)"));
            }
            if (onSearch && !inView) t[6]++;
            yield return Input(Pt(c, "down"), Pt(c, "up"));
            yield return Frames(1);
            yield return Call(new { cmd = "ui.state" });
            string fk = (string)last?["focusKind"], fn = (string)last?["focus"];
            if (onSearch) { if (fk == "TextField") t[4]++; else { t[5]++; if (examples.Count < 8) examples.Add(phase + " " + member + ": a click on the field left the focus on " + fn); } }
            if (fk == "TextField")
            {
                var keys = new List<JObject>();
                if (!string.IsNullOrEmpty(so.Value<string>("value"))) { keys.Add(new JObject { ["type"] = "key", ["key"] = "A", ["mods"] = new JArray("ctrl") }); keys.Add(new JObject { ["type"] = "key", ["key"] = "Delete" }); }
                if (!string.IsNullOrEmpty(text)) keys.Add(new JObject { ["type"] = "text", ["text"] = text });
                if (keys.Count > 0) yield return Input(keys.ToArray());
                yield return Frames(12);   // the search waits 120 ms
            }
            else
            {
                if ((bool?)last?["menuOpen"] == true || !onSearch) { yield return Key("Escape"); yield return Frames(1); }
            }
        }

        for (int i = 0; i < n; i++)
        {
            var s = Fe9Lists[rng.Next(Fe9Lists.Length)];
            if (Ui.Selection.Primary != uiChara || Ui.Selection.Count != 1) Ui.Ops.Select(new[] { uiChara });
            // the inspector scrolled by an earlier step: a wheel run over its middle half of the times (the session wheels lists)
            var vp = Panel.visualTree.Q<InspectorPanel>()?.worldBound ?? root;
            if (rng.Next(2) == 0)
            {
                float d = (rng.Next(2) == 0 ? 1 : -1) * (40 + rng.Next(400));
                yield return Input(new JObject { ["type"] = "wheel", ["x"] = vp.center.x, ["y"] = vp.center.y, ["delta"] = d });
            }
            yield return Call(new { cmd = "ui.action", action = "edit.show", args = new { node = s.node, page = s.page, section = s.section } });
            yield return Frames(3);
            var pl = Panel.visualTree.Q("field-appearance." + s.member) as PartList;
            // a list view (the session's view_list) a quarter of the times: expand, 20 wheels over the grid, collapse
            if (pl != null && rng.Next(4) == 0)
            {
                views++;
                var ex = pl.Q<Button>("partlist-expand");
                bool canExpand = ex != null && Panel.Pick(ex.worldBound.center) == ex;
                if (canExpand) { expands++; yield return Input(Pt(ex.worldBound.center, "click")); yield return Frames(2); }
                var g = pl.Grid.worldBound;
                var wheels = Enumerable.Range(0, 20).Select(_ => new JObject { ["type"] = "wheel", ["x"] = g.center.x, ["y"] = Mathf.Clamp(g.center.y, root.yMin + 5, root.yMax - 5), ["delta"] = 120 }).ToArray();
                yield return Input(wheels);
                yield return Frames(2);
                ex = pl.Q<Button>("partlist-expand");
                if (canExpand && pl.Expanded && ex != null && Panel.Pick(ex.worldBound.center) == ex) { yield return Input(Pt(ex.worldBound.center, "click")); yield return Frames(2); }
                else if (pl.Expanded) pl.SetExpanded(false);
            }
            // the hover's search with a row's reference, the edit, the search cleared after it (the session's order)
            var rows = pl?.AllItems.Where(it => !it.NotListed && it.Row != null && it.Ref != pl.CurrentRef).ToList();
            string pick = rows != null && rows.Count > 0 ? rows[rng.Next(rows.Count)].Ref : null;
            bool hover = rng.Next(2) == 0;
            if (hover && pick != null) yield return SearchAs(s.member, pick, "hover");
            if (pick != null && rng.Next(2) == 0)
            {
                edits++;
                yield return Call(new { cmd = "chara.edit.item", key = uiChara, path = s.member, @ref = pick }, 120);
                if (!LastOk) editFails++;
            }
            if (hover && pick != null) yield return SearchAs(s.member, "", "clear");
            FocusedNow?.Blur();
            yield return Frames(1);
        }
        foreach (var kv in st)
            Info($"FE9 {kv.Key}: {kv.Value[0]} search points; on the field {kv.Value[1]}; misses inside the scroller's viewport {kv.Value[2]}, outside {kv.Value[3]}; clicks on the field that took the focus {kv.Value[4]}, that did not {kv.Value[5]}");
        Info($"FE9: {n} shows, {views} list views ({expands} expanded), {edits} edits ({editFails} refused); picked instead of the field: {string.Join(", ", hit.Select(kv => kv.Key + " x" + kv.Value))}");
        foreach (var e in examples) Info("FE9 example: " + e);
        int found = st.Values.Sum(t => t[0]), missInside = st.Values.Sum(t => t[2]), onField = st.Values.Sum(t => t[1]), focused = st.Values.Sum(t => t[4]), notFocused = st.Values.Sum(t => t[5]);
        Check("FE9: the session's point lies in the search field whenever it lies in the viewport of the list's scroller", missInside == 0 && found > 0, missInside + " misses inside, " + found + " points");
        Check("FE9: a click on the search field takes the focus", notFocused == 0 && focused == onField && onField > 0, focused + " of " + onField);
        Check("FE9: no point outside the scroller's viewport picked the search field", st.Values.Sum(t => t[6]) == 0, st.Values.Sum(t => t[6]).ToString());
        yield return RemoveUiChara();
    }
}
