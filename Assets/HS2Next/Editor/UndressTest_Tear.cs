// UndressTest: tearing, cutting, holes and pieces (spec 8; R's stage 2, seam 4b). Fixtures first (the clip and the hole on plain arrays), then the
// targets' garments through ClothPart's sessions (the commands' path), each group from a new host.
//   OM6   the sheet clip on a quad grid: a vertex on each crossed edge shared by its triangles, UVs interpolated, the same crossings as 6.8's plane
//   OM6S  a cut line ending on a UV seam (a grid with a duplicated column): the end counted, not opened, the neighbour across the seam split by its own vertex
//   OM10  the hole on a grid: the triangles inside gone, the circle's vertices on the radius, the seed recorded
//   OT1   tearable false: a drag gives the same bits with the tear values set as without them
//   OT2   tearable, the default limit 3 (08:01): a 1-unit pull of the top tears, a 0.5-unit pull of either target does not (S0-3's drags); OT3 the torn arrays after it
//   OT4   at most 8 splits a step; the same drag twice gives the same drape and log
//   OT5   cloth.tear across the top's front; OT6 cloth.cut across the bottom's front; OT7 a hole on the top's back; OT8 a closed cut around a sleeve: a piece
//   OT9   mending (the lead's terms: a block edit that moves nothing, one entry, undo gives the torn state back); OT11 torn + double-sided; OT13 a torn garment's flaps refused; OT14 (report) tearable drags of 1 and 3 units
//   OT2R  (report) the largest stretch ratio per step of S0-3's pulls of 0.5, 0.75 and 1.0 on both targets, and the splits at the default limit 3 (the lead's 06:45 (7), 08:01)
//   OT15  a cut, a stroke or a hole that touches nothing makes nothing (the lead's 06:45 (4))
//   (R2b: the brush and the cut are one clip along their polyline, 0.05 to each side of the touched surface; the hole a cylinder of that depth; the fixtures of
//   OT6, OT8, OT9 and OT7's measure as the lead ruled at 07:1x)
//   (R2d: the stroke and the line are cut by the walk of the lead's rulings 09:00 and 09:14; OT5 / OT6's terms 09:00 (4) with the path check (c) on the mesh;
//   OT8's planar ring 09:00 (5))
//   (R2e: OT8 is an octagon of radius 0.5 on BR-Chan's top's back (the lead's 13:0x, 13:3x); the marched section of the 10:19 plane round HERO107's arm and trunk
//   is cut and printed, not judged)
//   OS3   a torn drape saved and loaded: the same vertices, triangles and offsets; a log that does not replay: cloth.tearMismatch, the n offsets
//   OU1 / OU2 / OU5  one entry per operation, undo and redo; none for a cancel; the entry counts the tear's sections
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Cut;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    // ------------------------------------------------------------ fixtures

    /// <summary>A grid of nx x nz vertices (spacing d) in the xz plane: normals up, tangents +x, UV0 (i, k) / (n - 1), one submesh.</summary>
    static ClothMeshArrays TearGrid(int nx, int nz, float d)
    {
        int n = nx * nz;
        var a = new ClothMeshArrays { VertexCount = n, Positions = new float[3 * n], Normals = new float[3 * n], Tangents = new float[4 * n] };
        a.UvDims[0] = 2;
        a.Uvs[0] = new float[2 * n];
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++)
            {
                int v = k * nx + i;
                a.Positions[3 * v] = i * d; a.Positions[3 * v + 2] = k * d;
                a.Normals[3 * v + 1] = 1f;
                a.Tangents[4 * v] = 1f; a.Tangents[4 * v + 3] = 1f;
                a.Uvs[0][2 * v] = i / (float)(nx - 1); a.Uvs[0][2 * v + 1] = k / (float)(nz - 1);
            }
        var idx = new List<int>();
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int p = k * nx + i, q = p + 1, r = p + nx, s = r + 1;
                idx.AddRange(new[] { p, r, q, q, r, s });
            }
        a.SubMeshes.Add(idx.ToArray());
        return a;
    }

    static ClothTearWork WorkOn(ClothTornMesh t)
    {
        int m = t.VertexCount;
        var r2p = new NativeArray<int>(m, Allocator.Temp);
        var x = new NativeArray<float3>(m, Allocator.Temp);
        try
        {
            for (int v = 0; v < m; v++) { r2p[v] = v; x[v] = new float3(t.Position(v, 0), t.Position(v, 1), t.Position(v, 2)); }
            return new ClothTearWork(t, null, r2p, x);
        }
        finally { r2p.Dispose(); x.Dispose(); }
    }

    /// <summary>
    /// <see cref="TearGrid"/> with a UV seam at column <paramref name="seam"/>: a duplicate of each of its vertices (same position, normal and tangent, u + 1)
    /// appended in row order, every triangle of a cell at or right of the column re-pointed to the duplicates. <paramref name="r2p"/>: the originals their own
    /// particle, a duplicate its original's.
    /// </summary>
    static ClothMeshArrays SeamGrid(int nx, int nz, float d, int seam, out int[] r2p)
    {
        var g = TearGrid(nx, nz, d);
        int n = g.VertexCount, m = n + nz;
        var a = new ClothMeshArrays { VertexCount = m, Positions = new float[3 * m], Normals = new float[3 * m], Tangents = new float[4 * m] };
        a.UvDims[0] = 2;
        a.Uvs[0] = new float[2 * m];
        Array.Copy(g.Positions, a.Positions, 3 * n);
        Array.Copy(g.Normals, a.Normals, 3 * n);
        Array.Copy(g.Tangents, a.Tangents, 4 * n);
        Array.Copy(g.Uvs[0], a.Uvs[0], 2 * n);
        r2p = new int[m];
        for (int v = 0; v < n; v++) r2p[v] = v;
        for (int k = 0; k < nz; k++)
        {
            int o = k * nx + seam, v = n + k;
            r2p[v] = o;
            for (int c = 0; c < 3; c++) { a.Positions[3 * v + c] = g.Positions[3 * o + c]; a.Normals[3 * v + c] = g.Normals[3 * o + c]; }
            for (int c = 0; c < 4; c++) a.Tangents[4 * v + c] = g.Tangents[4 * o + c];
            a.Uvs[0][2 * v] = g.Uvs[0][2 * o] + 1f;
            a.Uvs[0][2 * v + 1] = g.Uvs[0][2 * o + 1];
        }
        var idx = new List<int>();
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int p = k * nx + i, q = p + 1, r = p + nx, s = r + 1;
                int Dup(int v) => i >= seam && v % nx == seam ? n + v / nx : v;
                idx.AddRange(new[] { Dup(p), Dup(r), Dup(q), Dup(q), Dup(r), Dup(s) });
            }
        a.SubMeshes.Add(idx.ToArray());
        return a;
    }

    /// <summary>A work on <paramref name="t"/> with the render-to-particle map <paramref name="r2p"/>; a particle's position its first vertex's.</summary>
    static ClothTearWork WorkOn(ClothTornMesh t, int[] r2p)
    {
        int m = t.VertexCount, np = r2p.Max() + 1;
        var map = new NativeArray<int>(m, Allocator.Temp);
        var x = new NativeArray<float3>(np, Allocator.Temp);
        try
        {
            var set = new bool[np];
            for (int v = 0; v < m; v++)
            {
                map[v] = r2p[v];
                if (set[r2p[v]]) continue;
                set[r2p[v]] = true;
                x[r2p[v]] = new float3(t.Position(v, 0), t.Position(v, 1), t.Position(v, 2));
            }
            return new ClothTearWork(t, null, map, x);
        }
        finally { map.Dispose(); x.Dispose(); }
    }

    static float3 TP(ClothTornMesh t, int v) => new float3(t.Position(v, 0), t.Position(v, 1), t.Position(v, 2));

    // ------------------------------------------------------------ the targets

    /// <summary>A new host with a target still (physics and look off, the idle row at 0), one garment made cloth (still) and the field baked.</summary>
    static (Host h, string k, ClothGarmentKey key) TearTarget(bool hero, string part, string renderer, bool panel)
    {
        var h = NewHost();
        try
        {
            string k = hero ? Hero(h, physics: false) : BrChan(h, physics: false);
            Idle(h, k);
            // the lead's rule of 05:47: the fixture's plain use at the origin, or the panel's «Make cloth» (inner flaps removed: strays) with the root at (0, 10, 0)
            var key = panel ? PanelCloth(h, k, part, renderer) : Use(h, k, part, ClothPartEntry.ModeStill, renderer);
            if (key == null || (!panel && BakeField(h, k) == null)) return (h, k, default);
            return (h, k, key.Value);
        }
        catch
        {
            // the caller never gets the host when the setup throws: dispose it here
            h.Dispose();
            throw;
        }
    }

    /// <summary>The group's variant (appended to its check names) and a check with it.</summary>
    static string variantTag = "";
    static bool CheckV(string name, bool ok, string detail = "") => Check(name + variantTag, ok, detail);

    /// <summary>Per particle: in a kept (drawn) triangle (the lead's rule of 05:47: extents over these; strays apart).</summary>
    static bool[] KeptParticles(Host h, string k, ClothGarmentKey key)
    {
        var g = Inst(h, k, key).Sim.Graph;
        var r = new bool[g.ParticleCount];
        for (int i = 0; i < r.Length; i++) r[i] = (g.BuildFlags[i] & ClothFlags.Stray) == 0;
        return r;
    }

    static void TearValues(Host h, string k, ClothGarmentKey key, object values) =>
        Edit(h, k, b => ClothEdits.SetValues(b.Find(key), JObject.FromObject(values), out _));

    /// <summary>A session run to its end (by real time), applied; one entry with <paramref name="label"/> unless not recorded.</summary>
    static DrapeRun TearRun(Host h, string k, ClothGarmentKey key, DrapeBegin b, string label, bool record = true)
    {
        var o = record ? ExecuteOptions.From(CommandSource.User) : ExecuteOptions.NotRecorded;
        o.Label = label;
        var run = h.Part.BeginSession(k, key, b, o);
        h.Until(() => run.Done, 180);
        h.Rt.ApplyNow();
        h.Frames(2);
        return run;
    }

    /// <summary>The character's forward and right axes (its root).</summary>
    static (Vector3 fwd, Vector3 right) Axes(Host h, string k)
    {
        var t = h.Rt.FindChara(k).Root.transform;
        return (t.forward, t.right);
    }

    /// <summary>S0-3's drag (Step 0's script, by method): the particle nearest the garment's centroid + 1.5 x the forward direction (the top: at the centroid's
    /// height, pulled forward; the bottom: at its lowest point's height, pulled down) moved <paramref name="dist"/> in 16 points x 4 steps, radius 0.4, strength 0.8, no relax.</summary>
    static DrapeBegin S03Drag(Host h, string k, ClothGarmentKey key, bool top, float dist, out int centre)
    {
        var x = Here(h, k, key);
        var kept = KeptParticles(h, k, key);
        var (fwd, _) = Axes(h, k);
        var f = new Vector3(fwd.x, 0f, fwd.z).normalized;
        var c = Vector3.zero;
        float ymin = float.PositiveInfinity;
        int nk = 0;
        for (int i = 0; i < x.Length; i++) { if (!kept[i]) continue; c += x[i]; ymin = Math.Min(ymin, x[i].y); nk++; }
        c /= Math.Max(1, nk);
        var q = c + 1.5f * f;
        if (!top) q.y = ymin;
        centre = 0;
        float bd = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++) { if (!kept[i]) continue; float d = Vector3.Distance(x[i], q); if (d < bd) { bd = d; centre = i; } }
        var dir = top ? f : Vector3.down;
        var pts = new List<Vector3>();
        for (int i = 1; i <= 16; i++) pts.Add(x[centre] + dir * (dist * i / 16f));
        return new DrapeBegin { Mode = DrapeModes.Drag, Centre = centre, At = x[centre], Points = pts, StepsPer = 4, Radius = 0.4f, Strength = 0.8f, Relax = false };
    }

    /// <summary>The world positions of an instance's render vertices now (each its particle's).</summary>
    static Vector3[] RenderHere(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        var x = Here(h, k, key);
        var rp = inst.Sim.Graph.RenderToParticle;
        var r = new Vector3[rp.Length];
        for (int v = 0; v < rp.Length; v++) r[v] = x[rp[v]];
        return r;
    }

    /// <summary>The widest opening of the split pairs (an added split vertex and its parent, world now); their count.</summary>
    static (float max, float median, int pairs) SidesApart(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        if (inst?.Torn == null) return (0f, 0f, 0);
        var w = RenderHere(h, k, key);
        var d = new List<float>();
        for (int v = inst.SourceVertexCount; v < inst.Torn.VertexCount && v < w.Length; v++)
        {
            var pv = inst.Torn.ParentsOf(v);
            if (!pv.IsSplit) continue;
            d.Add(Vector3.Distance(w[v], w[pv.A]));
        }
        if (d.Count == 0) return (0f, 0f, 0);
        d.Sort();
        return (d[d.Count - 1], d[d.Count / 2], d.Count);
    }

    static ClothDrape DrapeOf(Host h, string k, ClothGarmentKey key)
    {
        var e = BlockOf(h, k).Find(key);
        var b = e?.Drape != null ? h.Rt.Model.File.Res.Get(e.Drape) : null;
        return b != null && ClothBlobs.TryReadDrape(b, out var d, out _) ? d : null;
    }

    /// <summary>Before a tear (the lead's 07:36 (5) terms): the islands per particle, the particle count, the boundary loops per island.</summary>
    sealed class TearPre
    {
        // R2C_TERMS
        public int[] Island;
        public int P0;
        public float3[] X;
        public int3[] Tris;
        public readonly Dictionary<int, int> LoopsPer = new Dictionary<int, int>();
    }

    static TearPre PreOf(Host h, string k, ClothGarmentKey key)
    {
        var g = Inst(h, k, key).Sim.Graph;
        var pre = new TearPre { Island = g.Island.ToArray(), P0 = g.ParticleCount, X = Inst(h, k, key).Sim.State.X.ToArray(), Tris = g.Triangles.ToArray() };
        foreach (var lp in ClothOpenings.Loops(g).Loops) { int isl = pre.Island[lp.Particles[0]]; pre.LoopsPer[isl] = pre.LoopsPer.TryGetValue(isl, out int c) ? c + 1 : 1; }
        return pre;
    }

    /// <summary>A torn graph's particle's island before the tear (its root's untorn particle's).</summary>
    static int SrcIsland(ClothInstance inst, TearPre pre, int p)
    {
        if (p < pre.P0) return pre.Island[p];
        int v = inst.Torn.RootOf(inst.Sim.Graph.ParticleVertex[p]);
        var src = inst.SourceGraph;
        int sp = v < src.Weld.Length ? src.Weld[v] : -1;
        return sp >= 0 && sp < pre.Island.Length ? pre.Island[sp] : -1;
    }

    /// <summary>Every edge vertex lies on every triangle of its source edge (or that triangle's pieces) before the split: (edge vertices, shared).
    /// (e) with the lead's ruling 08:2x: the edge's DRAWN source triangles (a triangle the definition removed, a flap «Make cloth» took away, is not a
    /// triangle of the garment as drawn); <paramref name="removedNeighbour"/>: the edge vertices whose edge had a removed source triangle.</summary>
    static (int edgeVerts, int shared) SharedVertices(ClothInstance inst, out int removedNeighbour)
    {
        removedNeighbour = 0;
        var torn = inst.Torn;
        if (torn == null) return (0, 0);
        var src = inst.SourceArrays;
        var rem = inst.RemovedSource;
        var edgeTris = new Dictionary<(int, int), HashSet<int>>();
        var edgeRemoved = new HashSet<(int, int)>();
        int t0 = 0;
        foreach (var sm in src.SubMeshes)
        {
            for (int j = 0; j + 2 < sm.Length; j += 3)
                for (int e = 0; e < 3; e++)
                {
                    int u = sm[j + e], v = sm[j + (e + 1) % 3];
                    var kk = (Math.Min(u, v), Math.Max(u, v));
                    int tid = t0 + j / 3;
                    if (rem != null && tid < rem.Length && rem[tid]) { edgeRemoved.Add(kk); continue; }
                    if (!edgeTris.TryGetValue(kk, out var set)) edgeTris[kk] = set = new HashSet<int>();
                    set.Add(tid);
                }
            t0 += sm.Length / 3;
        }
        int edgeVerts = 0, shared = 0;
        var copyOf = new Dictionary<int, int>();
        for (int v = inst.SourceVertexCount; v < torn.VertexCount; v++) { var pv = torn.ParentsOf(v); if (pv.IsSplit) copyOf[pv.A] = v; }
        for (int v = inst.SourceVertexCount; v < torn.VertexCount; v++)
        {
            var pv = torn.ParentsOf(v);
            if (pv.IsSplit || pv.A >= inst.SourceVertexCount || pv.B >= inst.SourceVertexCount) continue;
            edgeVerts++;
            if (edgeRemoved.Contains((Math.Min(pv.A, pv.B), Math.Max(pv.A, pv.B)))) removedNeighbour++;
            copyOf.TryGetValue(v, out int cv);
            var parents = new HashSet<int>();
            for (int id = 0; id < torn.TriangleTotal; id++)
            {
                if (!torn.IsAlive(id)) continue;
                for (int q = 0; q < 3; q++) { int cc = torn.Corner(id, q); if (cc == v || (cv > 0 && cc == cv)) { parents.Add(torn.ParentOf(id)); break; } }
            }
            if (edgeTris.TryGetValue((Math.Min(pv.A, pv.B), Math.Max(pv.A, pv.B)), out var want) && want.IsSubsetOf(parents)) shared++;
        }
        return (edgeVerts, shared);
    }

    /// <summary>
    /// OT5 / OT6's terms (the lead's ruling 10:19 (3); it replaces 09:00 (4)): (a) one operation; on the main touched island (the touched island with the most
    /// walked triangles): (b1) no LATERAL stop (10:31: a stop for want of a value is END, DEPTH or LATERAL; END, DEPTH, boundary and removed stops printed);
    /// (b2) every sample more than 1.5 mean edges from both ends on it (a closed line: every sample; fewer than 3: all of the line's samples on it) has its
    /// triangle or one sharing a corner with it walked; (b3) the walked set reaches no farther than 2 mean edges past either end; (c) cut through, on the mesh:
    /// in that walked triangle a corner with a positive value and one with a negative value, joined by an edge before the cut, are joined by no path of 3 mesh
    /// edges or fewer after it; (d) an open line cuts off no piece of it holding more than 1 % of its particles (other islands' pieces and slivers printed);
    /// (e) the sides >= 0.03 apart at the median, every new vertex shared by the drawn triangles of its edge before the split. The components against the faces
    /// under the line's middle are printed only; the components with their stops are printed.
    /// </summary>
    static void TearReport(Host h, string k, ClothGarmentKey key, string id, float givenLen, TearPre pre, DrapeSessionResult s)
    {
        var inst = Inst(h, k, key);
        var g = inst.Sim.Graph;
        var x = Here(h, k, key);
        var line = ClothTearLast.Line.ToList();
        var touched = ClothTearLast.Touched.ToList();
        float me = ClothTearLast.MeanEdge;
        float total = ClothTearLast.Total;
        bool closed = ClothTearLast.Closed;
        var along = ClothTearLast.Along.ToList();
        var side = ClothTearLast.Side.ToList();
        var comps = ClothTearLast.Components.ToList();
        float Along(Vector3 p)
        {
            float3 q = p;
            float bd = float.PositiveInfinity, ba = 0f;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                float3 a = line[i], ab = line[i + 1] - a;
                float l2 = math.lengthsq(ab), t = l2 > 0f ? math.saturate(math.dot(q - a, ab) / l2) : 0f;
                float d = math.distance(q, a + ab * t);
                if (d < bd) { bd = d; ba = (i < along.Count ? along[i] : 0f) + t * math.sqrt(l2); }
            }
            return ba;
        }
        // the loops per island (printed, not judged)
        var after = new Dictionary<int, int>();
        var cover = new Dictionary<int, (float lo, float hi, int loops)>();
        if (inst.Torn != null)
            foreach (var lp in ClothOpenings.Loops(g).Loops)
            {
                int isl = SrcIsland(inst, pre, lp.Particles[0]);
                after[isl] = after.TryGetValue(isl, out int c) ? c + 1 : 1;
                if (!lp.Particles.Any(p => p >= pre.P0)) continue;
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                foreach (int p in lp.Particles) { float a = Along(x[p]); lo = Math.Min(lo, a); hi = Math.Max(hi, a); }
                cover.TryGetValue(isl, out var cv);
                cover[isl] = cv.loops == 0 ? (lo, hi, 1) : (Math.Min(cv.lo, lo), Math.Max(cv.hi, hi), cv.loops + 1);
            }
        var islands = new SortedSet<int>(after.Keys.Concat(pre.LoopsPer.Keys).Concat(touched));
        var perIsland = new List<string>();
        foreach (int isl in islands)
        {
            pre.LoopsPer.TryGetValue(isl, out int b); after.TryGetValue(isl, out int a);
            if (a == b && !cover.ContainsKey(isl)) continue;
            perIsland.Add($"{isl}{(touched.Contains(isl) ? "*" : "")}: {b} -> {a}" + (cover.TryGetValue(isl, out var cv) ? $" ({cv.loops} with new particles, along {F(cv.lo, 3)}-{F(cv.hi, 3)})" : ""));
        }
        var pieceText = new List<string>();
        foreach (var set in inst.PieceSets) pieceText.Add(set.Length + " particles on " + string.Join(",", new SortedSet<int>(set.Select(p => SrcIsland(inst, pre, p)))));
        var sides = SidesApart(h, k, key);
        var (edgeVerts, shared) = SharedVertices(inst, out int remNb);
        // the main touched island (09:00 (4)): the touched island with the most walked triangles
        int main = -1, mainWalk = -1;
        foreach (int t in touched) { int wc = ClothTearLast.WalkedPerIsland.TryGetValue(t, out int c0) ? c0 : 0; if (wc > mainWalk) { mainWalk = wc; main = t; } }
        // its faces under the line's middle: its triangles before the cut that the depth axis there crosses, from TearDepth outward in to the reach (07:36)
        var depths = new List<float>();
        if (main >= 0 && pre.X != null)
        {
            float3 m0 = ClothTearLast.MidPoint, ax = ClothTearLast.MidAxis;
            float3 ro = m0 + ax * ClothTopology.TearDepth, rd = -ax;
            float len = ClothTopology.TearDepth + ClothTearLast.MidIn;
            foreach (var c in pre.Tris)
            {
                if (pre.Island[c.x] != main) continue;
                float3 a0 = pre.X[c.x], e1 = pre.X[c.y] - a0, e2 = pre.X[c.z] - a0;
                float3 pv = math.cross(rd, e2);
                float det = math.dot(e1, pv);
                if (math.abs(det) < 1e-12f) continue;
                float inv = 1f / det;
                float3 tv = ro - a0;
                float uu = math.dot(tv, pv) * inv;
                if (uu < 0f || uu > 1f) continue;
                float3 qv = math.cross(tv, e1);
                float vv = math.dot(rd, qv) * inv;
                if (vv < 0f || uu + vv > 1f) continue;
                float tt = math.dot(e2, qv) * inv;
                if (tt < 0f || tt > len) continue;
                depths.Add(ClothTopology.TearDepth - tt);
            }
            depths.Sort();
            for (int i = depths.Count - 1; i > 0; i--) if (depths[i] - depths[i - 1] < 5e-4f) depths.RemoveAt(i);
        }
        int faces = depths.Count;
        int mainParticles = main >= 0 ? pre.Island.Count(v => v == main) : 0;
        var mainComps = comps.Where(c => c.Island == main).ToList();
        string CompText(ClothCutComponent c) => $"island {c.Island}: {c.Triangles} triangles along {F(c.From, 3)}-{F(c.To, 3)}, depth {F(c.Depth, 4)}, {c.Seeds} seeds, stops: boundary {c.Boundary}, " +
                                                $"removed {c.Removed}, past the end {c.PastEnd}, END {c.End}, DEPTH {c.DepthStop}, LATERAL {c.Lateral}{(c.Other > 0 ? ", other " + c.Other : "")}";
        Measure($"{id}{variantTag}: the walk's components (09:00 (3), 10:19 (3)): {comps.Count} [{string.Join("; ", comps.Select(CompText))}]; samples {line.Count}{(closed ? " closed" : "")} over {F(total, 3)} " +
                $"on islands {string.Join(",", ClothTearLast.SampleIsland)}, the normals' chain from sample {ClothTearLast.ChainStart} on island {ClothTearLast.ChainIsland}, field votes out {ClothTearLast.VotesOut} / in {ClothTearLast.VotesIn}; " +
                $"valued particles {ClothTearLast.Valued}, crossed {ClothTearLast.Crossed}, seeds {ClothTearLast.Seeds}, walked {ClothTearLast.Walked}, ends {ClothTearLast.Ends}");
        // (b2) and (c) per sample (10:19 (3)): the samples more than 1.5 mean edges from both ends on the main touched island (a closed line: all; fewer than 3:
        // all of the line's samples on that island); its triangle or one sharing a corner walked; the walked triangle's positive and negative corners (joined by
        // an edge before the cut) joined by no path of 3 mesh edges or fewer after it
        var preAdj = Adjacency(pre.Tris, pre.P0);
        var postAdj = Adjacency(g.Triangles.ToArray(), g.ParticleCount);
        var sIsl = ClothTearLast.SampleIsland.ToList();
        var sCov = ClothTearLast.SampleCovered.ToList();
        var sPair = ClothTearLast.SamplePair.ToList();
        int nS = closed ? line.Count - 1 : line.Count;
        var judgedIdx = new List<int>();
        for (int i = 0; i < nS && i < along.Count && i < sIsl.Count; i++)
            if (sIsl[i] == main && (closed || (along[i] > 1.5f * me && along[i] < total - 1.5f * me))) judgedIdx.Add(i);
        bool shortLine = judgedIdx.Count < 3;
        if (shortLine) { judgedIdx.Clear(); for (int i = 0; i < nS && i < sIsl.Count; i++) if (sIsl[i] == main) judgedIdx.Add(i); }
        int uncovered = 0, pairsBefore = 0, joined = 0;
        var uncoveredAt = new List<string>();
        var joinedAt = new List<string>();
        foreach (int i in judgedIdx)
        {
            if (!sCov[i]) { uncovered++; uncoveredAt.Add(F(along[i], 3)); continue; }
            int2 pr = sPair[i];
            if (pr.x < 0 || pr.x >= pre.P0 || pr.y >= pre.P0 || !Hops(preAdj, pr.x, pr.y, 1)) continue;
            pairsBefore++;
            if (Hops(postAdj, pr.x, pr.y, 3)) { joined++; joinedAt.Add(F(along[i], 3)); }
        }
        float reachLo = mainComps.Count > 0 ? mainComps.Min(c => c.From) : 0f, reachHi = mainComps.Count > 0 ? mainComps.Max(c => c.To) : 0f;
        Measure($"{id}{variantTag}: the given line {F(givenLen, 3)} units, on the cloth {line.Count} samples {F(total, 3)} units (mean edge {F(me, 3)}); touched islands {string.Join(",", touched)}; " +
                $"splits {s?.Splits}, clipped {s?.Clipped}, added {s?.Added}; loops per island (* touched): {string.Join("; ", perIsland)}; pieces {inst.PieceSets.Count} ({string.Join("; ", pieceText)}); " +
                $"samples judged {judgedIdx.Count}{(shortLine ? " (a short line: all on the main island)" : "")}, uncovered {uncovered}, pairs joined by an edge before {pairsBefore}, joined within 3 edges after {joined}; " +
                $"sides apart median {F(sides.median, 4)}, widest {F(sides.max, 4)} over {sides.pairs}; edge vertices {edgeVerts}, shared {shared} (edges with a removed neighbour {remNb}); operations {inst.TearOperations}; " +
                $"the main touched island {main} ({mainWalk} walked triangles, {mainParticles} particles), its faces under the line's middle {faces} (printed only; depths {string.Join(" ", depths.Select(d => F(d, 4)))}); {inst.LastTearStats}");
        CheckV($"{id}: (a) one log operation", inst.TearOperations == 1, $"operations {inst.TearOperations}");
        int noValue = mainComps.Sum(c => c.Lateral + c.Other);
        CheckV($"{id}: (b1) no LATERAL stop on the main touched island (10:31: a stop for want of a value is END, DEPTH or LATERAL; END, DEPTH, boundary and removed stops are printed; present: a component)",
               main >= 0 && mainComps.Count >= 1 && noValue == 0, $"island {main}: components {mainComps.Count} ({string.Join("; ", mainComps.Select(CompText))})");
        CheckV($"{id}: (b2) the cut is where the line is: each judged sample's triangle or one sharing a corner with it is walked (present: samples judged >= 3, or all of a shorter line's)",
               judgedIdx.Count > 0 && uncovered == 0,
               $"judged {judgedIdx.Count}{(shortLine ? " (short line)" : "")}, uncovered {uncovered}{(uncoveredAt.Count > 0 ? " at " + string.Join(" ", uncoveredAt) : "")}");
        CheckV($"{id}: (b3) the main touched island's walked set reaches no farther than 2 mean edges past either end",
               closed || (mainComps.Count > 0 && reachLo >= -2f * me - 1e-4f && reachHi <= total + 2f * me + 1e-4f), $"along {F(reachLo, 3)} to {F(reachHi, 3)} of {F(total, 3)} (2 mean edges {F(2f * me, 3)})");
        CheckV($"{id}: (c) cut through on the mesh: for each judged sample the walked triangle's positive and negative corners (joined by an edge before) are joined by no path of 3 mesh edges or fewer after the cut (present: such pairs)",
               pairsBefore > 0 && joined == 0, $"pairs {pairsBefore} of {judgedIdx.Count - uncovered} covered samples, joined {joined}{(joinedAt.Count > 0 ? " at " + string.Join(" ", joinedAt) : "")}");
        int bigOnMain = inst.PieceSets.Count(set => set.Count(pp => SrcIsland(inst, pre, pp) == main) > 0.01 * Math.Max(1, mainParticles));
        CheckV($"{id}: (d) the line ends inside the cloth: no piece of the main touched island holds more than 1 % of its particles",
               closed || bigOnMain == 0, $"pieces {inst.PieceSets.Count}: {string.Join("; ", pieceText)}; the main island {main} ({mainParticles} particles), pieces on it over 1 %: {bigOnMain}");
        CheckV($"{id}: (e) the sides >= 0.03 apart at the median; every new vertex shared by its edge's drawn triangles before the split",
               sides.pairs > 0 && sides.median >= 0.03f && edgeVerts > 0 && shared == edgeVerts, $"median {F(sides.median, 4)} over {sides.pairs}; edge vertices {edgeVerts}, shared {shared}, edges with a removed neighbour {remNb}");
    }

    /// <summary>Per particle its mesh neighbours (the triangles' edges).</summary>
    static List<int>[] Adjacency(int3[] tris, int n)
    {
        var adj = new List<int>[n];
        void Add(int a, int b)
        {
            if (a < 0 || b < 0 || a >= n || b >= n || a == b) return;
            if (adj[a] == null) adj[a] = new List<int>(6);
            if (!adj[a].Contains(b)) adj[a].Add(b);
        }
        foreach (var t in tris) { Add(t.x, t.y); Add(t.y, t.x); Add(t.y, t.z); Add(t.z, t.y); Add(t.z, t.x); Add(t.x, t.z); }
        return adj;
    }

    /// <summary>Whether <paramref name="b"/> is within <paramref name="hops"/> mesh edges of <paramref name="a"/>.</summary>
    static bool Hops(List<int>[] adj, int a, int b, int hops)
    {
        if (a == b) return true;
        var seen = new HashSet<int> { a };
        var front = new List<int> { a };
        for (int d = 0; d < hops && front.Count > 0; d++)
        {
            var next = new List<int>();
            foreach (int p in front)
            {
                if (p >= adj.Length || adj[p] == null) continue;
                foreach (int q in adj[p])
                {
                    if (q == b) return true;
                    if (seen.Add(q)) next.Add(q);
                }
            }
            front = next;
        }
        return false;
    }

    static int NearestKeptIndex(Vector3[] x, bool[] kept, Vector3 q)
    {
        int best = -1;
        float bd = float.PositiveInfinity;
        for (int p = 0; p < x.Length; p++) { if (!kept[p]) continue; float dq = (x[p] - q).sqrMagnitude; if (dq < bd) { bd = dq; best = p; } }
        return best;
    }

    /// <summary>
    /// (report-only, R2b's diagnostic for OT2R, the lead's ruling 07:2x (ii)) The <paramref name="count"/> edges of the largest ratio now: their particles, the rest
    /// the session stretches against and the graph's, the length, the ratio; per end whether it is a stray, the nearest stray's distance and whether it touches
    /// a removed flap's triangle; the garment's median edge rest.
    /// </summary>
    static string WorstEdges(ClothInstance i, bool target, int count)
    {
        var g = i.Sim.Graph;
        var st = i.Sim.State;
        var ratio = new List<(float r, int e)>();
        var rests = new List<float>();
        float floorW = ClothTear.MinRestOf(g);
        for (int e = 0; e < g.Edges.Length; e++)
        {
            float rest = target ? st.EdgeTarget[e] : g.EdgeRest[e];
            rests.Add(g.EdgeRest[e]);
            if (!(rest > 0f)) continue;
            rest = Math.Max(rest, floorW);
            int2 ed = g.Edges[e];
            ratio.Add((math.distance(st.X[ed.x], st.X[ed.y]) / rest, e));
        }
        rests.Sort();
        ratio.Sort((a, b) => b.r.CompareTo(a.r));
        // per particle: touches a removed (flap) triangle of the source
        var touchesRemoved = new bool[g.ParticleCount];
        var removed = i.RemovedSource;
        var sa = i.SourceArrays;
        var r2p = g.RenderToParticle;
        int t0 = 0;
        if (removed != null)
            foreach (var sm in sa.SubMeshes)
                for (int j = 0; j + 2 < sm.Length; j += 3, t0++)
                {
                    if (t0 >= removed.Length || !removed[t0]) continue;
                    for (int q = 0; q < 3; q++) if (sm[j + q] < r2p.Length) touchesRemoved[r2p[sm[j + q]]] = true;
                }
        var strays = new List<int>();
        for (int p = 0; p < g.ParticleCount; p++) if ((g.BuildFlags[p] & ClothFlags.Stray) != 0) strays.Add(p);
        string End(int p)
        {
            float nd = float.PositiveInfinity;
            foreach (int q in strays) nd = Math.Min(nd, math.distance(st.X[p], st.X[q]));
            return $"{p}{((g.BuildFlags[p] & ClothFlags.Stray) != 0 ? " stray" : "")}, nearest stray {(strays.Count > 0 ? G(nd) : "none")}, touches a removed flap {touchesRemoved[p]}";
        }
        var parts = new List<string>();
        for (int k = 0; k < Math.Min(count, ratio.Count); k++)
        {
            int e = ratio[k].e;
            int2 ed = g.Edges[e];
            parts.Add($"#{k + 1} edge {e} ratio {G(ratio[k].r)}: rest {G(target ? st.EdgeTarget[e] : g.EdgeRest[e])} (the graph's {G(g.EdgeRest[e])}), length {G(math.distance(st.X[ed.x], st.X[ed.y]))}; ends [{End(ed.x)}] [{End(ed.y)}]");
        }
        return $"step 1: the median edge rest {G(rests.Count > 0 ? rests[rests.Count / 2] : 0f)}, strays {strays.Count}; " + string.Join("; ", parts);
    }

    /// <summary>A line on the garment: <paramref name="count"/> samples of the straight line a -> b, each moved to the kept particle nearest it (consecutive
    /// equal ones once): the form a command's caller gives (the lead's ruling 07:1x (a)).</summary>
    static List<Vector3> SurfaceLine(Vector3[] x, bool[] kept, Vector3 a, Vector3 b, int count)
    {
        var r = new List<Vector3>();
        int last = -1;
        for (int i = 0; i < count; i++)
        {
            var q = Vector3.Lerp(a, b, i / (float)(count - 1));
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int p = 0; p < x.Length; p++) { if (!kept[p]) continue; float d = (x[p] - q).sqrMagnitude; if (d < bd) { bd = d; best = p; } }
            if (best < 0 || best == last) continue;
            last = best;
            r.Add(x[best]);
        }
        return r;
    }

    /// <summary>The nearest point of the triangle (a, b, c) to <paramref name="p"/> (Ericson's regions).</summary>
    static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
        float den = 1f / (va + vb + vc);
        return a + ab * (vb * den) + ac * (vc * den);
    }

    /// <summary>OT8's octagon radius (the lead's ruling 13:3x: 0.5 units; 0.35 left 3 kept particles inside less one mean edge).</summary>
    const float OctR = 0.5f;

    /// <summary>
    /// (OT8, report-only: R2e's run e1diag kept measured, the lead's ruling 13:0x) The plane of 10:19 (4) on HERO107's top (perpendicular to the upper arm,
    /// inside the right cuff's centre by min(0.25, 40 % of the sleeve's length)) passes the armpit; its section marched over the mesh from the crossed kept
    /// triangle nearest the bone axis is a closed loop round the arm and the trunk. When it closes it is cut (24 points by arclength, closed, no normal):
    /// the walk's components, stops per class and the parts' sizes are printed, not judged.
    /// </summary>
    static void Ot8HeroSection(Host h, string k, ClothGarmentKey key, bool panel)
    {
        var o = h.Part.Openings(k, key)?.FirstOrDefault(r => r.Name == "sleeve_R");
        var root = h.Rt.FindChara(k).Root.transform;
        Transform Bone(string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        Transform up = Bone("cf_J_ArmUp00_R"), low = Bone("cf_J_ArmLow01_R");
        if (o == null || !up || !low) { Info($"OT8{variantTag} (report): HERO107's section: no sleeve_R or no upper arm"); return; }
        var xs = Here(h, k, key);
        var kr = KeptParticles(h, k, key);
        var g0 = Inst(h, k, key).Sim.Graph;
        var isl = g0.Island.ToArray();
        Vector3 la = up.position, ld = (low.position - up.position).normalized;
        if (Vector3.Dot(ld, (Vector3)o.Axis) < 0f) ld = -ld;
        float LineDist(Vector3 q) => (q - (la + ld * Vector3.Dot(q - la, ld))).magnitude;
        bool IslKept(int p) => p < xs.Length && kr[p] && isl[p] == o.Island;
        var sleeve = Enumerable.Range(0, xs.Length).Where(p => IslKept(p) && LineDist(xs[p]) <= 1.5f * o.Radius).ToList();
        float sleeveLen = sleeve.Count > 0 ? sleeve.Max(p => Vector3.Dot(xs[p] - la, ld)) - sleeve.Min(p => Vector3.Dot(xs[p] - la, ld)) : 0f;
        float inside = Math.Min(0.25f, 0.4f * sleeveLen);
        var planeP = (Vector3)o.Centre - ld * inside;
        var islTris = g0.Triangles.ToArray().Where(t => IslKept(t.x) && IslKept(t.y) && IslKept(t.z)).ToList();
        int startTri = -1;
        float bd = float.PositiveInfinity;
        for (int i = 0; i < islTris.Count; i++)
        {
            var t = islTris[i];
            bool px = Vector3.Dot(xs[t.x] - planeP, ld) >= 0f, py = Vector3.Dot(xs[t.y] - planeP, ld) >= 0f, pz = Vector3.Dot(xs[t.z] - planeP, ld) >= 0f;
            if (px == py && py == pz) continue;
            float dc = LineDist((xs[t.x] + xs[t.y] + xs[t.z]) / 3f);
            if (dc < bd) { bd = dc; startTri = i; }
        }
        var heroSec = startTri >= 0 ? MarchPlane(xs, islTris, planeP, ld, startTri) : new PlaneSection();
        var poly = new List<Vector3>(heroSec.Points);
        if (heroSec.Closed && poly.Count > 0) poly.Add(poly[0]);
        string head = $"OT8{variantTag} (report, not judged): the 10:19 plane's section round HERO107's arm and trunk (inside {F(inside, 3)}): {heroSec.Triangles} triangles, {F(PolyLength(poly), 3)} units, " +
                      $"{(heroSec.Closed ? "closed" : "open (" + heroSec.BoundaryAt.Count + " boundaries)")}, from the bone axis {F(heroSec.Points.Select(LineDist).DefaultIfEmpty(0f).Min(), 3)}-{F(heroSec.Points.Select(LineDist).DefaultIfEmpty(0f).Max(), 3)}";
        if (!heroSec.Closed || poly.Count < 4) { Measure(head + "; not cut (open)"); return; }
        var ring = Resample(poly, 24);
        ring.Add(ring[0]);
        var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = ring }, "Cut cloth");
        var hi = Inst(h, k, key);
        ClothTopology.Components(hi.Sim.Graph, out var sizes);
        var cs = ClothTearLast.Components;
        Measure(head + $"; cut: {run.ErrorCode ?? "ok"}, components {cs.Count} ({string.Join(", ", cs.Select(cm => cm.Triangles))} triangles), stops boundary {cs.Sum(cm => cm.Boundary)}, removed {cs.Sum(cm => cm.Removed)}, " +
                       $"past the end {cs.Sum(cm => cm.PastEnd)}, END {cs.Sum(cm => cm.End)}, DEPTH {cs.Sum(cm => cm.DepthStop)}, LATERAL {cs.Sum(cm => cm.Lateral + cm.Other)}; ends {ClothTearLast.Ends}; the parts {string.Join(", ", sizes)} particles");
    }

    static float PolyLength(List<Vector3> pts)
    {
        float l = 0f;
        for (int i = 0; i + 1 < pts.Count; i++) l += Vector3.Distance(pts[i], pts[i + 1]);
        return l;
    }

    /// <summary>A plane's section of a mesh walked by <see cref="MarchPlane"/>: the crossing points in order, the triangles walked, closed or the boundaries met.</summary>
    sealed class PlaneSection
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> BoundaryAt = new List<Vector3>();
        /// <summary>The boundary edges met (particle pairs as (min &lt;&lt; 32) | max), in the order met.</summary>
        public readonly List<long> BoundaryEdges = new List<long>();
        public int Triangles, NonManifold, Revisits;
        public bool Closed;
    }

    /// <summary>
    /// (OT8's fixture by marching, the lead's ruling for R2e) The crossing of the plane through <paramref name="p0"/> with normal <paramref name="n"/> over
    /// <paramref name="tris"/> (an island's kept triangles), walked from the crossed triangle <paramref name="start"/> across the crossed edges, triangle to
    /// triangle, until it comes back to the start (closed) or meets an edge with no other triangle on both sides (a boundary): one point per crossed edge, in
    /// order. A corner on the plane counts on the positive side; an edge's point is computed from its lower particle, so both sides give the same bits.
    /// </summary>
    static PlaneSection MarchPlane(Vector3[] xs, IList<int3> tris, Vector3 p0, Vector3 n, int start)
    {
        float S(int p) => Vector3.Dot(xs[p] - p0, n);
        bool Pos(int p) => S(p) >= 0f;
        long Key(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
        var adj = new Dictionary<long, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            var t = tris[i];
            foreach (long e in new[] { Key(t.x, t.y), Key(t.y, t.z), Key(t.z, t.x) })
            {
                if (!adj.TryGetValue(e, out var l)) adj[e] = l = new List<int>(2);
                l.Add(i);
            }
        }
        List<long> Crossed(int i)
        {
            var t = tris[i];
            var r = new List<long>(2);
            if (Pos(t.x) != Pos(t.y)) r.Add(Key(t.x, t.y));
            if (Pos(t.y) != Pos(t.z)) r.Add(Key(t.y, t.z));
            if (Pos(t.z) != Pos(t.x)) r.Add(Key(t.z, t.x));
            return r;
        }
        Vector3 At(long e)
        {
            int a = (int)(e >> 32), b = (int)(e & 0xffffffffL);
            float sa = S(a), sb = S(b);
            return xs[a] + (xs[b] - xs[a]) * (sa / (sa - sb));
        }
        var sec = new PlaneSection();
        var visited = new HashSet<int> { start };
        List<Vector3> Go(long exit, out bool closed)
        {
            closed = false;
            var pts = new List<Vector3>();
            int cur = start;
            for (int guard = 0; guard <= tris.Count; guard++)
            {
                pts.Add(At(exit));
                var others = adj[exit].Where(o => o != cur).ToList();
                if (others.Count == 0) { sec.BoundaryAt.Add(At(exit)); sec.BoundaryEdges.Add(exit); return pts; }
                if (others.Count > 1) sec.NonManifold++;
                int next = others.Contains(start) ? start : others[0];
                if (next == start) { closed = true; return pts; }
                if (visited.Contains(next)) { sec.Revisits++; sec.BoundaryAt.Add(At(exit)); return pts; }
                visited.Add(next);
                var ce = Crossed(next);
                int ix = ce.IndexOf(exit);
                if (ce.Count != 2 || ix < 0) { sec.Revisits++; sec.BoundaryAt.Add(At(exit)); return pts; }
                cur = next;
                exit = ce[1 - ix];
            }
            return pts;
        }
        var first = Crossed(start);
        if (first.Count != 2) return sec;
        var a1 = Go(first[0], out bool closedA);
        if (closedA) { sec.Closed = true; sec.Points.AddRange(a1); }
        else
        {
            var b1 = Go(first[1], out _);
            b1.Reverse();
            sec.Points.AddRange(b1);
            sec.Points.AddRange(a1);
        }
        sec.Triangles = visited.Count;
        return sec;
    }

    /// <summary><paramref name="count"/> points spread evenly by arclength along the polyline <paramref name="pts"/>, from its first point.</summary>
    static List<Vector3> Resample(List<Vector3> pts, int count)
    {
        var r = new List<Vector3>();
        float total = PolyLength(pts);
        if (count <= 0 || pts.Count < 2 || !(total > 0f)) return r;
        int seg = 0;
        float segStart = 0f;
        for (int i = 0; i < count; i++)
        {
            float at = total * i / count;
            while (seg + 1 < pts.Count - 1 && segStart + Vector3.Distance(pts[seg], pts[seg + 1]) < at) { segStart += Vector3.Distance(pts[seg], pts[seg + 1]); seg++; }
            float len = Vector3.Distance(pts[seg], pts[seg + 1]);
            r.Add(len > 0f ? Vector3.Lerp(pts[seg], pts[seg + 1], Mathf.Clamp01((at - segStart) / len)) : pts[seg]);
        }
        return r;
    }

    static string Top(Host h) => h.Session.Commands.UndoList.Count > 0 ? h.Session.Commands.UndoList[0].Label : "-";

    /// <summary>
    /// OT14's tear path: the boundary edges of the torn graph whose root pair (each end's first-parent source particle) was not a boundary edge of the untorn
    /// mesh; their connected sets; the largest set's edges and length (world now).
    /// </summary>
    static (int edges, float units, int sets) TearPath(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        if (inst?.Torn == null) return (0, 0f, 0);
        var g = inst.Sim.Graph;
        var x = Here(h, k, key);
        var count = new Dictionary<long, int>();
        long K(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
        for (int t = 0; t < g.Triangles.Length; t++)
        {
            int3 f = g.Triangles[t];
            foreach (var e in new[] { K(f.x, f.y), K(f.y, f.z), K(f.z, f.x) }) count[e] = count.TryGetValue(e, out int c) ? c + 1 : 1;
        }
        // the untorn mesh's boundary by source particle pairs, over its drawn triangles (a removed flap's border is not a tear: R2b)
        var src = inst.SourceGraph;
        var sa = inst.SourceArrays;
        var removed = inst.RemovedSource;
        var sc = new Dictionary<long, int>();
        int st = 0;
        foreach (var sm in sa.SubMeshes)
            for (int j = 0; j + 2 < sm.Length; j += 3, st++)
            {
                if (removed != null && st < removed.Length && removed[st]) continue;
                int a = src.Weld[sm[j]], b = src.Weld[sm[j + 1]], c = src.Weld[sm[j + 2]];
                if (a == b || b == c || a == c) continue;
                foreach (var e in new[] { K(a, b), K(b, c), K(c, a) }) sc[e] = sc.TryGetValue(e, out int q) ? q + 1 : 1;
            }
        int Root(int p) { int v = inst.Torn.RootOf(g.ParticleVertex[p]); return src.Weld[v]; }
        var torn = new List<int2>();
        foreach (var kv in count)
        {
            if (kv.Value != 1) continue;
            int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffff);
            long rk = K(Root(a), Root(b));
            if (Root(a) != Root(b) && sc.TryGetValue(rk, out int q) && q == 1) continue;
            torn.Add(new int2(a, b));
        }
        var parent = new Dictionary<int, int>();
        int Find(int i) { if (!parent.ContainsKey(i)) parent[i] = i; while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        foreach (var e in torn) { int ra = Find(e.x), rb = Find(e.y); if (ra != rb) parent[Math.Max(ra, rb)] = Math.Min(ra, rb); }
        var sets = new Dictionary<int, (int edges, float units)>();
        foreach (var e in torn)
        {
            int r = Find(e.x);
            sets.TryGetValue(r, out var s);
            sets[r] = (s.edges + 1, s.units + Vector3.Distance(x[e.x], x[e.y]));
        }
        var best = sets.Values.OrderByDescending(s => s.edges).FirstOrDefault();
        return (best.edges, best.units, sets.Count);
    }

    static void Headless_E_Tear()
    {
        Group("OM6", "the sheet clip on a quad grid: a vertex on each crossed edge shared by its triangles, UVs interpolated, 6.8's plane gives the same crossings", () =>
        {
            var a = TearGrid(11, 11, 0.1f);
            var t0 = new ClothTornMesh(a);
            var w = WorkOn(t0);
            const double cut = 0.35;
            int made = w.Clip(p => p.X - cut, q => true, false, new float3(1f, 0f, 0f));
            // the crossed edges of the grid and their triangles
            var edgeTris = new Dictionary<(int, int), int>();
            var tri = a.SubMeshes[0];
            for (int j = 0; j < tri.Length; j += 3)
                for (int e = 0; e < 3; e++)
                {
                    int u = tri[j + e], v = tri[j + (e + 1) % 3];
                    var key = (Math.Min(u, v), Math.Max(u, v));
                    edgeTris[key] = edgeTris.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            int crossed = edgeTris.Keys.Count(e => (a.Positions[3 * e.Item1] - cut) * (a.Positions[3 * e.Item2] - cut) < 0);
            var op = w.Op(ClothTearOp.KindCut, 0, float3.zero, null, 0f);
            var t1 = t0.Clone();
            string why = t1.Apply(op);
            var arr = t1.ToArrays();
            int n = a.VertexCount;
            double worstX = 0, worstUv = 0;
            int sharedOk = 0, edgeVerts = 0;
            var copyOf = new Dictionary<int, int>();
            for (int v = n; v < t1.VertexCount; v++) { var pv = t1.ParentsOf(v); if (pv.IsSplit) copyOf[pv.A] = v; }
            for (int v = n; v < t1.VertexCount; v++)
            {
                var pv = t1.ParentsOf(v);
                if (pv.IsSplit) continue;
                edgeVerts++;
                worstX = Math.Max(worstX, Math.Abs(arr.Positions[3 * v] - cut));
                for (int c = 0; c < 2; c++)
                {
                    double want = a.Uvs[0][2 * pv.A + c] + (a.Uvs[0][2 * pv.B + c] - (double)a.Uvs[0][2 * pv.A + c]) * pv.T;
                    worstUv = Math.Max(worstUv, Math.Abs(arr.Uvs[0][2 * v + c] - want));
                }
                // shared: the source triangles of the pieces using it (or its copy) are every triangle of its edge
                var parents = new HashSet<int>();
                copyOf.TryGetValue(v, out int cv);
                for (int id = 0; id < t1.TriangleTotal; id++)
                {
                    if (!t1.IsAlive(id)) continue;
                    for (int q = 0; q < 3; q++) { int cc = t1.Corner(id, q); if (cc == v || (cv > 0 && cc == cv)) { parents.Add(t1.ParentOf(id)); break; } }
                }
                if (parents.Count == edgeTris[(Math.Min(pv.A, pv.B), Math.Max(pv.A, pv.B))]) sharedOk++;
            }
            Check("OM6: one vertex per crossed edge, on the sheet (|x - 0.35| <= 1e-6), UVs the (a, b, t) lerp (<= 1e-6), shared by every triangle of its edge (present: crossed edges >= 4)",
                  why == null && crossed >= 4 && made == crossed && edgeVerts == crossed && worstX <= 1e-6 && worstUv <= 1e-6 && sharedOk == edgeVerts,
                  $"crossed {crossed}, made {made}, edge vertices {edgeVerts}, copies {copyOf.Count}, worst |x - cut| {G(worstX)}, worst uv {G(worstUv)}, shared {sharedOk}/{edgeVerts}, apply {why ?? "ok"}");
            w.Open(0.02f);
            float worstOpen = 0f;
            foreach (var (p, c, nrm) in w.Pairs) worstOpen = Math.Max(worstOpen, Math.Abs(math.distance(w.X[p], w.X[c]) - 0.02f));
            Check("OM6: the copies opened by tearOpen 0.02 (each pair 0.02 apart within 1e-6)", w.Pairs.Count > 0 && worstOpen <= 1e-6f, $"pairs {w.Pairs.Count}, worst {G(worstOpen)}");
            // 6.8's own plane (the Cutter's shape) through x = 0.35 gives the same crossings and parameters as the sheet's value
            var cm = new CutMesh { VertexCount = n, Positions = (float[])a.Positions.Clone() };
            var subs = new List<CutSubMesh>();
            for (int j = 0; j < tri.Length; j += 3) subs.Add(new CutSubMesh { Topology = CutTopology.Triangles, Indices = new[] { tri[j], tri[j + 1], tri[j + 2] } });
            var v1 = new CutVerts(cm, new CutPoser(CutXf.Identity));
            var v2 = new CutVerts(cm, new CutPoser(CutXf.Identity));
            var r1 = CutClip.Run(v1, subs, CutSurface.Sheet(p => p.X - cut));
            var plane = new CutSurface(CutKind.Plane, new CutVec(cut, 0, 0), new CutQuat(0, 0, -Math.Sqrt(0.5), Math.Sqrt(0.5)), new CutVec(1, 1, 1), null);
            var r2 = CutClip.Run(v2, subs, plane);
            double worstT = 0;
            bool same = v1.Count == v2.Count && r1.Crossings == r2.Crossings;
            for (int k = 0; same && k < v1.FromT.Count; k++) { same &= v1.FromA[k] == v2.FromA[k] && v1.FromB[k] == v2.FromB[k]; worstT = Math.Max(worstT, Math.Abs(v1.FromT[k] - v2.FromT[k])); }
            Check("OM6: 6.8's plane shape gives the sheet's crossings (same edges, t within 1e-9); 6.8's shapes are not changed by the sheet (BakeTest's rows are their stored results)",
                  same && worstT <= 1e-9 && r1.Crossings == crossed, $"sheet {r1.Crossings} crossings, plane {r2.Crossings}, worst |dt| {G(worstT)}");
        });

        Group("OM6S", "a cut line ending on a UV seam: the end counted and not opened, the neighbour across the seam split by its own vertex of the same particle", () =>
        {
            // a 7 x 5 grid (spacing 0.1) with its column 3 duplicated: the cells left of it use the originals, the cells from it on the duplicates
            const int nx = 7, nz = 5, seam = 3;
            var a = SeamGrid(nx, nz, 0.1f, seam, out int[] r2p);
            int n = a.VertexCount, np = nx * nz;
            var t0 = new ClothTornMesh(a);
            var w = WorkOn(t0, r2p);
            // the line z = 0.15 through the cells of row 1 left of the seam: its end is the seam's edge between rows 1 and 2
            var f = new double[np];
            for (int p = 0; p < np; p++) f[p] = w.X[p].z - 0.15;
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            var walked = new List<int>();
            for (int i = 0; i < ids.Count; i++)
            {
                int3 c = corners[i];
                bool inBand = true;
                foreach (int v in new[] { c.x, c.y, c.z })
                {
                    float3 x = w.X[r2p[v]];
                    inBand &= x.x < 0.3f + 1e-4f && x.z >= 0.1f - 1e-4f && x.z <= 0.2f + 1e-4f;
                }
                if (inBand) walked.Add(i);
            }
            // the neighbour across the seam: the triangle holding both duplicates of rows 1 and 2
            int d1 = n - nz + 1, d2 = n - nz + 2, o1 = 1 * nx + seam, o2 = 2 * nx + seam;
            int neighbour = -1;
            for (int i = 0; i < ids.Count; i++)
            {
                int3 c = corners[i];
                bool h1 = c.x == d1 || c.y == d1 || c.z == d1, h2 = c.x == d2 || c.y == d2 || c.z == d2;
                if (h1 && h2) neighbour = ids[i];
            }
            int made = w.ClipWalked(ids, corners, walked, f, _ => new float3(0f, 0f, 1f));
            var op = w.Op(ClothTearOp.KindCut, 0, float3.zero, null, 0f);
            var t1 = t0.Clone();
            string why = t1.Apply(op);
            // the edge vertex of the seam's particle edge, its copies, and the vertices added on the duplicates
            int seamVertex = -1, copies = 0, onDup = 0, onDupSameParticle = -1;
            for (int v = n; v < t1.VertexCount; v++)
            {
                var pv = t1.ParentsOf(v);
                if (pv.IsSplit) continue;
                if ((pv.A == o1 && pv.B == o2) || (pv.A == o2 && pv.B == o1)) seamVertex = v;
            }
            for (int v = n; v < t1.VertexCount; v++)
            {
                var pv = t1.ParentsOf(v);
                if (pv.IsSplit) { if (pv.A == seamVertex) copies++; continue; }
                if (pv.A >= n - nz && pv.A < n && pv.B >= n - nz && pv.B < n)
                {
                    onDup++;
                    if (seamVertex >= 0 && v < w.R2P.Count && w.R2P[v] == w.R2P[seamVertex]) onDupSameParticle = v;
                }
            }
            bool neighbourGone = neighbour >= 0 && !t1.IsAlive(neighbour);
            bool piecesUseIt = false;
            for (int id = 0; id < t1.TriangleTotal && onDupSameParticle >= 0; id++)
            {
                if (!t1.IsAlive(id) || t1.ParentOf(id) != neighbour) continue;
                for (int q = 0; q < 3; q++) piecesUseIt |= t1.Corner(id, q) == onDupSameParticle;
            }
            Check("OM6S: the cut's end on the UV seam is an end (Ends 1), the seam's edge vertex not copied, the neighbour across the seam split by its own vertex on the " +
                  "duplicates whose particle is the end's (present: the line made 7 edge vertices)",
                  why == null && made == 7 && w.Ends == 1 && seamVertex >= 0 && copies == 0 && onDup == 1 && onDupSameParticle >= 0 && neighbourGone && piecesUseIt,
                  $"made {made}, ends {w.Ends}, one-sided {w.OneSided}, seam vertex {seamVertex}, its copies {copies}, vertices on the duplicates {onDup} (the end's particle: {onDupSameParticle}), " +
                  $"neighbour {neighbour} {(neighbourGone ? "replaced" : "alive")}, its pieces use the new vertex {piecesUseIt}, apply {why ?? "ok"}");
            // the replay's weld names the vertices with the work's particles (the seam vertex sits between the edge vertices and the copies)
            var drape = new ClothDrape(n);
            var t2 = t0.Clone();
            ClothEdits.AppendTear(drape, op, t2, out string why2);
            int[] weld = why2 == null ? ClothTopology.WeldOf(new ClothSourceGraph { Weld = r2p, Particles = np }, drape.Tear, t2) : null;
            int bad = -1;
            for (int v = 0; weld != null && v < weld.Length && bad < 0; v++) if (v >= w.R2P.Count || weld[v] != w.R2P[v]) bad = v;
            Check("OM6S: the replay's weld gives the work's particles", why2 == null && weld != null && weld.Length == w.R2P.Count && bad < 0,
                  $"append {why2 ?? "ok"}, weld {weld?.Length ?? -1} vs work {w.R2P.Count}, first difference at {bad}");
        });

        Group("OM10", "the hole on a grid: the triangles inside gone, the circle's vertices on the radius, the seed recorded", () =>
        {
            var a = TearGrid(21, 21, 0.05f);
            var t0 = new ClothTornMesh(a);
            var w = WorkOn(t0);
            var c = new float3(0.5f, 0f, 0.5f);
            const float r = 0.3f;
            w.Clip(p => Math.Sqrt((p.X - 0.5) * (p.X - 0.5) + p.Y * p.Y + (p.Z - 0.5) * (p.Z - 0.5)) - r, q => math.distance(q, c) < r, true, float3.zero);
            var op = w.Op(ClothTearOp.KindHole, 7, float3.zero, new List<float3> { c }, r);
            var d = new ClothDrape(a.VertexCount);
            var t1 = t0.Clone();
            int at = ClothEdits.AppendTear(d, op, t1, out string why);
            double worstR = 0;
            for (int v = a.VertexCount; v < t1.VertexCount; v++) worstR = Math.Max(worstR, Math.Abs(math.distance(TP(t1, v), c) - r));
            float minCentre = float.PositiveInfinity;
            for (int id = 0; id < t1.TriangleTotal; id++)
            {
                if (!t1.IsAlive(id)) continue;
                var cen = (TP(t1, t1.Corner(id, 0)) + TP(t1, t1.Corner(id, 1)) + TP(t1, t1.Corner(id, 2))) / 3f;
                minCentre = Math.Min(minCentre, math.distance(cen, c));
            }
            // a second hole without a seed takes 1 + its index
            var w2 = WorkOn(t1);
            w2.Clip(p => Math.Sqrt((p.X - 0.1) * (p.X - 0.1) + p.Y * p.Y + (p.Z - 0.1) * (p.Z - 0.1)) - 0.06, q => math.distance(q, new float3(0.1f, 0f, 0.1f)) < 0.06f, true, float3.zero);
            int at2 = ClothEdits.AppendTear(d, w2.Op(ClothTearOp.KindHole, 0, float3.zero, null, 0.06f), t1, out string why2);
            Check("OM10: no triangle's centroid within the radius less half an edge, the circle's vertices on the radius (<= 1e-5), the seed 7 recorded and 0 -> 2 (present: removed >= 20)",
                  why == null && why2 == null && at == 0 && at2 == 1 && w.Removed >= 20 && minCentre >= r - 0.025f && worstR <= 1e-5 && d.Tear.Operations[0].Seed == 7 && d.Tear.Operations[1].Seed == 2,
                  $"removed {w.Removed}, clipped {w.Clipped}, circle vertices {t1.VertexCount - a.VertexCount}, worst |r| {G(worstR)}, nearest centroid {F(minCentre, 4)} (bar {F(r - 0.025f, 4)}), seeds {d.Tear?.Operations[0].Seed} / {(d.Tear?.Operations.Count > 1 ? d.Tear.Operations[1].Seed : 0)}, {why ?? "ok"} / {why2 ?? "ok"}");
        });

        Group("OT1", "tearable false: a drag gives the same bits with the tear values set (tearable false, limit 2, open 0.05) as without them", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var hashes = new List<ulong>();
            float moved = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (pass == 1) TearValues(h, k, key, new { tearable = false, tearLimit = 2f, tearOpen = 0.05f });
                    var run = TearRun(h, k, key, S03Drag(h, k, key, true, 3f, out _), "Drag");
                    hashes.Add(MeshHash(Inst(h, k, key).Copy));
                    moved = Math.Max(moved, run.Session?.Moved ?? 0f);
                    if (pass == 1) CheckV("OT1: no split, no tear in the drape", (run.Session?.Splits ?? -1) == 0 && Inst(h, k, key).Torn == null, $"splits {run.Session?.Splits}");
                }
                finally { h.Dispose(); }
            }
            CheckV("OT1: the drag's copy is bit-equal with and without the tear values (present: the drag moved >= 2.5; DK1's 47ba3093... is DrapeTest's identity line)",
                  hashes.Count == 2 && hashes[0] == hashes[1] && moved >= 2.5f, $"{hashes[0]:x16} vs {hashes[1]:x16}, moved {F(moved, 3)}");
            }
            variantTag = "";
        });

        Group("OT2", "tearable, the default limit 3: S0-3's 1-unit pull of the top tears; 0.5-unit pulls of the top and the bottom do not; OT3 the torn arrays after it", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            foreach (var (top, dist, want) in new[] { (true, 1f, true), (true, 0.5f, false), (false, 0.5f, false) })
            {
                var (h, k, key) = TearTarget(false, top ? "clothes:top" : "clothes:bottom", top ? TopRenderer : BottomRenderer, panel);
                try
                {
                    TearValues(h, k, key, new { tearable = true });
                    var inst = Inst(h, k, key);
                    int n = inst.SourceVertexCount, p0 = inst.Sim.Graph.ParticleCount;
                    bool childAtParent = true;
                    int probeSeen = 0;
                    ClothPart.SessionStepProbe = (node, i, step) =>
                    {
                        if (node != k || i.Torn == null) return;
                        var off = i.InstanceOffsets;
                        probeSeen++;
                        if (probeSeen > 1) return;   // the step after the first split: the added vertices' offsets are their parents'
                        for (int v = i.SourceVertexCount; v < i.Torn.VertexCount && off != null; v++)
                        {
                            var pv = i.Torn.ParentsOf(v);
                            for (int c = 0; c < 3; c++) if (!ClothTearLog.SameBits(off[3 * v + c], off[3 * pv.A + c])) childAtParent = false;
                        }
                    };
                    DrapeRun run;
                    try { run = TearRun(h, k, key, S03Drag(h, k, key, top, dist, out _), "Drag"); }
                    finally { ClothPart.SessionStepProbe = null; }
                    var s = run.Session;
                    string name = (top ? "the top" : "the bottom") + " by " + F(dist, 1);
                    CheckV($"OT2: {name}: {(want ? "tears (splits >= 1)" : "no split")}", run.ErrorCode == null && (want ? s.Splits >= 1 : s.Splits == 0),
                          $"run {run.ErrorCode} {run.Error}; splits {s?.Splits}, skipped {s?.Skipped}, added {s?.Added}, pieces {s?.Pieces}, limit {s?.TearLimit}, steps {s?.Steps}");
                    if (!want) continue;
                    inst = Inst(h, k, key);
                    var torn = inst.Torn;
                    var arr = torn?.ToArrays();
                    var copy = inst.Copy;
                    int m = torn?.VertexCount ?? 0;
                    bool bits = torn != null, copyBits = torn != null;
                    var cuv = new List<Vector4>();
                    copy.GetUVs(0, cuv);
                    var cbw = copy.boneWeights;
                    for (int v = n; v < m && bits; v++)
                    {
                        var pv = torn.ParentsOf(v);
                        if (!pv.IsSplit) continue;
                        for (int c = 0; c < 3; c++) bits &= arr.Normals == null || ClothTearLog.SameBits(arr.Normals[3 * v + c], arr.Normals[3 * pv.A + c]);
                        for (int c = 0; c < 4; c++) bits &= arr.Tangents == null || ClothTearLog.SameBits(arr.Tangents[4 * v + c], arr.Tangents[4 * pv.A + c]);
                        for (int ch = 0; ch < 8; ch++) { int dm = arr.UvDims[ch]; for (int c = 0; c < dm; c++) bits &= ClothTearLog.SameBits(arr.Uvs[ch][dm * v + c], arr.Uvs[ch][dm * pv.A + c]); }
                        copyBits &= cuv.Count > v && cuv[v] == cuv[pv.A] && cbw[v].Equals(cbw[pv.A]);
                    }
                    var d = DrapeOf(h, k, key);
                    var tornOff = d != null && d.Tear != null ? ClothTearLog.TornOffsets(d) : null;
                    CheckV("OT3: the copy holds n + added vertices (x2 double-sided); each added vertex's normal, tangent, UVs bit-equal to its parent's in the torn arrays, its UVs and weights in the copy; the drape's log and decoded offsets over n + added; the graph rebuilt with one particle per split (present: added >= 1)",
                          torn != null && m > n && copy.vertexCount == (inst.Doubled ? 2 * m : m) && bits && copyBits && d?.Tear != null && tornOff != null && tornOff.Length == 3 * m &&
                          inst.Sim.Graph.ParticleCount > p0,
                          $"n {n}, added {m - n}, copy {copy.vertexCount}, attributes {bits}, copy uv/weights {copyBits}, log ops {d?.Tear?.Operations.Count}, offsets {tornOff?.Length / 3}, particles {p0} -> {inst.Sim.Graph.ParticleCount}, edges {inst.Sim.Graph.Edges.Length}");
                    CheckV("OT3: the step after the first split: every added vertex's offset is its parent's (bit for bit, spec 8.2)", probeSeen > 0 && childAtParent, $"probe steps after a split {probeSeen}, equal {childAtParent}");
                }
                finally { h.Dispose(); }
            }
            }
            variantTag = "";
        });

        Group("OT4", "at most 8 splits a step; the same tearable drag twice gives the same drape and log", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var drapes = new List<string>();
            int worst = 0, splits = 0, maxOver = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    TearValues(h, k, key, new { tearable = true });
                    int last = Inst(h, k, key).Sim.Graph.ParticleCount;
                    ClothPart.SessionStepProbe = (node, i, step) =>
                    {
                        if (node != k) return;
                        int now = i.Sim.Graph.ParticleCount;
                        worst = Math.Max(worst, now - last);
                        last = now;
                        // the candidates of this step (the lead's ruling 08:01 (1)): every edge past tearLimit x max(rest, half the median rest), before its splits
                        var gg = i.Sim.Graph;
                        var et = i.Sim.State.EdgeTarget;
                        using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
                            maxOver = Math.Max(maxOver, ClothTear.Overstretched(i.Sim.State.X, gg.Edges, et.IsCreated && et.Length == gg.Edges.Length ? et : gg.EdgeRest, i.Values.TearLimit, into, ClothTear.MaxPerStep, ClothTear.MinRestOf(gg)));
                    };
                    DrapeRun run;
                    try { run = TearRun(h, k, key, S03Drag(h, k, key, true, 3f, out _), "Drag"); }
                    finally { ClothPart.SessionStepProbe = null; }
                    splits = run.Session?.Splits ?? 0;
                    drapes.Add(BlockOf(h, k).Find(key)?.Drape ?? "-");
                }
                finally { h.Dispose(); }
            }
            CheckV("OT4: at most 8 new particles between two steps; two runs give the same drape blob (its log and offsets; present: more than 8 candidates in one step at the default limit)",
                  worst <= 8 && maxOver > 8 && drapes.Count == 2 && drapes[0] == drapes[1] && drapes[0] != "-", $"the most candidates in a step {maxOver}, splits {splits}, most new particles in a step {worst}, drapes {drapes[0]} / {drapes[1]}");
            }
            variantTag = "";
        });

        Group("OT5", "cloth.tear along 10 points across the top's front: splits > 0, the slit's sides >= 0.03 apart; OU1 one entry «Tear», undo and redo", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                int c = 0;
                float best = float.NegativeInfinity;
                var kp = KeptParticles(h, k, key);
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                var pts = new List<Vector3>();
                for (int i = 0; i < 10; i++) pts.Add(x[c] + right * (-0.6f + 1.2f * i / 9f));
                var inst = Inst(h, k, key);
                int v0 = inst.Copy.vertexCount, undo0 = h.Session.Commands.UndoList.Count;
                ulong copy0 = MeshHash(inst.Copy);
                string drape0 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                float strokeLen = 0f;
                for (int i = 0; i + 1 < pts.Count; i++) strokeLen += Vector3.Distance(pts[i], pts[i + 1]);
                var pre = PreOf(h, k, key);
                var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Tear, Points = pts, Radius = 0.1f }, "Tear");
                var s = run.Session;
                var opB = DrapeOf(h, k, key)?.Tear?.Operations.LastOrDefault();
                CheckV("OT5: cloth.tear made one operation of kind brush (a clip along the stroke, the lead's ruling 06:45 (1)): splits > 0", run.ErrorCode == null && s.Splits > 0 && opB != null && opB.Kind == ClothTearOp.KindBrush,
                      $"run {run.ErrorCode} {run.Error}; splits {s?.Splits}, clipped {s?.Clipped}, added {s?.Added}, pieces {s?.Pieces}, relax {s?.RelaxSteps}; kind {opB?.Kind}");
                TearReport(h, k, key, "OT5", strokeLen, pre, run.Session);
                inst = Inst(h, k, key);
                int v1 = inst.Copy.vertexCount, undo1 = h.Session.Commands.UndoList.Count;
                string top1 = Top(h);
                ulong copy1 = MeshHash(inst.Copy);
                string drape1 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                h.Session.Commands.Undo();
                h.Rt.ApplyNow(); h.Frames(2);
                inst = Inst(h, k, key);
                bool undone = inst.Copy.vertexCount == v0 && MeshHash(inst.Copy) == copy0 && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drape0 && inst.Torn == null;
                h.Session.Commands.Redo();
                h.Rt.ApplyNow(); h.Frames(2);
                inst = Inst(h, k, key);
                bool redone = inst.Copy.vertexCount == v1 && MeshHash(inst.Copy) == copy1 && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drape1 && inst.Torn != null;
                CheckV("OU1: the tear is one entry «Tear»; undo gives the copy and drape before (n vertices), redo the torn ones bit for bit",
                      undo1 == undo0 + 1 && top1 == "Tear" && v1 > v0 && undone && redone, $"entries +{undo1 - undo0} «{top1}», vertices {v0} -> {v1}, undone {undone}, redone {redone}");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT6", "cloth.cut across the bottom's front: clipped > 0, every new vertex shared by its edge's triangles, the sides >= 0.03 apart", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                var kc = KeptParticles(h, k, key);
                var cen = Vector3.zero;
                int ncen = 0;
                for (int i = 0; i < x.Length; i++) if (kc[i]) { cen += x[i]; ncen++; }
                cen /= Math.Max(1, ncen);
                int c = 0;
                float best = float.NegativeInfinity;
                for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - cen.y) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                // the line on the garment (the lead's ruling 07:1x (a)): 10 points, each the kept particle nearest the straight line's sample
                var pts = SurfaceLine(x, kc, x[c] - right * 0.6f, x[c] + right * 0.6f, 10);
                float lineLen = PolyLength(pts);
                var pre = PreOf(h, k, key);
                var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = pts }, "Cut cloth");
                var s = run.Session;
                CheckV("OT6: cloth.cut ran and clipped > 0; one entry «Cut cloth»", run.ErrorCode == null && s.Clipped > 0 && Top(h) == "Cut cloth",
                      $"run {run.ErrorCode} {run.Error}; clipped {s?.Clipped}, added {s?.Added}, splits {s?.Splits}, pieces {s?.Pieces}; entry «{Top(h)}»");
                TearReport(h, k, key, "OT6", lineLen, pre, run.Session);
            }
            finally { h.Dispose(); }

            // C53's case (the lead's ruling 06:45 (5)): a cut line across BR-Chan's top's front, 4 points on the garment over +-0.5 at a quarter of its height: pieces 0
            (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                var kc = KeptParticles(h, k, key);
                float ymin = float.PositiveInfinity, ymax = float.NegativeInfinity;
                for (int i = 0; i < x.Length; i++) if (kc[i]) { ymin = Math.Min(ymin, x[i].y); ymax = Math.Max(ymax, x[i].y); }
                float y = ymin + (ymax - ymin) * 0.25f;
                int f0 = -1;
                for (int i = 0; i < x.Length; i++)
                {
                    if (!kc[i] || x[i].y < y) continue;
                    if (f0 < 0 || Vector3.Dot(x[i], fwd) > Vector3.Dot(x[f0], fwd) || (Vector3.Dot(x[i], fwd) == Vector3.Dot(x[f0], fwd) && Vector3.Dot(x[i], right) < Vector3.Dot(x[f0], right))) f0 = i;
                }
                var at = x[f0];
                var line = new List<Vector3>();
                for (int j = 0; j < 4; j++)
                {
                    float px = Vector3.Dot(at, right) - 0.5f + 1.0f * j / 3f;
                    int best = -1;
                    float bd = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++)
                    {
                        if (!kc[i] || Math.Abs(x[i].y - at.y) >= 0.3f || Vector3.Dot(x[i], fwd) <= Vector3.Dot(at, fwd) - 0.6f) continue;
                        float d = Math.Abs(Vector3.Dot(x[i], right) - px);
                        if (d < bd) { bd = d; best = i; }
                    }
                    if (best >= 0) line.Add(x[best]);
                }
                var pre = PreOf(h, k, key);
                var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = line }, "Cut cloth");
                CheckV("OT6 (C53's line on the top's front): the cut ran", run.ErrorCode == null && run.Session?.Clipped > 0, $"run {run.ErrorCode} {run.Error}; clipped {run.Session?.Clipped}, pieces {run.Session?.Pieces}, points {line.Count}");
                TearReport(h, k, key, "OT6 (C53's line on the top's front)", PolyLength(line), pre, run.Session);
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT7", "cloth.cut hole radius 0.2 on the top's back: removed > 0, OM10's rule on the garment", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, _) = Axes(h, k);
                var kc = KeptParticles(h, k, key);
                var cen = Vector3.zero;
                int ncen = 0;
                for (int i = 0; i < x.Length; i++) if (kc[i]) { cen += x[i]; ncen++; }
                cen /= Math.Max(1, ncen);
                int c = 0;
                float best = float.PositiveInfinity;
                for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - cen.y) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f < best) { best = f; c = i; } }
                var at = x[c];
                var pre = PreOf(h, k, key);
                var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Hole, At = at, Points = new List<Vector3> { at }, Radius = 0.2f, Seed = 11 }, "Hole");
                var s = run.Session;
                var inst = Inst(h, k, key);
                var w = RenderHere(h, k, key);
                float3 hc = ClothTearLast.HoleCentre, ha = ClothTearLast.HoleAxis;
                float hr = ClothTearLast.HoleRadius, hin = ClothTearLast.HoleIn, hout = ClothTearLast.HoleOut;
                int inside = 0;
                float nearest = float.PositiveInfinity;
                var idx = inst.SourceIndices;
                for (int t = 0; t + 2 < idx.Length; t += 3)
                {
                    float3 q = (float3)((w[idx[t]] + w[idx[t + 1]] + w[idx[t + 2]]) / 3f) - hc;
                    float along = math.dot(q, ha), radial = math.length(q - along * ha);
                    if (along > hout || along < -hin) continue;
                    nearest = Math.Min(nearest, radial);
                    if (radial < hr) inside++;
                }
                // the layers opened: the islands (before the hole) of the triangles it removed or clipped
                var d = DrapeOf(h, k, key);
                var op = d?.Tear?.Operations.LastOrDefault();
                var flat = new List<int>();
                foreach (var sm in inst.SourceArrays.SubMeshes) flat.AddRange(sm);
                var opened = new SortedSet<int>();
                if (op != null && inst.Torn != null)
                    foreach (var ch in op.Triangles)
                    {
                        if (ch.Action != ClothTriangleChange.Remove) continue;
                        int st = inst.Torn.ParentOf(ch.Triangle);
                        if (st >= 0 && 3 * st < flat.Count) { int sp = inst.SourceGraph.Weld[flat[3 * st]]; if (sp >= 0 && sp < pre.Island.Length) opened.Add(pre.Island[sp]); }
                    }
                Info($"OT7{variantTag}: the cylinder: axis {V((Vector3)ha)}, radius {F(hr, 3)}, reach {F(-hin, 3)} to +{F(hout, 3)}; the layers opened (islands) {string.Join(",", opened)}; operations {inst.TearOperations}, pieces {inst.PieceSets.Count}; {inst.LastTearStats}");
                CheckV("OT7: the hole is one operation and removed triangles; every layer under it open: no drawn triangle has its centroid inside the cylinder (positions after the relax); kind hole, seed 11, radius 0.2 in the log",
                      run.ErrorCode == null && s.Removed > 0 && inst.TearOperations == 1 && inside == 0 && op != null && op.Kind == ClothTearOp.KindHole && op.Seed == 11 && op.Radius == 0.2f,
                      $"run {run.ErrorCode} {run.Error}; removed {s?.Removed}, clipped {s?.Clipped}, added {s?.Added}, pieces {s?.Pieces}; centroids inside {inside}, the nearest within the reach {F(nearest, 4)} (radius {F(hr, 3)}); layers opened {opened.Count}; entry «{Top(h)}»");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT8", "a closed cut makes a piece (the lead's rulings 13:0x and 13:3x: an octagon of radius 0.5 on BR-Chan's top's back): one operation; Detached; «Let it fall» drops it >= 1 while the rest moves <= its max distance; HERO107's arm-and-trunk section printed", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            // (report-only, R2e's e1diag kept measured) the closed section of the 10:19 plane round HERO107's arm and trunk, cut: printed, not judged
            {
                var (h, k, key) = TearTarget(true, "clothes:top", HeroTopRenderer, panel);
                try { Ot8HeroSection(h, k, key, panel); }
                finally { h.Dispose(); }
            }
            // the octagon (the lead's ruling 13:0x (b), its radius 0.5 by 13:3x): 8 points on the surface at radius OctR about OT7's place on BR-Chan's top's back (the kept particle
            // farthest back at the garment's mean height), in the plane across the back's outward direction, each moved to the nearest point of that island's
            // kept triangles; closed; no normal
            {
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    var x = Here(h, k, key);
                    var (fwd, _) = Axes(h, k);
                    var kc = KeptParticles(h, k, key);
                    var mc = Vector3.zero;
                    int nmc = 0;
                    for (int i = 0; i < x.Length; i++) if (kc[i]) { mc += x[i]; nmc++; }
                    mc /= Math.Max(1, nmc);
                    int c = 0;
                    float best = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - mc.y) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f < best) { best = f; c = i; } }
                    var at = x[c];
                    var g0 = Inst(h, k, key).Sim.Graph;
                    var isl = g0.Island.ToArray();
                    int island = isl[c];
                    float me = g0.MeanEdge;
                    var nrm = -fwd;
                    var e1 = Vector3.ProjectOnPlane(Vector3.up, nrm).normalized;
                    var e2 = Vector3.Cross(nrm, e1).normalized;
                    var tris = g0.Triangles.ToArray().Where(t => kc[t.x] && kc[t.y] && kc[t.z] && isl[t.x] == island && isl[t.y] == island && isl[t.z] == island).ToList();
                    var ring = new List<Vector3>();
                    var offs = new List<float>();
                    for (int j = 0; j < 8; j++)
                    {
                        var q = at + OctR * (Mathf.Cos(j * Mathf.PI / 4f) * e1 + Mathf.Sin(j * Mathf.PI / 4f) * e2);
                        var p = q;
                        float bd = float.PositiveInfinity;
                        foreach (var t in tris)
                        {
                            var cp = ClosestOnTri(q, x[t.x], x[t.y], x[t.z]);
                            float d = (cp - q).sqrMagnitude;
                            if (d < bd) { bd = d; p = cp; }
                        }
                        ring.Add(p);
                        offs.Add(Mathf.Sqrt(bd));
                    }
                    ring.Add(ring[0]);
                    // the particles inside the octagon less one mean edge (in the plane across the back; within 0.35 of it in depth): the island's kept ones
                    float apo = OctR * Mathf.Cos(Mathf.PI / 8f) - me;
                    bool Inside(Vector3 v)
                    {
                        var r = v - at;
                        if (Math.Abs(Vector3.Dot(r, nrm)) > 0.35f) return false;
                        float u = Vector3.Dot(r, e1), w = Vector3.Dot(r, e2);
                        for (int j = 0; j < 8; j++) { float a = (j + 0.5f) * Mathf.PI / 4f; if (u * Mathf.Cos(a) + w * Mathf.Sin(a) > apo) return false; }
                        return true;
                    }
                    var inside = Enumerable.Range(0, x.Length).Where(p => kc[p] && isl[p] == island && Inside(x[p])).ToList();
                    Info($"OT8{variantTag}: the octagon on the top's back: centre {V(at)} (particle {c}, island {island} of {isl.Count(v => v == island)} particles), outward {V(nrm)}, radius {F(OctR, 2)}, " +
                         $"the points moved onto the surface by {string.Join(" ", offs.Select(v => F(v, 3)))}, {F(PolyLength(ring), 3)} units around; mean edge {F(me, 3)}; inside less one mean edge " +
                         $"(apothem {F(apo, 3)}): {inside.Count} kept particles of the island, depth {F(inside.Select(p => Vector3.Dot(x[p] - at, nrm)).DefaultIfEmpty(0f).Min(), 3)}..{F(inside.Select(p => Vector3.Dot(x[p] - at, nrm)).DefaultIfEmpty(0f).Max(), 3)}");
                    var pre8 = PreOf(h, k, key);
                    int ops0 = DrapeOf(h, k, key)?.Tear?.Operations.Count ?? 0, undo0 = h.Session.Commands.UndoList.Count;
                    var run = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = ring }, "Cut cloth");
                    int ops1 = DrapeOf(h, k, key)?.Tear?.Operations.Count ?? 0, undo1 = h.Session.Commands.UndoList.Count;
                    var opL = DrapeOf(h, k, key)?.Tear?.Operations.LastOrDefault();
                    CheckV("OT8: the closed cut is one operation of kind cut, one entry «Cut cloth»", run.ErrorCode == null && ops1 - ops0 == 1 && opL != null && opL.Kind == ClothTearOp.KindCut && undo1 - undo0 == 1 && Top(h) == "Cut cloth",
                           $"run {run.ErrorCode} {run.Error}; operations {ops0} -> {ops1}, kind {opL?.Kind}, entries {undo0} -> {undo1}, top {Top(h)}");
                    var inst = Inst(h, k, key);
                    Measure($"OT8{variantTag}: the walk's components (09:00 (3), 10:19 (3)): {ClothTearLast.Components.Count} [{string.Join("; ", ClothTearLast.Components.Select(cm => $"island {cm.Island}: {cm.Triangles} triangles along {F(cm.From, 3)}-{F(cm.To, 3)}, depth {F(cm.Depth, 4)}, {cm.Seeds} seeds, stops: boundary {cm.Boundary}, removed {cm.Removed}, past the end {cm.PastEnd}, END {cm.End}, DEPTH {cm.DepthStop}, LATERAL {cm.Lateral}{(cm.Other > 0 ? ", other " + cm.Other : "")}"))}]; " +
                            $"samples {ClothTearLast.Line.Count}{(ClothTearLast.Closed ? " closed" : "")} over {F(ClothTearLast.Total, 3)} on islands {string.Join(",", ClothTearLast.SampleIsland)}, the normals' chain from sample {ClothTearLast.ChainStart}, field votes out {ClothTearLast.VotesOut} / in {ClothTearLast.VotesIn}; " +
                            $"valued particles {ClothTearLast.Valued}, crossed {ClothTearLast.Crossed}, seeds {ClothTearLast.Seeds}, walked {ClothTearLast.Walked}, ends {ClothTearLast.Ends}");
                    var pieces = h.Part.Pieces(k, key);
                    var sets = inst.PieceSets;
                    var comp = ClothTopology.Components(inst.Sim.Graph, out var compSizes);
                    Info($"OT8{variantTag}: after the cut: islands {inst.Sim.Graph.IslandCount}, components {string.Join(", ", compSizes)}, particles {inst.Sim.Graph.ParticleCount}, added {inst.AddedVertices}; {inst.LastTearStats}");
                    int mainComp = -1;
                    for (int ci = 0; ci < compSizes.Count; ci++) if (mainComp < 0 || compSizes[ci] > compSizes[mainComp]) mainComp = ci;
                    var freeSets = Enumerable.Range(0, sets.Count).Where(si => sets[si].All(p => p >= comp.Length || comp[p] != mainComp)).ToList();
                    var inFree = new HashSet<int>(freeSets.SelectMany(si => sets[si]));
                    var endIn = inside.Where(inFree.Contains).ToList();
                    var endSets = freeSets.Where(si => sets[si].Any(p => endIn.Contains(p))).ToList();
                    bool detached = endSets.Count > 0 && endSets.All(si => sets[si].All(p => inst.Sim.State.IsDetached(p)));
                    int lateral8 = ClothTearLast.Components.Where(cm => cm.Island == island).Sum(cm => cm.Lateral + cm.Other);
                    int lateralAll = ClothTearLast.Components.Sum(cm => cm.Lateral + cm.Other);
                    CheckV("OT8: the octagon cut its inside off (13:0x): no LATERAL stop on its island; of the island's kept particles inside the octagon less one mean edge, at least 90 % lie in pieces the rest of the garment does not contain, and those pieces are Detached (present: at least 8 such particles)",
                          run.ErrorCode == null && lateral8 == 0 && inside.Count >= 8 && endIn.Count >= 0.9 * inside.Count && detached,
                          $"LATERAL stops {lateral8} (all islands {lateralAll}); inside {inside.Count} particles, in pieces the rest does not contain {endIn.Count} (pieces {string.Join(", ", endSets.Select(si => sets[si].Length))}), detached {detached}; ends {ClothTearLast.Ends}; " +
                          $"clipped {run.Session?.Clipped}, splits {run.Session?.Splits}, pieces {string.Join("; ", pieces?.Select(p => p.Particles + " particles / " + p.Triangles + " triangles") ?? new string[0])}");
                    int ip = pre8.Island.Count(v => v == island);
                    var others = Enumerable.Range(0, sets.Count).Where(si => !endSets.Contains(si)).Select(si => sets[si].Length).ToList();
                    Measure($"OT8{variantTag}: other pieces (slivers, printed): {others.Count}: {string.Join(", ", others)} particles; the octagon's island {island} has {ip} particles; under 1 %: {others.Count(n => n < 0.01 * ip)}");
                    if (endIn.Count == 0) continue;
                    var endInSet = new HashSet<int>(endSets.SelectMany(si => sets[si]));
                    var anyPiece = new HashSet<int>(sets.SelectMany(set => set));
                    var before = Here(h, k, key);
                    var settle = h.Part.Settle(k, new[] { key }, null, ExecuteOptions.From(CommandSource.User));
                    h.Until(() => settle.Done, 180);
                    h.Rt.ApplyNow(); h.Frames(2);
                    var after = Here(h, k, key);
                    double drop = 0;
                    int pc = 0;
                    float restMax = 0f, strayMax = 0f;
                    var kept8 = KeptParticles(h, k, key);
                    for (int i = 0; i < before.Length && i < after.Length; i++)
                    {
                        if (endInSet.Contains(i)) { drop += before[i].y - after[i].y; pc++; }
                        else if (anyPiece.Contains(i)) continue;
                        else if (i < kept8.Length && kept8[i]) restMax = Math.Max(restMax, Vector3.Distance(before[i], after[i]));
                        else strayMax = Math.Max(strayMax, Vector3.Distance(before[i], after[i]));
                    }
                    Info("OT8: the strays' largest move " + F(strayMax, 4) + " (printed apart)" + variantTag);
                    float maxD = inst.Values.MaxDistance;
                    CheckV("OT8: «Let it fall» drops the cut-off piece >= 1 unit (mean over its particles) while the rest (the garment without any piece) moves <= its max distance",
                          settle.ErrorCode == null && pc > 0 && drop / pc >= 1.0 && restMax <= maxD + 1e-3f,
                          $"settle {settle.ErrorCode} {settle.Error}, steps {settle.Results.FirstOrDefault()?.Steps}; the piece's mean drop {F(drop / Math.Max(1, pc), 3)} over {pc} particles; the rest's largest move {F(restMax, 4)} (max distance {F(maxD, 3)})");
                }
                finally { h.Dispose(); }
            }
            }
            variantTag = "";
        });

        Group("OT9", "mending (the lead's terms 05:3x): «Mend the last tear», then «Mend all tears»: a block edit that takes tears away, moves nothing; one entry each; undo gives the torn mesh and drape back", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
            try
            {
                var inst = Inst(h, k, key);
                int n = inst.SourceVertexCount;
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                int c = 0;
                float best = float.NegativeInfinity;
                var kp = KeptParticles(h, k, key);
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                var tri0 = inst.Copy.triangles;
                var w0 = RenderHere(h, k, key);
                TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = new List<Vector3> { x[c] - right * 0.4f, x[c] + right * 0.4f } }, "Cut cloth");
                // the hole on the kept particle nearest 0.6 below the cut, in both variants (the lead's rulings 06:45 (6) and 07:1x (c))
                var below = x[c] + Vector3.down * 0.6f;
                int hb = c;
                float hd = float.PositiveInfinity;
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float dq = Vector3.Distance(x[i], below); if (dq < hd) { hd = dq; hb = i; } }
                var hrun = TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Hole, At = x[hb], Points = new List<Vector3> { x[hb] }, Radius = 0.15f }, "Hole");
                int ops0 = DrapeOf(h, k, key)?.Tear?.Operations.Count ?? 0;
                CheckV("OT9: the precondition: the cut and the hole are 2 operations of the log", ops0 == 2,
                      $"operations {ops0}; the hole at the particle {F(hd, 3)} from 0.6 below the cut: removed {hrun.Session?.Removed}, run {hrun.ErrorCode ?? "ok"}; {Inst(h, k, key).LastTearStats}");
                var ops = h.Ops;
                // «Mend the last tear»
                var dA = DrapeOf(h, k, key);
                int opsA = dA?.Tear?.Operations.Count ?? 0;
                var offA = dA != null && dA.Tear != null ? ClothTearLog.TornOffsets(dA) : null;
                ulong copyA = MeshHash(Inst(h, k, key).Copy);
                string drapeA = BlockOf(h, k).Find(key)?.Drape ?? "-";
                int u0 = h.Session.Commands.UndoList.Count;
                var r1 = ops.UndressUntear(k, key.Part, key.Renderer, true, ExecuteOptions.From(CommandSource.User));
                h.Rt.ApplyNow(); h.Frames(2);
                var dB = DrapeOf(h, k, key);
                inst = Inst(h, k, key);
                int left1 = r1.Ok ? (int)r1.Value : -1;
                var offB = dB?.Tear != null ? ClothTearLog.TornOffsets(dB) : null;
                bool sec1 = dA != null && dB != null && Enumerable.Range(0, 3 * n).All(i => ClothTearLog.SameBits(dA.Offsets[i], dB.Offsets[i]));
                bool kept = offA != null && offB != null && offB.Length <= offA.Length && Enumerable.Range(0, offB.Length).All(i => ClothTearLog.SameBits(offA[i], offB[i]));
                bool digest = dB?.Tear != null && inst.Torn != null && inst.Torn.ComputeDigest().SequenceEqual(dB.Tear.Digest);
                bool entry1 = h.Session.Commands.UndoList.Count == u0 + 1 && Top(h) == "Mend tears";
                CheckV("OT9: «Mend the last tear»: one operation fewer, the rest replayed (its digest stored), section 1 and the remaining added offsets bit-equal to before the mend, one entry «Mend tears»",
                      r1.Ok && left1 == opsA - 1 && left1 >= 1 && sec1 && kept && digest && entry1,
                      $"{opsA} -> {left1} operations, section 1 {sec1}, the rest's offsets {kept} ({offB?.Length / 3} of {offA?.Length / 3}), digest {digest}, entries +{h.Session.Commands.UndoList.Count - u0} «{Top(h)}», {(r1.Ok ? "ok" : r1.Code + " " + r1.Message)}");
                h.Session.Commands.Undo();
                h.Rt.ApplyNow(); h.Frames(2);
                bool undo1 = MeshHash(Inst(h, k, key).Copy) == copyA && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drapeA;
                h.Session.Commands.Redo();
                h.Rt.ApplyNow(); h.Frames(2);
                // «Mend all tears»
                var dC = DrapeOf(h, k, key);
                ulong copyC = MeshHash(Inst(h, k, key).Copy);
                string drapeC = BlockOf(h, k).Find(key)?.Drape ?? "-";
                int u1 = h.Session.Commands.UndoList.Count;
                var r2 = ops.UndressUntear(k, key.Part, key.Renderer, false, ExecuteOptions.From(CommandSource.User));
                h.Rt.ApplyNow(); h.Frames(2);
                inst = Inst(h, k, key);
                var dD = DrapeOf(h, k, key);
                bool sec1b = dC != null && dD != null && Enumerable.Range(0, 3 * n).All(i => ClothTearLog.SameBits(dC.Offsets[i], dD.Offsets[i]));
                bool untorn = inst.Torn == null && inst.Copy.vertexCount == (inst.Doubled ? 2 * n : n) && inst.Copy.triangles.SequenceEqual(tri0) && dD != null && dD.Tear == null && dD.TearOffsets == null;
                bool entry2 = h.Session.Commands.UndoList.Count == u1 + 1 && Top(h) == "Mend tears";
                CheckV("OT9: «Mend all tears»: n vertices and the source's triangles, no log, section 1 bit-equal to before the mend, one entry «Mend tears»",
                      r2.Ok && untorn && sec1b && entry2, $"copy {inst.Copy.vertexCount} (n {n}), triangles as untorn {inst.Copy.triangles.SequenceEqual(tri0)}, log {dD?.Tear != null}, section 1 {sec1b}, entries +{h.Session.Commands.UndoList.Count - u1} «{Top(h)}», {(r2.Ok ? "ok" : r2.Code + " " + r2.Message)}");
                var w1 = RenderHere(h, k, key);
                var dist = new List<float>();
                for (int v = 0; v < n && v < w0.Length && v < w1.Length; v++) dist.Add(Vector3.Distance(w0[v], w1[v]));
                dist.Sort();
                Info($"OT9 (printed, not judged): each source vertex's distance from its place before the first tear: mean {F(dist.Average(), 4)}, p95 {F(dist[(int)(0.95 * (dist.Count - 1))], 4)}, max {F(dist[dist.Count - 1], 4)}");
                h.Session.Commands.Undo();
                h.Rt.ApplyNow(); h.Frames(2);
                bool undo2 = MeshHash(Inst(h, k, key).Copy) == copyC && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drapeC && Inst(h, k, key).Torn != null;
                CheckV("OT9: an undo of each mend gives the torn mesh and drape back bit for bit", undo1 && undo2, $"after «Mend the last» {undo1}, after «Mend all» {undo2}");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT11", "torn + double-sided: the copy has 2m vertices, the back from the front; saved and loaded: the same vertices, triangles and drape bit for bit; OS3", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
            try
            {
                TearValues(h, k, key, new { doubleSided = true });
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                int c = 0;
                float best = float.NegativeInfinity;
                var kp = KeptParticles(h, k, key);
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = new List<Vector3> { x[c] - right * 0.5f, x[c] + right * 0.5f } }, "Cut cloth");
                var inst = Inst(h, k, key);
                int m = inst.Torn?.VertexCount ?? 0;
                var v = inst.Copy.vertices;
                var nr = inst.Copy.normals;
                bool back = inst.Doubled && v.Length == 2 * m;
                for (int i = 0; i < m && back; i++) back &= nr[m + i] == -nr[i] && (v[m + i] - (v[i] - ClothMeshes.BackOffset * nr[i])).sqrMagnitude == 0f;
                CheckV("OT11: torn and double-sided: 2m vertices, each back vertex 0.0002 behind its front with the normal negated (present: added > 0)",
                      m > inst.SourceVertexCount && back, $"m {m} (n {inst.SourceVertexCount}), copy {v.Length}, back {back}");
                ulong copy0 = MeshHash(inst.Copy);
                var tri0 = inst.Copy.triangles;
                var d0 = DrapeOf(h, k, key);
                var off0 = ClothTearLog.TornOffsets(d0);
                string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_ot11", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "save")["path"];
                h.Ok(new { cmd = "scene.load", path }, "scene.load");
                h.Rt.ApplyNow(); h.Frames(3);
                var inst2 = h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Key.Equals(key));
                bool same = inst2 != null && inst2.Copy.vertexCount == v.Length && MeshHash(inst2.Copy) == copy0 && inst2.Copy.triangles.SequenceEqual(tri0);
                var d1 = inst2 != null ? DrapeOf(h, k, key) : null;
                var off1 = d1 != null ? ClothTearLog.TornOffsets(d1) : null;
                bool offs = off1 != null && off0.Length == off1.Length && Enumerable.Range(0, off0.Length).All(i => ClothTearLog.SameBits(off0[i], off1[i]));
                bool digest = d1?.Tear != null && d1.Tear.Digest.SequenceEqual(d0.Tear.Digest) && inst2.Torn != null && inst2.Torn.ComputeDigest().SequenceEqual(d0.Tear.Digest);
                CheckV("OS3 / OT11: loaded, the copy's vertices, normals, tangents and triangles bit-equal, the decoded offsets bit-equal, the digest equal",
                      same && offs && digest, $"copy {(inst2?.Copy.vertexCount ?? -1)}, mesh {(inst2 != null ? MeshHash(inst2.Copy) : 0):x16} vs {copy0:x16}, offsets {offs}, digest {digest}");
                // a log that does not replay (its digest changed): cloth.tearMismatch, the garment untorn with its n offsets
                var bad = DrapeOf(h, k, key);
                bad.Tear.Digest[0] ^= 0xff;
                Edit(h, k, b => { ClothEdits.StoreDrape(b.Find(key), bad, h.Rt.Model.File.Res); return null; });
                var inst3 = Inst(h, k, key);
                bool mismatch = inst3 != null && inst3.Torn == null && inst3.Findings.Any(f => f.StartsWith(ClothFindings.TearMismatch)) && inst3.Copy.vertexCount == (inst3.Doubled ? 2 : 1) * inst3.SourceVertexCount;
                CheckV("OS3: a log whose digest does not match: cloth.tearMismatch, the garment shows untorn (n vertices)", mismatch,
                      $"{string.Join("; ", inst3?.Findings ?? new List<string>())}; copy {inst3?.Copy.vertexCount}");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT13", "a torn garment: flaps' classification refused with the sentence; «Double-sided» works", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var kp = KeptParticles(h, k, key);
                int c = x.Length / 2;
                while (c < x.Length - 1 && !kp[c]) c++;
                TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Hole, At = x[c], Points = new List<Vector3> { x[c] }, Radius = 0.15f }, "Hole");
                var f = h.Part.Flaps(k, key);
                CheckV("OT13: flaps refused: bad_args «<renderer> is torn: remove inner flaps before tearing, or mend its tears first»",
                      f.Done && f.ErrorCode == CommandCodes.BadArgs && f.Error == key.Renderer + " is torn: remove inner flaps before tearing, or mend its tears first", $"{f.ErrorCode}: {f.Error}");
                int m = Inst(h, k, key).Torn?.VertexCount ?? 0;
                TearValues(h, k, key, new { doubleSided = true });
                var inst = Inst(h, k, key);
                CheckV("OT13: «Double-sided» on a torn garment: 2m vertices, still torn", inst.Torn != null && inst.Copy.vertexCount == 2 * m && m > 0, $"m {m}, copy {inst.Copy.vertexCount}");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OT14", "(report, to the lead) tearable drags of 1 and 3 units on both targets: splits, the longest tear path, pieces, the grabbed patch", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            foreach (var (top, dist) in new[] { (true, 1f), (true, 3f), (false, 1f), (false, 3f) })
            {
                var (h, k, key) = TearTarget(false, top ? "clothes:top" : "clothes:bottom", top ? TopRenderer : BottomRenderer, panel);
                try
                {
                    TearValues(h, k, key, new { tearable = true });
                    var b = S03Drag(h, k, key, top, dist, out int centre);
                    var run = TearRun(h, k, key, b, "Drag");
                    var s = run.Session;
                    var path = TearPath(h, k, key);
                    var inst = Inst(h, k, key);
                    bool grabbedPiece = inst.PieceSets.Any(set => set.Contains(centre));
                    Measure($"OT14{variantTag} {(top ? "BR-Chan's top" : "BR-Chan's bottom")} pulled {F(dist, 0)} unit(s): splits {s?.Splits}, skipped {s?.Skipped}, added {s?.Added}; the longest tear path {path.edges} edges, {F(path.units, 3)} units ({path.sets} paths); " +
                            $"pieces {inst.PieceSets.Count} ({string.Join(", ", inst.PieceSets.Select(p => p.Length))} particles); the grabbed patch (particle {centre}) in a piece: {grabbedPiece}; run {run.ErrorCode ?? "ok"}");
                    CheckV($"OT14 {(top ? "top" : "bottom")} {F(dist, 0)}: the run ended (report only)", run.Done, run.ErrorCode ?? "");
                }
                finally { h.Dispose(); }
            }
            }
            variantTag = "";
        });

        Group("OT2R", "(report, to the lead: the lead's ruling 06:45 (7)) S0-3's pulls of 0.5, 0.75 and 1.0 on both targets: the largest stretch ratio per step and the splits at the default limit 3", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            foreach (bool top in new[] { true, false })
            foreach (float dist in new[] { 0.5f, 0.75f, 1f })
            foreach (bool armed in new[] { false, true })
            {
                var (h, k, key) = TearTarget(false, top ? "clothes:top" : "clothes:bottom", top ? TopRenderer : BottomRenderer, panel);
                try
                {
                    if (armed) TearValues(h, k, key, new { tearable = true });
                    var perStep = new List<float>();
                    float worst = 0f;
                    int worstStep = 0, firstSplitStep = 0, p0 = Inst(h, k, key).Sim.Graph.ParticleCount;
                    string restFrom = "-", step1 = "-";
                    ClothPart.SessionStepProbe = (node, i, step) =>
                    {
                        if (node != k) return;
                        var g = i.Sim.Graph;
                        var st = i.Sim.State;
                        bool target = st.EdgeTarget.IsCreated && st.EdgeTarget.Length == g.Edges.Length;
                        float floor = ClothTear.MinRestOf(g);
                        restFrom = (target ? "the session's edge targets" : "the graph's rests") + ", at least half the median rest " + G(floor);
                        float mx = 0f;
                        int we = -1;
                        for (int e = 0; e < g.Edges.Length; e++)
                        {
                            float rest = target ? st.EdgeTarget[e] : g.EdgeRest[e];
                            if (!(rest > 0f)) continue;
                            rest = Math.Max(rest, floor);
                            int2 ed = g.Edges[e];
                            float r = math.distance(st.X[ed.x], st.X[ed.y]) / rest;
                            if (r > mx) { mx = r; we = e; }
                        }
                        if (step == 1 && we >= 0) step1 = WorstEdges(i, target, 5);
                        perStep.Add(mx);
                        if (mx > worst) { worst = mx; worstStep = step; }
                        if (firstSplitStep == 0 && g.ParticleCount > p0) firstSplitStep = step;
                    };
                    DrapeRun run;
                    try { run = TearRun(h, k, key, S03Drag(h, k, key, top, dist, out _), "Drag"); }
                    finally { ClothPart.SessionStepProbe = null; }
                    var s = run.Session;
                    Info($"DIAG OT2R{variantTag} {(top ? "top" : "bottom")} {F(dist, 2)} {(armed ? "armed" : "unarmed")}: {step1}");
                    var perPoint = new List<string>();
                    for (int q = 0; q < perStep.Count; q += 4) perPoint.Add(F(perStep.Skip(q).Take(4).Max(), 2));
                    Measure($"OT2R{variantTag} {(top ? "the top" : "the bottom")} pulled {F(dist, 2)} {(armed ? "tearable, limit 3" : "not tearable")}: the largest ratio {F(worst, 3)} at step {worstStep} of {perStep.Count} ({restFrom}); " +
                            $"per point (max of its 4 steps) {string.Join(" ", perPoint)}; splits {s?.Splits}, skipped {s?.Skipped}{(armed && firstSplitStep > 0 ? ", the first at step " + firstSplitStep : "")}; run {run.ErrorCode ?? "ok"}");
                    CheckV($"OT2R {(top ? "top" : "bottom")} {F(dist, 2)} {(armed ? "armed" : "unarmed")}: the run ended (report only)", run.Done && run.ErrorCode == null, run.ErrorCode ?? "");
                }
                finally { h.Dispose(); }
            }
            }
            variantTag = "";
        });

        Group("OT15", "a cut, a stroke or a hole that touches nothing makes nothing: no log operation, no entry, counts 0 (the lead's ruling 06:45 (4))", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                var kp = KeptParticles(h, k, key);
                int c = 0;
                float best = float.NegativeInfinity;
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                var far = x[c] + fwd * 1.0f;
                var cases = new (string name, DrapeBegin b, string label)[]
                {
                    ("a hole 1 unit in front of the garment", new DrapeBegin { Mode = DrapeModes.Hole, At = far, Points = new List<Vector3> { far }, Radius = 0.2f }, "Hole"),
                    ("a cut line 1 unit in front of the garment (its points farther than 0.5 from the cloth are dropped, the lead's 07:5x)", new DrapeBegin { Mode = DrapeModes.Cut, Points = new List<Vector3> { far - right * 0.3f, far + right * 0.3f } }, "Cut cloth"),
                    ("a cut line shorter than an edge (its points on one particle)", new DrapeBegin { Mode = DrapeModes.Cut, Points = new List<Vector3> { x[c], x[c] + right * 0.002f } }, "Cut cloth"),
                    ("a stroke shorter than an edge (its points on one particle)", new DrapeBegin { Mode = DrapeModes.Tear, Points = new List<Vector3> { x[c], x[c] + right * 0.002f }, Radius = 0.1f }, "Tear"),
                };
                foreach (var (name, b, label) in cases)
                {
                    int u0 = h.Session.Commands.UndoList.Count;
                    ulong copy0 = MeshHash(Inst(h, k, key).Copy);
                    string drape0 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                    var run = TearRun(h, k, key, b, label);
                    var s = run.Session;
                    var inst = Inst(h, k, key);
                    bool nothing = run.ErrorCode == null && s != null && !s.Committed && !s.Cancelled && s.Added == 0 && s.Clipped == 0 && s.Removed == 0 && s.Splits == 0 && s.Pieces == 0;
                    bool same = h.Session.Commands.UndoList.Count == u0 && MeshHash(inst.Copy) == copy0 && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drape0 && inst.Torn == null && inst.TearOperations == 0;
                    CheckV($"OT15: {name}: the run ends ok with clipped 0, removed 0, added 0, not committed; no operation, no entry, the copy and the drape as before", nothing && same,
                          $"run {run.ErrorCode ?? "ok"} {run.Error}; committed {s?.Committed}, cancelled {s?.Cancelled}, clipped {s?.Clipped}, removed {s?.Removed}, added {s?.Added}, splits {s?.Splits}; entries +{h.Session.Commands.UndoList.Count - u0}, copy same {MeshHash(inst.Copy) == copy0}, torn {inst.Torn != null}; {inst.LastTearStats}");
                }
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OU2", "a tear session's frames make no entry; its commit one; a cancel none; OU5 the entry counts the tear's sections", () =>
        {
            foreach (bool panel in Variants)
            {
            variantTag = panel ? " [" + VariantText(true) + "]" : "";
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                var x = Here(h, k, key);
                var (fwd, right) = Axes(h, k);
                int c = 0;
                float best = float.NegativeInfinity;
                var kp = KeptParticles(h, k, key);
                for (int i = 0; i < x.Length; i++) { if (!kp[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                int u0 = h.Session.Commands.UndoList.Count;
                // the tool's stroke: points over frames, then a cancel: no entry, the copy as before
                var o = ExecuteOptions.From(CommandSource.User);
                o.Label = "Tear";
                ulong copy0 = MeshHash(Inst(h, k, key).Copy);
                var run = h.Part.BeginSession(k, key, new DrapeBegin { Mode = DrapeModes.Tear, At = x[c], Radius = 0.1f }, o);
                h.Until(() => run.Done || h.Part.SessionPoint(k, x[c], 1f / 60f), 30);
                for (int i = 0; i < 10; i++) { h.Part.SessionPoint(k, x[c] + right * (0.06f * i), 1f / 60f); h.Frames(1); }
                int during = h.Session.Commands.UndoList.Count;
                int cancelled = h.Part.CancelSession(k);
                h.Until(() => run.Done, 10);
                h.Rt.ApplyNow(); h.Frames(2);
                int afterCancel = h.Session.Commands.UndoList.Count;
                bool noEntry = during == u0 && afterCancel == u0 && MeshHash(Inst(h, k, key).Copy) == copy0 && run.ErrorCode == ClothPart.Unavailable;
                // the same stroke released: one entry «Tear»
                var run2 = h.Part.BeginSession(k, key, new DrapeBegin { Mode = DrapeModes.Tear, At = x[c], Radius = 0.1f }, o);
                h.Until(() => run2.Done || h.Part.SessionPoint(k, x[c], 1f / 60f), 30);
                for (int i = 0; i < 10; i++) { h.Part.SessionPoint(k, x[c] + right * (0.06f * i), 1f / 60f); h.Frames(1); }
                int during2 = h.Session.Commands.UndoList.Count;
                h.Part.SessionRelease(k, true);
                h.Until(() => run2.Done, 60);
                h.Rt.ApplyNow(); h.Frames(2);
                int u2 = h.Session.Commands.UndoList.Count;
                CheckV("OU2: the stroke's frames make no entry, its cancel none (the copy as before), its release one «Tear» (present: splits > 0)",
                      noEntry && cancelled == 1 && during2 == u0 && u2 == u0 + 1 && Top(h) == "Tear" && run2.ErrorCode == null && (run2.Session?.Splits ?? 0) > 0,
                      $"cancel: entries {during}/{afterCancel} (before {u0}), copy same {noEntry}; release: entries {u2 - u0} «{Top(h)}», splits {run2.Session?.Splits}, run {run2.ErrorCode} {run2.Error}");
                var top = h.Session.Commands.UndoList[0];
                var d = DrapeOf(h, k, key);
                int full = d != null ? ClothBlobs.WriteDrape(d).Length : 0;
                var plain = d?.Clone();
                if (plain != null) { plain.Tear = null; plain.TearOffsets = null; }
                int without = plain != null ? ClothBlobs.WriteDrape(plain).Length : 0;
                CheckV("OU5: the entry's size counts the torn drape's blob with its sections 5 and 6 (present: a torn blob)",
                      top != null && d?.Tear != null && full > without && top.EstimatedBytes >= full, $"entry estimated bytes {top?.EstimatedBytes}, the drape {full} bytes, without sections 5 and 6 {without}");
            }
            finally { h.Dispose(); }
            }
            variantTag = "";
        });
    }
}
