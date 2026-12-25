// PF: favourites on the Maker's part lists, a step of the groups MC and MA on their own list and (7.4a, package U) of the groups
// MF, MB and MH on one face, one body and one hair list. The store runs on a file of the test; the list's view state and the file
// are put back. Numbers and names of rows of the install only.
//   PF0 (MF): which lists of the Edit tab's schema have favourites: every part list of the Face, Body, Hair and Clothes pages but
//     the hair mesh patterns (306) and the body paint regions (8);
//   PF1-PF16: the cell menu marks a row (store, star, file), «★ only», a change of the store reaches the open list, unmark;
//   PK1-PK8 (MF, MB, MH): two rows starred through the menu, «★ only» shows exactly them, favorites.json gains the list's key in
//     the existing shape and keeps every other member of a seeded file, a restart of the panel (the store read again from its
//     file, a new list built for the same member) keeps the stars and the view, and unmarking leaves the seeded file as it was.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.Content;
using HS2Next.UI.Core;
using HS2Next.UI.Panels;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public static partial class UiPanelsTest
{
    static string PfText(PartList list, string reference) => list.CellOf(reference)?.Q<Label>(className: "hs-card__text")?.text;

    static IEnumerator PfMenuOn(Ctx c, PartList list, string reference)
    {
        int pos = list.PositionOf(reference);
        list.Grid.ScrollToPos(pos);
        list.Grid.Select(pos);
        yield return PlayModeHarness.WaitFrames(2);
        list.Grid.RequestContextMenu();
    }

    /// <summary>PF0: the lists of the Edit tab's schema with and without favourites, by page kind and list category.</summary>
    static void PfGate(Ctx c)
    {
        var lists = InspectorSchemas.CharaEdit.SelectMany(s => s.Fields).Where(f => f.Kind == FieldKind.PartList && f.Path != null).ToList();
        var bad = new List<string>();
        var with = new SortedSet<string>(StringComparer.Ordinal);
        var without = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in lists)
        {
            string kind = MakerThumbList.GridKindOf(f.Path);
            bool notParts = (kind == "face" || kind == "body" || kind == "hair") && (f.CategoryFemale == 306 || f.CategoryFemale == 8);
            bool want = kind != null && !notParts;
            bool got = PartList.HasFavorites(f.Path);
            string name = f.Path.Replace("appearance.chara.", "").Replace("appearance.coord.", "") + " (" + f.CategoryFemale + "/" + f.CategoryMale + ")";
            (got ? with : without).Add(name);
            if (want != got) bad.Add(name + (got ? " has favourites" : " has none"));
        }
        c.Info("PF0 lists with favourites: " + string.Join("; ", with));
        c.Info("PF0 lists without favourites: " + string.Join("; ", without));
        string[] kinds = { "face", "body", "hair", "clothes" };
        // positive controls: each page kind has a list with favourites, and both kinds of list without them are in the schema
        c.Check(bad.Count == 0 && kinds.All(k => lists.Any(f => MakerThumbList.GridKindOf(f.Path) == k && PartList.HasFavorites(f.Path)))
                && lists.Any(f => f.CategoryFemale == 306 && !PartList.HasFavorites(f.Path)) && lists.Any(f => f.CategoryFemale == 8 && !PartList.HasFavorites(f.Path)),
            "PF0 every part list of the Face, Body, Hair and Clothes pages has favourites but the hair mesh patterns (306) and the body paint regions (8) ("
            + with.Count + " with, " + without.Count + " without, of " + lists.Count + (bad.Count > 0 ? "; " + string.Join(", ", bad) : "") + ")");
    }

    static IEnumerator PfCheck(Ctx c, PartList list, string what, PartList other)
    {
        c.Check(list != null && list.Favoritable && list.Q<Button>("partlist-favorites") != null, what + ": PF1 the list has favourites and the button");
        if (list == null) yield break;
        c.Check(PartList.HasFavorites(ClothesRoot + "top.item") && PartList.HasFavorites(InspectorSchemas.AccessoryEditPath("+351", "item"))
                && PartList.HasFavorites(FaceRoot + "skin") && PartList.HasFavorites(HairRoot + "back.item") && PartList.HasFavorites(BodyRoot + "paint[0].item")
                && !PartList.HasFavorites(HairRoot + "back.mesh.item") && !PartList.HasFavorites(BodyRoot + "paint[0].layoutItem") && !PartList.HasFavorites("plugin/x"),
            what + ": PF2 the part lists of the Maker pages have favourites, the add list too; the hair mesh patterns, the paint regions and a plugin's list do not");
        string file = Path.Combine(Application.temporaryCachePath, "pf_favorites.json");
        if (File.Exists(file)) File.Delete(file);
        Favorites.FileOverride = file;
        var store = Favorites.Of(c.Ui);
        try
        {
            string kind = FavoriteStore.PartKind(list.Category), current = list.CurrentRef, undo = c.UndoLabel;
            var rows = list.AllItems.Where(i => !i.NotListed && i.Row != null && i.Ref != current).Take(2).ToList();
            c.Check(rows.Count == 2, what + ": PF3 two rows to mark (" + list.AllItems.Count + " in the list)");
            if (rows.Count < 2) yield break;
            string a = rows[0].Ref, b = rows[1].Ref;
            int all = list.Items.Count;

            yield return PfMenuOn(c, list, a);
            c.Check(ListMenus.LastMenuName == "partlist-context" && ListMenus.LastItems.Any(i => i.Id == "list-favorite" && !i.Checked), what + ": PF4 the cell's menu offers the favourite");
            c.Check(ListMenus.Run("list-favorite") && store.IsRow(kind, a), what + ": PF5 the menu marks the row in the store (" + kind + ")");
            yield return PlayModeHarness.WaitFrames(3);
            c.Check((PfText(list, a) ?? "").StartsWith(BrowserViews.Star), what + ": PF6 the cell shows the star (\"" + PfText(list, a) + "\")");
            c.Check(list.CurrentRef == current && c.UndoLabel == undo, what + ": PF7 the favourite neither picks the row nor adds a history entry");
            var doc = JObject.Parse(File.ReadAllText(file));
            c.Check(((JArray)doc["rows"]?[kind])?.Select(t => (string)t).Contains(a) == true, what + ": PF8 the file holds the row under its category");
            if (other != null)
                c.Check(other.Category != list.Category && !store.IsRow(FavoriteStore.PartKind(other.Category), a), what + ": PF9 another category's list does not share it");

            list.SetFavoritesOnly(true);
            yield return PlayModeHarness.WaitFrames(2);
            var button = list.Q<Button>("partlist-favorites");
            c.Check(list.FavoritesOnly && list.Items.Count(i => !i.NotListed) == 1 && list.PositionOf(a) >= 0 && button.ClassListContains(PartList.FavoritesOnClass),
                what + ": PF10 the button shows the favourite only (" + list.Items.Count + " cells)");
            store.SetRow(kind, b, true);
            yield return PlayModeHarness.WaitFrames(2);
            c.Check(list.PositionOf(b) >= 0 && list.Items.Count(i => !i.NotListed) == 2, what + ": PF11 a change of the store reaches the open list");
            yield return PfMenuOn(c, list, a);
            c.Check(ListMenus.LastItems.Any(i => i.Id == "list-favorite" && i.Checked) && ListMenus.Run("list-favorite") && !store.IsRow(kind, a), what + ": PF12 the menu takes the favourite off");
            yield return PlayModeHarness.WaitFrames(2);
            c.Check(list.PositionOf(a) < 0 && list.Items.Count(i => !i.NotListed) == 1, what + ": PF13 the row leaves the favourites view");

            var kept = FavoriteStore.Load(file);
            c.Check(kept.IsRow(kind, b) && !kept.IsRow(kind, a), what + ": PF14 a new load of the file has what the store has");
            list.SetFavoritesOnly(false);
            yield return PlayModeHarness.WaitFrames(2);
            c.Check(!list.FavoritesOnly && list.Items.Count == all && !button.ClassListContains(PartList.FavoritesOnClass), what + ": PF15 every row is back");
            list.Grid.ScrollToPos(list.PositionOf(b));
            yield return PlayModeHarness.WaitFrames(2);
            store.SetRow(kind, b, false);
            yield return PlayModeHarness.WaitFrames(2);
            string tb = PfText(list, b);
            c.Check(tb != null && !tb.StartsWith(BrowserViews.Star), what + ": PF16 no star left on the shown cell (\"" + tb + "\")");
        }
        finally
        {
            list.SetFavoritesOnly(false);
            Favorites.FileOverride = null;
            Favorites.Of(c.Ui);
            if (File.Exists(file)) File.Delete(file);
        }
    }

    static List<string> PfShownRefs(PartList list) => list.Items.Where(i => !i.NotListed).Select(i => i.Ref).OrderBy(r => r, StringComparer.Ordinal).ToList();

    /// <summary>PK1-PK8: the favourites of a list kept across a restart of its panel, and the file's shape (header comment).</summary>
    static IEnumerator PfKeep(Ctx c, PartList list, string what)
    {
        c.Check(list != null && list.Favoritable && list.parent != null && list.Category >= 0, what + ": PK1 the list is shown with favourites (" + list?.Path + ")");
        if (list == null || list.parent == null || list.Category < 0) yield break;
        string file = Path.Combine(Application.temporaryCachePath, "pk_favorites.json");
        // a file with members of other kinds: they stay as they are
        var seed = new JObject
        {
            ["version"] = FavoriteStore.Version,
            ["rows"] = new JObject { ["items"] = new JArray("hs2next.test.pk#1"), ["parts.105"] = new JArray("illusion.hs2#3") },
            ["files"] = new JObject { ["hs2next.chara"] = new JArray("pk/a.png") },
            ["note"] = new JObject { ["kept"] = true },
        };
        File.WriteAllText(file, seed.ToString(Formatting.Indented));
        Favorites.FileOverride = file;
        var store = Favorites.Of(c.Ui);
        var parent = list.parent;
        int at = parent.IndexOf(list);
        PartList fresh = null;
        try
        {
            string kind = FavoriteStore.PartKind(list.Category), current = list.CurrentRef;
            var rows = list.AllItems.Where(i => !i.NotListed && i.Row != null && i.Ref != current).Take(3).ToList();
            c.Check(kind != "parts.105" && store.IsRow("parts.105", "illusion.hs2#3") && store.RowsOf(kind).Count == 0 && rows.Count == 3,
                what + ": PK2 the seeded file is read, nothing of " + kind + " in it, three rows to use (" + list.AllItems.Count + " in the list)");
            if (rows.Count < 3) yield break;
            // the first and the third row: a row between them stays unmarked
            string a = rows[0].Ref, b = rows[2].Ref;
            var want = new[] { a, b }.OrderBy(r => r, StringComparer.Ordinal).ToList();
            int marked = 0;
            foreach (var r in new[] { a, b })
            {
                yield return PfMenuOn(c, list, r);
                if (ListMenus.LastItems.Any(i => i.Id == "list-favorite" && !i.Checked) && ListMenus.Run("list-favorite")) marked++;
                yield return PlayModeHarness.WaitFrames(2);
            }
            list.SetFavoritesOnly(true);
            yield return PlayModeHarness.WaitFrames(2);
            var shown = PfShownRefs(list);
            c.Check(marked == 2 && store.RowsOf(kind).Count == 2 && shown.SequenceEqual(want) && !shown.Contains(rows[1].Ref),
                what + ": PK3 two rows starred through the cell menu; «★ only» shows exactly them (" + string.Join(", ", shown) + ")");

            var doc = JObject.Parse(File.ReadAllText(file));
            var arr = doc["rows"]?[kind] as JArray;
            var rest = (JObject)doc.DeepClone();
            (rest["rows"] as JObject)?.Remove(kind);
            bool shape = arr != null && arr.All(t => t.Type == JTokenType.String && ContentId.TryParse((string)t, out _)) && arr.Select(t => (string)t).SequenceEqual(want);
            c.Check(shape && JToken.DeepEquals(rest, seed) && doc.Properties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "files", "note", "rows", "version" }),
                what + ": PK4 favorites.json gains \"" + kind + "\": [\"guid#id\", …] (" + arr?.ToString(Formatting.None) + "); its version, the seeded rows and files and an unknown member are unchanged");

            // a restart of the panel: the store read again from its file, a new list for the same member in the old one's place
            Favorites.Reload();
            list.RemoveFromHierarchy();
            fresh = new PartList(c.Ui, list.Spec, list.Binding.Selector, list.Path);
            parent.Insert(Math.Min(at, parent.childCount), fresh);
            yield return PlayModeHarness.WaitFrames(3);
            var fshown = PfShownRefs(fresh);
            var fbutton = fresh.Q<Button>("partlist-favorites");
            c.Check(fresh.panel != null && fresh.Favoritable && fresh.FavoritesOnly && fbutton != null && fbutton.ClassListContains(PartList.FavoritesOnClass) && fshown.SequenceEqual(want),
                what + ": PK5 after a restart of the panel the new list shows the favourites only: exactly the two rows (" + string.Join(", ", fshown) + ")");
            fresh.Grid.ScrollToPos(Math.Max(0, fresh.PositionOf(a)));
            yield return PlayModeHarness.WaitFrames(3);
            c.Check((PfText(fresh, a) ?? "").StartsWith(BrowserViews.Star) && (PfText(fresh, b) ?? "").StartsWith(BrowserViews.Star),
                what + ": PK6 the new list's cells show the stars (\"" + PfText(fresh, a) + "\", \"" + PfText(fresh, b) + "\")");
            var kept = FavoriteStore.Load(file);
            c.Check(kept.RowsOf(kind).OrderBy(r => r, StringComparer.Ordinal).SequenceEqual(want) && kept.IsRow("parts.105", "illusion.hs2#3"),
                what + ": PK7 a new store loaded from the file (an app start) has the two rows and the seeded one");

            fresh.SetFavoritesOnly(false);
            store.SetRow(kind, a, false);
            store.SetRow(kind, b, false);
            yield return PlayModeHarness.WaitFrames(2);
            var after = JObject.Parse(File.ReadAllText(file));
            c.Check(JToken.DeepEquals(after, seed) && fresh.Items.Count == fresh.AllItems.Count && !fresh.FavoritesOnly,
                what + ": PK8 both rows unmarked: the file is the seeded file again (no empty \"" + kind + "\"), every row shown");
        }
        finally
        {
            if (fresh != null) { fresh.SetFavoritesOnly(false); fresh.RemoveFromHierarchy(); }
            if (list.parent == null) parent.Insert(Math.Min(at, parent.childCount), list);
            list.SetFavoritesOnly(false);
            Favorites.FileOverride = null;
            Favorites.Of(c.Ui);
            if (File.Exists(file)) File.Delete(file);
        }
        yield return PlayModeHarness.WaitFrames(2);
    }
}
