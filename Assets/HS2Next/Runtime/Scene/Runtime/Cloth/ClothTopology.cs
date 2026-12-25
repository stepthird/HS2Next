// Tears at run time (7.3): an instance's torn topology, its pieces, the split, the cut and the hole.
//   one arithmetic   an operation is resolved here (split planes, the clip's crossings as (a, b, t) with t cast to f32, the triangle changes by stable id), then
//                    appended to the drape's log and applied with S's ClothTornMesh.Apply (ClothEdits.AppendTear): the mesh is built from the log, never from the
//                    clip's own attributes (the lead's ruling 02:32), so a load replays the bits the user saw
//   the weld         the graph of a torn garment takes its particles from the caller (the lead's ruling 04:51): the source vertices keep the untorn graph's
//                    particles, an added split vertex of operation k is one new particle per (k, parent particle), an edge vertex one per (k, particle pair); the
//                    island attachments are the untorn graph's own, so a piece a tear made gets none
//   pieces           the islands of the torn graph joined through its attachments; the component with the most particles is the garment; every other component
//                    holding a particle that came from the untorn garment's own component is a piece (Detached); small islands that were separate before the tear
//                    (a decoration following the skin) stay as they were (K's note)
//   a line's cut     ClothCutLine (the lead's rulings 09:00 and 09:14): the line on the touched islands' surface, one blended value per particle, the crossed
//                    triangles walked from the seeds, the walked set clipped at the linear zero of its corners' values
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Cut;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>(7.3) A piece of a torn garment (spec 8.6 with K's note, see ClothTopology.PiecesOf): a component of the torn graph other than the one with the
    /// most particles, holding a particle that came from the untorn garment's own component.</summary>
    public sealed class DrapePiece
    {
        public int Index;
        public int Particles, Triangles;
    }

    public sealed partial class ClothPart
    {
        /// <summary>The instance's pieces (spec 8.6), by their lowest particle; empty when none; null when no instance is built.</summary>
        public List<DrapePiece> Pieces(string nodeId, ClothGarmentKey key)
        {
            var i = InstanceOf(nodeId, key);
            return i?.PieceRows();
        }

        /// <summary>The world positions now of a piece's particles (U's outline, spec 16.3); null when there is no such piece.</summary>
        public Vector3[] PieceParticles(string nodeId, ClothGarmentKey key, int index)
        {
            var i = InstanceOf(nodeId, key);
            if (i?.Sim == null || index < 0 || index >= i.PieceSets.Count) return null;
            var set = i.PieceSets[index];
            var x = new NativeArray<float3>(i.Sim.Graph.ParticleCount, Allocator.TempJob);
            try
            {
                i.WorldNow(x);
                var r = new Vector3[set.Length];
                for (int k = 0; k < set.Length; k++) r[k] = x[set[k]];
                return r;
            }
            finally { x.Dispose(); }
        }

        /// <summary>The source arrays of a garment (spec 8.11 step 1: single-sided, n render vertices, bind space; S's ClothMeshArrays) for C's mend
        /// (ClothEdits.Untear); null when no instance is built.</summary>
        public ClothMeshArrays SourceMesh(string nodeId, ClothGarmentKey key)
        {
            var i = InstanceOf(nodeId, key);
            return i?.Source ? ClothTopology.ArraysOf(i.Source) : null;
        }
    }

    /// <summary>(7.3) One grown component of a line's walk (the lead's ruling 09:00 (3)): printed, and read by UndressTest's terms.</summary>
    public struct ClothCutComponent
    {
        /// <summary>The graph's island (before the cut) of its triangles.</summary>
        public int Island;
        public int Triangles, Seeds;
        /// <summary>Its extent along the line (its triangles' centroids' places) and its triangles' mean depth (the blended h of their centroids).</summary>
        public float From, To, Depth;
        /// <summary>Where its growth stopped (the lead's rulings 10:19 (3) and 10:31), per sign-change edge of its border: a mesh boundary, a removed (not
        /// drawn) neighbour, the growth's bound (the neighbour's centroid beyond one mean edge past an end); a neighbour corner without a value classed END (its
        /// best segment in the surface is the first or the last and its foot lies beyond that end), DEPTH (a segment holds it within R in the surface, its depth
        /// outside the window) or LATERAL (neither: the cut wandering away from the line); other.</summary>
        public int Boundary, Removed, PastEnd, End, DepthStop, Lateral, Other;
    }

    /// <summary>
    /// (7.3) The last tear, cut or hole's geometry and the walk's numbers (the lead's rulings 09:00 and 09:14), for UndressTest and the status; not saved, not
    /// read by the product.
    /// </summary>
    public static class ClothTearLast
    {
        /// <summary>The line's samples on the surface (world, the positions then); empty for a hole.</summary>
        public static readonly List<float3> Line = new List<float3>();
        /// <summary>Per sample its place along the line (arclength) and the side direction there (the mean of its segments' l, unit; toward f &gt; 0).</summary>
        public static readonly List<float> Along = new List<float>();
        public static readonly List<float3> Side = new List<float3>();
        /// <summary>The line is closed (its last sample is its first); its length.</summary>
        public static bool Closed;
        public static float Total;
        /// <summary>The touched islands (the graph's island ids before the cut).</summary>
        public static readonly List<int> Touched = new List<int>();
        public static float MeanEdge;
        /// <summary>The walk (09:00 (3)): particles with a value, crossed triangles, seeds, walked triangles; the components.</summary>
        public static int Valued, Crossed, Seeds, Walked;
        public static readonly List<ClothCutComponent> Components = new List<ClothCutComponent>();
        /// <summary>Per sample (10:19 (3)): its triangle's island, whether that triangle or one sharing a corner with it was walked, and in that walked
        /// triangle a corner with a positive value and one with a negative value joined by an edge ((-1, -1) when none).</summary>
        public static readonly List<int> SampleIsland = new List<int>();
        public static readonly List<bool> SampleCovered = new List<bool>();
        public static readonly List<int2> SamplePair = new List<int2>();
        /// <summary>The normals' chain (10:19 (1)): its start sample, the largest touched island, the field's votes out and in.</summary>
        public static int ChainStart, ChainIsland, VotesOut, VotesIn;
        /// <summary>A hole: its centre, its axis (away from the body), its radius and its reach along the axis, [-HoleIn, +HoleOut].</summary>
        public static float3 HoleCentre, HoleAxis;
        public static float HoleRadius, HoleIn, HoleOut;
        /// <summary>Per island (the graph's ids before the cut) its walked triangles (the main touched island has the most: 09:00 (4)).</summary>
        public static readonly Dictionary<int, int> WalkedPerIsland = new Dictionary<int, int>();
        /// <summary>The clip's edge vertices left whole on a triangle that is not walked (where the cut stops; a closed ring: 0).</summary>
        public static int Ends;
        /// <summary>The line's middle (half its length along it), the depth axis there (away from the body) and the inward reach there (07:36).</summary>
        public static float3 MidPoint, MidAxis;
        public static float MidIn;

        public static void Clear()
        {
            WalkedPerIsland.Clear(); Ends = 0; MidPoint = MidAxis = float3.zero; MidIn = 0f;
            Line.Clear(); Along.Clear(); Side.Clear(); Closed = false; Total = 0f; Touched.Clear(); MeanEdge = 0f;
            Valued = Crossed = Seeds = Walked = 0; Components.Clear();
            SampleIsland.Clear(); SampleCovered.Clear(); SamplePair.Clear(); ChainStart = ChainIsland = -1; VotesOut = VotesIn = 0;
            HoleCentre = HoleAxis = float3.zero; HoleRadius = HoleIn = HoleOut = 0f;
        }

        /// <summary>The walk in words (the session's stats line and UndressTest's prints).</summary>
        public static string WalkText()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var parts = new List<string>();
            foreach (var c in Components)
                parts.Add("island " + c.Island + ": " + c.Triangles + " triangles along " + c.From.ToString("0.000", inv) + "-" + c.To.ToString("0.000", inv) + ", depth " +
                          c.Depth.ToString("0.0000", inv) + ", " + c.Seeds + " seeds, stops: boundary " + c.Boundary + ", removed " + c.Removed + ", past the end " + c.PastEnd +
                          ", END " + c.End + ", DEPTH " + c.DepthStop + ", LATERAL " + c.Lateral + (c.Other > 0 ? ", other " + c.Other : ""));
            return Line.Count + " samples" + (Closed ? " (closed)" : "") + " " + Total.ToString("0.###", inv) + " units on the cloth (islands " + string.Join(",", SampleIsland) +
                   "; the normals' chain from sample " + ChainStart + " on island " + ChainIsland + ", field votes out " + VotesOut + " / in " + VotesIn + "); touched islands " + string.Join(",", Touched) +
                   "; valued particles " + Valued + ", crossed triangles " + Crossed + ", seeds " + Seeds + ", walked " + Walked + " in " + Components.Count + " component(s)" +
                   (parts.Count > 0 ? " [" + string.Join("; ", parts) + "]" : "");
        }
    }

    /// <summary>What a torn graph takes from the untorn one: its particles per source vertex, its attachments (the attached particle first) and per particle
    /// whether its component (islands joined by attachments) is the garment's own (the one with the most particles).</summary>
    public sealed class ClothSourceGraph
    {
        public int[] Weld;
        public int Particles;
        public int2[] Attach;
        public bool[] Main;
        public string Sig;
    }

    /// <summary>A mesh's arrays as the tear log reads them, the torn graph's weld, the pieces, and the resolution of the operations.</summary>
    public static class ClothTopology
    {
        /// <summary>The depth of a brush stroke's or a cut line's sheet and of a hole's cylinder, to each side of the touched surface along its normal (units;
        /// the lead's ruling 06:45 (2)).</summary>
        public const float TearDepth = 0.05f;
        /// <summary>The most a box or a hole's cylinder reaches inward, to the skin (units; the lead's ruling 07:36 (3)).</summary>
        public const float TearInMax = 0.3f;
        /// <summary>A stroke's or a cut line's given point farther than this from every kept particle is dropped, not moved onto the cloth (units; the lead's
        /// ruling 07:5x).</summary>
        public const float TearSnapReach = 0.5f;

        public static ClothMeshArrays ArraysOf(Mesh m)
        {
            int n = m.vertexCount;
            var a = new ClothMeshArrays { VertexCount = n };
            var v = m.vertices;
            a.Positions = new float[3 * n];
            for (int i = 0; i < n; i++) { a.Positions[3 * i] = v[i].x; a.Positions[3 * i + 1] = v[i].y; a.Positions[3 * i + 2] = v[i].z; }
            var nr = m.normals;
            if (nr.Length == n)
            {
                a.Normals = new float[3 * n];
                for (int i = 0; i < n; i++) { a.Normals[3 * i] = nr[i].x; a.Normals[3 * i + 1] = nr[i].y; a.Normals[3 * i + 2] = nr[i].z; }
            }
            var tg = m.tangents;
            if (tg.Length == n)
            {
                a.Tangents = new float[4 * n];
                for (int i = 0; i < n; i++) { a.Tangents[4 * i] = tg[i].x; a.Tangents[4 * i + 1] = tg[i].y; a.Tangents[4 * i + 2] = tg[i].z; a.Tangents[4 * i + 3] = tg[i].w; }
            }
            for (int c = 0; c < ClothMeshArrays.UvChannels; c++)
            {
                var attr = (UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0 + c);
                if (!m.HasVertexAttribute(attr)) continue;
                int dim = m.GetVertexAttributeDimension(attr);
                var l = new List<Vector4>();
                m.GetUVs(c, l);
                if (l.Count != n) continue;
                a.UvDims[c] = dim;
                var f = new float[dim * n];
                for (int i = 0; i < n; i++) for (int d = 0; d < dim; d++) f[dim * i + d] = l[i][d];
                a.Uvs[c] = f;
            }
            var col = m.colors32;
            if (col.Length == n)
            {
                a.Colors = new byte[4 * n];
                for (int i = 0; i < n; i++) { a.Colors[4 * i] = col[i].r; a.Colors[4 * i + 1] = col[i].g; a.Colors[4 * i + 2] = col[i].b; a.Colors[4 * i + 3] = col[i].a; }
            }
            var bpv = m.GetBonesPerVertex();
            var bw = m.GetAllBoneWeights();
            if (bpv.Length == n)
            {
                a.BonesPerVertex = bpv.ToArray();
                a.BoneIndices = new int[bw.Length];
                a.BoneWeights = new float[bw.Length];
                for (int i = 0; i < bw.Length; i++) { a.BoneIndices[i] = bw[i].boneIndex; a.BoneWeights[i] = bw[i].weight; }
            }
            for (int s = 0; s < m.subMeshCount; s++) a.SubMeshes.Add(m.GetTriangles(s));
            return a;
        }

        // ------------------------------------------------------------ the untorn graph's particles and attachments

        /// <summary>The caller's pairs that give a graph its own attachments back: each pair once per end the build flagged attached (that end first).</summary>
        public static int2[] OwnPairs(ClothGraph g)
        {
            var l = new List<int2>();
            for (int k = 0; k < g.Attach.Length; k++)
            {
                int2 p = g.Attach[k];
                if ((g.BuildFlags[p.x] & ClothFlags.IslandAttached) != 0) l.Add(new int2(p.x, p.y));
                if ((g.BuildFlags[p.y] & ClothFlags.IslandAttached) != 0) l.Add(new int2(p.y, p.x));
            }
            return l.ToArray();
        }

        /// <summary>The components of a graph's islands joined by its attachments: per particle its component (-1 for a stray) and the components' sizes.</summary>
        public static int[] Components(ClothGraph g, out List<int> sizes)
        {
            int n = g.ParticleCount;
            var parent = new int[Math.Max(1, g.IslandCount)];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            for (int k = 0; k < g.Attach.Length; k++)
            {
                int a = g.Island[g.Attach[k].x], b = g.Island[g.Attach[k].y];
                if (a < 0 || b < 0) continue;
                int ra = Find(a), rb = Find(b);
                if (ra != rb) { if (ra < rb) parent[rb] = ra; else parent[ra] = rb; }
            }
            var id = new Dictionary<int, int>();
            var comp = new int[n];
            sizes = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int isl = g.Island[i];
                if (isl < 0) { comp[i] = -1; continue; }
                int r = Find(isl);
                if (!id.TryGetValue(r, out int c)) { c = sizes.Count; id[r] = c; sizes.Add(0); }
                comp[i] = c;
                sizes[c]++;
            }
            return comp;
        }

        /// <summary>The untorn graph's particles per source vertex, its attachments and its garment component (the source graph of a torn build).</summary>
        public static ClothSourceGraph SourceGraphOf(ClothGraph g, string sig)
        {
            var comp = Components(g, out var sizes);
            int main = -1;
            for (int c = 0; c < sizes.Count; c++) if (main < 0 || sizes[c] > sizes[main]) main = c;
            var m = new bool[g.ParticleCount];
            for (int i = 0; i < m.Length; i++) m[i] = comp[i] >= 0 && comp[i] == main;
            return new ClothSourceGraph { Weld = g.RenderToParticle.ToArray(), Particles = g.ParticleCount, Attach = OwnPairs(g), Main = m, Sig = sig };
        }

        /// <summary>
        /// The torn graph's particle per render vertex (the lead's ruling 04:51): a source vertex its untorn particle; an added vertex of operation k one new
        /// particle per (k, parent particle) for a split and per (k, the two parents' particles) for an edge vertex, the new ids in the order of their first vertex.
        /// </summary>
        public static int[] WeldOf(ClothSourceGraph src, ClothTearLog log, ClothTornMesh torn)
        {
            return ClothLookDerive.WeldOf(src.Weld, log, torn, src.Particles);
        }

        /// <summary>
        /// The pieces of a torn graph (spec 8.6 with K's note): the components of its islands joined by its attachments; the one with the most particles is the
        /// garment; every other component holding a particle that descends (by its first parents) from a particle of the untorn garment's own component is a
        /// piece. Each piece's particles ascending; the pieces by their lowest particle.
        /// </summary>
        public static List<int[]> PiecesOf(ClothGraph g, ClothSourceGraph src, ClothTornMesh torn)
        {
            var res = new List<int[]>();
            if (torn == null || src == null) return res;
            var comp = Components(g, out var sizes);
            if (sizes.Count < 2) return res;
            int main = 0;
            for (int c = 1; c < sizes.Count; c++) if (sizes[c] > sizes[main]) main = c;
            var fromGarment = new bool[sizes.Count];
            for (int i = 0; i < g.ParticleCount; i++)
            {
                int c = comp[i];
                if (c < 0 || c == main || fromGarment[c]) continue;
                int root = torn.RootOf(g.ParticleVertex[i]);
                int sp = root < src.Weld.Length ? src.Weld[root] : -1;
                if (sp >= 0 && sp < src.Main.Length && src.Main[sp]) fromGarment[c] = true;
            }
            var sets = new Dictionary<int, List<int>>();
            var order = new List<int>();
            for (int i = 0; i < g.ParticleCount; i++)
            {
                int c = comp[i];
                if (c < 0 || c == main || !fromGarment[c]) continue;
                if (!sets.TryGetValue(c, out var l)) { l = new List<int>(); sets[c] = l; order.Add(c); }
                l.Add(i);
            }
            foreach (int c in order) res.Add(sets[c].ToArray());
            return res;
        }

        /// <summary>
        /// A torn graph's state from the state before the operation (spec 8.2: every particle keeps its position and values; a new one takes its parents' lerp of
        /// the anchors and frozen holds, its first parent's mass, max distance, flags (not grabbed) and contact reference, velocity 0); positions are the work's
        /// (after its open). The long-range attachments are built again when there were any; the edit targets sized (the session sets them each step).
        /// </summary>
        public static void CarryState(ClothState old, ClothState s, ClothGraph g, ClothGraph oldG, ClothTearWork w)
        {
            int n0 = old.Count, n = s.Count;
            bool hold = old.Hold.IsCreated && old.Hold.Length == n0 && n0 > 0;
            if (hold) { s.Hold.Dispose(); s.Hold = new NativeArray<float3>(n, Allocator.Persistent); }
            for (int k = 0; k < n; k++)
            {
                float3 x = w.X[k];
                if (k < n0)
                {
                    float3 dx = x - old.X[k];
                    s.X[k] = x; s.P[k] = old.P[k] + dx; s.X0[k] = old.X0[k] + dx; s.V[k] = old.V[k];
                    s.Anchor[k] = old.Anchor[k]; s.AnchorOut[k] = old.AnchorOut[k];
                    s.InvMass[k] = old.InvMass[k]; s.MaxDistance[k] = old.MaxDistance[k]; s.Flags[k] = old.Flags[k]; s.Sleep[k] = old.Sleep[k];
                    s.ContactTarget[k] = old.ContactTarget[k];
                    if (hold) s.Hold[k] = old.Hold[k];
                    continue;
                }
                var (a, b, t) = w.Parents[k - w.BaseParticles];
                int r = a;
                while (r >= n0) r = w.Parents[r - w.BaseParticles].a;
                float3 L(NativeArray<float3> q) => a == b ? q[a] : q[a] + (q[b] - q[a]) * t;
                s.X[k] = x; s.P[k] = x; s.X0[k] = x; s.V[k] = float3.zero;
                s.Anchor[k] = L(s.Anchor); s.AnchorOut[k] = L(s.AnchorOut);
                s.InvMass[k] = old.InvMass[r]; s.MaxDistance[k] = old.MaxDistance[r];
                s.Flags[k] = (byte)((old.Flags[r] & ~ClothFlags.Grabbed & ~ClothFlags.Asleep) | ClothFlags.Wake | (g.BuildFlags[k] & ClothFlags.Stray));
                s.Sleep[k] = 0;
                s.ContactTarget[k] = old.ContactTarget[r];
                if (hold) s.Hold[k] = L(s.Hold);
            }
            if (old.LongRangeCount > 0) s.BuildLongRange(g);
            s.EnsureEdit(g);
            // the island-attach targets of the pairs both graphs have (the untorn graph's own pairs)
            if (old.AttachTarget.Length == oldG.Attach.Length && oldG.Attach.Length > 0)
            {
                var at = new Dictionary<long, float>();
                for (int k = 0; k < oldG.Attach.Length; k++) at[((long)oldG.Attach[k].x << 32) | (uint)oldG.Attach[k].y] = old.AttachTarget[k];
                for (int k = 0; k < g.Attach.Length; k++)
                    if (at.TryGetValue(((long)g.Attach[k].x << 32) | (uint)g.Attach[k].y, out float v)) s.AttachTarget[k] = v;
            }
        }

        // ------------------------------------------------------------ helpers

        public static float DistToSegment(float3 p, float3 a, float3 b)
        {
            float3 ab = b - a;
            float l2 = math.lengthsq(ab);
            float t = l2 > 0f ? math.saturate(math.dot(p - a, ab) / l2) : 0f;
            return math.distance(p, a + ab * t);
        }

        // ------------------------------------------------------------ 7.3a: the ragged term of a damage set's paths

        /// <summary>(7.3a) The ragged term's tooth (in mean edges) and randomness on a damage set's tears and holes (spec 8.1: tooth 2 m, random 0.5).</summary>
        public const float RagToothEdges = 2f, RagRandom = 0.5f;

        /// <summary>(7.3a, spec 8.4) How far a flap's tongue reaches towards the hole's centre (a share of the radius) and how far it is folded out (degrees).</summary>
        public const double FlapReach = 0.55, FlapFoldDegrees = 35;

        /// <summary>(7.3a) The ragged term's amplitude A = 1.0 · m · (0.5 + amount), m the touched island's mean edge (units): spec 8.1's 0.3 gave a wander of a few
        /// millimetres (a lip at most 1.044 times its line), so the lead ruled 1.0 (2026-11-12).</summary>
        public static float RagAmplitude(float meanEdge, float amount) => 1.0f * meanEdge * (0.5f + amount);

        /// <summary>
        /// (7.3a, spec 8.1) 6.8's ragged term at place <paramref name="a"/> along a path: <see cref="CutRag.Rag"/>(a, 0) of face 0 of the operation's
        /// <paramref name="seed"/>, tooth <paramref name="tooth"/>, randomness <see cref="RagRandom"/>. With <paramref name="period"/> above 0 the path closes on
        /// itself (a hole's rim, a ring round a tube): over its last quarter the term blends into its value at the start (smoothstep), so it has no step where the
        /// path meets itself.
        /// </summary>
        public static double Rag(double a, uint seed, double amp, double tooth, double period = 0)
        {
            if (amp == 0) return 0;
            int fs = CutRag.FaceSeed(unchecked((int)seed), 0);
            if (!(period > 0)) return CutRag.Rag(a, 0, fs, amp, tooth, RagRandom);
            a %= period;
            if (a < 0) a += period;
            double r0 = CutRag.Rag(a, 0, fs, amp, tooth, RagRandom);
            double from = 0.75 * period;
            if (a <= from) return r0;
            double s = (a - from) / (period - from);
            s = s * s * (3 - 2 * s);
            return r0 + (CutRag.Rag(a - period, 0, fs, amp, tooth, RagRandom) - r0) * s;
        }

        /// <summary>(7.3a, spec 8.4) A flapped hole's radius at angle <paramref name="theta"/>: r · (1 − 0.55 · tri(k θ / 2π + φ)), tri the unit triangle wave
        /// (0 at the valleys, 1 at the tips), so <paramref name="k"/> tongues of cloth reach 55 % of the way to the centre. k 0: r.</summary>
        public static double FlapRadius(double r, double theta, int k, double phase)
        {
            if (k <= 0) return r;
            double t = k * theta / (2 * Math.PI) + phase;
            double f = t - Math.Floor(t);
            return r * (1 - FlapReach * (1 - Math.Abs(2 * f - 1)));
        }
    }

    /// <summary>
    /// One tear operation being resolved on a copy of the working mesh (its steps applied as they are decided, so the next step sees them), with the particles'
    /// positions now and a provisional particle per new vertex (the ids the torn graph's weld gives them). Its merged vertices and changes are the operation.
    /// </summary>
    public sealed class ClothTearWork
    {
        public readonly ClothTornMesh Mesh;
        readonly bool[] removedSource;
        /// <summary>Per render vertex its particle (provisional for the new ones).</summary>
        public readonly List<int> R2P = new List<int>();
        /// <summary>Per particle its position now (new ones: their parents' lerp, then the open).</summary>
        public readonly List<float3> X = new List<float3>();
        /// <summary>Per new particle (index − <see cref="BaseParticles"/>) its parents and parameter (a split: b = a, t = 0).</summary>
        public readonly List<(int a, int b, float t)> Parents = new List<(int, int, float)>();
        public readonly int BaseParticles, BaseVertices;
        public readonly List<ClothTearVertex> Vertices = new List<ClothTearVertex>();
        public readonly List<ClothTriangleChange> Changes = new List<ClothTriangleChange>();
        /// <summary>Particles split in this operation (each splits at most once; its copy is not split again).</summary>
        public readonly HashSet<int> Split = new HashSet<int>();
        /// <summary>The splits made: the parent particle, its copy, the plane's normal (the copy's side).</summary>
        public readonly List<(int parent, int copy, float3 n)> Pairs = new List<(int, int, float3)>();
        readonly Dictionary<(int, int), int> edgeParticle = new Dictionary<(int, int), int>();
        public int Clipped, Removed, Skipped;
        /// <summary>The last clip's edge vertices left whole: on a triangle that is not a candidate (the cut's ends), with cut pieces on one side only.</summary>
        public int Ends, OneSided;

        public ClothTearWork(ClothTornMesh working, bool[] removedSource, NativeArray<int> r2p, NativeArray<float3> x)
        {
            Mesh = working.Clone();
            this.removedSource = removedSource;
            for (int i = 0; i < r2p.Length; i++) R2P.Add(r2p[i]);
            for (int i = 0; i < x.Length; i++) X.Add(x[i]);
            BaseParticles = x.Length;
            BaseVertices = working.VertexCount;
            if (r2p.Length != BaseVertices) throw new InvalidOperationException("the graph maps " + r2p.Length + " render vertices, the torn mesh has " + BaseVertices);
        }

        public int Particles => X.Count;
        public bool Empty => Vertices.Count == 0 && Changes.Count == 0;

        /// <summary>The triangles drawn now (alive, their source parent not removed by the definition), in id order: ids, corners, submeshes.</summary>
        public void Drawn(List<int> ids, List<int3> corners)
        {
            ids.Clear();
            corners?.Clear();
            for (int t = 0; t < Mesh.TriangleTotal; t++)
            {
                if (!Mesh.IsAlive(t)) continue;
                int p = Mesh.ParentOf(t);
                if (removedSource != null && p < removedSource.Length && removedSource[p]) continue;
                ids.Add(t);
                corners?.Add(new int3(Mesh.Corner(t, 0), Mesh.Corner(t, 1), Mesh.Corner(t, 2)));
            }
        }

        void Apply(List<ClothTearVertex> vs, List<ClothTriangleChange> cs)
        {
            var op = new ClothTearOp { Kind = ClothTearOp.KindStretch, Vertices = vs, Triangles = cs };
            string why = Mesh.Apply(op);
            if (why != null) throw new InvalidOperationException("a tear step does not apply: " + why);
            Vertices.AddRange(vs);
            Changes.AddRange(cs);
        }

        int NewParticle(int a, int b, float t, float3 at)
        {
            int id = X.Count;
            X.Add(at);
            Parents.Add((a, b, t));
            return id;
        }

        /// <summary>The particle of an edge vertex on (pa, pb) at t (one per particle pair in an operation).</summary>
        int EdgeParticle(int pa, int pb, float t)
        {
            var key = (Math.Min(pa, pb), Math.Max(pa, pb));
            if (edgeParticle.TryGetValue(key, out int id)) return id;
            float3 at = X[pa] + (X[pb] - X[pa]) * t;
            id = NewParticle(pa, pb, t, at);
            edgeParticle[key] = id;
            return id;
        }

        /// <summary>The drawn triangles mapped to particles (the fans' input) with their ids.</summary>
        public NativeArray<int3> ParticleTriangles(List<int> ids, Allocator alloc)
        {
            var corners = new List<int3>();
            Drawn(ids, corners);
            var a = new NativeArray<int3>(corners.Count, alloc);
            for (int i = 0; i < corners.Count; i++) a[i] = new int3(R2P[corners[i].x], R2P[corners[i].y], R2P[corners[i].z]);
            return a;
        }

        public NativeArray<float3> Positions(Allocator alloc)
        {
            var a = new NativeArray<float3>(X.Count, alloc);
            for (int i = 0; i < X.Count; i++) a[i] = X[i];
            return a;
        }

        /// <summary>
        /// Particle <paramref name="p"/> split (Müller et al. 2007, the render mesh's form of spec 8.2): every render vertex of it used by a triangle of
        /// <paramref name="positive"/> (indices into <paramref name="ids"/>, ascending) is copied with all its attributes, in the order the triangles are visited,
        /// and those triangles re-pointed to the copies; the copies are one new particle at the parent's position. Returns the new particle.
        /// </summary>
        public int SplitParticle(int p, List<int> ids, List<int> positive, float3 n)
        {
            var vs = new List<ClothTearVertex>();
            var cs = new List<ClothTriangleChange>();
            var dupOf = new Dictionary<int, int>();
            int baseV = Mesh.VertexCount;
            int np = NewParticle(p, p, 0f, X[p]);
            foreach (int pi in positive)
            {
                int id = ids[pi];
                int c0 = Mesh.Corner(id, 0), c1 = Mesh.Corner(id, 1), c2 = Mesh.Corner(id, 2);
                bool any = false;
                int Map(int rv)
                {
                    if (R2P[rv] != p) return rv;
                    any = true;
                    if (!dupOf.TryGetValue(rv, out int d))
                    {
                        d = baseV + vs.Count;
                        vs.Add(ClothTearVertex.Split(rv));
                        dupOf[rv] = d;
                        R2P.Add(np);
                    }
                    return d;
                }
                int n0 = Map(c0), n1 = Map(c1), n2 = Map(c2);
                if (any) cs.Add(ClothTriangleChange.RepointOf(id, n0, n1, n2));
            }
            Apply(vs, cs);
            Split.Add(p);
            Split.Add(np);
            Pairs.Add((p, np, n));
            return np;
        }

        /// <summary>
        /// A stretch tear's candidates (the kernel's report, at most 8): each edge's split choice (spec 8.2) on the triangles drawn now; a candidate whose
        /// particle was split in this operation waits for the next step; one neither end of which divides its fan is skipped. The splits made.
        /// </summary>
        public int Stretch(IReadOnlyList<ClothTearCandidate> candidates, List<float3> splitAt, List<float3> pulls)
        {
            int made = 0;
            var ids = new List<int>();
            var positive = new List<int>();
            foreach (var c in candidates)
            {
                if (Split.Contains(c.A) || Split.Contains(c.B)) continue;
                var tris = ParticleTriangles(ids, Allocator.TempJob);
                var x = Positions(Allocator.TempJob);
                ClothSplitChoice ch;
                try
                {
                    var fans = ClothFans.Of(tris, X.Count);
                    ch = ClothTear.Choose(x, tris, fans, new int2(c.A, c.B), positive);
                }
                finally { tris.Dispose(); x.Dispose(); }
                if (ch.Skipped || ch.Vertex < 0) { Skipped++; continue; }
                if (Split.Contains(ch.Vertex)) continue;
                SplitParticle(ch.Vertex, ids, positive, ch.Pull);
                splitAt?.Add(X[ch.Vertex]);
                pulls?.Add(ch.Pull);
                made++;
            }
            return made;
        }

        /// <summary>
        /// (The «Tear» brush is a clip along its stroke since the lead's ruling 06:45 (1): DrapeSession.ClipLine; the split above is the stretch tear's only.)
        /// The clip of the drawn triangles <paramref name="candidate"/> picks by a sheet's value (6.8's CutClip with the sheet surface, spec 8.4 and 8.5): every
        /// crossing becomes an edge vertex (a, b, t) shared by the edge; a candidate that is cut is removed and its pieces appended; a drawn triangle that is not a
        /// candidate but holds a crossed edge gets the vertex too (across a seam of the render mesh its own vertex of the same particle; no T-junction: the cut ends
        /// there). <paramref name="hole"/>: the pieces on the back (f ≤ 0)
        /// are not appended (the hole); else the edge vertices that have cut pieces on both sides and lie on no other triangle are split, the back pieces taking
        /// the copies (the cut opens there). Returns the edge vertices made.
        /// </summary>
        public int Clip(Func<CutVec, double> value, Func<float3, bool> inRegion, bool hole, float3 openNormal) => Clip(value, inRegion, hole, _ => openNormal, null);

        /// <summary>The candidates of the last clip: by a corner in the region, by the sheet crossing them inside it (the lead's ruling 06:45 (3)).</summary>
        public int ByCorner, ByCrossing;

        /// <summary>
        /// The clip with the open's normal per copy (<paramref name="openAt"/> at the edge vertex's position) and, with <paramref name="crossesRegion"/>, a drawn
        /// triangle none of whose corners lies in the region but which the sheet crosses inside it (the crossing segment between its two edges' crossings, by the
        /// value's linear interpolation along each edge) also a candidate (the lead's ruling 06:45 (3)).
        /// </summary>
        public int Clip(Func<CutVec, double> value, Func<float3, bool> inRegion, bool hole, Func<float3, float3> openAt, Func<float3, float3, bool> crossesRegion)
        {
            var ids = new List<int>();
            var corners = new List<int3>();
            Drawn(ids, corners);
            var cand = new List<int>();
            ByCorner = ByCrossing = 0;
            var cp = new float3[3];
            for (int i = 0; i < ids.Count; i++)
            {
                int3 c = corners[i];
                if (inRegion(X[R2P[c.x]]) || inRegion(X[R2P[c.y]]) || inRegion(X[R2P[c.z]])) { cand.Add(i); ByCorner++; continue; }
                if (crossesRegion == null) continue;
                float3 x0 = X[R2P[c.x]], x1 = X[R2P[c.y]], x2 = X[R2P[c.z]];
                double f0 = value(new CutVec(x0.x, x0.y, x0.z)), f1 = value(new CutVec(x1.x, x1.y, x1.z)), f2 = value(new CutVec(x2.x, x2.y, x2.z));
                int nc = 0;
                void Edge(float3 xa, float3 xb, double fa, double fb)
                {
                    if (!((fa < 0 && fb > 0) || (fa > 0 && fb < 0)) || nc >= 3) return;
                    cp[nc++] = xa + (xb - xa) * (float)(fa / (fa - fb));
                }
                Edge(x0, x1, f0, f1); Edge(x1, x2, f1, f2); Edge(x2, x0, f2, f0);
                if (nc >= 2 && crossesRegion(cp[0], cp[1])) { cand.Add(i); ByCrossing++; }
            }
            if (cand.Count == 0) return 0;
            int made = ClipCore(ids, corners, cand, value, null, hole, openAt, out bool applied);
            if (!applied) return 0;
            return made;
        }

        /// <summary>
        /// (7.3, the lead's rulings 09:00 (3) and 09:14) A stroke's or a cut line's clip: the drawn triangles <paramref name="walked"/> (indices into
        /// <paramref name="ids"/> / <paramref name="corners"/>, as <see cref="Drawn"/> gave them) are clipped by the per-particle values
        /// <paramref name="particleValue"/> (never 0): CutClip is given each render vertex's value as its coordinate, so the new vertex of a crossed edge lies at the
        /// linear zero of its two corners' values, t = fa / (fa - fb) (OM6's path; CutClip and CutSurface unchanged); the new particle's position is its parents'
        /// interpolation as for every clip. The ends (a crossed edge shared with a triangle that is not walked: the vertex stays whole) and the split into two
        /// sides are the clip's own. Returns the edge vertices made.
        /// </summary>
        public int ClipWalked(List<int> ids, List<int3> corners, List<int> walked, double[] particleValue, Func<float3, float3> openAt)
        {
            ByCorner = ByCrossing = 0;
            if (walked == null || walked.Count == 0) return 0;
            ByCorner = walked.Count;
            return ClipCore(ids, corners, walked, null, particleValue, false, openAt, out _);
        }

        /// <summary>The clip of the candidates <paramref name="cand"/> (see <see cref="Clip(Func{CutVec, double}, Func{float3, bool}, bool, Func{float3, float3}, Func{float3, float3, bool})"/>):
        /// by <paramref name="value"/> at the particles' positions, or with <paramref name="particleValue"/> by each vertex's value given as its coordinate.
        /// <paramref name="applied"/>: the changes were applied to the working mesh (a line that made no edge vertex applies nothing).</summary>
        int ClipCore(List<int> ids, List<int3> corners, List<int> cand, Func<CutVec, double> value, double[] particleValue, bool hole, Func<float3, float3> openAt,
                     out bool applied)
        {
            applied = false;
            int m = Mesh.VertexCount;
            var cm = new CutMesh { VertexCount = m, Positions = new float[3 * m] };
            for (int v = 0; v < m; v++)
            {
                if (particleValue != null)
                {
                    int pv = R2P[v];
                    cm.Positions[3 * v] = pv < particleValue.Length ? (float)particleValue[pv] : 0f;
                    continue;
                }
                float3 p = X[R2P[v]];
                cm.Positions[3 * v] = p.x; cm.Positions[3 * v + 1] = p.y; cm.Positions[3 * v + 2] = p.z;
            }
            var subs = new List<CutSubMesh>(cand.Count);
            foreach (int i in cand) subs.Add(new CutSubMesh { Topology = CutTopology.Triangles, Indices = new[] { corners[i].x, corners[i].y, corners[i].z } });
            var verts = new CutVerts(cm, new CutPoser(CutXf.Identity));
            var res = CutClip.Run(verts, subs, CutSurface.Sheet(particleValue != null ? (Func<CutVec, double>)(q => q.X) : value));
            int made = verts.Count - m;
            if (made == 0 && !hole) return 0;
            // the edge vertices: (a, b, t) with t as f32, one particle per particle pair
            var vs = new List<ClothTearVertex>();
            var edgeOf = new Dictionary<(int, int), int>();
            // the same edge vertices by their particle pair: a neighbour across a seam of the render mesh holds the crossed particle edge on other render vertices
            var edgeOfParticle = new Dictionary<(int, int), List<(int x, int a, float t)>>();
            for (int k = 0; k < made; k++)
            {
                int a = verts.FromA[k], b = verts.FromB[k];
                float t = (float)verts.FromT[k];
                vs.Add(new ClothTearVertex(a, b, t));
                int pa = R2P[a], pb = R2P[b];
                R2P.Add(EdgeParticle(pa, pb, t));
                edgeOf[(Math.Min(a, b), Math.Max(a, b))] = m + k;
                var pk = (Math.Min(pa, pb), Math.Max(pa, pb));
                if (!edgeOfParticle.TryGetValue(pk, out var onPair)) edgeOfParticle[pk] = onPair = new List<(int, int, float)>(1);
                onPair.Add((m + k, a, t));
            }
            // which edge vertices lie on a triangle that is not a candidate (the cut's ends): those stay whole. A neighbour across a seam gets its own edge
            // vertex on its render vertices with the same particle (no T-junction there either), and the edge vertex it matches is an end
            var candSet = new HashSet<int>(cand);
            var fix = new List<(int id, List<int> poly)>();
            var onOther = new HashSet<int>();
            var seamVs = new List<ClothTearVertex>();
            var seamOf = new Dictionary<(int, int), int>();
            int EdgeVertexOn(int va, int vb)
            {
                var rk = (Math.Min(va, vb), Math.Max(va, vb));
                if (edgeOf.TryGetValue(rk, out int x)) { onOther.Add(x); return x; }
                if (seamOf.TryGetValue(rk, out int sx)) return sx;
                int qa = R2P[va], qb = R2P[vb];
                if (!edgeOfParticle.TryGetValue((Math.Min(qa, qb), Math.Max(qa, qb)), out var onPair)) return -1;
                foreach (var e in onPair) onOther.Add(e.x);
                var e0 = onPair[0];
                float t = qa == R2P[e0.a] ? e0.t : 1f - e0.t;
                int nv = m + made + seamVs.Count;
                seamVs.Add(new ClothTearVertex(va, vb, t));
                R2P.Add(EdgeParticle(qa, qb, t));
                seamOf[rk] = nv;
                return nv;
            }
            for (int i = 0; i < ids.Count && made > 0; i++)
            {
                if (candSet.Contains(i)) continue;
                int3 c = corners[i];
                int x0 = EdgeVertexOn(c.x, c.y), x1 = EdgeVertexOn(c.y, c.z), x2 = EdgeVertexOn(c.z, c.x);
                if (x0 < 0 && x1 < 0 && x2 < 0) continue;
                var poly = new List<int>(6) { c.x };
                if (x0 >= 0) poly.Add(x0);
                poly.Add(c.y);
                if (x1 >= 0) poly.Add(x1);
                poly.Add(c.z);
                if (x2 >= 0) poly.Add(x2);
                fix.Add((ids[i], poly));
            }
            vs.AddRange(seamVs);
            // the pieces of each candidate: front (f > 0) and back; a whole candidate stays as it is (a hole's whole back: removed)
            var front = new List<int[]>();
            var back = new List<int[]>();
            var sides = new Dictionary<int, int>();   // edge vertex -> 1 front, 2 back, 3 both
            for (int j = 0; j < cand.Count; j++)
            {
                var f = res.Regions[0][j].Indices;
                var bk = res.Regions[1][j].Indices;
                front.Add(f);
                back.Add(bk);
                foreach (int v in f) if (v >= m) sides[v] = (sides.TryGetValue(v, out int s0) ? s0 : 0) | 1;
                foreach (int v in bk) if (v >= m) sides[v] = (sides.TryGetValue(v, out int s1) ? s1 : 0) | 2;
            }
            // the copies: an edge vertex with pieces on both sides and on no other triangle (a line's cut, not a hole)
            var copyOf = new Dictionary<int, int>();
            var copyParticle = new Dictionary<int, int>();
            var copyVs = new List<ClothTearVertex>();
            for (int k = 0; k < made && !hole; k++)
            {
                int x = m + k;
                if (onOther.Contains(x)) { Ends++; continue; }
                if (!sides.TryGetValue(x, out int s) || s != 3) { OneSided++; continue; }
                copyOf[x] = m + made + seamVs.Count + copyVs.Count;
                copyVs.Add(ClothTearVertex.Split(x));
                // one copy particle per edge particle (the weld's key (operation, parent particle)); it takes the back, the parent keeps the front:
                // the open moves the back copy against the normal and the front parent along it (Pairs holds (moved against, moved along, n))
                int px = R2P[x];
                if (!copyParticle.TryGetValue(px, out int np))
                {
                    np = NewParticle(px, px, 0f, X[px]);
                    copyParticle[px] = np;
                    Split.Add(px);
                    Split.Add(np);
                    Pairs.Add((np, px, openAt(X[px])));
                }
                R2P.Add(np);
            }
            vs.AddRange(copyVs);
            // the changes in candidate order, then the ends
            var cs = new List<ClothTriangleChange>();
            for (int j = 0; j < cand.Count; j++)
            {
                int id = ids[cand[j]];
                int3 c = corners[cand[j]];
                var f = front[j];
                var bk = back[j];
                bool wholeFront = bk.Length == 0 && f.Length == 3 && f[0] == c.x && f[1] == c.y && f[2] == c.z;
                bool wholeBack = f.Length == 0 && bk.Length == 3 && bk[0] == c.x && bk[1] == c.y && bk[2] == c.z;
                if (wholeFront) continue;
                if (wholeBack && !hole) continue;
                int sub = Mesh.SubMeshOf(id);
                cs.Add(ClothTriangleChange.RemoveOf(id));
                if (wholeBack) { Removed++; continue; }
                Clipped++;
                for (int q = 0; q + 2 < f.Length; q += 3) cs.Add(ClothTriangleChange.AppendOf(id, f[q], f[q + 1], f[q + 2], sub));
                if (hole) continue;
                for (int q = 0; q + 2 < bk.Length; q += 3)
                {
                    int Map(int v) => copyOf.TryGetValue(v, out int d) ? d : v;
                    cs.Add(ClothTriangleChange.AppendOf(id, Map(bk[q]), Map(bk[q + 1]), Map(bk[q + 2]), sub));
                }
            }
            foreach (var (id, poly) in fix)
            {
                int sub = Mesh.SubMeshOf(id);
                cs.Add(ClothTriangleChange.RemoveOf(id));
                // fanned from the first inserted vertex, so no piece is degenerate
                int s0 = 0;
                while (poly[s0] < m) s0++;
                int k = poly.Count;
                for (int q = 1; q + 1 < k; q++) cs.Add(ClothTriangleChange.AppendOf(id, poly[s0], poly[(s0 + q) % k], poly[(s0 + q + 1) % k], sub));
            }
            Apply(vs, cs);
            applied = true;
            return made;
        }

        /// <summary>The open (spec 8.3, 8.4): each split's copy moved <paramref name="open"/> / 2 along its plane's normal and its parent the other way.</summary>
        public void Open(float open)
        {
            if (!(open > 0f)) return;
            foreach (var (parent, copy, n) in Pairs)
            {
                X[copy] = X[copy] + n * (0.5f * open);
                X[parent] = X[parent] - n * (0.5f * open);
            }
        }

        /// <summary>(7.3a, spec 9.7) Removes the live triangles <paramref name="triangles"/> (a torn-away piece: 7.3's kind remove, OB8's form), each a remove
        /// change, applied at once. Returns the triangles removed.</summary>
        public int RemoveTriangles(IEnumerable<int> triangles)
        {
            var cs = new List<ClothTriangleChange>();
            var seen = new HashSet<int>();
            foreach (int t in triangles) if (Mesh.IsAlive(t) && seen.Add(t)) cs.Add(ClothTriangleChange.RemoveOf(t));
            if (cs.Count == 0) return 0;
            Apply(new List<ClothTearVertex>(), cs);
            Removed += cs.Count;
            return cs.Count;
        }

        /// <summary>The operation: the merged vertices and changes with its kind, seed, pull and path.</summary>
        public ClothTearOp Op(byte kind, uint seed, float3 pull, List<float3> path, float radius)
        {
            var op = new ClothTearOp { Kind = kind, Seed = seed, Radius = radius, Vertices = new List<ClothTearVertex>(Vertices), Triangles = Changes.ConvertAll(c => c.Clone()) };
            op.Pull = new[] { pull.x, pull.y, pull.z };
            var p = new float[3 * (path?.Count ?? 0)];
            for (int i = 0; path != null && i < path.Count; i++) { p[3 * i] = path[i].x; p[3 * i + 1] = path[i].y; p[3 * i + 2] = path[i].z; }
            op.Path = p;
            return op;
        }
    }

    /// <summary>
    /// (7.3) A «Tear» stroke's or a «Cut» line's cut (the lead's rulings 09:00, 09:14 and 10:19; it replaces 4b's per-segment box and miter sectors; holes,
    /// tears by stretch, mending and the log are untouched):
    ///   the line on the surface  a given point's touched island is the island of its nearest kept particle (within TearSnapReach; farther points are dropped);
    ///                            the point, and the samples every mean edge along the chord between consecutive given points, are moved to the nearest point
    ///                            on the touched islands' triangles and carry that triangle's geometric normal; a sample closer than a quarter mean edge to
    ///                            the one before is dropped; a closed line repeats its first sample; the normals are chained along the line from its middle on
    ///                            the largest touched island, turned away from the body by the field's majority vote and smoothed once (10:19 (1))
    ///   one value per particle   per segment k (a_k -> a_k+1, direction d_k, normal n_k = the mean of its samples' normals, or the command's normal, made
    ///                            perpendicular to d_k and turned away from the body; side l_k = d_k x n_k): r_k the distance to the segment with the
    ///                            component along n_k removed, h_k the depth along n_k, f_k = (v - a_k) . l_k, the place along the line of the foot
    ///                            (unclamped on the first and last segment of an open line); weight (1 - r_k / R)^2 x g(h_k) within R = 2 mean edges, g the
    ///                            09:14 depth falloff; f, h and t the weighted means; no weight: no value; |f| &lt; 1e-6 counts as +1e-6
    ///   the walk                 crossed triangles (three values, both signs); seeds the crossed ones with their centroid along [0, L] (closed: anywhere) and its
    ///                            blended depth from the skin under the line (07:36's reach) to TearDepth outward; growth over edges whose two ends differ in sign
    ///                            to crossed triangles with the centroid along [-1 mean edge, L + 1 mean edge] (closed: any; 10:19 (2)), depth not bounded;
    ///                            every component printed with the class of each stop
    ///   the clip                 ClothTearWork.ClipWalked (the linear zero of the corners' values on each crossed edge; the ends and the two sides as committed)
    /// </summary>
    internal sealed class ClothCutLine
    {
        /// <summary>R, the reach of the blend in the surface, in mean edges (09:00 (2)).</summary>
        public const float ReachEdges = 2f;

        readonly ClothInstance inst;
        readonly BodyField field;
        readonly float3? normal;
        readonly ClothGraph g;
        readonly NativeArray<float3> x;
        readonly float me, reach;

        /// <summary>The samples on the surface (world), their normals (away from the body) and per sample a particle of its triangle (the corner of the largest
        /// barycentric weight: the log's path binds the sample at that particle's render vertex).</summary>
        public readonly List<float3> Samples = new List<float3>();
        readonly List<float3> sampleNormal = new List<float3>();
        public readonly List<int> SampleParticle = new List<int>();
        /// <summary>Per sample its triangle (particles).</summary>
        public readonly List<int3> SampleTri = new List<int3>();
        public readonly HashSet<int> Touched = new HashSet<int>();
        /// <summary>The chain's start sample and the largest touched island; the field's votes (out, in) of 10:19 (1).</summary>
        public int ChainStart, ChainIsland, VotesOut, VotesIn;
        public bool Closed;
        public float Total;

        readonly List<float3> A = new List<float3>(), D = new List<float3>(), N = new List<float3>(), Ls = new List<float3>();
        readonly List<float> Len = new List<float>(), Cum = new List<float>(), Inw = new List<float>();
        public int Segments => A.Count;
        /// <summary>The first segment's side direction (the brush's pull in the log, as the first plane's normal was).</summary>
        public float3 FirstSide => Ls.Count > 0 ? Ls[0] : float3.zero;

        /// <summary>Per particle: a value, its side value f, depth h, place along the line t.</summary>
        public bool[] Has;
        public double[] F;
        public float[] H, T;

        // the touched islands' triangles (particles) and their bounds
        int3[] tt;
        float3[] tlo, thi;
        int lastTri = -1;

        /// <summary>(7.3a, spec 8.1) A damage set's ragged term: added to each particle's side value f at its place along the line (null: 7.3's cut, the tool's and
        /// the commands', bit for bit).</summary>
        readonly Func<float, double> ragged;

        public ClothCutLine(ClothInstance inst, BodyField field, float3? normal, Func<float, double> ragged = null)
        {
            this.inst = inst;
            this.field = field;
            this.normal = normal;
            this.ragged = ragged;
            g = inst.Sim.Graph;
            x = inst.Sim.State.X;
            me = math.max(1e-4f, g.MeanEdge);
            reach = ReachEdges * me;
        }

        bool Kept(int p) => (g.BuildFlags[p] & ClothFlags.Stray) == 0;

        /// <summary>How far the cut reaches inward at <paramref name="p"/> (07:36 (3)): the body field's distance + TearDepth, at least TearDepth, at most
        /// TearInMax; TearInMax where the field gives no value.</summary>
        public static float InwardAt(BodyField f, float3 p)
        {
            if (f == null || !f.Sample(p, out float d, out _)) return ClothTopology.TearInMax;
            return math.clamp(d + ClothTopology.TearDepth, ClothTopology.TearDepth, ClothTopology.TearInMax);
        }

        /// <summary><paramref name="n"/> turned away from the body (the field's gradient at <paramref name="p"/>); <paramref name="known"/> false where the field
        /// gives no value.</summary>
        static float3 Outward(BodyField f, float3 p, float3 n, out bool known)
        {
            known = false;
            if (f != null && f.Sample(p, out _, out float3 gr))
            {
                known = true;
                if (math.dot(gr, n) < 0f) return -n;
            }
            return n;
        }

        int NearestKept(float3 q)
        {
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int k = 0; k < x.Length; k++)
            {
                if (!Kept(k)) continue;
                float d = math.distance(x[k], q);
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        void TouchedTriangles()
        {
            var tris = g.Triangles;
            var l = new List<int3>();
            for (int i = 0; i < tris.Length; i++) { int3 c = tris[i]; if (Touched.Contains(g.Island[c.x])) l.Add(c); }
            tt = l.ToArray();
            tlo = new float3[tt.Length];
            thi = new float3[tt.Length];
            for (int i = 0; i < tt.Length; i++)
            {
                float3 a = x[tt[i].x], b = x[tt[i].y], c = x[tt[i].z];
                tlo[i] = math.min(a, math.min(b, c));
                thi[i] = math.max(a, math.max(b, c));
            }
        }

        /// <summary>The nearest point on the touched islands' (non-degenerate) triangles, the triangle's unit normal and its corner of the largest weight.</summary>
        bool Project(float3 q, out float3 at, out float3 n, out int corner)
        {
            at = q; n = float3.zero; corner = -1;
            float bd = float.PositiveInfinity;
            int bt = -1;
            float3 bb = float3.zero;
            for (int i = 0; i < tt.Length; i++)
            {
                float3 dq = math.max(math.max(tlo[i] - q, q - thi[i]), float3.zero);
                if (math.lengthsq(dq) >= bd) continue;
                int3 c = tt[i];
                float3 a = x[c.x], b = x[c.y], cc = x[c.z];
                if (!(math.lengthsq(math.cross(b - a, cc - a)) > 1e-20f)) continue;
                float3 p = ClothMath.ClosestOnTriangle(q, a, b, cc, out float3 bary);
                float d = math.distancesq(p, q);
                if (d < bd) { bd = d; bt = i; at = p; bb = bary; }
            }
            if (bt < 0) return false;
            lastTri = bt;
            int3 t = tt[bt];
            n = math.normalize(math.cross(x[t.y] - x[t.x], x[t.z] - x[t.x]));
            corner = bb.x >= bb.y && bb.x >= bb.z ? t.x : bb.y >= bb.z ? t.y : t.z;
            return true;
        }

        /// <summary>The line on the surface (09:00 (1), 10:19 (1)). False when fewer than two samples lie on the cloth (the cut touches nothing).</summary>
        bool Sample(List<float3> given)
        {
            var kept = new List<float3>();
            foreach (var q in given)
            {
                int c = NearestKept(q);
                if (c < 0 || !(math.distance(x[c], q) <= ClothTopology.TearSnapReach)) continue;
                kept.Add(q);
                Touched.Add(g.Island[c]);
            }
            bool closedGiven = given.Count > 3 && math.distance(given[0], given[given.Count - 1]) <= 1e-4f;
            Closed = closedGiven && kept.Count > 3 && math.distance(kept[0], kept[kept.Count - 1]) <= 1e-4f;
            if (kept.Count == 0) return false;
            TouchedTriangles();
            if (tt.Length == 0) return false;
            void Add(float3 q)
            {
                if (!Project(q, out float3 at, out float3 n, out int corner)) return;
                if (Samples.Count > 0 && math.distance(at, Samples[Samples.Count - 1]) < 0.25f * me) return;
                Samples.Add(at);
                sampleNormal.Add(n);   // the triangle's geometric normal; chained below (10:19 (1))
                SampleParticle.Add(corner);
                SampleTri.Add(tt[lastTri]);
            }
            for (int i = 0; i < kept.Count; i++)
            {
                if (i > 0)
                {
                    float3 a = kept[i - 1], b = kept[i];
                    float L = math.distance(a, b);
                    for (float sd = me; sd < L; sd += me) Add(a + (b - a) * (sd / L));
                }
                Add(kept[i]);
            }
            if (Closed)
            {
                while (Samples.Count > 1 && math.distance(Samples[Samples.Count - 1], Samples[0]) < 0.25f * me)
                {
                    Samples.RemoveAt(Samples.Count - 1); sampleNormal.RemoveAt(sampleNormal.Count - 1); SampleParticle.RemoveAt(SampleParticle.Count - 1);
                    SampleTri.RemoveAt(SampleTri.Count - 1);
                }
                if (Samples.Count >= 3) { Samples.Add(Samples[0]); sampleNormal.Add(sampleNormal[0]); SampleParticle.Add(SampleParticle[0]); SampleTri.Add(SampleTri[0]); }
                else Closed = false;
            }
            if (Samples.Count < 2) return false;
            ChainNormals();
            return true;
        }

        /// <summary>
        /// The samples' normals chained along the line (the lead's ruling 10:19 (1)): from the sample nearest the line's middle that lies on the largest touched
        /// island, both ways, each normal turned to agree with its neighbour's (dot &gt;= 0); the whole line turned away from the body by the majority of the
        /// samples' field votes (no vote: as it is); then one smoothing pass (each the normalized mean of itself and its neighbours along the line; a closed line
        /// wraps). A crease of the body field cannot flip one sample.
        /// </summary>
        void ChainNormals()
        {
            int n = Samples.Count, u = Closed ? n - 1 : n;
            var count = new Dictionary<int, int>();
            for (int p = 0; p < x.Length; p++) { int isl = g.Island[p]; if (isl >= 0 && Touched.Contains(isl)) count[isl] = (count.TryGetValue(isl, out int c) ? c : 0) + 1; }
            int largest = -1;
            foreach (var kv in count) if (largest < 0 || kv.Value > count[largest] || (kv.Value == count[largest] && kv.Key < largest)) largest = kv.Key;
            var cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + math.distance(Samples[i - 1], Samples[i]);
            float half = 0.5f * cum[n - 1];
            int start = -1;
            float bd = float.PositiveInfinity;
            for (int pass = 0; pass < 2 && start < 0; pass++)
                for (int i = 0; i < u; i++)
                {
                    if (pass == 0 && g.Island[SampleParticle[i]] != largest) continue;
                    float d = math.abs(cum[i] - half);
                    if (d < bd) { bd = d; start = i; }
                }
            ChainStart = start;
            ChainIsland = largest;
            for (int i = start + 1; i < u; i++) if (math.dot(sampleNormal[i], sampleNormal[i - 1]) < 0f) sampleNormal[i] = -sampleNormal[i];
            for (int i = start - 1; i >= 0; i--) if (math.dot(sampleNormal[i], sampleNormal[i + 1]) < 0f) sampleNormal[i] = -sampleNormal[i];
            int plus = 0, minus = 0;
            for (int i = 0; i < u; i++)
            {
                if (field == null || !field.Sample(Samples[i], out _, out float3 gr)) continue;
                float dd = math.dot(gr, sampleNormal[i]);
                if (dd > 0f) plus++;
                else if (dd < 0f) minus++;
            }
            VotesOut = plus;
            VotesIn = minus;
            if (minus > plus) for (int i = 0; i < u; i++) sampleNormal[i] = -sampleNormal[i];
            var sm = new float3[u];
            for (int i = 0; i < u; i++)
            {
                float3 v = sampleNormal[i];
                int a = i - 1, b = i + 1;
                if (Closed) { a = (i - 1 + u) % u; b = (i + 1) % u; }
                if (a >= 0) v += sampleNormal[a];
                if (b < u) v += sampleNormal[b];
                sm[i] = math.normalizesafe(v, sampleNormal[i]);
            }
            for (int i = 0; i < u; i++) sampleNormal[i] = sm[i];
            if (Closed) sampleNormal[n - 1] = sampleNormal[0];
        }

        /// <summary>The segments (09:00 (2)): direction, normal (perpendicular to it, away from the body), side, length, place, inward reach (07:36).</summary>
        void MakeSegments()
        {
            float total = 0f;
            float3 lastN = float3.zero;
            for (int k = 0; k + 1 < Samples.Count; k++)
            {
                float3 a = Samples[k], b = Samples[k + 1], u = b - a;
                float L = math.length(u);
                if (!(L > 1e-6f)) continue;
                u /= L;
                float3 n = normal.HasValue ? normal.Value : sampleNormal[k] + sampleNormal[k + 1];
                n -= math.dot(n, u) * u;
                if (!(math.lengthsq(n) > 1e-8f)) n = lastN - math.dot(lastN, u) * u;
                if (!(math.lengthsq(n) > 1e-8f)) { n = math.cross(u, new float3(0f, 1f, 0f)); if (!(math.lengthsq(n) > 1e-8f)) n = math.cross(u, new float3(1f, 0f, 0f)); }
                n = math.normalize(n);
                if (normal.HasValue) n = Outward(field, 0.5f * (a + b), n, out _);
                lastN = n;
                A.Add(a); D.Add(u); N.Add(n); Ls.Add(math.normalize(math.cross(u, n))); Len.Add(L); Cum.Add(total);
                Inw.Add(math.max(InwardAt(field, a), InwardAt(field, b)));
                total += L;
            }
            Total = total;
        }

        /// <summary>The 09:14 depth falloff: 1 at the surface, 0 at -(TearInMax + R) and at TearDepth + R and beyond.</summary>
        float DepthWeight(float h)
        {
            float lo = ClothTopology.TearInMax + reach, hi = ClothTopology.TearDepth + reach;
            if (h <= -lo || h >= hi) return 0f;
            float q = h <= 0f ? 1f + h / lo : 1f - h / hi;
            return q * q;
        }

        /// <summary>Segment k's contribution at <paramref name="v"/>: its weight (0: none), f_k, h_k and the foot's place along the line.</summary>
        float Contribution(float3 v, int k, out float fk, out float hk, out float tk)
        {
            float3 rel = v - A[k];
            float s = math.dot(rel, D[k]);
            fk = math.dot(rel, Ls[k]);
            hk = math.dot(rel, N[k]);
            tk = 0f;
            if (math.abs(fk) >= reach) return 0f;
            float sc = math.clamp(s, 0f, Len[k]);
            float r = math.sqrt((s - sc) * (s - sc) + fk * fk);
            if (r >= reach) return 0f;
            float gd = DepthWeight(hk);
            if (!(gd > 0f)) return 0f;
            float q = 1f - r / reach;
            int S = A.Count;
            bool free = !Closed && ((k == 0 && s < 0f) || (k == S - 1 && s > Len[k]));
            tk = Cum[k] + (free ? s : sc);
            return q * q * gd;
        }

        /// <summary>One value per particle (09:00 (2), 09:14): computed once; every triangle reads the same number.</summary>
        void Values()
        {
            int n = x.Length, S = A.Count;
            Has = new bool[n];
            F = new double[n];
            H = new float[n];
            T = new float[n];
            float pad = 2f * reach + ClothTopology.TearInMax + ClothTopology.TearDepth;
            float3 blo = Samples[0], bhi = Samples[0];
            foreach (var s in Samples) { blo = math.min(blo, s); bhi = math.max(bhi, s); }
            blo -= pad;
            bhi += pad;
            var cw = new float[S];
            var cf = new float[S];
            var ch = new float[S];
            var ct = new float[S];
            for (int p = 0; p < n; p++)
            {
                if (!Kept(p)) continue;
                float3 v = x[p];
                if (math.any(v < blo) || math.any(v > bhi)) continue;
                int cnt = 0;
                float wDom = -1f, tDom = 0f;
                for (int k = 0; k < S; k++)
                {
                    float w = Contribution(v, k, out float fk, out float hk, out float tk);
                    if (!(w > 0f)) continue;
                    cw[cnt] = w; cf[cnt] = fk; ch[cnt] = hk; ct[cnt] = tk; cnt++;
                    if (w > wDom) { wDom = w; tDom = tk; }
                }
                if (cnt == 0) continue;
                double sw = 0, sf = 0, sh = 0, st = 0;
                for (int i = 0; i < cnt; i++)
                {
                    double tk = ct[i];
                    if (Closed && Total > 0f)
                    {
                        if (tk - tDom > 0.5 * Total) tk -= Total;
                        else if (tDom - tk > 0.5 * Total) tk += Total;
                    }
                    sw += cw[i]; sf += cw[i] * (double)cf[i]; sh += cw[i] * (double)ch[i]; st += cw[i] * tk;
                }
                if (!(sw > 0)) continue;
                double f = sf / sw;
                double t = st / sw;
                if (Closed && Total > 0f) { t %= Total; if (t < 0) t += Total; }
                // (7.3a, spec 8.1) a damage set's path wanders: 6.8's ragged term at the particle's place along the line, before the sign is read
                if (ragged != null) f += ragged((float)t);
                if (f > -1e-6 && f < 1e-6) f = 1e-6;
                Has[p] = true;
                F[p] = f;
                H[p] = (float)(sh / sw);
                T[p] = (float)t;
            }
        }

        /// <summary>The side direction at <paramref name="p"/> (toward f &gt; 0): the weighted mean of the segments' l, else the nearest segment's (the open's
        /// direction of a split pair).</summary>
        float3 SideAt(float3 p)
        {
            float3 acc = float3.zero;
            int bk = 0;
            float bd = float.PositiveInfinity;
            for (int k = 0; k < A.Count; k++)
            {
                float w = Contribution(p, k, out _, out _, out _);
                if (w > 0f) acc += w * Ls[k];
                float d = ClothTopology.DistToSegment(p, A[k], A[k] + D[k] * Len[k]);
                if (d < bd) { bd = d; bk = k; }
            }
            return math.lengthsq(acc) > 1e-12f ? math.normalize(acc) : Ls[bk];
        }

        /// <summary>Why particle <paramref name="p"/> has no value (the lead's ruling 10:31): 0 END (its nearest segment in the surface is an open line's first or
        /// last and its foot lies beyond that end), 1 DEPTH (a segment holds it within R in the surface, its depth there outside the window), 2 LATERAL.</summary>
        int MissingClass(int p)
        {
            float bestR = float.PositiveInfinity, bestS = 0f;
            int bk = -1;
            bool depthOnly = false;
            for (int k = 0; k < A.Count; k++)
            {
                float3 rel = x[p] - A[k];
                float sk = math.dot(rel, D[k]), fk = math.dot(rel, Ls[k]), hk = math.dot(rel, N[k]);
                float sc = math.clamp(sk, 0f, Len[k]);
                float r = math.sqrt((sk - sc) * (sk - sc) + fk * fk);
                if (r < reach && !(DepthWeight(hk) > 0f)) depthOnly = true;
                if (r < bestR) { bestR = r; bestS = sk; bk = k; }
            }
            if (!Closed && bk >= 0 && ((bk == 0 && bestS < 0f) || (bk == A.Count - 1 && bestS > Len[bk]))) return 0;
            return depthOnly ? 1 : 2;
        }

        /// <summary>The segment holding place <paramref name="t"/> along the line (clamped to the first and last).</summary>
        int SegmentAt(float t)
        {
            int k = 0;
            while (k + 1 < A.Count && Cum[k + 1] <= t) k++;
            return k;
        }

        /// <summary>
        /// The cut of <paramref name="given"/>: the samples, the values, the walk and the clip (ClothTearLast filled). Null when the line has fewer than two
        /// samples on the cloth or no segment; an empty work when nothing was crossed (the cut touched nothing).
        /// </summary>
        public ClothTearWork Run(List<float3> given)
        {
            ClothTearLast.Clear();
            ClothTearLast.MeanEdge = me;
            bool sampled = Sample(given);
            ClothTearLast.Line.AddRange(Samples);
            ClothTearLast.Touched.AddRange(Touched);
            ClothTearLast.Touched.Sort();
            if (!sampled) return null;
            MakeSegments();
            int S = A.Count;
            if (S == 0) return null;
            ClothTearLast.Closed = Closed;
            ClothTearLast.Total = Total;
            for (int i = 0; i < Samples.Count; i++)
            {
                int kIn = i < S ? i : (Closed ? 0 : -1), kOut = i > 0 ? Math.Min(i - 1, S - 1) : (Closed ? S - 1 : -1);
                float3 side = (kIn >= 0 ? Ls[kIn] : float3.zero) + (kOut >= 0 ? Ls[kOut] : float3.zero);
                ClothTearLast.Side.Add(math.normalizesafe(side, Ls[kIn >= 0 ? kIn : kOut]));
                ClothTearLast.Along.Add(i < S ? Cum[i] : Total);
            }
            {
                float half = 0.5f * Total;
                int km = SegmentAt(half);
                ClothTearLast.MidPoint = A[km] + D[km] * math.clamp(half - Cum[km], 0f, Len[km]);
                ClothTearLast.MidAxis = N[km];
                ClothTearLast.MidIn = Inw[km];
            }
            Values();
            int valued = 0;
            for (int p = 0; p < Has.Length; p++) if (Has[p]) valued++;
            ClothTearLast.Valued = valued;
            // the walk (09:00 (3)) over the triangles drawn now
            var w = inst.NewWork();
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            int m = ids.Count;
            var pt = new int3[m];
            var crossed = new bool[m];
            var tc = new float[m];
            var hc = new float[m];
            int nCrossed = 0;
            for (int i = 0; i < m; i++)
            {
                int3 c = corners[i];
                int3 p = new int3(w.R2P[c.x], w.R2P[c.y], w.R2P[c.z]);
                pt[i] = p;
                if (!(Has[p.x] && Has[p.y] && Has[p.z])) continue;
                bool pos = F[p.x] > 0 || F[p.y] > 0 || F[p.z] > 0, neg = F[p.x] < 0 || F[p.y] < 0 || F[p.z] < 0;
                if (!(pos && neg)) continue;
                crossed[i] = true;
                nCrossed++;
                float t0 = T[p.x], t1 = T[p.y], t2 = T[p.z];
                if (Closed && Total > 0f)
                {
                    float Unwrap(float tq) => tq - t0 > 0.5f * Total ? tq - Total : t0 - tq > 0.5f * Total ? tq + Total : tq;
                    float tm = (t0 + Unwrap(t1) + Unwrap(t2)) / 3f;
                    tm %= Total;
                    if (tm < 0f) tm += Total;
                    tc[i] = tm;
                }
                else tc[i] = (t0 + t1 + t2) / 3f;
                hc[i] = (H[p.x] + H[p.y] + H[p.z]) / 3f;
            }
            ClothTearLast.Crossed = nCrossed;
            // seeds along [0, L]; the growth one mean edge past each end (10:19 (2)); a closed line: anywhere
            bool Along(int i) => Closed || (tc[i] >= -me && tc[i] <= Total + me);
            bool Seed(int i) => crossed[i] && (Closed || (tc[i] >= 0f && tc[i] <= Total)) && hc[i] <= ClothTopology.TearDepth && hc[i] >= -Inw[SegmentAt(tc[i])];
            long Key(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
            // every drawn triangle by its particle edges, and the edges of the alive triangles that are not drawn (removed by the definition: flaps)
            var adj = new Dictionary<long, List<int>>();
            void AddAdj(long e, int tri)
            {
                if (!adj.TryGetValue(e, out var l)) adj[e] = l = new List<int>(2);
                l.Add(tri);
            }
            for (int i = 0; i < m; i++)
            {
                int3 p = pt[i];
                AddAdj(Key(p.x, p.y), i);
                AddAdj(Key(p.y, p.z), i);
                AddAdj(Key(p.z, p.x), i);
            }
            var drawnIds = new HashSet<int>(ids);
            var notDrawn = new HashSet<long>();
            for (int t = 0; t < w.Mesh.TriangleTotal; t++)
            {
                if (!w.Mesh.IsAlive(t) || drawnIds.Contains(t)) continue;
                int q0 = w.R2P[w.Mesh.Corner(t, 0)], q1 = w.R2P[w.Mesh.Corner(t, 1)], q2 = w.R2P[w.Mesh.Corner(t, 2)];
                notDrawn.Add(Key(q0, q1)); notDrawn.Add(Key(q1, q2)); notDrawn.Add(Key(q2, q0));
            }
            var visited = new bool[m];
            var walked = new List<int>();
            var queue = new Queue<int>();
            int seeds = 0;
            for (int i0 = 0; i0 < m; i0++)
            {
                if (visited[i0] || !Seed(i0)) continue;
                var comp = new List<int>();
                var cmp = new ClothCutComponent { Island = g.Island[pt[i0].x], From = float.PositiveInfinity, To = float.NegativeInfinity };
                visited[i0] = true;
                queue.Enqueue(i0);
                while (queue.Count > 0)
                {
                    int j = queue.Dequeue();
                    comp.Add(j);
                    int3 p = pt[j];
                    int[] cc = { p.x, p.y, p.z };
                    for (int e = 0; e < 3; e++)
                    {
                        int a = cc[e], b = cc[(e + 1) % 3];
                        if ((F[a] > 0) == (F[b] > 0)) continue;
                        // the growth over a sign-change edge, or the class of its stop there (10:19 (3)): a mesh boundary, a removed (not drawn) neighbour,
                        // the line's end (the neighbour's centroid beyond one mean edge past an end), a neighbour corner without a value
                        var l = adj[Key(a, b)];
                        if (l.Count <= 1)
                        {
                            if (notDrawn.Contains(Key(a, b))) cmp.Removed++;
                            else cmp.Boundary++;
                            continue;
                        }
                        foreach (int o in l)
                        {
                            if (o == j) continue;
                            if (crossed[o] && Along(o))
                            {
                                if (visited[o]) continue;
                                visited[o] = true;
                                queue.Enqueue(o);
                                continue;
                            }
                            int3 q = pt[o];
                            if (!(Has[q.x] && Has[q.y] && Has[q.z]))
                            {
                                // 10:31: why the corner has no value - past the line's end, outside the depth window, or neither (lateral)
                                int miss = !Has[q.x] ? q.x : !Has[q.y] ? q.y : q.z;
                                int why = MissingClass(miss);
                                if (why == 0) cmp.End++;
                                else if (why == 1) cmp.DepthStop++;
                                else cmp.Lateral++;
                            }
                            else if (crossed[o]) cmp.PastEnd++;
                            else cmp.Other++;
                        }
                    }
                }
                cmp.Triangles = comp.Count;
                double depth = 0;
                foreach (int j in comp)
                {
                    if (Seed(j)) cmp.Seeds++;
                    cmp.From = math.min(cmp.From, tc[j]);
                    cmp.To = math.max(cmp.To, tc[j]);
                    depth += hc[j];
                }
                cmp.Depth = (float)(depth / Math.Max(1, comp.Count));
                seeds += cmp.Seeds;
                ClothTearLast.Components.Add(cmp);
                ClothTearLast.WalkedPerIsland[cmp.Island] = (ClothTearLast.WalkedPerIsland.TryGetValue(cmp.Island, out int wc) ? wc : 0) + comp.Count;
                walked.AddRange(comp);
            }
            walked.Sort();
            ClothTearLast.Seeds = seeds;
            ClothTearLast.Walked = walked.Count;
            // per sample (10:19 (3) (b2), (c)): its island, whether its triangle or one sharing a corner with it is walked, and in that walked triangle a corner
            // with a positive value and one with a negative value joined by an edge (its own triangle first)
            {
                var byCorner = new Dictionary<int, List<int>>();
                foreach (int j in walked)
                {
                    int3 p = pt[j];
                    foreach (int c in new[] { p.x, p.y, p.z })
                    {
                        if (!byCorner.TryGetValue(c, out var l)) byCorner[c] = l = new List<int>(4);
                        if (!l.Contains(j)) l.Add(j);
                    }
                }
                bool Same(int3 a3, int3 b3) => (a3.x == b3.x || a3.x == b3.y || a3.x == b3.z) && (a3.y == b3.x || a3.y == b3.y || a3.y == b3.z) && (a3.z == b3.x || a3.z == b3.y || a3.z == b3.z);
                for (int i = 0; i < Samples.Count; i++)
                {
                    int3 st = SampleTri[i];
                    ClothTearLast.SampleIsland.Add(g.Island[st.x]);
                    int found = -1;
                    foreach (int c in new[] { st.x, st.y, st.z })
                        if (found < 0 && byCorner.TryGetValue(c, out var l))
                            foreach (int j in l) if (Same(pt[j], st)) { found = j; break; }
                    if (found < 0)
                        foreach (int c in new[] { st.x, st.y, st.z })
                            if (found < 0 && byCorner.TryGetValue(c, out var l) && l.Count > 0) found = l[0];
                    var pair = new int2(-1, -1);
                    if (found >= 0)
                    {
                        int3 p = pt[found];
                        int[] cc = { p.x, p.y, p.z };
                        for (int e = 0; e < 3 && pair.x < 0; e++)
                        {
                            int a = cc[e], b = cc[(e + 1) % 3];
                            if (F[a] > 0 && F[b] < 0) pair = new int2(a, b);
                            else if (F[b] > 0 && F[a] < 0) pair = new int2(b, a);
                        }
                    }
                    ClothTearLast.SampleCovered.Add(found >= 0);
                    ClothTearLast.SamplePair.Add(pair);
                }
                ClothTearLast.ChainStart = ChainStart;
                ClothTearLast.ChainIsland = ChainIsland;
                ClothTearLast.VotesOut = VotesOut;
                ClothTearLast.VotesIn = VotesIn;
            }
            w.ClipWalked(ids, corners, walked, F, SideAt);
            ClothTearLast.Ends = w.Ends;
            return w;
        }
    }
}
