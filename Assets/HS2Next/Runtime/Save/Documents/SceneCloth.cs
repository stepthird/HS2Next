// The cloth blocks of a scene file. `chara.cloth`, the member of a character node's section after `ragdoll`: the worn parts that are cloth (one entry per garment renderer, keyed by
// part, renderer, ref, category and vertex count), each with its mode, its garment definition and its drape (`res/<sha256>.bin` blobs, Runtime/Scene/Cloth/ClothBlobs.cs), the values
// that differ from their defaults, its grabs and its broken seams; the parts whose chains the cloth foundation runs; and the body-mask switches (`masks`: upper, lower and bra, each
// game, off or coverage; a character may carry them without any cloth). `cloth`, the top-level member of scene.json after `scripts` and before `ext`: the values of the scene (the
// field's voxel, the skin offset, the substeps, the floor, other characters, the jump distance, the automatic re-settle after a pose change) and the item obstacles. Each is written
// only when it is not empty, and a scene with either is format revision 6 (revision 5 is public since 1.4.0). Unity-free save-layer classes: a node keeps one block (never null, empty
// by default); the scene keeps one world block (SceneModel.Cloth, null = the scene has none, never an empty one). Only the two cloth edit commands replace a block. Cards, coordinates
// and pose files never carry cloth.
//
// `values` objects are held member for member as read (ClothValueSet): this layer knows no value name, so every member is kept; the names, defaults and limits are ClothValues'
// (Runtime/Scene/Cloth), which writes only what differs from a default. The scene block's own members are known here, each written only when it differs from its default.
// `parts` are written by part key then renderer (ordinal), `chains` by part key and `masks` after them (each switch only when it is not game, the object only when one is);
// `obstacles` by node id, `broken` ascending; grabs in their order.
// (7.3a) `looks` after `masks` and before `strands`, by part key then renderer: per worn garment renderer (cloth or not) its garment key, its tear look's values that differ
// from their defaults (ClothValues, scope Look) and its small holes ({at, r, seed, from, group?}: a sphere in rest space, in the order made; at most 64 act). A block holding only
// `looks` is not empty (revision 6). The runtime's codes cloth.look.mismatch, cloth.look.unreadable, cloth.look.shader, cloth.look.substitute and cloth.holes.merged.
// (7.4) A chain entry is {part, ref, values?, paint?, neighbours?}: `values` the chain values of ClothValues' table that differ from their
// defaults (7.1's chainBend, chainReach and chainRadius are unknown members since 7.4: kept, not applied), `paint` per chain root name (ordinal) {shape?, angle?} with one
// integer per particle of that chain in its build order (shape a percent 0-400, 100 unpainted; angle degrees 0-180, -1 unpainted; a value outside them fails the read;
// a root whose arrays hold nothing painted and no unknown member is not written), `neighbours` {pairs, rings, none} (strands `<root>/<leaf>`, a tip `<last bone>#tip`;
// a pair is two different strands, a ring at least two; written whole when set: the runtime sets it only when the part's set differs from the rule's). Entries are
// one per part and ref: an entry whose ref is not the worn part's is inactive (kept, written back, revived when the ref matches again), so a part may hold an inactive
// entry beside the worn one's. The scene block gains `wind` after `resettleAuto` (SceneClothWind: speed, yaw, pitch, gust, gustPeriod, turbulence, scale, seed, map,
// each written only when not its default, the object only when one is). The runtime's codes hair.* (ChainFindings).
//
// The reader binds strictly (a wrong type fails the load as for every core member, a JSON null included; `part`, `renderer`, `ref`, `category`, `vertices`, a grab's `vertex` and `to`,
// a chain's `part` and `ref`, an obstacle's `node`, a look entry's garment key and a small hole's `at`, `r`, `seed` and `from` (not its `group`) are required) and repairs nothing away: the excess over a limit and a second entry for one garment stay in the document and are
// written back, each is reported (cloth.limit), and the Applied members below say what acts (the first in the writer's order, into which the reader puts `parts`, `chains`,
// `looks` and `obstacles`, so a save does not change it). A part key that names no part is kept and inactive (cloth.badPart). An unknown mode,
// floor or shape is kept (json.unknownEnum) and acts as the default; a mask switch of another state than game, off or coverage is kept (cloth.range) and acts as game. An unknown
// member is kept at every level, `strands` (reserved) too. Besides that order and a scene's `maxSubsteps` of 4 x `substeps` (held as unset, as an edit leaves it), a grab without an id
// of the form [a-z0-9]{1,16}, or with the id of an earlier grab of its entry, is the one thing the reader changes: it gets a derived id (cloth.id).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save
{
    /// <summary>The limits of the cloth blocks. A command beyond one is refused (<see cref="ClothFindings.Limit"/>); a file's excess is kept in the document, reported and not applied.</summary>
    public static class ClothLimits
    {
        /// <summary>Cloth entries (`parts`) of one character.</summary>
        public const int MaxParts = 64;
        /// <summary>Chain entries (`chains`) of one character, counted apart from the parts by the same number.</summary>
        public const int MaxChains = 64;
        /// <summary>Grabs of one entry.</summary>
        public const int MaxGrabs = 16;
        /// <summary>Seams and buttons of one garment definition.</summary>
        public const int MaxSeams = 4096;
        /// <summary>Item obstacles of a scene.</summary>
        public const int MaxObstacles = 32;
        /// <summary>The longest grab id.</summary>
        public const int MaxGrabId = 16;
        /// <summary>Bones a weight re-paint adds to one garment (a drape's section 4).</summary>
        public const int MaxAddedBones = 4096;
        /// <summary>(7.3a) Look entries (`looks`) of one character.</summary>
        public const int MaxLooks = 64;
        /// <summary>(7.3a) Small holes of one look entry (one garment renderer); a new one past them merges the two nearest first.</summary>
        public const int MaxHoles = 64;
    }

    /// <summary>Finding codes of the cloth foundation.</summary>
    public static class ClothFindings
    {
        /// <summary>Warning (reader): entries over a limit, a second entry for one garment or one chain part, a second obstacle of one node; kept, not applied. Also the word a refused
        /// command gives. Warning (runtime): a mesh obstacle whose field would pass BodyField.MaxNodes; it acts as its box.</summary>
        public const string Limit = "cloth.limit";
        /// <summary>Info: a value outside its limits or of another type than its own; kept, clamped (or its default) when applied.</summary>
        public const string Range = "cloth.range";
        /// <summary>Warning (reader): a part key that names no part; kept, inactive.</summary>
        public const string BadPart = "cloth.badPart";
        /// <summary>Info (reader): a grab without an id of the form [a-z0-9]{1,16}, or with the id of an earlier grab of its entry; it takes a derived id.</summary>
        public const string Id = "cloth.id";
        /// <summary>Warning (runtime): an entry whose garment key matches no worn renderer; kept unchanged, inactive, revived when the key matches again.</summary>
        public const string Missing = "cloth.missing";
        /// <summary>Warning (runtime): the renderer's mesh cannot be read; no instance.</summary>
        public const string MeshUnreadable = "cloth.meshUnreadable";
        /// <summary>Warning (runtime): another writer put a mesh of another vertex count on the renderer; the instance is dropped.</summary>
        public const string MeshChanged = "cloth.meshChanged";
        /// <summary>Warning (runtime): the drape's vertex count is not the renderer's (the garment changed); the drape is not used.</summary>
        public const string DrapeMismatch = "cloth.drapeMismatch";
        /// <summary>Warning (runtime): a garment definition whose key is not the renderer's; the definition is not used, the defaults act.</summary>
        public const string DefMismatch = "cloth.defMismatch";
        /// <summary>Error: a definition or drape blob that does not read (magic, version, flags, lengths, counts, JSON); not used.</summary>
        public const string BlobCorrupt = "cloth.blobCorrupt";
        /// <summary>Warning (runtime): a definition or drape the block names is not in the scene's resources; not used.</summary>
        public const string BlobMissing = "cloth.blobMissing";
        /// <summary>Warning (store): index.json missing or unreadable; the store reads as empty and the file is kept (copied to index.json.bad before the next write).</summary>
        public const string StoreUnreadable = "cloth.storeUnreadable";
        /// <summary>Error (store): a write failed; the scene keeps its copy.</summary>
        public const string StoreWrite = "cloth.storeWrite";
        /// <summary>Warning (store): a blob whose content does not equal its name; not used.</summary>
        public const string StoreCorrupt = "cloth.storeCorrupt";
        /// <summary>(7.3) Warning (runtime): a drape's tear log does not replay on the garment's mesh (another mesh, an unknown log version or operation kind); the tear is dropped and
        /// the drape keeps its source vertices' offsets (the garment shows untorn).</summary>
        public const string TearMismatch = "cloth.tearMismatch";
        /// <summary>(7.3) Info: a tearable garment's limit, named when tearing is armed or a pull tears.</summary>
        public const string TearLimit = "cloth.tearLimit";
        /// <summary>(7.3) Warning: a take-off lifted particles off with the body's contact off because their limb had not left an opening; names the openings.</summary>
        public const string TakeoffForced = "cloth.takeoffForced";
        /// <summary>(7.3) The cloth's character plays: a follow, a slide, a tear or a take-off waits until the motion stops (busy).</summary>
        public const string FollowPlays = "cloth.followPlays";
        /// <summary>(7.3) A garment without an opening to slide.</summary>
        public const string NoOpening = "cloth.noOpening";
        /// <summary>(7.3) Warning: a renderer of a taken-off part that is not cloth did not fall and is not in the item.</summary>
        public const string TakeoffLeftOut = "cloth.takeoffLeftOut";
        /// <summary>(7.3) Info: a follow cancelled while its target kept moving; the automatic follow of those grabs waits until their targets have moved again and then stood still.</summary>
        public const string FollowSuspended = "cloth.followSuspended";
        /// <summary>(7.3a) Warning (runtime, once per character): a look entry whose `vertices` is not the worn renderer's mesh's (same part, renderer, ref and category); kept,
        /// inactive (its holes are not drawn).</summary>
        public const string LookMismatch = "cloth.look.mismatch";
        /// <summary>(7.3a) Warning (runtime): the renderer's mesh cannot be read; no small holes or frayed hems on it.</summary>
        public const string LookUnreadable = "cloth.look.unreadable";
        /// <summary>(7.3a) Info (runtime): a slot's shader cannot draw the frayed look; tears show as plain cuts and small holes are not drawn.</summary>
        public const string LookShader = "cloth.look.shader";
        /// <summary>(7.3a) Info (runtime): a slot drawn by the substitute shader (URP/Lit); tears show as plain cuts, no fray.</summary>
        public const string LookSubstitute = "cloth.look.substitute";
        /// <summary>(7.3a) Info, once a renderer: it holds 64 small holes and a new one merged the two nearest.</summary>
        public const string HolesMerged = "cloth.holes.merged";
    }

    /// <summary>(7.4) The findings of a part under hair physics (18.3): codes only, the runtime's; no serialized member.</summary>
    public static class ChainFindings
    {
        /// <summary>Info: the neighbour rule found no pair on the part; each strand swings on its own.</summary>
        public const string NoNeighbours = "hair.noNeighbours";
        /// <summary>Info: particles on a zero-length segment sit on their target (with the count).</summary>
        public const string Degenerate = "hair.degenerate";
        /// <summary>Info: some strands branch; a branching bone takes the best-fit rotation of its children.</summary>
        public const string Tree = "hair.tree";
        /// <summary>Info: chains made for a fixed physics rate (AnimatePhysics).</summary>
        public const string UpdateMode = "hair.updateMode";
        /// <summary>Warning: another part writes the same bones; the later part in the list wins.</summary>
        public const string SharedBones = "hair.sharedBones";
        /// <summary>Info: the body's skinned field is being baked; the chains collide with the fitted shapes until it is done.</summary>
        public const string FieldPending = "hair.fieldPending";
        /// <summary>Warning: a garment whose mesh cannot be read is no surface for the chains.</summary>
        public const string SurfaceSkipped = "hair.surfaceSkipped";
        /// <summary>Info: small holes drawn on a garment are not holes for the chains.</summary>
        public const string ShaderHoles = "hair.shaderHoles";
        /// <summary>Warning: a chain entry whose ref is not the worn part's; kept unchanged, inactive, revived when the ref matches again.</summary>
        public const string Missing = "hair.missing";
        /// <summary>Warning: painted values whose array is not of its chain's particle count; kept, not applied.</summary>
        public const string PaintMismatch = "hair.paintMismatch";
        /// <summary>Info: points too close to the point before them to collide (their rest under their contact distance); they follow it (with the count).</summary>
        public const string Riding = "hair.riding";
    }

    /// <summary>The part keys of the cloth blocks, as the material commands name parts: <c>clothes:&lt;kind or 0..7&gt;</c>, <c>hair:&lt;part or 0..3&gt;</c>, <c>acc:&lt;id&gt;</c>.</summary>
    public static class ClothPartKeys
    {
        public const string ClothesPrefix = "clothes:", HairPrefix = "hair:", AccessoryPrefix = "acc:";

        /// <summary>The kind of a part key.</summary>
        public enum Kind { None, Clothes, Hair, Accessory }

        /// <summary>The key's canonical form (the names: <c>clothes:top</c>, <c>hair:back</c>, <c>acc:&lt;id&gt;</c>), or null when it names no part.</summary>
        public static string Canonical(string key)
        {
            if (key == null) return null;
            if (key.StartsWith(ClothesPrefix, StringComparison.Ordinal))
            {
                int k = Index(key.Substring(ClothesPrefix.Length), ClothesSet.Names);
                return k < 0 ? null : ClothesPrefix + ClothesSet.Names[k];
            }
            if (key.StartsWith(HairPrefix, StringComparison.Ordinal))
            {
                int k = Index(key.Substring(HairPrefix.Length), HairData.PartNames);
                return k < 0 ? null : HairPrefix + HairData.PartNames[k];
            }
            if (key.StartsWith(AccessoryPrefix, StringComparison.Ordinal))
                return JsonText.IsId(key.Substring(AccessoryPrefix.Length)) ? key : null;
            return null;
        }

        static int Index(string text, string[] names)
        {
            int k = Array.IndexOf(names, text);
            if (k >= 0) return k;
            return text.Length == 1 && text[0] >= '0' && text[0] - '0' < names.Length ? text[0] - '0' : -1;
        }

        /// <summary>True when <paramref name="key"/> names a part.</summary>
        public static bool IsPart(string key) => Canonical(key) != null;

        /// <summary>The kind of part <paramref name="key"/> names.</summary>
        public static Kind KindOf(string key)
        {
            var c = Canonical(key);
            if (c == null) return Kind.None;
            if (c.StartsWith(ClothesPrefix, StringComparison.Ordinal)) return Kind.Clothes;
            if (c.StartsWith(HairPrefix, StringComparison.Ordinal)) return Kind.Hair;
            return Kind.Accessory;
        }

        /// <summary>The clothes kind (0..7) of a <c>clothes:</c> key, else -1.</summary>
        public static int ClothesIndex(string key)
        {
            var c = Canonical(key);
            return c != null && c.StartsWith(ClothesPrefix, StringComparison.Ordinal) ? Array.IndexOf(ClothesSet.Names, c.Substring(ClothesPrefix.Length)) : -1;
        }

        /// <summary>True when both keys name the same part (two spellings of one part included), or are the same text when neither names a part.</summary>
        public static bool Same(string a, string b)
        {
            var ca = Canonical(a);
            var cb = Canonical(b);
            return ca != null || cb != null ? string.Equals(ca, cb, StringComparison.Ordinal) : string.Equals(a, b, StringComparison.Ordinal);
        }

        /// <summary>The forms, for a message.</summary>
        public static string List() =>
            "clothes:<" + string.Join("|", ClothesSet.Names) + "|0..7>, hair:<" + string.Join("|", HairData.PartNames) + "|0..3> or acc:<id>";
    }

    /// <summary>The key of a garment (ZQ5): the part, the renderer, the item's ref, its category and the renderer's vertex count. An entry acts only on the worn renderer of the same key.</summary>
    public readonly struct ClothGarmentKey : IEquatable<ClothGarmentKey>
    {
        public readonly string Part, Renderer, Ref;
        public readonly int Category, Vertices;

        public ClothGarmentKey(string part, string renderer, string itemRef, int category, int vertices)
        {
            Part = part;
            Renderer = renderer;
            Ref = itemRef;
            Category = category;
            Vertices = vertices;
        }

        /// <summary>Equal parts (<see cref="ClothPartKeys.Same"/>), renderers, refs (ordinal), categories and vertex counts.</summary>
        public bool Equals(ClothGarmentKey o) =>
            ClothPartKeys.Same(Part, o.Part) && string.Equals(Renderer, o.Renderer, StringComparison.Ordinal) && string.Equals(Ref, o.Ref, StringComparison.Ordinal) &&
            Category == o.Category && Vertices == o.Vertices;

        public override bool Equals(object obj) => obj is ClothGarmentKey o && Equals(o);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (ClothPartKeys.Canonical(Part) ?? Part ?? "").GetHashCode();
                h = h * 31 + (Renderer ?? "").GetHashCode();
                h = h * 31 + (Ref ?? "").GetHashCode();
                return (h * 31 + Category) * 31 + Vertices;
            }
        }

        public override string ToString() => Part + " " + Renderer + " (" + Ref + ", category " + Category.ToString(CultureInfo.InvariantCulture) + ", " + Vertices.ToString(CultureInfo.InvariantCulture) + " vertices)";
    }

    /// <summary>A `values` object: every member as read, in its order (this layer knows no value name; ClothValues gives them their names, defaults and limits). Empty and then not
    /// written when it holds no member.</summary>
    public sealed class ClothValueSet : DocObject
    {
        /// <summary>True with no member.</summary>
        public bool IsEmpty => Unknown == null || Unknown.IsEmpty;

        /// <summary>The members in their order.</summary>
        public IReadOnlyList<KeyValuePair<string, JToken>> Members => Unknown?.Members ?? (IReadOnlyList<KeyValuePair<string, JToken>>)Array.Empty<KeyValuePair<string, JToken>>();

        /// <summary>Member <paramref name="name"/> as held (not a copy), or null.</summary>
        public JToken Get(string name) => Unknown?.Get(name);

        public bool Has(string name) => Get(name) != null;

        /// <summary>Replaces every member by <paramref name="members"/> in the order given (copies of the tokens).</summary>
        public void SetMembers(IEnumerable<KeyValuePair<string, JToken>> members)
        {
            var l = new JsonLeftovers();
            if (members != null) foreach (var m in members) l.Add(m.Key, m.Value?.DeepClone() ?? JValue.CreateNull());
            Unknown = l.IsEmpty ? null : l;
        }

        /// <summary>The members as a new JSON object.</summary>
        public JObject ToJObject()
        {
            var o = new JObject();
            foreach (var m in Members) o.Add(m.Key, m.Value.DeepClone());
            return o;
        }

        /// <summary>A set of the members of <paramref name="o"/> in its order (copies); null gives an empty set.</summary>
        public static ClothValueSet From(JObject o)
        {
            var s = new ClothValueSet();
            if (o != null) s.SetMembers(o.Properties().Select(p => new KeyValuePair<string, JToken>(p.Name, p.Value)));
            return s;
        }

        /// <summary>A deep copy.</summary>
        public ClothValueSet Clone() => new ClothValueSet { Unknown = Unknown?.Clone() };

        internal override void ReadMembers(DocReader r) { }
        internal override void WriteMembers(CanonicalJsonWriter w) { }
    }

    /// <summary>The object form of a point: a node, or a bone of a character node, and an offset in its space. The world form is <see cref="At"/> and is written as <c>[x, y, z]</c>.</summary>
    public sealed class ClothPoint : DocObject
    {
        /// <summary>The point in world space; null on a point of a node.</summary>
        public Vec3? At;
        /// <summary>The node's id; null on a world point.</summary>
        public string Key;
        /// <summary>The bone of that node; empty for the node itself.</summary>
        public string Bone = "";
        /// <summary>The point in the space of the node or the bone.</summary>
        public Vec3 Offset = Vec3.Zero;

        /// <summary>True for a world point.</summary>
        public bool IsWorld => At.HasValue;

        public static ClothPoint World(Vec3 at) => new ClothPoint { At = at };
        public static ClothPoint Of(string nodeId, string bone, Vec3 offset) => new ClothPoint { Key = nodeId, Bone = bone ?? "", Offset = offset };

        /// <summary>Reads member <paramref name="name"/> of <paramref name="r"/>: an array of 3 numbers or an object {key, bone?, offset?}; required.</summary>
        internal static ClothPoint ReadMember(DocReader r, string name)
        {
            var v = r.ValueReq(name);
            if (v.Type == JTokenType.Array) return World(v.AsV3());
            if (v.Type != JTokenType.Object) throw v.Error("a point: [x, y, z] or {key, bone, offset}");
            return ReadNew<ClothPoint>(v.AsObj());
        }

        /// <summary>Writes member <paramref name="name"/>: the world form as [x, y, z], else the object.</summary>
        internal void WriteMember(CanonicalJsonWriter w, string name)
        {
            if (At.HasValue) w.V3(name, At.Value);
            else WriteTo(w, name);
        }

        internal override void ReadMembers(DocReader r)
        {
            At = null;
            Key = r.Id("key");
            Bone = r.Str("bone", Bone);
            Offset = r.V3("offset", Offset);
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqId(w, "key", Key);
            if (!string.IsNullOrEmpty(Bone)) w.Str("bone", Bone);
            w.V3("offset", Offset);
        }
    }

    /// <summary>A grab of an entry: the particles round a render vertex pulled to a target until it is released.</summary>
    public sealed class ClothGrab : DocObject
    {
        public const float DefaultRadius = 0.05f, DefaultCompliance = 1e-7f;

        /// <summary>Unique in the entry, [a-z0-9]{1,16}.</summary>
        public string Id = "";
        /// <summary>The render vertex at the grab's centre.</summary>
        public int Vertex;
        /// <summary>Units.</summary>
        public float Radius = DefaultRadius;
        /// <summary>The target; never null in a written grab.</summary>
        public ClothPoint To = ClothPoint.World(Vec3.Zero);
        public float Compliance = DefaultCompliance;

        /// <summary>True for an id of the form [a-z0-9]{1,16}.</summary>
        public static bool IsId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > ClothLimits.MaxGrabId) return false;
            foreach (char c in id) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))) return false;
            return true;
        }

        internal override void ReadMembers(DocReader r)
        {
            Id = r.Str("grab", "");
            Vertex = r.Int("vertex");
            Radius = r.F32("radius", Radius);
            To = ClothPoint.ReadMember(r, "to");
            Compliance = r.F32("compliance", Compliance);
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqStr(w, "grab", Id);
            w.Int("vertex", Vertex);
            w.F32("radius", Radius);
            if (To == null) throw new SaveFormatException(SaveErrorCode.BadDocument, "a grab without a target", w.Entry, w.Path);
            To.WriteMember(w, "to");
            w.F32("compliance", Compliance);
        }
    }

    /// <summary>One cloth entry: a worn garment renderer under the foundation.</summary>
    public sealed class ClothPartEntry : DocObject
    {
        public const string ModeStill = "still", ModeLive = "live";

        static readonly string[] modes = { ModeStill, ModeLive };

        /// <summary>The modes.</summary>
        public static IReadOnlyList<string> Modes => modes;

        /// <summary>The part key (ClothPartKeys).</summary>
        public string Part = "";
        /// <summary>The renderer's name.</summary>
        public string Renderer = "";
        /// <summary>The worn item's ref.</summary>
        public string Ref;
        public int Category;
        /// <summary>The renderer's mesh's vertex count.</summary>
        public int Vertices;
        /// <summary><see cref="ModeStill"/> (the default, not written) or <see cref="ModeLive"/>; an unknown string is kept and acts as still.</summary>
        public string Mode = ModeStill;
        /// <summary>The garment definition, a `res/&lt;sha256&gt;.bin` name; null: the defaults.</summary>
        public string Def;
        /// <summary>The drape, a `res/&lt;sha256&gt;.bin` name; null: undraped.</summary>
        public string Drape;
        public ClothValueSet Values = new ClothValueSet();
        public List<ClothGrab> Grabs = new List<ClothGrab>();
        /// <summary>Indices into the definition's seam list; written ascending.</summary>
        public List<int> Broken = new List<int>();

        /// <summary>The garment key.</summary>
        public ClothGarmentKey Key => new ClothGarmentKey(Part, Renderer, Ref, Category, Vertices);

        /// <summary>The mode as it acts.</summary>
        public string AppliedMode => string.Equals(Mode, ModeLive, StringComparison.Ordinal) ? ModeLive : ModeStill;

        /// <summary>True when the mode acts as live.</summary>
        public bool IsLive => AppliedMode == ModeLive;

        /// <summary>The grab with <paramref name="id"/>, or null.</summary>
        public ClothGrab FindGrab(string id)
        {
            foreach (var g in Grabs) if (string.Equals(g.Id, id, StringComparison.Ordinal)) return g;
            return null;
        }

        /// <summary>The first of <c>g1</c>, <c>g2</c>, … no grab of the entry has.</summary>
        public string NextGrabId()
        {
            for (int n = 1; ; n++)
            {
                string id = "g" + n.ToString(CultureInfo.InvariantCulture);
                if (FindGrab(id) == null) return id;
            }
        }

        /// <summary>The grabs that act: the first <see cref="ClothLimits.MaxGrabs"/>.</summary>
        public IEnumerable<ClothGrab> AppliedGrabs() => Grabs.Take(ClothLimits.MaxGrabs);

        /// <summary>The blobs the entry names: its definition and its drape, when set.</summary>
        public IEnumerable<string> ResNames()
        {
            if (Def != null) yield return Def;
            if (Drape != null) yield return Drape;
        }

        internal override void ReadMembers(DocReader r)
        {
            Part = r.Str("part");
            Renderer = r.Str("renderer");
            Ref = r.Ref("ref");
            Category = r.Int("category");
            Vertices = r.Int("vertices");
            Mode = r.EnumStr("mode", Mode, modes);
            Def = r.Res("def", null);
            Drape = r.Res("drape", null);
            Values.ReadFrom(r.Obj("values"));
            var items = r.ObjArray("grabs");
            Grabs = new List<ClothGrab>(items.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < items.Count; i++)
            {
                var g = ReadNew<ClothGrab>(items[i]);
                g.Id = ClothRead.UniqueGrabId(g.Id, ids, "cloth/" + Part + "/" + Renderer + "/grab/", i, items[i]);
                Grabs.Add(g);
            }
            Broken = new List<int>(r.IntArray("broken", Array.Empty<int>()));
            if (!ClothPartKeys.IsPart(Part)) r.Report(FindingSeverity.Warning, ClothFindings.BadPart, "part", (Part.Length == 0 ? "no part" : "\"" + Part + "\" names no part") + "; kept, inactive");
            ClothRead.Over(r, "grabs", Grabs.Count, ClothLimits.MaxGrabs, "grabs");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqStr(w, "part", Part);
            ReqStr(w, "renderer", Renderer);
            ReqRef(w, "ref", Ref);
            w.Int("category", Category);
            w.Int("vertices", Vertices);
            if (Mode == null) { w.Name("mode"); throw new SaveFormatException(SaveErrorCode.BadDocument, "required string is null", w.Entry, w.Path); }
            if (!string.Equals(Mode, ModeStill, StringComparison.Ordinal)) w.Str("mode", Mode);
            if (Def != null) w.Res("def", Def);
            if (Drape != null) w.Res("drape", Drape);
            if (!Values.IsEmpty) Values.WriteTo(w, "values");
            if (Grabs.Count > 0) WriteList(w, "grabs", Grabs);
            if (Broken.Count > 0)
            {
                var b = Broken.ToArray();
                Array.Sort(b);
                w.IntArray("broken", b);
            }
        }
    }

    /// <summary>
    /// (7.4) The painted values of one chain of a part (`paint.&lt;root&gt;` of a chain entry): one integer per particle of the chain in its build order (root first, tips
    /// included). <see cref="Shape"/> a multiplier of the shape stiffness in percent (0-400, <see cref="UnpaintedShape"/> 100 unpainted), <see cref="Angle"/> a movable
    /// angle in degrees (0-180, <see cref="UnpaintedAngle"/> -1 unpainted); null: the array is absent (every particle unpainted). An array whose length is not the chain's
    /// particle count is kept and not applied (the runtime's hair.paintMismatch). A value outside its range, or of another type, fails the read; unknown members are kept.
    /// </summary>
    public sealed class ClothPaintedChain : DocObject
    {
        /// <summary>The members' names.</summary>
        public const string ShapeName = "shape", AngleName = "angle";
        /// <summary>The unpainted values and the ranges.</summary>
        public const int UnpaintedShape = 100, MinShape = 0, MaxShape = 400, UnpaintedAngle = -1, MinAngle = 0, MaxAngle = 180;

        /// <summary>Percent per particle; null when absent.</summary>
        public int[] Shape;
        /// <summary>Degrees per particle (-1 unpainted); null when absent.</summary>
        public int[] Angle;

        /// <summary>True for a shape value of the format: 0-400.</summary>
        public static bool IsShape(int v) => v >= MinShape && v <= MaxShape;

        /// <summary>True for an angle value of the format: -1 (unpainted) or 0-180.</summary>
        public static bool IsAngle(int v) => v == UnpaintedAngle || (v >= MinAngle && v <= MaxAngle);

        /// <summary>True when <paramref name="shape"/> holds a value other than 100.</summary>
        public static bool ShapePainted(int[] shape) => shape != null && Array.Exists(shape, v => v != UnpaintedShape);

        /// <summary>True when <paramref name="angle"/> holds a value other than -1.</summary>
        public static bool AnglePainted(int[] angle) => angle != null && Array.Exists(angle, v => v != UnpaintedAngle);

        /// <summary>True when either array holds a painted value.</summary>
        public bool IsPainted => ShapePainted(Shape) || AnglePainted(Angle);

        /// <summary>Written only when painted or holding an unknown member (a chain whose arrays are all unpainted is not written).</summary>
        public bool IsWritten => IsPainted || (Unknown != null && !Unknown.IsEmpty);

        /// <summary>The array of <paramref name="channel"/> (<see cref="ShapeName"/> or <see cref="AngleName"/>), or null.</summary>
        public int[] Get(string channel) => channel == ShapeName ? Shape : channel == AngleName ? Angle : null;

        /// <summary>The unpainted value of <paramref name="channel"/>.</summary>
        public static int UnpaintedOf(string channel) => channel == AngleName ? UnpaintedAngle : UnpaintedShape;

        /// <summary>A deep copy.</summary>
        public ClothPaintedChain Clone() => new ClothPaintedChain { Shape = (int[])Shape?.Clone(), Angle = (int[])Angle?.Clone(), Unknown = Unknown?.Clone() };

        static int[] ReadArray(DocValue v, bool angle)
        {
            var a = v.AsIntArray();
            if (v.Token is JArray arr)
                for (int i = 0; i < a.Length; i++)
                    if (angle ? !IsAngle(a[i]) : !IsShape(a[i]))
                        throw new DocValue(arr[i], v.Context).Error(angle ? "an angle: -1 (unpainted) or 0-180 degrees" : "a shape: 0-400 percent (100 unpainted)");
            return a;
        }

        internal override void ReadMembers(DocReader r)
        {
            Shape = r.Optional(ShapeName, (int[])null, v => ReadArray(v, false));
            Angle = r.Optional(AngleName, (int[])null, v => ReadArray(v, true));
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            if (Shape != null) { w.Name(ShapeName); w.IntArray(Shape); }
            if (Angle != null) { w.Name(AngleName); w.IntArray(Angle); }
        }
    }

    /// <summary>
    /// (7.4) The lateral neighbours of a part (`neighbours` of a chain entry, and HNCG section 7 of a part-level garment definition, 15.2):
    /// pairs of strands, rings of strands, and <see cref="None"/> (no lateral constraints). A strand is named <c>&lt;root bone&gt;/&lt;leaf bone&gt;</c> (a tip
    /// <c>&lt;last bone&gt;#tip</c>); which strand a name finds is the runtime's business. A pair is two different non-empty strands and a ring at least two different
    /// ones, else the read fails; unknown members are kept. Written whole (pairs, rings, none) whenever it is set.
    /// </summary>
    public sealed class ClothChainNeighbours : DocObject
    {
        /// <summary>The member name in a chain entry.</summary>
        public const string MemberName = "neighbours";
        /// <summary>The members' names.</summary>
        public const string PairsName = "pairs", RingsName = "rings", NoneName = "none";

        /// <summary>Pairs of two strands, in their order.</summary>
        public List<string[]> Pairs = new List<string[]>();
        /// <summary>Rings of strands (each closed: its last strand pairs with its first), in their order.</summary>
        public List<string[]> Rings = new List<string[]>();
        /// <summary>True: no lateral constraints on the part.</summary>
        public bool None;

        /// <summary>What makes <paramref name="pair"/> no pair (null, not two strands, an empty or repeated strand), or null.</summary>
        public static string PairProblem(IReadOnlyList<string> pair)
        {
            if (pair == null || pair.Count != 2) return "a pair is two strands";
            if (string.IsNullOrEmpty(pair[0]) || string.IsNullOrEmpty(pair[1])) return "a strand is a non-empty name";
            return string.Equals(pair[0], pair[1], StringComparison.Ordinal) ? "a pair of one strand: " + pair[0] : null;
        }

        /// <summary>What makes <paramref name="ring"/> no ring (null, fewer than two strands, an empty or repeated strand), or null.</summary>
        public static string RingProblem(IReadOnlyList<string> ring)
        {
            if (ring == null || ring.Count < 2) return "a ring is at least two strands";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in ring)
            {
                if (string.IsNullOrEmpty(s)) return "a strand is a non-empty name";
                if (!seen.Add(s)) return "a ring names the strand " + s + " twice";
            }
            return null;
        }

        /// <summary>The first pair or ring that breaks its rule, or null (an edit checks the set it was given; a set read from text has none).</summary>
        public string Problem()
        {
            if (Pairs == null || Rings == null) return "pairs and rings are lists";
            for (int i = 0; i < Pairs.Count; i++) { var p = PairProblem(Pairs[i]); if (p != null) return "pairs[" + i + "]: " + p; }
            for (int i = 0; i < Rings.Count; i++) { var p = RingProblem(Rings[i]); if (p != null) return "rings[" + i + "]: " + p; }
            return null;
        }

        /// <summary>True when the pair a, b (either way round) is held.</summary>
        public bool HasPair(string a, string b) =>
            Pairs.Exists(p => p != null && p.Length == 2 && ((p[0] == a && p[1] == b) || (p[0] == b && p[1] == a)));

        /// <summary>A deep copy.</summary>
        public ClothChainNeighbours Clone() => new ClothChainNeighbours
        {
            Pairs = Pairs.ConvertAll(p => (string[])p?.Clone()), Rings = Rings.ConvertAll(p => (string[])p?.Clone()), None = None, Unknown = Unknown?.Clone(),
        };

        /// <summary>True when the known members and the unknown members are equal (pairs and rings in their order).</summary>
        public bool SameAs(ClothChainNeighbours o) => o != null && ToJson() == o.ToJson();

        static string[] ReadPair(DocValue v)
        {
            var a = v.AsStrArray();
            var why = PairProblem(a);
            if (why != null) throw v.Error("a pair of two different strands (" + why + ")");
            return a;
        }

        static string[] ReadRing(DocValue v)
        {
            var a = v.AsStrArray();
            var why = RingProblem(a);
            if (why != null) throw v.Error("a ring of at least two different strands (" + why + ")");
            return a;
        }

        internal override void ReadMembers(DocReader r)
        {
            Pairs = r.Array(PairsName, ReadPair);
            Rings = r.Array(RingsName, ReadRing);
            None = r.Bool(NoneName, false);
        }

        static void WriteLists(CanonicalJsonWriter w, string name, List<string[]> lists)
        {
            w.Name(name);
            string at = w.Path;
            w.StartArray();
            if (lists != null)
                for (int i = 0; i < lists.Count; i++)
                {
                    if (lists[i] == null) throw NullElement(w, at, i);
                    w.StrArray(lists[i]);
                }
            w.EndArray();
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            WriteLists(w, PairsName, Pairs);
            WriteLists(w, RingsName, Rings);
            w.Bool(NoneName, None);
        }

        /// <summary>The canonical JSON bytes (UTF-8, trailing LF): HNCG section 7's payload.</summary>
        public byte[] ToBytes() => CanonicalJsonWriter.ToDocumentBytes(MemberName, WriteTo);

        /// <summary>The canonical JSON text (no trailing LF).</summary>
        public string ToJson()
        {
            var b = ToBytes();
            return Encoding.UTF8.GetString(b, 0, b.Length - 1);
        }

        /// <summary>Reads a set from JSON text (one object) with the reader rules; a syntax or type error throws <see cref="SaveFormatException"/>. Never null.</summary>
        public static ClothChainNeighbours Parse(string json, FindingList findings = null, string entry = MemberName) =>
            FromToken(DocReader.ParseText(json ?? "", entry), findings, entry);

        /// <summary>Reads a set from UTF-8 JSON bytes (HNCG section 7's payload); a syntax or type error throws <see cref="SaveFormatException"/>.</summary>
        public static ClothChainNeighbours FromBytes(byte[] utf8, string entry = MemberName)
        {
            var n = new ClothChainNeighbours();
            n.ReadFrom(new DocReader(DocReader.Parse(utf8, entry), new DocReadContext(entry)));
            return n;
        }

        /// <summary>As <see cref="Parse"/> for a parsed token (an object; anything else throws BadDocument).</summary>
        public static ClothChainNeighbours FromToken(JToken token, FindingList findings = null, string entry = MemberName)
        {
            if (!(token is JObject o))
                throw new SaveFormatException(SaveErrorCode.BadDocument, "neighbours are an object, found " + (token == null ? "nothing" : DocReader.Describe(token)), entry, token?.Path ?? "");
            var n = new ClothChainNeighbours();
            n.ReadFrom(new DocReader(o, new DocReadContext(entry, false, findings ?? new FindingList())));
            return n;
        }
    }

    /// <summary>
    /// One part whose dynamic chains run under hair physics: the part, the worn item's ref (an entry acts only while it is the worn part's:
    /// another ref leaves it inactive, kept and written back), its values (ClothValues, scope Chain), its painted values per chain root and its neighbours when they
    /// differ from the rule's.
    /// </summary>
    public sealed class ClothChainEntry : DocObject
    {
        /// <summary>The member names of `paint` and `neighbours`.</summary>
        public const string PaintName = "paint";

        /// <summary>The part key (ClothPartKeys).</summary>
        public string Part = "";
        /// <summary>The part's item ref.</summary>
        public string Ref;
        public ClothValueSet Values = new ClothValueSet();
        /// <summary>(7.4) The painted values per chain root name (ordinal; never null); a root no chain of the part has is kept (a swap and back revives it).</summary>
        public SortedDictionary<string, ClothPaintedChain> Paint = new SortedDictionary<string, ClothPaintedChain>(StringComparer.Ordinal);
        /// <summary>(7.4) The part's neighbours when they differ from the rule's (edited, or from a store definition); null: the rule's.</summary>
        public ClothChainNeighbours Neighbours;

        /// <summary>True when the entry acts on a worn part of ref <paramref name="wornRef"/> (the same ref, ordinal; IN7).</summary>
        public bool ActsOn(string wornRef) => wornRef != null && string.Equals(Ref, wornRef, StringComparison.Ordinal);

        /// <summary>The painted values of chain root <paramref name="root"/>, or null.</summary>
        public ClothPaintedChain PaintOf(string root) => root != null && Paint != null && Paint.TryGetValue(root, out var p) ? p : null;

        /// <summary>True when a root's paint would be written.</summary>
        public bool HasPaint => Paint != null && Paint.Values.Any(p => p != null && p.IsWritten);

        internal override void ReadMembers(DocReader r)
        {
            Part = r.Str("part");
            Ref = r.Ref("ref");
            Values.ReadFrom(r.Obj("values"));
            var paint = r.Map(PaintName, v => ReadNew<ClothPaintedChain>(v.AsObj()));
            Paint = new SortedDictionary<string, ClothPaintedChain>(paint, StringComparer.Ordinal);
            Neighbours = ReadNew<ClothChainNeighbours>(r.Optional(ClothChainNeighbours.MemberName, (DocReader)null, v => v.AsObj()));
            if (!ClothPartKeys.IsPart(Part)) r.Report(FindingSeverity.Warning, ClothFindings.BadPart, "part", (Part.Length == 0 ? "no part" : "\"" + Part + "\" names no part") + "; kept, inactive");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqStr(w, "part", Part);
            ReqRef(w, "ref", Ref);
            if (!Values.IsEmpty) Values.WriteTo(w, "values");
            if (Paint != null && Paint.Count > 0)
            {
                foreach (var kv in Paint) if (kv.Value == null) { w.Name(PaintName); throw new SaveFormatException(SaveErrorCode.BadDocument, "the paint of root " + kv.Key + " is null", w.Entry, w.Path); }
                if (HasPaint)
                {
                    w.Name(PaintName);
                    w.StartObject();
                    var roots = Paint.Keys.ToList();
                    roots.Sort(StringComparer.Ordinal);
                    foreach (var root in roots) if (Paint[root].IsWritten) Paint[root].WriteTo(w, root);
                    w.EndObject();
                }
            }
            if (Neighbours != null) Neighbours.WriteTo(w, ClothChainNeighbours.MemberName);
        }
    }

    /// <summary>
    /// The body-mask switches of a character (`masks` in its cloth block): <see cref="Upper"/> (the body's mask from the top), <see cref="Lower"/> (the body's lower mask) and
    /// <see cref="Bra"/> (the bra's own mask), each <see cref="Game"/> (the game's mask, not written), <see cref="Off"/> or <see cref="Coverage"/> (the mask made from where the cloth
    /// covers the skin). A switch of another state is kept as read, reported (cloth.range) and acts as game; unknown members are kept. Empty, and then not written, when every switch is
    /// game and nothing unknown is held.
    /// </summary>
    public sealed class ClothMaskSet : DocObject
    {
        /// <summary>The member name in a character's cloth block.</summary>
        public const string MemberName = "masks";
        /// <summary>The switches' names.</summary>
        public const string UpperName = "upper", LowerName = "lower", BraName = "bra";
        /// <summary>The states.</summary>
        public const string Game = "game", Off = "off", Coverage = "coverage";

        static readonly string[] names = { UpperName, LowerName, BraName };
        static readonly string[] states = { Game, Off, Coverage };

        /// <summary>The switches' names, in the order they are written.</summary>
        public static IReadOnlyList<string> Names => names;
        /// <summary>The states.</summary>
        public static IReadOnlyList<string> States => states;

        public string Upper = Game, Lower = Game, Bra = Game;

        /// <summary>True for a state's name: game, off or coverage.</summary>
        public static bool IsState(string state) => state != null && Array.IndexOf(states, state) >= 0;

        /// <summary>True for a switch's name: upper, lower or bra.</summary>
        public static bool IsName(string name) => name != null && Array.IndexOf(names, name) >= 0;

        /// <summary>A state as it acts: another state than off or coverage acts as game.</summary>
        public static string Applied(string state) => string.Equals(state, Off, StringComparison.Ordinal) || string.Equals(state, Coverage, StringComparison.Ordinal) ? state : Game;

        public string AppliedUpper => Applied(Upper);
        public string AppliedLower => Applied(Lower);
        public string AppliedBra => Applied(Bra);

        /// <summary>Switch <paramref name="name"/> as held (upper, lower or bra), or null for another name.</summary>
        public string Get(string name)
        {
            switch (name)
            {
                case UpperName: return Upper;
                case LowerName: return Lower;
                case BraName: return Bra;
                default: return null;
            }
        }

        /// <summary>Sets switch <paramref name="name"/> (upper, lower or bra) to <paramref name="state"/> as given; false for another name.</summary>
        public bool Set(string name, string state)
        {
            switch (name)
            {
                case UpperName: Upper = state; return true;
                case LowerName: Lower = state; return true;
                case BraName: Bra = state; return true;
                default: return false;
            }
        }

        /// <summary>True when every switch is game (as written: another state is kept and written back) and no unknown member is held.</summary>
        public bool IsEmpty =>
            string.Equals(Upper, Game, StringComparison.Ordinal) && string.Equals(Lower, Game, StringComparison.Ordinal) && string.Equals(Bra, Game, StringComparison.Ordinal) &&
            (Unknown == null || Unknown.IsEmpty);

        /// <summary>True when every switch acts as game (whatever is held).</summary>
        public bool ActsAsGame => AppliedUpper == Game && AppliedLower == Game && AppliedBra == Game;

        static string ReadState(DocReader r, string name)
        {
            string s = r.Str(name, Game);
            if (!IsState(s)) r.Report(FindingSeverity.Info, ClothFindings.Range, name, "\"" + s + "\" is not game, off or coverage; kept, acts as game");
            return s;
        }

        internal override void ReadMembers(DocReader r)
        {
            Upper = ReadState(r, UpperName);
            Lower = ReadState(r, LowerName);
            Bra = ReadState(r, BraName);
        }

        static void WriteState(CanonicalJsonWriter w, string name, string state)
        {
            if (state == null) { w.Name(name); throw new SaveFormatException(SaveErrorCode.BadDocument, "required string is null", w.Entry, w.Path); }
            if (!string.Equals(state, Game, StringComparison.Ordinal)) w.Str(name, state);
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            WriteState(w, UpperName, Upper);
            WriteState(w, LowerName, Lower);
            WriteState(w, BraName, Bra);
        }

        /// <summary>A deep copy.</summary>
        public ClothMaskSet Clone() => new ClothMaskSet { Upper = Upper, Lower = Lower, Bra = Bra, Unknown = Unknown?.Clone() };
    }

    /// <summary>
    /// (7.3a) A small hole of a garment's tear look (`looks[i].holes[k]`): a sphere in the renderer's rest space (its source mesh's bind space) that the tear mark cuts
    /// out per pixel. <see cref="At"/> and <see cref="R"/> are what is drawn; <see cref="Seed"/> and <see cref="From"/> say where it came from, <see cref="Group"/> which
    /// user operation of the tear log made it. `at`, `r`, `seed` and `from` are required, `group` optional (0 when absent, written only when not 0); an unknown
    /// <c>from</c> is kept (json.unknownEnum).
    /// </summary>
    public sealed class ClothSmallHole : DocObject
    {
        public const string FromShot = "shot", FromTool = "tool", FromDamage = "damage";

        static readonly string[] froms = { FromShot, FromTool, FromDamage };

        /// <summary>The centre, rest space (units).</summary>
        public Vec3 At;
        /// <summary>The radius (units).</summary>
        public float R;
        /// <summary>The hole's own seed (a shot's draw, the tool's click draw, a damage set's draw, or the command's).</summary>
        public long Seed;
        /// <summary><see cref="FromShot"/>, <see cref="FromTool"/> or <see cref="FromDamage"/>; another string is kept as read.</summary>
        public string From = FromTool;
        /// <summary>The tear log's group (HNCS section 7) of the user operation that made the hole: a damage click's, so «Mend the last tear» takes the click's holes with
        /// its operations; 0 (absent) for a shot's, the tool's or a command's own hole. The edits write a u32; a file's other integer is kept as read.</summary>
        public long Group;

        public static ClothSmallHole Of(float x, float y, float z, float r, long seed, string from, long group = 0) =>
            new ClothSmallHole { At = new Vec3(x, y, z), R = r, Seed = seed, From = from, Group = group };

        /// <summary>A deep copy (unknown members too).</summary>
        public ClothSmallHole Clone() => new ClothSmallHole { At = At, R = R, Seed = Seed, From = From, Group = Group, Unknown = Unknown?.Clone() };

        internal override void ReadMembers(DocReader r)
        {
            At = r.V3("at");
            R = r.F32("r");
            Seed = r.Int64("seed");
            From = r.Str("from");
            Group = r.Int64("group", 0);
            if (Array.IndexOf(froms, From) < 0) r.Report(FindingSeverity.Warning, "json.unknownEnum", "from", "unknown value \"" + From + "\" kept");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            w.V3("at", At);
            w.F32("r", R);
            w.Int64("seed", Seed);
            ReqStr(w, "from", From);
            if (Group != 0) w.Int64("group", Group);
        }
    }

    /// <summary>
    /// (7.3a) The tear look of one worn garment renderer (`looks[i]`): the garment key as a cloth entry's (part, renderer, ref, category and the source mesh's vertex
    /// count), the look values that differ from their defaults (ClothValues' scope Look: held member for member as read) and the small holes in their order. A garment
    /// need not be cloth to have one. Written only when it holds a value or a hole (the edits take an emptied entry out); the excess over
    /// <see cref="ClothLimits.MaxHoles"/> holes is kept and not applied (cloth.limit).
    /// </summary>
    public sealed class ClothLookEntry : DocObject
    {
        /// <summary>The part key (ClothPartKeys).</summary>
        public string Part = "";
        /// <summary>The renderer's name.</summary>
        public string Renderer = "";
        /// <summary>The worn item's ref.</summary>
        public string Ref;
        public int Category;
        /// <summary>The renderer's source mesh's vertex count.</summary>
        public int Vertices;
        /// <summary>The look values that differ from their defaults (ClothValues, scope Look).</summary>
        public ClothValueSet Values = new ClothValueSet();
        /// <summary>The small holes in their order (appended last).</summary>
        public List<ClothSmallHole> Holes = new List<ClothSmallHole>();

        public ClothLookEntry() { }

        public ClothLookEntry(ClothGarmentKey key)
        {
            Part = key.Part ?? "";
            Renderer = key.Renderer ?? "";
            Ref = key.Ref;
            Category = key.Category;
            Vertices = key.Vertices;
        }

        /// <summary>The garment key.</summary>
        public ClothGarmentKey Key => new ClothGarmentKey(Part, Renderer, Ref, Category, Vertices);

        /// <summary>True with no value, no hole and no unknown member (an edit takes such an entry out).</summary>
        public bool IsEmpty => Values.IsEmpty && Holes.Count == 0 && (Unknown == null || Unknown.IsEmpty);

        /// <summary>The holes that act: the first <see cref="ClothLimits.MaxHoles"/>.</summary>
        public IEnumerable<ClothSmallHole> AppliedHoles() => Holes.Take(ClothLimits.MaxHoles);

        /// <summary>A deep copy.</summary>
        public ClothLookEntry Clone() => new ClothLookEntry
        {
            Part = Part, Renderer = Renderer, Ref = Ref, Category = Category, Vertices = Vertices, Values = Values.Clone(), Holes = Holes.ConvertAll(h => h.Clone()), Unknown = Unknown?.Clone(),
        };

        internal override void ReadMembers(DocReader r)
        {
            Part = r.Str("part");
            Renderer = r.Str("renderer");
            Ref = r.Ref("ref");
            Category = r.Int("category");
            Vertices = r.Int("vertices");
            Values.ReadFrom(r.Obj("values"));
            Holes = ReadList<ClothSmallHole>(r, "holes");
            if (!ClothPartKeys.IsPart(Part)) r.Report(FindingSeverity.Warning, ClothFindings.BadPart, "part", (Part.Length == 0 ? "no part" : "\"" + Part + "\" names no part") + "; kept, inactive");
            ClothRead.Over(r, "holes", Holes.Count, ClothLimits.MaxHoles, "small holes");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqStr(w, "part", Part);
            ReqStr(w, "renderer", Renderer);
            ReqRef(w, "ref", Ref);
            w.Int("category", Category);
            w.Int("vertices", Vertices);
            if (!Values.IsEmpty) Values.WriteTo(w, "values");
            if (Holes.Count > 0) WriteList(w, "holes", Holes);
        }
    }

    /// <summary>The block <c>chara.cloth</c>: the cloth of one character in one scene. Empty by default and then not written.</summary>
    public sealed class CharaCloth : DocObject
    {
        /// <summary>The member name in the section <c>chara</c>.</summary>
        public const string MemberName = "cloth";

        public List<ClothPartEntry> Parts = new List<ClothPartEntry>();
        public List<ClothChainEntry> Chains = new List<ClothChainEntry>();
        /// <summary>The body-mask switches; never null (all game by default, and then not written).</summary>
        public ClothMaskSet Masks = new ClothMaskSet();
        /// <summary>(7.3a) The tear looks of worn garment renderers (cloth or not); written after <c>masks</c> by part key then renderer.</summary>
        public List<ClothLookEntry> Looks = new List<ClothLookEntry>();
        /// <summary>Reserved for strand hair (a later phase): kept as read when present, written back after <c>chains</c>, <c>masks</c> and <c>looks</c>; null when absent.</summary>
        public JToken Strands;

        /// <summary>True with no entry, no chain, every mask switch game, no look, no <c>strands</c> and no unknown member: the block is then not written, and no revision is
        /// raised.</summary>
        public bool IsEmpty => Parts.Count == 0 && Chains.Count == 0 && (Masks == null || Masks.IsEmpty) && Looks.Count == 0 && Strands == null && (Unknown == null || Unknown.IsEmpty);

        /// <summary>(7.3a) The first look entry of garment <paramref name="key"/>, or null.</summary>
        public ClothLookEntry FindLook(ClothGarmentKey key)
        {
            foreach (var e in Looks) if (e.Key.Equals(key)) return e;
            return null;
        }

        /// <summary>(7.3a) The look entries that act: among the first <see cref="ClothLimits.MaxLooks"/>, of a part key, the first of each garment.</summary>
        public IEnumerable<ClothLookEntry> AppliedLooks()
        {
            var seen = new List<ClothGarmentKey>();
            int n = 0;
            foreach (var e in Looks)
            {
                if (n++ >= ClothLimits.MaxLooks) yield break;
                if (!ClothPartKeys.IsPart(e.Part) || seen.Contains(e.Key)) continue;
                seen.Add(e.Key);
                yield return e;
            }
        }

        /// <summary>The first entry of garment <paramref name="key"/>, or null.</summary>
        public ClothPartEntry Find(ClothGarmentKey key)
        {
            foreach (var e in Parts) if (e.Key.Equals(key)) return e;
            return null;
        }

        /// <summary>The entries of part <paramref name="part"/> and renderer <paramref name="renderer"/> (of any garment: an inactive one stays beside a new one), in their order.</summary>
        public List<ClothPartEntry> FindAll(string part, string renderer) =>
            Parts.FindAll(e => ClothPartKeys.Same(e.Part, part) && string.Equals(e.Renderer, renderer, StringComparison.Ordinal));

        /// <summary>The entries of part <paramref name="part"/>, in their order.</summary>
        public List<ClothPartEntry> PartsOf(string part) => Parts.FindAll(e => ClothPartKeys.Same(e.Part, part));

        /// <summary>The first chain entry of part <paramref name="part"/> (of any ref: an inactive one may come first), or null. (7.4) An edit of the worn part's entry
        /// takes <see cref="FindChain(string, string)"/>.</summary>
        public ClothChainEntry FindChain(string part)
        {
            foreach (var c in Chains) if (ClothPartKeys.Same(c.Part, part)) return c;
            return null;
        }

        /// <summary>(7.4) The first chain entry of part <paramref name="part"/> and item ref <paramref name="itemRef"/> (ordinal), or null.</summary>
        public ClothChainEntry FindChain(string part, string itemRef)
        {
            foreach (var c in Chains) if (ClothPartKeys.Same(c.Part, part) && string.Equals(c.Ref, itemRef, StringComparison.Ordinal)) return c;
            return null;
        }

        /// <summary>(7.4) The chain entries of part <paramref name="part"/> (of any ref), in their order.</summary>
        public List<ClothChainEntry> ChainsOf(string part) => Chains.FindAll(c => ClothPartKeys.Same(c.Part, part));

        /// <summary>The entries that act: among the first <see cref="ClothLimits.MaxParts"/>, of a part key, the first of each garment.</summary>
        public IEnumerable<ClothPartEntry> AppliedParts()
        {
            var seen = new List<ClothPartEntry>();
            int n = 0;
            foreach (var e in Parts)
            {
                if (n++ >= ClothLimits.MaxParts) yield break;
                if (!ClothPartKeys.IsPart(e.Part) || seen.Exists(x => SameGarment(x, e))) continue;
                seen.Add(e);
                yield return e;
            }
        }

        /// <summary>The chain entries that may act: among the first <see cref="ClothLimits.MaxChains"/>, of a part key, (7.4) the first of each part and ref. Which of
        /// them acts is the worn part's: <see cref="ActiveChains"/>.</summary>
        public IEnumerable<ClothChainEntry> AppliedChains()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int n = 0;
            foreach (var c in Chains)
            {
                if (n++ >= ClothLimits.MaxChains) yield break;
                var k = ClothPartKeys.Canonical(c.Part);
                if (k == null || !seen.Add(ChainKey(c.Part, c.Ref))) continue;
                yield return c;
            }
        }

        /// <summary>(7.4) The applied chain entries whose ref is the ref of the part worn now (<paramref name="worn"/>: canonical part key to the worn item's ref; a part
        /// key in another spelling is looked up by its canonical form): one at most per part. The others are kept unchanged and inactive (hair.missing).</summary>
        public List<ClothChainEntry> ActiveChains(IReadOnlyDictionary<string, string> worn) =>
            AppliedChains().Where(c => worn != null && worn.TryGetValue(ClothPartKeys.Canonical(c.Part), out var r) && c.ActsOn(r)).ToList();

        /// <summary>(7.4) The applied chain entries whose ref is not the ref of the part worn now (or whose part is not worn): kept, inactive, revived when it matches again.</summary>
        public List<ClothChainEntry> InactiveChains(IReadOnlyDictionary<string, string> worn) =>
            AppliedChains().Where(c => worn == null || !worn.TryGetValue(ClothPartKeys.Canonical(c.Part), out var r) || !c.ActsOn(r)).ToList();

        /// <summary>The applied entries whose garment key is in <paramref name="worn"/> (the active ones); the others are kept unchanged and inactive.</summary>
        public List<ClothPartEntry> ActiveParts(ICollection<ClothGarmentKey> worn) => AppliedParts().Where(e => worn != null && worn.Contains(e.Key)).ToList();

        /// <summary>The applied entries whose garment key is not in <paramref name="worn"/>: kept, inactive (status <c>missing</c>).</summary>
        public List<ClothPartEntry> InactiveParts(ICollection<ClothGarmentKey> worn) => AppliedParts().Where(e => worn == null || !worn.Contains(e.Key)).ToList();

        /// <summary>Every blob the block names (definitions and drapes), each once, in entry order.</summary>
        public List<string> ResNames()
        {
            var l = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in Parts) foreach (var n in e.ResNames()) if (seen.Add(n)) l.Add(n);
            return l;
        }

        static bool SameGarment(ClothPartEntry a, ClothPartEntry b) => a.Key.Equals(b.Key);

        // The repeat counts use a set (an entry counts when an earlier one has its key): a file's list lengths are bounded only by the
        // document size. A list of fewer than two entries reads no entry, as a pairwise scan would.
        static int Repeats(List<ClothPartEntry> parts)
        {
            if (parts.Count < 2) return 0;
            int n = 0;
            var seen = new HashSet<ClothGarmentKey>();
            foreach (var e in parts) if (!seen.Add(e.Key)) n++;
            return n;
        }

        /// <summary>A chain's part and ref as one text: equal for two chains exactly when <see cref="ClothPartKeys.Same"/> holds and the refs are equal (a canonical
        /// text is itself a part key and holds no newline).</summary>
        static string ChainKey(string part, string itemRef) => (ClothPartKeys.Canonical(part) ?? part) + "\n" + itemRef;

        static int ChainRepeats(List<ClothChainEntry> chains)
        {
            if (chains.Count < 2) return 0;
            int n = 0;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in chains) if (!seen.Add(ChainKey(c.Part, c.Ref))) n++;
            return n;
        }

        /// <summary>The first rule the grab ids break, or null: a grab without an id of the form [a-z0-9]{1,16}, an id used twice in one entry. A block read from text has none of
        /// these, since the reader gives such a grab a derived id; an edit must check the block it was given.</summary>
        public string IdProblem()
        {
            foreach (var e in Parts)
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var g in e.Grabs)
                {
                    if (!ClothGrab.IsId(g.Id)) return "a grab of " + e.Part + " without an id of the form [a-z0-9]{1,16}";
                    if (!ids.Add(g.Id)) return "the grab id " + g.Id + " is used twice in " + e.Part;
                }
            }
            return null;
        }

        /// <summary>The first limit this block breaks that <paramref name="before"/> did not, or null. What a file brought over a limit may stay or shrink; an edit may not make it grow.</summary>
        public string Problem(CharaCloth before = null)
        {
            if (Parts.Count > ClothLimits.MaxParts && Parts.Count > (before?.Parts.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxParts + " cloth parts";
            if (Chains.Count > ClothLimits.MaxChains && Chains.Count > (before?.Chains.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxChains + " chain parts";
            int rp = Repeats(Parts);
            if (rp > 0 && rp > (before == null ? 0 : Repeats(before.Parts))) return ClothFindings.Limit + ": a second entry for one garment";
            int rc = ChainRepeats(Chains);
            if (rc > 0 && rc > (before == null ? 0 : ChainRepeats(before.Chains))) return ClothFindings.Limit + ": a second chain entry for one part and ref";
            foreach (var e in Parts)
            {
                if (e.Grabs.Count <= ClothLimits.MaxGrabs) continue;
                var b = before?.Find(e.Key);
                if (e.Grabs.Count > (b?.Grabs.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxGrabs + " grabs on " + e.Part;
            }
            if (Looks.Count > ClothLimits.MaxLooks && Looks.Count > (before?.Looks.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxLooks + " look entries";
            int rl = LookRepeats(Looks);
            if (rl > 0 && rl > (before == null ? 0 : LookRepeats(before.Looks))) return ClothFindings.Limit + ": a second look entry for one garment";
            foreach (var e in Looks)
            {
                if (e.Holes.Count <= ClothLimits.MaxHoles) continue;
                var b = before?.FindLook(e.Key);
                if (e.Holes.Count > (b?.Holes.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxHoles + " small holes on " + e.Part + " " + e.Renderer;
            }
            return null;
        }

        static int LookRepeats(List<ClothLookEntry> looks)
        {
            if (looks.Count < 2) return 0;
            int n = 0;
            var seen = new HashSet<ClothGarmentKey>();
            foreach (var e in looks) if (!seen.Add(e.Key)) n++;
            return n;
        }

        // The writer's order of the lists (stable sorts in ClothRead.Ordered); the reader puts a file's lists into it too.
        static int PartOrder(ClothPartEntry a, ClothPartEntry b)
        {
            int c = string.CompareOrdinal(a.Part, b.Part);
            return c != 0 ? c : string.CompareOrdinal(a.Renderer, b.Renderer);
        }

        static int ChainOrder(ClothChainEntry a, ClothChainEntry b) => string.CompareOrdinal(a.Part, b.Part);

        static int LookOrder(ClothLookEntry a, ClothLookEntry b)
        {
            int c = string.CompareOrdinal(a.Part, b.Part);
            return c != 0 ? c : string.CompareOrdinal(a.Renderer, b.Renderer);
        }

        internal override void ReadMembers(DocReader r)
        {
            Parts = ReadList<ClothPartEntry>(r, "parts");
            Chains = ReadList<ClothChainEntry>(r, "chains");
            Masks = new ClothMaskSet();
            Masks.ReadFrom(r.Obj(ClothMaskSet.MemberName));
            Looks = ReadList<ClothLookEntry>(r, "looks");
            Strands = r.Raw("strands");
            // the writer's order (stable), so which entry acts (the first of a garment, the first ones under a limit) does not change with a save
            Parts = ClothRead.Ordered(Parts, PartOrder);
            Chains = ClothRead.Ordered(Chains, ChainOrder);
            Looks = ClothRead.Ordered(Looks, LookOrder);
            ClothRead.Over(r, "parts", Parts.Count, ClothLimits.MaxParts, "cloth parts");
            ClothRead.Over(r, "chains", Chains.Count, ClothLimits.MaxChains, "chain parts");
            ClothRead.Over(r, "looks", Looks.Count, ClothLimits.MaxLooks, "look entries");
            // one pass each with a set: the list lengths of a file are bounded only by the document size
            var seenLooks = new HashSet<ClothGarmentKey>();
            for (int i = 0; i < Looks.Count; i++)
                if (!seenLooks.Add(Looks[i].Key))
                    r.Report(FindingSeverity.Warning, ClothFindings.Limit, "looks", "a second look entry for " + Looks[i].Part + " " + Looks[i].Renderer + " is kept and not applied");
            var seenParts = new HashSet<ClothGarmentKey>();
            for (int i = 0; i < Parts.Count; i++)
                if (!seenParts.Add(Parts[i].Key))
                    r.Report(FindingSeverity.Warning, ClothFindings.Limit, "parts", "a second entry for " + Parts[i].Part + " " + Parts[i].Renderer + " is kept and not applied");
            var seenChains = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Chains.Count; i++)
                if (!seenChains.Add(ChainKey(Chains[i].Part, Chains[i].Ref)))
                    r.Report(FindingSeverity.Warning, ClothFindings.Limit, "chains", "a second chain entry for " + Chains[i].Part + " (" + Chains[i].Ref + ") is kept and not applied");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            if (Parts.Count > 0)
            {
                for (int i = 0; i < Parts.Count; i++) if (Parts[i] == null) { w.Name("parts"); throw NullElement(w, w.Path, i); }
                WriteList(w, "parts", ClothRead.Ordered(Parts, PartOrder));
            }
            if (Chains.Count > 0)
            {
                for (int i = 0; i < Chains.Count; i++) if (Chains[i] == null) { w.Name("chains"); throw NullElement(w, w.Path, i); }
                WriteList(w, "chains", ClothRead.Ordered(Chains, ChainOrder));
            }
            if (Masks != null && !Masks.IsEmpty) Masks.WriteTo(w, ClothMaskSet.MemberName);
            if (Looks.Count > 0)
            {
                for (int i = 0; i < Looks.Count; i++) if (Looks[i] == null) { w.Name("looks"); throw NullElement(w, w.Path, i); }
                WriteList(w, "looks", ClothRead.Ordered(Looks, LookOrder));
            }
            if (Strands != null) w.Token("strands", Strands);
        }

        // ---------- text and copies ----------

        /// <summary>Reads a block from JSON text (one object) with the reader rules; findings go to <paramref name="findings"/>. A syntax or type error throws
        /// <see cref="SaveFormatException"/> (BadDocument; NonFinite for a number that is not finite).</summary>
        public static CharaCloth Parse(string json, FindingList findings = null, string entry = MemberName, bool lenient = false) =>
            FromToken(DocReader.ParseText(json ?? "", entry), findings, entry, lenient);

        /// <summary>As <see cref="Parse"/> for a parsed token (an object; anything else throws BadDocument). The token is not changed.</summary>
        public static CharaCloth FromToken(JToken token, FindingList findings = null, string entry = MemberName, bool lenient = false)
        {
            if (!(token is JObject o))
                throw new SaveFormatException(SaveErrorCode.BadDocument, "a cloth block is an object, found " + (token == null ? "nothing" : DocReader.Describe(token)), entry, token?.Path ?? "");
            var block = new CharaCloth();
            block.ReadFrom(new DocReader(o, new DocReadContext(entry, lenient, findings ?? new FindingList())));
            return block;
        }

        /// <summary>The canonical JSON bytes of the block (UTF-8, trailing LF), as scene.json writes it.</summary>
        public byte[] ToBytes() => CanonicalJsonWriter.ToDocumentBytes(MemberName, WriteTo);

        /// <summary>The canonical JSON text of the block (no trailing LF).</summary>
        public string ToJson()
        {
            var b = ToBytes();
            return Encoding.UTF8.GetString(b, 0, b.Length - 1);
        }

        /// <summary>The block as a JSON object.</summary>
        public JObject ToJObject() => DocReader.Parse(ToBytes(), MemberName);

        /// <summary>A deep copy (a canonical write and read: unknown members kept, nothing shared).</summary>
        public CharaCloth Clone() => Parse(ToJson());

        /// <summary>
        /// (7.3a) A memberwise copy for a caller that edits only the look entries (a shot's hole, without a canonical write and read): it shares <see cref="Parts"/>,
        /// <see cref="Chains"/>, <see cref="Masks"/>, <see cref="Strands"/> and the unknown members with this block (and any member added later, being memberwise) and
        /// holds a new <see cref="Looks"/> list of the same entry objects. It never changes this block: the caller replaces an entry it changes by that entry's
        /// <see cref="ClothLookEntry.Clone"/> in the copy's list before changing it.
        /// </summary>
        public CharaCloth ShallowCopy()
        {
            var c = (CharaCloth)MemberwiseClone();
            c.Looks = new List<ClothLookEntry>(Looks);
            return c;
        }
    }

    /// <summary>An item node that is an obstacle of every cloth of the scene.</summary>
    public sealed class ClothObstacle : DocObject
    {
        public const string ShapeBox = "box", ShapeMesh = "mesh";

        static readonly string[] shapes = { ShapeBox, ShapeMesh };

        /// <summary>The shapes.</summary>
        public static IReadOnlyList<string> Shapes => shapes;

        /// <summary>The item's node id.</summary>
        public string Node;
        /// <summary><see cref="ShapeBox"/> or <see cref="ShapeMesh"/>; an unknown string is kept and acts as box.</summary>
        public string Shape = ShapeBox;

        /// <summary>The shape as it acts.</summary>
        public string AppliedShape => string.Equals(Shape, ShapeMesh, StringComparison.Ordinal) ? ShapeMesh : ShapeBox;

        internal override void ReadMembers(DocReader r)
        {
            Node = r.Id("node");
            Shape = r.EnumStr("shape", Shape, shapes);
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            ReqId(w, "node", Node);
            ReqStr(w, "shape", Shape);
        }
    }

    /// <summary>
    /// (7.4) The scene's wind (`wind` in the scene's block): speed (units/s; 0 = off, the default), yaw (degrees about the world's up, 0 toward +z; 90, the default, toward +x: a side wind across a character facing +z),
    /// pitch (degrees), gust (0-1), gustPeriod (s), turbulence (0-1), scale (units), seed and map (the map's wind zones join). Each member is written only when it differs from
    /// its default, the object only when one does or it holds an unknown member. Types bind strictly (a wrong type, a JSON null included, fails the read); a value outside
    /// its limits is kept and acts clamped (ClothValues.Wind reports cloth.range); unknown members are kept.
    /// </summary>
    public sealed class SceneClothWind : DocObject
    {
        /// <summary>The member name in the scene's cloth block.</summary>
        public const string MemberName = "wind";
        /// <summary>The members' names, in the order they are written.</summary>
        public const string SpeedName = "speed", YawName = "yaw", PitchName = "pitch", GustName = "gust", GustPeriodName = "gustPeriod", TurbulenceName = "turbulence";
        public const string ScaleName = "scale", SeedName = "seed", MapName = "map";
        /// <summary>The defaults (ClothValues holds the limits).</summary>
        public const float DefaultSpeed = 0f, DefaultYaw = 90f, DefaultPitch = 0f, DefaultGust = 0.3f, DefaultGustPeriod = 4f, DefaultTurbulence = 0.3f, DefaultScale = 5f;
        public const int DefaultSeed = 1;
        public const bool DefaultMap = false;

        static readonly string[] names = { SpeedName, YawName, PitchName, GustName, GustPeriodName, TurbulenceName, ScaleName, SeedName, MapName };

        /// <summary>The members' names, in the order they are written.</summary>
        public static IReadOnlyList<string> Names => names;

        public float Speed = DefaultSpeed, Yaw = DefaultYaw, Pitch = DefaultPitch, Gust = DefaultGust, GustPeriod = DefaultGustPeriod, Turbulence = DefaultTurbulence, Scale = DefaultScale;
        public int Seed = DefaultSeed;
        public bool Map = DefaultMap;

        /// <summary>True when every member is at its default.</summary>
        public bool ValuesAreDefault =>
            Speed == DefaultSpeed && Yaw == DefaultYaw && Pitch == DefaultPitch && Gust == DefaultGust && GustPeriod == DefaultGustPeriod && Turbulence == DefaultTurbulence &&
            Scale == DefaultScale && Seed == DefaultSeed && Map == DefaultMap;

        /// <summary>True at all defaults with no unknown member: then not written.</summary>
        public bool IsEmpty => ValuesAreDefault && (Unknown == null || Unknown.IsEmpty);

        /// <summary>A deep copy.</summary>
        public SceneClothWind Clone() => new SceneClothWind
        {
            Speed = Speed, Yaw = Yaw, Pitch = Pitch, Gust = Gust, GustPeriod = GustPeriod, Turbulence = Turbulence, Scale = Scale, Seed = Seed, Map = Map, Unknown = Unknown?.Clone(),
        };

        internal override void ReadMembers(DocReader r)
        {
            Speed = r.F32(SpeedName, DefaultSpeed);
            Yaw = r.F32(YawName, DefaultYaw);
            Pitch = r.F32(PitchName, DefaultPitch);
            Gust = r.F32(GustName, DefaultGust);
            GustPeriod = r.F32(GustPeriodName, DefaultGustPeriod);
            Turbulence = r.F32(TurbulenceName, DefaultTurbulence);
            Scale = r.F32(ScaleName, DefaultScale);
            Seed = r.Int(SeedName, DefaultSeed);
            Map = r.Bool(MapName, DefaultMap);
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            if (Speed != DefaultSpeed) w.F32(SpeedName, Speed);
            if (Yaw != DefaultYaw) w.F32(YawName, Yaw);
            if (Pitch != DefaultPitch) w.F32(PitchName, Pitch);
            if (Gust != DefaultGust) w.F32(GustName, Gust);
            if (GustPeriod != DefaultGustPeriod) w.F32(GustPeriodName, GustPeriod);
            if (Turbulence != DefaultTurbulence) w.F32(TurbulenceName, Turbulence);
            if (Scale != DefaultScale) w.F32(ScaleName, Scale);
            if (Seed != DefaultSeed) w.Int(SeedName, Seed);
            if (Map != DefaultMap) w.Bool(MapName, Map);
        }
    }

    /// <summary>The top-level block <c>cloth</c> of a scene. Empty at all defaults with no obstacle, and then not written.</summary>
    public sealed class SceneClothWorld : DocObject
    {
        /// <summary>The member name at the top of scene.json.</summary>
        public const string MemberName = "cloth";

        public const string FloorMap = "map", FloorFeet = "feet", FloorNone = "none";

        static readonly string[] floors = { FloorMap, FloorFeet, FloorNone };

        /// <summary>The floor modes.</summary>
        public static IReadOnlyList<string> Floors => floors;

        // The defaults; ClothValues holds the limits. maxSubsteps is 4 x substeps while absent (32 at the default substeps).
        public const float DefaultVoxel = 0.05f, DefaultSkinOffset = 0.025f, DefaultJumpDistance = 0.5f;
        public const int DefaultSubsteps = 8, DefaultMaxSubsteps = 32;
        public const bool DefaultOthers = true, DefaultResettleAuto = false;

        /// <summary>The voxel of a body's field, units.</summary>
        public float Voxel = DefaultVoxel;
        /// <summary>Units.</summary>
        public float SkinOffset = DefaultSkinOffset;
        /// <summary>Substeps per 1/60 s.</summary>
        public int Substeps = DefaultSubsteps;
        /// <summary>Substeps at most in a running frame; null (the default): 4 x <see cref="Substeps"/>.</summary>
        public int? MaxSubsteps;
        /// <summary><see cref="FloorMap"/>, <see cref="FloorFeet"/> or <see cref="FloorNone"/>; an unknown string is kept and acts as map.</summary>
        public string Floor = FloorMap;
        /// <summary>Other characters collide.</summary>
        public bool Others = DefaultOthers;
        /// <summary>Units an anchor may move in a frame of no time before it counts as a jump.</summary>
        public float JumpDistance = DefaultJumpDistance;
        /// <summary>A character's still drapes are re-settled after a pose change (written only when true).</summary>
        public bool ResettleAuto = DefaultResettleAuto;
        /// <summary>(7.4) The scene's wind; never null (at its defaults, off, and then not written).</summary>
        public SceneClothWind Wind = new SceneClothWind();
        public List<ClothObstacle> Obstacles = new List<ClothObstacle>();

        /// <summary>The floor as it acts.</summary>
        public string AppliedFloor => Array.IndexOf(floors, Floor) >= 0 ? Floor : FloorMap;

        /// <summary>True when every value of the block's own (not the wind's) is at its default.</summary>
        public bool ValuesAreDefault =>
            Voxel == DefaultVoxel && SkinOffset == DefaultSkinOffset && Substeps == DefaultSubsteps && !MaxSubsteps.HasValue &&
            string.Equals(Floor, FloorMap, StringComparison.Ordinal) && Others == DefaultOthers && JumpDistance == DefaultJumpDistance && ResettleAuto == DefaultResettleAuto;

        /// <summary>True at all defaults, (7.4) the wind's too, with no obstacle and no unknown member at any level of its own: it is then not written, and no revision
        /// is raised.</summary>
        public bool IsEmpty => ValuesAreDefault && (Wind == null || Wind.IsEmpty) && Obstacles.Count == 0 && (Unknown == null || Unknown.IsEmpty);

        /// <summary>The first obstacle of node <paramref name="node"/>, or null.</summary>
        public ClothObstacle FindObstacle(string node)
        {
            foreach (var o in Obstacles) if (string.Equals(o.Node, node, StringComparison.Ordinal)) return o;
            return null;
        }

        /// <summary>The obstacles that act: among the first <see cref="ClothLimits.MaxObstacles"/>, the first of each node.</summary>
        public IEnumerable<ClothObstacle> AppliedObstacles()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int n = 0;
            foreach (var o in Obstacles)
            {
                if (n++ >= ClothLimits.MaxObstacles) yield break;
                if (seen.Add(o.Node ?? "")) yield return o;
            }
        }

        static int Repeats(List<ClothObstacle> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int n = 0;
            foreach (var o in list) if (!seen.Add(o.Node ?? "")) n++;
            return n;
        }

        /// <summary>The first limit this block breaks that <paramref name="before"/> did not, or null. What a file brought over a limit may stay or shrink; an edit may not make it grow.</summary>
        public string Problem(SceneClothWorld before = null)
        {
            if (Obstacles.Count > ClothLimits.MaxObstacles && Obstacles.Count > (before?.Obstacles.Count ?? 0)) return ClothFindings.Limit + ": more than " + ClothLimits.MaxObstacles + " obstacles";
            int r = Repeats(Obstacles);
            if (r > 0 && r > (before == null ? 0 : Repeats(before.Obstacles))) return ClothFindings.Limit + ": a second obstacle entry for one node";
            return null;
        }

        /// <summary>
        /// The block of a scene that takes in nodes from another one: <paramref name="before"/> (null: the defaults), with the obstacles of <paramref name="from"/> whose node
        /// <paramref name="map"/> (old id to new) holds, under the new ids, each with its shape; the scene's own values stay. An obstacle whose new node the block already holds is not
        /// added again; what the limit has no room for stays out and is counted in <paramref name="leftOut"/>. A new object, null when it holds nothing.
        /// </summary>
        public static SceneClothWorld Carried(SceneClothWorld before, SceneClothWorld from, IReadOnlyDictionary<string, string> map, out int leftOut)
        {
            leftOut = 0;
            var b = before?.Clone() ?? new SceneClothWorld();
            if (from != null && map != null)
            {
                foreach (var o in from.Obstacles)
                {
                    if (o?.Node == null || !map.TryGetValue(o.Node, out var id) || b.FindObstacle(id) != null) continue;
                    if (b.Obstacles.Count >= ClothLimits.MaxObstacles) { leftOut++; continue; }
                    b.Obstacles.Add(new ClothObstacle { Node = id, Shape = o.Shape, Unknown = o.Unknown?.Clone() });
                }
            }
            return b.IsEmpty ? null : b;
        }

        // The writer's order of the obstacles (a stable sort in ClothRead.Ordered); the reader puts a file's list into it too.
        static int ObstacleOrder(ClothObstacle a, ClothObstacle b) => string.CompareOrdinal(a.Node, b.Node);

        internal override void ReadMembers(DocReader r)
        {
            Voxel = r.F32("voxel", Voxel);
            SkinOffset = r.F32("skinOffset", SkinOffset);
            Substeps = r.Int("substeps", Substeps);
            MaxSubsteps = r.Optional("maxSubsteps", (int?)null, v => v.AsInt());
            if (MaxSubsteps.HasValue && MaxSubsteps.Value == 4 * Substeps) MaxSubsteps = null;   // 4 x substeps is the default: held as unset, as an edit leaves it (ClothValues)
            Floor = r.EnumStr("floor", Floor, floors);
            Others = r.Bool("others", Others);
            JumpDistance = r.F32("jumpDistance", JumpDistance);
            ResettleAuto = r.Bool("resettleAuto", ResettleAuto);
            Wind = new SceneClothWind();
            Wind.ReadFrom(r.Obj(SceneClothWind.MemberName));
            Obstacles = ReadList<ClothObstacle>(r, "obstacles");
            // the writer's order (stable), so which obstacle acts (the first of a node, the first ones under the limit) does not change with a save
            Obstacles = ClothRead.Ordered(Obstacles, ObstacleOrder);
            ClothRead.Over(r, "obstacles", Obstacles.Count, ClothLimits.MaxObstacles, "obstacles");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var o in Obstacles)
                if (!seen.Add(o.Node)) r.Report(FindingSeverity.Warning, ClothFindings.Limit, "obstacles", "a second obstacle entry for node " + o.Node + " is kept and not applied");
        }

        internal override void WriteMembers(CanonicalJsonWriter w)
        {
            if (Voxel != DefaultVoxel) w.F32("voxel", Voxel);
            if (SkinOffset != DefaultSkinOffset) w.F32("skinOffset", SkinOffset);
            if (Substeps != DefaultSubsteps) w.Int("substeps", Substeps);
            if (MaxSubsteps.HasValue) w.Int("maxSubsteps", MaxSubsteps.Value);
            if (Floor == null) { w.Name("floor"); throw new SaveFormatException(SaveErrorCode.BadDocument, "required string is null", w.Entry, w.Path); }
            if (!string.Equals(Floor, FloorMap, StringComparison.Ordinal)) w.Str("floor", Floor);
            if (Others != DefaultOthers) w.Bool("others", Others);
            if (JumpDistance != DefaultJumpDistance) w.F32("jumpDistance", JumpDistance);
            if (ResettleAuto != DefaultResettleAuto) w.Bool("resettleAuto", ResettleAuto);
            if (Wind != null && !Wind.IsEmpty) Wind.WriteTo(w, SceneClothWind.MemberName);
            if (Obstacles.Count > 0)
            {
                for (int i = 0; i < Obstacles.Count; i++) if (Obstacles[i] == null) { w.Name("obstacles"); throw NullElement(w, w.Path, i); }
                WriteList(w, "obstacles", ClothRead.Ordered(Obstacles, ObstacleOrder));
            }
        }

        // ---------- text and copies ----------

        /// <summary>Reads the member of the scene document's root; null when absent or empty, so the model never holds an empty block.</summary>
        internal static SceneClothWorld Read(DocReader root)
        {
            var b = new SceneClothWorld();
            b.ReadFrom(root.Obj(MemberName));
            return b.IsEmpty ? null : b;
        }

        /// <summary>Reads a block from JSON text (one object) with the reader rules; findings go to <paramref name="findings"/>. A syntax or type error throws
        /// <see cref="SaveFormatException"/>. Never null.</summary>
        public static SceneClothWorld Parse(string json, FindingList findings = null, string entry = MemberName, bool lenient = false) =>
            FromToken(DocReader.ParseText(json ?? "", entry), findings, entry, lenient);

        /// <summary>As <see cref="Parse"/> for a parsed token (an object; anything else throws BadDocument). The token is not changed.</summary>
        public static SceneClothWorld FromToken(JToken token, FindingList findings = null, string entry = MemberName, bool lenient = false)
        {
            if (!(token is JObject o))
                throw new SaveFormatException(SaveErrorCode.BadDocument, "a cloth block is an object, found " + (token == null ? "nothing" : DocReader.Describe(token)), entry, token?.Path ?? "");
            var block = new SceneClothWorld();
            block.ReadFrom(new DocReader(o, new DocReadContext(entry, lenient, findings ?? new FindingList())));
            return block;
        }

        /// <summary>The canonical JSON bytes of the block (UTF-8, trailing LF), as scene.json writes it.</summary>
        public byte[] ToBytes() => CanonicalJsonWriter.ToDocumentBytes(MemberName, WriteTo);

        /// <summary>The canonical JSON text of the block (no trailing LF).</summary>
        public string ToJson()
        {
            var b = ToBytes();
            return Encoding.UTF8.GetString(b, 0, b.Length - 1);
        }

        /// <summary>The block as a JSON object.</summary>
        public JObject ToJObject() => DocReader.Parse(ToBytes(), MemberName);

        /// <summary>A deep copy (a canonical write and read: unknown members kept, nothing shared).</summary>
        public SceneClothWorld Clone() => Parse(ToJson());
    }

    static class ClothRead
    {
        public static void Over(DocReader r, string member, int count, int limit, string what)
        {
            if (count > limit)
                r.Report(FindingSeverity.Warning, ClothFindings.Limit, member, (count - limit) + " " + what + " over the limit of " + limit + " are kept and not applied");
        }

        /// <summary>A stable sort: equal elements keep their order.</summary>
        public static List<T> Ordered<T>(List<T> items, Comparison<T> compare)
        {
            var idx = new int[items.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            Array.Sort(idx, (a, b) =>
            {
                int c = compare(items[a], items[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            var l = new List<T>(items.Count);
            foreach (int i in idx) l.Add(items[i]);
            return l;
        }

        /// <summary><paramref name="id"/>, or a derived id (16 hex digits) when it is not of the form [a-z0-9]{1,16} or <paramref name="ids"/> holds it, reported; the result joins
        /// <paramref name="ids"/>.</summary>
        public static string UniqueGrabId(string id, HashSet<string> ids, string prefix, int index, DocReader item)
        {
            if (ClothGrab.IsId(id) && ids.Add(id)) return id;
            string at = prefix + index.ToString(CultureInfo.InvariantCulture);
            string derived = JsonText.DerivedId(at).Substring(0, ClothLimits.MaxGrabId);
            for (int n = 1; !ids.Add(derived); n++) derived = JsonText.DerivedId(at + "/" + n.ToString(CultureInfo.InvariantCulture)).Substring(0, ClothLimits.MaxGrabId);
            item.Report(FindingSeverity.Info, ClothFindings.Id, "grab", (ClothGrab.IsId(id) ? "the grab id " + id + " repeats an earlier one's" : "a grab without an id of the form [a-z0-9]{1,16}") +
                "; derived id " + derived + " used");
            return derived;
        }
    }
}
