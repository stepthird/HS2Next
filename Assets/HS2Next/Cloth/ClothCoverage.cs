// The body mask made from what the cloth covers. Per vertex of the masked mesh (the body, or the bra), skinned now: covered
// when the closest point on the source garment's triangles as they stand lies within the reach; the reveal is every vertex
// not covered, grown by one ring of the masked mesh (a vertex next to an uncovered one is revealed: at a cloth's edge skin
// is better than a hole). The texture: the masked mesh's triangles rastered in its UV set by edge functions (Pineda 1988)
// in double precision with the top-left rule, the reveal interpolated barycentrically, a texel revealed at 0.5 or more
// (any triangle over it may reveal it), then the revealed texels grown by a square of the given texels. Texel (x, y) is the
// row y from v = 0, its centre at ((x + 0.5) / width, (y + 0.5) / height). Burst jobs.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>What the per-vertex coverage found.</summary>
    public struct ClothCoverageStats
    {
        public int Vertices, Covered, Revealed;
        public double Ms;
    }

    /// <summary>What the raster did.</summary>
    public struct ClothRasterStats
    {
        public int Width, Height;
        /// <summary>Triangles rastered (degenerate ones in UV skipped).</summary>
        public int Triangles;
        /// <summary>Texels under at least one triangle, under two or more (UV overlaps).</summary>
        public int Covered, Overlap;
        /// <summary>Texels revealed by the raster, and after the growth.</summary>
        public int RevealedRaw, Revealed;
        public double Ms;
    }

    public static class ClothCoverage
    {
        /// <summary>The default reach (units).</summary>
        public const float DefaultReach = 0.15f;
        /// <summary>The default growth of the revealed texels (texels).</summary>
        public const int DefaultGrow = 2;
        /// <summary>A texel is revealed when the interpolated reveal reaches this.</summary>
        public const double RevealAt = 0.5;

        /// <summary>
        /// Per vertex of the masked mesh (<paramref name="masked"/>: world positions now; <paramref name="maskedIndices"/>: its
        /// triangles): <paramref name="covered"/> 1 when a point of the source triangles (<paramref name="source"/>,
        /// <paramref name="sourceIndices"/>; world) lies within <paramref name="reach"/>; <paramref name="reveal"/> 1 for every
        /// vertex not covered and every vertex of a triangle with an uncovered corner.
        /// </summary>
        public static ClothCoverageStats Covered(NativeArray<float3> masked, NativeArray<int> maskedIndices, NativeArray<float3> source, NativeArray<int> sourceIndices,
                                                 float reach, NativeArray<byte> covered, NativeArray<byte> reveal)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int nv = masked.Length;
            if (covered.Length != nv || reveal.Length != nv) throw new ArgumentException("coverage: " + covered.Length + " / " + reveal.Length + " for " + nv + " vertices");
            int ns = sourceIndices.Length / 3;
            var tris = new NativeArray<int3>(ns, Allocator.TempJob);
            var hash = new NativeArray<UnsafeList<int>>(2, Allocator.TempJob);
            var hashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.TempJob);
            var info = new NativeArray<float>(2, Allocator.TempJob);
            var counts = new NativeArray<int>(2, Allocator.TempJob);
            hash[0] = new UnsafeList<int>(64, Allocator.TempJob);
            hash[1] = new UnsafeList<int>(64, Allocator.TempJob);
            hashCell[0] = new UnsafeList<int3>(64, Allocator.TempJob);
            try
            {
                new SourceHashJob { Indices = sourceIndices, Positions = source, Tris = tris, Reach = reach, Hash = hash, HashCell = hashCell, Info = info }.Run();
                new CoveredJob { Masked = masked, Source = source, Tris = tris, Hash = hash, HashCell = hashCell, Info = info, Reach = reach, Covered = covered }.Schedule(nv, 256).Complete();
                new RevealJob { Indices = maskedIndices, Covered = covered, Reveal = reveal, Counts = counts }.Run();
                return new ClothCoverageStats { Vertices = nv, Covered = counts[0], Revealed = counts[1], Ms = sw.Elapsed.TotalMilliseconds };
            }
            finally
            {
                hash[0].Dispose(); hash[1].Dispose(); hashCell[0].Dispose();
                tris.Dispose(); hash.Dispose(); hashCell.Dispose(); info.Dispose(); counts.Dispose();
            }
        }

        /// <summary>
        /// (7.3a) <see cref="Covered"/> with the tear look's clause: q is the closest point of the source triangles within
        /// <paramref name="reach"/>; a vertex is covered when such a q exists and the look's distance at q, e(q) = min(d(q), min over its row's holes of
        /// (|p(q) - c| - r) / sigma) with d and p the barycentric interpolation of <paramref name="look"/> (per source vertex: rest xyz, edge distance), is at least its
        /// row's reach R (<paramref name="rowReach"/>); a source vertex of no row (<paramref name="lookRow"/> -1) draws no look (e = infinity).
        /// <paramref name="holes"/> holds every row's small holes (rest centre, radius), row k's at <paramref name="rowHoles"/>[k] (start, count), and
        /// <paramref name="holeScale"/> each hole's scale sigma (the lead's 19:53 ruling "small holes stay small": the caller's sigma = min(1, r / (2 ragged +
        /// frayWidth)) from the look values, so a hole's distance is normalized as the shader's; 1 keeps the unscaled distance).
        /// <paramref name="lookOnly"/> (the game's mask with a look, 11.2): a vertex with no source point within reach stays covered, so only the new clause reveals.
        /// <see cref="Covered"/> is not changed (a character without a look runs it).
        /// </summary>
        public static ClothCoverageStats CoveredLook(NativeArray<float3> masked, NativeArray<int> maskedIndices, NativeArray<float3> source, NativeArray<int> sourceIndices,
                                                     NativeArray<float4> look, NativeArray<int> lookRow, NativeArray<float4> holes, NativeArray<float> holeScale, NativeArray<int2> rowHoles,
                                                     NativeArray<float> rowReach, float reach, bool lookOnly, NativeArray<byte> covered, NativeArray<byte> reveal)
        {
            if (holeScale.Length != holes.Length) throw new ArgumentException("coverage: " + holeScale.Length + " hole scales for " + holes.Length + " holes");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int nv = masked.Length;
            if (covered.Length != nv || reveal.Length != nv) throw new ArgumentException("coverage: " + covered.Length + " / " + reveal.Length + " for " + nv + " vertices");
            if (look.Length != source.Length || lookRow.Length != source.Length) throw new ArgumentException("coverage: " + look.Length + " / " + lookRow.Length + " look values for " + source.Length + " source vertices");
            if (rowHoles.Length != rowReach.Length) throw new ArgumentException("coverage: " + rowHoles.Length + " hole ranges for " + rowReach.Length + " rows");
            int ns = sourceIndices.Length / 3;
            var tris = new NativeArray<int3>(ns, Allocator.TempJob);
            var hash = new NativeArray<UnsafeList<int>>(2, Allocator.TempJob);
            var hashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.TempJob);
            var info = new NativeArray<float>(2, Allocator.TempJob);
            var counts = new NativeArray<int>(2, Allocator.TempJob);
            hash[0] = new UnsafeList<int>(64, Allocator.TempJob);
            hash[1] = new UnsafeList<int>(64, Allocator.TempJob);
            hashCell[0] = new UnsafeList<int3>(64, Allocator.TempJob);
            try
            {
                new SourceHashJob { Indices = sourceIndices, Positions = source, Tris = tris, Reach = reach, Hash = hash, HashCell = hashCell, Info = info }.Run();
                new CoveredLookJob
                {
                    Masked = masked, Source = source, Tris = tris, Hash = hash, HashCell = hashCell, Info = info, Reach = reach, Look = look, LookRow = lookRow,
                    Holes = holes, HoleScale = holeScale, RowHoles = rowHoles, RowReach = rowReach, LookOnly = lookOnly, Covered = covered,
                }.Schedule(nv, 256).Complete();
                new RevealJob { Indices = maskedIndices, Covered = covered, Reveal = reveal, Counts = counts }.Run();
                return new ClothCoverageStats { Vertices = nv, Covered = counts[0], Revealed = counts[1], Ms = sw.Elapsed.TotalMilliseconds };
            }
            finally
            {
                hash[0].Dispose(); hash[1].Dispose(); hashCell[0].Dispose();
                tris.Dispose(); hash.Dispose(); hashCell.Dispose(); info.Dispose(); counts.Dispose();
            }
        }

        /// <summary>
        /// Rasters the masked mesh's triangles (<paramref name="indices"/>) in its UV set (<paramref name="uv"/>, per vertex) at
        /// <paramref name="width"/> x <paramref name="height"/> texels: <paramref name="revealed"/> (width x height, row y from
        /// v = 0) gets 1 where a triangle's barycentric reveal (<paramref name="reveal"/>, per vertex 0 or 1) reaches 0.5, then
        /// grown by <paramref name="grow"/> texels (a square). <paramref name="covers"/> (optional, the same size) gets the number
        /// of triangles over each texel (saturating at 255).
        /// </summary>
        public static ClothRasterStats Raster(NativeArray<float2> uv, NativeArray<int> indices, NativeArray<byte> reveal, int width, int height, int grow,
                                              NativeArray<byte> revealed, NativeArray<byte> covers)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (width <= 0 || height <= 0 || revealed.Length != width * height) throw new ArgumentException("raster: " + revealed.Length + " texels for " + width + " x " + height);
            if (reveal.Length != uv.Length) throw new ArgumentException("raster: " + reveal.Length + " reveal values for " + uv.Length + " vertices");
            bool countCovers = covers.IsCreated;
            if (countCovers && covers.Length != revealed.Length) throw new ArgumentException("raster: covers " + covers.Length + " for " + revealed.Length + " texels");
            var noCovers = countCovers ? default : new NativeArray<byte>(0, Allocator.TempJob);
            var raw = new NativeArray<byte>(revealed.Length, Allocator.TempJob);
            var tmp = new NativeArray<byte>(revealed.Length, Allocator.TempJob);
            var counts = new NativeArray<int>(4, Allocator.TempJob);
            try
            {
                new RasterJob { Uv = uv, Indices = indices, Reveal = reveal, W = width, H = height, Raw = raw, CountCovers = countCovers, Covers = countCovers ? covers : noCovers, Counts = counts }.Run();
                int r = math.max(0, grow);
                new RowMaxJob { In = raw, Out = tmp, W = width, R = r }.Schedule(height, 16).Complete();
                new ColumnMaxJob { In = tmp, Out = revealed, W = width, H = height, R = r }.Schedule(height, 16).Complete();
                int rawCount = 0, after = 0;
                for (int i = 0; i < raw.Length; i++) { rawCount += raw[i]; after += revealed[i]; }
                return new ClothRasterStats
                {
                    Width = width, Height = height, Triangles = counts[0], Covered = counts[1], Overlap = counts[2],
                    RevealedRaw = rawCount, Revealed = after, Ms = sw.Elapsed.TotalMilliseconds,
                };
            }
            finally { raw.Dispose(); tmp.Dispose(); counts.Dispose(); if (noCovers.IsCreated) noCovers.Dispose(); }
        }

        /// <summary>The edge function of the directed edge a → b at p: (b - a) × (p - a) (positive left of the edge).</summary>
        public static double Edge(double2 a, double2 b, double2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

        /// <summary>The top-left rule for a counter-clockwise triangle in texel space (y up): a texel centre exactly on an edge
        /// belongs to the triangle when the edge goes down, or is horizontal going left.</summary>
        public static bool TopLeft(double2 a, double2 b) => (b.y - a.y) < 0.0 || ((b.y - a.y) == 0.0 && (b.x - a.x) < 0.0);

        /// <summary>A UV in texel space: (u width, v height).</summary>
        public static double2 Texel(float2 uv, int width, int height) => new double2((double)uv.x * width, (double)uv.y * height);

        // ------------------------------------------------------------ jobs

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SourceHashJob : IJob
        {
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<float3> Positions;
            public NativeArray<int3> Tris;
            public float Reach;
            public NativeArray<UnsafeList<int>> Hash;
            public NativeArray<UnsafeList<int3>> HashCell;
            public NativeArray<float> Info;
            public void Execute()
            {
                double sum = 0; int ne = 0;
                for (int t = 0; t < Tris.Length; t++)
                {
                    int3 f = new int3(Indices[3 * t], Indices[3 * t + 1], Indices[3 * t + 2]);
                    Tris[t] = f;
                    float3 a = Positions[f.x], b = Positions[f.y], c = Positions[f.z];
                    sum += math.distance(a, b) + math.distance(b, c) + math.distance(c, a); ne += 3;
                }
                float cell = ne > 0 ? (float)(2.0 * sum / ne) : 1f;
                cell = math.max(cell, Reach);
                if (!(cell > 0f)) cell = 1f;
                Info[0] = cell;
                var start = Hash[0]; var entry = Hash[1]; var entryCell = HashCell[0];
                ClothCollision.BuildTriangleHash(Positions, Tris, cell, Reach, ref start, ref entry, ref entryCell, out int mask);
                Hash[0] = start; Hash[1] = entry; HashCell[0] = entryCell;
                Info[1] = mask;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct CoveredJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Masked, Source;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<UnsafeList<int>> Hash;
            [ReadOnly] public NativeArray<UnsafeList<int3>> HashCell;
            [ReadOnly] public NativeArray<float> Info;
            public float Reach;
            public NativeArray<byte> Covered;
            public void Execute(int v)
            {
                Covered[v] = 0;
                if (Tris.Length == 0) return;
                float cell = Info[0];
                int mask = (int)Info[1];
                var start = Hash[0]; var entry = Hash[1]; var cells = HashCell[0];
                float3 p = Masked[v];
                int3 c = (int3)math.floor(p / cell);
                int bk = ClothCollision.Bucket(c, mask);
                float r2 = Reach * Reach;
                for (int k = start[bk]; k < start[bk + 1]; k++)
                {
                    if (math.any(cells[k] != c)) continue;
                    int3 f = Tris[entry[k]];
                    float3 q = ClothMath.ClosestOnTriangle(p, Source[f.x], Source[f.y], Source[f.z], out _);
                    if (math.distancesq(p, q) <= r2) { Covered[v] = 1; return; }
                }
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct CoveredLookJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Masked, Source;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<UnsafeList<int>> Hash;
            [ReadOnly] public NativeArray<UnsafeList<int3>> HashCell;
            [ReadOnly] public NativeArray<float> Info;
            [ReadOnly] public NativeArray<float4> Look, Holes;
            [ReadOnly] public NativeArray<float> HoleScale;
            [ReadOnly] public NativeArray<int> LookRow;
            [ReadOnly] public NativeArray<int2> RowHoles;
            [ReadOnly] public NativeArray<float> RowReach;
            public float Reach;
            public bool LookOnly;
            public NativeArray<byte> Covered;
            public void Execute(int v)
            {
                Covered[v] = (byte)(LookOnly ? 1 : 0);
                if (Tris.Length == 0) return;
                float cell = Info[0];
                int mask = (int)Info[1];
                var start = Hash[0]; var entry = Hash[1]; var cells = HashCell[0];
                float3 p = Masked[v];
                int3 c = (int3)math.floor(p / cell);
                int bk = ClothCollision.Bucket(c, mask);
                float best = Reach * Reach;
                int bt = -1;
                float3 bb = default;
                for (int k = start[bk]; k < start[bk + 1]; k++)
                {
                    if (math.any(cells[k] != c)) continue;
                    int t = entry[k];
                    int3 f = Tris[t];
                    float3 q = ClothMath.ClosestOnTriangle(p, Source[f.x], Source[f.y], Source[f.z], out var bary);
                    float d2 = math.distancesq(p, q);
                    // the closest point: the first within reach, then any strictly closer (the hash's order is fixed)
                    if (bt < 0 ? d2 <= best : d2 < best) { best = d2; bt = t; bb = bary; }
                }
                if (bt < 0) return;
                int3 g = Tris[bt];
                int row = LookRow[g.x];
                if (row < 0) { Covered[v] = 1; return; }
                float4 la = Look[g.x], lb = Look[g.y], lc = Look[g.z];
                double e = bb.x * (double)la.w + bb.y * (double)lb.w + bb.z * (double)lc.w;
                double px = bb.x * (double)la.x + bb.y * (double)lb.x + bb.z * (double)lc.x;
                double py = bb.x * (double)la.y + bb.y * (double)lb.y + bb.z * (double)lc.y;
                double pz = bb.x * (double)la.z + bb.y * (double)lb.z + bb.z * (double)lc.z;
                int2 hr = RowHoles[row];
                for (int h = hr.x; h < hr.x + hr.y; h++)
                {
                    float4 o = Holes[h];
                    double dx = px - o.x, dy = py - o.y, dz = pz - o.z;
                    float s = HoleScale[h];
                    if (!(s > 0f)) continue;   // sigma 0 (r <= 0): no distance (S's HoleDistance: +inf)
                    e = math.min(e, (math.sqrt(dx * dx + dy * dy + dz * dz) - o.w) / s);
                }
                Covered[v] = (byte)(e >= RowReach[row] ? 1 : 0);
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RevealJob : IJob
        {
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<byte> Covered;
            public NativeArray<byte> Reveal;
            public NativeArray<int> Counts;
            public void Execute()
            {
                int nv = Covered.Length, covered = 0, revealed = 0;
                for (int v = 0; v < nv; v++) { Reveal[v] = (byte)(Covered[v] == 0 ? 1 : 0); covered += Covered[v]; }
                for (int t = 0; t + 2 < Indices.Length; t += 3)
                {
                    int a = Indices[t], b = Indices[t + 1], c = Indices[t + 2];
                    if (Covered[a] == 0 || Covered[b] == 0 || Covered[c] == 0) { Reveal[a] = 1; Reveal[b] = 1; Reveal[c] = 1; }
                }
                for (int v = 0; v < nv; v++) revealed += Reveal[v];
                Counts[0] = covered; Counts[1] = revealed;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RasterJob : IJob
        {
            [ReadOnly] public NativeArray<float2> Uv;
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<byte> Reveal;
            public int W, H;
            public NativeArray<byte> Raw;
            public bool CountCovers;
            public NativeArray<byte> Covers;
            public NativeArray<int> Counts;

            public void Execute()
            {
                int triangles = 0;
                for (int t = 0; t + 2 < Indices.Length; t += 3)
                {
                    int ia = Indices[t], ib = Indices[t + 1], ic = Indices[t + 2];
                    double ra = Reveal[ia], rb = Reveal[ib], rc = Reveal[ic];
                    if (!CountCovers && ra == 0.0 && rb == 0.0 && rc == 0.0) continue;
                    double2 a = Texel(Uv[ia], W, H), b = Texel(Uv[ib], W, H), c = Texel(Uv[ic], W, H);
                    double area = Edge(a, b, c);
                    if (area == 0.0 || double.IsNaN(area)) continue;
                    if (area < 0.0) { double2 sb = b; b = c; c = sb; double sr = rb; rb = rc; rc = sr; area = -area; }
                    triangles++;
                    bool tlAB = TopLeft(a, b), tlBC = TopLeft(b, c), tlCA = TopLeft(c, a);
                    double minX = math.min(a.x, math.min(b.x, c.x)), maxX = math.max(a.x, math.max(b.x, c.x));
                    double minY = math.min(a.y, math.min(b.y, c.y)), maxY = math.max(a.y, math.max(b.y, c.y));
                    int x0 = (int)math.min(W, math.max(0.0, math.ceil(minX - 0.5))), x1 = (int)math.max(-1.0, math.min(W - 1.0, math.floor(maxX - 0.5)));
                    int y0 = (int)math.min(H, math.max(0.0, math.ceil(minY - 0.5))), y1 = (int)math.max(-1.0, math.min(H - 1.0, math.floor(maxY - 0.5)));
                    bool all = ra != 0.0 && rb != 0.0 && rc != 0.0;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var p = new double2(x + 0.5, y + 0.5);
                            double eab = Edge(a, b, p), ebc = Edge(b, c, p), eca = Edge(c, a, p);
                            if (!(eab > 0.0 || (eab == 0.0 && tlAB))) continue;
                            if (!(ebc > 0.0 || (ebc == 0.0 && tlBC))) continue;
                            if (!(eca > 0.0 || (eca == 0.0 && tlCA))) continue;
                            int i = y * W + x;
                            if (CountCovers && Covers[i] < 255) Covers[i] = (byte)(Covers[i] + 1);
                            if (Raw[i] != 0) continue;
                            if (all) { Raw[i] = 1; continue; }
                            double r = (ebc * ra + eca * rb + eab * rc) / area;
                            if (r >= RevealAt) Raw[i] = 1;
                        }
                }
                int covered = 0, overlap = 0;
                if (CountCovers) for (int i = 0; i < Covers.Length; i++) { if (Covers[i] >= 1) covered++; if (Covers[i] >= 2) overlap++; }
                Counts[0] = triangles; Counts[1] = covered; Counts[2] = overlap;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RowMaxJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> In;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Out;
            public int W, R;
            public void Execute(int y)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    byte m = 0;
                    int a = math.max(0, x - R), b = math.min(W - 1, x + R);
                    for (int k = a; k <= b && m == 0; k++) m = In[row + k];
                    Out[row + x] = m;
                }
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ColumnMaxJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> In;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Out;
            public int W, H, R;
            public void Execute(int y)
            {
                int a = math.max(0, y - R), b = math.min(H - 1, y + R);
                for (int x = 0; x < W; x++)
                {
                    byte m = 0;
                    for (int k = a; k <= b && m == 0; k++) m = In[k * W + x];
                    Out[y * W + x] = m;
                }
            }
        }
    }
}
