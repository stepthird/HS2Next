// .hs2nscene: scene.json, one character subtree per
// character node under charas/<nodeId>/ (no nested ZIPs), node-scope ext files under
// nodes/<nodeId>/ext/, scene-scope ext under ext/, and one res/ shared by everything. Character
// provenance lives in manifest.charas[<nodeId>].import. Subtrees without a character node and node
// ext data without a node are orphans: reported at load, dropped at save. Node ids are
// matched ignoring case and written in lower case.
using System;
using System.Collections.Generic;
using System.IO;
using HS2Next.Api.Save;

namespace HS2Next.Save
{
    public sealed class SceneContainer : ContainerBase
    {
        // Windows Unity/Mono: 259 UTF-16 units plus NUL, including the suffix for the next overwrite.
        public static int SavePathExcess(string absolutePath) => Environment.OSVersion.Platform == PlatformID.Win32NT
            ? Math.Max(0, absolutePath.Length + ".tmp".Length - 259) : 0;

        /// <summary>The item group of the character accessories offered as Studio items (an item node of it stores the
        /// accessory row's reference with this group and the accessory category).</summary>
        public const int AccessoryItemGroup = 647158;

        /// <summary>The named requirement a scene with an item of <see cref="AccessoryItemGroup"/> lists in `requires` (an older
        /// reader would resolve such a reference against the item list).</summary>
        public const string AccessoryItemsRequirement = "hs2next.accessoryItems";

        public SceneDocument Scene = new SceneDocument();
        /// <summary>Scene title (manifest.title, authoritative for scenes).</summary>
        public string Title = "";
        public ExtScopeData SceneExt = new ExtScopeData(ExtScope.Scene);
        /// <summary>File-backed node-scope ext data by node id.</summary>
        public readonly Dictionary<string, ExtScopeData> NodeExt = new Dictionary<string, ExtScopeData>(StringComparer.Ordinal);
        /// <summary>Character subtrees by character node id.</summary>
        public readonly Dictionary<string, CharaSubtree> Charas = new Dictionary<string, CharaSubtree>(StringComparer.Ordinal);

        public override string Format => SaveFormats.Scene;
        internal override string MainDocument => SceneDocument.EntryName;
        internal override string ManifestTitle => Title;
        internal override int? ManifestSex => null;

        public static string CharaRoot(string nodeId) => "charas/" + nodeId + "/";
        public static string NodeRoot(string nodeId) => "nodes/" + nodeId + "/";

        public static LoadResult<SceneContainer> Load(string path, LoadOptions options = null) =>
            Run(() => ContainerReader.Read(path), options, SaveFormats.Scene, Bind);

        public static LoadResult<SceneContainer> Load(byte[] bytes, LoadOptions options = null) =>
            Run(() => ContainerReader.Read(bytes), options, SaveFormats.Scene, Bind);

        public static LoadResult<SceneContainer> Load(Stream stream, LoadOptions options = null) =>
            Run(() => ContainerReader.Read(stream), options, SaveFormats.Scene, Bind);

        static bool IsOpaque(SceneNode n) => n.State is OpaqueNode;

        /// <summary>Records <paramref name="id"/> as the spelling of its lowercase form; an exact lowercase spelling wins.</summary>
        static void AddSpelling(Dictionary<string, string> spellingOf, string id)
        {
            string low = id.ToLowerInvariant();
            if (id == low || !spellingOf.ContainsKey(low)) spellingOf[low] = id;
        }

