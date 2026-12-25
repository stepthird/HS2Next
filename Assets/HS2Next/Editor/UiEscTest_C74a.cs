// UiEscTest.play, the owner's hand checks 2 and 3 of the code review of 2026-11-14 turned into rows (Phase 7.4a package C): a part
// file of UiEscTest. Each group starts from a new scene with the female SFW target added through the UI path (ui.action add.female),
// opens the Edit tab's Accessories page and drives it with ui.input only; judged by element state, the focus, the document and
// the history.
//   HC2  the «＋» row of the slot list opens the add panel; Esc pressed without any other click closes it (the panel took the keys,
//        review fix P067#7): no entry, the selection kept, the focus out of the panel.
//   HC3  an accessory's transform field: typed values that the row rounds, clamps or wraps (rotation 400, position -150 and 12.35)
//        confirmed with Enter: one entry each, and the field that kept the focus shows the stored value (review fix P068#3), also
//        as ui.query reads the focused field.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiEscTest
{
    static void AddC74aGroups(List<(string id, string title, Func<IEnumerator> run)> groups)
    {
        groups.Add(("HC2", "the accessory «＋» row's add panel: Esc without a click closes it", HC2));
        groups.Add(("HC3", "an accessory transform field: a rounded, clamped or wrapped typed value shows as stored after Enter", HC3));
        groups.Add(("FE6b", "a wet number row whose drag's edit another edit cancels while the pointer holds it (UiEscTest_C74aWet.cs)", FE6b));
    }

    /// <summary>True when the panel point lies inside the viewport of every scroll view above the element (ui.query's visible
    /// ignores the clipping of a scroll view, lead finding F2).</summary>
    static bool HcInViewport(VisualElement e, Vector2 p)
    {
        for (var x = e?.hierarchy.parent; x != null; x = x.hierarchy.parent)
            if (x is ScrollView sv && !sv.contentViewport.worldBound.Contains(p)) return false;
        return e != null;
    }

    static bool HcWithin(VisualElement e, VisualElement ancestor)
    {
        for (var x = e; x != null; x = x.hierarchy.parent) if (x == ancestor) return true;
        return false;
    }

    /// <summary>A new scene with BR-Chan added through the UI (ui.action add.female {path}), built and selected; null on failure.</summary>
    static IEnumerator HcScene(string[] id)
    {
        id[0] = null;
        var args = TestArgs.Get();
        int ti = Array.IndexOf(args, "-targets");
        var targets = TestTargets.Load(ti >= 0 && ti + 1 < args.Length ? args[ti + 1] : null);
        yield return Call(new { cmd = "ui.action", action = "file.new", args = new { force = true } });
        if (!Check("ui.action file.new {force}", LastOk, Short(lastText))) yield break;
        yield return Call(new { cmd = "ui.action", action = "add.female", args = new { path = TestTargets.Abs(targets.visual.female) } }, 180);
        string a = (string)last?["result"];
        if (!Check("ui.action add.female {path}: a new character", LastOk && !string.IsNullOrEmpty(a), Short(lastText))) yield break;
        var ok = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => Real(a)?.State == RealizationState.Built, 180, ok);
        if (!Check("the character is built", ok[0])) yield break;
        yield return OkCall(new { cmd = "select", keys = new[] { a } }, "select the character");
        yield return Frames(3);
        id[0] = a;
    }

    /// <summary>The Edit tab on the Accessories page through ui.action edit.show; null when it is not shown.</summary>
    static IEnumerator HcAccessoriesPage(CharaEditTab[] tab)
    {
        tab[0] = null;
        string page = InspectorSchemas.CharaEditPagesOf("accessories").FirstOrDefault();
        yield return Call(new { cmd = "ui.action", action = "edit.show", args = new { node = "accessories", page } });
        Check("ui.action edit.show {accessories}", LastOk, Short(lastText));
        yield return Frames(4);
        var t = Panel.visualTree.Q<CharaEditTab>();
        if (Check("the Edit tab shows the Accessories page", t != null && t.panel != null && t.CurrentNode == "accessories", t?.CurrentNode)) tab[0] = t;
    }

    /// <summary>ui.query's first element is visible (false when the query found none: an element gone from the panel is not shown).</summary>
    static bool HcVisible(JObject reply) => ((reply?["elements"] as JArray)?.FirstOrDefault() as JObject)?.Value<bool?>("visible") == true;

    static JObject HcClick(Vector2 p) => new JObject { ["type"] = "pointer", ["x"] = p.x, ["y"] = p.y, ["phase"] = "click", ["button"] = 0 };

    // ---------------------------------------------------------------- HC2

    static IEnumerator HC2()
    {
        var id = new string[1];
        yield return HcScene(id);
        if (id[0] == null) yield break;
        var tabs = new CharaEditTab[1];
        yield return HcAccessoriesPage(tabs);
        var tab = tabs[0];
        if (tab == null) yield break;
        var add = tab.AccessorySlots?.AddRow;
        var addPanel = tab.AccessoryAddPanel;
        if (!Check("the slot list has its «＋» row and the add panel exists, closed", add != null && addPanel != null && addPanel.style.display == DisplayStyle.None)) yield break;
        yield return Reveal(add);
        Vector2 at = add.worldBound.center;
        var picked = Panel.Pick(at) as VisualElement;
        if (!Check("the «＋» row is under the pointer, inside its scroll view", HcWithin(picked, add) && HcInViewport(add, at), Name(picked) + " at " + at)) yield break;
        var table0 = StudioOps.AccessorySlotsOf(Ui.Model.Find(id[0]));
        int slots0 = table0?.FreeSlots().Count() ?? -1;
        int u0 = Undos;
        var sel0 = Ui.Selection.Ids.ToList();
        yield return Input(HcClick(at));
        yield return Frames(4);
        bool open = addPanel.style.display == DisplayStyle.Flex;
        yield return Call(new { cmd = "ui.query", name = "acc-add-panel" });
        bool shown = HcVisible(last);
        if (!Check("a click on «＋» opens the add panel (display flex, ui.query visible)", open && shown, "display " + addPanel.style.display + ", " + Short(lastText))) yield break;
        var f1 = FocusedNow;
        Check("the add panel holds the keys a few frames after it opened (the panel or an element inside it focused)", HcWithin(f1, addPanel), Name(f1));
        yield return Key("Escape");
        yield return Frames(2);
        var f2 = FocusedNow;
        yield return Call(new { cmd = "ui.query", name = "acc-add-panel" });
        bool shownAfter = HcVisible(last);
        Check("Esc without a click closes the add panel (display none, ui.query not visible)", addPanel.style.display == DisplayStyle.None && !shownAfter, "display " + addPanel.style.display + ", " + Short(lastText));
        Check("Esc: no entry, the selection kept, no slot taken", Undos == u0 && Ui.Selection.Ids.SequenceEqual(sel0) && (StudioOps.AccessorySlotsOf(Ui.Model.Find(id[0]))?.FreeSlots().Count() ?? -1) == slots0,
            "entries " + (Undos - u0) + ", selection " + string.Join(",", Ui.Selection.Ids) + ", free slots " + slots0);
        Check("Esc: the focus is no longer inside the closed panel", !HcWithin(f2, addPanel), Name(f2));
        // the same once more: the second opening takes the keys again
        yield return Input(HcClick(at));
        yield return Frames(4);
        bool open2 = addPanel.style.display == DisplayStyle.Flex;
        yield return Key("Escape");
        yield return Frames(2);
        Check("a second «＋» click opens it, a second Esc closes it", open2 && addPanel.style.display == DisplayStyle.None && Undos == u0, "opened " + open2 + ", display " + addPanel.style.display);
    }

    // ---------------------------------------------------------------- HC3

    static IEnumerator HC3()
    {
        var id = new string[1];
        yield return HcScene(id);
        if (id[0] == null) yield break;
        var tabs = new CharaEditTab[1];
        yield return HcAccessoriesPage(tabs);
        var tab = tabs[0];
        if (tab == null) yield break;
        string a = id[0];
        var r = Real(a);
        string acc = null;
        foreach (var slot in r.Context.Accessories)
        {
            if (slot == null || !slot.Object) continue;
            string aid = r.AccessoryIdOf(slot);
            if (aid != null) { acc = aid; break; }
        }
        if (!Check("BR-Chan wears an accessory", acc != null)) yield break;
        tab.SelectAccessory(acc);
        yield return Frames(3);
        var fold = tab.Query<Foldout>("edit-section-" + InspectorSchemas.AccessorySectionId(tab.AccessoryShownSlot, "adjust")).ToList().FirstOrDefault();
        if (fold != null) fold.value = true;
        yield return Frames(3);
        var cases = new (string member, int axis, string typed)[] { ("rotation", 0, "400"), ("position", 1, "-150"), ("position", 2, "12.35") };
        foreach (var (member, axis, typed) in cases)
        {
            string path = InspectorSchemas.AccessoryEditPath(acc, "moves[0]." + member);
            var row = tab.Query<MakerVectorRow>().ToList().FirstOrDefault(x => x.Path == path);
            string what = member + " " + "xyz"[axis] + " typed " + typed;
            if (!Check(what + ": the transform row is shown", row != null && row.panel != null, path)) continue;
            var field = row.Field(axis);
            yield return Reveal(field);
            Vector2 at = field.worldBound.center;
            var picked = Panel.Pick(at) as VisualElement;
            if (!Check(what + ": the field is under the pointer, inside its scroll view", HcWithin(picked, field) && HcInViewport(field, at), Name(picked) + " at " + at)) continue;
            double typedValue = double.Parse(typed, CultureInfo.InvariantCulture);
            double want = MakerVectorRow.TypedValue(row.Spec, typedValue);
            string Stored() { var v = (Vec3)FieldAccessor.Get(Ui.Model, a, path); float c = axis == 0 ? v.X : axis == 1 ? v.Y : v.Z; return ((double)c).ToString(row.Spec.Format ?? "0.###", CultureInfo.InvariantCulture); }
            string wantText = want.ToString(row.Spec.Format ?? "0.###", CultureInfo.InvariantCulture);
            int u0 = Undos;
            yield return Input(HcClick(at));
            yield return Frames(1);
            Check(what + ": the click focused the field", HcWithin(FocusedNow, field), Name(FocusedNow));
            yield return Call(new JObject { ["cmd"] = "ui.input", ["events"] = new JArray(
                new JObject { ["type"] = "key", ["key"] = "A", ["mods"] = new JArray("ctrl") },
                new JObject { ["type"] = "text", ["text"] = typed },
                new JObject { ["type"] = "key", ["key"] = "Return" }), ["frames"] = 1 });
            if (!LastOk) Check(what + ": ui.input", false, Short(lastText));
            yield return Frames(3);
            string stored = Stored();
            Check(what + ": one entry «" + OpLabels.EditAccessory + "», stored " + wantText + " (not the typed text)", Undos == u0 + 1 && TopLabel == OpLabels.EditAccessory && stored == wantText && wantText != typed,
                (Undos - u0) + " / " + TopLabel + ", stored " + stored);
            var focused = FocusedNow;
            Check(what + ": the field kept the focus after Enter", HcWithin(focused, field), Name(focused));
            Check(what + ": the focused field shows the stored value", field.value == stored && field.text == stored, "value '" + field.value + "', text '" + field.text + "', stored " + stored);
            yield return Call(new { cmd = "ui.query", name = "value", all = true });
            var mine = (last?["elements"] as JArray)?.OfType<JObject>().Where(e => (bool?)e["focused"] == true).ToList() ?? new List<JObject>();
            Check(what + ": ui.query: the one focused «value» field reads the stored value", mine.Count == 1 && (string)mine[0]["value"] == stored,
                mine.Count + " focused, value " + (mine.Count > 0 ? (string)mine[0]["value"] : "-"));
            field.Blur();
            yield return Frames(2);
            Ui.Session.Commands.Undo();
            Ui.Runtime?.ApplyNow();
            yield return Frames(2);
        }
    }
}
