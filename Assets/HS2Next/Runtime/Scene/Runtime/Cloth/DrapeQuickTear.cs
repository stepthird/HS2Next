// «Quick tear» (73f, from the owner's trial of 7.3): a tear look on a cloth garment in one click, as a Tear-mode session of the garment that places its own
// operations (StudioOps.UndressQuickTear begins it; the Drape panel's section «Undress, tear, grab» has the button). Since 7.3a the click makes a damage set at
// the record's amount or the garment's `damage` value (ClothDamage.cs); this file keeps 73f's shared rules:
//   where         on the islands whose drawn area is at least a quarter of the largest's, on the outer surface (the ray from the place along its normal,
//                 turned away from the body, meets no other triangle of the garment within 0.3 units), every point of a tear at least one mean edge from every boundary
//                 of the mesh as it stands (earlier tears included); a hole's centre at least its radius + one mean edge from a boundary, from this click's tears
//                 and from its other holes
//   drawn again   a tear whose walk stops for want of a value on its main touched island (the walk's terms, the lead's ruling 10:31), a tear or a hole that would
//                 cut off a part holding more than 1 % of an island's particles, one that touches nothing: at most 8 walked tries, then it is skipped (not
//                 replaced)
//   random        SplitMix64 from the click's seed, drawn in a fixed order; the same seed on the same garment gives the same operations, and the log keeps their
//                 resolved results, so a load replays them
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using Unity.Mathematics;

namespace HS2Next.Scenes.Runtime
{
    internal sealed partial class DrapeSession
    {
        /// <summary>«Quick tear»'s islands' share of the largest's area, the most an island may lose to a cut-off part, the outer surface's ray, the march's step along
        /// a tear (the sizes and counts are the damage set's: ClothDamage).</summary>
        internal const float QuickIslandShare = 0.25f, QuickCutOff = 0.01f, QuickCover = 0.3f, QuickMarchStep = 0.15f;

        QuickRng quickRng;
        readonly List<List<float3>> quickLines = new List<List<float3>>();
        readonly List<(float3 c, float r)> quickHoles = new List<(float3, float)>();

        // ------------------------------------------------------------ the garment as it stands

        /// <summary>The garment for one placement: drawn triangles (particles), their bounds and islands, the eligible ones, the boundary.</summary>
        sealed class QuickGeo
        {
            public float3[] X;
            public int3[] Tri;
            public float3[] Lo, Hi;
            public int[] Isl;
            public int[] Eligible;
            public float3[] BA, BB;
            public float Me;
            public readonly Dictionary<int, List<int>> ByIsland = new Dictionary<int, List<int>>();
        }