        static SceneContainer Bind(LoadSession s)
        {
            s.Doc(SceneDocument.EntryName, true);
            // Every charas/<id>/ subtree present (its node is only known after binding; migrations need all documents).
            var subtreeIds = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var e in s.Raw.Entries)
            {
                if (!e.Name.StartsWith("charas/", StringComparison.Ordinal) || !e.Name.EndsWith("/" + CharaDocument.EntryName, StringComparison.Ordinal)) continue;
                int idLen = e.Name.Length - 7 - CharaDocument.EntryName.Length - 1;
                if (idLen <= 0) continue;
                string id = e.Name.Substring(7, idLen);
                if (id.IndexOf('/') < 0) subtreeIds.Add(id);
            }
            foreach (var id in subtreeIds) CharaSubtree.ParseDocs(s, CharaRoot(id), false);
            // A node id read in upper case is lowercased: its subtree and node ext folder are found ignoring case,
            // an exact lowercase spelling winning (another spelling of the same id stays an orphan).
            var subtreeOf = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var id in subtreeIds) AddSpelling(subtreeOf, id);
            var nodeExtOf = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in s.Raw.Entries)
            {
                if (!e.Name.StartsWith("nodes/", StringComparison.Ordinal)) continue;
                int slash = e.Name.IndexOf('/', 6);
                if (slash <= 6 || string.CompareOrdinal(e.Name, slash + 1, EntryNames.ExtDir, 0, EntryNames.ExtDir.Length) != 0) continue;
                AddSpelling(nodeExtOf, e.Name.Substring(6, slash - 6));
            }
            s.Prepare();

            var c = new SceneContainer
            {
                Scene = SceneDocument.Read(s.Reader(SceneDocument.EntryName)),
                Title = s.Manifest.Title ?? "",
            };
            for (int i = 0; i < c.Scene.Nodes.Count; i++)
                if (c.Scene.Nodes[i].State is CharaNodeState cs) cs.Wet.ReportMissingMaps(s.Res, s.Findings, SceneDocument.EntryName, "nodes[" + i + "].chara." + CharaWet.MemberName);
            c.SceneExt = s.BuildScope(ExtScope.Scene, "scene", "", "", c.Scene.Ext, null);
            foreach (var n in c.Scene.Nodes)
                c.NodeExt[n.Id] = s.BuildScope(ExtScope.Node, "node", "", NodeRoot(nodeExtOf.TryGetValue(n.Id, out var spelled) ? spelled : n.Id), n.Ext, null);
            var bound = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in c.Scene.Nodes)
            {
                if (n.Kind != SceneNode.KindChara) continue;
                if (!subtreeOf.TryGetValue(n.Id, out var sid))
                {
                    s.Findings.Error("scene.charaMissing", "nodes:" + n.Id, "character node without its charas/" + n.Id + "/ subtree; kept, not built");
                    continue;
                }
                if (!s.Manifest.Charas.TryGetValue(sid, out var mc) && !s.Manifest.Charas.TryGetValue(n.Id, out mc))
                    foreach (var kv in s.Manifest.Charas)
                        if (string.Equals(kv.Key, n.Id, StringComparison.OrdinalIgnoreCase)) { mc = kv.Value; break; }
                var t = CharaSubtree.Bind(s, CharaRoot(sid), mc?.Import);
                t.ManifestCharaUnknown = mc?.Unknown;
                c.Charas[n.Id] = t;
                bound.Add(sid);
            }
            foreach (var id in subtreeIds)
                if (!bound.Contains(id))
                    s.Findings.Warning("scene.orphanSubtree", CharaRoot(id), "character subtree without a character node; dropped on save");
            c.TakeCommon(s);
            s.Dispatch(c.Instances());
            s.Finish(c, ContainerAreas.IsCore);
            return c;
        }

        /// <summary>Dispatcher order: scene, nodes in array order, then per character subtree in node order its chara and coord scopes.</summary>
        IEnumerable<ExtInstance> Instances()
        {
            yield return new ExtInstance { Scope = ExtScope.Scene, ContainerFormat = Format, Root = "", Data = SceneExt, Main = Scene.Ext };
            foreach (var n in Scene.Nodes)
            {
                if (IsOpaque(n)) continue;   // unknown kind: kept as is, not built
                if (!NodeExt.TryGetValue(n.Id, out var d)) NodeExt[n.Id] = d = new ExtScopeData(ExtScope.Node);
                yield return new ExtInstance { Scope = ExtScope.Node, OwnerId = n.Id, ContainerFormat = Format, Root = "", Data = d, Main = n.Ext };
            }
            foreach (var n in Scene.Nodes)
            {
                if (n.Kind != SceneNode.KindChara || !Charas.TryGetValue(n.Id, out var t)) continue;
                foreach (var i in t.Instances(Format, CharaRoot(n.Id), n.Id)) yield return i;
            }
        }

        internal override void Build(SaveSession s)
        {
            ExtDispatcher.Write(Instances(), s.Options.RegistryOrDefault, s.Findings);
            foreach (var n in Scene.Nodes) s.Covers(n);
            s.Covers(Scene.Timeline);
            s.Covers(Scene.Constraints);
            s.Covers(Scene.Ragdoll);
            s.Covers(Scene.Scripts);
            s.Covers(Scene.Cloth);
            s.Covers(Scene.Scene.Map);
            s.AddDoc(SceneDocument.EntryName, Scene.Write);
            foreach (var n in Scene.Nodes)
                if (n.State is ItemNodeState item && item.Group == AccessoryItemGroup) { s.AddRequirement(AccessoryItemsRequirement); break; }
            s.AddExt(SceneExt, "scene", "", "", Scene.Ext, null);
            foreach (var n in Scene.Nodes)
            {
                if (NodeExt.TryGetValue(n.Id, out var d)) s.AddExt(d, "node", "", NodeRoot(n.Id), n.Ext, null);
                else if (!n.Ext.IsEmpty) s.AddExt(new ExtScopeData(ExtScope.Node), "node", "", NodeRoot(n.Id), n.Ext, null);
            }
            foreach (var n in Scene.Nodes)
            {
                if (n.Kind != SceneNode.KindChara || !Charas.TryGetValue(n.Id, out var t)) continue;
                t.Save(s, CharaRoot(n.Id));
                s.Charas[n.Id] = new ManifestChara { Import = t.Import, Unknown = t.ManifestCharaUnknown };
            }
        }

        // ---------- moving characters between files ----------

        /// <summary>
        /// Puts a copy of <paramref name="src"/>'s character subtree under character node <paramref name="nodeId"/>
        /// (the node itself is the scene model's business) and copies the resources it references. The import
        /// provenance moves to manifest.charas[nodeId]; ext data is re-rooted with the subtree.
        /// </summary>
        public void PlaceCharacter(string nodeId, CharaContainer src)
        {
            if (!JsonText.IsId(nodeId)) throw new ArgumentException("not a node id: " + nodeId, nameof(nodeId));
            var t = src.Subtree.Clone();
            t.ManifestCharaUnknown = null;
            Charas[nodeId] = t;
            Res.CopyFrom(src.Res, t.ReferencedResources());
        }

        /// <summary>The character subtree of node <paramref name="nodeId"/> as a character file (provenance and ext data included), or null.</summary>
        public CharaContainer ExtractCharacter(string nodeId)
        {
            if (!Charas.TryGetValue(nodeId, out var t)) return null;
            var c = new CharaContainer { Subtree = t.Clone() };
            c.Subtree.ManifestCharaUnknown = null;
            c.Res.CopyFrom(Res, c.Subtree.ReferencedResources());
            return c;
        }
    }
}
