// Shot holes (Phase 7.3a): a bullet's segment cast against the shown clothes renderers of every character it crosses; each
// garment crossing gets a small hole in rest space through the character's cloth block (one unrecorded edit a frame for the frame's hits).
//   the settings  RayMs (cloth.shotRayMs), On (studio.shotHoles) and Size (studio.shotHoleSize in units; the option holds millimetres, the app sets
//                 Size = mm x 0.01) are set by the app from its settings and options; without the app they keep their defaults
//   the segment   the bullet's ray (RagdollShots.Fire's origin and direction) up to the shot's end (the reply's target: a wall, the stopping point, or with no
//                 world the free tracer's end); equal to [muzzle, target] whenever the muzzle is the origin (fx.shoot)
//   the garments  every renderer under the eight clothes parts of a built character that draws now (enabled and active), never a mosaic member or a renderer
//                 drawing the body's material; their bounds tested first, the crossed ones nearest the segment's start first
//   the read      one skinned read a renderer a frame (WetTargets' shared read), the stain's ray of the same shot included; every crossing on the segment
//                 counts (entry and exit holes; a garment met twice gets two holes)
//   the budget    a frame's garment rays stop once they used RayMs (the test in progress finishes); the renderers left are tested first in the next frame,
//                 against that frame's read, the segment carried by the rigid motion of the ragdoll part it passed nearest (with no body it stays)
//   the centre    rest space: the look's channel 6 at the hit (ClothLook.RestOf), before the garment has a look the mesh's own rest positions (a cloth
//                 instance's source or torn arrays, else the source mesh), barycentric in double, rounded once
//   the block     the frame's hits of a character go in at the frame's end (LateApply) as ONE unrecorded ClothHolesCommand (the light path, the lead's ruling
//                 after the cost table: no whole-block JSON; S's ClothLooks.Ensure + AddHole on a shallow copy of the block, from "shot", group 0, the shot's
//                 draw as seed, Size as radius); when a renderer holds 64 the nearest two merge first (cloth.holes.merged once a renderer); the runtime's look
//                 follows the narrow change record chara.cloth.looks in the next frame (the look copy, the mark, the coalesced reveal: ClothLook)
//   refused       a garment whose mesh cannot be read gets no hole (cloth.look.unreadable once a renderer); a character in a drape session keeps its hits
//                 until the session ends; without a graphics device (a -nographics batch) no garment is read, since BakeMesh does not pose it there
//                 (cloth.holes.unavailable, info, once per load; the lead's ruling of 19:3x)
// No history entry (as the shot's stain); the holes are saved with the character's cloth block. Numbers come from WetMath.Rng on the world's seed and the
// shot's count, so a fresh world repeats a run.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Wet;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothShotHoles : ISceneRuntimePart, IDisposable
    {
        /// <summary>cloth.shotRayMs (0.2-10, default 1.0): the garment-ray time a frame may spend on shots; the rays beyond it wait for the next frame (10.4).</summary>
        public static float RayMs = 1.0f;

        /// <summary>studio.shotHoles (default on): a shot makes small holes in the clothes it crosses (10.2).</summary>
        public static bool On = true;

        /// <summary>studio.shotHoleSize as a radius in units (default 0.05 = 5 mm; the option holds millimetres 1-20, the app sets mm x 0.01).</summary>
        public static float Size = 0.05f;

        /// <summary>The finding of a shot without a graphics device (info, once per load): it makes no hole in clothes.</summary>
        public const string HolesUnavailable = "cloth.holes.unavailable";

        /// <summary>Crossings of one renderer closer than this along the segment are one (an edge two triangles share, a double-sided copy's back half).</summary>
        public const float SameCrossing = 1e-3f;
        /// <summary>The hole seeds' place in the world's numbers: index SeedStream + shot x 1024 + the renderer's order x 16 + the crossing's.</summary>
        public const long SeedStream = 0x73A00000L;
        /// <summary>Frames kept in <see cref="Frames"/>.</summary>
        public const int FramesKept = 600;
        const int ClothesKinds = 8;

        /// <summary>One frame that ran garment rays.</summary>
        public struct FrameRecord
        {
            public int Frame;
            /// <summary>The garment-ray time of the frame and its longest single test (a read and its triangles), ms.</summary>
            public double Ms, LongestTest;
            /// <summary>The frame's block edits (the blocks copied, the holes added, the unrecorded commands executed), ms.</summary>
            public double EditMs;
            public int Tests, Reads, Carried, Holes;
        }

        /// <summary>One shot that reached the garments: the renderers its bounds test kept, and the most frames one of its tests ran after the shot's frame.</summary>
        public struct ShotRecord
        {
            public int Id, Frame, Candidates, MostLate;
        }

        struct Job
        {
            public string NodeId;
            public SkinnedMeshRenderer Smr;
            public Vector3 From, Dir;
            public float Length, Radius;
            public int Seed, Order, Frame, ShotId;
            public long Shot;
            public RagdollBodyPart Near;
            public Vector3 NearPos;
            public Quaternion NearRot;
        }

        struct Pending
        {
            public string NodeId;
            public SkinnedMeshRenderer Smr;
            public float3 At;
            public float Radius;
            public long Seed;
            public int Frame;
        }

        SceneRuntime rt;
        int frame, frameUnity = -1, recordFrame = int.MinValue;
        double frameMs, frameLongest, frameEditMs;
        int frameTests, frameReads, frameCarried, frameHoles;
        readonly List<Job> carried = new List<Job>();
        readonly List<Pending> pending = new List<Pending>();
        readonly List<WetSurfaceHit> crossings = new List<WetSurfaceHit>();
        readonly List<(float enter, string node, SkinnedMeshRenderer smr)> candidates = new List<(float, string, SkinnedMeshRenderer)>();
        readonly List<SkinnedMeshRenderer> smrs = new List<SkinnedMeshRenderer>();
        readonly Dictionary<Mesh, Vector3[]> restOfMesh = new Dictionary<Mesh, Vector3[]>();
        readonly HashSet<string> reportedRefused = new HashSet<string>(StringComparer.Ordinal);
        readonly Queue<FrameRecord> frames = new Queue<FrameRecord>();
        readonly Dictionary<string, (CharaRealization real, Dictionary<SkinnedMeshRenderer, ClothGarmentKey> keys)> wornKeys =
            new Dictionary<string, (CharaRealization, Dictionary<SkinnedMeshRenderer, ClothGarmentKey>)>(StringComparer.Ordinal);
        readonly List<(string node, ClothGarmentKey key, ClothSmallHole hole)> log = new List<(string, ClothGarmentKey, ClothSmallHole)>();
        readonly Dictionary<int, ShotRecord> shotRecords = new Dictionary<int, ShotRecord>();
        readonly Queue<int> shotOrder = new Queue<int>();
        readonly int[] lateTests = new int[10];
        int shotIds;

        ClothShotHoles() { }

        /// <summary>The shot holes of a runtime, made at the first call.</summary>
        public static ClothShotHoles For(SceneRuntime rt)
        {
            var s = rt.GetPart<ClothShotHoles>();
            if (s != null) return s;
            s = new ClothShotHoles();
            rt.AddPart(s, s.Dispose);
            return s;
        }

        /// <summary>The shot holes of a runtime, or null before the first shot with the option on.</summary>
        public static ClothShotHoles Of(SceneRuntime rt) => rt?.GetPart<ClothShotHoles>();

        // ------------------------------------------------------------ numbers (tests, the panel's line)

        /// <summary>Shots that reached the garments; holes put into the blocks; of them made in a later frame than their shot's.</summary>
        public int Shots { get; private set; }
        public int HolesMade { get; private set; }
        public int HolesLate { get; private set; }
        /// <summary>Garment crossings found; renderer tests run; tests carried to a later frame; hits refused (an unreadable mesh) or dropped (no worn renderer, no node).</summary>
        public int Crossings { get; private set; }
        public int Tests { get; private set; }
        public int CarriedTests { get; private set; }
        /// <summary>The most frames a carried test ran after its shot's frame (1 as meant).</summary>
        public int MostFramesLate { get; private set; }
        public int Refused { get; private set; }
        public int Dropped { get; private set; }
        /// <summary>Block edits made (one a character a frame with hits).</summary>
        public int Edits { get; private set; }
        /// <summary>Shots left alone for want of a graphics device (a -nographics batch: BakeMesh would read the garments unposed).</summary>
        public int NoDevice { get; private set; }
        /// <summary>The garment-ray time of the last shot in its own frame (ms) and the renderers it tested there.</summary>
        public double LastShotMs { get; private set; }
        public int LastShotTests { get; private set; }
        /// <summary>Tests waiting for a later frame now; hits waiting for the frame's end now.</summary>
        public int Waiting => carried.Count;
        public int PendingHoles => pending.Count;
        /// <summary>The last frames that ran garment rays, oldest first (at most <see cref="FramesKept"/>).</summary>
        public IReadOnlyCollection<FrameRecord> Frames => frames;
        /// <summary>The last shots that reached the garments (at most <see cref="FramesKept"/>), in order.</summary>
        public IEnumerable<ShotRecord> ShotsSeen { get { foreach (int id in shotOrder) yield return shotRecords[id]; } }
        /// <summary>Tests by the frames they ran after their shot's frame (0: in it; the last bin holds 9 and more).</summary>
        public IReadOnlyList<int> LateTests => lateTests;

        /// <summary>Tests: keep every hole put into a block, in order (<see cref="Log"/>); off by default.</summary>
        public static bool KeepLog;
        /// <summary>The holes put into the blocks while <see cref="KeepLog"/> was on, in the order of the blocks' edits.</summary>
        public IReadOnlyList<(string node, ClothGarmentKey key, ClothSmallHole hole)> Log => log;

        /// <summary>The counters and the frame records start again (tests).</summary>
        public void ResetNumbers()
        {
            Shots = HolesMade = HolesLate = Crossings = Tests = CarriedTests = MostFramesLate = Refused = Dropped = Edits = LastShotTests = NoDevice = 0;
            LastShotMs = 0;
            frames.Clear();
            recordFrame = int.MinValue;
            frameMs = frameLongest = frameEditMs = 0;
            frameTests = frameReads = frameCarried = frameHoles = 0;
            log.Clear();
            shotRecords.Clear();
            shotOrder.Clear();
            Array.Clear(lateTests, 0, lateTests.Length);
            WetTargets.ResetReadCounts();
        }

        // ------------------------------------------------------------ the frame

        /// <summary>The key of this frame for the shared read: the runtime's frames (a LateApply ends one).</summary>
        int Key => frame;

        void FrameNow()
        {
            int u = Time.frameCount;
            if (recordFrame == frame && frameUnity == u) return;
            Record();
            recordFrame = frame;
            frameUnity = u;
            frameMs = frameLongest = frameEditMs = 0;
            frameTests = frameReads = frameCarried = frameHoles = 0;
        }

        void Record()
        {
            if (recordFrame == int.MinValue || (frameTests == 0 && frameHoles == 0)) return;
            frames.Enqueue(new FrameRecord { Frame = recordFrame, Ms = frameMs, LongestTest = frameLongest, EditMs = frameEditMs, Tests = frameTests, Reads = frameReads, Carried = frameCarried, Holes = frameHoles });
            while (frames.Count > FramesKept) frames.Dequeue();
        }

        /// <summary>(RagdollShots.Fire) The shot's reads are shared from here (the stain's ray too) until it ends.</summary>
        public void Share(bool on)
        {
            if (on) WetTargets.Share(Key);
            else WetTargets.Unshare();
        }

        // ------------------------------------------------------------ a shot

        /// <summary>
        /// The clothes on a bullet's way: the segment from <paramref name="from"/> along <paramref name="dir"/> for <paramref name="length"/>; <paramref name="seed"/> and
        /// <paramref name="shot"/> are the world's seed and the shot's count (the holes' seeds). Tests within this frame's budget run now, the rest in the next frame.
        /// </summary>
        public void Shoot(Vector3 from, Vector3 dir, float length, int seed, long shot)
        {
            if (rt == null || !(length > 0f) || float.IsInfinity(length)) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                // BakeMesh poses a garment only with a device: no ray, no hole, said once per load (7.2's form for the coverage mask)
                NoDevice++;
                rt.ReportOnce(FindingSeverity.Info, HolesUnavailable, null, "no graphics device: shots make no holes in clothes");
                return;
            }
            dir = dir.normalized;
            FrameNow();
            RunCarried();
            Shots++;
            int id = ++shotIds;
            double before = frameMs;
            int testsBefore = frameTests;
            Gather(from, dir, length);
            shotRecords[id] = new ShotRecord { Id = id, Frame = frame, Candidates = candidates.Count };
            shotOrder.Enqueue(id);
            while (shotOrder.Count > FramesKept) shotRecords.Remove(shotOrder.Dequeue());
            for (int i = 0; i < candidates.Count; i++)
            {
                var (_, node, smr) = candidates[i];
                var job = new Job { NodeId = node, Smr = smr, From = from, Dir = dir, Length = length, Radius = Size, Seed = seed, Shot = shot, Order = i, Frame = frame, ShotId = id };
                if (frameMs >= RayMs) Carry(job);
                else Test(job);
            }
            LastShotMs = frameMs - before;
            LastShotTests = frameTests - testsBefore;
        }

        // the shown clothes renderers whose bounds the segment crosses, nearest its start first
        void Gather(Vector3 from, Vector3 dir, float length)
        {
            candidates.Clear();
            var ray = new Ray(from, dir);
            foreach (var c in rt.Charas())
            {
                if (c == null || c.State != RealizationState.Built || c.InGraveyard) continue;
                var ctx = c.Context;
                if (ctx?.Clothes == null) continue;
                for (int k = 0; k < ClothesKinds && k < ctx.Clothes.Length; k++)
                {
                    var go = ctx.Clothes[k];
                    if (!go || !go.activeInHierarchy) continue;
                    smrs.Clear();
                    go.GetComponentsInChildren(false, smrs);
                    foreach (var s in smrs)
                    {
                        if (!s || !s.enabled || !s.sharedMesh || HolderBetween(s.transform, go.transform)) continue;
                        if (HS2Next.Chara.Mosaic.MosaicSet.IsMember(s) || ctx.DrawsBodyMaterials(s)) continue;
                        if (!s.bounds.IntersectRay(ray, out float enter) || enter > length) continue;
                        candidates.Add((Mathf.Max(0f, enter), c.NodeId, s));
                    }
                }
            }
            candidates.Sort((a, b) =>
            {
                int x = a.enter.CompareTo(b.enter);
                if (x != 0) return x;
                x = string.CompareOrdinal(a.node, b.node);
                return x != 0 ? x : string.CompareOrdinal(a.smr.name, b.smr.name);
            });
        }

        static bool HolderBetween(Transform t, Transform top)
        {
            for (var x = t; x && x != top; x = x.parent) if (SceneNodeHolder.IsHolder(x)) return true;
            return false;
        }

        // a test left for a later frame: the ragdoll part the segment passes nearest, and where it is now
        void Carry(Job job)
        {
            var body = rt.GetPart<RagdollPart>()?.World?.BodyOf(job.NodeId);
            if (body != null)
            {
                float best = float.PositiveInfinity;
                foreach (var p in body.Parts)
                {
                    if (p == null || !p.Rb) continue;
                    float d = SegmentDistance(p.Rb.worldCenterOfMass, job.From, job.Dir, job.Length);
                    if (d < best) { best = d; job.Near = p; }
                }
                if (job.Near != null) { job.NearPos = job.Near.Rb.position; job.NearRot = job.Near.Rb.rotation; }
            }
            carried.Add(job);
            frameCarried++;
            CarriedTests++;
        }

        static float SegmentDistance(Vector3 p, Vector3 from, Vector3 dir, float length)
        {
            float t = Mathf.Clamp(Vector3.Dot(p - from, dir), 0f, length);
            return (p - (from + dir * t)).magnitude;
        }

        // the tests carried from earlier frames, first in this frame and within its budget, the segment moved with its part
        void RunCarried()
        {
            if (carried.Count == 0) return;
            int n = 0;
            for (int i = 0; i < carried.Count; i++)
            {
                var job = carried[i];
                if (job.Frame >= frame || frameMs >= RayMs) { carried[n++] = job; continue; }
                if (job.Near != null && job.Near.Rb)
                {
                    var q = job.Near.Rb.rotation * Quaternion.Inverse(job.NearRot);
                    job.From = job.Near.Rb.position + q * (job.From - job.NearPos);
                    job.Dir = (q * job.Dir).normalized;
                    job.NearPos = job.Near.Rb.position;
                    job.NearRot = job.Near.Rb.rotation;
                }
                MostFramesLate = Math.Max(MostFramesLate, frame - job.Frame);
                Test(job);
            }
            carried.RemoveRange(n, carried.Count - n);
        }

        // one renderer against the segment: its crossings to rest space, kept for the frame's end
        void Test(Job job)
        {
            var smr = job.Smr;
            if (!smr) return;
            int late = frame - job.Frame;
            lateTests[Math.Min(late, lateTests.Length - 1)]++;
            if (shotRecords.TryGetValue(job.ShotId, out var sr) && late > sr.MostLate) { sr.MostLate = late; shotRecords[job.ShotId] = sr; }
            crossings.Clear();
            WetTargets.Share(Key);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool ok;
            WetSurfaceRead read;
            long readsBefore = WetTargets.SharedReads;
            try { ok = WetTargets.Crossings(smr, job.From, job.Dir, job.Length, SameCrossing, crossings, out read); }
            finally { WetTargets.Unshare(); }
            double ms = sw.Elapsed.TotalMilliseconds;
            frameMs += ms;
            if (ms > frameLongest) frameLongest = ms;
            frameTests++;
            frameReads += (int)(WetTargets.SharedReads - readsBefore);
            Tests++;
            if (!ok)
            {
                var src = Part?.SourceOf(smr) ?? smr.sharedMesh;
                if (src && !src.isReadable) Refuse(job.NodeId, smr);
                return;
            }
            for (int i = 0; i < crossings.Count; i++)
            {
                var hit = crossings[i];
                if (!RestCentre(job.NodeId, smr, read, hit, out float3 at, out bool unreadable))
                {
                    if (unreadable) Refuse(job.NodeId, smr);
                    else Dropped++;
                    continue;
                }
                Crossings++;
                long index = SeedStream + job.Shot * 1024L + Math.Min(job.Order, 63) * 16L + Math.Min(i, 15);
                long seed = 1 + (long)(WetMath.Rng(job.Seed, index) * 2147483646.0);
                pending.Add(new Pending { NodeId = job.NodeId, Smr = smr, At = at, Radius = job.Radius, Seed = seed, Frame = job.Frame });
            }
        }

        void Refuse(string node, SkinnedMeshRenderer smr)
        {
            Refused++;
            if (!reportedRefused.Add(node + "|" + smr.name)) return;
            rt.Report(FindingSeverity.Warning, ClothFindings.LookUnreadable, node, smr.name + ": its mesh cannot be read; no small holes or frayed hems (a shot's hole is refused)");
        }

        ClothPart Part => rt?.GetPart<ClothPart>();

        // the hit's point in rest space: the look's channel 6, else the mesh's own rest positions at the hit triangle's corners
        bool RestCentre(string node, SkinnedMeshRenderer smr, WetSurfaceRead read, WetSurfaceHit hit, out float3 at, out bool unreadable)
        {
            at = default;
            unreadable = false;
            var part = Part;
            var c = part?.CharaState(node);
            var look = c?.Look;
            var row = look?.RowOf(smr);
            if (row != null && row.Stream != null && row.Written != null && row.Written == hit.Mesh && look.RestOf(row, hit.Triangle, hit.Bary, out at)) return true;
            var tris = read.Triangles;
            int t = hit.Triangle;
            if (tris == null || t < 0 || 3 * t + 2 >= tris.Length) return false;
            var inst = c?.Instances.Find(x => x.Smr == smr);
            double x0 = 0, y0 = 0, z0 = 0;
            if (inst != null && inst.Torn != null)
            {
                // a torn copy's vertices are the torn arrays' (channel 6's xyz, QM1)
                var torn = inst.Torn;
                int m = torn.VertexCount;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[3 * t + k];
                    if (v >= m) v -= m;
                    if (v < 0 || v >= m) return false;
                    double b = hit.Bary[k];
                    x0 += b * torn.Position(v, 0); y0 += b * torn.Position(v, 1); z0 += b * torn.Position(v, 2);
                }
            }
            else
            {
                // an untorn instance's copy is its source vertex for vertex (both halves when double-sided); a garment that is not cloth draws its source or a look copy of it
                var src = inst != null ? inst.Source : part?.SourceOf(smr) ?? hit.Mesh;
                if (!src || !src.isReadable) { unreadable = true; return false; }
                if (!restOfMesh.TryGetValue(src, out var pos)) restOfMesh[src] = pos = src.vertices;
                int m = pos.Length;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[3 * t + k];
                    if (v >= m) v -= m;
                    if (v < 0 || v >= m) return false;
                    double b = hit.Bary[k];
                    x0 += b * pos[v].x; y0 += b * pos[v].y; z0 += b * pos[v].z;
                }
            }
            at = new float3((float)x0, (float)y0, (float)z0);
            return true;
        }

        // ------------------------------------------------------------ the frame's end: the blocks

        void Commit()
        {
            if (pending.Count == 0) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { CommitNow(); }
            finally { frameEditMs += sw.Elapsed.TotalMilliseconds; }
        }

        void CommitNow()
        {
            var part = Part;
            var nodes = new List<string>();
            foreach (var p in pending) if (!nodes.Contains(p.NodeId)) nodes.Add(p.NodeId);
            var kept = new List<Pending>();
            foreach (var node in nodes)
            {
                var c = part?.CharaState(node);
                if (c?.Session != null) { foreach (var p in pending) if (p.NodeId == node) kept.Add(p); continue; }
                var st = rt.Model.Find(node)?.State as CharaNodeState;
                var real = rt.FindChara(node);
                if (st == null || real == null || real.State != RealizationState.Built || part == null) { foreach (var p in pending) if (p.NodeId == node) Dropped++; continue; }
                var keys = KeysOf(part, node, real);
                var list = new List<(ClothGarmentKey key, ClothSmallHole hole)>();
                int late = 0;
                foreach (var p in pending)
                {
                    if (p.NodeId != node) continue;
                    if (!p.Smr || !keys.TryGetValue(p.Smr, out var key)) { Dropped++; continue; }
                    list.Add((key, ClothSmallHole.Of(p.At.x, p.At.y, p.At.z, p.Radius, p.Seed, ClothSmallHole.FromShot)));
                    if (p.Frame != frame) late++;
                }
                if (list.Count == 0) continue;
                var cmd = new ClothHolesCommand(node, list);
                var res = rt.Session.Commands.Execute(cmd, ExecuteOptions.NotRecorded);
                if (res.Status != CommandStatus.Ok && res.Status != CommandStatus.NoOp)
                {
                    Dropped += list.Count;
                    if (reportedRefused.Add(node + "|edit|" + res.Code)) rt.Report(FindingSeverity.Warning, CodeOf(res.Message), node, "a shot's holes were not kept: " + res.Code + ": " + res.Message);
                    continue;
                }
                foreach (var key in cmd.Merged) part.ReportHolesMerged(node, key);
                if (KeepLog) foreach (var (key, hole) in list) log.Add((node, key, hole.Clone()));
                int made = cmd.Added;
                Edits++;
                HolesMade += made;
                HolesLate += late;
                frameHoles += made;
            }
            pending.Clear();
            pending.AddRange(kept);
        }

        /// <summary>The worn garments' keys of a character by renderer, kept between commits until the character is built again or a renderer is unknown.</summary>
        Dictionary<SkinnedMeshRenderer, ClothGarmentKey> KeysOf(ClothPart part, string node, CharaRealization real)
        {
            if (wornKeys.TryGetValue(node, out var held) && ReferenceEquals(held.real, real) && pending.TrueForAll(p => p.NodeId != node || (p.Smr && held.keys.ContainsKey(p.Smr))))
                return held.keys;
            var keys = new Dictionary<SkinnedMeshRenderer, ClothGarmentKey>();
            foreach (var wp in part.WornOf(real))
                foreach (var w in wp.Renderers)
                {
                    var s = part.RendererOf(w);
                    if (s && !keys.ContainsKey(s)) keys[s] = w.Key;
                }
            wornKeys[node] = (real, keys);
            return keys;
        }

        static string CodeOf(string why) => why != null && why.Contains(ClothFindings.Limit) ? ClothFindings.Limit : ClothFindings.BadPart;

        // ------------------------------------------------------------ the part

        public void Attach(SceneRuntime r) => rt = r;
        public void OnChanged(SceneChangeBatch b) { }
        public void Apply() { }
        public void OnLoadedRealized() { }

        /// <summary>The frame's end: the tests carried from earlier frames (when no shot of this frame ran them), then the frame's hits into the blocks.</summary>
        public void LateApply()
        {
            if (carried.Count == 0 && pending.Count == 0)
            {
                // a frame whose shots ran tests but kept no crossing is recorded at its own end too
                if (recordFrame != int.MinValue) { Record(); recordFrame = int.MinValue; restOfMesh.Clear(); }
                frame++;
                return;
            }
            FrameNow();
            RunCarried();
            Commit();
            Record();
            recordFrame = int.MinValue;
            restOfMesh.Clear();
            frame++;
        }

        /// <summary>The scene was cleared: waiting tests and hits go, the findings may be written again.</summary>
        public void Clear()
        {
            carried.Clear();
            pending.Clear();
            restOfMesh.Clear();
            wornKeys.Clear();
            reportedRefused.Clear();
            WetTargets.ClearShared();
        }

        public void Dispose() => Clear();
    }
}
