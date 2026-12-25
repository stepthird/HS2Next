// The two blobs of the cloth foundation, Unity-free: a garment definition (`HNCG`) and a drape (`HNCS`), each stored as a scene's `res/<sha256>.bin` entry that the cloth block names
// (and a definition also as a blob of the garment store, the same bytes). Little-endian throughout.
//   HNCG  "HNCG", u16 version 1, u16 section count; the key as u32 length + UTF-8 JSON {category, ref, renderer, vertices}; then sections {u16 id, u32 length, payload} by ascending
//         id: 1 max-distance multipliers (u8 per render vertex, value / 100: 0 pinned, 100 = 1.0, at most 2.55), 2 seams and buttons (u32 count, then per seam u32 a, u32 b, f32 break,
//         u8 kind: 0 seam, 1 button, 2 fastened button (7.2); another value is kept and acts as a seam), 3 layer (i8), 4 values (UTF-8 JSON of the value members the garment carries), 5 removed triangles (u32 T, the triangle count over all submeshes
//         in submesh order, then ceil(T / 8) bytes: bit i mod 8 of byte i / 8 set when triangle i is removed, least significant bit first, the bits past T clear), (7.3a) 6 weak
//         spots (u32 n, then n bytes 0-255, one per source render vertex; an n other than the key's is kept and not used), (7.4) 7 chain neighbours (UTF-8 JSON of a
//         chain entry's `neighbours`, {pairs, rings, none}; written in a part-level definition, keyed {category, ref, renderer "",
//         vertices 0}); ids 8-63 are reserved for later phases, and any id this reader does not know is kept, in id order, on every rewrite. A section at its default is not
//         written (multipliers all 100, no seam, no layer, no value, no removed triangle, no neighbours), so a definition's bytes follow from what it holds; a definition with
//         every section at its default is not written at all (the block's `def` is absent).
//   HNCS  version 1 (a drape that holds offsets only, so the drapes of revision 6 keep their bytes and their names): "HNCS", u16 version 1, u16 flags 0, u32 render vertex count n,
//         then f32 x 3 per render vertex: the bind-space position minus the source mesh's, exact floats.
//         version 2 (a drape that holds more): "HNCS", u16 version 2, u16 section count, u32 n, then sections {u16 id, u32 length, payload} by ascending id: 1 offsets (f32 x 3 per
//         render vertex, as version 1's body; always written), 2 frozen vertices (ceil(n / 8) bytes, a bit per render vertex, least significant first, the bits past n clear),
//         3 weights (per render vertex 4 x u16 bone index, into the renderer's bones followed by the added bones, and 4 x f32 weight), 4 added bones (u32 count, at most 4,096; per
//         bone u32 length + UTF-8 path relative to the renderer's root bone, then 16 x f32 bind pose, column-major), (7.3) 5 the tear log and 6 the added vertices' offsets
//         (below); any id this reader does not know is kept, in id order.
//         Section 5 (ClothTearLog): u16 version 1, u32 n (= the drape's), u32 T (the source's triangles over all submeshes in submesh order), u32 operation count, then per operation
//         u8 kind (1 stretch, 2 brush, 3 cut, 4 hole, 5 remove; another kind is kept), u32 seed, f32 x 3 pull, u32 P + f32 x 3 x P path, f32 radius, u32 V + per new render vertex
//         u32 a, u32 b, f32 t (a, b below the vertices made so far; 0 <= t <= 1; a split a = b with t = 0), u32 C + per change u32 tri, u8 action (0 re-point, 1 remove, 2 append) and
//         for actions 0 and 2 u32 x 3 corners, for 2 then u16 submesh (tri a stable id: the source's T, then the appended ones in the order made; a removed one stays dead; 0 and 1
//         name a live triangle, 2 the one the new triangle came from); then the 32-byte digest. A section 5 of another version is kept with section 6 as it is and written back
//         (ClothDrape.TearKept). Section 6: u32 V (the added vertices of every operation) then f32 x 3 per added vertex, relative to the offset its parents give. Sections 5 and 6
//         are written together or not at all. (7.3a) Section 7, the operations' groups and flags: u16 version 1, u32 count, then per
//         operation of section 5 in order u32 group (0: its own) and u8 flags; written with 5 and 6 only when an operation holds a group or a flag; a count other than the
//         log's is not corrupt (missing entries are 0, 0, extra ones are dropped); another version, or one beside a kept log, is kept and written back (ClothDrape.TagsKept).
//         The replay never reads it.
// A blob that does not read is refused whole (ClothBlobException, cloth.blobCorrupt): a wrong magic, a version this reader does not know, flags, a length or a count that is not what it
// says, sections out of order or repeated, bytes after the last section, a key, values or neighbours text that is not a JSON object of its form, a float that is not finite, a bit past the
// last triangle or vertex, a version-2 drape without offsets, a path that is not UTF-8, more than 4,096 added bones; (7.3) a tear log whose n is not the drape's, whose vertex,
// triangle, corner or action is out of what the log itself made, a section 6 whose count is not the log's, one of sections 5 and 6 without the other.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Save;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>A blob that does not read: <see cref="Code"/> is <see cref="ClothFindings.BlobCorrupt"/>.</summary>
    public sealed class ClothBlobException : Exception
    {
        public readonly string Code = ClothFindings.BlobCorrupt;
        public ClothBlobException(string detail, Exception inner = null) : base(detail, inner) { }
    }

    /// <summary>The key of a garment definition: the item's category and ref, the renderer's name and its mesh's vertex count. Unknown members are kept.</summary>
    public sealed class ClothDefKey : DocObject
    {
        public int Category;
        public string Ref;
        public string Renderer = "";
        public int Vertices;

        public ClothDefKey() { }

        /// <summary>The definition key of a garment key (the part is not part of it).</summary>
        public ClothDefKey(ClothGarmentKey k)
        {
            Category = k.Category;
            Ref = k.Ref;
            Renderer = k.Renderer ?? "";
            Vertices = k.Vertices;
        }

        /// <summary>True when the category, the ref, the renderer and the vertex count equal <paramref name="k"/>'s.</summary>
        public bool Matches(ClothGarmentKey k) =>
            Category == k.Category && string.Equals(Ref, k.Ref, StringComparison.Ordinal) && string.Equals(Renderer, k.Renderer, StringComparison.Ordinal) && Vertices == k.Vertices;

        /// <summary>True when the known members equal <paramref name="o"/>'s.</summary>
        public bool SameAs(ClothDefKey o) =>
            o != null && Category == o.Category && string.Equals(Ref, o.Ref, StringComparison.Ordinal) && string.Equals(Renderer, o.Renderer, StringComparison.Ordinal) && Vertices == o.Vertices;

        internal override void ReadMembers(DocReader r)
        {
            Category = r.Int("category");
            Ref = r.Ref("ref");
            Renderer = r.Str("renderer");
            Vertices = r.Int("vertices");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            w.Int("category", Category);
            ReqRef(w, "ref", Ref);
            ReqStr(w, "renderer", Renderer);
            w.Int("vertices", Vertices);
        }

        /// <summary>The canonical JSON bytes (UTF-8, trailing LF).</summary>
        public byte[] ToBytes() => CanonicalJsonWriter.ToDocumentBytes("key", WriteTo);

        /// <summary>Reads a key from JSON bytes; a syntax or type error throws <see cref="SaveFormatException"/>.</summary>
        public static ClothDefKey FromBytes(byte[] utf8)
        {
            var k = new ClothDefKey();
            k.ReadFrom(new DocReader(DocReader.Parse(utf8, "key"), new DocReadContext("key")));
            return k;
        }

        public ClothDefKey Clone() => FromBytes(ToBytes());

        /// <summary>(7.4) The key of a part-level definition (a chain part's neighbours, HNCG section 7): the item's category and ref, renderer "" and vertices 0.</summary>
        public static ClothDefKey PartLevel(int category, string itemRef) => new ClothDefKey { Category = category, Ref = itemRef, Renderer = "", Vertices = 0 };

        /// <summary>(7.4) True for a part-level key: renderer "" and vertices 0.</summary>
        public bool IsPartLevel => string.IsNullOrEmpty(Renderer) && Vertices == 0;

        /// <summary>(7.4) The garment key that finds the store's rows of a part-level definition of <paramref name="part"/> (renderer "", vertices 0).</summary>
        public static ClothGarmentKey PartLevelKey(string part, string itemRef, int category) => new ClothGarmentKey(part, "", itemRef, category, 0);

        public override string ToString() => Renderer + " (" + Ref + ", category " + Category + ", " + Vertices + " vertices)";
    }

    /// <summary>A seam or a button of a definition: two render vertices held together until the stretch passes <see cref="Break"/>. A fastened button
    /// (<see cref="KindFastened"/>, the Button mode's plain press since the 7.2 trial) tests its break once per step, on the step's end positions.</summary>
    public sealed class ClothSeam
    {
        public const byte KindSeam = 0, KindButton = 1, KindFastened = 2;
        public const float DefaultBreak = 1.5f;

        public int A, B;
        public float Break = DefaultBreak;
        /// <summary><see cref="KindSeam"/>, <see cref="KindButton"/> or <see cref="KindFastened"/>; another value is kept and acts as a seam.</summary>
        public byte Kind;

        public ClothSeam Clone() => new ClothSeam { A = A, B = B, Break = Break, Kind = Kind };
    }

    /// <summary>A section of a definition this reader does not know: kept as it is.</summary>
    public sealed class ClothSection
    {
        public ushort Id;
        public byte[] Payload;
    }

    /// <summary>A garment definition (`HNCG`).</summary>
    public sealed class ClothDefinition
    {
        public const ushort IdMultipliers = 1, IdSeams = 2, IdLayer = 3, IdValues = 4, IdRemoved = 5, IdWeakSpots = 6;
        /// <summary>(7.4) Section 7: a part's chain neighbours (UTF-8 JSON as a chain entry's `neighbours`).</summary>
        public const ushort IdChainNeighbours = 7;
        /// <summary>The highest section id this reader knows.</summary>
        public const ushort LastKnownId = IdChainNeighbours;

        /// <summary>Never null.</summary>
        public ClothDefKey Key = new ClothDefKey();
        /// <summary>One byte per render vertex (value / 100 is the multiplier of the max distance: 0 pinned, 100 = 1.0); null: every vertex 100.</summary>
        public byte[] Multipliers;
        public List<ClothSeam> Seams = new List<ClothSeam>();
        /// <summary>The layer; null: by the part's kind.</summary>
        public sbyte? Layer;
        /// <summary>The value members the garment carries (ClothValues' names).</summary>
        public ClothValueSet Values = new ClothValueSet();
        /// <summary>The removed triangles (section 5): one flag per triangle over all submeshes, in submesh order; null (or none set): every triangle kept.</summary>
        public bool[] Removed;
        /// <summary>(7.3a) The weak spots (section 6): one byte per source render vertex, 0-255 (ClothWeakSpots: a triangle's weight is 2 × the mean of its corners / 255);
        /// null: not painted (every weight 1). Held as read, also of another vertex count than the key's (then not used: <see cref="WeakSpotsFor"/>).</summary>
        public byte[] WeakSpots;
        /// <summary>(7.4) The part's chain neighbours (section 7; in a part-level definition, <see cref="PartLevel"/>); null: none (the runtime's rule acts).</summary>
        public ClothChainNeighbours Neighbours;
        /// <summary>Sections of ids this reader does not know, in id order.</summary>
        public List<ClothSection> Unknown = new List<ClothSection>();

        public ClothDefinition() { }

        public ClothDefinition(ClothGarmentKey key) { Key = new ClothDefKey(key); }

        /// <summary>(7.4) A part-level definition: key {category, ref, renderer "", vertices 0}, holding a copy of
        /// <paramref name="neighbours"/> as section 7.</summary>
        public static ClothDefinition PartLevel(int category, string itemRef, ClothChainNeighbours neighbours) =>
            new ClothDefinition { Key = ClothDefKey.PartLevel(category, itemRef), Neighbours = neighbours?.Clone() };

        /// <summary>True when every multiplier is 100 (or none is held).</summary>
        public bool MultipliersAreDefault => Multipliers == null || Multipliers.All(b => b == ClothBlobs.DefaultMultiplier);

        /// <summary>True when no triangle is removed.</summary>
        public bool RemovedAreDefault => Removed == null || Array.IndexOf(Removed, true) < 0;

        /// <summary>The number of removed triangles.</summary>
        public int RemovedCount => Removed == null ? 0 : Removed.Count(x => x);

        /// <summary>True when triangle <paramref name="triangle"/> (over all submeshes, in submesh order) is removed; false outside the flags.</summary>
        public bool IsRemoved(int triangle) => Removed != null && triangle >= 0 && triangle < Removed.Length && Removed[triangle];

        /// <summary>
        /// The removed triangles for a mesh of <paramref name="triangles"/> triangles (over all submeshes), as the load uses them: null when none is removed, or when the section was
        /// made for another triangle count; then the section is not used and <paramref name="findings"/> gets cloth.defMismatch at <paramref name="where"/> (the rest of the
        /// definition still acts).
        /// </summary>
        public bool[] RemovedFor(int triangles, FindingList findings = null, string where = null)
        {
            if (RemovedAreDefault) return null;
            if (Removed.Length != triangles)
            {
                findings?.Warning(ClothFindings.DefMismatch, where ?? "def", "the removed triangles were made for " + Removed.Length + " triangles, the mesh has " + triangles + "; not used");
                return null;
            }
            return Removed;
        }

        /// <summary>
        /// (7.3a) The weak spots for a mesh of <paramref name="vertices"/> render vertices, as the damage reads them: null when none are painted, or when they were painted for
        /// another vertex count; then they are kept, not used, and <paramref name="findings"/> gets cloth.defMismatch at <paramref name="where"/>.
        /// </summary>
        public byte[] WeakSpotsFor(int vertices, FindingList findings = null, string where = null)
        {
            if (WeakSpots == null) return null;
            if (WeakSpots.Length != vertices)
            {
                findings?.Warning(ClothFindings.DefMismatch, where ?? "def", "the weak spots were painted for " + WeakSpots.Length + " vertices, the mesh has " + vertices + "; not used");
                return null;
            }
            return WeakSpots;
        }

        /// <summary>True when every section is at its default: such a definition is not written.</summary>
        public bool IsDefault => MultipliersAreDefault && Seams.Count == 0 && !Layer.HasValue && Values.IsEmpty && RemovedAreDefault && WeakSpots == null && Neighbours == null &&
            Unknown.Count == 0;

        /// <summary>The multiplier of render vertex <paramref name="vertex"/> (1 when none is held or the index is outside).</summary>
        public float MultiplierOf(int vertex) => Multipliers == null || vertex < 0 || vertex >= Multipliers.Length ? 1f : ClothBlobs.Multiplier(Multipliers[vertex]);

        /// <summary>True when the key matches garment <paramref name="key"/> (the check at load).</summary>
        public bool KeyMatches(ClothGarmentKey key) => Key != null && Key.Matches(key);

        /// <summary>The seams that act: the first <see cref="ClothLimits.MaxSeams"/>.</summary>
        public IEnumerable<ClothSeam> AppliedSeams() => Seams.Take(ClothLimits.MaxSeams);

        /// <summary>A deep copy.</summary>
        public ClothDefinition Clone() => new ClothDefinition
        {
            Key = Key.Clone(),
            Multipliers = (byte[])Multipliers?.Clone(),
            Seams = Seams.ConvertAll(s => s.Clone()),
            Layer = Layer,
            Values = Values.Clone(),
            Removed = (bool[])Removed?.Clone(),
            WeakSpots = (byte[])WeakSpots?.Clone(),
            Neighbours = Neighbours?.Clone(),
            Unknown = Unknown.ConvertAll(u => new ClothSection { Id = u.Id, Payload = (byte[])u.Payload.Clone() }),
        };

        /// <summary>The multipliers as a full array (100 for each vertex when none are held).</summary>
        public byte[] MultipliersOrDefault()
        {
            if (Multipliers != null) return (byte[])Multipliers.Clone();
            var m = new byte[Math.Max(0, Key.Vertices)];
            for (int i = 0; i < m.Length; i++) m[i] = ClothBlobs.DefaultMultiplier;
            return m;
        }
    }

    /// <summary>A bone a weight re-paint added to a garment's copy: its path relative to the renderer's root bone and its bind pose (16 floats, column-major).</summary>
    public sealed class ClothAddedBone
    {
        /// <summary>Never null; "" is the root bone itself.</summary>
        public string Path = "";
        /// <summary>16 floats, column-major (m00, m10, m20, m30, m01, ...).</summary>
        public float[] BindPose = new float[16];

        public ClothAddedBone Clone() => new ClothAddedBone { Path = Path, BindPose = (float[])BindPose?.Clone() };
    }

    /// <summary>
    /// A drape (`HNCS`): per render vertex the bind-space position minus the source mesh's; and, written as version 2 only when held, the frozen vertices, re-painted weights (four
    /// bone indices and four weights per render vertex) with the bones they added, and sections of ids this reader does not know.
    /// </summary>
    public sealed class ClothDrape
    {
        public const ushort IdOffsets = 1, IdFrozen = 2, IdWeights = 3, IdAddedBones = 4, IdTearLog = 5, IdTearOffsets = 6, IdTearTags = 7;
        /// <summary>The highest section id this reader knows.</summary>
        public const ushort LastKnownId = IdTearTags;
        /// <summary>The influences per render vertex in the weights section.</summary>
        public const int Influences = 4;

        public int Vertices;
        /// <summary>3 x <see cref="Vertices"/> floats.</summary>
        public float[] Offsets = Array.Empty<float>();
        /// <summary>One flag per render vertex (held where it is in an edit solve); null (or none set): none frozen.</summary>
        public bool[] Frozen;
        /// <summary>The re-painted weights' bone indices, 4 x <see cref="Vertices"/> (into the renderer's bones followed by <see cref="AddedBones"/>); null with
        /// <see cref="BoneWeights"/>: the source mesh's weights.</summary>
        public ushort[] BoneIndices;
        /// <summary>The re-painted weights, 4 x <see cref="Vertices"/>, beside <see cref="BoneIndices"/>.</summary>
        public float[] BoneWeights;
        /// <summary>Bones a re-paint appended to the renderer's bone list, in order.</summary>
        public List<ClothAddedBone> AddedBones = new List<ClothAddedBone>();
        /// <summary>(7.3) The tear log (section 5, version 1); null: untorn.</summary>
        public ClothTearLog Tear;
        /// <summary>(7.3) Section 6: 3 floats per added vertex, relative to the offset its parents give (ClothTearLog.TornOffsets); with <see cref="Tear"/>.</summary>
        public float[] TearOffsets;
        /// <summary>(7.3) Sections 5 and 6 of a log version this reader does not replay, kept as they are and written back (the replay answers cloth.tearMismatch); empty
        /// otherwise, and empty whenever <see cref="Tear"/> is held.</summary>
        public List<ClothSection> TearKept = new List<ClothSection>();
        /// <summary>(7.3a) Section 7 (groups and flags) as read when this reader does not take it (another version, or beside a kept log of another version): written back as
        /// it is; the operations' groups and flags read as 0 then. Null otherwise; an edit that gives an operation a group or a flag drops it.</summary>
        public ClothSection TagsKept;
        /// <summary>Sections of ids this reader does not know, in id order.</summary>
        public List<ClothSection> Unknown = new List<ClothSection>();

        public ClothDrape() { }

        public ClothDrape(int vertices)
        {
            Vertices = vertices;
            Offsets = new float[3 * vertices];
        }

        /// <summary>True when the drape is of a mesh of <paramref name="vertexCount"/> vertices; else the drape is not used (cloth.drapeMismatch).</summary>
        public bool Matches(int vertexCount) => Vertices == vertexCount;

        /// <summary>True when no vertex is frozen.</summary>
        public bool FrozenAreDefault => Frozen == null || Array.IndexOf(Frozen, true) < 0;

        /// <summary>The number of frozen vertices.</summary>
        public int FrozenCount => Frozen == null ? 0 : Frozen.Count(x => x);

        /// <summary>True when render vertex <paramref name="vertex"/> is frozen; false outside the flags.</summary>
        public bool IsFrozen(int vertex) => Frozen != null && vertex >= 0 && vertex < Frozen.Length && Frozen[vertex];

        /// <summary>True when the drape holds re-painted weights.</summary>
        public bool HasWeights => BoneIndices != null || BoneWeights != null;

        /// <summary>(7.3) True when the drape holds a tear (a log, or the kept sections of a log of another version).</summary>
        public bool HasTear => Tear != null || TearKept.Count > 0;

        /// <summary>(7.3) The render vertices the tear log added (0 untorn or with a kept log of another version).</summary>
        public int AddedVertices => Tear?.AddedVertices ?? 0;

        /// <summary>True when the drape holds offsets only: it is written as version 1 (the bytes of revision 6's first drapes).</summary>
        public bool OffsetsOnly => FrozenAreDefault && !HasWeights && AddedBones.Count == 0 && !HasTear && TagsKept == null && Unknown.Count == 0;

        /// <summary>The first weight whose bone index is not below <paramref name="rendererBones"/> + the added bones, as text, or null (the runtime's check at load).</summary>
        public string WeightsProblem(int rendererBones)
        {
            if (BoneIndices == null) return null;
            int n = rendererBones + AddedBones.Count;
            for (int i = 0; i < BoneIndices.Length; i++)
                if (BoneIndices[i] >= n)
                    return "vertex " + (i / Influences) + " names bone " + BoneIndices[i] + " of " + n + " (" + rendererBones + " of the renderer and " + AddedBones.Count + " added)";
            return null;
        }

        /// <summary>A deep copy.</summary>
        public ClothDrape Clone() => new ClothDrape
        {
            Vertices = Vertices,
            Offsets = (float[])Offsets?.Clone(),
            Frozen = (bool[])Frozen?.Clone(),
            BoneIndices = (ushort[])BoneIndices?.Clone(),
            BoneWeights = (float[])BoneWeights?.Clone(),
            AddedBones = AddedBones.ConvertAll(b => b.Clone()),
            Tear = Tear?.Clone(),
            TearOffsets = (float[])TearOffsets?.Clone(),
            TearKept = TearKept.ConvertAll(u => new ClothSection { Id = u.Id, Payload = (byte[])u.Payload.Clone() }),
            TagsKept = TagsKept == null ? null : new ClothSection { Id = TagsKept.Id, Payload = (byte[])TagsKept.Payload?.Clone() },
            Unknown = Unknown.ConvertAll(u => new ClothSection { Id = u.Id, Payload = (byte[])u.Payload.Clone() }),
        };
    }

    public static class ClothBlobs
    {
        /// <summary>The definition's version; the drape's version of offsets only and of sections.</summary>
        public const ushort DefinitionVersion = 1, DrapeVersion = 1, DrapeSectionsVersion = 2;
        /// <summary>The multiplier 1.0.</summary>
        public const byte DefaultMultiplier = 100;

        // value / 100 as a float32, from a table: the one value in every build (a division the JIT may keep in double precision would not compare equal to it).
        static readonly float[] multipliers = MakeMultipliers();

        static float[] MakeMultipliers()
        {
            var m = new float[256];
            for (int i = 0; i < m.Length; i++) m[i] = (float)(i / 100.0);
            return m;
        }

        /// <summary>The multiplier a byte of section 1 stands for: <paramref name="value"/> / 100 (0 pinned, 100 = 1.0, 255 = 2.55).</summary>
        public static float Multiplier(byte value) => multipliers[value];

        static readonly byte[] defMagic = { (byte)'H', (byte)'N', (byte)'C', (byte)'G' };
        static readonly byte[] drapeMagic = { (byte)'H', (byte)'N', (byte)'C', (byte)'S' };

        static bool HasMagic(byte[] b, byte[] magic) => b != null && b.Length >= 4 && b[0] == magic[0] && b[1] == magic[1] && b[2] == magic[2] && b[3] == magic[3];

        /// <summary>True when <paramref name="data"/> starts with <c>HNCG</c>.</summary>
        public static bool IsDefinition(byte[] data) => HasMagic(data, defMagic);
        /// <summary>True when <paramref name="data"/> starts with <c>HNCS</c>.</summary>
        public static bool IsDrape(byte[] data) => HasMagic(data, drapeMagic);
        /// <summary>True for either magic.</summary>
        public static bool IsClothBlob(byte[] data) => IsDefinition(data) || IsDrape(data);

        /// <summary>The SHA-256 of <paramref name="data"/> (64 lowercase hex digits).</summary>
        public static string Sha256(byte[] data) => ResStore.Sha256Hex(data);

        /// <summary>The scene's name of a blob: <c>res/&lt;sha256&gt;.bin</c>.</summary>
        public static string ResName(byte[] blob) => "res/" + Sha256(blob) + ".bin";

        /// <summary>The SHA-256 of a <c>res/&lt;sha256&gt;.bin</c> name, or null.</summary>
        public static string ShaOf(string resName) => JsonText.IsResName(resName) && resName.EndsWith(".bin", StringComparison.Ordinal) ? resName.Substring(4, 64) : null;

        /// <summary>Puts a cloth blob into a scene's resources (once for equal bytes) and returns its name. Other content throws <see cref="ArgumentException"/>.</summary>
        public static string AddTo(ResStore res, byte[] blob)
        {
            if (res == null) throw new ArgumentNullException(nameof(res));
            if (!IsClothBlob(blob)) throw new ArgumentException("not a cloth blob (magic HNCG or HNCS)", nameof(blob));
            return res.AddBlob(blob);
        }

        // ---------- HNCG ----------

        /// <summary>The bytes of <paramref name="d"/> (also of a definition at its defaults; the block then names none: see <see cref="ClothDefinition.IsDefault"/>).</summary>
        public static byte[] WriteDefinition(ClothDefinition d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (d.Key == null) throw new ArgumentException("a definition without a key");
            if (d.Multipliers != null && d.Multipliers.Length != d.Key.Vertices && !d.MultipliersAreDefault)
                throw new ArgumentException("the multipliers are " + d.Multipliers.Length + " for " + d.Key.Vertices + " vertices");
            var sections = new List<ClothSection>();
            if (!d.MultipliersAreDefault) sections.Add(new ClothSection { Id = ClothDefinition.IdMultipliers, Payload = (byte[])d.Multipliers.Clone() });
            if (d.Seams.Count > 0)
            {
                var ms = new MemoryStream();
                using (var w = new BinaryWriter(ms, Encoding.UTF8, true))
                {
                    w.Write((uint)d.Seams.Count);
                    foreach (var s in d.Seams)
                    {
                        if (s.A < 0 || s.B < 0) throw new ArgumentException("a seam's vertex is below 0");
                        if (float.IsNaN(s.Break) || float.IsInfinity(s.Break)) throw new ArgumentException("a seam's break is not finite");
                        w.Write((uint)s.A);
                        w.Write((uint)s.B);
                        w.Write(s.Break);
                        w.Write(s.Kind);
                    }
                }
                sections.Add(new ClothSection { Id = ClothDefinition.IdSeams, Payload = ms.ToArray() });
            }
            if (d.Layer.HasValue) sections.Add(new ClothSection { Id = ClothDefinition.IdLayer, Payload = new[] { unchecked((byte)d.Layer.Value) } });
            if (!d.Values.IsEmpty) sections.Add(new ClothSection { Id = ClothDefinition.IdValues, Payload = CanonicalJsonWriter.ToDocumentBytes("values", d.Values.WriteTo) });
            if (!d.RemovedAreDefault)
            {
                var bits = Bits(d.Removed);
                var payload = new byte[4 + bits.Length];
                PutU32(payload, 0, (uint)d.Removed.Length);
                Buffer.BlockCopy(bits, 0, payload, 4, bits.Length);
                sections.Add(new ClothSection { Id = ClothDefinition.IdRemoved, Payload = payload });
            }
            if (d.WeakSpots != null)
            {
                var payload = new byte[4 + d.WeakSpots.Length];
                PutU32(payload, 0, (uint)d.WeakSpots.Length);
                Buffer.BlockCopy(d.WeakSpots, 0, payload, 4, d.WeakSpots.Length);
                sections.Add(new ClothSection { Id = ClothDefinition.IdWeakSpots, Payload = payload });
            }
            if (d.Neighbours != null)
            {
                string why = d.Neighbours.Problem();
                if (why != null) throw new ArgumentException("the neighbours: " + why);
                sections.Add(new ClothSection { Id = ClothDefinition.IdChainNeighbours, Payload = d.Neighbours.ToBytes() });
            }
            foreach (var u in d.Unknown)
            {
                if (u.Id >= ClothDefinition.IdMultipliers && u.Id <= ClothDefinition.LastKnownId) throw new ArgumentException("an unknown section of a known id " + u.Id);
                sections.Add(new ClothSection { Id = u.Id, Payload = u.Payload ?? Array.Empty<byte>() });
            }
            sections.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 1; i < sections.Count; i++) if (sections[i].Id == sections[i - 1].Id) throw new ArgumentException("two sections of id " + sections[i].Id);
            var key = d.Key.ToBytes();
            var o = new MemoryStream();
            using (var w = new BinaryWriter(o, Encoding.UTF8, true))
            {
                w.Write(defMagic);
                w.Write(DefinitionVersion);
                w.Write((ushort)sections.Count);
                w.Write((uint)key.Length);
                w.Write(key);
                foreach (var s in sections)
                {
                    w.Write(s.Id);
                    w.Write((uint)s.Payload.Length);
                    w.Write(s.Payload);
                }
            }
            return o.ToArray();
        }

        /// <summary>Reads a definition; a blob that does not read throws <see cref="ClothBlobException"/>.</summary>
        public static ClothDefinition ReadDefinition(byte[] data)
        {
            if (data == null) throw new ClothBlobException("no bytes");
            if (!IsDefinition(data)) throw new ClothBlobException("not a garment definition (magic HNCG)");
            var r = new Reader(data, 4);
            ushort version = r.U16();
            if (version != DefinitionVersion) throw new ClothBlobException("definition version " + version + " is not " + DefinitionVersion);
            int count = r.U16();
            int keyLength = r.Len();
            var d = new ClothDefinition();
            try { d.Key = ClothDefKey.FromBytes(r.Bytes(keyLength)); }
            catch (SaveFormatException e) { throw new ClothBlobException("the key does not read: " + e.Message, e); }
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                ushort id = r.U16();
                if (id <= last) throw new ClothBlobException("section " + id + " after section " + last + ": sections are by ascending id, each once");
                last = id;
                var payload = r.Bytes(r.Len());
                switch (id)
                {
                    case ClothDefinition.IdMultipliers:
                        if (payload.Length != d.Key.Vertices) throw new ClothBlobException("the multipliers are " + payload.Length + " bytes for " + d.Key.Vertices + " vertices");
                        d.Multipliers = payload;
                        break;
                    case ClothDefinition.IdSeams:
                        d.Seams = ReadSeams(payload);
                        break;
                    case ClothDefinition.IdLayer:
                        if (payload.Length != 1) throw new ClothBlobException("the layer section is " + payload.Length + " bytes, not 1");
                        d.Layer = unchecked((sbyte)payload[0]);
                        break;
                    case ClothDefinition.IdValues:
                        try
                        {
                            var vr = new DocReader(DocReader.Parse(payload, "values"), new DocReadContext("values"));
                            d.Values = new ClothValueSet();
                            d.Values.SetMembers(vr.Object.Properties().Select(p => new KeyValuePair<string, JToken>(p.Name, p.Value)));
                        }
                        catch (SaveFormatException e) { throw new ClothBlobException("the values do not read: " + e.Message, e); }
                        break;
                    case ClothDefinition.IdRemoved:
                    {
                        var pr = new Reader(payload, 0);
                        long triangles = pr.U32();
                        if (triangles > int.MaxValue - 7 || payload.Length != 4 + (triangles + 7) / 8)
                            throw new ClothBlobException("the removed triangles section is " + payload.Length + " bytes for " + triangles + " triangles");
                        d.Removed = Flags(payload, 4, (int)triangles, "triangle");
                        break;
                    }
                    case ClothDefinition.IdWeakSpots:
                    {
                        var pr = new Reader(payload, 0);
                        long n = pr.U32();
                        if (payload.Length != 4 + n) throw new ClothBlobException("the weak spots section is " + payload.Length + " bytes for " + n + " vertices");
                        d.WeakSpots = pr.Bytes((int)n);
                        break;
                    }
                    case ClothDefinition.IdChainNeighbours:
                        try { d.Neighbours = ClothChainNeighbours.FromBytes(payload, "neighbours"); }
                        catch (SaveFormatException e) { throw new ClothBlobException("the neighbours do not read: " + e.Message, e); }
                        break;
                    default:
                        d.Unknown.Add(new ClothSection { Id = id, Payload = payload });
                        break;
                }
            }
            if (!r.AtEnd) throw new ClothBlobException((data.Length - r.Position) + " bytes after the last section");
            return d;
        }

        static List<ClothSeam> ReadSeams(byte[] p)
        {
            var r = new Reader(p, 0);
            long n = r.U32();
            if (p.Length != 4 + 13L * n) throw new ClothBlobException("the seam section is " + p.Length + " bytes for " + n + " seams");
            var l = new List<ClothSeam>((int)n);
            for (long i = 0; i < n; i++)
            {
                long a = r.U32(), b = r.U32();
                if (a > int.MaxValue || b > int.MaxValue) throw new ClothBlobException("a seam's vertex is out of range");
                float brk = r.F32();
                if (float.IsNaN(brk) || float.IsInfinity(brk)) throw new ClothBlobException("a seam's break is not finite");
                l.Add(new ClothSeam { A = (int)a, B = (int)b, Break = brk, Kind = r.U8() });
            }
            return l;
        }

        /// <summary>Reads a definition, or gives what stops it.</summary>
        public static bool TryReadDefinition(byte[] data, out ClothDefinition d, out string error)
        {
            try
            {
                d = ReadDefinition(data);
                error = null;
                return true;
            }
            catch (ClothBlobException e)
            {
                d = null;
                error = e.Message;
                return false;
            }
        }

        // ---------- HNCS ----------

        /// <summary>The bytes of a drape: version 1 when it holds offsets only (<see cref="ClothDrape.OffsetsOnly"/>), else version 2 with its sections.</summary>
        public static byte[] WriteDrape(ClothDrape d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (d.Vertices < 0 || d.Offsets == null || d.Offsets.Length != 3L * d.Vertices) throw new ArgumentException("a drape of " + d.Vertices + " vertices holds " + (d.Offsets?.Length ?? 0) + " floats");
            if (d.OffsetsOnly)
            {
                var o = new MemoryStream(12 + 12 * d.Vertices);
                using (var w = new BinaryWriter(o, Encoding.UTF8, true))
                {
                    w.Write(drapeMagic);
                    w.Write(DrapeVersion);
                    w.Write((ushort)0);
                    w.Write((uint)d.Vertices);
                    WriteFloats(w, d.Offsets, "a drape's offset");
                }
                return o.ToArray();
            }
            var sections = new List<ClothSection>();
            var ms = new MemoryStream(12 * d.Vertices);
            using (var w = new BinaryWriter(ms, Encoding.UTF8, true)) WriteFloats(w, d.Offsets, "a drape's offset");
            sections.Add(new ClothSection { Id = ClothDrape.IdOffsets, Payload = ms.ToArray() });
            if (!d.FrozenAreDefault)
            {
                if (d.Frozen.Length != d.Vertices) throw new ArgumentException("the frozen flags are " + d.Frozen.Length + " for " + d.Vertices + " vertices");
                sections.Add(new ClothSection { Id = ClothDrape.IdFrozen, Payload = Bits(d.Frozen) });
            }
            if (d.HasWeights)
            {
                long k = (long)ClothDrape.Influences * d.Vertices;
                if (d.BoneIndices == null || d.BoneWeights == null || d.BoneIndices.Length != k || d.BoneWeights.Length != k)
                    throw new ArgumentException("the weights are " + (d.BoneIndices?.Length ?? 0) + " bone indices and " + (d.BoneWeights?.Length ?? 0) + " weights for " + d.Vertices + " vertices, not " + k + " each");
                var wm = new MemoryStream(24 * d.Vertices);
                using (var w = new BinaryWriter(wm, Encoding.UTF8, true))
                {
                    for (int v = 0; v < d.Vertices; v++)
                    {
                        for (int j = 0; j < ClothDrape.Influences; j++) w.Write(d.BoneIndices[ClothDrape.Influences * v + j]);
                        for (int j = 0; j < ClothDrape.Influences; j++)
                        {
                            float f = d.BoneWeights[ClothDrape.Influences * v + j];
                            if (float.IsNaN(f) || float.IsInfinity(f)) throw new ArgumentException("a weight is not finite");
                            w.Write(f);
                        }
                    }
                }
                sections.Add(new ClothSection { Id = ClothDrape.IdWeights, Payload = wm.ToArray() });
            }
            if (d.AddedBones.Count > 0)
            {
                if (d.AddedBones.Count > ClothLimits.MaxAddedBones) throw new ArgumentException(ClothFindings.Limit + ": more than " + ClothLimits.MaxAddedBones + " added bones");
                var bm = new MemoryStream();
                using (var w = new BinaryWriter(bm, Encoding.UTF8, true))
                {
                    w.Write((uint)d.AddedBones.Count);
                    foreach (var b in d.AddedBones)
                    {
                        if (b?.Path == null) throw new ArgumentException("an added bone without a path");
                        if (b.BindPose == null || b.BindPose.Length != 16) throw new ArgumentException("an added bone's bind pose is not 16 floats");
                        var path = Strict.GetBytes(b.Path);
                        w.Write((uint)path.Length);
                        w.Write(path);
                        WriteFloats(w, b.BindPose, "an added bone's bind pose");
                    }
                }
                sections.Add(new ClothSection { Id = ClothDrape.IdAddedBones, Payload = bm.ToArray() });
            }
            if (d.Tear != null)
            {
                if (d.TearKept.Count > 0) throw new ArgumentException("a drape holds a tear log and the kept sections of another log version");
                sections.Add(new ClothSection { Id = ClothDrape.IdTearLog, Payload = WriteTearLog(d.Tear, d.Vertices) });
                int added = d.Tear.AddedVertices;
                var off = d.TearOffsets ?? Array.Empty<float>();
                if (off.Length != 3L * added) throw new ArgumentException("the added vertices' offsets are " + off.Length + " floats for " + added + " added vertices");
                var om = new MemoryStream(4 + 12 * added);
                using (var w = new BinaryWriter(om, Encoding.UTF8, true))
                {
                    w.Write((uint)added);
                    WriteFloats(w, off, "an added vertex's offset");
                }
                sections.Add(new ClothSection { Id = ClothDrape.IdTearOffsets, Payload = om.ToArray() });
            }
            if (d.Tear != null && d.Tear.HasTags)
            {
                if (d.TagsKept != null) throw new ArgumentException("a drape holds groups and flags of its operations and a kept section 7 of another version");
                var tm = new MemoryStream(6 + 5 * d.Tear.Operations.Count);
                using (var w = new BinaryWriter(tm, Encoding.UTF8, true))
                {
                    w.Write(ClothTearLog.TagsVersion);
                    w.Write((uint)d.Tear.Operations.Count);
                    foreach (var op in d.Tear.Operations)
                    {
                        w.Write(op.Group);
                        w.Write(op.Flags);
                    }
                }
                sections.Add(new ClothSection { Id = ClothDrape.IdTearTags, Payload = tm.ToArray() });
            }
            if (d.TagsKept != null) sections.Add(new ClothSection { Id = ClothDrape.IdTearTags, Payload = d.TagsKept.Payload ?? Array.Empty<byte>() });
            if (d.TearKept.Count > 0 && !d.TearKept.Any(k => k.Id == ClothDrape.IdTearLog)) throw new ArgumentException("kept tear sections without the log (section 5)");
            foreach (var k in d.TearKept)
            {
                if (k.Id != ClothDrape.IdTearLog && k.Id != ClothDrape.IdTearOffsets) throw new ArgumentException("a kept tear section of id " + k.Id);
                sections.Add(new ClothSection { Id = k.Id, Payload = k.Payload ?? Array.Empty<byte>() });
            }
            foreach (var u in d.Unknown)
            {
                if (u.Id >= ClothDrape.IdOffsets && u.Id <= ClothDrape.LastKnownId) throw new ArgumentException("an unknown section of a known id " + u.Id);
                sections.Add(new ClothSection { Id = u.Id, Payload = u.Payload ?? Array.Empty<byte>() });
            }
            sections.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 1; i < sections.Count; i++) if (sections[i].Id == sections[i - 1].Id) throw new ArgumentException("two sections of id " + sections[i].Id);
            var o2 = new MemoryStream();
            using (var w = new BinaryWriter(o2, Encoding.UTF8, true))
            {
                w.Write(drapeMagic);
                w.Write(DrapeSectionsVersion);
                w.Write((ushort)sections.Count);
                w.Write((uint)d.Vertices);
                foreach (var s in sections)
                {
                    w.Write(s.Id);
                    w.Write((uint)s.Payload.Length);
                    w.Write(s.Payload);
                }
            }
            return o2.ToArray();
        }

        static void WriteFloats(BinaryWriter w, float[] values, string what)
        {
            foreach (var f in values)
            {
                if (float.IsNaN(f) || float.IsInfinity(f)) throw new ArgumentException(what + " is not finite");
                w.Write(f);
            }
        }

        /// <summary>Reads a drape of version 1 or 2; a blob that does not read throws <see cref="ClothBlobException"/>.</summary>
        public static ClothDrape ReadDrape(byte[] data)
        {
            if (data == null) throw new ClothBlobException("no bytes");
            if (!IsDrape(data)) throw new ClothBlobException("not a drape (magic HNCS)");
            var r = new Reader(data, 4);
            ushort version = r.U16();
            if (version == DrapeVersion)
            {
                ushort flags = r.U16();
                if (flags != 0) throw new ClothBlobException("drape flags " + flags + " are not 0");
                long n = r.U32();
                if (data.Length != 12 + 12L * n) throw new ClothBlobException("a drape of " + n + " vertices is " + data.Length + " bytes, not " + (12 + 12L * n));
                return new ClothDrape { Vertices = (int)n, Offsets = ReadFloats(r, 3 * (int)n, "a drape's offset") };
            }
            if (version != DrapeSectionsVersion) throw new ClothBlobException("drape version " + version + " is not " + DrapeVersion + " or " + DrapeSectionsVersion);
            int count = r.U16();
            long vn = r.U32();
            if (vn > int.MaxValue / 24) throw new ClothBlobException("a drape of " + vn + " vertices");
            int nv = (int)vn;
            var d = new ClothDrape { Vertices = nv, Offsets = null };
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                ushort id = r.U16();
                if (id <= last) throw new ClothBlobException("section " + id + " after section " + last + ": sections are by ascending id, each once");
                last = id;
                var payload = r.Bytes(r.Len());
                var pr = new Reader(payload, 0);
                switch (id)
                {
                    case ClothDrape.IdOffsets:
                        if (payload.Length != 12L * nv) throw new ClothBlobException("the offsets are " + payload.Length + " bytes for " + nv + " vertices");
                        d.Offsets = ReadFloats(pr, 3 * nv, "a drape's offset");
                        break;
                    case ClothDrape.IdFrozen:
                        if (payload.Length != (nv + 7L) / 8) throw new ClothBlobException("the frozen vertices are " + payload.Length + " bytes for " + nv + " vertices");
                        d.Frozen = Flags(payload, 0, nv, "vertex");
                        break;
                    case ClothDrape.IdWeights:
                    {
                        if (payload.Length != 24L * nv) throw new ClothBlobException("the weights are " + payload.Length + " bytes for " + nv + " vertices");
                        int k = ClothDrape.Influences * nv;
                        d.BoneIndices = new ushort[k];
                        d.BoneWeights = new float[k];
                        for (int v = 0; v < nv; v++)
                        {
                            for (int j = 0; j < ClothDrape.Influences; j++) d.BoneIndices[ClothDrape.Influences * v + j] = pr.U16();
                            for (int j = 0; j < ClothDrape.Influences; j++)
                            {
                                float f = pr.F32();
                                if (float.IsNaN(f) || float.IsInfinity(f)) throw new ClothBlobException("a weight is not finite");
                                d.BoneWeights[ClothDrape.Influences * v + j] = f;
                            }
                        }
                        break;
                    }
                    case ClothDrape.IdAddedBones:
                    {
                        long nb = pr.U32();
                        if (nb > ClothLimits.MaxAddedBones) throw new ClothBlobException(nb + " added bones, more than " + ClothLimits.MaxAddedBones);
                        for (long b = 0; b < nb; b++)
                        {
                            var raw = pr.Bytes(pr.Len());
                            string path;
                            try { path = Strict.GetString(raw); }
                            catch (DecoderFallbackException e) { throw new ClothBlobException("an added bone's path is not UTF-8", e); }
                            d.AddedBones.Add(new ClothAddedBone { Path = path, BindPose = ReadFloats(pr, 16, "an added bone's bind pose") });
                        }
                        if (!pr.AtEnd) throw new ClothBlobException((payload.Length - pr.Position) + " bytes after the last added bone");
                        break;
                    }
                    case ClothDrape.IdTearLog:
                    {
                        ushort tv = pr.U16();
                        if (tv != ClothTearLog.Version) d.TearKept.Add(new ClothSection { Id = id, Payload = payload });
                        else d.Tear = ReadTearLog(payload, nv);
                        break;
                    }
                    case ClothDrape.IdTearOffsets:
                    {
                        if (d.Tear == null && d.TearKept.Count == 0) throw new ClothBlobException("the added vertices' offsets (section 6) without a tear log (section 5)");
                        if (d.Tear == null) { d.TearKept.Add(new ClothSection { Id = id, Payload = payload }); break; }
                        long added = pr.U32();
                        if (added != d.Tear.AddedVertices) throw new ClothBlobException("the added vertices' offsets are for " + added + " vertices, the tear log added " + d.Tear.AddedVertices);
                        if (payload.Length != 4 + 12L * added) throw new ClothBlobException("the added vertices' offsets are " + payload.Length + " bytes for " + added + " vertices");
                        d.TearOffsets = ReadFloats(pr, 3 * (int)added, "an added vertex's offset");
                        break;
                    }
                    case ClothDrape.IdTearTags:
                    {
                        // (7.3a) groups and flags: per operation of section 5 in order u32 group, u8 flags; a count other than the log's is not corrupt (missing entries
                        // read as 0, 0; extra ones are dropped and not written back); another version, or one beside a kept log, is kept as it is
                        ushort gv = pr.U16();
                        if (gv != ClothTearLog.TagsVersion || d.TearKept.Count > 0) { d.TagsKept = new ClothSection { Id = id, Payload = payload }; break; }
                        long tags = pr.U32();
                        if (payload.Length != 6 + 5L * tags) throw new ClothBlobException("the groups section is " + payload.Length + " bytes for " + tags + " operations");
                        int ops = d.Tear?.Operations.Count ?? 0;
                        for (long k = 0; k < tags; k++)
                        {
                            uint g = (uint)pr.U32();
                            byte f = pr.U8();
                            if (k < ops) { d.Tear.Operations[(int)k].Group = g; d.Tear.Operations[(int)k].Flags = f; }
                        }
                        break;
                    }
                    default:
                        d.Unknown.Add(new ClothSection { Id = id, Payload = payload });
                        break;
                }
            }
            if (!r.AtEnd) throw new ClothBlobException((data.Length - r.Position) + " bytes after the last section");
            if (d.Offsets == null) throw new ClothBlobException("a drape of version 2 without its offsets (section 1)");
            if (d.Tear != null && d.TearOffsets == null) throw new ClothBlobException("a tear log (section 5) without the added vertices' offsets (section 6)");
            return d;
        }

        // ---------- (7.3) the tear log, section 5 ----------

        // The least bytes of one operation (kind, seed, pull, P, radius, V, C) and of one change (tri, action).
        const int OpMinBytes = 1 + 4 + 12 + 4 + 4 + 4 + 4, ChangeMinBytes = 5;

        /// <summary>Section 5's payload (version 1) of a drape of <paramref name="n"/> render vertices; a log that breaks the layout or names what it has not made throws
        /// <see cref="ClothBlobException"/>. Limits are not checked here: a log over them is kept and not applied (ClothTearLog.Replay).</summary>
        static ClothTearLog ReadTearLog(byte[] payload, int n)
        {
            var r = new Reader(payload, 0);
            r.U16();
            long ln = r.U32(), lt = r.U32();
            if (ln != n) throw new ClothBlobException("the tear log is of " + ln + " vertices, the drape of " + n);
            if (lt > int.MaxValue / 3) throw new ClothBlobException("a tear log of " + lt + " triangles");
            var log = new ClothTearLog { Vertices = n, Triangles = (int)lt };
            long count = r.U32();
            if (count * OpMinBytes > payload.Length) throw new ClothBlobException("a tear log of " + count + " operations in " + payload.Length + " bytes");
            long vertices = n, total = lt;
            var dead = new HashSet<long>();
            for (long i = 0; i < count; i++)
            {
                var op = new ClothTearOp { Kind = r.U8(), Seed = (uint)r.U32(), Pull = ReadFloats(r, 3, "a tear's pull") };
                long p = r.U32();
                if (p * 12 > payload.Length) throw new ClothBlobException("a tear path of " + p + " points in " + payload.Length + " bytes");
                op.Path = ReadFloats(r, 3 * (int)p, "a tear's path point");
                op.Radius = r.F32();
                if (float.IsNaN(op.Radius) || float.IsInfinity(op.Radius) || op.Radius < 0) throw new ClothBlobException("a tear's radius is not a finite number of at least 0");
                long v = r.U32();
                if (v * 12 > payload.Length) throw new ClothBlobException("a tear of " + v + " new vertices in " + payload.Length + " bytes");
                for (long k = 0; k < v; k++)
                {
                    long a = r.U32(), b = r.U32();
                    float t = r.F32();
                    if (a >= vertices || b >= vertices) throw new ClothBlobException("a new vertex of parents " + a + ", " + b + " of the " + vertices + " made");
                    if (float.IsNaN(t) || t < 0f || t > 1f) throw new ClothBlobException("a new vertex at a t outside 0 to 1");
                    if (a == b && t != 0f) throw new ClothBlobException("a split vertex (a = b) whose t is not 0");
                    op.Vertices.Add(new ClothTearVertex((int)a, (int)b, t));
                    vertices++;
                }
                long c = r.U32();
                if (c * ChangeMinBytes > payload.Length) throw new ClothBlobException("a tear of " + c + " triangle changes in " + payload.Length + " bytes");
                for (long k = 0; k < c; k++)
                {
                    long tri = r.U32();
                    byte action = r.U8();
                    var ch = new ClothTriangleChange { Triangle = (int)Math.Min(tri, int.MaxValue), Action = action };
                    switch (action)
                    {
                        case ClothTriangleChange.Repoint:
                        case ClothTriangleChange.Remove:
                            if (tri >= total || dead.Contains(tri)) throw new ClothBlobException("a change of triangle " + tri + ", which is not drawn (" + total + " made)");
                            if (action == ClothTriangleChange.Remove) dead.Add(tri);
                            break;
                        case ClothTriangleChange.Append:
                            if (tri >= total) throw new ClothBlobException("a triangle appended from triangle " + tri + " of the " + total + " made");
                            break;
                        default:
                            throw new ClothBlobException("a triangle change of action " + action);
                    }
                    if (action != ClothTriangleChange.Remove)
                    {
                        long c0 = r.U32(), c1 = r.U32(), c2 = r.U32();
                        if (c0 >= vertices || c1 >= vertices || c2 >= vertices) throw new ClothBlobException("a corner past the " + vertices + " vertices made");
                        ch.C0 = (int)c0; ch.C1 = (int)c1; ch.C2 = (int)c2;
                    }
                    if (action == ClothTriangleChange.Append)
                    {
                        ch.SubMesh = r.U16();
                        total++;
                    }
                    op.Triangles.Add(ch);
                }
                log.Operations.Add(op);
            }
            log.Digest = r.Bytes(ClothTearLog.DigestBytes);
            if (!r.AtEnd) throw new ClothBlobException((payload.Length - r.Position) + " bytes after the tear log's digest");
            return log;
        }

        /// <summary>Section 5's payload of <paramref name="log"/> for a drape of <paramref name="n"/> render vertices.</summary>
        static byte[] WriteTearLog(ClothTearLog log, int n)
        {
            if (log.Vertices != n) throw new ArgumentException("a tear log of " + log.Vertices + " vertices in a drape of " + n);
            if (log.Triangles < 0) throw new ArgumentException("a tear log of " + log.Triangles + " triangles");
            if (log.Digest == null || log.Digest.Length != ClothTearLog.DigestBytes) throw new ArgumentException("a tear log's digest is not " + ClothTearLog.DigestBytes + " bytes");
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, Encoding.UTF8, true))
            {
                w.Write(ClothTearLog.Version);
                w.Write((uint)log.Vertices);
                w.Write((uint)log.Triangles);
                w.Write((uint)log.Operations.Count);
                foreach (var op in log.Operations)
                {
                    if (op.Pull == null || op.Pull.Length != 3) throw new ArgumentException("a tear's pull is not 3 floats");
                    if (op.Path == null || op.Path.Length % 3 != 0) throw new ArgumentException("a tear's path is not 3 floats a point");
                    if (float.IsNaN(op.Radius) || float.IsInfinity(op.Radius) || op.Radius < 0) throw new ArgumentException("a tear's radius is not a finite number of at least 0");
                    w.Write(op.Kind);
                    w.Write(op.Seed);
                    WriteFloats(w, op.Pull, "a tear's pull");
                    w.Write((uint)(op.Path.Length / 3));
                    WriteFloats(w, op.Path, "a tear's path point");
                    w.Write(op.Radius);
                    w.Write((uint)op.Vertices.Count);
                    foreach (var v in op.Vertices)
                    {
                        if (v.A < 0 || v.B < 0) throw new ArgumentException("a new vertex's parent is below 0");
                        if (float.IsNaN(v.T) || v.T < 0f || v.T > 1f) throw new ArgumentException("a new vertex's t is outside 0 to 1");
                        w.Write((uint)v.A);
                        w.Write((uint)v.B);
                        w.Write(v.T);
                    }
                    w.Write((uint)op.Triangles.Count);
                    foreach (var c in op.Triangles)
                    {
                        if (c.Triangle < 0) throw new ArgumentException("a triangle change of id below 0");
                        w.Write((uint)c.Triangle);
                        w.Write(c.Action);
                        switch (c.Action)
                        {
                            case ClothTriangleChange.Remove:
                                break;
                            case ClothTriangleChange.Repoint:
                            case ClothTriangleChange.Append:
                                if (c.C0 < 0 || c.C1 < 0 || c.C2 < 0) throw new ArgumentException("a corner below 0");
                                w.Write((uint)c.C0);
                                w.Write((uint)c.C1);
                                w.Write((uint)c.C2);
                                if (c.Action == ClothTriangleChange.Append)
                                {
                                    if (c.SubMesh < 0 || c.SubMesh > ushort.MaxValue) throw new ArgumentException("a submesh outside 0 to 65,535");
                                    w.Write((ushort)c.SubMesh);
                                }
                                break;
                            default:
                                throw new ArgumentException("a triangle change of action " + c.Action);
                        }
                    }
                }
                w.Write(log.Digest);
            }
            return ms.ToArray();
        }

        static float[] ReadFloats(Reader r, int n, string what)
        {
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                float f = r.F32();
                if (float.IsNaN(f) || float.IsInfinity(f)) throw new ClothBlobException(what + " is not finite");
                o[i] = f;
            }
            return o;
        }

        /// <summary>Reads a drape, or gives what stops it.</summary>
        public static bool TryReadDrape(byte[] data, out ClothDrape d, out string error)
        {
            try
            {
                d = ReadDrape(data);
                error = null;
                return true;
            }
            catch (ClothBlobException e)
            {
                d = null;
                error = e.Message;
                return false;
            }
        }

        // ---------- bits ----------

        static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);

        static void PutU32(byte[] b, int at, uint v)
        {
            b[at] = (byte)v;
            b[at + 1] = (byte)(v >> 8);
            b[at + 2] = (byte)(v >> 16);
            b[at + 3] = (byte)(v >> 24);
        }

        /// <summary>The flags as bits: bit i mod 8 of byte i / 8, least significant first; ceil(n / 8) bytes.</summary>
        static byte[] Bits(bool[] flags)
        {
            var b = new byte[(flags.Length + 7) / 8];
            for (int i = 0; i < flags.Length; i++) if (flags[i]) b[i >> 3] |= (byte)(1 << (i & 7));
            return b;
        }

        /// <summary>The <paramref name="n"/> flags of the bits at <paramref name="at"/>; a bit set past the last is a blob that does not read.</summary>
        static bool[] Flags(byte[] b, int at, int n, string what)
        {
            var f = new bool[n];
            for (int i = 0; i < n; i++) f[i] = (b[at + (i >> 3)] & (1 << (i & 7))) != 0;
            if (n % 8 != 0 && (b[at + (n >> 3)] >> (n % 8)) != 0) throw new ClothBlobException("a bit is set past the last " + what + " (" + n + ")");
            return f;
        }

        // Little-endian reads with bounds: a read past the end is a blob that does not read.
        sealed class Reader
        {
            readonly byte[] b;
            int p;

            public Reader(byte[] b, int p)
            {
                this.b = b;
                this.p = p;
            }

            public int Position => p;
            public bool AtEnd => p == b.Length;

            void Need(long n)
            {
                if (n < 0 || p + n > b.Length) throw new ClothBlobException("the blob ends at byte " + b.Length + ", " + n + " more were needed at " + p);
            }

            public byte U8()
            {
                Need(1);
                return b[p++];
            }

            public ushort U16()
            {
                Need(2);
                ushort v = (ushort)(b[p] | b[p + 1] << 8);
                p += 2;
                return v;
            }

            public long U32()
            {
                Need(4);
                long v = (uint)(b[p] | b[p + 1] << 8 | b[p + 2] << 16 | b[p + 3] << 24);
                p += 4;
                return v;
            }

            public float F32()
            {
                Need(4);
                float v = BitConverter.IsLittleEndian ? BitConverter.ToSingle(b, p) : BitConverter.ToSingle(new[] { b[p + 3], b[p + 2], b[p + 1], b[p] }, 0);
                p += 4;
                return v;
            }

            /// <summary>A u32 length that fits the rest of the blob.</summary>
            public int Len()
            {
                long n = U32();
                Need(n);
                return (int)n;
            }

            public byte[] Bytes(int n)
            {
                Need(n);
                var o = new byte[n];
                Buffer.BlockCopy(b, p, o, 0, n);
                p += n;
                return o;
            }
        }
    }
}
