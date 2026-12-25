// Undressing at run time (7.3), with the opening rule below: a garment's openings named on the
// character, the slide's ring move and the take-off's stages.
//   openings   every closed boundary loop of an instance's graph (the kernel's ClothOpenings.Loops). Classified on the undraped source shape skinned at the
//              pose now (a garment slid to the knees keeps its names): candidates are loops of at least 8 edges on a counted island (radius 0 to the
//              kernel's filter); a disc: q = |A| / (pi r^2) >= 0.3 with A the loop's Newell area vector about its centre; the body passes through it: a
//              body segment (the trunk chain crotch - hips - spine - neck - head - the head's top; each arm's shoulder - upper arm - forearm - hand - the
//              hand's tip; each leg's thigh - shin - foot - toes) crosses the loop's plane within 1.0 r of the centre, |cos| >= 0.5, the segment's
//              parameter in [-0.1, 1.1]. Name and axis by the crossing chain (two: the nearest crossing): an arm -> sleeve, axis toward the hand along the
//              crossed segment; one leg -> leg, toward the foot; both legs and no trunk -> hem, toward the feet; the trunk -> neck (on the neck or head
//              segments, or above a lower trunk-crossed opening of the same island), else hem (top, inner top; toward the head) or waist (toward the
//              feet). Mains per counted island: its lowest trunk-crossed waist or hem (a top or inner top without one: a both-legs hem, toward the head).
//              The hold of a slide by default: a main holds the whole garment; an opening of an island without a main its island and the islands
//              attached to it; any other the ring alone. Centres and radii are also measured where the garment is now (the slide's ring, 7.4's left).
//   the end    of a limb by name: a sleeve's the hand's tip (the hand bone + 1.6 x its ragdoll box length 1.0 s, s = the thigh / 4.2, along the forearm);
//              the others the body field's farthest inside node along the axis from the centre (the soles, the head's top).
//   the slide  a ring move (ClothRingMove): the ring's particles grabbed one each, the hold's particles weakly; targets in stages (spec 6.3).
//   take-off   ClothTakeOffRun: per instance stage A (the plan's slides), B (the lift: rigid, then the edit solve), C (the fall); then the caller's stage D
//              (C's delegate, contract T1-T5): R makes no entry. A take-off never tears (the lead's ruling Q8).
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>The names an opening takes (cloth.openings' name; the panel's rows).</summary>
    public static class ClothOpeningNames
    {
        public const string Waist = "waist", Hem = "hem", Neck = "neck", SleeveL = "sleeve_L", SleeveR = "sleeve_R", LegL = "leg_L", LegR = "leg_R";
    }

    /// <summary>The kinds of an opening (the lead's rule of 03:36): the main band, or a boundary loop.</summary>
    public static class ClothOpeningKinds
    {
        public const string Band = "band", Loop = "loop";
    }

    /// <summary>Where positive `by` moves an opening's ring on the body (U words the row's buttons from it): toward the head, the feet or the hand.</summary>
    public static class ClothOpeningSenses
    {
        public const string Up = "up", Down = "down", Hand = "hand";
    }

    /// <summary>What a slide holds besides the ring by default (the lead's rule of 03:21, item 7).</summary>
    public static class ClothSlideHold
    {
        public const string Garment = "garment", Island = "island", Ring = "ring";
    }

    /// <summary>One boundary loop of an instance as the runtime names it (cloth.openings' rows; the listing prints every loop).</summary>
    public sealed class ClothOpeningRow
    {
        /// <summary>band (the main opening: particles near the trunk extent's end) or loop (a boundary loop; the rules of 03:21 and 03:36).</summary>
        public string Kind = ClothOpeningKinds.Loop;
        /// <summary>Where positive `by` moves the ring: up (a top's hem band, a neck), down (a waist band, a leg, a bottom's both-legs hem), hand (a sleeve).</summary>
        public string Sense;
        /// <summary>The loop's place among the instance's loops (the kernel's order: by first particle); -1 for the band.</summary>
        public int Loop;
        /// <summary>The place among the openings (-1 for a loop that is no opening).</summary>
        public int Index = -1;
        /// <summary>waist, hem, neck, sleeve_L, sleeve_R, leg_L or leg_R (see <see cref="ClothOpeningNames"/>); null for a loop that is no opening.</summary>
        public string Name;
        /// <summary>The particles in loop order.</summary>
        public int[] Particles;
        public int Edges => Particles?.Length ?? 0;
        /// <summary>The island, its particle count, whether it counts (a quarter of the largest).</summary>
        public int Island, IslandSize;
        public bool Counted;
        /// <summary>A candidate: at least 8 edges on a counted island (the kernel's filter with radius 0).</summary>
        public bool Candidate;
        /// <summary>The centre and mean radius where the garment is now (world, units).</summary>
        public Vector3 Centre;
        public float Radius;
        /// <summary>The centre, mean radius and unit normal (Newell's) in the undraped source shape at the pose now; the disc ratio q = |A| / (pi r^2).</summary>
        public Vector3 SourceCentre, Normal;
        public float SourceRadius, Q;
        /// <summary>The chain whose segment crosses the loop (trunk, arm_L, arm_R, leg_L, leg_R, legs for both legs without the trunk; null: none), the
        /// segment ("bone&gt;bone"), the crossing's distance from the centre (units) and its parameter on the segment.</summary>
        public string Chain, Segment;
        public float CrossDistance = float.NaN, CrossT = float.NaN;
        /// <summary>The unit direction the opening leaves the body along, and the extent of the loop along it (units, where it is now).</summary>
        public Vector3 Axis;
        public float Extent;
        /// <summary>The limb's end the opening must pass (world) and whether the limb has left it (7.4).</summary>
        public Vector3 LimbEnd;
        public bool Left;
        /// <summary>The ragdoll part whose bone is nearest the centre and its distance (units); the second nearest (report only).</summary>
        public string Part, Part2;
        public float PartDistance, Part2Distance;
        /// <summary>The body field's signed distance at the centre (report only); NaN without a field; clamped beyond the band (<see cref="FieldClamped"/>).</summary>
        public float FieldDistance = float.NaN;
        public bool FieldClamped;
        /// <summary>An opening (a candidate, a disc, crossed by the body); the main opening of its island.</summary>
        public bool Opening, Main;
        /// <summary>What a slide of it holds by default: garment, island or ring (<see cref="ClothSlideHold"/>).</summary>
        public string Hold;
        /// <summary>A loop with at least half of its particles in the main band (not an opening: the band stands for it).</summary>
        public bool InBand;
        /// <summary>A band's sectors of azimuth covered (of 16) and its centre's distance to the trunk polyline (04:03 (1), OD1's terms).</summary>
        public int Sectors;
        public float CentreToTrunk = float.NaN;
        /// <summary>The path ends at the feet (a waist, 03:51 (3)): `by` is clamped at its end.</summary>
        public bool EndsAtFeet;
        /// <summary>The band's numbers: the counted islands' particles nearest the trunk chain and their count (the wrap test), the trunk extent's end used
        /// (arclength from the crotch) and the band's width (0.3, or 0.6 when fewer than 16 particles).</summary>
        public int WrapNear, WrapOf;
        public float BandEnd = float.NaN, BandWidth;
        /// <summary>The path (03:36 (C)): the ring centre's arclength on it, its length, and the arclength remaining to its end (cloth.openings' limbEnd).</summary>
        public float PathAt = float.NaN, PathLength = float.NaN, Remaining = float.NaN;
        internal ClothPath Path;
        /// <summary>The arclength of the path's point nearest <paramref name="x"/> (NaN without a path), and the path's point at an arclength (reads).</summary>
        public float ProjectOnPath(Vector3 x) => Path != null ? Path.Project(x) : float.NaN;
        public Vector3 PointOnPath(float u) => Path != null ? (Vector3)Path.At(u) : Vector3.zero;
    }

    /// <summary>
    /// A polyline path along the body (the 03:36 rule (C)): arclength from its first point; beyond its ends it goes straight on along the end segments.
    /// </summary>
    internal sealed class ClothPath
    {
        public readonly float3[] P;
        public readonly float[] S;
        public float Length => S[S.Length - 1];
        /// <summary>A waist's path (03:51 (3)): it ends at the feet; `by` is clamped there and "left" is the band within 0.5 units of its end.</summary>
        public bool EndsAtFeet;

        public ClothPath(IList<float3> pts)
        {
            var l = new List<float3>();
            foreach (var p in pts) if (l.Count == 0 || math.distancesq(l[l.Count - 1], p) > 1e-10f) l.Add(p);
            if (l.Count == 1) l.Add(l[0] + new float3(0f, -1e-3f, 0f));
            P = l.ToArray();
            S = new float[P.Length];
            for (int k = 1; k < P.Length; k++) S[k] = S[k - 1] + math.distance(P[k - 1], P[k]);
        }

        /// <summary>The arclength of the path's point nearest <paramref name="x"/> (the end segments extended).</summary>
        public float Project(float3 x)
        {
            float best = float.PositiveInfinity, bs = 0f;
            int last = P.Length - 2;
            for (int k = 0; k <= last; k++)
            {
                float3 a = P[k], ab = P[k + 1] - a;
                float len2 = math.lengthsq(ab);
                float t = len2 > 1e-12f ? math.dot(x - a, ab) / len2 : 0f;
                if (k > 0) t = math.max(t, 0f);
                if (k < last) t = math.min(t, 1f);
                float d = math.distancesq(a + ab * t, x);
                if (d < best) { best = d; bs = S[k] + t * (S[k + 1] - S[k]); }
            }
            return bs;
        }

        int SegmentOf(float u)
        {
            for (int k = 0; k < P.Length - 2; k++) if (u < S[k + 1]) return k;
            return P.Length - 2;
        }

        /// <summary>The distance of <paramref name="x"/> to the path's polyline (its end segments extended).</summary>
        public float Distance(float3 x) => math.distance(At(Project(x)), x);

        /// <summary>
        /// The 03:40 rule: the limb has left an opening whose ring's centre is <paramref name="centre"/> (its particles now) when the centre lies past the path's
        /// end by more than 0.1 units of arclength, or lies farther than 1.5 x <paramref name="radius"/> from the path (the ring no longer around the chain).
        /// </summary>
        public bool Left(float3 centre, float radius) => Project(centre) - Length > ClothChara.LeftBeyond || Distance(centre) > ClothChara.LeftAway * radius;

        /// <summary>The point at arclength <paramref name="u"/>.</summary>
        public float3 At(float u)
        {
            int k = SegmentOf(u);
            float len = S[k + 1] - S[k];
            float t = len > 0f ? (u - S[k]) / len : 0f;
            return P[k] + (P[k + 1] - P[k]) * t;
        }

        /// <summary>The path's unit direction at arclength <paramref name="u"/>.</summary>
        public float3 Dir(float u)
        {
            int k = SegmentOf(u);
            float3 d = P[k + 1] - P[k];
            return math.lengthsq(d) > 1e-12f ? math.normalize(d) : new float3(0f, -1f, 0f);
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>A hand's tip lies this many hand box lengths beyond the hand bone (spec 7.1); the box length is this share of s (= thigh / 4.2).</summary>
        public const float HandTipBoxes = 1.6f, HandBoxS = 1.0f;
        /// <summary>The 03:21 rule's thresholds (the lead's; not tuned here): the disc ratio, the crossing's reach in radii, its |cos|, the parameter's margin.</summary>
        public const float DiscQ = 0.3f, CrossReach = 1.0f, CrossCos = 0.5f, CrossMargin = 0.1f;
        /// <summary>The 03:36 rule's band (the lead's; not tuned here): the wrap test's least count and share, the band's widths in arclength and its least count.</summary>
        public const int BandMinParticles = 50, BandMinRing = 16;
        public const float BandShare = 0.1f, BandWidth = 0.3f, BandWidthWide = 0.6f;
        /// <summary>The 03:40 rule's "left": past the path's end by this much arclength, or farther from the path than this many ring radii; a slide of
        /// stage A goes to the path's end plus <see cref="SlideBeyond"/>.</summary>
        public const float LeftBeyond = 0.1f, LeftAway = 1.5f, SlideBeyond = 0.3f;
        /// <summary>03:51 (3): a waist has left when its band lies within this much arclength of its path's end (the feet).</summary>
        public const float WaistLeft = 0.5f;
        /// <summary>The candidates' filter (the kernel's options): 8 edges, no radius bar, the quarter-island rule.</summary>
        public static readonly ClothOpeningRule OpeningRule = new ClothOpeningRule { MinEdges = ClothOpenings.MinEdges, MinRadius = 0f, IslandShare = ClothOpenings.IslandShare };

        static readonly (string part, string bone)[] PartBones =
        {
            ("pelvis", "cf_J_Hips"), ("abdomen", "cf_J_Spine01"), ("chest", "cf_J_Spine02"), ("head", "cf_J_Neck"),
            ("upperarm_L", "cf_J_ArmUp00_L"), ("upperarm_R", "cf_J_ArmUp00_R"), ("forearm_L", "cf_J_ArmLow01_L"), ("forearm_R", "cf_J_ArmLow01_R"),
            ("hand_L", "cf_J_Hand_L"), ("hand_R", "cf_J_Hand_R"), ("thigh_L", "cf_J_LegUp00_L"), ("thigh_R", "cf_J_LegUp00_R"),
            ("shin_L", "cf_J_LegLow01_L"), ("shin_R", "cf_J_LegLow01_R"), ("foot_L", "cf_J_Foot01_L"), ("foot_R", "cf_J_Foot01_R"),
        };

        Transform BodyBone(string name) => R?.Context?.BodyBones != null && R.Context.BodyBones.TryGetValue(name, out var t) && t ? t : null;

        /// <summary>True for a garment worn from above (a top, an inner top): its trunk opening is a hem and leaves toward the head.</summary>
        internal static bool TopLike(string part)
        {
            int k = ClothPartKeys.ClothesIndex(part);
            return k == 0 || k == 2;
        }

        /// <summary>A body chain: its points (world) and the names of its segments' ends.</summary>
        sealed class Chain
        {
            public string Name;
            public readonly List<float3> P = new List<float3>();
            public readonly List<string> N = new List<string>();
            public void Add(float3 p, string n) { P.Add(p); N.Add(n); }
        }

        /// <summary>The body chains of the 03:21 rule as the bones stand now (a chain missing a bone ends before it).</summary>
        List<Chain> BodyChains(BodyField field)
        {
            var l = new List<Chain>();
            float s = ThighS();
            var trunk = new Chain { Name = "trunk" };
            var tl = BodyBone("cf_J_LegUp00_L");
            var tr = BodyBone("cf_J_LegUp00_R");
            if (tl && tr) trunk.Add(0.5f * ((float3)tl.position + (float3)tr.position), "crotch");
            foreach (var n in new[] { "cf_J_Hips", "cf_J_Spine01", "cf_J_Spine02", "cf_J_Spine03", "cf_J_Neck", "cf_J_Head" })
            {
                var t = BodyBone(n);
                if (t) trunk.Add(t.position, n);
            }
            var head = BodyBone("cf_J_Head");
            var neck = BodyBone("cf_J_Neck");
            if (head && neck)
            {
                float3 d = (float3)(head.position - neck.position);
                d = math.lengthsq(d) > 1e-12f ? math.normalize(d) : SpineUp();
                float t = FieldFarthest(field, head.position, d);
                if (!(t > 0f)) t = 1.8f * s;
                trunk.Add((float3)head.position + d * t, "headTop");
            }
            l.Add(trunk);
            foreach (var side in new[] { "L", "R" })
            {
                var arm = new Chain { Name = "arm_" + side };
                foreach (var n in new[] { "cf_J_Shoulder_" + side, "cf_J_ArmUp00_" + side, "cf_J_ArmLow01_" + side, "cf_J_Hand_" + side })
                {
                    var t = BodyBone(n);
                    if (t) arm.Add(t.position, n);
                }
                var hand = BodyBone("cf_J_Hand_" + side);
                if (hand) arm.Add(HandTip(side == "L"), "handTip");
                l.Add(arm);
                var leg = new Chain { Name = "leg_" + side };
                foreach (var n in new[] { "cf_J_LegUp00_" + side, "cf_J_LegLow01_" + side, "cf_J_Foot01_" + side, "cf_J_Toes01_" + side })
                {
                    var t = BodyBone(n);
                    if (t) leg.Add(t.position, n);
                }
                l.Add(leg);
            }
            return l;
        }

        /// <summary>A hand's tip: the hand bone + 1.6 x its box length along the forearm.</summary>
        float3 HandTip(bool left)
        {
            var hand = BodyBone(left ? "cf_J_Hand_L" : "cf_J_Hand_R");
            if (!hand) return float3.zero;
            float3 d = Segment(left ? "cf_J_ArmLow01_L" : "cf_J_ArmLow01_R", left ? "cf_J_Hand_L" : "cf_J_Hand_R", -HipsUp());
            return (float3)hand.position + d * (HandTipBoxes * HandBoxS * ThighS());
        }

        /// <summary>
        /// The loops of <paramref name="inst"/> named on the character (the 03:21 rule): classified on the undraped source shape skinned at the pose now,
        /// measured where the garment is now; <paramref name="all"/> lists every closed loop, else the openings only (in loop order). <paramref name="field"/>
        /// (null: the character's field) gives the head's top, the soles and the report's field distance. Empty when the instance has no graph.
        /// </summary>
        public List<ClothOpeningRow> Openings(ClothInstance inst, bool all, BodyField field = null)
        {
            if (inst?.Sim == null) return new List<ClothOpeningRow>();
            var g = inst.Sim.Graph;
            var x = new NativeArray<float3>(g.ParticleCount, Allocator.TempJob);
            var src = new NativeArray<float3>(g.ParticleCount, Allocator.TempJob);
            var sk = new NativeArray<float4x4>(inst.Skin.Length, Allocator.TempJob);
            try
            {
                inst.WorldNow(x);
                inst.ReadSkin(sk);
                inst.SourceAt(sk, src);
                return OpeningsIn(inst.Key.Part, g, inst.Bones, src, x, all, field ?? this.field);
            }
            finally { x.Dispose(); src.Dispose(); sk.Dispose(); }
        }

        /// <summary>
        /// The openings of a graph (the lead's rules of 03:21 and 03:36), classified in <paramref name="source"/> (the undraped source shape at the pose) and
        /// measured in <paramref name="now"/> (where the garment is now): (A) the main opening is a band: when at least max(50, 10 %) of the counted islands'
        /// particles are nearest the trunk chain, the trunk-nearest particles within 0.3 units of arclength of the trunk extent's lower end (top, inner top: hem)
        /// or upper end (other kinds: waist), 0.6 when fewer than 16; (B) the other openings are loops by the 03:21 rule (8 edges, a counted island, q &gt;= 0.3,
        /// crossed by a chain), a loop with half its particles in the band not listed; (C) each opening's path is its chain's polyline (arclength from the
        /// ring's place, positive toward the path's end); (D) rows carry their kind, the path's direction at the ring and the remaining arclength.
        /// <paramref name="all"/> lists every closed loop too (the listing).
        /// </summary>
        internal List<ClothOpeningRow> OpeningsIn(string part, ClothGraph g, Transform[] bones, NativeArray<float3> source, NativeArray<float3> now, bool all, BodyField field)
        {
            var rows = new List<ClothOpeningRow>();
            var rule = OpeningRule;
            var loops = ClothOpenings.Loops(g, source);
            bool top = TopLike(part);
            var chains = BodyChains(field);
            // (A) the band
            var band = Band(g, bones, source, loops, chains, top, out int trunkNear, out int countedN, out float bandEnd, out float bandWidth);
            var inBand = new HashSet<int>();
            if (band != null)
            {
                foreach (int p in band) inBand.Add(p);
                var isl = new Dictionary<int, int>();
                foreach (int p in band) { isl.TryGetValue(g.Island[p], out int n0); isl[g.Island[p]] = n0 + 1; }
                int bi = -1, bn = -1;
                foreach (var kv in isl) if (kv.Value > bn || (kv.Value == bn && kv.Key < bi)) { bi = kv.Key; bn = kv.Value; }
                rows.Add(new ClothOpeningRow
                {
                    Kind = ClothOpeningKinds.Band, Loop = -1, Particles = band, Island = bi, IslandSize = bi >= 0 && bi < loops.IslandSize.Length ? loops.IslandSize[bi] : 0,
                    Counted = true, Candidate = true, Opening = true, Main = true, Chain = "trunk", Name = top ? ClothOpeningNames.Hem : ClothOpeningNames.Waist,
                    Hold = ClothSlideHold.Garment, Q = float.NaN, WrapNear = trunkNear, WrapOf = countedN, BandEnd = bandEnd, BandWidth = bandWidth, Sectors = lastBandSectors,
                });
            }
            else if (all)
                rows.Add(new ClothOpeningRow { Kind = ClothOpeningKinds.Band, Loop = -1, Particles = Array.Empty<int>(), Opening = false, WrapNear = trunkNear, WrapOf = countedN, Q = float.NaN });
            // (B) the loops
            for (int li = 0; li < loops.Loops.Count; li++)
            {
                var l = loops.Loops[li];
                var row = new ClothOpeningRow
                {
                    Kind = ClothOpeningKinds.Loop, Loop = li, Particles = l.Particles, Island = l.Island,
                    IslandSize = l.Island >= 0 && l.Island < loops.IslandSize.Length ? loops.IslandSize[l.Island] : 0,
                    Counted = ClothOpenings.Counted(loops, l.Island, rule), Candidate = ClothOpenings.IsOpening(loops, l, rule),
                    SourceCentre = (Vector3)l.Centre, SourceRadius = l.Radius,
                };
                // Newell's area vector about the centre
                var a = double3.zero;
                double3 c0 = (double3)l.Centre;
                int m = l.Particles.Length;
                for (int k = 0; k < m; k++)
                {
                    double3 p = (double3)source[l.Particles[k]] - c0, q = (double3)source[l.Particles[(k + 1) % m]] - c0;
                    a += math.cross(p, q);
                }
                a *= 0.5;
                double alen = math.length(a);
                float3 n = alen > 1e-12 ? (float3)(a / alen) : new float3(0f, 1f, 0f);
                row.Normal = (Vector3)n;
                row.Q = l.Radius > 0f ? (float)(alen / (Math.PI * (double)l.Radius * l.Radius)) : 0f;
                Cross(chains, l.Centre, n, l.Radius, row);
                row.Opening = row.Candidate && row.Q >= DiscQ && row.Chain != null;
                if (row.Opening && band != null)
                {
                    int inside = 0;
                    foreach (int p in l.Particles) if (inBand.Contains(p)) inside++;
                    row.InBand = 2 * inside >= l.Particles.Length;
                    if (row.InBand) row.Opening = false;
                }
                rows.Add(row);
            }
            // the names of trunk-crossed loops: on a top or an inner top a neck on the neck or head segments or the highest of two or more, else a hem;
            // on every other kind a waist
            if (top)
            {
                // every trunk-crossed disc of the garment counts (a rim inside the band included: 03:51 (2)'s "the highest of two or more")
                var trunk = rows.FindAll(r => r.Kind == ClothOpeningKinds.Loop && r.Candidate && r.Q >= DiscQ && r.Chain == "trunk");
                ClothOpeningRow highest = null;
                foreach (var r in trunk) if (highest == null || r.CrossT > highest.CrossT) highest = r;
                foreach (var r in trunk)
                {
                    bool neck = r.Segment != null && (r.Segment.StartsWith("cf_J_Neck>", StringComparison.Ordinal) || r.Segment.StartsWith("cf_J_Head>", StringComparison.Ordinal));
                    r.Name = neck || (trunk.Count >= 2 && r == highest) ? ClothOpeningNames.Neck : ClothOpeningNames.Hem;
                }
            }
            // 03:51 (2): with a main band the only trunk-crossed loop that is an opening is a top's neck (the band is the hem or the waist)
            if (band != null)
                foreach (var r in rows)
                    if (r.Kind == ClothOpeningKinds.Loop && r.Opening && r.Chain == "trunk" && !(top && r.Name == ClothOpeningNames.Neck)) r.Opening = false;
            if (!all) rows.RemoveAll(r => !r.Opening);
            // holds, paths and measures where the garment is now
            int index = 0;
            foreach (var r in rows)
            {
                if (r.Opening)
                {
                    r.Index = index++;
                    if (r.Kind == ClothOpeningKinds.Loop) r.Hold = band == null ? ClothSlideHold.Island : ClothSlideHold.Ring;
                }
                if (r.Particles.Length == 0) continue;
                var ln = new ClothLoop { Particles = r.Particles, Island = r.Island };
                ClothOpenings.Measure(ln, now);
                r.Centre = (Vector3)ln.Centre;
                r.Radius = ln.Radius;
                NearestParts(ln.Centre, out r.Part, out r.PartDistance, out r.Part2, out r.Part2Distance);
                if (field != null && !field.Disposed && field.Sample(ln.Centre, out float d, out _))
                {
                    r.FieldDistance = d;
                    r.FieldClamped = d <= -field.Band || d >= field.Band;
                }
                if (r.Name == null) continue;
                var path = PathFor(r, top, chains);
                r.Sense = r.Chain != null && r.Chain.StartsWith("arm_", StringComparison.Ordinal) ? ClothOpeningSenses.Hand
                        : r.Name == ClothOpeningNames.Neck || (top && r.Name == ClothOpeningNames.Hem) ? ClothOpeningSenses.Up : ClothOpeningSenses.Down;
                if (path == null) continue;
                r.Path = path;
                float s0 = path.Project(ln.Centre);
                if (r.Kind == ClothOpeningKinds.Band)
                {
                    var tp = new ClothPath(chains.Find(ch => ch.Name == "trunk").P);
                    double rs = 0, ss = 0;
                    foreach (int p in r.Particles) { rs += tp.Distance(now[p]); ss += path.Project(now[p]); }
                    r.Radius = (float)(rs / Math.Max(1, r.Particles.Length));
                    s0 = (float)(ss / Math.Max(1, r.Particles.Length));
                    r.CentreToTrunk = tp.Distance(ln.Centre);
                }
                r.PathAt = s0;
                r.PathLength = path.Length;
                r.Remaining = path.Length - s0;
                float3 dir = path.Dir(s0);
                r.Axis = (Vector3)dir;
                r.Extent = ClothOpenings.Extent(ln, now, dir);
                r.LimbEnd = (Vector3)path.At(path.Length);
                r.EndsAtFeet = path.EndsAtFeet;
                // 03:51 (3): a waist has left when the band's centre lies within 0.5 units of arclength of its end (the garment down at the feet)
                r.Left = path.EndsAtFeet ? r.Remaining <= WaistLeft : path.Left(ln.Centre, r.Radius);
            }
            return rows;
        }

        /// <summary>
        /// (A) of the 03:36 rule: the main band of a garment that wraps the trunk (null when it does not): every particle of the counted islands has its nearest
        /// chain (distance to the segments) and its arclength on it; at least max(50, 10 %) nearest the trunk wraps it; the band is the trunk-nearest particles
        /// within 0.3 units of arclength of the trunk extent's lower end (top, inner top) or upper end (other kinds), 0.6 when that gives fewer than 16.
        /// </summary>
        int[] Band(ClothGraph g, Transform[] bones, NativeArray<float3> x, ClothLoops loops, List<Chain> chains, bool top, out int trunkNear, out int countedN, out float end, out float width)
        {
            trunkNear = countedN = 0;
            end = float.NaN;
            width = 0f;
            var trunk = chains.Find(c => c.Name == "trunk");
            if (trunk == null || trunk.P.Count < 2) return null;
            // 03:51 (1): a particle's chain is the chain with the largest sum of its bone weights (each bone the chain of its nearest ancestor-or-self part
            // bone); the wrap test counts trunk-class particles; the band is taken over the particles that are not arm-class, by arclength on the trunk
            // polyline continued straight past both ends
            var cls = ChainClasses(g, bones);
            var path = new ClothPath(trunk.P);
            var ts = new List<(int p, float s)>();
            int n = g.ParticleCount;
            for (int i = 0; i < n; i++)
            {
                if (!ClothOpenings.Counted(loops, g.Island[i], OpeningRule)) continue;
                countedN++;
                if (cls[i] == ClassTrunk) trunkNear++;
                if (cls[i] != ClassArm) ts.Add((i, path.Project(x[i])));
            }
            if (trunkNear == 0 || trunkNear < Math.Max(BandMinParticles, (int)Math.Ceiling(BandShare * countedN)) || ts.Count == 0) return null;
            // 04:03 (1): 16 sectors of azimuth about the trunk polyline (the hips' frame); per sector its own extreme (lowest for a top, highest otherwise)
            var hips = BodyBone("cf_J_Hips");
            float3 ref1 = hips ? (float3)hips.forward : new float3(0f, 0f, 1f);
            var sector = new int[ts.Count];
            var ext = new float[BandSectors];
            for (int k = 0; k < BandSectors; k++) ext[k] = top ? float.PositiveInfinity : float.NegativeInfinity;
            for (int q = 0; q < ts.Count; q++)
            {
                var (p, s) = ts[q];
                float3 d = path.Dir(s), v = x[p] - path.At(s);
                v -= d * math.dot(v, d);
                float3 e1 = ref1 - d * math.dot(ref1, d);
                e1 = math.lengthsq(e1) > 1e-12f ? math.normalize(e1) : math.normalize(math.cross(d, new float3(1f, 0f, 0f)) + 1e-6f);
                float3 e2 = math.cross(d, e1);
                float ang = math.atan2(math.dot(v, e2), math.dot(v, e1));
                int k = math.clamp((int)math.floor((ang + math.PI) / (2f * math.PI / BandSectors)), 0, BandSectors - 1);
                sector[q] = k;
                ext[k] = top ? math.min(ext[k], s) : math.max(ext[k], s);
            }
            end = top ? float.PositiveInfinity : float.NegativeInfinity;
            for (int k = 0; k < BandSectors; k++) if (!float.IsInfinity(ext[k])) end = top ? math.min(end, ext[k]) : math.max(end, ext[k]);
            foreach (float w in new[] { BandWidth, BandWidthWide })
            {
                var l = new List<int>();
                var covered = new bool[BandSectors];
                for (int q = 0; q < ts.Count; q++)
                    if (math.abs(ts[q].s - ext[sector[q]]) <= w) { l.Add(ts[q].p); covered[sector[q]] = true; }
                width = w;
                if (l.Count >= BandMinRing || w == BandWidthWide)
                {
                    lastBandSectors = 0;
                    foreach (bool b in covered) if (b) lastBandSectors++;
                    l.Sort();
                    return l.ToArray();
                }
            }
            return null;
        }

        const byte ClassTrunk = 0, ClassArm = 1, ClassLeg = 2;
        /// <summary>The band's sectors of azimuth (04:03 (1)) and how many the last band covered.</summary>
        public const int BandSectors = 16;
        int lastBandSectors;

        /// <summary>Per particle its chain's class by its bone weights (03:51 (1)): trunk, arm or leg; a bone with no part bone above it counts as trunk.</summary>
        byte[] ChainClasses(ClothGraph g, Transform[] bones)
        {
            var partOf = new Dictionary<Transform, byte>();
            var names = new Dictionary<string, byte>(StringComparer.Ordinal);
            foreach (var (part, bone) in PartBones)
                names[bone] = part.StartsWith("upperarm_", StringComparison.Ordinal) || part.StartsWith("forearm_", StringComparison.Ordinal) || part.StartsWith("hand_", StringComparison.Ordinal) ? ClassArm
                            : part.StartsWith("thigh_", StringComparison.Ordinal) || part.StartsWith("shin_", StringComparison.Ordinal) || part.StartsWith("foot_", StringComparison.Ordinal) ? ClassLeg : ClassTrunk;
            byte Of(Transform t)
            {
                if (!t) return ClassTrunk;
                if (partOf.TryGetValue(t, out byte c)) return c;
                byte r = ClassTrunk;
                for (var a = t; a; a = a.parent) if (names.TryGetValue(a.name, out byte k) && BodyBone(a.name) == a) { r = k; break; }
                partOf[t] = r;
                return r;
            }
            int n = g.ParticleCount;
            var res = new byte[n];
            var sum = new float[3];
            for (int i = 0; i < n; i++)
            {
                sum[0] = sum[1] = sum[2] = 0f;
                int4 bi = g.BoneIndex[i];
                float4 bw = g.BoneWeight[i];
                for (int k = 0; k < 4; k++)
                {
                    if (!(bw[k] > 0f) || bi[k] < 0 || bones == null || bi[k] >= bones.Length) continue;
                    sum[Of(bones[bi[k]])] += bw[k];
                }
                res[i] = sum[ClassArm] > sum[ClassTrunk] && sum[ClassArm] >= sum[ClassLeg] ? ClassArm : sum[ClassLeg] > sum[ClassTrunk] ? ClassLeg : ClassTrunk;
            }
            return res;
        }

        /// <summary>A floor patch's height under <paramref name="p"/> (the nearest grid node; the feet's plane), NaN without a floor.</summary>
        internal static float FloorHeight(ClothFloor f, float3 p)
        {
            if (f == null || !f.On || f.Heights == null || f.Heights.Length == 0) return float.NaN;
            if (f.Dims.x <= 1 && f.Dims.y <= 1) return f.Heights[0];
            int i = math.clamp((int)math.round((p.x - f.Origin.x) / ClothFloor.Cell), 0, f.Dims.x - 1);
            int k = math.clamp((int)math.round((p.z - f.Origin.y) / ClothFloor.Cell), 0, f.Dims.y - 1);
            return f.Heights[i + k * f.Dims.x];
        }

        /// <summary>
        /// (C) of the 03:36 rule: an opening's path. An arm's or a leg's: its chain to the tip; a waist (and a bottom's both-legs hem): down the trunk to the
        /// crotch, then the legs' midpoints (knees, ankles, toes); a top's hem or neck (and a top's both-legs hem): up the trunk to the head's top, straight on.
        /// </summary>
        ClothPath PathFor(ClothOpeningRow r, bool top, List<Chain> chains)
        {
            var c = r.Chain;
            if (c != null && (c.StartsWith("arm_", StringComparison.Ordinal) || c.StartsWith("leg_", StringComparison.Ordinal)))
            {
                var ch = chains.Find(x => x.Name == c);
                return ch != null && ch.P.Count >= 2 ? new ClothPath(ch.P) : null;
            }
            var trunk = chains.Find(x => x.Name == "trunk");
            if (trunk == null || trunk.P.Count < 2) return null;
            bool upward = r.Name == ClothOpeningNames.Neck || (top && r.Name == ClothOpeningNames.Hem);
            if (upward) return new ClothPath(trunk.P);
            var pts = new List<float3>(trunk.P);
            pts.Reverse();
            // 04:13 (3): a waist ends at the ankles: the crotch, the mid-knees, the mid-ankles (the end); nothing below
            foreach (var pair in new[] { ("cf_J_LegLow01_L", "cf_J_LegLow01_R"), ("cf_J_Foot01_L", "cf_J_Foot01_R") })
            {
                var a = BodyBone(pair.Item1);
                var b = BodyBone(pair.Item2);
                if (a && b) pts.Add(0.5f * ((float3)a.position + (float3)b.position));
            }
            return new ClothPath(pts) { EndsAtFeet = true };
        }

        /// <summary>
        /// The 03:21 rule's crossing: per chain the segment crossing the loop's plane nearest the centre (within 1.0 r, |cos| &gt;= 0.5, parameter in
        /// [-0.1, 1.1]); the chain (two legs without the trunk: legs), the segment, the crossing's distance and its place along the chain on
        /// <paramref name="row"/>, and the loop's name by the chain (a trunk loop: waist here; a top's trunk loops are named after, 03:36 (B)).
        /// </summary>
        void Cross(List<Chain> chains, float3 c, float3 n, float r, ClothOpeningRow row)
        {
            var best = new Dictionary<string, (float dist, int seg, float t)>();
            foreach (var ch in chains)
                for (int k = 0; k + 1 < ch.P.Count; k++)
                {
                    float3 a = ch.P[k], ab = ch.P[k + 1] - a;
                    float len = math.length(ab);
                    if (len < 1e-6f) continue;
                    float den = math.dot(ab, n);
                    if (math.abs(den) / len < CrossCos) continue;
                    float t = math.dot(c - a, n) / den;
                    if (t < -CrossMargin || t > 1f + CrossMargin) continue;
                    float dist = math.distance(a + ab * t, c);
                    if (dist > CrossReach * r) continue;
                    if (!best.TryGetValue(ch.Name, out var o) || dist < o.dist) best[ch.Name] = (dist, k, t);
                }
            if (best.Count == 0) return;
            Chain Of(string name) => chains.Find(x => x.Name == name);
            if (!best.ContainsKey("trunk") && best.ContainsKey("leg_L") && best.ContainsKey("leg_R"))
            {
                var bl = best["leg_L"];
                var br = best["leg_R"];
                row.Chain = "legs";
                row.Name = ClothOpeningNames.Hem;
                row.Segment = Of("leg_L").N[bl.seg] + ">" + Of("leg_L").N[bl.seg + 1] + " + " + Of("leg_R").N[br.seg] + ">" + Of("leg_R").N[br.seg + 1];
                row.CrossDistance = math.min(bl.dist, br.dist);
                row.CrossT = bl.seg + bl.t;
                return;
            }
            string which = null;
            float bd = float.PositiveInfinity;
            foreach (var kv in best) if (kv.Value.dist < bd || (kv.Value.dist == bd && string.CompareOrdinal(kv.Key, which) < 0)) { bd = kv.Value.dist; which = kv.Key; }
            var w = best[which];
            var chn = Of(which);
            row.Chain = which;
            row.Segment = chn.N[w.seg] + ">" + chn.N[w.seg + 1];
            row.CrossDistance = w.dist;
            row.CrossT = w.seg + w.t;
            if (which.StartsWith("arm_", StringComparison.Ordinal)) row.Name = which.EndsWith("_L", StringComparison.Ordinal) ? ClothOpeningNames.SleeveL : ClothOpeningNames.SleeveR;
            else if (which.StartsWith("leg_", StringComparison.Ordinal)) row.Name = which.EndsWith("_L", StringComparison.Ordinal) ? ClothOpeningNames.LegL : ClothOpeningNames.LegR;
            else row.Name = ClothOpeningNames.Waist;
        }

        /// <summary>Per island the islands joined to it by island attachments (transitively, itself included).</summary>
        internal static Dictionary<int, HashSet<int>> AttachedIslands(ClothGraph g)
        {
            var adj = new Dictionary<int, HashSet<int>>();
            for (int k = 0; k < g.Attach.Length; k++)
            {
                int a = g.Island[g.Attach[k].x], b = g.Island[g.Attach[k].y];
                if (a < 0 || b < 0 || a == b) continue;
                if (!adj.TryGetValue(a, out var la)) adj[a] = la = new HashSet<int>();
                if (!adj.TryGetValue(b, out var lb)) adj[b] = lb = new HashSet<int>();
                la.Add(b); lb.Add(a);
            }
            var res = new Dictionary<int, HashSet<int>>();
            for (int i = 0; i < g.IslandCount; i++)
            {
                var set = new HashSet<int> { i };
                var st = new Stack<int>();
                st.Push(i);
                while (st.Count > 0)
                {
                    int v = st.Pop();
                    if (!adj.TryGetValue(v, out var nb)) continue;
                    foreach (int w2 in nb) if (set.Add(w2)) st.Push(w2);
                }
                res[i] = set;
            }
            return res;
        }

        /// <summary>The ragdoll parts whose bones lie nearest <paramref name="c"/> (point distance), the nearest and the second.</summary>
        void NearestParts(float3 c, out string p1, out float d1, out string p2, out float d2)
        {
            p1 = p2 = null;
            d1 = d2 = float.PositiveInfinity;
            foreach (var (part, bone) in PartBones)
            {
                var t = BodyBone(bone);
                if (!t) continue;
                float d = math.distance((float3)t.position, c);
                if (d < d1) { p2 = p1; d2 = d1; p1 = part; d1 = d; }
                else if (d < d2) { p2 = part; d2 = d; }
            }
        }

        /// <summary>The ragdoll part nearest a point (a stuck slide's place).</summary>
        public void NearestPartName(float3 c, out string part) => NearestParts(c, out part, out _, out _, out _);

        /// <summary>Up along the spine (cf_J_Spine01 to cf_J_Neck), else the hips' up.</summary>
        internal float3 SpineUp()
        {
            var a = BodyBone("cf_J_Spine01");
            var b = BodyBone("cf_J_Neck");
            if (a && b)
            {
                float3 d = (float3)(b.position - a.position);
                if (math.lengthsq(d) > 1e-12f) return math.normalize(d);
            }
            return HipsUp();
        }

        internal float3 HipsUp()
        {
            var h = BodyBone("cf_J_Hips");
            return h ? (float3)h.up : new float3(0f, 1f, 0f);
        }

        /// <summary>The character's forward on the ground plane (its root's), else world z.</summary>
        internal float3 Forward()
        {
            var t = R?.Root ? R.Root.transform : null;
            float3 f = t ? (float3)t.forward : new float3(0f, 0f, 1f);
            f.y = 0f;
            return math.lengthsq(f) > 1e-12f ? math.normalize(f) : new float3(0f, 0f, 1f);
        }

        /// <summary>The unit direction from bone <paramref name="a"/> to bone <paramref name="b"/>, else <paramref name="fallback"/>.</summary>
        float3 Segment(string a, string b, float3 fallback)
        {
            var ta = BodyBone(a);
            var tb = BodyBone(b);
            if (!ta || !tb) return fallback;
            float3 d = (float3)(tb.position - ta.position);
            return math.lengthsq(d) > 1e-12f ? math.normalize(d) : fallback;
        }

        /// <summary>s of the ragdoll's sizes: the left thigh's length (LegUp00 to LegLow01) / 4.2; 0 when a bone is missing.</summary>
        float ThighS()
        {
            var a = BodyBone("cf_J_LegUp00_L");
            var b = BodyBone("cf_J_LegLow01_L");
            return a && b ? Vector3.Distance(a.position, b.position) / 4.2f : 0f;
        }

        /// <summary>The largest dot(p - <paramref name="from"/>, <paramref name="axis"/>) over the field's inside nodes (0 without a field).</summary>
        internal static float FieldFarthest(BodyField f, float3 from, float3 axis)
        {
            if (f == null || f.Disposed || !f.Grid.IsCreated) return 0f;
            var dims = f.Dims;
            float best = float.NegativeInfinity;
            int sy = dims.x, sz = dims.x * dims.y;
            for (int k = 0; k < dims.z; k++)
                for (int j = 0; j < dims.y; j++)
                    for (int i = 0; i < dims.x; i++)
                    {
                        if (!(f.Grid[i + j * sy + k * sz] <= 0f)) continue;
                        float3 p = f.Origin + new float3(i, j, k) * f.Voxel;
                        float t = math.dot(p - from, axis);
                        if (t > best) best = t;
                    }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }
    }

    public sealed partial class ClothPart
    {
        /// <summary>
        /// The loops of a still instance named on the character (cloth.openings; the listing with <paramref name="all"/>): the 03:21 rule's openings in
        /// index order, or every loop; null when there is no such instance. <paramref name="rule"/> is not read (the 03:21 rule's filter is fixed: 8 edges,
        /// no radius bar, the quarter island); it stays for the contract's signature.
        /// </summary>
        public List<ClothOpeningRow> Openings(string nodeId, ClothGarmentKey key, bool all = false, ClothOpeningRule? rule = null)
        {
            var c = CharaOf(nodeId);
            var i = InstanceOf(nodeId, key);
            if (c == null || i == null) return null;
            return c.Openings(i, all);
        }
    }

    // ------------------------------------------------------------ the take-off (spec 7.5; the R-C contract's section 3, T1-T5)

    /// <summary>(7.3) Stage A's order (spec 7.5): a parameter the lead fixes after OB10.</summary>
    public static class TakeOffPlan
    {
        public const string MainFirst = "mainFirst", LimbsFirst = "limbsFirst";
        /// <summary>The order every take-off uses unless its begin names one.</summary>
        public static string Order = MainFirst;
    }

    /// <summary>(7.3) How a take-off begins (ClothPart.TakeOff).</summary>
    public sealed class TakeOffBegin
    {
        /// <summary>The canonical part key (clothes:&lt;kind&gt; or acc:&lt;id&gt;): every still cloth instance of the part whose renderer is active runs stages A-C, one
        /// after another in the ordinal order of the renderers' names (spec 7.5).</summary>
        public string Part;
        /// <summary>A piece (spec 8.6): its index in <see cref="ClothPart.Pieces"/> of the instance <see cref="Renderer"/> names; stages C and D for the piece alone.
        /// -1: the whole part (Renderer null).</summary>
        public int Piece = -1;
        public string Renderer;
        /// <summary>Stage B's aside target (a script's «drop here»); null: 3 units along the character's forward axis.</summary>
        public Vector3? At;
        /// <summary>Stage A's order; null: <see cref="TakeOffPlan.Order"/>.</summary>
        public string Order;
        /// <summary>The panel's «Take off»: ClothChara.ActionFrameMs (16 ms) a frame; false: a command's (fixed steps; any frame budget gives the same bits).</summary>
        public bool Action;
        /// <summary>
        /// Stage D, C's (spec 7.5): called once by R, synchronously, in the frame the last fall ended, with the fallen shapes on the copies. C opens the
        /// transaction «Take off», bakes the part (6.8's BakeMake: Centre true, Hide false, Store false) unless no item is wanted or no graphics device draws, sets
        /// the slot off (StudioOps.SetClothesStates with HS2's couplings; an accessory hidden), stores <see cref="TakeOffFallen.Drapes"/> (a piece's remove
        /// operation) in one ClothEditCommand, commits, and returns the result (its Value is C's). A failed result means C rolled its transaction back.
        /// </summary>
        public Func<TakeOffFallen, OpResult> StageD;
        /// <summary>(R, tests) Stage A's cap; 0: cloth.takeoffSteps.</summary>
        public int Steps;
    }

    /// <summary>(7.3) What R hands to stage D.</summary>
    public sealed class TakeOffFallen
    {
        public string NodeId, Part;
        /// <summary>The instances that fell, in their order; their renderers' names.</summary>
        public readonly List<ClothGarmentKey> Fell = new List<ClothGarmentKey>();
        public readonly List<string> Renderers = new List<string>();
        /// <summary>Renderers of the part that are not cloth (never made cloth, or unreadable): they did not fall and are inactive while D runs (not in the item);
        /// empty for a piece's take-off.</summary>
        public readonly List<string> LeftOut = new List<string>();
        /// <summary>A piece's take-off: the piece and its instance; -1 for a part.</summary>
        public int Piece = -1;
        public ClothGarmentKey PieceKey;
        /// <summary>The drapes C stores in the transaction (a piece's: the tear log with its remove operation, made by S's ClothEdits.AppendTear); empty for a part,
        /// whose drapes go back to the block's (the drape before the take-off).</summary>
        public readonly Dictionary<ClothGarmentKey, ClothDrape> Drapes = new Dictionary<ClothGarmentKey, ClothDrape>();
        /// <summary>The stages' numbers so far.</summary>
        public TakeOffResult Result;
    }

    /// <summary>(7.3) One instance's stages in a take-off (R's addition for OB11; not in a reply).</summary>
    public sealed class TakeOffInstanceRow
    {
        public string Renderer;
        public int Slide, Lift, Fall;
        public bool Stuck, Settled;
        public string StuckAt;
        public int Forced;
        /// <summary>Stage B's move along the character's forward axis, units (after a waist that has left: through the feet, 03:51 (3), ON8; else the aside).</summary>
        public float AsideForward;
        /// <summary>The moves of stage A ("name length -> moved, steps, stuck"); the garment's mean height before and after the fall; its lowest point after it.</summary>
        public readonly List<string> Moves = new List<string>();
        public float FallFrom, FallTo, Lowest;
    }

    /// <summary>(7.3) A take-off's numbers (cloth.takeoff's reply with C's item, unavailable, states and accessory). A take-off never tears (the lead's Q8).</summary>
    public sealed class TakeOffResult
    {
        /// <summary>Steps of stages A (slide), B (lift: rigid and shaping) and C (fall), summed over the instances.</summary>
        public int SlideSteps, LiftSteps, FallSteps;
        /// <summary>Every fall ended by the mean-height rule (moved less than 0.001 units over 30 steps) before its 300 steps.</summary>
        public bool Settled;
        /// <summary>A slide of stage A stuck (spec 7.2 item 4) and ended the stage early; where.</summary>
        public bool Stuck;
        public string StuckAt;
        /// <summary>Particles lifted with the body's contact off (stage B); the openings forced ("&lt;renderer&gt;: &lt;opening name&gt;"; cloth.takeoffForced names them); empty when the forced garment had no opening classified (cloth.takeoffForced then names the renderers).</summary>
        public int Forced;
        public readonly List<string> OpeningsForced = new List<string>();
        /// <summary>The renderers that fell; those left out (not cloth; cloth.takeoffLeftOut; empty for a piece's take-off).</summary>
        public readonly List<string> Renderers = new List<string>();
        public readonly List<string> LeftOut = new List<string>();
        /// <summary>Stage D's result (C's; its Value is C's take-off reply); null when D did not run (refused, cancelled).</summary>
        public OpResult StageD;
        public bool Cancelled;
        /// <summary>The body parts a ring passed through (04:03 (3), ON9): ragdoll part names in the order first crossed, no duplicates, empty when none.</summary>
        public List<string> Crossed = new List<string>();
        /// <summary>(R's addition) Each instance's stages (OB11 prints them).</summary>
        public readonly List<TakeOffInstanceRow> Instances = new List<TakeOffInstanceRow>();
    }

    /// <summary>(7.3) A take-off in progress (the 7.2 DrapeRun's shape).</summary>
    public sealed class TakeOffRun
    {
        List<Action<TakeOffRun>> waiting;

        public bool Done;
        /// <summary>Refused, cancelled or failed (busy with cloth.busyTool or cloth.followPlays, unavailable "cancelled: ...", bad_args, not_found, D's code); null when it ended.</summary>
        public string ErrorCode, Error;
        public TakeOffResult Result;

        /// <summary>Runs <paramref name="then"/> once when done (at once when already done), on the main thread.</summary>
        public void WhenDone(Action<TakeOffRun> then)
        {
            if (then == null) return;
            if (Done) { Call(then); return; }
            (waiting ??= new List<Action<TakeOffRun>>()).Add(then);
        }

        internal static TakeOffRun Failed(string code, string error) => new TakeOffRun { Done = true, ErrorCode = code, Error = error, Result = new TakeOffResult() };

        internal void Finish(string code = null, string error = null)
        {
            if (Done) return;
            ErrorCode = code;
            Error = error;
            Done = true;
            var w = waiting;
            waiting = null;
            if (w == null) return;
            foreach (var a in w) Call(a);
        }

        void Call(Action<TakeOffRun> a)
        {
            try { a(this); }
            catch (Exception e) { Debug.LogWarning("cloth: a take-off run's callback threw: " + e); }
        }
    }

    public sealed partial class ClothPart
    {
        /// <summary>cloth.takeoffSteps (60-4800, default 1200): the cap of a take-off's stage A, all its slides together (spec 7.5).</summary>
        public static int TakeOffSteps = 1200;
        /// <summary>cloth.followQuietMs (100-5000, default 500): how long a grab's target stands still before its follow releases (spec 9.4), real time.</summary>
        public static int FollowQuietMs = 500;

        /// <summary>The take-offs whose last fall ended this frame: their stage D runs at the end of LateApply, outside its loop over the characters (T2).</summary>
        readonly List<ClothChara> takeOffEnds = new List<ClothChara>();

        internal void QueueTakeOffEnd(ClothChara c) { if (!takeOffEnds.Contains(c)) takeOffEnds.Add(c); }

        /// <summary>Stage D of the take-offs whose fall ended in this frame (the end of LateApply).</summary>
        void RunTakeOffEnds()
        {
            if (takeOffEnds.Count == 0) return;
            var l = new List<ClothChara>(takeOffEnds);
            takeOffEnds.Clear();
            foreach (var c in l) c.FinishTakeOff();
        }

        /// <summary>
        /// cloth.takeoff and the panel's «Take off» (spec 7.5): stages A-C over frames (cancel: CancelSession; no entry), then <see cref="TakeOffBegin.StageD"/> once,
        /// then the instances back to their block's drapes. Refused as a done run: busy (cloth.busyTool; cloth.followPlays), not_found (no still cloth instance of the
        /// part, no such piece), bad_args (a live instance), unavailable (not built).
        /// </summary>
        public TakeOffRun TakeOff(string nodeId, TakeOffBegin b)
        {
            var c = CharaOf(nodeId);
            if (c == null) return TakeOffRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            if (b == null || string.IsNullOrEmpty(b.Part)) return TakeOffRun.Failed(CommandCodes.BadArgs, "part: a part key");
            return c.BeginTakeOff(b);
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>The frame budget of a UI action (spec 7.2: the panel's buttons and «Take off» are watched, not dragged), ms.</summary>
        public const int ActionFrameMs = 16;

        /// <summary>Begins a take-off on this character (ClothPart.TakeOff).</summary>
        internal TakeOffRun BeginTakeOff(TakeOffBegin b) => BeginTakeOff(b, null);

        TakeOffRun BeginTakeOff(TakeOffBegin b, TakeOffRun into)
        {
            if (Waiting != null) return TakeOffRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " waits for the character to stand still");
            if (Session != null)
            {
                if (!Session.Relaxing) return TakeOffRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " is running");
                FinishSession(Session);
                Part.Runtime?.ApplyNow();   // the committed entry rebuilds the instances before the take-off reads them (commit, then begin)
            }
            if (settle != null) return TakeOffRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a " + (settle.Resettle ? "re-settle" : "settle") + " of " + NodeId + " is running");
            if (Buried || Suspended || R == null) return TakeOffRun.Failed(ClothPart.Unavailable, "character " + NodeId + " is not drawn now");
            string part = ClothPartKeys.Canonical(b.Part) ?? b.Part;
            var targets = new List<ClothInstance>();
            foreach (var i in Instances)
            {
                if (!ClothPartKeys.Same(i.Key.Part, part) || i.Sim == null || i.Sleeping) continue;
                if (i.IsLive) return TakeOffRun.Failed(CommandCodes.BadArgs, "a live garment is not taken off; set mode still first");
                targets.Add(i);
            }
            if (targets.Count == 0) return TakeOffRun.Failed(CommandCodes.NotFound, "no still cloth instance of " + part + " is shown now");
            if (b.Piece >= 0)
            {
                // a piece (spec 8.6; OB8): the one still instance Renderer names (or the part's only one) and its piece; stages C and D for the piece alone
                var named = b.Renderer != null ? targets.FindAll(x => x.Key.Renderer == b.Renderer) : targets;
                if (named.Count != 1)
                    return TakeOffRun.Failed(CommandCodes.NotFound, b.Renderer != null ? "no still cloth instance of " + part + " renderer \"" + b.Renderer + "\" is shown now" : part + " has " + named.Count + " cloth renderers: name the piece's");
                var pi = named[0];
                if (b.Piece >= pi.PieceSets.Count || pi.Torn == null || pi.Drape == null)
                    return TakeOffRun.Failed(CommandCodes.NotFound, "no piece " + b.Piece + " (" + pi.Key.Renderer + " has " + pi.PieceSets.Count + ")");
                targets = new List<ClothInstance> { pi };
            }
            targets.Sort((x, y) => string.CompareOrdinal(x.Key.Renderer, y.Key.Renderer));
            // R11: a take-off while the character plays waits for its stillness (real time), else busy cloth.followPlays
            if (into == null)
            {
                var wait = new TakeOffRun { Result = new TakeOffResult() };
                if (WaitForStill(() =>
                    {
                        var r = BeginTakeOff(b, wait);
                        if (!ReferenceEquals(r, wait)) { wait.Result = r.Result; wait.Finish(r.ErrorCode, r.Error); }
                    }, (code, why) => wait.Finish(code, why), false, targets[0].Key, DrapeModes.TakeOff)) return wait;
            }
            var sv = Part.SceneValues;
            var res = new TakeOffResult();
            var run = into ?? new TakeOffRun();
            run.Result = res;
            var s = new DrapeSession(this, targets[0], new DrapeBegin { Mode = DrapeModes.TakeOff, Points = new List<Vector3>(), Relax = false, Action = b.Action }, new ExecuteOptions { Record = HistoryMode.None });
            s.TakeOffRun = run;
            s.TakeOffBegin = b;
            s.TakeOffPart = part;
            s.TakeOff = new ClothTakeOffRun(this, s, targets, b, res);
            // the part's renderers shown now that are not cloth: they do not fall (left out of the item); for a piece's take-off the part stays worn, so
            // nothing is left out, but every other shown renderer of the part is inactive while D runs all the same
            foreach (var p in Part.WornOf(R))
            {
                if (!ClothPartKeys.Same(p.Part, part)) continue;
                foreach (var w in p.Renderers)
                {
                    var smr = Part.RendererOf(w);
                    if (!smr || !smr.gameObject.activeInHierarchy) continue;
                    if (targets.Exists(t => t.Smr == smr)) continue;
                    if (b.Piece < 0) res.LeftOut.Add(w.Renderer);   // a piece's take-off: the part stays worn, nothing is left out (they are only inactive while D runs)
                    s.LeftOutObjects.Add(smr.gameObject);
                }
            }
            s.In = new Settle { O = s.O, T0 = System.Diagnostics.Stopwatch.GetTimestamp() };
            s.In.Queue.AddRange(targets);
            s.In.Digest = PoseDigest(sv.Voxel, sv.SkinOffset);
            if (s.In.Digest == null) { s.Dispose(); return TakeOffRun.Failed(ClothPart.Unavailable, "this character has no body renderer to bake a field from"); }
            s.In.Sample = SamplePose(sv.Voxel, sv.SkinOffset);
            Session = s;
            Snapshot(s.In);
            // the panel's «Take off» (an action) takes the ready field within the tolerance, as the tool's press does (R-F (g))
            if (FieldMatches(s.In.Digest) || (b.Action && FieldNear())) s.In.TakeField(field, false);
            else
            {
                var fr = RequestField(sv.Voxel, sv.SkinOffset);
                if (fr.Done && fr.ErrorCode != null) { EndSession(s, false, fr.Error, fr.ErrorCode); return run; }
            }
            if (s.In.Field != null) StartSession(s);
            return run;
        }

        /// <summary>
        /// T2-T4: the frame the last fall ended (the part's LateApply, after its loop): the renderers that did not fall made inactive, stage D called once, the
        /// activity put back, every instance back to its block, the session ended without an entry of R's, the run finished with D's result.
        /// </summary>
        internal void FinishTakeOff()
        {
            var s = Session;
            if (s?.TakeOff == null || !s.TakeOff.Done || s.InStageD) return;
            var res = s.TakeOff.Result;
            var fallen = new TakeOffFallen { NodeId = NodeId, Part = s.TakeOffPart, Result = res };
            foreach (var i in s.TakeOff.Touched) { fallen.Fell.Add(i.Key); fallen.Renderers.Add(i.Key.Renderer); }
            fallen.LeftOut.AddRange(res.LeftOut);
            OpResult d = null;
            var hidden = new List<GameObject>();
            ClothInstance pieceOf = null;
            List<int[]> shown = null;
            s.InStageD = true;
            try
            {
                foreach (var g in s.LeftOutObjects) if (g && g.activeSelf) { g.SetActive(false); hidden.Add(g); }
                if (s.TakeOffBegin.Piece >= 0 && s.TakeOff.Touched.Count == 1)
                {
                    pieceOf = s.TakeOff.Touched[0];
                    string why = ClothTakeOffRun.PieceRemoval(pieceOf, s.TakeOffBegin.Piece, fallen);
                    if (why != null) d = OpResult.Fail(CommandCodes.Internal, "the piece could not be removed: " + why);
                    else shown = ClothTakeOffRun.ShowOnly(pieceOf, s.TakeOffBegin.Piece);
                }
                if (d == null && s.TakeOffBegin.StageD != null) d = s.TakeOffBegin.StageD(fallen);
            }
            catch (Exception e)
            {
                Debug.LogWarning("cloth: a take-off's stage D threw: " + e);
                d = OpResult.Fail(CommandCodes.Internal, "the take-off's last stage failed: " + e.Message);
            }
            finally
            {
                if (shown != null) ClothTakeOffRun.ShowAgain(pieceOf, shown);
                foreach (var g in hidden) if (g) g.SetActive(true);
                s.InStageD = false;
            }
            res.StageD = d;
            Session = null;
            var touched = new List<ClothInstance>(s.TakeOff.Touched);
            var run = s.TakeOffRun;
            var r = s.Result;
            try
            {
                // every instance back to its block: the drape before (a part's), the entry as D left it (a piece's: the next Apply rebuilds from it)
                foreach (var i in touched) if (i.Sim != null && i.Smr && Instances.Contains(i)) { i.KeptAhead = false; i.Rebuild(); }
                Part.MarkDirtyChara(NodeId);
                CoverageDirty = true;
            }
            finally
            {
                s.Dispose();
                r.Committed = d != null && d.Ok;
                if (d == null) run.Finish();
                else if (!d.Ok) run.Finish(d.Code ?? CommandCodes.Internal, d.Message);
                else run.Finish();
                Part.RaiseSessionEnded(NodeId, r);
            }
        }

        /// <summary>A take-off's cancel (T1): every instance it touched back to its block, no entry, D never called.</summary>
        void CancelTakeOff(DrapeSession s, string why, string code)
        {
            Session = null;
            var res = s.TakeOff.Result;
            res.Cancelled = true;
            s.Result.Cancelled = true;
            try
            {
                s.TakeOff.Dispose();
                foreach (var i in s.TakeOff.Touched) if (i.Sim != null && i.Smr && Instances.Contains(i)) i.Rebuild();
            }
            finally
            {
                s.Dispose();
                s.TakeOffRun.Finish(code ?? ClothPart.Unavailable, why ?? "cancelled: the take-off was cancelled");
                Part.RaiseSessionEnded(NodeId, s.Result);
            }
        }

        /// <summary>The lower layers of a settle or a session for <paramref name="inst"/> (the take-off's instances one after another).</summary>
        internal void SetLayersOf(Settle s, ClothInstance inst, in ClothParams prm) => SetSettleLayers(s, inst, prm);

        /// <summary>A take-off's work of one frame (AdvanceSession): its instances checked, the field waited for, then its stages under the frame's budget
        /// (a UI action's 16 ms); the last fall's end queues stage D for the end of the part's LateApply.</summary>
        void AdvanceTakeOff(DrapeSession s, double budgetMs)
        {
            if (s.InStageD || s.TakeOff.Done) return;
            foreach (var t in s.TakeOff.Targets)
            {
                if (t.Sim == null || !Instances.Contains(t)) { EndSession(s, false, "cancelled: the garment went"); return; }
                if (t.Sleeping) { EndSession(s, false, "cancelled: the garment is hidden"); return; }
            }
            if (!s.Started)
            {
                s.In.Waited++;
                if (s.In.Field == null)
                {
                    PollField();
                    if (s.In.Field == null)
                    {
                        if (Baking) return;
                        EndSession(s, false, "the field bake failed", CommandCodes.Internal);
                        return;
                    }
                }
                StartSession(s);
                if (Session != s) return;
            }
            if (s.TakeOff.Advance(s.B.Action ? ActionFrameMs : budgetMs)) Part.QueueTakeOffEnd(this);
        }
    }

    public sealed partial class ClothPart
    {
        /// <summary>The character is synced at the next Apply (its block is read again).</summary>
        internal void MarkDirtyChara(string id) { if (active && id != null) dirty.Add(id); }
    }

    // ------------------------------------------------------------ a ring moved along the body in stages (the slide; the take-off's stage A)

    /// <summary>
    /// An opening's ring moved along the body (spec 7.2): each free particle of the loop held by its own grab (radius 0, one particle; the drag's compliance);
    /// the hold (the 03:21 rule's default, or the caller's): with a set of particles each held by a weak grab (compliance 1e-3) whose target is its start plus
    /// the ring's displacement. The ring's targets are their starts plus the ring centre's displacement moved out of the colliders to the contact distance
    /// (the anchor-out projection, two steps along the gradient). Targets move in stages (spec 6.3, the kernel's ClothStages; an interactive move steps its
    /// displacement towards its goal by at most one stage per stepsPer steps); the last stage holds until the ring's mean arclength is within 0.02 of its
    /// targets' (<see cref="RingGap"/>; the weak hold does not count) or the hold's 120 steps are spent. Stuck: the ring's mean progress over the last 20 steps under 0.001 units a
    /// step while its targets are ahead by more than 0.05 units, both in the move's direction. Its grabs are the last ones of the instance (added after the entry's), released together.
    /// </summary>
    internal sealed class ClothRingMove
    {
        public const float RingStrength = 0.8f, HoldCompliance = 1e-3f;
        public const int StuckWindow = 20;
        public const float StuckRate = 0.001f, StuckAhead = 0.05f;
        /// <summary>The grab ids of a ring move (above the entry's 1..16 and a drag's 0x7202).</summary>
        public const int GrabBase = 0x73100000;

        readonly ClothSim sim;
        readonly ClothCollision col;
        public readonly int[] Ring;
        readonly float3[] ringStart;
        readonly int[] others;
        readonly float3[] othersStart;
        public readonly ClothPath Path;
        /// <summary>The ring centre's arclength on the path at the start.</summary>
        public readonly float S0;
        public readonly float3 CentreStart;
        public readonly ClothStages Stages;
        public readonly bool Interactive;
        readonly float stage, contact;
        readonly int stepsPer;
        readonly int firstGrab;
        float goal, cur;
        int stageNow = -1, sinceStage, held;
        readonly List<float> progress = new List<float>();
        public int Steps;
        public bool Stuck, Ended, Released;
        public int Held => others.Length;

        /// <summary>
        /// A ring move of <paramref name="loop"/>'s free particles by <paramref name="length"/> units of arclength along <paramref name="path"/> (the 03:36 rule:
        /// every particle gets the translation P(s0 + d) - P(s0)). <paramref name="hold"/>: the particles held weakly with the ring (null: the ring alone).
        /// <paramref name="contact"/>: the contact distance of the ring's targets.
        /// </summary>
        public ClothRingMove(ClothSim sim, ClothCollision col, int[] loop, ClothPath path, float length, bool[] hold, float ringCompliance, float contact, int stepsPer, float stage, bool interactive)
        {
            this.sim = sim;
            this.col = col;
            var s = sim.State;
            var ring = new List<int>();
            var inRing = new HashSet<int>();
            foreach (int p in loop) if (Free(s, p) && inRing.Add(p)) ring.Add(p);
            Ring = ring.ToArray();
            ringStart = new float3[Ring.Length];
            var c = double3.zero;
            for (int k = 0; k < Ring.Length; k++) { ringStart[k] = s.X[Ring[k]]; c += (double3)ringStart[k]; }
            CentreStart = Ring.Length > 0 ? (float3)(c / Ring.Length) : float3.zero;
            Path = path;
            double ss = 0;
            for (int k = 0; k < Ring.Length; k++) ss += path.Project(ringStart[k]);
            S0 = Ring.Length > 0 ? (float)(ss / Ring.Length) : path.Project(CentreStart);
            deepRun = new int[Ring.Length];
            this.contact = contact;
            this.stepsPer = math.max(1, stepsPer);
            this.stage = stage > 0f ? stage : ClothStages.DefaultStage;
            Interactive = interactive;
            goal = interactive ? 0f : length;
            Stages = new ClothStages(interactive ? 0f : math.abs(length), this.stage, this.stepsPer);
            var o = new List<int>();
            if (hold != null) for (int i = 0; i < s.Count && i < hold.Length; i++) if (hold[i] && !inRing.Contains(i) && Free(s, i)) o.Add(i);
            others = o.ToArray();
            othersStart = new float3[others.Length];
            for (int k = 0; k < others.Length; k++) othersStart[k] = s.X[others[k]];
            var gr = sim.Grabs;
            firstGrab = gr.Count;
            int id = GrabBase;
            foreach (int p in Ring) AddOne(gr, s, id++, p, ringCompliance);
            foreach (int p in others) AddOne(gr, s, id++, p, HoldCompliance);
        }

        static bool Free(ClothState s, int i) => s.InvMass[i] > 0f && !s.IsFrozen(i);

        /// <summary>ClothGrabs.Add of one particle with radius 0: the particle alone, weight 1, offset 0 (the same lists Add writes, without its scan).</summary>
        static void AddOne(ClothGrabs g, ClothState s, int id, int p, float compliance)
        {
            float3 c = s.X[p];
            g.Particle.Add(p); g.Weight.Add(1f); g.Offset.Add(float3.zero);
            s.Wake(p);
            s.Flags[p] = (byte)(s.Flags[p] | ClothFlags.Grabbed);
            g.Start.Add(g.Particle.Length);
            g.Target0.Add(c); g.Target1.Add(c); g.Compliance.Add(compliance); g.Force.Add(0f); g.Id.Add(id);
        }

        /// <summary>The goal of an interactive move (units of arclength from the start).</summary>
        public void SetGoal(float along) { if (Interactive) goal = along; }

        /// <summary>The ring's centre now (mean of its particles).</summary>
        public float3 CentreNow()
        {
            var x = sim.State.X;
            var c = double3.zero;
            foreach (int p in Ring) c += (double3)x[p];
            return Ring.Length > 0 ? (float3)(c / Ring.Length) : float3.zero;
        }

        /// <summary>The ring centre's progress along the path (units of arclength).</summary>
        public float Progress()
        {
            var x = sim.State.X;
            double ss = 0;
            foreach (int p in Ring) ss += Path.Project(x[p]);
            return Ring.Length > 0 ? (float)(ss / Ring.Length) - S0 : 0f;
        }

        /// <summary>The scene's floor (04:03 (2): no ring target below its height + the contact distance; null: none) and the contact distance.</summary>
        public ClothFloor Floor;
        /// <summary>The body field (crossed: ring particles deeper than 0.15 for at least 3 consecutive steps) and the namer of the nearest body part.</summary>
        public BodyField Field;
        public Func<float3, string> PartAt;
        /// <summary>The body parts the ring passed through (04:03 (3), ON9): nearest the ring particles that stayed deeper than 0.15 for 3 steps.</summary>
        public readonly List<string> Crossed = new List<string>();
        int[] deepRun;
        /// <summary>A waist's ring came within 0.1 units of its path's end (the mid-ankles) with its goal there or beyond (the lead's 04:23 and 04:30:
        /// arrived, not stuck; every other opening goes straight on past its end).</summary>
        public bool Arrived;
        public const float ArriveWithin = 0.1f;
        public const float CrossedDepth = 0.15f;
        public const int CrossedSteps = 3;

        /// <summary>The displacement the targets stand at now and the goal (units of arclength).</summary>
        public float Current => cur;
        public float Goal => goal;

        void Target(float along)
        {
            var g = sim.Grabs;
            var fields = col.Fields.AsArray();
            var shapes = col.Shapes.AsArray();
            float3 d = Path.At(S0 + along) - Path.At(S0);
            // the lead's 04:30 (absolute, from the od12 table): each ring target is its start plus the whole translation, moved out of the body to the
            // contact distance and not under the floor's height + contact
            for (int k = 0; k < Ring.Length; k++)
            {
                int gi = firstGrab + k;
                float3 t = ClothSolver.AnchorOut(ringStart[k] + d, fields, shapes, contact);
                float fh = ClothChara.FloorHeight(Floor, t);
                if (!float.IsNaN(fh) && t.y < fh + contact) t.y = fh + contact;
                g.Target0[gi] = g.Target1[gi];
                g.Target1[gi] = t;
            }
            for (int k = 0; k < others.Length; k++)
            {
                int gi = firstGrab + Ring.Length + k;
                g.Target0[gi] = g.Target1[gi];
                g.Target1[gi] = othersStart[k] + d;
            }
        }

        /// <summary>
        /// The hold's measure (the lead's rule for R-F (f)): the ring's mean arclength on the path against its targets' mean arclength (units). The last stage
        /// holds until it is within the reach (0.02) or the stuck rule fires or the hold's steps are spent; the weakly held particles do not count.
        /// </summary>
        public float RingGap()
        {
            var g = sim.Grabs;
            var x = sim.State.X;
            double a = 0, t = 0;
            for (int k = 0; k < Ring.Length; k++)
            {
                a += Path.Project(x[Ring[k]]);
                t += Path.Project(g.Target1[firstGrab + k]);
            }
            return Ring.Length > 0 ? (float)(Math.Abs(a - t) / Ring.Length) : 0f;
        }

        /// <summary>Sets the targets of the step about to run. True while the move has steps to run.</summary>
        public bool BeforeStep()
        {
            if (Ended || Released) return false;
            if (!Interactive)
            {
                if (Stages.Count == 0) { Ended = true; return false; }
                int k = Stages.StageOf(Steps);
                if (k != stageNow)
                {
                    stageNow = k;
                    cur = goal * Stages.Fraction(k);
                    Target(cur);
                }
                return true;
            }
            if (sinceStage <= 0 && cur != goal)
            {
                cur = math.abs(goal - cur) <= stage ? goal : cur + math.clamp(goal - cur, -stage, stage);
                Target(cur);
                sinceStage = stepsPer;
            }
            return true;
        }

        /// <summary>After a step: the grabs held, the progress and the stuck rule. True when the move ended (its stages and hold, or stuck).</summary>
        public bool AfterStep()
        {
            Steps++;
            sim.Grabs.Hold();
            if (sinceStage > 0) sinceStage--;
            held = Interactive && cur == goal ? held + 1 : 0;
            float p = Progress();
            progress.Add(p);
            if (Field != null && !Field.Disposed)
            {
                var x = sim.State.X;
                for (int k = 0; k < Ring.Length; k++)
                {
                    float3 xp = x[Ring[k]];
                    deepRun[k] = Field.Sample(xp, out float dd, out _) && dd < -CrossedDepth ? deepRun[k] + 1 : 0;
                    if (deepRun[k] == CrossedSteps && PartAt != null)
                    {
                        string part = PartAt(xp);
                        if (part != null && !Crossed.Contains(part)) Crossed.Add(part);
                    }
                }
            }
            if (Path.EndsAtFeet && !Interactive && S0 + goal >= Path.Length - 1e-4f && S0 + p >= Path.Length - ArriveWithin) { Arrived = true; Ended = true; return true; }
            if (progress.Count > StuckWindow)
            {
                // in the move's direction (R-F, RF3): a negative move's progress is negative, and a ring ahead of its commanded place is not stuck
                float dir = cur < 0f ? -1f : 1f;
                float rate = dir * (p - progress[progress.Count - 1 - StuckWindow]) / StuckWindow;
                if (rate < StuckRate && dir * (cur - p) > StuckAhead) { Stuck = true; Ended = true; }
            }
            if (!Interactive && Stages.Ended(Steps, RingGap())) Ended = true;
            return Ended;
        }

        /// <summary>An interactive move has reached its goal: the targets there and the ring's mean arclength within the reach of its targets', or the hold's
        /// steps spent (spec 6.3 with the lead's rule for R-F (f)).</summary>
        public bool CaughtUp() => Ended || (cur == goal && sinceStage <= 0 && (RingGap() <= ClothStages.DefaultReach || held >= ClothStages.DefaultHoldSteps));

        /// <summary>Releases the move's grabs (the last ones of the instance) together.</summary>
        public void Release()
        {
            if (Released) return;
            Released = true;
            var g = sim.Grabs;
            var s = sim.State;
            // a cancel rebuilt the instance before the session's disposal: the sim of the move is gone, its grabs with it
            if (g == null || s == null) return;
            if (g.Count < firstGrab) return;
            int pa = g.Start[firstGrab];
            for (int k = pa; k < g.Particle.Length; k++) { int p = g.Particle[k]; s.Flags[p] = (byte)(s.Flags[p] & ~ClothFlags.Grabbed); }
            g.Particle.ResizeUninitialized(pa); g.Weight.ResizeUninitialized(pa); g.Offset.ResizeUninitialized(pa);
            g.Start.ResizeUninitialized(firstGrab + 1);
            g.Target0.ResizeUninitialized(firstGrab); g.Target1.ResizeUninitialized(firstGrab); g.Compliance.ResizeUninitialized(firstGrab);
            g.Force.ResizeUninitialized(firstGrab); g.Id.ResizeUninitialized(firstGrab);
            for (int k = 0; k < g.Particle.Length; k++) { int p = g.Particle[k]; s.Flags[p] = (byte)(s.Flags[p] | ClothFlags.Grabbed); }
            if (s.Count > 0) s.Wake(0);
        }

        /// <summary>The hold of an opening by the 03:21 rule's default (or <paramref name="whole"/> when the caller gave one): per particle, held or not; null: the
        /// ring alone.</summary>
        internal static bool[] HoldOf(ClothGraph g, ClothOpeningRow o, bool? whole)
        {
            string h = whole == false ? ClothSlideHold.Ring : whole == true ? ClothSlideHold.Garment : o.Hold ?? ClothSlideHold.Ring;
            if (h == ClothSlideHold.Ring) return null;
            var held = new bool[g.ParticleCount];
            if (h == ClothSlideHold.Garment) { for (int i = 0; i < held.Length; i++) held[i] = true; return held; }
            var set = ClothChara.AttachedIslands(g);
            set.TryGetValue(o.Island, out var islands);
            for (int i = 0; i < held.Length; i++) held[i] = islands != null && islands.Contains(g.Island[i]);
            return held;
        }
    }

    // ------------------------------------------------------------ the take-off's stages on one character

    /// <summary>The stages of a take-off (spec 7.5) over the instances of one part, one after another; a DrapeSession of mode takeoff holds it.</summary>
    internal sealed class ClothTakeOffRun
    {
        public const float Near = 0.3f, Clear = 0.3f, Aside = 3f, FallDamping = 8f, FallStill = 0.001f;
        public const int LiftSteps = 30, ShapeSteps = 30, FallCap = 300, FallWindow = 30;

        enum Phase { Next, Slide, LiftMove, LiftShape, Fall, Done }

        readonly ClothChara c;
        readonly DrapeSession s;
        public readonly List<ClothInstance> Targets;
        public readonly List<ClothInstance> Touched = new List<ClothInstance>();
        public readonly TakeOffResult Result;
        readonly TakeOffBegin b;
        readonly int capA;
        int ti = -1, stepsA;
        Phase phase = Phase.Next;
        ClothInstance cur;
        NativeArray<float4x4> skin;
        ClothParams prm;
        TakeOffInstanceRow row;
        readonly List<(ClothOpeningRow o, float length)> moves = new List<(ClothOpeningRow, float)>();
        int mi;
        ClothRingMove move;
        List<ClothOpeningRow> openings;
        bool skippedA;
        float3[] bStart;
        float3 lift, aside;
        int bk;
        readonly List<float> meanY = new List<float>();
        int[] strayIdx, strayNear;
        float3[] strayOff;
        ClothSeams seamsBefore;
        /// <summary>(OB8) A piece's take-off: its particles; null for a part.</summary>
        bool[] pieceSet;

        public ClothTakeOffRun(ClothChara c, DrapeSession s, List<ClothInstance> targets, TakeOffBegin b, TakeOffResult result)
        {
            this.c = c;
            this.s = s;
            Targets = targets;
            this.b = b;
            Result = result;
            Result.Settled = true;
            capA = b.Steps > 0 ? b.Steps : ClothPart.TakeOffSteps;
        }

        public bool Done => phase == Phase.Done;
        public ClothInstance Current => cur;
        /// <summary>slide, lift, fall (the stage running), item (stage D).</summary>
        public string Stage => phase == Phase.Slide || phase == Phase.Next ? "slide" : phase == Phase.LiftMove || phase == Phase.LiftShape ? "lift" : phase == Phase.Fall ? "fall" : "item";
        /// <summary>The steps done over the plan's bound (0-1).</summary>
        public float Progress
        {
            get
            {
                int per = capA + LiftSteps + ShapeSteps + FallCap;
                int done = Result.SlideSteps + Result.LiftSteps + Result.FallSteps;
                return Targets.Count == 0 ? 1f : Mathf.Clamp01(done / (float)(per * Targets.Count));
            }
        }

        /// <summary>The work until <paramref name="budgetMs"/> is spent (0: to the end), at least one step. True when every instance has fallen.</summary>
        public bool Advance(double budgetMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (phase != Phase.Done)
            {
                bool stepped = true;
                switch (phase)
                {
                    case Phase.Next: NextInstance(); stepped = false; break;
                    case Phase.Slide: stepped = StepSlide(); break;
                    case Phase.LiftMove: StepLiftMove(); break;
                    case Phase.LiftShape: StepLiftShape(); break;
                    case Phase.Fall: StepFall(); break;
                }
                if (stepped && budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) break;
            }
            if (cur != null && cur.Sim != null) cur.WritePort(skin);
            return phase == Phase.Done;
        }

        void NextInstance()
        {
            if (cur != null) FinishInstance();
            ti++;
            if (ti >= Targets.Count) { phase = Phase.Done; cur = null; return; }
            cur = Targets[ti];
            Touched.Add(cur);
            row = new TakeOffInstanceRow { Renderer = cur.Key.Renderer };
            Result.Instances.Add(row);
            Result.Renderers.Add(cur.Key.Renderer);
            var In = s.In;
            if (!In.Skins.TryGetValue(cur, out skin))
            {
                skin = new NativeArray<float4x4>(cur.Skin.Length, Allocator.Persistent);
                cur.ReadSkin(skin);
                In.Skins[cur] = skin;
            }
            // the edit solve of 7.2 (spec 7.4a, P2b): gravity 0, quasi-static, the max distance lifted, friction 0; the drape's rests from the start; never tears
            prm = ClothEditSolve.Params(cur.Params(c.Part.SceneValues, true), cur.Values.Compression, true);
            prm.QuasiStatic = true;
            prm.OverrideFriction = true;
            prm.OverrideStaticFriction = 0f;
            prm.OverrideKineticFriction = 0f;
            prm.TearLimit = 0f;
            c.SetLayersOf(In, cur, prm);
            In.Floor?.Apply(In.Col);   // the session's floor patch back (a previous instance's fall replaced it): stages A and B solve on the floor the ring's targets use
            cur.Anchors(In.Col, prm, skin);
            var st = cur.Sim.State;
            st.ResetToAnchors();
            st.HoldFrozenHere();
            In.Grabs.TryGetValue(cur, out var points);
            cur.RegrabHere(points);
            using (var start = new NativeArray<float3>(st.X, Allocator.TempJob))
                ClothEditSolve.StartRests(cur.Sim.Graph, st, start, cur.Values.Shrink, cur.Values.ShrinkMoved);
            if (b.Piece >= 0) { BeginPieceFall(); return; }
            PairStrays(st);
            // the plan of stage A: the openings classified on the source at the request's pose
            var src = new NativeArray<float3>(st.Count, Allocator.TempJob);
            var now = new NativeArray<float3>(st.X, Allocator.TempJob);
            try
            {
                cur.SourceAt(skin, src);
                openings = c.OpeningsIn(cur.Key.Part, cur.Sim.Graph, cur.Bones, src, now, false, In.Field);
            }
            finally { src.Dispose(); now.Dispose(); }
            moves.Clear();
            mi = 0;
            var mains = openings.FindAll(o => o.Main);
            var limbs = openings.FindAll(o => IsLimb(o.Name) && !o.Left);
            if (mains.Count > 0)
            {
                var a = new List<(ClothOpeningRow, float)>();
                foreach (var o in mains) a.Add((o, AlongToEnd(o) + (o.EndsAtFeet ? 0f : ClothChara.SlideBeyond)));
                var l = new List<(ClothOpeningRow, float)>();
                foreach (var o in limbs) l.Add((o, AlongToEnd(o) + ClothChara.SlideBeyond));
                bool limbsFirst = (b.Order ?? TakeOffPlan.Order) == TakeOffPlan.LimbsFirst;
                moves.AddRange(limbsFirst ? l : a);
                moves.AddRange(limbsFirst ? a : l);
            }
            else
                foreach (var o in openings) moves.Add((o, AlongToEnd(o) + (o.EndsAtFeet ? 0f : ClothChara.SlideBeyond)));
            skippedA = moves.Count == 0;
            phase = Phase.Slide;
            move = null;
        }

        /// <summary>
        /// (OB8) A piece's take-off: no stage A or B; the piece's particles released (thawed, detached), every other particle held where it is (inverse mass 0
        /// for the fall only: the instance is rebuilt from its block after stage D), no strays carried; then stage C.
        /// </summary>
        void BeginPieceFall()
        {
            var st = cur.Sim.State;
            pieceSet = new bool[st.Count];
            foreach (int p in cur.PieceSets[b.Piece]) if (p >= 0 && p < st.Count) pieceSet[p] = true;
            strayIdx = null;
            for (int i = 0; i < st.Count; i++)
            {
                if (pieceSet[i]) { st.Thaw(i); st.Detach(i); }
                else { st.InvMass[i] = 0f; st.V[i] = float3.zero; }
            }
            st.WakeAll();
            skippedA = true;
            BeginFall();
        }

        /// <summary>(OB8) The live triangles of the torn mesh whose three corners' particles are the piece's.</summary>
        static List<int> PieceTriangles(ClothInstance i, int piece)
        {
            var l = new List<int>();
            var set = new HashSet<int>(i.PieceSets[piece]);
            var rp = i.Sim.Graph.RenderToParticle;
            var t = i.Torn;
            for (int k = 0; k < t.TriangleTotal; k++)
            {
                if (!t.IsAlive(k)) continue;
                bool all = true;
                for (int c = 0; c < 3 && all; c++) { int v = t.Corner(k, c); all = v >= 0 && v < rp.Length && set.Contains(rp[v]); }
                if (all) l.Add(k);
            }
            return l;
        }

        /// <summary>
        /// (OB8, stage D's input) One tear-log operation of kind remove (the piece's live triangles) appended to a clone of the instance's drape (its log kept),
        /// handed to C in <see cref="TakeOffFallen.Drapes"/> with the piece; null, or why it could not be made.
        /// </summary>
        internal static string PieceRemoval(ClothInstance i, int piece, TakeOffFallen fallen)
        {
            if (i?.Sim == null || i.Torn == null || i.Drape == null || piece < 0 || piece >= i.PieceSets.Count) return "no such piece";
            var tris = PieceTriangles(i, piece);
            if (tris.Count == 0) return "the piece holds no drawn triangle";
            var op = new ClothTearOp { Kind = ClothTearOp.KindRemove };
            foreach (int k in tris) op.Triangles.Add(ClothTriangleChange.RemoveOf(k));
            var d = i.Drape.Clone();
            if (ClothEdits.AppendTear(d, op, i.Torn.Clone(), out string why) < 0) return why;
            fallen.Piece = piece;
            fallen.PieceKey = i.Key;
            fallen.Drapes[i.Key] = d;
            return null;
        }

        /// <summary>(OB8) While stage D bakes: the copy draws the piece's triangles alone (each submesh's list filtered, a doubled copy's back half with it); the
        /// lists as they were, for <see cref="ShowAgain"/>; null when the copy is not an owned one.</summary>
        internal static List<int[]> ShowOnly(ClothInstance i, int piece)
        {
            var m = i.Copy;
            if (!m || !ClothMeshes.MayWrite(m)) return null;
            var set = new HashSet<int>(i.PieceSets[piece]);
            var rp = i.Sim.Graph.RenderToParticle;
            int front = rp.Length;
            bool In(int v) { if (v >= front && i.Doubled) v -= front; return v >= 0 && v < front && set.Contains(rp[v]); }
            var saved = new List<int[]>();
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tri = m.GetTriangles(s);
                saved.Add(tri);
                var l = new List<int>();
                for (int j = 0; j + 2 < tri.Length; j += 3)
                    if (In(tri[j]) && In(tri[j + 1]) && In(tri[j + 2])) { l.Add(tri[j]); l.Add(tri[j + 1]); l.Add(tri[j + 2]); }
                m.SetTriangles(l, s, false);
            }
            return saved;
        }

        /// <summary>(OB8) The copy's lists put back after stage D (also when it threw or was refused).</summary>
        internal static void ShowAgain(ClothInstance i, List<int[]> saved)
        {
            var m = i?.Copy;
            if (!m || saved == null || !ClothMeshes.MayWrite(m)) return;
            for (int s = 0; s < saved.Count && s < m.subMeshCount; s++) m.SetTriangles(saved[s], s, false);
        }

        static bool IsLimb(string n) => n == ClothOpeningNames.SleeveL || n == ClothOpeningNames.SleeveR || n == ClothOpeningNames.LegL || n == ClothOpeningNames.LegR;

        static float AlongToEnd(ClothOpeningRow o) => float.IsNaN(o.Remaining) ? 0f : Math.Max(0f, o.Remaining);

        float Contact => c.Part.SceneValues.SkinOffset + cur.Values.Thickness * 0.5f;

        /// <summary>One step of stage A (false when no step ran: the stage ended).</summary>
        bool StepSlide()
        {
            if (move == null)
            {
                while (mi < moves.Count && stepsA < capA)
                {
                    var (o, len) = moves[mi];
                    if (o.Path == null) { mi++; continue; }
                    // a limb that has left its opening by now is not slid (a main opening always is); the length to its path's end from where it is now
                    float3 cNow = CentreOf(o.Particles);
                    float sNow = o.Path.Project(cNow);
                    bool left = o.EndsAtFeet ? o.Path.Length - sNow <= ClothChara.WaistLeft : o.Path.Left(cNow, RadiusOf(o.Particles, cNow));
                    float lenNow = o.Main ? len : Math.Max(0f, o.Path.Length - sNow) + (o.EndsAtFeet ? 0f : ClothChara.SlideBeyond);
                    if (left) { mi++; continue; }
                    var hold = ClothRingMove.HoldOf(cur.Sim.Graph, o, null);
                    var ring = new ClothRingMove(cur.Sim, s.In.Col, o.Particles, o.Path, lenNow, hold, ClothEditSolve.GrabCompliance(ClothRingMove.RingStrength), Contact,
                                                 ClothStages.DefaultStepsPer, ClothStages.DefaultStage, false);
                    ring.Floor = s.In.Floor;
                    ring.Field = s.In.Field;
                    ring.PartAt = p => { c.NearestPartName(p, out string part); return part; };
                    if (ring.Ring.Length > 0 && lenNow > 0f) { move = ring; moveRow = o; moveLen = lenNow; break; }
                    ring.Release();
                    mi++;
                }
                if (move == null) { BeginLift(); return false; }
            }
            if (stepsA >= capA || !move.BeforeStep()) { EndMove(); return false; }
            cur.Sim.Step(s.In.Col, prm);
            stepsA++;
            row.Slide++;
            Result.SlideSteps++;
            if (move.AfterStep()) EndMove();
            return true;
        }

        ClothOpeningRow moveRow;
        float moveLen;

        float RadiusOf(int[] ps, float3 c)
        {
            var x = cur.Sim.State.X;
            double r = 0;
            foreach (int p in ps) r += math.distance((double3)x[p], (double3)c);
            return ps.Length > 0 ? (float)(r / ps.Length) : 0f;
        }

        float3 CentreOf(int[] ps)
        {
            var x = cur.Sim.State.X;
            var c = double3.zero;
            foreach (int p in ps) c += (double3)x[p];
            return ps.Length > 0 ? (float3)(c / ps.Length) : float3.zero;
        }

        void EndMove()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            row.Moves.Add(moveRow.Name + "#" + moveRow.Loop + " " + moveLen.ToString("0.###", inv) + " -> " + move.Progress().ToString("0.###", inv) + " in " + move.Steps + " steps (held " + move.Held + ")" + (move.Stuck ? " stuck" : ""));
            if (move.Stuck && !Result.Stuck)
            {
                Result.Stuck = true;
                row.Stuck = true;
                c.NearestPartName(move.CentreNow(), out string part);
                row.StuckAt = Result.StuckAt = part;
            }
            bool stuck = move.Stuck;
            foreach (var part in move.Crossed) if (!Result.Crossed.Contains(part)) Result.Crossed.Add(part);
            move.Release();
            move = null;
            mi++;
            // a stuck slide ends stage A early (spec 7.5); so does its cap
            if (stuck || stepsA >= capA) mi = moves.Count;
        }

        void BeginLift()
        {
            var st = cur.Sim.State;
            var x = st.X;
            int n = st.Count;
            // from stage B on the strays move with the garment (they stayed on the skin through stage A)
            FollowStrays();
            // the openings whose limb has not left now (the source's classification, the positions now); particles still within 0.3 units of the body
            List<ClothOpeningRow> now;
            var src = new NativeArray<float3>(n, Allocator.TempJob);
            var xn = new NativeArray<float3>(x, Allocator.TempJob);
            try
            {
                cur.SourceAt(skin, src);
                now = c.OpeningsIn(cur.Key.Part, cur.Sim.Graph, cur.Bones, src, xn, false, s.In.Field);
            }
            finally { src.Dispose(); xn.Dispose(); }
            var notLeft = now.FindAll(o => !o.Left);
            var f = s.In.Field;
            int near = 0;
            for (int i = 0; i < n; i++) if (f != null && f.Sample(x[i], out float d, out _) && d < Near) near++;
            // 03:51 (3): a waist that has left goes forward through the feet (ON8), not forced
            var waist = now.Find(o => o.Main && o.EndsAtFeet);
            bool waistLeft = waist != null && waist.Left;
            int forced = !waistLeft && (skippedA || notLeft.Count > 0) ? near : 0;
            row.Forced = forced;
            Result.Forced += forced;
            if (forced > 0) foreach (var o in notLeft) Result.OpeningsForced.Add(cur.Key.Renderer + ": " + o.Name);
            if (waistLeft && !b.At.HasValue)
            {
                float3 fwd = c.Forward();
                float lo0 = float.PositiveInfinity;
                for (int i = 0; i < n; i++) lo0 = math.min(lo0, math.dot(x[i], fwd));
                float clear = ClothChara.FieldFarthest(f, float3.zero, fwd) + Clear - lo0;
                lift = float3.zero;
                aside = fwd * math.max(Aside, clear);
                bStart = new float3[n];
                for (int i = 0; i < n; i++) bStart[i] = x[i];
                bk = 0;
                row.AsideForward = math.length(aside);
                phase = Phase.LiftMove;
                return;
            }
            // the lift's axis: the main opening's, else the first opening's, else up the spine (a top) or down the legs
            float3 axis;
            var main = openings.Find(o => o.Main) ?? (openings.Count > 0 ? openings[0] : null);
            if (main != null) axis = (float3)main.Axis;
            else axis = ClothChara.TopLike(cur.Key.Part) ? c.SpineUp() : -c.HipsUp();
            // lifted until the garment clears the body along the axis by 0.3 units, then aside
            float lo = float.PositiveInfinity;
            for (int i = 0; i < n; i++) lo = math.min(lo, math.dot(x[i], axis));
            float body = ClothChara.FieldFarthest(f, float3.zero, axis);
            lift = axis * math.max(0f, body + Clear - lo);
            var centre = float3.zero;
            for (int i = 0; i < n; i++) centre += x[i];
            centre /= math.max(1, n);
            aside = b.At.HasValue ? (float3)b.At.Value - (centre + lift) : c.Forward() * Aside;
            // the move along the character's forward axis (R-F (d): the row said 0 for every main but a waist although the aside ran)
            row.AsideForward = math.dot(aside, c.Forward());
            bStart = new float3[n];
            for (int i = 0; i < n; i++) bStart[i] = x[i];
            bk = 0;
            phase = Phase.LiftMove;
        }

        void StepLiftMove()
        {
            // rigid (kinematic, no solve): the lift, then aside, over 30 steps in proportion to their lengths
            bk++;
            float la = math.length(lift), lb = math.length(aside), tot = la + lb;
            float t = (float)bk / LiftSteps * tot;
            float3 off = bk >= LiftSteps ? lift + aside : t <= la ? (la > 0f ? lift * (t / la) : float3.zero) : lift + (lb > 0f ? aside * ((t - la) / lb) : float3.zero);
            var st = cur.Sim.State;
            for (int i = 0; i < st.Count; i++)
            {
                float3 p = bStart[i] + off;
                st.X[i] = p; st.P[i] = p; st.X0[i] = p; st.V[i] = float3.zero;
            }
            row.Lift++;
            Result.LiftSteps++;
            if (bk >= LiftSteps) { bk = 0; phase = Phase.LiftShape; }
        }

        void StepLiftShape()
        {
            if (bk == 0)
            {
                // released from the skin (no anchor holds it here) and from a freeze's hold (a frozen particle would stay where the garment was worn: R-F (e));
                // the contact references where it is now
                var st = cur.Sim.State;
                for (int i = 0; i < st.Count; i++) { st.Thaw(i); st.Detach(i); }
                st.WakeAll();
                prm.RelativeContact = false;
                FollowStrays();
            }
            cur.Sim.Step(s.In.Col, prm);
            FollowStrays();
            bk++;
            row.Lift++;
            Result.LiftSteps++;
            if (bk >= ShapeSteps) BeginFall();
        }

        void BeginFall()
        {
            var st = cur.Sim.State;
            var g = cur.Sim.Graph;
            int n = st.Count;
            // gravity, damping 8, 7.1's friction, the body's contact absolute, the drape's rests kept
            var p = cur.Params(c.Part.SceneValues, true);
            p.Damping = FallDamping;
            p.RelativeContact = false;
            p.UseEdgeTarget = prm.UseEdgeTarget;
            p.UseBendTarget = prm.UseBendTarget;
            p.UseAttachTarget = prm.UseAttachTarget;
            p.Compression = prm.Compression;
            p.TearLimit = 0f;
            prm = p;
            // the floor under where the garment is now (the map's height grid, else the feet's plane), the session's obstacles
            int b0 = 0;
            while (pieceSet != null && b0 < n - 1 && !pieceSet[b0]) b0++;
            var bounds = new Bounds((Vector3)st.X[b0], Vector3.zero);
            for (int i = b0 + 1; i < n; i++) if (pieceSet == null || pieceSet[i]) bounds.Encapsulate((Vector3)st.X[i]);
            var floor = new ClothFloor();
            floor.Build(c.Part.Runtime, c.R, bounds, c.Part.SceneValues.Floor);
            floor.Apply(s.In.Col);
            s.In.Col.ClearLayers();
            // stray particles follow their nearest non-stray particle at their worn offset (paired at the instance's start: PairStrays)
            // an island without an attachment that does not count: fall-only attachments to the largest island (seams of kind 0 that never break)
            var extra = pieceSet != null ? new List<int2>() : FallAttachments(g, st);
            if (extra.Count > 0)
            {
                var old = cur.Sim.Seams;
                int k0 = old?.Count ?? 0;
                var pairs = new int2[k0 + extra.Count];
                var brk = new float[pairs.Length];
                var kind = new byte[pairs.Length];
                for (int k = 0; k < k0; k++)
                {
                    pairs[k] = new int2(g.ParticleVertex[old.Pairs[k].x], g.ParticleVertex[old.Pairs[k].y]);
                    brk[k] = old.Break[k];
                    kind[k] = old.Kind[k];
                }
                for (int k = 0; k < extra.Count; k++) { pairs[k0 + k] = new int2(g.ParticleVertex[extra[k].x], g.ParticleVertex[extra[k].y]); brk[k0 + k] = float.MaxValue; kind[k0 + k] = 0; }
                var seams = ClothSeams.FromRenderPairs(g, pairs, brk, kind);
                for (int k = 0; k < k0 && k < seams.Count; k++) { seams.Rest[k] = old.Rest[k]; seams.Broken[k] = old.Broken[k]; }
                for (int k = k0; k < seams.Count; k++) seams.Rest[k] = math.distance(st.X[seams.Pairs[k].x], st.X[seams.Pairs[k].y]);
                seamsBefore = old;
                cur.Sim.Seams = seams;
            }
            meanY.Clear();
            meanY.Add(MeanY(st));
            row.FallFrom = meanY[0];
            bk = 0;
            phase = Phase.Fall;
        }

        /// <summary>The mean height of the garment (a piece's: of the piece's particles).</summary>
        float MeanY(ClothState st)
        {
            double y = 0;
            int n = 0;
            for (int i = 0; i < st.Count; i++)
            {
                if (pieceSet != null && !pieceSet[i]) continue;
                y += st.X[i].y;
                n++;
            }
            return (float)(y / Math.Max(1, n));
        }

        /// <summary>Particle pairs joining each island that has no island attachment and does not count to its nearest particle of the largest island.</summary>
        static List<int2> FallAttachments(ClothGraph g, ClothState st)
        {
            var l = new List<int2>();
            int n = st.Count, islands = g.IslandCount;
            if (islands <= 1) return l;
            var size = new int[islands];
            var attached = new bool[islands];
            for (int i = 0; i < n; i++) if (g.Island[i] >= 0) size[g.Island[i]]++;
            for (int k = 0; k < g.Attach.Length; k++)
            {
                var a = g.Attach[k];
                if (g.Island[a.x] >= 0) attached[g.Island[a.x]] = true;
                if (g.Island[a.y] >= 0) attached[g.Island[a.y]] = true;
            }
            int largest = 0;
            for (int k = 1; k < islands; k++) if (size[k] > size[largest]) largest = k;
            for (int isl = 0; isl < islands; isl++)
            {
                if (isl == largest || attached[isl] || size[isl] == 0 || (double)size[isl] >= 0.25 * size[largest]) continue;
                for (int i = 0; i < n; i++)
                {
                    if (g.Island[i] != isl || (st.Flags[i] & ClothFlags.Stray) != 0) continue;
                    int best = -1;
                    float bd = float.PositiveInfinity;
                    for (int j = 0; j < n; j++)
                    {
                        if (g.Island[j] != largest) continue;
                        float d = math.distancesq(st.X[i], st.X[j]);
                        if (d < bd) { bd = d; best = j; }
                    }
                    if (best >= 0) l.Add(new int2(i, best));
                }
            }
            return l;
        }

        void StepFall()
        {
            var st = cur.Sim.State;
            cur.Sim.Step(s.In.Col, prm);
            FollowStrays();
            bk++;
            row.Fall++;
            Result.FallSteps++;
            meanY.Add(MeanY(st));
            bool still = meanY.Count > FallWindow && Math.Abs(meanY[meanY.Count - 1] - meanY[meanY.Count - 1 - FallWindow]) < FallStill;
            if (still || bk >= FallCap)
            {
                row.Settled = still;
                if (!still) Result.Settled = false;
                row.FallTo = meanY[meanY.Count - 1];
                float lo = float.PositiveInfinity;
                for (int i = 0; i < st.Count; i++) if (pieceSet == null || pieceSet[i]) lo = math.min(lo, st.X[i].y);
                row.Lowest = lo;
                phase = Phase.Next;
            }
        }

        /// <summary>
        /// The stray rule's pairs (spec 7.5 stage C), taken on the worn shape at the instance's start (R-F (e)): each stray particle (in no kept triangle, pinned
        /// to the skin) with its nearest non-stray particle and its offset from it there. Taken later (after stage A or the lift) the offset would reach from the
        /// moved garment back to the worn place, and the strays would hang there.
        /// </summary>
        void PairStrays(ClothState st)
        {
            int n = st.Count;
            var stray = new List<int>();
            for (int i = 0; i < n; i++) if ((st.Flags[i] & ClothFlags.Stray) != 0) stray.Add(i);
            strayIdx = stray.ToArray();
            strayNear = new int[stray.Count];
            strayOff = new float3[stray.Count];
            for (int k = 0; k < stray.Count; k++)
            {
                int best = -1;
                float bd = float.PositiveInfinity;
                float3 xs = st.X[stray[k]];
                for (int i = 0; i < n; i++)
                {
                    if ((st.Flags[i] & ClothFlags.Stray) != 0) continue;
                    float d = math.distancesq(st.X[i], xs);
                    if (d < bd) { bd = d; best = i; }
                }
                strayNear[k] = best;
                strayOff[k] = best >= 0 ? xs - st.X[best] : float3.zero;
            }
        }

        /// <summary>The strays at their partners plus their worn offsets, their anchors with them (they stay pinned: the solve holds them there), from stage B on.</summary>
        void FollowStrays()
        {
            if (strayIdx == null || cur?.Sim == null) return;
            var st = cur.Sim.State;
            for (int k = 0; k < strayIdx.Length; k++)
            {
                int q = strayNear[k];
                if (q < 0) continue;
                float3 p = st.X[q] + strayOff[k];
                int i = strayIdx[k];
                st.X[i] = p; st.P[i] = p; st.X0[i] = p; st.V[i] = float3.zero; st.Anchor[i] = p; st.AnchorOut[i] = p;
            }
        }

        /// <summary>The instance's fall ended: its seams put back, its fallen shape into its copy (the session's skin matrices).</summary>
        void FinishInstance()
        {
            if (cur?.Sim == null) return;
            if (seamsBefore != null) { var fall = cur.Sim.Seams; cur.Sim.Seams = seamsBefore; fall?.Dispose(); seamsBefore = null; }
            cur.WritePort(skin);
        }

        /// <summary>A cancel: the move's grabs released, the fall's seams put back (the instances are rebuilt by the caller).</summary>
        public void Dispose()
        {
            move?.Release();
            move = null;
            if (seamsBefore != null)
            {
                // with the instance's sim gone (it disposed the fall's seams it held) the set-aside seams are disposed here
                if (cur?.Sim != null) { var fall = cur.Sim.Seams; cur.Sim.Seams = seamsBefore; fall?.Dispose(); }
                else seamsBefore.Dispose();
                seamsBefore = null;
            }
        }
    }
}
