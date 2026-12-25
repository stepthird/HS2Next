// The store of garment definitions (`<UserData>/garments/`, index.json and blobs/). ES7: nothing exists until the first save; a save writes the blob (the definition's HNCG bytes, the same
// as a scene's res entry) before the index; rows are numbered from 74100001 and numbers are never given again, also after a delete; the newest row of a garment is its definition; a list
// by ref; a delete takes the row out of the index and its blob when no remaining row lists it (a blob that cannot be removed stays, with a cloth.storeWrite warning); a stop between the blob and the index leaves only a blob no row lists; a blob whose
// content differs from its name is not used (cloth.storeCorrupt); an unreadable index.json reads as an empty store (cloth.storeUnreadable), the file kept as it was and copied to
// index.json.bad by the next write; unknown members of a row are kept. Every store here lives under the run's temporary folder. Synthetic definitions only.
using System;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save.Tests
{
    public static class DocTests_GarmentStore
    {
        static bool Same(byte[] a, byte[] b) => a != null && b != null && a.SequenceEqual(b);
        static readonly DateTime Clock = new DateTime(2026, 11, 10, 1, 2, 3, 400, DateTimeKind.Utc);

        static string Fresh(TestRunner t, string name)
        {
            string dir = Path.Combine(t.TempDir ?? Path.GetTempPath(), "garmentstore_" + name);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            return dir;
        }

        static string[] BlobFiles(GarmentStore s) => Directory.Exists(s.BlobsPath) ? Directory.GetFiles(s.BlobsPath).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray() : new string[0];

        static ClothDefinition Def(ClothGarmentKey key, int seams)
        {
            var d = new ClothDefinition(key);
            for (int i = 0; i < seams; i++) d.Seams.Add(new ClothSeam { A = i, B = i + 1 });
            return d;
        }

        public static void Run(TestRunner t)
        {
            ES7(t);
            ES7Unreadable(t);
        }

        static void ES7(TestRunner t)
        {
            // Nothing exists until the first save; the folder of a UserData folder.
            string user = Fresh(t, "es7");
            var findings = new FindingList();
            var s = GarmentStore.ForUserData(user, findings);
            t.Check(s.Folder == Path.GetFullPath(Path.Combine(user, "garments")) && !Directory.Exists(s.Folder) && findings.Count == 0 && s.Rows().Count == 0 && s.LastNumber == GarmentStore.FirstNumber - 1 && !s.Unreadable,
                "ES7: a store that does not exist reads as empty, silently, and makes no folder: <UserData>/garments");

            var top = DocTests_Cloth.TopKey;
            var skirt = DocTests_Cloth.SkirtKey;
            var d1 = DocTests_Cloth.Definition();
            var r1 = s.Save(d1, "Top, pinned", Clock);
            var bytes1 = ClothBlobs.WriteDefinition(d1);
            t.Check(r1.No == GarmentStore.FirstNumber && r1.Name == "Top, pinned" && r1.Def == ClothBlobs.Sha256(bytes1) && r1.Created == new DateTime(2026, 11, 10, 1, 2, 3, DateTimeKind.Utc) && r1.Key.Matches(top),
                "ES7: the first row is " + GarmentStore.FirstNumber + ", its key the garment's, created to the second, def the blob's SHA-256");
            t.Check(File.Exists(s.IndexPath) && BlobFiles(s).SequenceEqual(new[] { r1.Def + ".bin" }) && Same(File.ReadAllBytes(Path.Combine(s.BlobsPath, r1.Def + ".bin")), bytes1),
                "ES7: index.json and blobs/<sha256>.bin, the same bytes as the scene's res entry");
            t.Equal("res/" + r1.Def + ".bin", ClothBlobs.ResName(bytes1), "ES7: the scene's name of that blob");
            var r2 = s.Save(Def(skirt, 2), "Skirt", Clock);
            var r3 = s.Save(Def(top, 1), "Top, second", Clock.AddSeconds(5));
            t.Check(r2.No == r1.No + 1 && r3.No == r1.No + 2, "ES7: the next rows are numbered on");
            t.Info("ES7: present: rows " + s.Rows().Count + ", blobs " + BlobFiles(s).Length);
            t.Check(s.Rows().Count == 3 && BlobFiles(s).Length == 3, "ES7: three rows, three blobs");

            // The newest row of a key is the garment's definition.
            t.Equal(r3.No, s.Newest(top)?.No ?? 0, "ES7: the top's newest row is the second save");
            t.Equal(r2.No, s.Newest(skirt)?.No ?? 0, "ES7: the skirt's its one row");
            t.Check(s.Newest(new ClothGarmentKey("clothes:top", "o_top_test", DocTests_Cloth.TopRef, 240, 25)) == null, "ES7: another vertex count has none");
            t.Check(s.Newest(new ClothGarmentKey("clothes:0", top.Renderer, top.Ref, top.Category, top.Vertices))?.No == r3.No, "ES7: the part is not in a store key");
            var def3 = s.ReadDefinition(r3.No, out var b3, findings);
            t.Check(def3 != null && def3.Seams.Count == 1 && Same(b3, ClothBlobs.WriteDefinition(Def(top, 1))), "ES7: a row's definition read back with its bytes");
            t.Check(s.ReadDefinition(12345, out _) == null, "ES7: no such row: none");

            // A list by ref.
            t.Equal(2, s.List(DocTests_Cloth.TopRef).Count, "ES7: the top's ref lists two rows");
            t.Equal(3, s.List().Count, "ES7: every row");
            t.Equal(0, s.List("test.mod#9").Count, "ES7: another ref none");

            // The same definition twice: one blob.
            var r4 = s.Save(Def(skirt, 2), "Skirt again", Clock);
            t.Check(r4.Def == r2.Def && BlobFiles(s).Length == 3, "ES7: the same bytes are one blob for two rows");

            // A rename writes the index only.
            var blobTimes = BlobFiles(s).Select(f => File.GetLastWriteTimeUtc(Path.Combine(s.BlobsPath, f))).ToArray();
            t.Equal("Skirt again", s.Rename(r4.No, "Skirt 2"), "ES7: rename gives the old name");
            t.Check(s.Find(r4.No).Name == "Skirt 2" && BlobFiles(s).Select(f => File.GetLastWriteTimeUtc(Path.Combine(s.BlobsPath, f))).SequenceEqual(blobTimes) && s.Rename(999, "x") == null, "ES7: and touches no blob");

            // A delete: the row goes, its blob only when no remaining row lists it; numbers are never given again.
            t.Check(s.Delete(r2.No) && s.Find(r2.No) == null && BlobFiles(s).Contains(r2.Def + ".bin"), "ES7: deleting a row whose blob another row lists keeps the blob");
            t.Check(s.Delete(r4.No) && !BlobFiles(s).Contains(r2.Def + ".bin"), "ES7: deleting the last row of a blob removes the blob");
            t.Check(!s.Delete(r4.No), "ES7: a second delete finds no row");
            t.Check(s.Newest(skirt) == null, "ES7: the skirt has no definition now");
            var r5 = s.Save(Def(skirt, 3), "Skirt 3", Clock);
            t.Check(r5.No == r4.No + 1, "ES7: the next number is never one given before (" + r5.No + ")");
            t.Check(s.Delete(r5.No) && s.Delete(r3.No), "ES7: delete the newest rows");
            var r6 = s.Save(Def(skirt, 4), "Skirt 4", Clock);
            t.Check(r6.No == r5.No + 1 && s.LastNumber == r6.No, "ES7: also after the highest row was deleted");

            // Read again from disk: the same rows; the newest top is r1 again.
            var again = GarmentStore.Open(s.Folder, findings);
            t.Check(again.Rows().Select(r => r.No).SequenceEqual(new[] { r1.No, r6.No }) && again.LastNumber == r6.No && again.Newest(top)?.No == r1.No && findings.Count == 0,
                "ES7: a store opened again holds the same rows and the same last number");

            // A stop between the blob and the index: only a blob no row lists; the index on disk and in memory as before.
            var indexBefore = File.ReadAllBytes(s.IndexPath);
            int blobsBefore = BlobFiles(s).Length;
            s.BeforeIndexWrite = () => throw new IOException("the disk went away");
            var e = t.Throws<GarmentStoreException>(() => s.Save(Def(top, 7), "never", Clock), "ES7: a stop before the index: the save fails");
            t.Check(e != null && e.Code == ClothFindings.StoreWrite, "ES7: with cloth.storeWrite");
            s.BeforeIndexWrite = null;
            t.Check(Same(indexBefore, File.ReadAllBytes(s.IndexPath)) && BlobFiles(s).Length == blobsBefore + 1 && s.Rows().Count == 2 && s.LastNumber == r6.No,
                "ES7: the index unchanged on disk and in memory, one blob more that no row lists");
            var r7 = s.Save(Def(top, 7), "now", Clock);
            t.Check(r7.No == r6.No + 1 && BlobFiles(s).Length == blobsBefore + 1, "ES7: the next save finds its blob there and numbers on");

            // A blob whose content is not its name is not used.
            File.WriteAllBytes(Path.Combine(s.BlobsPath, r7.Def + ".bin"), ClothBlobs.WriteDefinition(Def(top, 8)));
            var fc = new FindingList();
            t.Check(s.ReadDefinition(r7.No, out _, fc) == null && fc.CountOf(ClothFindings.StoreCorrupt) == 1, "ES7: a blob that is not what its name says is not used (cloth.storeCorrupt)");
            var notDef = ClothBlobs.WriteDrape(new ClothDrape(1));
            string sha = ClothBlobs.Sha256(notDef);
            File.WriteAllBytes(Path.Combine(s.BlobsPath, sha + ".bin"), notDef);
            var index = JObject.Parse(File.ReadAllText(s.IndexPath));
            ((JObject)index["rows"][0])["def"] = sha;
            ((JObject)index["rows"][0])["later"] = new JArray(1, 2);
            File.WriteAllText(s.IndexPath, index.ToString());
            s.Reload(fc);
            t.Check(s.ReadDefinition(r1.No, out _, fc) == null && fc.CountOf(ClothFindings.BlobCorrupt) == 1, "ES7: a blob that is no definition is not used (cloth.blobCorrupt)");
            s.Rename(r7.No, "kept");
            t.Check(File.ReadAllText(s.IndexPath).Contains("\"later\""), "ES7: an unknown member of a row is kept through a write");

            // A blob that cannot be removed (held open without delete sharing): the delete stands, the blob stays, listed by no row, with a cloth.storeWrite warning.
            var r8 = s.Save(Def(skirt, 9), "held", Clock);
            string heldBlob = Path.Combine(s.BlobsPath, r8.Def + ".bin");
            var fh = new FindingList();
            bool deleted = false;
            GarmentStoreException failed = null;
            using (new FileStream(heldBlob, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try { deleted = s.Delete(r8.No, fh); }
                catch (GarmentStoreException x) { failed = x; }
            }
            if (failed == null && fh.Count == 0 && !File.Exists(heldBlob)) t.Info("ES7: an open file did not block its removal on this system; the check of a blob that cannot be removed is skipped");
            else t.Check(failed == null && deleted && s.Find(r8.No) == null && GarmentStore.Open(s.Folder).Find(r8.No) == null && File.Exists(heldBlob) && fh.CountOf(ClothFindings.StoreWrite) == 1,
                "ES7: a blob that cannot be removed stays; the delete stands with a cloth.storeWrite warning (" + (failed != null ? failed.Message : fh.ToString()) + ")");
        }

        static void ES7Unreadable(TestRunner t)
        {
            foreach (var (what, text) in new[]
            {
                ("a cut JSON", "{\"format\": \"hs2next.garmentStore\", \"version\": 1, \"lastNumber"),
                ("another format", "{\"format\": \"hs2next.bakeStore\", \"version\": 1, \"lastNumber\": 1, \"rows\": []}"),
                ("a newer version", "{\"format\": \"hs2next.garmentStore\", \"version\": 2, \"lastNumber\": 1, \"rows\": []}"),
                ("a row without def", "{\"format\": \"hs2next.garmentStore\", \"version\": 1, \"lastNumber\": 74100001, \"rows\": [{\"no\": 74100001, \"key\": {\"category\": 1, \"ref\": \"a.b#1\", \"renderer\": \"r\", \"vertices\": 2}}]}"),
                ("a def that is no SHA-256", "{\"format\": \"hs2next.garmentStore\", \"version\": 1, \"lastNumber\": 74100001, \"rows\": [{\"no\": 74100001, \"key\": {\"category\": 1, \"ref\": \"a.b#1\", \"renderer\": \"r\", \"vertices\": 2}, \"def\": \"abc\"}]}"),
                ("no index in a store folder", null),
            })
            {
                string dir = Fresh(t, "es7u_" + what.Replace(' ', '_'));
                Directory.CreateDirectory(dir);
                string index = Path.Combine(dir, GarmentStore.IndexName);
                if (text != null) File.WriteAllText(index, text);
                var f = new FindingList();
                var s = GarmentStore.Open(dir, f);
                t.Check(s.Unreadable && s.Rows().Count == 0 && f.CountOf(ClothFindings.StoreUnreadable) == 1, "ES7: " + what + ": an empty store with cloth.storeUnreadable (" + f + ")");
                t.Check(text == null ? !File.Exists(index) : File.ReadAllText(index) == text, "ES7: " + what + ": the file is left as it was");
                var row = s.Save(Def(DocTests_Cloth.TopKey, 1), "first", Clock);
                string bad = Path.Combine(dir, GarmentStore.BadName);
                t.Check(text == null ? !File.Exists(bad) : File.Exists(bad) && File.ReadAllText(bad) == text, "ES7: " + what + ": the next write copies it to index.json.bad first");
                t.Check(!s.Unreadable && row.No == GarmentStore.FirstNumber && GarmentStore.Open(dir).Rows().Count == 1, "ES7: " + what + ": and writes a readable index");
            }
            t.Info("ES7: present: 6 unreadable stores, 5 index.json.bad files");
        }
    }
}
