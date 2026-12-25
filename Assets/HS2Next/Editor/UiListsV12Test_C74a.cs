// UiListsV12Test.play group HC6 (Phase 7.4a package C): the owner's hand check 6 of the code review of 2026-11-14 turned into a
// row. Three coordinate browsers of one sex list the same sandbox folder (CoordinateBrowser.TestFolders, five synthetic cards):
// the dialog A, a browser B on the overlay whose search hides one card, a browser C taken off the panel; files are deleted to
// the recycle bin from A's right-click menu (the group's deletes are counted in the run's recycle-bin cleanup like K's). Judged by
// the file names each browser shows (in order), the positions its index points to, and its chosen card:
//   - B: a card its search hides goes: B keeps its order and its chosen card at its place, every shown position points to a row
//     (a guard: on the code before the review fix P067#1 another path corrects B before the check, seen 2026-11-24);
//   - B: a card it shows goes (the control: this path resynced before the fix too): the card leaves, the chosen card stays;
//   - C: off the panel during both deletes, put back: no exception, it shows the list without them, its chosen card kept (review fix
//     P067#1, ResyncIfStale on attach: before it, the put-back made the grid bind a stale index past its rows and throw).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.UI;
using HS2Next.UI.Panels;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiListsV12Test
{
    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterC74aGroups()
    {
        if (!Groups.Any(g => g.id == "HC6")) Groups.Add(("HC6", HandCheck6));
    }

    /// <summary>The file names a browser shows, in order, or null when an index position points past its rows.</summary>
    static List<string> HcShown(CoordinateBrowser b)
    {
        if (b?.Index == null) return null;
        var res = new List<string>();
        foreach (int i in b.Index.Indices)
        {
            if (i < 0 || i >= b.Index.Rows.Count) return null;
            res.Add(Path.GetFileNameWithoutExtension(b.Index.Rows[i].FullPath));
        }
        return res;
    }

    /// <summary>The chosen card's file name, as the grid's position reads it through the index, or "none".</summary>
    static string HcChosen(CoordinateBrowser b)
    {
        int pos = b.Grid.SelectedPos;
        if (pos < 0) return "none";
        if (pos >= b.Index.Indices.Count) return "position " + pos + " past the list";
        int i = b.Index.Indices[pos];
        return i >= 0 && i < b.Index.Rows.Count ? Path.GetFileNameWithoutExtension(b.Index.Rows[i].FullPath) : "row " + i + " past the rows";
    }

    static string HcList(List<string> l) => l == null ? "(an index position past the rows)" : "[" + string.Join(", ", l) + "]";

    static CoordinateBrowser HcBrowser(Ctx c, string name)
    {
        var b = new CoordinateBrowser(c.Ui, 1, name);
        b.style.position = Position.Absolute;
        b.style.left = 40;
        b.style.top = 40;
        b.style.width = 520;
        b.style.height = 360;
        c.Ui.Shell.Overlay.Add(b);
        return b;
    }

    /// <summary>Deletes <paramref name="name"/> through the right-click menu of <paramref name="b"/> (the delete sheet's button).</summary>
    static IEnumerator HcDelete(Ctx c, CoordinateBrowser b, string name, bool[] done)
    {
        done[0] = false;
        int pos = b.Grid.PositionOf(e => Path.GetFileNameWithoutExtension(e.FullPath) == name);
        if (pos < 0) yield break;
        var entry = b.Index.Rows[b.Index.Indices[pos]];
        string full = entry.FullPath;
        ListMenus.ShowFile(c.Ui, BrowserFiles.Of(entry, BrowserFileKind.Coordinate, 1), Vector2.one * 100, "coord-context");
        ListMenus.Run("list-delete");
        yield return Frames(4);
        var yes = Q(c, "sheet-button-delete");
        if (yes != null) Click(c, yes);
        yield return Frames(4);
        if (!File.Exists(full)) { recycled.Add(full); done[0] = true; }
    }

    static IEnumerator HandCheck6(Ctx c)
    {
        var ui = c.Ui;
        string hs2 = Sub("coord_hc6_hs2"), own = Sub("coord_hc6_own");
        Directory.CreateDirectory(own);
        var names = new[] { "hc6 a1", "hc6 a2", "hc6 b3", "hc6 a4", "hc6 a5" };
        var t0 = new DateTime(2026, 8, 2, 8, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < names.Length; i++) Touch(Path.Combine(hs2, names[i] + ".png"), t0.AddDays(i));
        int slot = CoordinateBrowser.SlotFor(FileBrowserKind.Coordinate, 1);
        var st = CoordinateBrowser.StateOf(FileBrowserKind.Coordinate, 1);
        string sort0 = st.Sort, q0 = st.Query, ch0 = st.Chosen; bool d0 = st.Descending, f0 = st.FavoritesOnly;
        float y0 = st.ScrollY; int fp0 = st.FirstPos, col0 = st.Columns;
        CoordinateBrowser.TestFolders[slot] = (hs2, own);
        CoordinateBrowser.Invalidate(ui, FileBrowserKind.Coordinate, 1);
        st.Sort = "name"; st.Descending = false; st.Query = ""; st.FavoritesOnly = false; st.ScrollY = 0; st.Chosen = null;
        CoordinateBrowser bB = null, bC = null;
        CoordinateDialog dlg = null;
        var ok = new bool[1];
        try
        {
            // B on the overlay, its search hides b3; C on the overlay with no search
            bB = HcBrowser(c, "hc6-browser-b");
            yield return PlayModeHarness.WaitUntil(() => bB.Ready && bB.Index.Rows.Count == 5, 30, ok);
            c.Check(ok[0], "HC6: browser B lists the 5 sandbox cards (" + bB.Index?.Rows.Count + ")");
            if (!ok[0]) yield break;
            var searchB = bB.Q<TextField>("coord-search");
            if (searchB != null) searchB.value = "hc6 a";
            yield return PlayModeHarness.WaitUntil(() => bB.Index.Indices.Count == 4, 10, ok);
            yield return Frames(2);
            bB.Choose(Path.Combine(hs2, "hc6 a4.png"));
            yield return Frames(2);
            var shownB0 = HcShown(bB);
            c.Check(HcList(shownB0) == "[hc6 a1, hc6 a2, hc6 a4, hc6 a5]" && HcChosen(bB) == "hc6 a4" && bB.Grid.SelectedPos == 2,
                "HC6: B's search hides b3: B shows " + HcList(shownB0) + ", a4 chosen at position " + bB.Grid.SelectedPos);
            bC = HcBrowser(c, "hc6-browser-c");
            yield return PlayModeHarness.WaitUntil(() => bC.Ready && bC.Index.Rows.Count == 5, 30, ok);
            var searchC = bC.Q<TextField>("coord-search");
            if (searchC != null) searchC.value = "";
            yield return PlayModeHarness.WaitUntil(() => bC.Index.Indices.Count == 5, 10, ok);
            bC.Choose(Path.Combine(hs2, "hc6 a2.png"));
            yield return Frames(2);
            c.Check(HcList(HcShown(bC)) == "[hc6 a1, hc6 a2, hc6 a4, hc6 a5, hc6 b3]" && HcChosen(bC) == "hc6 a2",
                "HC6: browser C shows all five, a2 chosen (" + HcList(HcShown(bC)) + ", " + HcChosen(bC) + ")");
            bC.RemoveFromHierarchy();
            yield return Frames(2);
            // A: the dialog, with no search
            dlg = CoordinateDialog.Open(ui, 1, (f, m) => HS2Next.Scenes.Runtime.OpResult.NothingToDo());
            yield return PlayModeHarness.WaitUntil(() => dlg?.Browser != null && dlg.Browser.Ready && dlg.Browser.Index.Rows.Count == 5, 30, ok);
            var bA = dlg?.Browser;
            var searchA = bA?.Q<TextField>("coord-search");
            if (searchA != null) searchA.value = "";
            yield return PlayModeHarness.WaitUntil(() => bA != null && bA.Index.Indices.Count == 5, 10, ok);
            yield return Frames(3);
            c.Check(ok[0] && ui.Dialogs.IsModalOpen, "HC6: the coordinate dialog A shows all five (" + HcList(HcShown(bA)) + ")");
            if (!ok[0]) yield break;

            // ---------------- b3 goes from A: hidden in B, shown in C (off the panel)
            var done = new bool[1];
            yield return HcDelete(c, bA, "hc6 b3", done);
            c.Check(done[0] && HcList(HcShown(bA)) == "[hc6 a1, hc6 a2, hc6 a4, hc6 a5]", "HC6: b3 went to the recycle bin from A's menu; A shows " + HcList(HcShown(bA)));
            var shownB1 = HcShown(bB);
            c.Check(HcList(shownB1) == "[hc6 a1, hc6 a2, hc6 a4, hc6 a5]", "HC6: B, whose search hid b3, keeps its order (a guard: another path corrects B before this check, so B does not tell the fix P067#1 from the code before it; C does): " + HcList(shownB1));
            c.Check(HcChosen(bB) == "hc6 a4" && bB.Selected != null && Path.GetFileNameWithoutExtension(bB.Selected.FullPath) == "hc6 a4" && bB.Grid.SelectedPos == 2,
                "HC6: B keeps its chosen card a4 at its place (position " + bB.Grid.SelectedPos + " reads " + HcChosen(bB) + ")");

            // ---------------- a1 goes from A: shown in B (the control), C still off the panel
            yield return HcDelete(c, bA, "hc6 a1", done);
            c.Check(done[0] && HcList(HcShown(bA)) == "[hc6 a2, hc6 a4, hc6 a5]", "HC6: a1 went to the recycle bin; A shows " + HcList(HcShown(bA)));
            c.Check(HcList(HcShown(bB)) == "[hc6 a2, hc6 a4, hc6 a5]" && HcChosen(bB) == "hc6 a4" && bB.Grid.SelectedPos == 1,
                "HC6 (control): a card B showed leaves B in place; a4 stays chosen (" + HcList(HcShown(bB)) + ", position " + bB.Grid.SelectedPos + " reads " + HcChosen(bB) + ")");

            // ---------------- C back on the panel (a stale index makes the grid's bind throw here: a FAIL, not the group's end)
            string threw = null;
            try { ui.Shell.Overlay.Add(bC); }
            catch (Exception ex) { threw = ex.GetType().Name + ": " + ex.Message; }
            c.Check(threw == null, "HC6: C goes back on the panel without an exception" + (threw != null ? " (" + threw + ")" : ""));
            yield return Frames(3);
            c.Check(HcList(HcShown(bC)) == "[hc6 a2, hc6 a4, hc6 a5]", "HC6: C, off the panel during both deletes, shows the list without them when put back: " + HcList(HcShown(bC)));
            c.Check(HcChosen(bC) == "hc6 a2" && bC.Selected != null && Path.GetFileNameWithoutExtension(bC.Selected.FullPath) == "hc6 a2",
                "HC6: C keeps its chosen card a2 (position " + bC.Grid.SelectedPos + " reads " + HcChosen(bC) + ")");
        }
        finally
        {
            dlg?.Press("cancel");
            bB?.RemoveFromHierarchy();
            bC?.RemoveFromHierarchy();
            CoordinateBrowser.TestFolders.Remove(slot);
            CoordinateBrowser.Invalidate(ui, FileBrowserKind.Coordinate, 1);
            st.Sort = sort0; st.Descending = d0; st.Query = q0; st.FavoritesOnly = f0; st.Chosen = ch0;
            st.ScrollY = y0; st.FirstPos = fp0; st.Columns = col0;
        }
        yield return Frames(2);
    }
}
