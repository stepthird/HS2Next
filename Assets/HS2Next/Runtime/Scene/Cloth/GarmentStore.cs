// The store of garment definitions in the user's data (Unity-free): `<UserData>/garments/` with `index.json` (the rows) and `blobs/<sha256>.bin` (the `HNCG` bytes, the same as a scene's
// `res/` entry). Nothing exists until the first save. A row is {no, key, name, created, def}: its number (from 74100001; numbers only grow and are never given again, also after a
// delete), the garment's key (category, ref, renderer, vertex count), a name, the time it was saved and its blob's SHA-256. The newest row of a key (the highest number) is the garment's
// definition. Writing puts the blob first (a temporary name, then a rename; a blob already there is not written again) and the index after it (a temporary file, then a replace), so a
// stop between the two leaves only a blob no row lists. A delete takes the row out of the index first and then the blob, when no remaining row lists it; a blob that cannot be
// removed then stays, listed by no row, the same harmless state as a stop between blob and index. A missing or unreadable index is an empty store (cloth.storeUnreadable):
// the file is left as it is until the next write, which first copies it to `index.json.bad`. A scene never depends on the store: a scene's definition is a copy in the
// scene. One app writes the store; every call is serialized on the store object.
using System;
using System.Collections.Generic;
using System.IO;
using HS2Next.Save;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>A store operation that did not happen: its <see cref="Code"/> is <see cref="ClothFindings.StoreWrite"/>.</summary>
    public sealed class GarmentStoreException : Exception
    {
        public readonly string Code;
        public GarmentStoreException(string code, string detail, Exception inner = null) : base(detail, inner) { Code = code; }
    }

    /// <summary>`rows[]` of index.json: one saved definition.</summary>
    public sealed class GarmentStoreRow : DocObject
    {
        public int No;
        /// <summary>Never null.</summary>
        public ClothDefKey Key = new ClothDefKey();
        public string Name = "";
        public DateTime Created = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        /// <summary>The definition blob's SHA-256.</summary>
        public string Def;

        internal override void ReadMembers(DocReader r)
        {
            No = r.Int("no");
            Key = ReadNew<ClothDefKey>(r.ObjReq("key"));
            Name = r.Str("name", Name);
            Created = r.Time("created", Created);
            Def = Sha(r.ValueReq("def"));
        }

        static string Sha(DocValue v)
        {
            string s = v.AsStr();
            if (!JsonText.IsHex(s, 64, false)) throw new DocTypeException(v.Context, v.Token, v.Path, "expected a SHA-256 (64 lowercase hex digits), found \"" + s + "\"");
            return s;
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            w.Int("no", No);
            if (Key == null) { w.Name("key"); throw new SaveFormatException(SaveErrorCode.BadDocument, "a row without a key", w.Entry, w.Path); }
            Key.WriteTo(w, "key");
            ReqStr(w, "name", Name);
            w.Time("created", Created);
            w.Name("def");
            if (!JsonText.IsHex(Def, 64, false)) throw new SaveFormatException(SaveErrorCode.BadDocument, "not a SHA-256: \"" + Def + "\"", w.Entry, w.Path);
            w.Str(Def);
        }

        /// <summary>A deep copy.</summary>
        public GarmentStoreRow Clone()
        {
            var bytes = CanonicalJsonWriter.ToDocumentBytes(GarmentStore.IndexName, WriteTo);
            var c = new GarmentStoreRow();
            c.ReadFrom(new DocReader(DocReader.Parse(bytes, GarmentStore.IndexName), new DocReadContext(GarmentStore.IndexName)));
            return c;
        }
    }

    /// <summary>index.json.</summary>
    public sealed class GarmentStoreIndex : DocObject
    {
        public const string FormatName = "hs2next.garmentStore";
        public const int FormatVersion = 1;

        public string Format = FormatName;
        public int Version = FormatVersion;
        public int LastNumber;
        public List<GarmentStoreRow> Rows = new List<GarmentStoreRow>();

        internal override void ReadMembers(DocReader r)
        {
            Format = r.Str("format");
            if (Format != FormatName) throw new DocTypeException(r.Context, r.Object, r.Path, "format \"" + Format + "\" is not " + FormatName);
            Version = r.Int("version");
            if (Version > FormatVersion || Version < 1) throw new DocTypeException(r.Context, r.Object, r.Path, "store version " + Version + " is not " + FormatVersion);
            LastNumber = r.Int("lastNumber");
            Rows = ReadList<GarmentStoreRow>(r, "rows");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqStr(w, "format", Format);
            w.Int("version", Version);
            w.Int("lastNumber", LastNumber);
            WriteList(w, "rows", Rows);
        }

        internal byte[] ToBytes() => CanonicalJsonWriter.ToDocumentBytes(GarmentStore.IndexName, WriteTo);

        internal static GarmentStoreIndex Parse(byte[] bytes)
        {
            var x = new GarmentStoreIndex();
            x.ReadFrom(new DocReader(DocReader.Parse(bytes, GarmentStore.IndexName), new DocReadContext(GarmentStore.IndexName)));
            return x;
        }
    }

    /// <summary>The garment store of one UserData folder.</summary>
    public sealed class GarmentStore
    {
        public const string FolderName = "garments";
        public const string IndexName = "index.json";
        public const string BlobsName = "blobs";
        public const string BadName = "index.json.bad";
        /// <summary>The first row number of a new store.</summary>
        public const int FirstNumber = 74100001;

        const string TempMark = ".tmp-";

        readonly object gate = new object();
        GarmentStoreIndex index = new GarmentStoreIndex { LastNumber = FirstNumber - 1 };
        bool unreadable;

        /// <summary>The store folder.</summary>
        public string Folder { get; }
        public string IndexPath => Path.Combine(Folder, IndexName);
        public string BlobsPath => Path.Combine(Folder, BlobsName);

        /// <summary>A test seam: runs after the blob of a save is written and before its index is (a throw there leaves the blob and the old index).</summary>
        public Action BeforeIndexWrite;

        GarmentStore(string folder)
        {
            Folder = Path.GetFullPath(folder ?? throw new ArgumentNullException(nameof(folder)));
        }

        /// <summary>Opens the store of folder <paramref name="folder"/> (nothing is created): reads its index; findings (cloth.storeUnreadable) go to <paramref name="findings"/>.</summary>
        public static GarmentStore Open(string folder, FindingList findings = null)
        {
            var s = new GarmentStore(folder);
            s.Reload(findings);
            return s;
        }

        /// <summary>The store of a UserData folder: <c>&lt;userData&gt;/garments</c>.</summary>
        public static GarmentStore ForUserData(string userData, FindingList findings = null) => Open(Path.Combine(userData, FolderName), findings);

        /// <summary>Reads index.json again. A missing folder is an empty store with no finding; a folder without a readable index is an empty store, <see cref="Unreadable"/>, with
        /// finding cloth.storeUnreadable.</summary>
        public void Reload(FindingList findings = null)
        {
            lock (gate)
            {
                index = new GarmentStoreIndex { LastNumber = FirstNumber - 1 };
                unreadable = false;
                if (!Directory.Exists(Folder)) return;
                string why;
                if (!File.Exists(IndexPath)) why = "the store has no " + IndexName;
                else
                {
                    try
                    {
                        var read = GarmentStoreIndex.Parse(File.ReadAllBytes(IndexPath));
                        foreach (var r in read.Rows) read.LastNumber = Math.Max(read.LastNumber, r.No);
                        read.LastNumber = Math.Max(read.LastNumber, FirstNumber - 1);
                        index = read;
                        return;
                    }
                    catch (SaveFormatException e) { why = IndexName + " does not read: " + e.Message; }
                    catch (IOException e) { why = IndexName + " cannot be read: " + e.Message; }
                    catch (UnauthorizedAccessException e) { why = IndexName + " cannot be read: " + e.Message; }
                }
                unreadable = true;
                findings?.Warning(ClothFindings.StoreUnreadable, IndexPath, why + "; the store reads as empty, the file is kept and copied to " + BadName + " before the next write");
            }
        }

        /// <summary>True while the store's index could not be read and nothing has been written since.</summary>
        public bool Unreadable { get { lock (gate) return unreadable; } }

        /// <summary>The highest number given so far (<see cref="FirstNumber"/> - 1 for a new store).</summary>
        public int LastNumber { get { lock (gate) return index.LastNumber; } }

        /// <summary>Copies of every row, in index order (by number).</summary>
        public List<GarmentStoreRow> Rows()
        {
            lock (gate) return index.Rows.ConvertAll(r => r.Clone());
        }

        /// <summary>Copies of the rows whose key's ref is <paramref name="itemRef"/> (null: every row), in index order.</summary>
        public List<GarmentStoreRow> List(string itemRef = null)
        {
            lock (gate) return index.Rows.FindAll(r => itemRef == null || string.Equals(r.Key.Ref, itemRef, StringComparison.Ordinal)).ConvertAll(r => r.Clone());
        }

        /// <summary>A copy of row <paramref name="no"/>, or null.</summary>
        public GarmentStoreRow Find(int no)
        {
            lock (gate) return index.Rows.Find(r => r.No == no)?.Clone();
        }

        /// <summary>A copy of the newest row (the highest number) of garment <paramref name="key"/>, or null.</summary>
        public GarmentStoreRow Newest(ClothGarmentKey key)
        {
            lock (gate)
            {
                GarmentStoreRow best = null;
                foreach (var r in index.Rows) if (r.Key.Matches(key) && (best == null || r.No > best.No)) best = r;
                return best?.Clone();
            }
        }

        /// <summary>Copies of the rows of garment <paramref name="key"/>, newest (the highest number) first: the rows a garment can take (cloth.def.apply).</summary>
        public List<GarmentStoreRow> RowsOf(ClothGarmentKey key)
        {
            lock (gate)
            {
                var l = index.Rows.FindAll(r => r.Key.Matches(key)).ConvertAll(r => r.Clone());
                l.Sort((a, b) => b.No.CompareTo(a.No));
                return l;
            }
        }

        // ---------- blobs ----------

        string BlobPath(string sha) => Path.Combine(BlobsPath, sha + ".bin");

        static bool IsSha(string s) => JsonText.IsHex(s, 64, false);

        /// <summary>True when blob <paramref name="sha"/> is in the store (its content is not checked).</summary>
        public bool HasBlob(string sha) => IsSha(sha) && File.Exists(BlobPath(sha));

        /// <summary>The bytes of blob <paramref name="sha"/>, or null when the store does not hold it; a blob whose content does not equal its name is not used (cloth.storeCorrupt).</summary>
        public byte[] ReadBlob(string sha, FindingList findings = null)
        {
            if (!IsSha(sha)) return null;
            string p = BlobPath(sha);
            byte[] b;
            try
            {
                if (!File.Exists(p)) return null;
                b = File.ReadAllBytes(p);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            if (ClothBlobs.Sha256(b) != sha)
            {
                findings?.Warning(ClothFindings.StoreCorrupt, p, "the store's blob " + sha + " does not hold what its name says; not used");
                return null;
            }
            return b;
        }

        /// <summary>The definition of row <paramref name="no"/>: its bytes in <paramref name="bytes"/>, null when there is no such row or its blob is missing, corrupt or does not read
        /// (reported to <paramref name="findings"/>).</summary>
        public ClothDefinition ReadDefinition(int no, out byte[] bytes, FindingList findings = null)
        {
            bytes = null;
            var row = Find(no);
            if (row == null) return null;
            var b = ReadBlob(row.Def, findings);
            if (b == null) return null;
            if (!ClothBlobs.TryReadDefinition(b, out var d, out string why))
            {
                findings?.Error(ClothFindings.BlobCorrupt, BlobPath(row.Def), why);
                return null;
            }
            bytes = b;
            return d;
        }

        // ---------- writing ----------

        static GarmentStoreException WriteError(string what, Exception e) => new GarmentStoreException(ClothFindings.StoreWrite, what + ": " + e.Message, e);

        void WriteBlobFile(string sha, byte[] bytes)
        {
            string final = BlobPath(sha);
            if (File.Exists(final)) return;
            Directory.CreateDirectory(BlobsPath);
            string temp = final + TempMark + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, bytes);
                try { File.Move(temp, final); }
                catch (IOException) when (File.Exists(final)) { File.Delete(temp); }
            }
            catch
            {
                TryDelete(temp);
                throw;
            }
        }

        static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void WriteIndex()
        {
            Directory.CreateDirectory(Folder);
            var bytes = index.ToBytes();
            if (unreadable && File.Exists(IndexPath)) File.Copy(IndexPath, Path.Combine(Folder, BadName), true);
            string temp = IndexPath + TempMark + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(IndexPath))
                {
                    try { File.Replace(temp, IndexPath, null); }
                    catch (PlatformNotSupportedException)
                    {
                        File.Delete(IndexPath);
                        File.Move(temp, IndexPath);
                    }
                }
                else File.Move(temp, IndexPath);
            }
            catch
            {
                // The temporary file is kept only when it may be the one copy of the index (index.json gone).
                if (File.Exists(IndexPath)) TryDelete(temp);
                throw;
            }
            unreadable = false;
        }

        /// <summary>Runs a write under the lock and the store's own error rule: a file error is <see cref="ClothFindings.StoreWrite"/>, and the index in memory is what it was before.</summary>
        T Write<T>(string what, Func<T> body)
        {
            lock (gate)
            {
                var before = index.ToBytes();
                bool wasUnreadable = unreadable;
                try { return body(); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
                {
                    index = GarmentStoreIndex.Parse(before);
                    unreadable = wasUnreadable;
                    throw WriteError(what, e);
                }
                catch
                {
                    index = GarmentStoreIndex.Parse(before);
                    unreadable = wasUnreadable;
                    throw;
                }
            }
        }

        /// <summary>
        /// Saves <paramref name="definition"/> as a new row named <paramref name="name"/> (its key is the definition's), created at <paramref name="created"/> (truncated to seconds,
        /// UTC): the blob first, the index after it. Returns a copy of the stored row. Throws <see cref="GarmentStoreException"/> (cloth.storeWrite) when a file cannot be written:
        /// nothing of the row is in the index then.
        /// </summary>
        public GarmentStoreRow Save(ClothDefinition definition, string name, DateTime created)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (name == null) throw new ArgumentNullException(nameof(name));
            var bytes = ClothBlobs.WriteDefinition(definition);
            string sha = ClothBlobs.Sha256(bytes);
            var key = definition.Key.Clone();
            return Write("saving a garment definition", () =>
            {
                WriteBlobFile(sha, bytes);
                BeforeIndexWrite?.Invoke();
                var row = new GarmentStoreRow { No = index.LastNumber + 1, Key = key, Name = name, Created = JsonText.TruncateToSeconds(created), Def = sha };
                index.Rows.Add(row);
                index.LastNumber = row.No;
                WriteIndex();
                return row.Clone();
            });
        }

        /// <summary>Renames row <paramref name="no"/> (the index only); returns its old name, or null when there is no such row.</summary>
        public string Rename(int no, string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            return Write("renaming a garment definition", () =>
            {
                var r = index.Rows.Find(x => x.No == no);
                if (r == null) return null;
                string old = r.Name;
                if (old == name) return old;
                r.Name = name;
                WriteIndex();
                return old;
            });
        }

        /// <summary>
        /// Deletes row <paramref name="no"/>: the index first, then its blob when no remaining row lists it. False when there is no such row. Throws
        /// <see cref="GarmentStoreException"/> (cloth.storeWrite) when the index cannot be written: the row is still in the index then. Once the index is
        /// written the delete stands: a blob that cannot be removed stays, listed by no row, and <paramref name="findings"/> gets a cloth.storeWrite warning.
        /// </summary>
        public bool Delete(int no, FindingList findings = null)
        {
            return Write("deleting a garment definition", () =>
            {
                var r = index.Rows.Find(x => x.No == no);
                if (r == null) return false;
                index.Rows.Remove(r);
                WriteIndex();
                string p = BlobPath(r.Def);
                if (!index.Rows.Exists(x => x.Def == r.Def) && File.Exists(p))
                {
                    try { File.Delete(p); }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        findings?.Warning(ClothFindings.StoreWrite, p, "the row is deleted; its blob could not be removed (" + e.Message + ") and stays, listed by no row");
                    }
                }
                return true;
            });
        }
    }
}