        QuickGeo QuickGeoNow()
        {
            var g = Target.Sim.Graph;
            var G = new QuickGeo { X = Target.Sim.State.X.ToArray(), Tri = g.Triangles.ToArray(), Me = math.max(1e-4f, g.MeanEdge) };
            int t = G.Tri.Length;
            G.Lo = new float3[t];
            G.Hi = new float3[t];
            G.Isl = new int[t];
            var area = new double[t];
            var islArea = new Dictionary<int, double>();
            var edges = new Dictionary<long, int>();
            long Key(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
            void Count(long e) => edges[e] = (edges.TryGetValue(e, out int n) ? n : 0) + 1;
            for (int i = 0; i < t; i++)
            {
                int3 c = G.Tri[i];
                float3 a = G.X[c.x], b = G.X[c.y], d = G.X[c.z];
                G.Lo[i] = math.min(a, math.min(b, d));
                G.Hi[i] = math.max(a, math.max(b, d));
                int isl = g.Island[c.x];
                G.Isl[i] = isl;
                area[i] = 0.5 * math.length(math.cross(b - a, d - a));
                if (isl >= 0)
                {
                    islArea[isl] = (islArea.TryGetValue(isl, out double s) ? s : 0.0) + area[i];
                    if (!G.ByIsland.TryGetValue(isl, out var l)) G.ByIsland[isl] = l = new List<int>();
                    l.Add(i);
                }
                Count(Key(c.x, c.y));
                Count(Key(c.y, c.z));
                Count(Key(c.z, c.x));
            }
            double largest = 0.0;
            foreach (var kv in islArea) largest = Math.Max(largest, kv.Value);
            var el = new List<int>();
            for (int i = 0; i < t; i++)
            {
                if (G.Isl[i] < 0 || !(area[i] > 1e-12) || islArea[G.Isl[i]] < QuickIslandShare * largest) continue;
                el.Add(i);
            }
            G.Eligible = el.ToArray();
            var ba = new List<float3>();
            var bb = new List<float3>();
            foreach (var kv in edges)
            {
                if (kv.Value != 1) continue;
                ba.Add(G.X[(int)(kv.Key >> 32)]);
                bb.Add(G.X[(int)(kv.Key & 0xffffffffL)]);
            }
            G.BA = ba.ToArray();
            G.BB = bb.ToArray();
            return G;
        }

        /// <summary>The place's outward normal (its triangle's, turned away from the body by the field's gradient) when no other triangle of the garment lies within
        /// <see cref="QuickCover"/> along it; false when one does, or the field gives no value there.</summary>
        bool QuickOuter(QuickGeo G, int tri, float3 p, out float3 n)
        {
            int3 c = G.Tri[tri];
            n = math.normalizesafe(math.cross(G.X[c.y] - G.X[c.x], G.X[c.z] - G.X[c.x]));
            if (!(math.lengthsq(n) > 0.5f)) return false;
            var f = In?.Field;
            if (f == null || !f.Sample(p, out _, out float3 gr)) return false;
            if (math.dot(gr, n) < 0f) n = -n;
            return OuterAt(G, p, n, c);
        }

        static bool RayHits(float3 o, float3 d, float len, float3 a, float3 b, float3 c)
        {
            float3 e1 = b - a, e2 = c - a, pv = math.cross(d, e2);
            float det = math.dot(e1, pv);
            if (math.abs(det) < 1e-12f) return false;
            float inv = 1f / det;
            float3 tv = o - a;
            float u = math.dot(tv, pv) * inv;
            if (u < 0f || u > 1f) return false;
            float3 qv = math.cross(tv, e1);
            float v = math.dot(d, qv) * inv;
            if (v < 0f || u + v > 1f) return false;
            float t = math.dot(e2, qv) * inv;
            return t >= 0f && t <= len;
        }

        /// <summary>The distance to the nearest boundary edge of the mesh as it stands (stops early below <paramref name="enough"/>).</summary>
        static float QuickToBoundary(QuickGeo G, float3 p, float enough)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < G.BA.Length; i++)
            {
                float d = ClothTopology.DistToSegment(p, G.BA[i], G.BB[i]);
                if (d < best) { best = d; if (best < enough) break; }
            }
            return best;
        }

        /// <summary>The nearest point on <paramref name="island"/>'s triangles (non-degenerate) and its triangle.</summary>
        static bool QuickProject(QuickGeo G, int island, float3 q, out float3 at, out int tri)
        {
            at = q;
            tri = -1;
            if (!G.ByIsland.TryGetValue(island, out var list)) return false;
            float bd = float.PositiveInfinity;
            foreach (int i in list)
            {
                float3 dq = math.max(math.max(G.Lo[i] - q, q - G.Hi[i]), float3.zero);
                if (math.lengthsq(dq) >= bd) continue;
                int3 c = G.Tri[i];
                float3 a = G.X[c.x], b = G.X[c.y], d = G.X[c.z];
                if (!(math.lengthsq(math.cross(b - a, d - a)) > 1e-20f)) continue;
                float3 p = ClothMath.ClosestOnTriangle(q, a, b, d, out _);
                float dd = math.distancesq(p, q);
                if (dd < bd) { bd = dd; at = p; tri = i; }
            }
            return tri >= 0;
        }

        /// <summary>The last walk's main touched island (the touched island with the most walked triangles, the lowest on a tie: UndressTest's OT5 / OT6 reading),
        /// its components and their stops for want of a value that are neither END nor DEPTH (LATERAL and other).</summary>
        static int QuickMainIsland(out int comps, out int noValue)
        {
            int main = -1, best = -1;
            foreach (int t in ClothTearLast.Touched)
            {
                int wc = ClothTearLast.WalkedPerIsland.TryGetValue(t, out int c) ? c : 0;
                if (wc > best) { best = wc; main = t; }
            }
            comps = noValue = 0;
            foreach (var c in ClothTearLast.Components)
            {
                if (c.Island != main) continue;
                comps++;
                noValue += c.Lateral + c.Other;
            }
            return main;
        }

