// Cloth and hair physics at run time: a scene part that follows the cloth blocks (a character's and the scene's) and runs the foundation's instances.
//   who tells it   a change of `chara.cloth` (the character's instances follow the block in the next Apply), a change of the scene's `cloth` block, a built
//                  character, a flush (AfterFlush), a node that left the tree or came back, a load; (7.3a) a holes-only change `chara.cloth.looks` (a shot's
//                  edit) is followed by the character's look alone (ClothLook.FollowHoles), or by its Sync when that cannot follow it
//   the clock      still instances never solve between settles (skinning carries the drape); a settle runs in LateApply over frames, whatever the scene
//                  clock does; live instances and chains solve at stage 810 in substeps of the scene clock (ClothChara)
//   the model      every lasting operation is an edit of a block (the ops make them), and the instances follow the block here; a settle's end is the one
//                  edit this part makes (label «Drape», with the options it was started with). What a live solve does changes no model value.
//   nothing        a scene without a non-empty block and without a plugin collider: no object, no subscription, no allocation in any frame
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed partial class ClothPart : ISceneRuntimePart, IDisposable
    {
        /// <summary>The refusal for a character or an instance that is not there.</summary>
        public const string Unavailable = "unavailable";

        SceneRuntime rt;
        bool active;
        Dictionary<string, ClothChara> charas;
        HashSet<string> dirty;
        /// <summary>(7.3a) Characters whose block changed only in its small holes since the last Apply (the record <see cref="HolesChangePath"/>).</summary>
        HashSet<string> holesDirty;
        List<string> scratch;

        /// <summary>(7.3a, the light path for shot holes) The record of a holes-only change of a character's block (R2's ClothHolesCommand).</summary>
        internal const string HolesChangePath = ClothEditCommand.ChangePath + ".looks";
        bool worldDirty, treeDirty;
        List<Extra> extras;
        Dictionary<SkinnedMeshRenderer, Mesh> sources;
        Dictionary<string, ClothBodyFit> fits;
        Dictionary<string, ObstacleField> obstacleFields;
        /// <summary>Obstacle fields replaced while a settle held them (a settle keeps its request's colliders): disposed when no settle runs.</summary>
        readonly List<ObstacleField> retired = new List<ObstacleField>();
        /// <summary>Scratch lists of OtherShapes and ObstacleColliders (main thread), reused from call to call.</summary>
        readonly List<ClothShape> otherTmp = new List<ClothShape>();
        readonly List<(BodyField field, float4x4 at)> obstacleTmp = new List<(BodyField field, float4x4 at)>();
        readonly List<string> obstacleNodeTmp = new List<string>();
        ClothSceneValues sceneValues;
        // the weight sources of re-paints this run of the app made, by the drape blob that holds them (content-addressed, so undo and redo keep it);
        // a later store of a weighted drape of the same garment carries it
        readonly Dictionary<string, string> weightSources = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>The renderers (node, part, renderer) cloth.holes.merged was reported for since the scene was cleared.</summary>
        readonly HashSet<string> holesMergedReported = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The app setting cloth.settleFrameMs (5-200, default 25): the main thread's wait per frame for a settle. The app sets it from its settings.</summary>
        public static int SettleFrameMs = 25;

        static int burst = -1;
        /// <summary>cloth.status.burst: Burst is enabled and a probe job does not run managed.</summary>
        public static bool BurstEnabled
        {
            get
            {
                if (burst < 0)
                {
                    try { burst = ClothBurst.Enabled ? 1 : 0; }
                    catch (Exception) { burst = 0; }
                }
                return burst == 1;
            }
        }

        /// <summary>A settle of one instance ended (node, garment, settled); not raised for a cancelled settle.</summary>
        public event Action<string, ClothGarmentKey, bool> SettleEnded;

        internal SceneRuntime Runtime => rt;
        internal ResStore Res => rt?.Model?.File?.Res;
        internal ClothSceneValues SceneValues => sceneValues ??= ClothValues.Scene(rt?.Model?.Cloth);
        /// <summary>True while the part holds or follows anything (tests: false for a scene without cloth).</summary>
        public bool Active => active;
        /// <summary>The characters with cloth state now (tests).</summary>
        public int CharaCount => charas?.Count ?? 0;

        // ------------------------------------------------------------ ISceneRuntimePart

        public void Attach(SceneRuntime r) => rt = r;

        void Activate()
        {
            if (active || rt == null) return;
            active = true;
            charas ??= new Dictionary<string, ClothChara>(StringComparer.Ordinal);
            dirty ??= new HashSet<string>(StringComparer.Ordinal);
            scratch ??= new List<string>();
            sources ??= new Dictionary<SkinnedMeshRenderer, Mesh>();
            fits ??= new Dictionary<string, ClothBodyFit>(StringComparer.Ordinal);
            obstacleFields ??= new Dictionary<string, ObstacleField>(StringComparer.Ordinal);
            rt.CharaBuilt += OnCharaBuilt;
            rt.Session.Events.NodeForgotten += OnForgotten;
        }

        void Deactivate()
        {
            if (!active) return;
            active = false;
            if (rt != null)
            {
                rt.CharaBuilt -= OnCharaBuilt;
                rt.Session.Events.NodeForgotten -= OnForgotten;
            }
        }

        static bool HasBlock(TreeNode n) => (n?.State as CharaNodeState)?.Cloth is CharaCloth c && !c.IsEmpty;

        void MarkDirty(string id)
        {
            Activate();
            dirty.Add(id);
        }

        public void OnChanged(SceneChangeBatch b)
        {
            if (b == null || b.Origin == ChangeOrigin.Capture) return;
            if (b.Origin == ChangeOrigin.Undo || b.Origin == ChangeOrigin.Redo) FollowRebase();   // 7.3: an undo or a redo starts no follow (ClothFollow.cs)
            var l = b.Changes;
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i];
                switch (c.Kind)
                {
                    case SceneChangeKind.NodeChanged:
                        if (c.Path != null && FieldPath.Overlaps(c.Path, ClothEditCommand.ChangePath))
                        {
                            if (b.Origin == ChangeOrigin.Undo || b.Origin == ChangeOrigin.Redo) CharaOf(c.NodeId)?.CancelSession("cancelled: an undo or redo of the character's cloth");
                            // 7.3a: a holes-only change (a shot's edit) is followed narrowly in Apply; an undo or a redo of anything syncs the character
                            if (c.Path == HolesChangePath && b.Origin != ChangeOrigin.Undo && b.Origin != ChangeOrigin.Redo)
                            {
                                Activate();
                                (holesDirty ??= new HashSet<string>(StringComparer.Ordinal)).Add(c.NodeId);
                            }
                            else MarkDirty(c.NodeId);
                        }
                        break;
                    case SceneChangeKind.SceneChanged:
                        if (c.Path == ClothWorldEditCommand.ChangePath) { Activate(); worldDirty = true; }
                        break;
                    case SceneChangeKind.NodeAdded:
                    case SceneChangeKind.NodeRemoved:
                    case SceneChangeKind.NodeMoved:
                        if (active) treeDirty = true;
                        else if (c.Kind == SceneChangeKind.NodeAdded && HasBlock(rt.Model.Find(c.NodeId))) MarkDirty(c.NodeId);
                        if (active && c.NodeId != null && HasBlock(rt.Model.Find(c.NodeId))) dirty.Add(c.NodeId);
                        break;
                }
            }
        }

        public void Apply()
        {
            if (!active) return;
            if (worldDirty)
            {
                worldDirty = false;
                sceneValues = null;
                windValues = null;   // 7.4: the wind follows the scene block
                // a world edit drops only the fields whose obstacle went, is no longer a mesh, or whose voxel changed (others: no bake again)
                float voxel = SceneValues.Voxel;
                var meshes = new HashSet<string>(StringComparer.Ordinal);
                var w = rt.Model.Cloth;
                if (w != null)
                    foreach (var o in w.AppliedObstacles())
                        if (o.AppliedShape == ClothObstacle.ShapeMesh) meshes.Add(o.Node);
                scratch ??= new List<string>();
                scratch.Clear();
                foreach (var kv in obstacleFields)
                    if (!meshes.Contains(kv.Key) || (!kv.Value.Box && kv.Value.Voxel != voxel)) scratch.Add(kv.Key);
                foreach (var k in scratch)
                {
                    var f = obstacleFields[k];
                    if (AnySettling()) retired.Add(f);
                    else f.Dispose();
                    obstacleFields.Remove(k);
                }
                scratch.Clear();
            }
            if (retired.Count > 0 && !AnySettling())
            {
                foreach (var f in retired) f.Dispose();
                retired.Clear();
            }
            if (treeDirty)
            {
                treeDirty = false;
                foreach (var c in charas.Values)
                {
                    var r = c.R;
                    if (r == null) continue;
                    bool buried = r.InGraveyard;
                    if (buried != c.Buried) dirty.Add(c.NodeId);
                }
            }
            // 7.3a: holes-only changes first: the character's look follows them alone, or the character joins the ones that sync
            if (holesDirty != null && holesDirty.Count > 0)
            {
                scratch.Clear();
                scratch.AddRange(holesDirty);
                holesDirty.Clear();
                scratch.Sort(StringComparer.Ordinal);
                foreach (var id in scratch) if (!dirty.Contains(id) && !FollowHoles(id)) dirty.Add(id);
            }
            if (dirty.Count > 0)
            {
                scratch.Clear();
                scratch.AddRange(dirty);
                dirty.Clear();
                scratch.Sort(StringComparer.Ordinal);
                foreach (var id in scratch) Sync(id);
            }
            // a settle's or a session's kept drape has reached its instance by now (rebuilt); the reads skin the drape again (EN11)
            foreach (var c in charas.Values)
                foreach (var i in c.Instances) i.KeptAhead = false;
        }

        public void LateApply()
        {
            if (!active) return;
            PhysicsJumps.AfterMotion(rt);
            // 7.2 trial 2: the stillness of the characters someone watches (the panel, a drape tool, resettleAuto), sampled once a frame after the motion
            double now = System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
            bool all = now < watchAllUntil;
            foreach (var c in charas.Values)
            {
                c.TrackStill(now, all);
                if (c.Baking) c.PollField();
                if (c.IsSettling) c.AdvanceSettle(SettleFrameMs);
                if (c.Waiting != null) c.AdvanceWaiting();
                if (c.Session != null) c.AdvanceSession(ToolFrameMs);
                if (c.FlapsPending) c.AdvanceFlaps();
                if (c.SeekPending)
                {
                    c.SeekPending = false;
                    if (c.R != null) PhysicsJumps.ArmNextStep(c.R, PhysicsJumps.Seek);
                }
            }
            // 7.3: the take-offs whose last fall ended in this frame: their stage D, outside the loop over the characters (contract T2)
            RunTakeOffEnds();
            if (SceneValues.ResettleAuto) AutoResettle(now);
            FollowWatch(now);   // 7.3: the grabs' follow watch, after the automatic re-settle (one solve a still period; ClothFollow.cs)
            // 7.3a: a copy an operation of this frame replaced gets its look stream and mark; a held-back reveal comes due (ClothLook.cs)
            foreach (var c in charas.Values)
            {
                if (c.LookPending) c.RefreshLook();
                c.Look?.Tick(now);
            }
            foreach (var c in charas.Values) if (c.CoverageDirty) c.RefreshCoverage();
        }

        public void Clear()
        {
            PhysicsJumps.DropAll(rt);
            wind?.Dispose();
            wind = null;
            windValues = null;
            if (charas != null)
            {
                foreach (var c in charas.Values) c.Dispose();
                charas.Clear();
            }
            sources?.Clear();
            dirty?.Clear();
            holesDirty?.Clear();
            takeOffEnds.Clear();
            holesMergedReported.Clear();
            worldDirty = treeDirty = false;
            sceneValues = null;
            fits?.Clear();
            if (obstacleFields != null)
            {
                foreach (var f in obstacleFields.Values) f.Dispose();
                obstacleFields.Clear();
            }
            foreach (var f in retired) f.Dispose();
            retired.Clear();
            if (extras == null || extras.Count == 0) Deactivate();
        }

        public void OnLoadedRealized()
        {
            var m = rt?.Model;
            if (m == null) return;
            if (m.Cloth != null && !m.Cloth.IsEmpty) { Activate(); worldDirty = true; }
            foreach (var n in m.PreOrder())
                if (HasBlock(n)) MarkDirty(n.Id);
        }

        public void Dispose()
        {
            if (charas != null)
            {
                foreach (var c in charas.Values) c.Dispose();
                charas.Clear();
            }
            extras?.Clear();
            Clear();
            Deactivate();
        }

        void OnCharaBuilt(CharaRealization c)
        {
            fits?.Remove(c.NodeId);
            if (HasBlock(c.Node) || (charas != null && charas.ContainsKey(c.NodeId))) dirty.Add(c.NodeId);
        }

        void OnForgotten(string id)
        {
            if (rt.Model.Find(id) != null) return;
            fits?.Remove(id);
            if (charas == null || !charas.TryGetValue(id, out var c)) return;
            c.Dispose();
            charas.Remove(id);
        }

        /// <summary>(7.3a) A holes-only change of a built character that has a look, followed by the look alone; false: the character syncs instead.</summary>
        bool FollowHoles(string id)
        {
            if (!charas.TryGetValue(id, out var c) || c.Look == null || c.Buried) return false;
            var r = rt.FindChara(id);
            if (r == null || !ReferenceEquals(c.R, r) || r.State != RealizationState.Built || r.InGraveyard) return false;
            var block = (rt.Model.Find(id)?.State as CharaNodeState)?.Cloth;
            if (block == null || block.IsEmpty) return false;
            return c.Look.FollowHoles(block);
        }

        void Sync(string id)
        {
            var node = rt.Model.Find(id);
            var block = (node?.State as CharaNodeState)?.Cloth;
            charas.TryGetValue(id, out var c);
            var r = rt.FindChara(id);
            // a deleted character in the graveyard: its instances sleep as they are (no solve, no write) until an undo brings it back or it is forgotten
            if (node == null && c != null && r != null && r.InGraveyard && ReferenceEquals(c.R, r))
            {
                // a drape session on it ends first (cancelled: the target back to its block, so an undo brings the drape before the session)
                if (!c.Buried) c.CancelSession("cancelled: the character was deleted");
                c.Buried = true;
                return;
            }
            if (node == null || r == null || r.State != RealizationState.Built || block == null || block.IsEmpty)
            {
                if (c == null) return;
                if (r != null && r.State == RealizationState.Built && (block == null || block.IsEmpty) && c.Baking) { c.Drop(true); return; }
                c.Dispose();
                charas.Remove(id);
                return;
            }
            if (c == null) charas[id] = c = new ClothChara(this, id);
            c.Sync(r, block);
        }

        /// <summary>A flush of the character ran (one line in its realization): swapped parts follow the block again, a body shape refits the shapes.</summary>
        internal void AfterFlush(CharaRealization c, HS2Next.Chara.Edit.FlushReport r)
        {
            if (!active || c == null || r == null) return;
            bool body = r.BodyShapeChanged || r.HeadSwapped;
            if (body) fits.Remove(c.NodeId);
            if (!charas.TryGetValue(c.NodeId, out var ch)) return;
            ch.CancelSession("cancelled: the character was edited");
            ch.AfterFlush(body, r.DynBone != "none");
            ch.Look?.ReapplyMarks();   // 7.3a: a 6.4 edit or a part's reload replaced or edited the material copies (ClothLook.cs)
            ch.CoverageDirty = true;
            if (r.AnySwap || r.HeadSwapped || r.AccessorySlotsSwapped.Count > 0 || r.DynBone != "none" || r.NewObjects.Count > 0) dirty.Add(c.NodeId);
        }

        // ------------------------------------------------------------ the worn parts

        /// <summary>The worn parts of a built character, in part-key order; null when the node is not a built character.</summary>
        public IReadOnlyList<ClothWornPart> Worn(string nodeId)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built || r.Context == null) return null;
            return WornOf(r);
        }

        internal List<ClothWornPart> WornOf(CharaRealization r)
        {
            var l = new List<ClothWornPart>();
            var ctx = r.Context;
            if (ctx == null) return l;
            var db = r.Motion ? r.Motion.Get<DynamicBoneStage>() : null;
            for (int k = 0; k < (ctx.Clothes?.Length ?? 0); k++)
            {
                var go = ctx.Clothes[k];
                if (!go) continue;
                var row = ctx.ClothesEntries != null && k < ctx.ClothesEntries.Length ? ctx.ClothesEntries[k] : null;
                AddPart(l, r, db, ClothPartKeys.Canonical("clothes:" + k), go, row != null ? row.Key.ToString() : "", row?.Category ?? 0);
            }
            for (int k = 0; k < (ctx.Hair?.Length ?? 0); k++)
            {
                var go = ctx.Hair[k];
                if (!go) continue;
                string item = ctx.Edit?.Doc?.Hair?.Parts[k]?.Item ?? r.Stored?.Chara?.Hair?.Parts[k]?.Item ?? "";
                AddPart(l, r, db, ClothPartKeys.Canonical("hair:" + k), go, item, 300 + k);
            }
            if (ctx.Accessories != null)
                foreach (var a in ctx.Accessories)
                {
                    if (a == null || !a.Object) continue;
                    string id = r.AccessoryIdOf(a);
                    if (id == null) continue;
                    AddPart(l, r, db, "acc:" + id, a.Object, a.Entry != null ? a.Entry.Key.ToString() : "", a.Entry?.Category ?? a.Type);
                }
            l.Sort((a, b) => string.CompareOrdinal(a.Part, b.Part));
            return l;
        }

        void AddPart(List<ClothWornPart> l, CharaRealization r, DynamicBoneStage db, string part, GameObject go, string itemRef, int category)
        {
            if (part == null) return;
            var p = new ClothWornPart { Part = part, Ref = itemRef ?? "", Category = category, Chains = db != null ? ChainsOf(r, db, part).Count : 0 };
            var smrs = new List<SkinnedMeshRenderer>();
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!s || HasHolderBetween(s.transform, go.transform)) continue;
                var m = SourceOf(s) ?? s.sharedMesh;
                if (!m) continue;
                smrs.Add(s);
            }
            smrs.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var s in smrs)
            {
                var m = SourceOf(s) ?? s.sharedMesh;
                var w = new ClothWornRenderer { Renderer = s.name, Vertices = m.vertexCount, Readable = m.isReadable, Key = new ClothGarmentKey(part, s.name, p.Ref, category, m.vertexCount), Smr = s };
                p.Renderers.Add(w);
            }
            if (p.Renderers.Count == 0 && p.Chains == 0) return;
            l.Add(p);
        }

        static bool HasHolderBetween(Transform t, Transform top)
        {
            for (var x = t; x && x != top; x = x.parent) if (SceneNodeHolder.IsHolder(x)) return true;
            return false;
        }

        internal SkinnedMeshRenderer RendererOf(ClothWornRenderer w) => w?.Smr;

        /// <summary>The DynamicBone chains a part owns: hair and clothes by category and kind, accessories by slot.</summary>
        internal List<DynamicBoneChain> ChainsOf(CharaRealization r, DynamicBoneStage db, string part)
        {
            var l = new List<DynamicBoneChain>();
            if (db == null || part == null) return l;
            var kind = ClothPartKeys.KindOf(part);
            int index = -1, slot = -1;
            if (kind == ClothPartKeys.Kind.Clothes) index = ClothPartKeys.ClothesIndex(part);
            else if (kind == ClothPartKeys.Kind.Hair) index = HairIndex(part);
            else if (kind == ClothPartKeys.Kind.Accessory)
            {
                string id = part.Substring(4);
                var acc = r.Context?.Accessories;
                if (acc != null) foreach (var a in acc) if (a != null && r.AccessoryIdOf(a) == id) { slot = a.Slot; break; }
                if (slot < 0) return l;
            }
            foreach (var c in db.Chains)
            {
                bool mine = kind == ClothPartKeys.Kind.Clothes ? c.Category == DynamicBoneCategory.Clothes && c.Kind == index
                    : kind == ClothPartKeys.Kind.Hair ? c.Category == DynamicBoneCategory.Hair && c.Kind == index
                    : c.Category == DynamicBoneCategory.Accessory && c.Slot == slot;
                if (mine) l.Add(c);
            }
            return l;
        }

        static int HairIndex(string part)
        {
            string tail = part.Substring(5);
            int k = Array.IndexOf(HairData.PartNames, tail);
            if (k >= 0) return k;
            return tail.Length == 1 && tail[0] >= '0' && tail[0] <= '3' ? tail[0] - '0' : -1;
        }

        // ------------------------------------------------------------ the reads

        ClothChara CharaOf(string nodeId) => charas != null && nodeId != null && charas.TryGetValue(nodeId, out var c) ? c : null;

        ClothInstance InstanceOf(string nodeId, ClothGarmentKey key)
        {
            var c = CharaOf(nodeId);
            if (c == null) return null;
            foreach (var i in c.Instances) if (i.Key.Equals(key) && i.Sim != null) return i;
            return null;
        }

        /// <summary>The instance of a garment as built now; null when there is none (inactive entry, not built, refused).</summary>
        public ClothInstanceRow Instance(string nodeId, ClothGarmentKey key)
        {
            var c = CharaOf(nodeId);
            var i = InstanceOf(nodeId, key);
            if (i == null) return null;
            var g = i.Sim.Graph;
            c.LastSettles.TryGetValue(i.Key, out var last);
            var row = new ClothInstanceRow
            {
                Key = i.Key, Mode = i.Mode, Particles = g.ParticleCount, Stretch = g.Edges.Length, Bend = g.Bends.Length, LongRange = i.Sim.State.LongRangeCount,
                Seams = i.Sim.Seams?.Count ?? 0, Islands = g.IslandCount, Broken = i.BrokenCount, Grabs = i.GrabCount, Layer = i.Layer,
                Settled = last != null && last.Settled, Settling = i.Settling, LastSettle = last,
                Vertices = i.Copy ? i.Copy.vertexCount : 0, Added = i.AddedVertices, TearOperations = i.TearOperations, Pieces = i.PieceSets.Count,
            };
            row.Findings.AddRange(i.Findings);
            return row;
        }

        /// <summary>The chain instance of a part; null when none.</summary>
        public ClothChainRow Chain(string nodeId, string part)
        {
            var c = CharaOf(nodeId);
            if (c == null || part == null) return null;
            string k = ClothPartKeys.Canonical(part) ?? part;
            foreach (var ch in c.Chains)
                if (ch.Part == k) return new ClothChainRow { Part = ch.Part, Chains = ch.Chains.Count, Particles = ch.Particles, Active = ch.Active };
            return null;
        }

        // ------------------------------------------------------------ (7.4) the scene's wind (spec 9)

        ClothWind wind;
        HS2Next.Scenes.Cloth.ClothWindValues windValues;
        int zonesAge = -1;
        readonly List<WindZone> zoneScratch = new List<WindZone>();

        /// <summary>The scene's wind as it acts (the scene block's values, clamped), read again after a world edit.</summary>
        public HS2Next.Scenes.Cloth.ClothWindValues WindValues => windValues ??= ClothValues.Wind(rt?.Model?.Cloth);

        /// <summary>
        /// The wind the chains read this frame: the scene's values, and with `map` on the map's WindZones (refreshed once a second of frames, ordered by
        /// position for a fixed sum); null while it does not blow (speed 0 and no zone).
        /// </summary>
        internal ClothWind WindFor()
        {
            var v = WindValues;
            if (!v.On && !v.Map) return null;
            wind ??= new ClothWind();
            wind.Set(new HS2Next.ClothKernel.ClothWindValues
            {
                Speed = v.Speed, Yaw = v.Yaw, Pitch = v.Pitch, Gust = v.Gust, GustPeriod = v.GustPeriod, Turbulence = v.Turbulence, Scale = v.Scale, Seed = v.Seed, Map = v.Map,
            });
            if (v.Map && (zonesAge < 0 || ++zonesAge >= 60))
            {
                zonesAge = 0;
                wind.Zones.Clear();
                zoneScratch.Clear();
                foreach (var z in UnityEngine.Object.FindObjectsByType<WindZone>(FindObjectsSortMode.None)) if (z && z.gameObject.activeInHierarchy) zoneScratch.Add(z);
                zoneScratch.Sort((a, b) =>
                {
                    var pa = a.transform.position; var pb = b.transform.position;
                    int c = pa.x.CompareTo(pb.x); if (c != 0) return c;
                    c = pa.y.CompareTo(pb.y); if (c != 0) return c;
                    return pa.z.CompareTo(pb.z);
                });
                foreach (var z in zoneScratch)
                    wind.Zones.Add(new ClothWindZone
                    {
                        Kind = z.mode == WindZoneMode.Spherical ? ClothWindZone.Spherical : ClothWindZone.Directional,
                        Position = z.transform.position, Forward = z.transform.forward, Radius = z.radius, Main = z.windMain, Turbulence = z.windTurbulence,
                    });
            }
            else if (!v.Map) { wind.Zones.Clear(); zonesAge = -1; }
            return wind.On ? wind : null;
        }

        /// <summary>(7.4) A character's chain instance of a part (canonical or not); null when the part has none.</summary>
        public ChainInstance ChainInstanceOf(string nodeId, string part)
        {
            var c = CharaOf(nodeId);
            if (c == null || part == null) return null;
            string k = ClothPartKeys.Canonical(part) ?? part;
            foreach (var ch in c.Chains) if (ch.Part == k) return ch;
            return null;
        }

        /// <summary>(7.4, hair.compare) Shows a part's HS2 chains (<paramref name="game"/>) or its new physics again; not saved, not an edit. False when the
        /// part has no chain instance.</summary>
        public bool Compare(string nodeId, string part, bool game)
        {
            var ch = ChainInstanceOf(nodeId, part);
            var r = ch?.Owner?.R;
            if (ch == null || r == null) return false;
            ch.SetShowGame(game, r.Motion ? r.Motion.Get<DynamicBoneStage>() : null);
            return true;
        }

        /// <summary>The character's field; never null (State none).</summary>
        public ClothFieldInfo Field(string nodeId)
        {
            var f = CharaOf(nodeId)?.FieldInfo;
            return f == null ? new ClothFieldInfo() : new ClothFieldInfo { State = f.State, Voxel = f.Voxel, Ms = f.Ms, Nodes = f.Nodes, Bytes = f.Bytes };
        }

        /// <summary>Render vertex -> particle of an instance (a copy); null when there is no instance.</summary>
        public int[] ParticleOfVertex(string nodeId, ClothGarmentKey key) => InstanceOf(nodeId, key)?.Sim.Graph.RenderToParticle.ToArray();

        /// <summary>
        /// Where an instance's particles are now (EN11, one computation): a live one, or one a settle or a session solves, as last solved; a still one its
        /// drape skinned with the bones as they stand (no state changed). The caller disposes the copy.
        /// </summary>
        static Unity.Collections.NativeArray<float3> Here(ClothInstance i)
        {
            var a = new Unity.Collections.NativeArray<float3>(i.Sim.Graph.ParticleCount, Unity.Collections.Allocator.TempJob);
            try { i.WorldNow(a); }
            catch { a.Dispose(); throw; }
            return a;
        }

        /// <summary>The particle nearest to <paramref name="at"/> (world) where the garment is now (a still drape as skinned now); -1 when no instance.</summary>
        public int NearestParticle(string nodeId, ClothGarmentKey key, Vector3 at, out float distance)
        {
            distance = 0f;
            var i = InstanceOf(nodeId, key);
            if (i == null) return -1;
            var x = Here(i);
            try
            {
                int best = -1;
                float bd = float.PositiveInfinity;
                float3 p = at;
                for (int k = 0; k < x.Length; k++)
                {
                    float d = math.distance(x[k], p);
                    if (d < bd) { bd = d; best = k; }
                }
                distance = best >= 0 ? bd : 0f;
                return best;
            }
            finally { x.Dispose(); }
        }

        /// <summary>The particles within <paramref name="radius"/> of particle <paramref name="particle"/>, ascending; it included.</summary>
        public List<int> ParticlesNear(string nodeId, ClothGarmentKey key, int particle, float radius)
        {
            var l = new List<int>();
            var i = InstanceOf(nodeId, key);
            if (i == null) return l;
            var x = Here(i);
            try
            {
                if (particle < 0 || particle >= x.Length) return l;
                float3 c = x[particle];
                for (int k = 0; k < x.Length; k++) if (k == particle || math.distance(x[k], c) <= radius) l.Add(k);
                return l;
            }
            finally { x.Dispose(); }
        }

        /// <summary>
        /// The particles' world positions into <paramref name="into"/> (EN11): a live instance's as last solved; a still instance's drape skinned with the bones as
        /// they stand at the call; during the character's session the session's. min(particles, into.Length) written and returned; 0 when no instance.
        /// </summary>
        public int ReadPositions(string nodeId, ClothGarmentKey key, Vector3[] into) => WorldNow(nodeId, key, into);

        /// <summary>
        /// World positions now into <paramref name="into"/>: a live instance as last solved; a still one its drape skinned with the bones as they stand (EN11, no
        /// state changed); during the character's session the session's particles. min(particles, into.Length) written and returned; 0 when no instance.
        /// </summary>
        public int WorldNow(string nodeId, ClothGarmentKey key, Vector3[] into)
        {
            var i = InstanceOf(nodeId, key);
            if (i == null || into == null) return 0;
            var x = Here(i);
            try
            {
                int n = Math.Min(x.Length, into.Length);
                for (int k = 0; k < n; k++) into[k] = x[k];
                return n;
            }
            finally { x.Dispose(); }
        }

        // ------------------------------------------------------------ settle, bake

        /// <summary>
        /// Starts a settle of these still instances. <paramref name="steps"/> null: each instance's settleSteps. Its end makes one entry «Drape» with
        /// <paramref name="o"/>'s Record and Source. A settle of the character already running: a run with ErrorCode busy.
        /// </summary>
        public ClothRun Settle(string nodeId, IReadOnlyList<ClothGarmentKey> keys, int? steps, ExecuteOptions o)
        {
            var c = CharaOf(nodeId);
            if (c == null) return ClothRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            return c.StartSettle(keys ?? new List<ClothGarmentKey>(), steps, o);
        }

        public bool IsSettling(string nodeId) => CharaOf(nodeId)?.IsSettling ?? false;

        bool AnySettling()
        {
            if (charas == null) return false;
            foreach (var c in charas.Values) if (c.IsSettling) return true;
            return false;
        }

        /// <summary>
        /// A bake of the character waits for its settle: the settle runs to its end now (its field completed, at most its cap of steps) and its drape is
        /// applied, so the bake reads the drape as kept. Nothing when no settle runs. Main thread.
        /// </summary>
        public void FinishSettleNow(string nodeId)
        {
            var c = CharaOf(nodeId);
            if (c == null) return;
            if (c.Session != null && FinishSessionNow(nodeId) && !c.IsSettling) return;
            if (!c.IsSettling) return;
            for (int guard = 0; guard < 64 && c.IsSettling; guard++)
            {
                if (c.Baking) c.PollField(true);
                c.AdvanceSettle(0);
            }
            rt.ApplyNow();
        }

        /// <summary>Cancels the settles of these instances (null: every one of the character): no entry, the shape back to the drape before. How many.</summary>
        public int CancelSettle(string nodeId, IReadOnlyList<ClothGarmentKey> keys) => CharaOf(nodeId)?.CancelSettle(keys) ?? 0;

        /// <summary>Bakes the character's body field at <paramref name="voxel"/> (0.05 or 0.035), or answers the cached one (Cached true).</summary>
        public ClothRun Bake(string nodeId, float voxel)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built) return ClothRun.Failed(Unavailable, "character " + nodeId + " is not built");
            Activate();
            var c = CharaOf(nodeId);
            if (c == null) charas[nodeId] = c = new ClothChara(this, nodeId);
            if (c.R == null) c.Sync(r, (r.Node?.State as CharaNodeState)?.Cloth);
            return c.RequestField(voxel, SceneValues.SkinOffset);
        }

        internal void RaiseSettleEnded(string node, ClothGarmentKey key, bool settled)
        {
            var h = SettleEnded;
            if (h == null) return;
            foreach (Action<string, ClothGarmentKey, bool> d in h.GetInvocationList())
            {
                try { d(node, key, settled); }
                catch (Exception e) { Debug.LogWarning("cloth: a SettleEnded handler threw: " + e); }
            }
        }

        // ------------------------------------------------------------ meshes

        internal void NoteSource(SkinnedMeshRenderer s, Mesh m) { if (s && sources != null) sources[s] = m; }
        internal Mesh SourceOf(SkinnedMeshRenderer s) => s && sources != null && sources.TryGetValue(s, out var m) ? m : null;
        internal void ForgetSource(SkinnedMeshRenderer s) { if (!ReferenceEquals(s, null)) sources?.Remove(s); }

        /// <summary>Another writer put a mesh of another vertex count on the renderer: the instance goes (cloth.meshChanged).</summary>
        internal void MeshChanged(ClothInstance i, int vertices)
        {
            var c = i.Owner;
            string why = ClothFindings.MeshChanged + ": " + i.Key.Renderer + " now draws a mesh of " + vertices + " vertices, the garment had " + i.Key.Vertices;
            c.Refused[i.Key] = why;
            rt?.ReportOnce(FindingSeverity.Warning, ClothFindings.MeshChanged, c.NodeId, why);
            c.Instances.Remove(i);
            i.Dispose();
        }

        // ------------------------------------------------------------ the colliders of every instance

        /// <summary>Other characters within 1 unit of <paramref name="bounds"/>, as their fitted shapes (the scene value others).</summary>
        internal void OtherShapes(ClothChara self, Bounds bounds, List<ClothShape> into, List<ClothColliders.ShapeKey> keys = null)
        {
            if (!SceneValues.Others || rt == null) return;
            var near = bounds;
            near.Expand(2f);
            foreach (var r in rt.Charas())
            {
                if (r == null || r == self.R || r.State != RealizationState.Built || r.InGraveyard || r.Context == null) continue;
                if (!fits.TryGetValue(r.NodeId, out var fit))
                {
                    fit = ClothBodyFit.Make(r);
                    fits[r.NodeId] = fit;
                }
                if (fit == null) continue;
                otherTmp.Clear();
                fit.AddTo(otherTmp, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction);
                for (int j = 0; j < otherTmp.Count; j++)
                {
                    if (!ShapeBounds(otherTmp[j]).Intersects(near)) continue;
                    into.Add(otherTmp[j]);
                    keys?.Add(new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Other, r.NodeId, j));
                }
            }
        }

        static Bounds ShapeBounds(ClothShape s)
        {
            switch (s.Kind)
            {
                case ClothShape.Sphere: return new Bounds(s.Center, Vector3.one * (2f * s.Radius));
                case ClothShape.Capsule: return new Bounds(s.Center, Vector3.one * (2f * (s.Radius + s.HalfLength)));
                default: return new Bounds(s.Center, Vector3.one * (2f * math.length(s.HalfExtents)));
            }
        }

        sealed class ObstacleField : IDisposable
        {
            public BodyField Field;
            public bool Box;
            /// <summary>The voxel the field was baked with.</summary>
            public float Voxel;
            public void Dispose() { Field?.Dispose(); Field = null; }
        }

        /// <summary>The scene's obstacles: a box shape, or the item's mesh field moved rigidly with it (fields of a live set are read again every frame).
        /// With <paramref name="last"/> (a live set: each field's placement by node in the character's previous live solve) a field carries that
        /// placement as its previous one, so a moved item wakes and carries the cloth like a box; a move beyond jumpDistance is a jump (no carry).
        /// <paramref name="last"/> then holds the placements of this solve. <paramref name="keys"/>, when given, receives each box shape's identity.</summary>
        internal void ObstacleColliders(ClothCollision col, List<ClothShape> shapes, Dictionary<string, float4x4> last = null, List<ClothColliders.ShapeKey> keys = null)
        {
            col.ClearFields();
            obstacleTmp.Clear();
            obstacleNodeTmp.Clear();
            ObstacleInputs(obstacleTmp, shapes, obstacleNodeTmp, keys);
            for (int i = 0; i < obstacleTmp.Count; i++)
            {
                var (f, m) = obstacleTmp[i];
                float4x4? prev = null;
                if (last != null && last.TryGetValue(obstacleNodeTmp[i], out var p) && math.distance(p.c3.xyz, m.c3.xyz) <= SceneValues.JumpDistance) prev = p;
                col.AddField(f, m, prev, body: false);
            }
            if (last != null)
            {
                last.Clear();
                for (int i = 0; i < obstacleTmp.Count; i++) last[obstacleNodeTmp[i]] = obstacleTmp[i].at;
            }
        }

        /// <summary>The obstacles as they stand now: mesh fields with their placement, and box shapes (a settle takes them at its request);
        /// <paramref name="nodes"/>, when given, receives each field's item node in the order of <paramref name="fields"/>; <paramref name="keys"/>, when
        /// given, each box shape's identity in the order of <paramref name="shapes"/>.</summary>
        internal void ObstacleInputs(List<(BodyField field, float4x4 at)> fields, List<ClothShape> shapes, List<string> nodes = null, List<ClothColliders.ShapeKey> keys = null)
        {
            var w = rt?.Model?.Cloth;
            if (w == null) return;
            foreach (var o in w.AppliedObstacles())
            {
                var item = rt.FindItem(o.Node);
                var holder = item?.Holder;
                if (!holder || item.InGraveyard) continue;
                if (o.AppliedShape == ClothObstacle.ShapeMesh)
                {
                    if (!obstacleFields.TryGetValue(o.Node, out var of))
                    {
                        of = new ObstacleField { Voxel = SceneValues.Voxel };
                        var owned = new List<IDisposable>();
                        try
                        {
                            var parts = ClothColliders.ItemMeshParts(holder, owned, out bool unreadable);
                            if (unreadable || parts.Count == 0)
                            {
                                of.Box = true;
                                rt.ReportOnce(FindingSeverity.Warning, ClothFindings.MeshUnreadable, o.Node, "an obstacle's mesh cannot be read: it acts as its box");
                            }
                            else
                            {
                                try { of.Field = BodyField.Bake(parts, SceneValues.Voxel, maxNodes: BodyField.MaxNodes); }
                                catch (ArgumentException e)
                                {
                                    // a mesh too large for a field (BodyField.MaxNodes) acts as its box, like an unreadable one
                                    of.Box = true;
                                    rt.ReportOnce(FindingSeverity.Warning, ClothFindings.Limit, o.Node, "an obstacle's mesh is too large for a field (" + e.Message + "): it acts as its box");
                                }
                            }
                        }
                        finally { foreach (var d in owned) d.Dispose(); }
                        obstacleFields[o.Node] = of;
                    }
                    if (of.Field != null)
                    {
                        var m = (float4x4)Matrix4x4.TRS(holder.position, holder.rotation, Vector3.one);
                        fields.Add((of.Field, m));
                        nodes?.Add(o.Node);
                        continue;
                    }
                }
                if (ClothColliders.ItemBox(holder, out var s, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction))
                {
                    shapes.Add(s);
                    keys?.Add(new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Obstacle, o.Node, 0));
                }
            }
        }

        /// <summary>The obstacle of an item as it acts now: "box", "mesh" (a field) or null when none acts (tests).</summary>
        public string ObstacleState(string itemNode)
        {
            if (obstacleFields != null && obstacleFields.TryGetValue(itemNode, out var f)) return f.Field != null ? "mesh" : "box";
            var w = rt?.Model?.Cloth?.FindObstacle(itemNode);
            return w == null ? null : "box";
        }

        /// <summary>Remembers the source of a re-paint for the drape blob that holds its weights (cloth.inspect's weights.source).</summary>
        internal void NoteWeightSource(string drape, string source)
        {
            if (drape != null && source != null) weightSources[drape] = source;
        }

        /// <summary>The source of the re-paint whose weights the drape blob holds, or null when this run of the app made none (a loaded drape).</summary>
        internal string WeightSourceOf(string drape) => drape != null && weightSources.TryGetValue(drape, out var s) ? s : null;

        /// <summary>ClothEdits.StoreDrape, carrying the re-paint source of the replaced drape to the new one when the new drape still holds weights.</summary>
        internal void StoreDrape(ClothPartEntry e, ClothDrape d, ResStore res)
        {
            string from = e.Drape;
            ClothEdits.StoreDrape(e, d, res);
            if (d != null && d.HasWeights && from != null && e.Drape != null && from != e.Drape && weightSources.TryGetValue(from, out var s) && !weightSources.ContainsKey(e.Drape))
                weightSources[e.Drape] = s;
        }

        /// <summary>Reports cloth.holes.merged once per renderer (a shot's holes or a damage click filled the garment's small holes and the nearest merged).</summary>
        internal void ReportHolesMerged(string node, ClothGarmentKey key)
        {
            if (rt != null && holesMergedReported.Add(node + "|" + key.Part + "|" + key.Renderer))
                rt.Report(FindingSeverity.Info, ClothFindings.HolesMerged, node, key.Renderer + ": " + ClothLimits.MaxHoles + " small holes; new ones merge with the nearest");
        }

        sealed class Extra : IDisposable
        {
            public ClothPart Part;
            public ClothExtraCollider C;
            public void Dispose()
            {
                var p = Part;
                Part = null;
                p?.extras?.Remove(this);
            }
        }

        /// <summary>A plugin's collider joins every cloth and chain instance of the scene until disposed.</summary>
        public IDisposable AddCollider(ClothExtraCollider c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            extras ??= new List<Extra>();
            Activate();
            var e = new Extra { Part = this, C = c };
            extras.Add(e);
            return e;
        }

        /// <summary>The plugin colliders in place.</summary>
        public int ExtraColliderCount => extras?.Count ?? 0;

        internal void ExtraShapes(List<ClothShape> into, List<ClothColliders.ShapeKey> keys = null)
        {
            if (extras == null) return;
            foreach (var e in extras)
                if (ClothColliders.ExtraShape(e.C, out var s))
                {
                    into.Add(s);
                    keys?.Add(new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Extra, e, 0));
                }
        }

        /// <summary>A grab's point now: a world point, or a node's holder or a character's bone plus an offset in its space.</summary>
        internal bool PointOf(ClothPoint p, out Vector3 at)
        {
            at = Vector3.zero;
            if (p == null) return false;
            if (p.At is Vec3 v) { at = new Vector3(v.X, v.Y, v.Z); return true; }
            if (string.IsNullOrEmpty(p.Key)) return false;
            if (!InModel(p.Key)) return false;   // 7.3 (the lead's 09:19 (1)): a target not in the model (deleted: in the graveyard) is inert everywhere (ClothFollow.cs)
            Transform t;
            if (string.IsNullOrEmpty(p.Bone)) t = rt.HolderOf(p.Key);
            else
            {
                var r = rt.FindChara(p.Key);
                t = r != null && r.State == RealizationState.Built ? HS2Next.Scenes.Runtime.AdvancedPoseResolver.Resolve(r, p.Bone) : null;
            }
            if (!t) return false;
            at = t.TransformPoint(new Vector3(p.Offset.X, p.Offset.Y, p.Offset.Z));
            return true;
        }

        // ------------------------------------------------------------ what tests and the report read

        public ClothChara CharaState(string nodeId) => CharaOf(nodeId);

        /// <summary>(7.3a) The character's state, made now when it has none yet, the way <see cref="Bake"/> makes it (a character whose cloth block is
        /// empty has none until its block holds something): cloth.holes {add} reads the garment through it. Null when the character is not built.</summary>
        public ClothChara EnsureCharaState(string nodeId)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built) return null;
            Activate();
            var c = CharaOf(nodeId);
            if (c == null) charas[nodeId] = c = new ClothChara(this, nodeId);
            if (c.R == null) c.Sync(r, (r.Node?.State as CharaNodeState)?.Cloth);
            return c;
        }

        /// <summary>(7.3a) The character's tear look after its pending refresh ran now (a reply made right after an edit and ApplyNow reads the mark and the
        /// reach that edit made); null when no worn renderer of it has tear state.</summary>
        public ClothLook LookNow(string nodeId)
        {
            var c = CharaOf(nodeId);
            if (c == null) return null;
            if (c.LookPending) c.RefreshLook();
            return c.Look;
        }

        /// <summary>The renderers weighted to bones of chains a cloth part switched off, other than its own (EN7).</summary>
        public List<string> SharedChainBones(string nodeId) => CharaOf(nodeId)?.SharedChainRenderers() ?? new List<string>();
        // ------------------------------------------------------------ 7.2: the field as the tools read it, the re-settle, the reads of the tools

        /// <summary>The field as the tools read it; never null. <paramref name="poseCheck"/>: a ready field of another pose digest reads stale (costs a digest).</summary>
        public DrapeFieldInfo DrapeField(string nodeId, bool poseCheck = false) => CharaOf(nodeId)?.DrapeField(poseCheck) ?? new DrapeFieldInfo();

        /// <summary>
        /// Cancels the character's field bake: the state is cancelled at once; its jobs complete and the result is dropped at the next poll; every request waiting
        /// for it ends without an entry, unavailable "cancelled: ...". The instance and its drape stay. 1 when a bake ran, else 0. A cancel and a new request in
        /// one frame give one bake.
        /// </summary>
        public int CancelField(string nodeId) => CharaOf(nodeId)?.CancelField() ?? 0;

        /// <summary>
        /// Starts a re-settle of these still instances (the field for the pose now, the edit solve with the carried drape's max distance; in 7.1's layer order).
        /// <paramref name="steps"/> null: each instance's settleSteps. Its end: one entry «Drape» with <paramref name="o"/> for the instances it moved, Results per
        /// instance, Field and Cached, coverage refreshed. Refused as a done run: busy (cloth.busyTool), unavailable (no instance), bad_args (a live one).
        /// 7.1's CancelSettle(nodeId, null) also cancels a re-settle.
        /// </summary>
        public ClothRun Resettle(string nodeId, IReadOnlyList<ClothGarmentKey> keys, int? steps, ExecuteOptions o)
        {
            var c = CharaOf(nodeId);
            if (c == null) return ClothRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            if (keys == null || keys.Count == 0)
            {
                var all = new List<ClothGarmentKey>();
                foreach (var i in c.Instances) if (!i.IsLive && i.Sim != null && !i.Sleeping) all.Add(i.Key);
                keys = all;
            }
            if (o.Label == null) o.Label = ClothEditCommand.LabelDrape;
            return c.StartSettle(keys, steps, o, true);
        }

        /// <summary>The last re-settle of the character that ended (automatic ones included); null before any.</summary>
        public DrapeResettleInfo LastResettle(string nodeId) => CharaOf(nodeId)?.LastResettle;

        /// <summary>
        /// Per particle, as the solve sees it now (a session's state while one runs): positions as <see cref="WorldNow"/>, the frozen flag, and the max-distance
        /// multiplier (0-255, 100 = 1.0, 0 = pinned). Null arrays are skipped; min(particles, length) written; returns the particle count (0: no instance).
        /// </summary>
        public int ReadParticles(string nodeId, ClothGarmentKey key, Vector3[] positions, bool[] frozen, byte[] multipliers)
        {
            var i = InstanceOf(nodeId, key);
            if (i == null) return 0;
            int np = i.Sim.Graph.ParticleCount;
            if (positions != null)
            {
                var x = Here(i);
                try { for (int k = 0; k < Math.Min(np, positions.Length); k++) positions[k] = x[k]; }
                finally { x.Dispose(); }
            }
            if (frozen != null)
                for (int k = 0; k < Math.Min(np, frozen.Length); k++) frozen[k] = i.Sim.State.IsFrozen(k);
            if (multipliers != null)
            {
                var s = CharaOf(nodeId)?.Session;
                var pv = i.Sim.Graph.ParticleVertex;
                byte[] def = null;
                Unity.Collections.NativeArray<byte> live = default;
                try
                {
                    if (s != null && ReferenceEquals(s.Target, i) && s.Multipliers.IsCreated)
                    {
                        live = new Unity.Collections.NativeArray<byte>(s.Multipliers.Length, Unity.Collections.Allocator.TempJob);
                        ClothBrush.MultiplierBytes(s.Multipliers, live);
                    }
                    else def = i.Definition?.MultipliersOrDefault();
                    for (int k = 0; k < Math.Min(np, multipliers.Length); k++)
                    {
                        int v = pv[k];
                        multipliers[k] = live.IsCreated ? (v < live.Length ? live[v] : ClothBlobs.DefaultMultiplier)
                                       : def != null && v < def.Length ? def[v] : ClothBlobs.DefaultMultiplier;
                        if ((i.Sim.State.Flags[k] & ClothFlags.Stray) != 0) multipliers[k] = 0;
                    }
                }
                finally { if (live.IsCreated) live.Dispose(); }
            }
            return np;
        }

        /// <summary>The definition's seams broken now (the session's while one runs; the entry's list when the instance has not solved), ascending.</summary>
        public IReadOnlyList<int> BrokenNow(string nodeId, ClothGarmentKey key)
        {
            var i = InstanceOf(nodeId, key);
            if (i != null) return i.BrokenNow();
            var e = ((rt?.Model?.Find(nodeId)?.State as CharaNodeState)?.Cloth)?.Find(key);
            return e != null ? new List<int>(e.Broken) : (IReadOnlyList<int>)Array.Empty<int>();
        }

        /// <summary>The cloth instance a renderer is the copy of (any character); false when the renderer is no instance's.</summary>
        public bool InstanceOf(Renderer renderer, out string nodeId, out ClothGarmentKey key)
        {
            nodeId = null;
            key = default;
            if (!renderer || charas == null) return false;
            foreach (var c in charas.Values)
                foreach (var i in c.Instances)
                    if (i.Smr == renderer && i.Sim != null) { nodeId = c.NodeId; key = i.Key; return true; }
            return false;
        }

        /// <summary>A pick (the renderer, the triangle of the renderer's mesh, the world point) mapped to its instance, source triangle, nearest render vertex and that vertex's particle; false when not a cloth instance's.</summary>
        public bool HitOf(Renderer renderer, int triangle, Vector3 point, out DrapeHit hit)
        {
            hit = default;
            if (!InstanceOf(renderer, out string node, out var key)) return false;
            var i = InstanceOf(node, key);
            if (i == null) return false;
            int t = i.SourceTriangleOfCopy(triangle);
            var idx = i.SourceIndices;
            if (t < 0 || 3 * t + 2 >= idx.Length) return false;
            var x = Here(i);
            try
            {
                var rp = i.Sim.Graph.RenderToParticle;
                int best = -1;
                float bd = float.PositiveInfinity;
                for (int c = 0; c < 3; c++)
                {
                    int v = idx[3 * t + c];
                    float d = math.distance(x[rp[v]], (float3)point);
                    if (d < bd) { bd = d; best = v; }
                }
                hit = new DrapeHit { NodeId = node, Key = key, Mode = i.Mode, Triangle = t, Vertex = best, Particle = best >= 0 ? rp[best] : -1 };
                return best >= 0;
            }
            finally { x.Dispose(); }
        }

        /// <summary>The garment is worn but its renderer is not drawn because of its clothes state (half or off): listed greyed, never a target.</summary>
        public bool IsHidden(string nodeId, ClothGarmentKey key)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built) return false;
            foreach (var p in WornOf(r))
                foreach (var w in p.Renderers)
                    if (w.Key.Equals(key)) return HiddenOf(r, w);
            return false;
        }

        /// <summary><see cref="IsHidden(string, ClothGarmentKey)"/> for a row of <see cref="Worn"/> already at hand (no second listing).</summary>
        internal bool IsHidden(string nodeId, ClothWornRenderer w)
        {
            var r = rt?.FindChara(nodeId);
            if (r == null || r.State != RealizationState.Built || w == null) return false;
            return HiddenOf(r, w);
        }

        bool HiddenOf(CharaRealization r, ClothWornRenderer w)
        {
            var smr = RendererOf(w);
            return smr && !smr.gameObject.activeInHierarchy && r.Root && r.Root.activeInHierarchy;
        }

        // ------------------------------------------------------------ the automatic re-settle (scene value resettleAuto)

        /// <summary>Automatic re-settles started (tests).</summary>
        public int AutoResettles { get; private set; }
        /// <summary>The real time an automatic re-settle waits for the pose to stay still (seconds; the stillness of ClothChara).</summary>
        public const double AutoResettleQuiet = ClothChara.StillSeconds;

        /// <summary>
        /// A character with still drapes that has stood still for 0.5 s of real time (nothing of its pose moved beyond the tolerance, ClothChara.Near) in a pose
        /// beyond the tolerance of its drapes' last solve, with no session, settle or re-settle running: a re-settle of its still instances (its own entry «Drape»).
        /// An animation that moves never triggers one, nor does jitter within the tolerance (7.2 trial 2: no longer the clock and the animation's speed).
        /// Not while the character's field is cancelled; a re-settle that ends with an error (refused, cancelled, a failed bake) marks the pose as solved, so
        /// it is asked again only after the pose moves.
        /// </summary>
        void AutoResettle(double now)
        {
            foreach (var c in charas.Values)
            {
                if (c.R == null || c.Buried || c.Suspended || !HasStillDrape(c)) continue;
                double still = c.StillForWatched(now);
                if (c.BusyNow() != ClothBusy.None || still < AutoResettleQuiet || !c.MovedSinceSolve()) continue;
                if (c.DrapeField(false).State == "cancelled") continue;   // the user cancelled its field: no re-settle by the app itself (as AutoBakeDue and FollowWatch)
                AutoResettles++;
                var run = Resettle(c.NodeId, null, null, new ExecuteOptions { Source = CommandSource.System, Label = ClothEditCommand.LabelDrape });
                // refused, cancelled or failed (at once or later): not asked again for this pose
                run.WhenDone(x => { if (x.ErrorCode != null && c.R != null && charas != null && charas.TryGetValue(c.NodeId, out var cur) && ReferenceEquals(cur, c)) c.SolvedHere(); });
            }
        }

        static bool HasStillDrape(ClothChara c)
        {
            foreach (var i in c.Instances) if (!i.IsLive && i.HasDrape && i.Sim != null) return true;
            return false;
        }

        // ------------------------------------------------------------ 7.2 trial 2: stillness

        double watchAllUntil = double.NegativeInfinity;

        /// <summary>
        /// The character's motion plays (ClothChara.Plays): something of its pose moved beyond the tolerance within the last 0.5 s of real time as watched, or it
        /// has not been watched that long. Reading it keeps the character watched for a second. False for a character without cloth.
        /// </summary>
        public bool Plays(string nodeId) => CharaOf(nodeId)?.Plays() ?? false;

        /// <summary>Seconds of real time the character has stood still (0 while it moves, and for a character without cloth).</summary>
        public double StillFor(string nodeId) => CharaOf(nodeId)?.StillFor() ?? 0;

        /// <summary>Bakes the panel or a drape tool asked by itself (AutoBakeDue; tests).</summary>
        public int AutoBakes { get; private set; }

        /// <summary>
        /// A bake by the UI itself is due for the character: it has a still cloth garment, has stood still for 0.5 s of real time, its field is none or of
        /// another pose (not after a cancel: that is the user's), and none was asked in this still period. True marks the period and counts it; the caller
        /// (the Drape panel shown, or a drape tool running) asks the bake.
        /// </summary>
        public bool AutoBakeDue(string nodeId)
        {
            var c = CharaOf(nodeId);
            if (c == null || c.R == null || c.Buried || c.Suspended || !c.Instances.Exists(i => !i.IsLive && i.Sim != null)) return false;
            string state = c.DrapeField(true).State;
            if (state != "none" && state != "stale") return false;
            if (c.StillFor() < ClothChara.StillSeconds) return false;
            double since = c.StillSince;
            if (since == c.AutoBakedSince) return false;
            c.AutoBakedSince = since;
            AutoBakes++;
            return true;
        }

        /// <summary>The characters that have cloth now (their node ids; a copy).</summary>
        public List<string> ClothCharacters() => charas == null ? new List<string>() : new List<string>(charas.Keys);

        /// <summary>Every character with cloth is watched for a second (a drape tool runs: a press reads the stillness of whatever it hits).</summary>
        public void WatchAll() => watchAllUntil = System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency + ClothChara.WatchSeconds;
    }
}