        /// <summary>
        /// What a work would cut off, before it is applied: the components of the drawn triangles joined by the graph's attachments before and after it; per
        /// component before, the after components of its particles (a new particle by its first parent) - the one with the most particles goes on, the others are
        /// cut off. The largest share of one island's particles (drawn now) inside a cut-off part (0: none); <paramref name="parts"/> the parts cut off.
        /// </summary>
        float CutOffShare(ClothTearWork w, out int parts)
        {
            parts = 0;
            var g = Target.Sim.Graph;
            int nb = w.BaseParticles, n = w.Particles;
            var before = new int[nb];
            var after = new int[n];
            for (int i = 0; i < nb; i++) before[i] = i;
            for (int i = 0; i < n; i++) after[i] = i;
            int Find(int[] u, int i) { while (u[i] != i) { u[i] = u[u[i]]; i = u[i]; } return i; }
            void Join(int[] u, int a, int b) { a = Find(u, a); b = Find(u, b); if (a != b) { if (a < b) u[b] = a; else u[a] = b; } }
            var drawnBefore = new bool[nb];
            var tris = g.Triangles;
            for (int i = 0; i < tris.Length; i++)
            {
                int3 c = tris[i];
                Join(before, c.x, c.y);
                Join(before, c.y, c.z);
                drawnBefore[c.x] = drawnBefore[c.y] = drawnBefore[c.z] = true;
            }
            var att = g.Attach;
            for (int i = 0; i < att.Length; i++) { Join(before, att[i].x, att[i].y); Join(after, att[i].x, att[i].y); }
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            var drawn = new bool[n];
            foreach (var c in corners)
            {
                int a = w.R2P[c.x], b = w.R2P[c.y], d = w.R2P[c.z];
                Join(after, a, b);
                Join(after, b, d);
                drawn[a] = drawn[b] = drawn[d] = true;
            }
            int Anc(int p) { while (p >= nb) p = w.Parents[p - nb].a; return p; }
            var sizes = new Dictionary<(int b, int a), int>();
            for (int p = 0; p < n; p++)
            {
                if (!drawn[p]) continue;
                var k = (Find(before, Anc(p)), Find(after, p));
                sizes[k] = (sizes.TryGetValue(k, out int s) ? s : 0) + 1;
            }
            var goesOn = new Dictionary<int, (int a, int size)>();
            foreach (var kv in sizes)
                if (!goesOn.TryGetValue(kv.Key.b, out var cur) || kv.Value > cur.size || (kv.Value == cur.size && kv.Key.a < cur.a)) goesOn[kv.Key.b] = (kv.Key.a, kv.Value);
            var islN = new Dictionary<int, int>();
            for (int p = 0; p < nb; p++) if (drawnBefore[p]) islN[g.Island[p]] = (islN.TryGetValue(g.Island[p], out int c) ? c : 0) + 1;
            var cutPer = new Dictionary<(int a, int isl), int>();
            var cutComps = new HashSet<int>();
            for (int p = 0; p < n; p++)
            {
                if (!drawn[p]) continue;
                int b = Find(before, Anc(p)), a = Find(after, p);
                if (goesOn[b].a == a) continue;
                cutComps.Add(a);
                var k = (a, g.Island[Anc(p)]);
                cutPer[k] = (cutPer.TryGetValue(k, out int s) ? s : 0) + 1;
            }
            parts = cutComps.Count;
            float worst = 0f;
            foreach (var kv in cutPer)
            {
                int all = islN.TryGetValue(kv.Key.isl, out int c) ? c : 0;
                worst = Math.Max(worst, all > 0 ? kv.Value / (float)all : 1f);
            }
            return worst;
        }

        /// <summary>SplitMix64 (Steele, Lea and Flood 2014): «Quick tear»'s numbers from the click's seed, the same on every machine.</summary>
        struct QuickRng
        {
            ulong s;

            public QuickRng(uint seed) { s = 0x9E3779B97F4A7C15UL ^ seed; }

            public ulong Next()
            {
                unchecked
                {
                    s += 0x9E3779B97F4A7C15UL;
                    ulong z = s;
                    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                    z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                    return z ^ (z >> 31);
                }
            }

            /// <summary>Uniform in [0, 1).</summary>
            public double Next01() => (Next() >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
