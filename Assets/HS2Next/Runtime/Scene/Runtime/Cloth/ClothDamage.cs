// Damage sets (7.3a): «Quick tear» at a «Damage» amount - one click of the button (or cloth.damage) on a cloth garment makes a set of
// tears at plausible places, as a Tear-mode session of the garment that places its own operations (73f's form, DrapeQuickTear.cs holds its shared helpers):
//   the amount     a in (0, 1]: the record's Amount, else the garment's part value `damage` (0.5); light 25 %, medium 50 %, heavy 85 % (spec 9.1)
//   the set        tears in the cloth round(0.5 + 3a), mesh holes floor(2.5a), rips from an opening round(0.5 + 1.8a) (a garment with no opening gives them to the
//                  tears), from a = 0.7 torn-away pieces until the click has removed T(a) = 0.05 + (a - 0.7) of the garment's source area, small holes
//                  round(12a) (shader holes of the look entry); sizes as spec 9.1's table. A click never changes «Fray the hems» (the owner's trial, the lead's
//                  ruling R1 of 2026-11-13: only its switch does)
//   the shapes     tears and holes cut with 6.8's ragged term on 7.3's clip value (spec 8.1: tooth 2 m, random 0.5; A = 1.0 m (0.5 + a) by the lead's ruling);
//                  a tear runs along the weave (P_u or P_v of its start triangle, each with probability 1/2, +-10 degrees) or along a UV seam's chain (turning
//                  less than 20 degrees a node); a heavy set's first hole (and any of radius >= 3 m) has 3-5 triangular flaps hinged on the hole's rim, folded
//                  out by 35 degrees (spec 8.4 as the lead ruled); a rip runs from an opening's ring into the cloth, perpendicular to the ring +-25 degrees, snapped
//                  to the nearer UV axis within 20 degrees, and must cut the outer surface along at least half its length; a piece is the band of the cloth whose
//                  geodesic distance to an arc of an opening's ring (the whole ring round a tube) is under its depth, cut at that value's zero with the ragged term
//                  (the lead's ruling for spec 9.7), tried first by a dry run (one cut-off island of 0.5-1.5 x its area target and nothing else), then removed by
//                  7.3's kind remove
//   the places     triangles drawn with weight area x region (the dominant bone group) x weak spots (the definition's HNCG section 6) x 1.5 near a UV seam,
//                  on the islands of at least a quarter of the largest's area, on the outer surface, away from boundaries (73f's rules); rips and pieces from
//                  the openings 7.3 finds, weighted by their ring's length x 1.5 (hem, sleeves, legs) or 0.7 (neck, waist)
//   random         SplitMix64 from the click's seed in a fixed order: the tears, the mesh holes, the rips, the pieces, the small holes; row k of the click carries
//                  seed + k (its operation's seed); the same seed and amount on the same garment give the same operations, holes and values (QD5)
//   the log        every operation of the click carries the click's group (section 7) and the flag "from a damage set" (with "ragged", "flaps", "a piece's
//                  removal" where they apply); one mesh operation a frame, then the release, the relax and one commit: one entry «Quick tear» holding the drape,
//                  the small holes (with the click's group) in the garment's `looks` entry (DrapeSession.EndWork)
using System;
using System.Collections.Generic;
using System.Globalization;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>(7.3a, spec 9.1, 15.1) A «Quick tear» click's damage members: the amount asked and what the click made (cloth.damage's reply).</summary>
    public sealed partial class DrapeQuickTear
    {
        /// <summary>The click's amount (0 &lt; a &lt;= 1); NaN: the part's `damage` value (the panel's button; cloth.damage's amount / level set it).</summary>
        public float Amount = float.NaN;
        /// <summary>Rips made from an opening; torn-away pieces (each a cut and a kind-5 removal); small holes added to the look entry.</summary>
        public int Rips, Pieces, SmallHoles;
        /// <summary>The click's open share, 0-1 (spec 9.1): the drawn area the click removed (rest space) over the garment's source area.</summary>
        public float Open;
        /// <summary>The definition's weak spots are all 0: nothing placed (the warning / status line «No weak spots: {0} takes no damage»).</summary>
        public bool NoWeakSpots;
        /// <summary>The click's small holes filled the garment's 64: the two nearest merged before a new one (cloth.holes.merged).</summary>
        public bool HolesMerged;

        // ---- what the click used (reports, tests)
        /// <summary>The amount the click made its set at (Amount, or the part's value), and the counts it asked for.</summary>
        public float AmountUsed;
        public int RipsWanted, SmallWanted;
        /// <summary>T(a): the share of the source area the pieces aim at (0 below 0.7); the pieces whose 8 tries all failed.</summary>
        public double PieceShare;
        public int PiecesSkipped;
        /// <summary>(the lead's ruling of 2026-11-12, the second try) Which rule ended the piece stage ("T(a) reached", "3 skipped after half of T(a)",
        /// "8 skipped", "the rows' limit", "no opening", "none asked"), the stage's time over its rows (ms) and its longest atomic step (a try's field and walk, or
        /// its dry run; ms).</summary>
        public string PieceStageEnd;
        public double PieceStageMs, PieceStepMaxMs;
        /// <summary>The click's group in section 7 (every operation of the click carries it, and so do its small holes).</summary>
        public uint Group;
        /// <summary>Rest-space areas (units squared): the garment's source area, the drawn area before and after the click, the pieces' removed area.</summary>
        public double SourceArea, AreaBefore, AreaAfter, PieceArea;
        /// <summary>The openings found at the click's start (named rings rips and pieces start from).</summary>
        public int Openings;
        /// <summary>(print) The openings at the click's start in words: each ring's name, particles, length and island, and whether that island is attached to another.</summary>
        public string OpeningsText;
        /// <summary>(a named behaviour, the lead's ruling of 2026-11-12) The set's first hole at 70 % and above found no place for a hole with flaps (3 mean edges
        /// and its clearance) on this garment: the set has no flapped hole (the flaps do not pass to a smaller hole). <see cref="NoFlapText"/>: the reply's line.</summary>
        public bool NoFlapPlace;
        public string NoFlapText;
        /// <summary>The small holes the click made (rest space, as committed).</summary>
        public readonly List<ClothSmallHole> SmallMade = new List<ClothSmallHole>();
        /// <summary>The main thread's time of the click's work (milliseconds, summed over its frames; the relax and the commit not included).</summary>
        public double Ms;
        /// <summary>(the one-second rule) The start's time (the weights, the openings, the areas), the openings' time (at the click's start), the time from the
        /// session's begin to its first operation's cut, and the frames the click's work spanned.</summary>
        public double StartMs, RingsMs, FirstOpMs;
        public int Frames;
        /// <summary>(print; the pace) The click's longest frame of work (ms) and the budget it ran under (ms; 0: none), its frames that ended at a cut and at the
        /// budget.</summary>
        public double MaxFrameMs, BudgetMs;
        /// <summary>(print; the pace set) The click's frames of work over 35 ms.</summary>
        public int FramesOver35;
        public int CutFrames, BudgetFrames;
        /// <summary>(print; R3b, the lead's ruling of 2026-11-13) The rips' stop term along the mesh: the distance fields the click built (one per ring and
        /// geometry; DrapeSession.OtherAlong) and their time (ms, within the click's work: the pace numbers).</summary>
        public double RipFieldMs;
        public int RipFields;
        /// <summary>
        /// (the one-second rule's measure, the lead's request of 2026-11-12) Stopwatch timestamps of the click's way to its first cut (0: not reached): the drape's
        /// begin entered (after the op's own ApplyNow), the session made (after a wait for the character to stand still), its pose read (digest, sample,
        /// snapshot), the field there (StartSession entered: at once, or after a bake), the settle's start, the session started (the solver's start), the click's
        /// first frame of work, its first cut. The op's call is timed by its caller. <see cref="FieldReady"/>: the field was taken at the begin; else the session
        /// waited <see cref="FieldWaited"/> frames for a bake.
        /// </summary>
        public long EnterTs, BeginTs, PosedTs, FieldTs, SettledTs, StartedTs, FirstWorkTs, FirstCutTs;
        public bool FieldReady;
        public int FieldWaited;
    }

    /// <summary>(7.3a) A damage row's members (a tear, a rip, a hole, a piece's cut or removal, a small hole).</summary>
    public sealed partial class DrapeQuickOp
    {
        /// <summary>(7.3a) A mesh hole's radius as drawn (<see cref="Radius"/> is the radius taken: the drawn one, the first heavy hole's 3 mean edges, or the
        /// radius fitted to a narrower place).</summary>
        public float RadiusDrawn;
        /// <summary>(print) The islands a made mesh hole's circle holds particles of (a: attached to another island), the lead's request after Rc's render row on
        /// BR-Chan's bottom.</summary>
        public string Islands;
        /// <summary>(print; the pace) A piece row's dry runs: the value field, its walk and the cut-off parts over all its tries (ms).</summary>
        public double DryMs;
        /// <summary>(print, only under ClothDamage.LayerPrints; 0 otherwise; the lead's request after Rc's probe on BR-Chan's bottom) A made hole's or piece's triangles before its cut: on the outermost surface
        /// along the garment's outward normal (73f's ray test, QuickCover) or under another layer of the same garment.</summary>
        public int LayerOuter, LayerUnder;
        /// <summary>A rip's or a piece's opening (its name); the first point's distance to that opening's ring (units, world).</summary>
        public string Opening;
        public float StartRing = float.NaN;
        /// <summary>The start triangle's dominant bone group (spec 9.3's regions).</summary>
        public string Region;
        /// <summary>The weave at the start triangle (unit, world: P_u, P_v; zero when its UVs are degenerate), the line's first segment from its start in the start
        /// triangle's plane (unit), the seam's direction there when the tear runs along a UV seam (else zero).</summary>
        public Vector3 Pu, Pv, FirstDir, Seam;
        public bool AlongSeam;
        /// <summary>The ragged term's amplitude (units) and the island's mean edge it came from.</summary>
        public float Ragged, MeanEdge;
        /// <summary>A hole: its axis (outward, world), its flaps k and phase, and per tongue its tip particle and the tongue's length from its chord (units).</summary>
        public Vector3 Axis;
        public int Flaps;
        public float FlapPhase;
        public readonly List<int> FlapTips = new List<int>();
        public readonly List<float> FlapLengths = new List<float>();
        /// <summary>A hole: per tongue the particles it folded out.</summary>
        public readonly List<int[]> FlapTongues = new List<int[]>();
        /// <summary>A piece: its kind (strip, rips, tube), its area target and the cut-off island's area (rest space, units squared), its depth and width (units).</summary>
        public string Piece;
        public float Target, Area, Depth, Width;
        /// <summary>A piece's removal: the triangles it removed.</summary>
        public int Triangles;
        /// <summary>A rip: the share of its line (by length) along which its cut splits triangles of the outer surface (73f's ray test on what the cut splits; a rip
        /// under 0.5 is hidden and drawn again: the lead's ruling of 2026-11-12); NaN for other rows.</summary>
        public float OuterShare = float.NaN;
        /// <summary>The log operation it made (-1: none), with its group and flags.</summary>
        public int Op = -1;
        /// <summary>(the one-second rule) The main thread's time of the row (its places, walks and dry runs, its cut), the cut's own time (the instance's rebuild) and
        /// the frames it spanned.</summary>
        public double Ms, CutMs;
        public int Frames;
        public uint Group;
        public byte Flags;
    }

    /// <summary>(7.3a, spec 9.1, 9.3) The damage set's numbers: the counts and sizes by the amount, the regions and the openings' weights.</summary>
    public static class ClothDamage
    {
        /// <summary>The levels (spec 9.1) and the amount where pieces start.</summary>
        public const float Light = 0.25f, Medium = 0.5f, Heavy = 0.85f, PiecesFrom = 0.7f;
        /// <summary>(tests) The click's placement is not spread over frames: every row runs to its end in one call (the same draws, the same set; the one-second rule's
        /// comparison).</summary>
        public static bool SpreadOff;

        /// <summary>(tests) Made holes and pieces count their triangles outer / under (DrapeQuickOp.LayerOuter, LayerUnder: a print of TearLookTest at
        /// O(row triangles x garment triangles)); off in the product.</summary>
        public static bool LayerPrints;

        /// <summary>Walked tries per element and places drawn per try at most (73f's), pieces skipped before the pieces stop, piece rows at most.</summary>
        public const int Tries = 8, Places = 64, PiecesSkippedMax = 3, PieceRowsMax = 24;

        /// <summary>(the lead's ruling, the second try) Skipped piece rows end the stage only once half of T(a) is removed (then <see cref="PiecesSkippedMax"/>
        /// of them), and never more than this many skipped rows in one click whatever was removed.</summary>
        public const int PiecesSkippedCap = 8;

        /// <summary>
        /// (the lead's ruling of 2026-11-12 after QD9's tally) A mesh hole's own ragged amplitude by its radius: A_h = min(A, 0.15 r), for its rim and its
        /// clearance (r + 1.3 A_h + Me from every boundary segment). The tears keep A = 1.0 m (0.5 + a); a hole's teeth of the tears' A ate the tongues of a 3 m
        /// hole and tripled its clearance.
        /// </summary>
        public const float HoleRagPerRadius = 0.15f;

        /// <summary>The radius that fits a place <paramref name="d"/> from the boundary (r + 1.3 x 0.15 r + Me = d).</summary>
        public static float HoleRadiusFitting(float d, float me) => (d - me) / (1f + 1.3f * HoleRagPerRadius);

        static int Round(double v) => (int)Math.Floor(v + 0.5);

        public static int RipsOf(float a) => a > 0f ? Round(0.5 + 1.8 * a) : 0;
        public static int TearsOf(float a) => a > 0f ? Round(0.5 + 3.0 * a) : 0;
        public static int HolesOf(float a) => a > 0f ? (int)Math.Floor(2.5 * a + 1e-9) : 0;
        public static int SmallHolesOf(float a) => a > 0f ? Round(12.0 * a) : 0;
        /// <summary>T(a) = 0.05 + (a - 0.7) from a = 0.7, else 0 (spec 9.1, 9.7).</summary>
        public static double PieceShareOf(float a) => a >= PiecesFrom ? 0.05 + (a - (double)PiecesFrom) : 0.0;

        /// <summary>A tear's or a rip's length range, a mesh hole's radius range, a small hole's radius range (units; spec 9.1).</summary>
        public static float2 LengthOf(float a) => new float2(0.25f + 0.6f * a, 0.5f + 1.0f * a);
        public static float2 HoleRadiusOf(float a) => new float2(0.08f + 0.2f * a, 0.15f + 0.4f * a);
        public static float2 SmallRadiusOf(float a) => new float2(0.015f, 0.035f + 0.02f * a);

        /// <summary>The regions of spec 9.3 (S0-9's bone groups) and their weights; the last is "other".</summary>
        public static readonly string[] Regions = { "shoulder", "upperArm", "forearm", "chest", "neck", "waist", "hips", "thigh", "shin", "other" };
        public static readonly double[] RegionWeights = { 2.0, 1.5, 1.0, 1.5, 0.5, 1.0, 1.5, 2.0, 1.5, 0.5 };
        public const int Other = 9;

        // the bone name prefixes of each region, in the order they are tested (a longer prefix before the shorter one it extends)
        static readonly string[][] prefixes =
        {
            new[] { "cf_J_Shoulder", "cm_J_Shoulder", "cf_J_ArmUp00", "cm_J_ArmUp00", "cf_J_ArmUp01", "cm_J_ArmUp01" },
            new[] { "cf_J_ArmUp", "cm_J_ArmUp", "cf_J_ArmElbo", "cm_J_ArmElbo" },
            new[] { "cf_J_ArmLow", "cm_J_ArmLow", "cf_J_Hand", "cm_J_Hand" },
            new[] { "cf_J_Spine03", "cm_J_Spine03", "cf_J_Mune", "cm_J_Mune", "cf_J_Spine02", "cm_J_Spine02" },
            new[] { "cf_J_Neck", "cm_J_Neck", "cf_J_Head", "cm_J_Head" },
            new[] { "cf_J_Spine01", "cm_J_Spine01", "cf_J_Kosi01", "cm_J_Kosi01" },
            new[] { "cf_J_Kosi02", "cm_J_Kosi02", "cf_J_Kosi03", "cm_J_Kosi03", "cf_J_Siri", "cm_J_Siri", "cf_J_Hips", "cm_J_Hips" },
            new[] { "cf_J_LegUp", "cm_J_LegUp", "cf_J_LegKnee", "cm_J_LegKnee" },
            new[] { "cf_J_LegLow", "cm_J_LegLow", "cf_J_Foot", "cm_J_Foot", "cf_J_Toes", "cm_J_Toes" },
        };

        /// <summary>A bone's region (an index of <see cref="Regions"/>).</summary>
        public static int RegionOf(string bone)
        {
            if (string.IsNullOrEmpty(bone)) return Other;
            for (int g = 0; g < prefixes.Length; g++)
                foreach (var p in prefixes[g])
                    if (bone.StartsWith(p, StringComparison.Ordinal)) return g;
            return Other;
        }

        /// <summary>An opening's weight per unit of its ring (spec 9.3): 1.5 for a hem, a sleeve or a leg, 0.7 for a neck or a waist, else 1.</summary>
        public static double OpeningWeight(string name)
        {
            if (name == null) return 1.0;
            if (name == ClothOpeningNames.Hem || name.StartsWith("sleeve", StringComparison.Ordinal) || name.StartsWith("leg", StringComparison.Ordinal)) return 1.5;
            if (name == ClothOpeningNames.Neck || name == ClothOpeningNames.Waist) return 0.7;
            return 1.0;
        }

        /// <summary>A sleeve's or a leg's opening: a tube a piece can be cut round.</summary>
        public static bool IsTube(string name) => name != null && (name.StartsWith("sleeve", StringComparison.Ordinal) || name.StartsWith("leg", StringComparison.Ordinal));

        /// <summary>The piece kinds and their weights (spec 9.7).</summary>
        public const string PieceStrip = "strip", PieceRips = "rips", PieceTube = "tube";

        /// <summary><paramref name="v"/> turned by <paramref name="radians"/> about the unit axis <paramref name="n"/> (Rodrigues).</summary>
        public static float3 Rotate(float3 v, float3 n, float radians)
        {
            float c = math.cos(radians), s = math.sin(radians);
            return v * c + math.cross(n, v) * s + n * math.dot(n, v) * (1f - c);
        }
    }

    /// <summary>(7.3a, spec 8.1, 8.4) A damage set's hole: its ragged term and flaps (the hole's value and the fold), and the frame the session found for it.</summary>
    internal sealed class DamageHoleShape
    {
        public uint Seed;
        public double Amp, Tooth;
        public int Flaps;
        public double Phase;
        // set by HoleWork: the axis (outward), the angle frame and the reach inward
        public float3 Centre, Axis, E1, E2;
        public float Radius, Inward;
    }

    internal sealed partial class DrapeSession
    {
        // ------------------------------------------------------------ the click's plan

        /// <summary>An opening's ring for rips and pieces: its name, its particles in loop order (closed), their positions at the click's start.</summary>
        sealed class DamageRing
        {
            public string Name;
            public int[] P;
            public double Length, Weight;
        }

        sealed class DamagePlan
        {
            public float A;
            public int Tears, Holes, Rips, Small;
            public double T;
            public uint Group;
            public int Stage, Done;   // 0 tears, 1 holes, 2 rips, 3 pieces, 4 small holes, 5 done
            public int Source;        // source render vertices
            public float[] RegionW;   // per source vertex: Regions.Length weights
            public byte[] Spots;
            public bool[] SeamNear;
            public List<int2> SeamEdges = new List<int2>();   // particle pairs
            public Dictionary<int, List<int>> SeamAdj;        // SeamEdges' indices by particle, built at the first seam line
            public double Area0, AreaStart, PieceArea;
            public int PieceRows, PieceSkipped, PieceSkippedLate;
            public int[] PendingPiece;   // a piece cut off this click, its removal next
            public string PendingKind;
            public float PendingTarget;
            public List<DamageRing> Rings = new List<DamageRing>();
            public readonly Dictionary<int, float2> Uv = new Dictionary<int, float2>();
        }

        DamagePlan dmg;

        /// <summary>
        /// The click's work of one frame (RunTearOp; the one-second rule, the lead's ruling of 2026-11-12): the rows' iterators run in the click's order until one cuts
        /// (one mesh operation a frame, 73f's rule) or the frame's budget is spent (<paramref name="budgetMs"/>; 0 or less: no limit) - the draws are the same in
        /// whatever frames they fall, so the set is the one placed at once. Under a budget the click's start runs in its own frame(s) and the rows begin in the next
        /// frame; every row, the first too, keeps to the budget (Over, HalfSpent). True when the click is done (all asked, or the instance refused one: TearWhy); then TearNothing when nothing was made.
        /// </summary>
        bool DamageNext(double budgetMs)
        {
            var q = B.Quick;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            frameWatch = sw;
            frameBudget = ClothDamage.SpreadOff ? 0 : budgetMs;
            q.Frames++;
            try
            {
                if (dmg == null && startRun == null)
                {
                    q.FirstWorkTs = System.Diagnostics.Stopwatch.GetTimestamp();
                    startRun = DamageStartRun();
                }
                if (startRun != null)
                {
                    // (the pace set, the lead's ruling (a)) the start in its own frame(s) under the budget; placed at once (no budget) the rows follow at once
                    double ts = sw.Elapsed.TotalMilliseconds;
                    bool going = startRun.MoveNext();
                    q.StartMs += sw.Elapsed.TotalMilliseconds - ts;
                    if (going) return false;
                    startRun = null;
                    if (!startOk)
                    {
                        TearNothing = TearWhy == null;
                        return true;
                    }
                    if (frameBudget > 0) return false;
                }
                var p = dmg;
                while (TearWhy == null)
                {
                    if (rowRun == null)
                    {
                        rowRun = NextRowRun();
                        if (rowRun == null) break;
                        if (rowNow != null) rowNow.Frames = 0;
                    }
                    double t0 = sw.Elapsed.TotalMilliseconds;
                    bool more = rowRun.MoveNext();
                    if (rowNow != null)
                    {
                        double dt = sw.Elapsed.TotalMilliseconds - t0;
                        rowNow.Ms += dt;
                        rowNow.Frames++;
                        if (rowNow.Kind == "piece" || rowNow.Kind == "removal") q.PieceStageMs += dt;
                    }
                    if (!more) { rowRun = null; continue; }
                    if (rowRun.Current) q.CutFrames++;
                    else q.BudgetFrames++;
                    if (rowRun.Current)
                    {
                        // a cut: the frame ends (one operation a frame); the row's iterator ends at its next call
                        if (q.FirstOpMs == 0)
                        {
                            q.FirstCutTs = System.Diagnostics.Stopwatch.GetTimestamp();
                            q.FirstOpMs = (q.FirstCutTs - T0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                        }
                    }
                    return false;   // a cut, or the frame's budget spent: the row goes on in the next frame
                }
                double after = DrawnRestArea();
                q.AreaAfter = after;
                q.PieceArea = p.PieceArea;
                q.Open = p.Area0 > 0 ? (float)Math.Max(0.0, (p.AreaStart - after) / p.Area0) : 0f;
                TearNothing = !tearMade && q.SmallHoles == 0 && TearWhy == null;
                return true;
            }
            finally
            {
                q.Ms += sw.Elapsed.TotalMilliseconds;
                q.MaxFrameMs = Math.Max(q.MaxFrameMs, sw.Elapsed.TotalMilliseconds);
                if (sw.Elapsed.TotalMilliseconds > 35.0) q.FramesOver35++;
                q.BudgetMs = frameBudget;
            }
        }

        IEnumerator<bool> rowRun;
        DrapeQuickOp rowNow;
        System.Diagnostics.Stopwatch frameWatch;
        double frameBudget;
        IEnumerator<bool> startRun;
        bool startOk;

        /// <summary>The frame's budget is spent (the pace set: the first row too keeps to it; the start has its own frames).</summary>
        bool Over() => frameBudget > 0 && frameWatch != null && frameWatch.Elapsed.TotalMilliseconds >= frameBudget;

        /// <summary>(the pace set, the lead's ruling (b)) Half the frame's budget is spent: a cut waits for the next frame, so it opens a frame of its own.</summary>
        bool HalfSpent() => frameBudget > 0 && frameWatch != null && frameWatch.Elapsed.TotalMilliseconds >= 0.5 * frameBudget;

        /// <summary>(the pace set) The click's start over frames under the budget: the plan and the openings, the weights per source vertex, the areas.</summary>
        IEnumerator<bool> DamageStartRun()
        {
            startOk = DamageStart();
            if (!startOk) yield break;
            if (Over()) yield return false;
            var sa = Target.SourceArrays;
            var wr = DamageWeightsRun(dmg, sa);
            while (wr.MoveNext()) yield return false;
            if (Over()) yield return false;
            dmg.Area0 = SourceRestArea(sa);
            dmg.AreaStart = DrawnRestArea();
            B.Quick.SourceArea = dmg.Area0;
            B.Quick.AreaBefore = dmg.AreaStart;
        }

        /// <summary>The next row's iterator in the click's order (tears - with the rips of a garment without an opening -, mesh holes, rips, pieces with their
        /// removals, the small holes); null when the click has asked for everything.</summary>
        IEnumerator<bool> NextRowRun()
        {
            var p = dmg;
            rowNow = null;
            while (true)
            {
                switch (p.Stage)
                {
                    case 0:
                        if (p.Done < p.Tears) { p.Done++; rowNow = NewRow("tear"); return DamageTearRun(rowNow); }
                        break;
                    case 1:
                        if (p.Done < p.Holes) { p.Done++; rowNow = NewRow("hole"); return DamageHoleRun(rowNow, p.Done == 1); }
                        break;
                    case 2:
                        if (p.Done < p.Rips) { p.Done++; rowNow = NewRow("rip"); return DamageRipRun(rowNow); }
                        break;
                    case 3:
                    {
                        var r = NextPieceRun();
                        if (r != null) return r;
                        break;
                    }
                    case 4:
                        if (p.Done == 0) { p.Done = 1; return DamageSmallHolesRun(); }
                        break;
                    default:
                        return null;
                }
                p.Stage++;
                p.Done = 0;
            }
        }

        /// <summary>The openings at the click's start (spec 9.3): a garment with none gives its rips to the tears.</summary>
        void FindRings()
        {
            var p = dmg;
            var q = B.Quick;
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            p.Rings = DamageRings();
            q.Openings = p.Rings.Count;
            q.OpeningsText = string.Join("; ", System.Linq.Enumerable.Select(p.Rings, r => r.Name + " " + r.P.Length + " particles " +
                r.Length.ToString("0.00", CultureInfo.InvariantCulture) + " long on island " + Target.Sim.Graph.Island[r.P[0]] + (IslandAttached(Target.Sim.Graph.Island[r.P[0]]) ? " (attached)" : "")));
            if (p.Rings.Count == 0) { p.Tears += p.Rips; p.Rips = 0; }
            q.RingsMs = t0.Elapsed.TotalMilliseconds;
        }

        DrapeQuickOp NewRow(string kind)
        {
            var q = B.Quick;
            var row = new DrapeQuickOp { Kind = kind, Seed = unchecked(q.Seed + (uint)q.Ops.Count), Group = dmg.Group };
            q.Ops.Add(row);
            return row;
        }

        /// <summary>The click's start: the amount, the counts, the group, the openings, the weights per source vertex (regions, weak spots, UV seams), the areas.
        /// False when nothing can be made (amount 0, the weak spots all 0, no instance).</summary>
        bool DamageStart()
        {
            var q = B.Quick;
            quickRng = new QuickRng(q.Seed);
            float a = float.IsNaN(q.Amount) ? Target.Values.Damage : q.Amount;
            a = math.clamp(a, 0f, 1f);
            q.AmountUsed = a;
            q.TearsWanted = q.HolesWanted = 0;
            if (!(a > 0f) || Target.Sim == null) return false;
            var sa = Target.SourceArrays;
            int n = sa.VertexCount;
            var spots = Target.Definition?.WeakSpotsFor(n);
            if (ClothWeakSpots.TakesNoDamage(spots)) { q.NoWeakSpots = true; return false; }
            var p = new DamagePlan
            {
                A = a, Tears = ClothDamage.TearsOf(a), Holes = ClothDamage.HolesOf(a), Rips = ClothDamage.RipsOf(a), Small = ClothDamage.SmallHolesOf(a),
                T = ClothDamage.PieceShareOf(a), Source = n, Spots = spots,
            };
            // the click's group: after every group of the log and of the garment's small holes (a click that made only small holes keeps its own)
            var st = C.R?.Node?.State as CharaNodeState;
            p.Group = ClothLooks.NextGroup(Target.TornLog, st?.Cloth?.FindLook(Target.Key));
            dmg = p;
            q.Group = p.Group;
            FindRings();
            q.TearsWanted = p.Tears;
            q.HolesWanted = p.Holes;
            q.RipsWanted = p.Rips;
            q.SmallWanted = p.Small;
            q.PieceShare = p.T;
            return true;   // the weights and the areas follow in DamageStartRun (the pace set)
        }

        /// <summary>Per source vertex: its regions' bone weights, and whether a UV seam edge lies within two mean edges of it where the garment is now.</summary>
        IEnumerator<bool> DamageWeightsRun(DamagePlan p, ClothMeshArrays sa)
        {
            int n = p.Source, R = ClothDamage.Regions.Length;
            p.RegionW = new float[n * R];
            var bones = Target.Bones;
            var regionOfBone = new int[bones?.Length ?? 0];
            for (int b = 0; b < regionOfBone.Length; b++) regionOfBone[b] = ClothDamage.RegionOf(bones[b] ? bones[b].name : null);
            if (sa.BonesPerVertex != null && sa.BonesPerVertex.Length == n)
            {
                int at = 0;
                for (int v = 0; v < n; v++)
                {
                    int c = sa.BonesPerVertex[v];
                    for (int k = 0; k < c; k++, at++)
                    {
                        int bi = sa.BoneIndices[at];
                        int r = bi >= 0 && bi < regionOfBone.Length ? regionOfBone[bi] : ClothDamage.Other;
                        p.RegionW[v * R + r] += sa.BoneWeights[at];
                    }
                }
            }
            else for (int v = 0; v < n; v++) p.RegionW[v * R + ClothDamage.Other] = 1f;
            if (Over()) yield return false;
            // UV seams: an edge of the drawn render triangles used once whose particle pair is used twice or more
            var w = Target.NewWork();
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            long Key(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
            var renderE = new Dictionary<long, int>();
            var particleE = new Dictionary<long, int>();
            foreach (var c in corners)
            {
                int[] cc = { c.x, c.y, c.z };
                for (int e = 0; e < 3; e++)
                {
                    int va = cc[e], vb = cc[(e + 1) % 3];
                    long rk = Key(va, vb), pk = Key(w.R2P[va], w.R2P[vb]);
                    renderE[rk] = (renderE.TryGetValue(rk, out int r0) ? r0 : 0) + 1;
                    if (w.R2P[va] != w.R2P[vb]) particleE[pk] = (particleE.TryGetValue(pk, out int p0) ? p0 : 0) + 1;
                }
            }
            var seen = new HashSet<long>();
            foreach (var kv in renderE)
            {
                if (kv.Value != 1) continue;
                int va = (int)(kv.Key >> 32), vb = (int)(kv.Key & 0xffffffffL);
                int pa = w.R2P[va], pb = w.R2P[vb];
                if (pa == pb) continue;
                long pk = Key(pa, pb);
                if (particleE.TryGetValue(pk, out int pc) && pc >= 2 && seen.Add(pk)) p.SeamEdges.Add(new int2(Math.Min(pa, pb), Math.Max(pa, pb)));
            }
            p.SeamEdges.Sort((x, y) => x.x != y.x ? x.x.CompareTo(y.x) : x.y.CompareTo(y.y));
            p.SeamNear = new bool[n];
            if (p.SeamEdges.Count == 0) yield break;
            if (Over()) yield return false;
            float me = math.max(1e-4f, Target.Sim.Graph.MeanEdge), reach = 2f * me, cell = reach;
            var grid = new Dictionary<long, List<int>>();
            long Cell(int3 c) => ((long)(c.x & 0x1fffff) << 42) | ((long)(c.y & 0x1fffff) << 21) | (uint)(c.z & 0x1fffff);
            for (int i = 0; i < p.SeamEdges.Count; i++)
            {
                float3 a = w.X[p.SeamEdges[i].x], b = w.X[p.SeamEdges[i].y];
                var lo = (int3)math.floor((math.min(a, b) - reach) / cell);
                var hi = (int3)math.floor((math.max(a, b) + reach) / cell);
                for (int x = lo.x; x <= hi.x; x++)
                    for (int y = lo.y; y <= hi.y; y++)
                        for (int z = lo.z; z <= hi.z; z++)
                        {
                            long k = Cell(new int3(x, y, z));
                            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                            l.Add(i);
                        }
            }
            if (Over()) yield return false;
            for (int v = 0; v < n && v < w.R2P.Count; v++)
            {
                if ((v & 1023) == 1023 && Over()) yield return false;
                float3 x = w.X[w.R2P[v]];
                if (!grid.TryGetValue(Cell((int3)math.floor(x / cell)), out var l)) continue;
                foreach (int i in l)
                    if (ClothTopology.DistToSegment(x, w.X[p.SeamEdges[i].x], w.X[p.SeamEdges[i].y]) <= reach) { p.SeamNear[v] = true; break; }
            }
        }

        /// <summary>The source vertex a render vertex of the working mesh comes from (itself for a source vertex).</summary>
        int RootVertex(int v) => Target.Torn != null && v >= Target.Torn.SourceVertices ? Target.Torn.RootOf(v) : v;

        /// <summary>A particle's source vertex (by its lowest render vertex).</summary>
        int RootOfParticle(int p) => RootVertex(Target.Sim.Graph.ParticleVertex[p]);

        /// <summary>The region of a particle triangle: the largest sum of its corners' bone weights by region.</summary>
        int RegionOfTriangle(int3 t)
        {
            int R = ClothDamage.Regions.Length;
            int best = ClothDamage.Other;
            double bw = -1;
            int a = RootOfParticle(t.x), b = RootOfParticle(t.y), c = RootOfParticle(t.z);
            var rw = dmg.RegionW;
            for (int r = 0; r < R; r++)
            {
                double s = 0;
                if (a < dmg.Source) s += rw[a * R + r];
                if (b < dmg.Source) s += rw[b * R + r];
                if (c < dmg.Source) s += rw[c * R + r];
                if (s > bw) { bw = s; best = r; }
            }
            return best;
        }

        /// <summary>The places' cumulative weights over the eligible triangles (spec 9.3): area x region x weak spots x 1.5 near a UV
        /// seam. Null when every weight is 0.</summary>
        double[] DamageCum(QuickGeo G)
        {
            var cum = new double[G.Eligible.Length];
            double acc = 0;
            for (int i = 0; i < G.Eligible.Length; i++)
            {
                int t = G.Eligible[i];
                int3 c = G.Tri[t];
                float3 a = G.X[c.x], b = G.X[c.y], d = G.X[c.z];
                double area = 0.5 * math.length(math.cross(b - a, d - a));
                double wgt = area * ClothDamage.RegionWeights[RegionOfTriangle(c)];
                int ra = RootOfParticle(c.x), rb = RootOfParticle(c.y), rc = RootOfParticle(c.z);
                if (dmg.Spots != null) wgt *= ClothWeakSpots.TriangleWeight(dmg.Spots, ra, rb, rc);
                bool seam = (ra < dmg.Source && dmg.SeamNear[ra]) || (rb < dmg.Source && dmg.SeamNear[rb]) || (rc < dmg.Source && dmg.SeamNear[rc]);
                if (seam) wgt *= 1.5;
                acc += wgt;
                cum[i] = acc;
            }
            return acc > 0 ? cum : null;
        }

        /// <summary>A place drawn by the weights <paramref name="cum"/> (three numbers of the stream): its triangle, point and barycentric.</summary>
        void DamagePlace(QuickGeo G, double[] cum, out int tri, out float3 p, out float3 bary)
        {
            double u = quickRng.Next01() * cum[cum.Length - 1];
            float r1 = math.sqrt((float)quickRng.Next01()), r2 = (float)quickRng.Next01();
            int i = Array.BinarySearch(cum, u);
            if (i < 0) i = ~i;
            while (i < cum.Length - 1 && !(cum[i] > (i > 0 ? cum[i - 1] : 0.0))) i++;   // a triangle of weight 0 is never drawn
            if (i >= G.Eligible.Length) i = G.Eligible.Length - 1;
            tri = G.Eligible[i];
            int3 c = G.Tri[tri];
            bary = new float3(1f - r1, r1 * (1f - r2), r1 * r2);
            p = bary.x * G.X[c.x] + bary.y * G.X[c.y] + bary.z * G.X[c.z];
        }

        /// <summary>A direction in the plane of normal <paramref name="n"/>, unit (zero when it has no part there).</summary>
        static float3 InPlane(float3 d, float3 n) => math.normalizesafe(d - math.dot(d, n) * n);

        /// <summary>An island's mean edge length now (its triangles' edges; the graph's when it has none).</summary>
        static float IslandMeanEdge(QuickGeo G, int island)
        {
            if (!G.ByIsland.TryGetValue(island, out var l) || l.Count == 0) return G.Me;
            double s = 0;
            foreach (int t in l)
            {
                int3 c = G.Tri[t];
                s += math.distance(G.X[c.x], G.X[c.y]) + math.distance(G.X[c.y], G.X[c.z]) + math.distance(G.X[c.z], G.X[c.x]);
            }
            return (float)Math.Max(1e-4, s / (3.0 * l.Count));
        }

        // ------------------------------------------------------------ the weave (spec 8.2)

        /// <summary>A render vertex's uv0 (an added one: its parents' lerp as the replay makes it).</summary>
        float2 UvOf(int v)
        {
            if (dmg.Uv.TryGetValue(v, out var u)) return u;
            var sa = Target.SourceArrays;
            int d = sa.UvDims[0];
            var uv = sa.Uvs[0];
            if (d < 2 || uv == null) return float2.zero;
            var torn = Target.Torn;
            if (v < sa.VertexCount || torn == null) u = v < sa.VertexCount ? new float2(uv[d * v], uv[d * v + 1]) : float2.zero;
            else
            {
                var pv = torn.ParentsOf(v);
                float2 ua = UvOf(pv.A);
                if (pv.IsSplit) u = ua;
                else
                {
                    float2 ub = UvOf(pv.B);
                    u = new float2(ClothTearLog.Lerp(ua.x, ub.x, pv.T, false), ClothTearLog.Lerp(ua.y, ub.y, pv.T, false));
                }
            }
            dmg.Uv[v] = u;
            return u;
        }

        /// <summary>The weave of a particle triangle where it is now (spec 7.3's P_u, P_v from a drawn render triangle on those particles): unit, in its plane;
        /// false when no render triangle names those particles or its UVs are degenerate.</summary>
        bool Weave(QuickGeo G, int tri, out float3 pu, out float3 pv)
        {
            pu = pv = float3.zero;
            int3 t = G.Tri[tri];
            if (!WeaveTris(G).TryGetValue(SortedKey(t), out int3 rc)) return false;
            // the render corners in the particle triangle's order
            var rp = Target.Sim.Graph.RenderToParticle;
            int[] rv = { rc.x, rc.y, rc.z };
            int C(int particle) { foreach (int x in rv) if (rp[x] == particle) return x; return rv[0]; }
            int v0 = C(t.x), v1 = C(t.y), v2 = C(t.z);
            float2 u0 = UvOf(v0), u1 = UvOf(v1), u2 = UvOf(v2);
            float3 dp1 = G.X[t.y] - G.X[t.x], dp2 = G.X[t.z] - G.X[t.x];
            float2 d1 = u1 - u0, d2 = u2 - u0;
            float D = d1.x * d2.y - d2.x * d1.y;
            if (!(math.abs(D) > 1e-12f)) return false;
            float3 a = (dp1 * d2.y - dp2 * d1.y) / D, b = (dp2 * d1.x - dp1 * d2.x) / D;
            float3 nrm = math.normalizesafe(math.cross(dp1, dp2));
            a -= math.dot(a, nrm) * nrm;
            b -= math.dot(b, nrm) * nrm;
            if (!(math.lengthsq(a) > 1e-16f) || !(math.lengthsq(b) > 1e-16f)) return false;
            pu = math.normalize(a);
            pv = math.normalize(b);
            return true;
        }

        static (int, int, int) SortedKey(int3 t)
        {
            int a = t.x, b = t.y, c = t.z;
            if (a > b) (a, b) = (b, a);
            if (b > c) (b, c) = (c, b);
            if (a > b) (a, b) = (b, a);
            return (a, b, c);
        }

        QuickGeo weaveGeo;
        Dictionary<(int, int, int), int3> weaveTris;

        /// <summary>The drawn render triangles by their sorted particle triple (built once per geometry).</summary>
        Dictionary<(int, int, int), int3> WeaveTris(QuickGeo G)
        {
            if (ReferenceEquals(weaveGeo, G) && weaveTris != null) return weaveTris;
            weaveGeo = G;
            weaveTris = new Dictionary<(int, int, int), int3>();
            var w = Target.NewWork();
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            foreach (var c in corners)
            {
                var k = SortedKey(new int3(w.R2P[c.x], w.R2P[c.y], w.R2P[c.z]));
                if (!weaveTris.ContainsKey(k)) weaveTris[k] = c;
            }
            return weaveTris;
        }

        /// <summary>The triangle's unit normal turned away from the body (the field's gradient at its centroid); as it is where the field gives no value.</summary>
        float3 OutwardNormal(QuickGeo G, int tri)
        {
            int3 c = G.Tri[tri];
            float3 n = math.normalizesafe(math.cross(G.X[c.y] - G.X[c.x], G.X[c.z] - G.X[c.x]));
            return Outward((G.X[c.x] + G.X[c.y] + G.X[c.z]) / 3f, n);
        }

        // ------------------------------------------------------------ lines on the surface

        /// <summary>Why the last DamageMarch stopped (surface, outer, boundary, turn); null when it went through.</summary>
        string marchWhy;

        /// <summary>
        /// A march along the surface of <paramref name="island"/> from <paramref name="p0"/> along <paramref name="dir"/> (in the tangent plane of normal
        /// <paramref name="n"/>): k steps of <paramref name="step"/>, the first split into a third and two thirds, each point projected on the island and held to
        /// 73f's terms (on the outer surface and one mean edge from every boundary). Null when the march leaves the surface or fails a term (<see cref="marchWhy"/>
        /// says which).
        /// </summary>
        List<float3> DamageMarch(QuickGeo G, int island, float3 p0, float3 n, float3 dir, int k, float step)
        {
            var l = new List<float3>(k + 1);
            float3 cur = p0, head = math.normalizesafe(dir - math.dot(dir, n) * n, dir), nc = n;
            marchWhy = null;
            int n2 = k + 1;
            for (int i = 0; i < n2; i++)
            {
                float st = i == 0 ? step / 3f : i == 1 ? step * (2f / 3f) : step;
                float3 q = cur + head * st;
                if (!QuickProject(G, island, q, out float3 at, out int tri)) { marchWhy = "surface"; return null; }
                if (math.distance(at, q) > 0.5f * st) { marchWhy = "surface"; return null; }   // the surface turned away (an edge, a fold)
                if (!QuickOuter(G, tri, at, out float3 nt)) { marchWhy = "outer"; return null; }
                if (QuickToBoundary(G, at, G.Me) < G.Me) { marchWhy = "boundary"; return null; }
                if (math.dot(nt, nc) < 0f) nt = -nt;
                float3 h = at - cur;
                h -= math.dot(h, nt) * nt;
                if (!(math.lengthsq(h) > 1e-10f)) { marchWhy = "turn"; return null; }
                head = math.normalize(h);
                cur = at;
                nc = nt;
                l.Add(at);
            }
            return l;
        }

        /// <summary>
        /// A rip's march (the lead's rulings of 2026-11-12) from its start on the ring into the cloth along <paramref name="dir"/> for <paramref name="length"/>:
        /// within its first <paramref name="free"/> units steps of a third of the far step (about QuickMarchStep) and a projection within one step (a waistband
        /// rolls over at its rim), then 73f's half-step projection term and one mean edge ALONG THE MESH from every boundary but its own ring's edges (R3b, the
        /// lead's ruling after the probe of 2026-11-13: measured in space the term stopped every rip from BR-Chan's top's cuffs, the only rings of her top in the
        /// UI's pose, at the separate cuff layer lying 0.2-1 mean edge over the sleeve's end - in the rest shape too; along the garment's edges (rest lengths,
        /// from the march's point through its triangle's corners, under the rest mean edge) another island is never reached, the term reads the same in every
        /// pose, and a rip still never runs into another opening of its own cloth: <paramref name="other"/> is OtherAlong's field); no outer-surface term (a rip starts at a hem and may
        /// start on a folded flap's free edge: whether its cut reaches the outer surface is the dry run's OuterShare). Null when it fails (<see cref="marchWhy"/>).
        /// </summary>
        List<float3> RipMarch(QuickGeo G, int island, float3 p0, float3 n, float3 dir, float length, float free, float[] other)
        {
            var l = new List<float3>();
            float3 cur = p0, head = math.normalizesafe(dir - math.dot(dir, n) * n, dir), nc = n;
            float far = length / Math.Max(2, (int)Math.Ceiling(length / QuickMarchStep)), near = far / 3f, along = 0f;
            marchWhy = null;
            for (int guard = 0; along < length - 1e-4f && guard < 1024; guard++)
            {
                bool inNear = along < free;
                float step = math.min(inNear ? near : far, length - along);
                float3 q = cur + head * step;
                if (!QuickProject(G, island, q, out float3 at, out int tri)) { marchWhy = "surface"; return null; }
                if (math.distance(at, q) > (inNear ? 1f : 0.5f) * step) { marchWhy = "surface"; return null; }
                along += step;
                if (along > free)
                {
                    if (AlongFromPoint(G, tri, at, other) < alongMe) { marchWhy = "boundary (other)"; return null; }
                }
                int3 c = G.Tri[tri];
                float3 nt = math.normalizesafe(math.cross(G.X[c.y] - G.X[c.x], G.X[c.z] - G.X[c.x]), nc);
                if (math.dot(nt, nc) < 0f) nt = -nt;
                float3 h = at - cur;
                h -= math.dot(h, nt) * nt;
                if (!(math.lengthsq(h) > 1e-10f)) { marchWhy = "turn"; return null; }
                head = math.normalize(h);
                cur = at;
                nc = nt;
                l.Add(at);
            }
            return l;
        }

        QuickGeo boundaryGeo;
        List<int2> boundaryEdges;

        /// <summary>The boundary edges of the mesh as it stands (an edge of one drawn triangle), once per geometry.</summary>
        List<int2> BoundaryEdges(QuickGeo G)
        {
            if (!ReferenceEquals(boundaryGeo, G))
            {
                boundaryGeo = G;
                var count = new Dictionary<long, int>();
                foreach (var c in G.Tri)
                    foreach (var (u, v) in new[] { (c.x, c.y), (c.y, c.z), (c.z, c.x) })
                    {
                        long k = ((long)Math.Min(u, v) << 32) | (uint)Math.Max(u, v);
                        count[k] = (count.TryGetValue(k, out int m) ? m : 0) + 1;
                    }
                boundaryEdges = new List<int2>();
                foreach (var kv in count) if (kv.Value == 1) boundaryEdges.Add(new int2((int)(kv.Key >> 32), (int)(kv.Key & 0xffffffffL)));
            }
            return boundaryEdges;
        }

        // ------------------------------------------------------------ (R3b) the rip's stop term along the mesh

        QuickGeo alongGeo;
        int[] alongStart, alongTo;
        float[] alongLen;
        float3[] alongRest;
        float alongMe;
        readonly Dictionary<DamageRing, float[]> alongOther = new Dictionary<DamageRing, float[]>();

        /// <summary>The graph's edges as adjacency with their lengths in the rest shape (RestOfParticle) and their mean, once per geometry.</summary>
        void AlongGraph(QuickGeo G)
        {
            alongGeo = G;
            alongOther.Clear();
            var g = Target.Sim.Graph;
            int n = g.ParticleCount;
            var e = g.Edges;
            var start = new int[n + 1];
            for (int i = 0; i < e.Length; i++) { start[e[i].x + 1]++; start[e[i].y + 1]++; }
            for (int p = 0; p < n; p++) start[p + 1] += start[p];
            var to = new int[start[n]];
            var len = new float[start[n]];
            var fill = new int[n];
            alongRest = new float3[n];
            for (int p = 0; p < n; p++) alongRest[p] = RestOfParticle(p);
            double sum = 0;
            for (int i = 0; i < e.Length; i++)
            {
                int u = e[i].x, w = e[i].y;
                float l = math.distance(alongRest[u], alongRest[w]);
                sum += l;
                to[start[u] + fill[u]] = w; len[start[u] + fill[u]++] = l;
                to[start[w] + fill[w]] = u; len[start[w] + fill[w]++] = l;
            }
            alongStart = start;
            alongTo = to;
            alongLen = len;
            alongMe = e.Length > 0 ? (float)(sum / e.Length) : G.Me;
        }

        /// <summary>
        /// (R3b, the lead's ruling after the probe of 2026-11-13) Per particle the distance along the garment's edges (Dijkstra, the lengths of AlongGraph) to
        /// the nearest end of a boundary edge of the mesh as it stands that is not <paramref name="ring"/>'s (both its particles on the ring): a rip's stop term,
        /// which reads the same whatever the pose and the drape's folds. Once per geometry and ring.
        /// </summary>
        float[] OtherAlong(QuickGeo G, DamageRing ring)
        {
            if (ReferenceEquals(alongGeo, G) && alongOther.TryGetValue(ring, out var known)) return known;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (!ReferenceEquals(alongGeo, G)) AlongGraph(G);
            int n = alongStart.Length - 1;
            var d = new float[n];
            for (int p = 0; p < n; p++) d[p] = float.PositiveInfinity;
            var set = new HashSet<int>(ring.P);
            var heap = new List<(float, int)>();
            void Push(float k, int p)
            {
                heap.Add((k, p));
                int i = heap.Count - 1;
                while (i > 0) { int up = (i - 1) >> 1; if (heap[up].Item1 <= heap[i].Item1) break; (heap[up], heap[i]) = (heap[i], heap[up]); i = up; }
            }
            (float, int) Pop()
            {
                var top = heap[0];
                heap[0] = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < heap.Count && heap[l].Item1 < heap[m].Item1) m = l;
                    if (r < heap.Count && heap[r].Item1 < heap[m].Item1) m = r;
                    if (m == i) break;
                    (heap[m], heap[i]) = (heap[i], heap[m]);
                    i = m;
                }
                return top;
            }
            foreach (var e in BoundaryEdges(G))
            {
                if (set.Contains(e.x) && set.Contains(e.y)) continue;
                foreach (int p in new[] { e.x, e.y })
                    if (p < n && d[p] > 0f) { d[p] = 0f; Push(0f, p); }
            }
            while (heap.Count > 0)
            {
                var (k, p) = Pop();
                if (k > d[p]) continue;
                for (int j = alongStart[p]; j < alongStart[p + 1]; j++)
                {
                    int q = alongTo[j];
                    float nk = k + alongLen[j];
                    if (nk < d[q]) { d[q] = nk; Push(nk, q); }
                }
            }
            alongOther[ring] = d;
            B.Quick.RipFieldMs += sw.Elapsed.TotalMilliseconds;
            B.Quick.RipFields++;
            return d;
        }

        /// <summary>A march point's distance along the mesh to another ring's boundary: through the corner of its triangle that gives the least, the point's rest
        /// offset from that corner added.</summary>
        float AlongFromPoint(QuickGeo G, int tri, float3 at, float[] other)
        {
            int3 c = G.Tri[tri];
            ClothMath.ClosestOnTriangle(at, G.X[c.x], G.X[c.y], G.X[c.z], out float3 b);
            float3 r = b.x * alongRest[c.x] + b.y * alongRest[c.y] + b.z * alongRest[c.z];
            return math.min(other[c.x] + math.distance(r, alongRest[c.x]), math.min(other[c.y] + math.distance(r, alongRest[c.y]), other[c.z] + math.distance(r, alongRest[c.z])));
        }


        /// <summary>
        /// The share of a line's length (its samples on the cloth, ClothTearLast.Line, each weighing half its two segments) along which the work splits triangles of
        /// the outer surface: a split triangle (a remove change of the work) is outer when 73f's ray from its centroid along its normal turned away from the body meets
        /// no other triangle of the garment within QuickCover; a sample counts when such a triangle's centroid lies within 1.5 mean edges of it.
        /// </summary>
        float OuterShare(QuickGeo G, ClothTearWork w)
        {
            var outer = new List<float3>();
            foreach (var ch in w.Changes)
            {
                if (ch.Action != ClothTriangleChange.Remove) continue;
                int t = ch.Triangle;
                int pa = w.R2P[w.Mesh.Corner(t, 0)], pb = w.R2P[w.Mesh.Corner(t, 1)], pc = w.R2P[w.Mesh.Corner(t, 2)];
                float3 a = w.X[pa], b = w.X[pb], cc = w.X[pc];
                float3 nrm = math.normalizesafe(math.cross(b - a, cc - a));
                if (!(math.lengthsq(nrm) > 0.5f)) continue;
                float3 cen = (a + b + cc) / 3f;
                nrm = Outward(cen, nrm);
                if (OuterAt(G, cen, nrm, new int3(pa, pb, pc))) outer.Add(cen);
            }
            var S = ClothTearLast.Line;
            if (S.Count < 2) return 0f;
            float reach = 1.5f * G.Me;
            double total = 0, hit = 0;
            for (int i = 0; i < S.Count; i++)
            {
                double wgt = 0.5 * ((i > 0 ? math.distance(S[i], S[i - 1]) : 0f) + (i + 1 < S.Count ? math.distance(S[i], S[i + 1]) : 0f));
                total += wgt;
                foreach (var o in outer) if (math.distance(o, S[i]) <= reach) { hit += wgt; break; }
            }
            return total > 0 ? (float)(hit / total) : 0f;
        }

        /// <summary>73f's ray test at a point with its outward normal: no triangle of the garment but those sharing a particle with <paramref name="skip"/> lies within
        /// QuickCover along it.</summary>
        bool OuterAt(QuickGeo G, float3 p, float3 n, int3 skip)
        {
            float3 o = p + n * 1e-3f, e = p + n * QuickCover;
            float3 lo = math.min(o, e), hi = math.max(o, e);
            for (int j = 0; j < G.Tri.Length; j++)
            {
                if (math.any(G.Hi[j] < lo) || math.any(G.Lo[j] > hi)) continue;
                int3 d = G.Tri[j];
                if (d.x == skip.x || d.x == skip.y || d.x == skip.z || d.y == skip.x || d.y == skip.y || d.y == skip.z || d.z == skip.x || d.z == skip.y || d.z == skip.z) continue;
                if (RayHits(o, n, QuickCover, G.X[d.x], G.X[d.y], G.X[d.z])) return false;
            }
            return true;
        }

        /// <summary>A seam tear follows its chain only while it turns less than 20 degrees a node (the cosine).</summary>
        const float SeamTurnCos = 0.9396926f;

        /// <summary>A tear's points from its middle both ways along <paramref name="dir"/> (73f's march: steps of about QuickMarchStep, 73f's terms; the first
        /// step each way taken as a third and two thirds, so the line's first segment keeps its direction on a curved surface).</summary>
        List<float3> DamageLine(QuickGeo G, int island, float3 p0, float3 n, float3 dir, float length, out int mid)
        {
            mid = -1;
            float half = 0.5f * length;
            int k = Math.Max(2, (int)Math.Ceiling(half / QuickMarchStep));
            float step = half / k;
            var fwd = DamageMarch(G, island, p0, n, dir, k, step);
            if (fwd == null) return null;
            var bwd = DamageMarch(G, island, p0, n, -dir, k, step);
            if (bwd == null) return null;
            var pts = new List<float3>(2 * k + 1);
            for (int i = bwd.Count - 1; i >= 0; i--) pts.Add(bwd[i]);
            mid = pts.Count;
            pts.Add(p0);
            pts.AddRange(fwd);
            return pts;
        }

        /// <summary>
        /// A tear along a UV seam (spec 9.3): the seam's chain of edges from the seam edge nearest <paramref name="p0"/>, both ways, half the length each, each point
        /// half a mean edge beside the seam (so the clip splits its two sides), projected on the island and held to 73f's terms. Null when no seam edge lies within
        /// two mean edges or the chain fails a term. <paramref name="seamDir"/>: the seam's direction at its start.
        /// </summary>
        List<float3> SeamLine(QuickGeo G, int island, float3 p0, float3 n, float length, out int mid, out float3 seamDir)
        {
            mid = -1;
            seamDir = float3.zero;
            var edges = dmg.SeamEdges;
            int best = -1;
            float bd = 2f * G.Me;
            for (int i = 0; i < edges.Count; i++)
            {
                int2 e = edges[i];
                if (e.x >= G.X.Length || e.y >= G.X.Length) continue;
                float d = ClothTopology.DistToSegment(p0, G.X[e.x], G.X[e.y]);
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return null;
            var adj = dmg.SeamAdj;
            if (adj == null)
            {
                adj = new Dictionary<int, List<int>>();
                for (int i = 0; i < edges.Count; i++)
                {
                    if (!adj.TryGetValue(edges[i].x, out var la)) adj[edges[i].x] = la = new List<int>();
                    la.Add(i);
                    if (!adj.TryGetValue(edges[i].y, out var lb)) adj[edges[i].y] = lb = new List<int>();
                    lb.Add(i);
                }
                dmg.SeamAdj = adj;
            }
            List<int> Walk(int from, int edge, float want)
            {
                var chain = new List<int> { from };
                float len = 0f;
                int at = from;
                float3 dirNow = G.X[from] - G.X[edges[edge].x == from ? edges[edge].y : edges[edge].x];
                var used = new HashSet<int> { edge };
                while (len < want)
                {
                    int next = -1, nb = -1;
                    float bdot = SeamTurnCos;
                    if (!adj.TryGetValue(at, out var l)) break;
                    foreach (int ei in l)
                    {
                        if (used.Contains(ei)) continue;
                        int o = edges[ei].x == at ? edges[ei].y : edges[ei].x;
                        float dd = math.dot(math.normalizesafe(G.X[o] - G.X[at]), math.normalizesafe(dirNow));
                        if (dd > bdot) { bdot = dd; next = ei; nb = o; }
                    }
                    if (next < 0) break;
                    used.Add(next);
                    len += math.distance(G.X[at], G.X[nb]);
                    dirNow = G.X[nb] - G.X[at];
                    at = nb;
                    chain.Add(at);
                }
                return len >= want * 0.75f ? chain : null;
            }
            int2 e0 = edges[best];
            var fw = Walk(e0.y, best, 0.5f * length);
            var bw = Walk(e0.x, best, 0.5f * length);
            if (fw == null || bw == null) return null;
            var ring = new List<int>();
            for (int i = bw.Count - 1; i >= 0; i--) ring.Add(bw[i]);
            ring.AddRange(fw);
            mid = bw.Count - 1;
            seamDir = math.normalizesafe(G.X[e0.y] - G.X[e0.x]);
            var pts = new List<float3>(ring.Count);
            for (int i = 0; i < ring.Count; i++)
            {
                float3 x = G.X[ring[i]];
                float3 d = math.normalizesafe(G.X[ring[Math.Min(i + 1, ring.Count - 1)]] - G.X[ring[Math.Max(i - 1, 0)]]);
                float3 side = math.normalizesafe(math.cross(n, d));
                float3 q = x + side * (0.5f * G.Me);
                if (!QuickProject(G, island, q, out float3 at, out int tri)) return null;
                if (!QuickOuter(G, tri, at, out _) || QuickToBoundary(G, at, G.Me) < G.Me) return null;
                pts.Add(at);
            }
            return pts;
        }

        /// <summary>A line's walk held to 73f's terms and applied with the ragged term: null applied; else why it is drawn again (the row records it).</summary>
        string DamageCutLine(DrapeQuickOp row, List<float3> pts, float meanEdge, byte flags, out ClothTearWork applied, Func<ClothTearWork, string> extra = null)
        {
            applied = null;
            float amp = ClothTopology.RagAmplitude(meanEdge, dmg.A);
            uint seed = row.Seed;
            double tooth = ClothTopology.RagToothEdges * meanEdge;
            var w = LineWork(pts, false, out var line, out var parts, out int segs, out float3 n0, s => ClothTopology.Rag(s, seed, amp, tooth));
            if (w == null || w.Empty) return "touched nothing";
            int main = QuickMainIsland(out int comps, out int noValue);
            if (main < 0 || comps == 0 || noValue > 0) return "lateral " + noValue + (comps == 0 ? " (no component on the main island)" : "");
            float cut = CutOffShare(w, out int cutParts);
            if (cut > QuickCutOff) return "cut off " + (100f * cut).ToString("0.00", CultureInfo.InvariantCulture) + " %";
            string more = extra?.Invoke(w);
            if (more != null) return more;
            row.OnCloth = ClothTearLast.Total;
            row.Lateral = noValue;
            row.MainIsland = main;
            row.CutOff = cut;
            row.CutOffParts = cutParts;
            row.Ragged = amp;
            row.MeanEdge = meanEdge;
            if (!BrushApply(w, line, parts, n0, seed, dmg.Group, flags)) return "refused: " + TearWhy;
            row.CutMs = LastApplyMs;
            row.Flags = flags;
            row.Op = Target.TornLog.Operations.Count - 1;
            quickLines.Add(new List<float3>(line));
            TearStats("brush", segs, LineLength(pts), LineLength(line), w);
            applied = w;
            return null;
        }

        const byte FlagsLine = ClothTearOp.FlagRagged | ClothTearOp.FlagDamage;

        // ------------------------------------------------------------ the elements

        /// <summary>A tear in the cloth (spec 9.3): its length, then places by weight until one passes (at most 8 walked); along the weave or a UV seam.</summary>
        IEnumerator<bool> DamageTearRun(DrapeQuickOp row)
        {
            bool cut = false;
            var G = QuickGeoNow();
            float2 lr = ClothDamage.LengthOf(dmg.A);
            row.Length = lr.x + (lr.y - lr.x) * (float)quickRng.Next01();
            var cum = G.Eligible.Length > 0 ? DamageCum(G) : null;
            int places = 0;
            while (cum != null && row.Tries < ClothDamage.Tries && places < ClothDamage.Tries * ClothDamage.Places)
            {
                if (Over()) yield return false;
                places++;
                DamagePlace(G, cum, out int tri, out float3 p0, out _);
                double axisDraw = quickRng.Next01(), angleDraw = quickRng.Next01(), seamDraw = quickRng.Next01();
                if (!QuickOuter(G, tri, p0, out float3 n) || QuickToBoundary(G, p0, G.Me) < G.Me) continue;
                int3 c = G.Tri[tri];
                int ra = RootOfParticle(c.x), rb = RootOfParticle(c.y), rc = RootOfParticle(c.z);
                bool seamNear = (ra < dmg.Source && dmg.SeamNear[ra]) || (rb < dmg.Source && dmg.SeamNear[rb]) || (rc < dmg.Source && dmg.SeamNear[rc]);
                bool weave = Weave(G, tri, out float3 pu, out float3 pv);
                List<float3> pts;
                int mid;
                float3 seamDir = float3.zero;
                bool alongSeam = seamNear && seamDraw < 0.5;
                if (alongSeam) pts = SeamLine(G, G.Isl[tri], p0, n, row.Length, out mid, out seamDir);
                else
                {
                    float3 axis = weave ? (axisDraw < 0.5 ? pu : pv) : math.normalizesafe(math.cross(n, math.abs(n.y) < 0.9f ? new float3(0f, 1f, 0f) : new float3(1f, 0f, 0f)));
                    float3 dir = ClothDamage.Rotate(axis, n, math.radians((float)(angleDraw * 20.0 - 10.0)));
                    pts = DamageLine(G, G.Isl[tri], p0, n, dir, row.Length, out mid);
                }
                if (pts == null) continue;
                row.Tries++;
                if (HalfSpent()) yield return false;
                string why = DamageCutLine(row, pts, IslandMeanEdge(G, G.Isl[tri]), FlagsLine, out _);
                if (why != null)
                {
                    row.Redrawn.Add(why);
                    if (why.StartsWith("refused", StringComparison.Ordinal)) break;
                    continue;
                }
                row.Made = true;
                row.At = p0;
                foreach (var q in pts) row.Points.Add(q);
                row.Region = ClothDamage.Regions[RegionOfTriangle(c)];
                row.Pu = pu;
                row.Pv = pv;
                row.AlongSeam = alongSeam;
                row.Seam = seamDir;
                if (mid >= 0 && mid + 1 < pts.Count) row.FirstDir = InPlane(pts[mid + 1] - pts[mid], n);
                B.Quick.Tears++;
                cut = true;
                break;
            }
            row.Places = places;
            if (!row.Made && TearWhy == null) B.Quick.Skipped++;
            if (cut) yield return true;
        }

        /// <summary>A mesh hole (spec 9.1, 8.4): its radius (the first at a >= 0.7 at least 3 mean edges), then places by weight; ragged by its own radius
        /// (A_h = min(A, 0.15 r)), with flaps folded out when its radius is at least 3 mean edges. A place too narrow for the radius takes the radius that fits it
        /// when that is at least the range's low end (the first heavy hole: 3 mean edges); no draw is added (the lead's ruling after QD9's tally). The first
        /// heavy hole without any such place: the named behaviour "no place for a hole with flaps".</summary>
        IEnumerator<bool> DamageHoleRun(DrapeQuickOp row, bool first)
        {
            bool cutDone = false;
            var G = QuickGeoNow();
            float2 rr = ClothDamage.HoleRadiusOf(dmg.A);
            float r0 = rr.x + (rr.y - rr.x) * (float)quickRng.Next01();
            row.Radius = r0;
            row.RadiusDrawn = r0;
            bool big = first && dmg.A >= ClothDamage.PiecesFrom;
            var cum = G.Eligible.Length > 0 ? DamageCum(G) : null;
            int places = 0, nearFails = 0;
            var tally = new SortedDictionary<string, int>(StringComparer.Ordinal);
            void Tally(string why) => tally[why] = tally.TryGetValue(why, out int t) ? t + 1 : 1;
            float widest = 0f, widestNeed = 0f;
            while (cum != null && row.Tries < ClothDamage.Tries && places < ClothDamage.Tries * ClothDamage.Places)
            {
                if (Over()) yield return false;
                places++;
                DamagePlace(G, cum, out int tri, out float3 c, out _);
                double kDraw = quickRng.Next01(), phaseDraw = quickRng.Next01();
                float m = IslandMeanEdge(G, G.Isl[tri]);
                // the first hole of a set at 70 % and above is at least 3 mean edges and always flapped; another is flapped when its own radius reaches 3 m
                // (one stored product and a flag: the Editor's Mono may compute a float product wider when it computes it twice)
                float m3 = 3f * m;
                float r = big ? math.max(r0, m3) : r0;
                float rMin = big ? m3 : rr.x;
                float amp = ClothTopology.RagAmplitude(m, dmg.A);
                float Need(float radius) => radius + 1.3f * math.min(amp, ClothDamage.HoleRagPerRadius * radius) + G.Me;
                float need = Need(r);
                if (!QuickOuter(G, tri, c, out _)) { Tally("outer"); continue; }
                if (QuickToBoundary(G, c, need) < need)
                {
                    // the radius fitted to the place, inside the range (no draw added)
                    float d = QuickToBoundary(G, c, 0f);
                    float fit = ClothDamage.HoleRadiusFitting(d, G.Me);
                    if (fit >= rMin && fit < r)
                    {
                        r = fit;
                        need = Need(r);
                    }
                    else
                    {
                        Tally(big ? "boundary (first, flapped)" : "boundary");
                        float needMin = Need(rMin);
                        if (d - needMin > widest - widestNeed || widestNeed == 0f) { widest = d; widestNeed = needMin; }
                        continue;
                    }
                }
                // flapped: the first heavy hole (3 mean edges at least), another when the radius it takes reaches 3 mean edges
                bool flapped = big || r >= m3;
                bool near = false, nearHole = false;
                foreach (var line in quickLines)
                    for (int i = 0; i + 1 < line.Count && !near; i++)
                        if (ClothTopology.DistToSegment(c, line[i], line[i + 1]) < need) near = true;
                foreach (var (hc, hr) in quickHoles)
                    if (math.distance(c, hc) < r + hr + G.Me) nearHole = true;
                if (near || nearHole) { Tally(near ? "near a line" : "near a hole"); nearFails++; continue; }
                row.Tries++;
                float ampH = math.min(amp, ClothDamage.HoleRagPerRadius * r);
                var shape = new DamageHoleShape { Seed = row.Seed, Amp = ampH, Tooth = ClothTopology.RagToothEdges * m };
                if (flapped)
                {
                    // the seed's k (3-5) clamped by the radius taken (the lead's ruling after QE4: tongues at the mesh's resolution): 3 under 4 mean edges, at most 4
                    // under 5, up to 5 above - a tongue's base then spans about 6 mean edges at 3 m
                    int k = 3 + Math.Min(2, (int)(kDraw * 3.0));
                    float m4 = 4f * m, m5 = 5f * m;
                    int kMax = r < m4 ? 3 : r < m5 ? 4 : 5;
                    shape.Flaps = Math.Min(k, kMax);
                    shape.Phase = phaseDraw;
                }
                if (HalfSpent()) yield return false;
                var w = HoleWork(c, r, shape);
                if (w == null || w.Empty) { row.Redrawn.Add("touched nothing"); continue; }
                float cut = CutOffShare(w, out int cutParts);
                if (cut > QuickCutOff) { row.Redrawn.Add("cut off " + (100f * cut).ToString("0.00", CultureInfo.InvariantCulture) + " %"); continue; }
                byte flags = (byte)(FlagsLine | (shape.Flaps > 0 ? ClothTearOp.FlagFlaps : 0));
                if (shape.Flaps > 0) FoldFlaps(w, shape, row);
                row.Radius = r;
                row.At = c;
                row.CutOff = cut;
                row.CutOffParts = cutParts;
                row.Ragged = ampH;
                row.MeanEdge = m;
                row.Axis = shape.Axis;
                row.Flaps = shape.Flaps;
                row.FlapPhase = (float)shape.Phase;
                row.Region = ClothDamage.Regions[RegionOfTriangle(G.Tri[tri])];
                {
                    var held = new SortedSet<int>();
                    var gi = Target.Sim.Graph.Island;
                    for (int i = 0; i < G.X.Length && i < gi.Length; i++) if (math.distance(G.X[i], c) < r) held.Add(gi[i]);
                    row.Islands = string.Join(",", System.Linq.Enumerable.Select(held, i => i + (IslandAttached(i) ? "a" : "")));
                }
                if (ClothDamage.LayerPrints) CountLayers(G, row, t => math.distance((G.X[G.Tri[t].x] + G.X[G.Tri[t].y] + G.X[G.Tri[t].z]) / 3f, c) < r);
                if (!HoleApply(w, c, r, row.Seed, dmg.Group, flags)) { row.Redrawn.Add("refused: " + TearWhy); break; }
                row.CutMs = LastApplyMs;
                row.Flags = flags;
                row.Op = Target.TornLog.Operations.Count - 1;
                row.Made = true;
                quickHoles.Add((c, r));
                TearStats("hole", 0, 0f, 0f, w);
                B.Quick.Holes++;
                cutDone = true;
                break;
            }
            row.Places = places;
            if (tally.Count > 0)
                row.Redrawn.Add("places failed: " + string.Join(", ", System.Linq.Enumerable.Select(tally, kv => kv.Key + " " + kv.Value)) +
                                (widestNeed > 0f ? "; the widest place " + widest.ToString("0.000", CultureInfo.InvariantCulture) + " from the boundary of " +
                                                    widestNeed.ToString("0.000", CultureInfo.InvariantCulture) + " needed" : ""));
            // the named behaviour (the lead's ruling): the first heavy hole found no place for 3 mean edges and its clearance on this garment
            if (big && !row.Made && TearWhy == null && row.Tries == 0 && nearFails == 0 && tally.ContainsKey("boundary (first, flapped)"))
            {
                string line = "no place for a hole with flaps: the widest place " + widest.ToString("0.000", CultureInfo.InvariantCulture) + " of " +
                              widestNeed.ToString("0.000", CultureInfo.InvariantCulture) + " needed";
                row.Redrawn.Add(line);
                B.Quick.NoFlapPlace = true;
                B.Quick.NoFlapText = line;
            }
            if (!row.Made && TearWhy == null) B.Quick.Skipped++;
            if (cutDone) yield return true;
        }

        /// <summary>
        /// The flaps' fold (spec 8.4 as the lead ruled on 2026-11-12, before any result: the tongue hinges on the hole's rim, not on the chord between its valleys,
        /// which lies at r cos(pi/k) and leaves 0.05 r / 0.26 r / 0.36 r of a tongue to fold for k = 3 / 4 / 5): each kept particle of the tongue's sector inside the
        /// hole's circle, at radius rho and its own angle, turns by 35 degrees about the circle's tangent at that angle - to radius r - (r - rho) cos 35, lifted
        /// (r - rho) sin 35 away from the body (the hole's outward axis); the valleys (rho = r) stay, so the tongue stays one piece with the cloth around it. The
        /// positions are the work's (a session displacement like tearOpen); the relax then lets the tongue hang. Records per tongue its particles, its tip particle
        /// and its length from the rim (0.55 r at the tip).
        /// </summary>
        void FoldFlaps(ClothTearWork w, DamageHoleShape s, DrapeQuickOp row)
        {
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            var kept = new HashSet<int>();
            foreach (var c in corners) { kept.Add(w.R2P[c.x]); kept.Add(w.R2P[c.y]); kept.Add(w.R2P[c.z]); }
            var keptList = new List<int>(kept);
            keptList.Sort();
            float3 C = s.Centre, n = s.Axis;
            float r = s.Radius;
            int k = s.Flaps;
            float fold = math.radians((float)ClothTopology.FlapFoldDegrees), cf = math.cos(fold), sf = math.sin(fold);
            float3 Dir(double th) => (float)Math.Cos(th) * s.E1 + (float)Math.Sin(th) * s.E2;
            for (int j = 0; j < k; j++)
            {
                double ta = 2 * Math.PI * (j - s.Phase) / k, tb = 2 * Math.PI * (j + 1 - s.Phase) / k, tm = 0.5 * (ta + tb);
                float3 tipAt = C + (float)(r * (1 - ClothTopology.FlapReach)) * Dir(tm);
                int tip = -1;
                float tipD = float.PositiveInfinity, length = 0f;
                var tongue = new List<int>();
                foreach (int p in keptList)
                {
                    float3 d = w.X[p] - C;
                    float along = math.dot(d, n);
                    if (along > ClothTopology.TearDepth || along < -s.Inward) continue;
                    float3 dp = d - along * n;
                    if (!(math.length(dp) < r)) continue;
                    double th = Math.Atan2(math.dot(dp, s.E2), math.dot(dp, s.E1));
                    // the sector [ta, tb) modulo a turn
                    double rel = th - ta;
                    rel -= 2 * Math.PI * Math.Floor(rel / (2 * Math.PI));
                    if (rel >= tb - ta) continue;
                    tongue.Add(p);
                }
                foreach (int p in tongue)
                {
                    float3 d = w.X[p] - C;
                    float along = math.dot(d, n);
                    float3 dp = d - along * n;
                    float rho = math.length(dp);
                    float3 u = rho > 1e-9f ? dp / rho : Dir(tm);
                    float out0 = r - rho;
                    length = math.max(length, out0);
                    float dt = math.distance(w.X[p], tipAt);
                    if (dt < tipD) { tipD = dt; tip = p; }
                    w.X[p] = C + along * n + u * (r - out0 * cf) + n * (out0 * sf);
                }
                row.FlapTips.Add(tip);
                row.FlapLengths.Add(length);
                row.FlapTongues.Add(tongue.ToArray());
            }
        }

        // ------------------------------------------------------------ openings: rips and pieces

        /// <summary>The openings 7.3 finds (spec 9.3) as rings: a loop opening its loop; the main band its boundary loop (the longest loop lying in the band).</summary>
        List<DamageRing> DamageRings()
        {
            var res = new List<DamageRing>();
            var sim = Target.Sim;
            var src = new NativeArray<float3>(sim.State.Count, Allocator.TempJob);
            List<ClothOpeningRow> rows;
            try
            {
                Target.SourceAt(Skin, src);
                rows = C.OpeningsIn(Target.Key.Part, sim.Graph, Target.Bones, src, sim.State.X, true, In?.Field);
            }
            catch (Exception e)
            {
                Debug.LogWarning("cloth: the damage set could not find the openings of " + Target.Key.Part + " " + Target.Key.Renderer + ": " + e);
                return res;
            }
            finally { src.Dispose(); }
            var x = sim.State.X;
            foreach (var r in rows)
            {
                if (!r.Opening || r.Name == null || r.Particles == null || r.Particles.Length == 0) continue;
                int[] ring = r.Particles;
                if (r.Kind == ClothOpeningKinds.Band)
                {
                    // the band's boundary loop: the loop holding the most of the band's particles (at least 8 and a quarter of the loop); 7.3 marks InBand only
                    // on the loops that are opening candidates
                    var band = new HashSet<int>(r.Particles);
                    ring = null;
                    int best = 0;
                    foreach (var l in rows)
                    {
                        if (l.Kind != ClothOpeningKinds.Loop || l.Particles == null || l.Particles.Length < 3) continue;
                        int inside = 0;
                        foreach (int q in l.Particles) if (band.Contains(q)) inside++;
                        if (inside >= 8 && 4 * inside >= l.Particles.Length && inside > best) { best = inside; ring = l.Particles; }
                    }
                    if (ring == null) continue;
                }
                if (ring.Length < 3) continue;
                double len = 0;
                for (int i = 0; i < ring.Length; i++) len += math.distance(x[ring[i]], x[ring[(i + 1) % ring.Length]]);
                res.Add(new DamageRing { Name = r.Name, P = ring, Length = len, Weight = len * ClothDamage.OpeningWeight(r.Name) });
            }
            return res;
        }

        /// <summary>(print) A row's triangles (<paramref name="mine"/>) counted as on the outermost surface along the outward normal or under another layer.</summary>
        void CountLayers(QuickGeo G, DrapeQuickOp row, Func<int, bool> mine)
        {
            row.LayerOuter = row.LayerUnder = 0;
            for (int t = 0; t < G.Tri.Length; t++)
            {
                if (!mine(t)) continue;
                int3 c3 = G.Tri[t];
                float3 cen = (G.X[c3.x] + G.X[c3.y] + G.X[c3.z]) / 3f;
                if (QuickOuter(G, t, cen, out _)) row.LayerOuter++;
                else row.LayerUnder++;
            }
        }

        /// <summary>(print) Whether an attachment of the graph joins <paramref name="island"/> to another island (a piece cut off inside it stays held).</summary>
        bool IslandAttached(int island)
        {
            var g = Target.Sim.Graph;
            var att = g.Attach;
            for (int i = 0; i < att.Length; i++)
            {
                int a = att[i].x, b = att[i].y;
                if (a < 0 || b < 0 || a >= g.Island.Length || b >= g.Island.Length) continue;
                if ((g.Island[a] == island) != (g.Island[b] == island)) return true;
            }
            return false;
        }

        /// <summary>A ring drawn by weight (one number of the stream); null when none.</summary>
        DamageRing DrawRing(List<DamageRing> rings)
        {
            double total = 0;
            foreach (var r in rings) total += r.Weight;
            double u = quickRng.Next01() * total;
            if (!(total > 0)) return null;
            foreach (var r in rings) { if (u < r.Weight) return r; u -= r.Weight; }
            return rings[rings.Count - 1];
        }

        /// <summary>The point of a ring at arclength <paramref name="s"/> (where the garment is now), its segment's particles and its unit tangent.</summary>
        static float3 RingAt(QuickGeo G, DamageRing ring, double s, out int pa, out int pb, out float3 tangent)
        {
            int m = ring.P.Length;
            s %= ring.Length;
            if (s < 0) s += ring.Length;
            for (int i = 0; i < m; i++)
            {
                pa = ring.P[i];
                pb = ring.P[(i + 1) % m];
                float3 a = G.X[pa], b = G.X[pb];
                double l = math.distance(a, b);
                if (s <= l || i == m - 1)
                {
                    tangent = math.normalizesafe(b - a);
                    return a + (b - a) * (float)(l > 0 ? Math.Min(1.0, s / l) : 0.0);
                }
                s -= l;
            }
            pa = pb = ring.P[0];
            tangent = float3.zero;
            return G.X[pa];
        }

        /// <summary>The distance from <paramref name="p"/> to a ring's polyline (units).</summary>
        static float RingDistance(QuickGeo G, DamageRing ring, float3 p)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < ring.P.Length; i++) best = math.min(best, ClothTopology.DistToSegment(p, G.X[ring.P[i]], G.X[ring.P[(i + 1) % ring.P.Length]]));
            return best;
        }

        Dictionary<long, int> edgeTriGeo;
        QuickGeo edgeTriOf;

        /// <summary>The drawn triangle on a particle edge (the first by index), -1 when none.</summary>
        int TriangleOnEdge(QuickGeo G, int a, int b)
        {
            if (!ReferenceEquals(edgeTriOf, G))
            {
                edgeTriOf = G;
                edgeTriGeo = new Dictionary<long, int>();
                for (int t = 0; t < G.Tri.Length; t++)
                {
                    int3 c = G.Tri[t];
                    foreach (var (u, v) in new[] { (c.x, c.y), (c.y, c.z), (c.z, c.x) })
                    {
                        long k = ((long)Math.Min(u, v) << 32) | (uint)Math.Max(u, v);
                        if (!edgeTriGeo.ContainsKey(k)) edgeTriGeo[k] = t;
                    }
                }
            }
            return edgeTriGeo.TryGetValue(((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b), out int tri) ? tri : -1;
        }

        /// <summary>At a ring's point: the boundary triangle, its outward normal and the in-surface direction into the cloth, perpendicular to the ring.</summary>
        bool RingFrame(QuickGeo G, int pa, int pb, float3 at, float3 tangent, out int tri, out float3 n, out float3 inward)
        {
            n = inward = float3.zero;
            tri = TriangleOnEdge(G, pa, pb);
            if (tri < 0) return false;
            n = OutwardNormal(G, tri);
            int3 c = G.Tri[tri];
            float3 cen = (G.X[c.x] + G.X[c.y] + G.X[c.z]) / 3f;
            inward = math.normalizesafe(math.cross(n, tangent));
            if (math.dot(inward, cen - at) < 0f) inward = -inward;
            return math.lengthsq(inward) > 0.5f;
        }

        /// <summary>A rip's direction (spec 9.3): the inward direction turned by up to 25 degrees, snapped to the nearer UV axis when within 20 degrees.</summary>
        float3 RipDirection(QuickGeo G, int tri, float3 n, float3 inward, double angleDraw)
        {
            float3 d = ClothDamage.Rotate(inward, n, math.radians((float)(angleDraw * 50.0 - 25.0)));
            if (Weave(G, tri, out float3 pu, out float3 pv))
            {
                float3 bestAxis = float3.zero;
                float bdot = -2f;
                foreach (var ax in new[] { pu, -pu, pv, -pv })
                {
                    float dd = math.dot(ax, d);
                    if (dd > bdot) { bdot = dd; bestAxis = ax; }
                }
                if (bdot >= math.cos(math.radians(20f))) d = bestAxis;
            }
            return d;
        }

        /// <summary>A rip (spec 9.3): an opening by weight, a start on its ring by arclength, the line from the boundary into the cloth; 73f's terms after its first
        /// two mean edges.</summary>
        IEnumerator<bool> DamageRipRun(DrapeQuickOp row)
        {
            bool cut = false;
            var G = QuickGeoNow();
            float2 lr = ClothDamage.LengthOf(dmg.A);
            row.Length = lr.x + (lr.y - lr.x) * (float)quickRng.Next01();
            int places = 0;
            var tally = new SortedDictionary<string, int>(StringComparer.Ordinal);
            void Fail(string why) => tally[why] = (tally.TryGetValue(why, out int c) ? c : 0) + 1;
            while (dmg.Rings.Count > 0 && row.Tries < ClothDamage.Tries && places < ClothDamage.Tries * ClothDamage.Places)
            {
                if (Over()) yield return false;
                places++;
                var ring = DrawRing(dmg.Rings);
                double s = quickRng.Next01() * ring.Length, angleDraw = quickRng.Next01();
                float3 at = RingAt(G, ring, s, out int pa, out int pb, out float3 tangent);
                if (!RingFrame(G, pa, pb, at, tangent, out int tri, out float3 n, out float3 inward)) { Fail("frame"); continue; }
                float3 dir = RipDirection(G, tri, n, inward, angleDraw);
                var march = RipMarch(G, G.Isl[tri], at, n, dir, row.Length, 2f * G.Me, OtherAlong(G, ring));
                if (march == null) { Fail("march " + marchWhy); continue; }
                var pts = new List<float3>(march.Count + 1) { at };
                pts.AddRange(march);
                row.Tries++;
                float share = float.NaN;
                if (HalfSpent()) yield return false;
                string why = DamageCutLine(row, pts, IslandMeanEdge(G, G.Isl[tri]), FlagsLine, out _, w =>
                {
                    share = OuterShare(G, w);
                    return share >= 0.5f ? null : "hidden";
                });
                if (why != null)
                {
                    if (why == "hidden") { Fail("hidden"); continue; }
                    if (why.StartsWith("cut off", StringComparison.Ordinal)) Fail("cut-off");
                    else if (why.StartsWith("lateral", StringComparison.Ordinal)) Fail("lateral");
                    row.Redrawn.Add(why);
                    if (why.StartsWith("refused", StringComparison.Ordinal)) break;
                    continue;
                }
                row.OuterShare = share;
                row.Made = true;
                row.At = at;
                foreach (var q in pts) row.Points.Add(q);
                row.Opening = ring.Name;
                row.StartRing = RingDistance(G, ring, at);
                row.Region = ClothDamage.Regions[RegionOfTriangle(G.Tri[tri])];
                if (Weave(G, tri, out float3 pu, out float3 pv)) { row.Pu = pu; row.Pv = pv; }
                row.FirstDir = InPlane(pts[1] - pts[0], n);
                B.Quick.Rips++;
                cut = true;
                break;
            }
            if (tally.Count > 0) row.Redrawn.Add("places failed: " + string.Join(", ", System.Linq.Enumerable.Select(tally, kv => kv.Key + " " + kv.Value)));
            row.Places = places;
            if (!row.Made && TearWhy == null) B.Quick.Skipped++;
            if (cut) yield return true;
        }

        /// <summary>The pieces' stage, one row a call: a pending piece's removal, else the next piece's cut while the click has removed less than T(a). False when the
        /// stage is over.</summary>
        IEnumerator<bool> NextPieceRun()
        {
            var p = dmg;
            var q = B.Quick;
            if (p.PendingPiece != null) { rowNow = NewRow("removal"); return DamageRemovalRun(rowNow); }
            if (!(p.T > 0)) { q.PieceStageEnd ??= "none asked"; return null; }
            double target = p.T * p.Area0;
            double removed = p.AreaStart - DrawnRestArea();
            double need = target - removed;
            if (need <= 0.002 * p.Area0) { q.PieceStageEnd = "T(a) reached"; return null; }
            // (the lead's ruling, the second try) skipped rows end the stage only once half of T(a) is removed, and never more than 8 in one click
            if (p.PieceRows >= ClothDamage.PieceRowsMax) { q.PieceStageEnd = "the rows' limit"; return null; }
            if (p.PieceSkipped >= ClothDamage.PiecesSkippedCap) { q.PieceStageEnd = ClothDamage.PiecesSkippedCap + " skipped"; return null; }
            if (p.PieceSkippedLate >= ClothDamage.PiecesSkippedMax) { q.PieceStageEnd = ClothDamage.PiecesSkippedMax + " skipped after half of T(a)"; return null; }
            // the openings as the garment stands now (an earlier piece moved the hem)
            p.Rings = DamageRings();
            if (p.Rings.Count == 0) { q.PieceStageEnd = "no opening"; return null; }
            p.PieceRows++;
            rowNow = NewRow("piece");
            return DamagePieceRun(rowNow, need, removed);
        }

        /// <summary>
        /// A piece's cut (spec 9.7 as the lead ruled on 2026-11-12: by a value field): its kind (a hem strip 0.5, the cloth between two rips 0.3, a sleeve or leg end
        /// 0.2), its opening, its area target (0.2-0.4 x T(a) x the garment's area, at most what the click still lacks and 60 % of what remains); the piece is the band
        /// of the particles whose geodesic distance over the garment's edges (Dijkstra on the ring's island) to the ring's arc [s0, s0 + w] (the whole ring for a
        /// tube) is under the depth h, with the ragged term at the nearest arc point, clipped at its zero by 7.3's ClipWalked over every crossed triangle - so the
        /// band meets the boundary at both ends by construction. "The cloth between two rips" is the same band with h a rip's length. Then 73f's dry run read the
        /// other way: one cut-off island of 0.5-1.5 x the target (and at most the target + 3 % of the garment) and nothing else but slivers under 2 % of it, which its
        /// removal takes too. Up to 8 tries.
        /// </summary>
        IEnumerator<bool> DamagePieceRun(DrapeQuickOp row, double need, double removedSoFar)
        {
            var p = dmg;
            bool cutMade = false;
            double share = 0.2 + 0.2 * quickRng.Next01();
            double target = Math.Min(share * p.T * p.Area0, need);
            target = Math.Min(target, 0.6 * Math.Max(0.0, p.AreaStart - removedSoFar));
            double upper = Math.Min(1.5 * target, target + 0.03 * p.Area0);
            row.Target = (float)target;
            int places = 0;
            // nothing changes the garment between the places of a row (a cut ends the loop): one garment for all of them
            QuickGeo G = null;
            while (row.Tries < ClothDamage.Tries && places < ClothDamage.Tries * 4)
            {
                if (Over()) yield return false;
                places++;
                G ??= QuickGeoNow();
                double kindDraw = quickRng.Next01(), sDraw = quickRng.Next01(), hDraw = quickRng.Next01();
                string kind = kindDraw < 0.5 ? ClothDamage.PieceStrip : kindDraw < 0.8 ? ClothDamage.PieceRips : ClothDamage.PieceTube;
                var ring = DrawRing(p.Rings);
                if (ring == null) break;
                // the rings move with the cuts: their length now
                double L = 0;
                for (int i = 0; i < ring.P.Length; i++) L += math.distance(G.X[ring.P[i]], G.X[ring.P[(i + 1) % ring.P.Length]]);
                ring.Length = L;
                if (kind == ClothDamage.PieceTube && !ClothDamage.IsTube(ring.Name)) kind = ClothDamage.PieceStrip;
                bool closed = kind == ClothDamage.PieceTube;
                float h, wdt;
                if (closed)
                {
                    h = (float)math.clamp(target / Math.Max(1e-6, L), 0.2, 1.2);
                    wdt = (float)L;
                }
                else
                {
                    if (kind == ClothDamage.PieceRips)
                    {
                        float2 lr = ClothDamage.LengthOf(p.A);
                        h = lr.x + (lr.y - lr.x) * (float)hDraw;
                    }
                    else
                    {
                        double hmax = Math.Max(0.2, Math.Min(1.2, Math.Sqrt(target / 3.0)));
                        h = (float)(0.2 + (hmax - 0.2) * hDraw);
                    }
                    wdt = (float)Math.Min(Math.Max(0.0, (target - 0.5 * Math.PI * h * h) / h), 0.9 * L);
                }
                var arc = ArcOf(G, ring, closed, sDraw * L, wdt);
                if (arc.Count == 0) { row.Redrawn.Add(kind + ": no arc"); continue; }
                int island = Target.Sim.Graph.Island[arc[0].p];
                if (island < 0) { row.Redrawn.Add(kind + ": no island"); continue; }
                row.Tries++;
                float m = IslandMeanEdge(G, island);
                float amp = ClothTopology.RagAmplitude(m, p.A);
                double tooth = ClothTopology.RagToothEdges * m;
                if (HalfSpent()) yield return false;
                var po = new PieceOut();
                var pw = PieceWorkRun(arc, island, h, row.Seed, amp, tooth, closed ? L : 0.0, G.Me, po);
                while (pw.MoveNext()) yield return false;
                var w = po.W;
                int inBand = po.InBand, walkedTris = po.Walked;
                string joined = po.Joined;
                row.DryMs += po.Ms;
                B.Quick.PieceStepMaxMs = Math.Max(B.Quick.PieceStepMaxMs, po.StepMaxMs);
                var dry = new System.Diagnostics.Stopwatch();
                bool manyIslands = joined.IndexOf('+') >= 0;
                string detail = " (" + ring.Name + ", islands " + joined + ", arc " + arc.Count + ", h " +
                                h.ToString("0.00", CultureInfo.InvariantCulture) + ", band " + inBand + " particles, " + walkedTris + " triangles walked)";
                if (w == null || w.Empty) { row.Redrawn.Add(kind + ": touched nothing" + detail); continue; }
                // one island of the target's size and nothing else: slivers (under 2 % of the target together) go with it
                if (HalfSpent()) yield return false;
                dry.Restart();
                var cut = CutOffParts(w);
                row.DryMs += dry.Elapsed.TotalMilliseconds;
                B.Quick.PieceStepMaxMs = Math.Max(B.Quick.PieceStepMaxMs, dry.Elapsed.TotalMilliseconds);
                cut.Sort((x, y) => y.area.CompareTo(x.area));
                double rest = 0;
                for (int i = 1; i < cut.Count; i++) rest += cut[i].area;
                // (the lead's ruling, the second try) on joined islands the parts the band cuts off go with the piece, their areas summed against the bounds;
                // on a single island a fragment beyond 2 % of the target means a bad cut (the main body stays: CutOffParts keeps each component's largest part)
                if (cut.Count == 0 || (!manyIslands && rest > 0.02 * target)) { row.Redrawn.Add(kind + ": " + cut.Count + " parts cut off" + detail); continue; }
                double area = manyIslands ? cut[0].area + rest : cut[0].area;
                if (manyIslands && cut.Count > 1) detail += " (" + cut.Count + " parts together)";
                if (area < 0.5 * target || area > upper)
                {
                    row.Redrawn.Add(kind + ": area " + area.ToString("0.###", CultureInfo.InvariantCulture) + " of " + target.ToString("0.###", CultureInfo.InvariantCulture) + detail);
                    continue;
                }
                if (ClothDamage.LayerPrints)
                {
                    var inPiece = new HashSet<int>();
                    foreach (var part in cut) foreach (int pp in part.particles) inPiece.Add(pp);
                    CountLayers(G, row, t => inPiece.Contains(G.Tri[t].x) && inPiece.Contains(G.Tri[t].y) && inPiece.Contains(G.Tri[t].z));
                }
                row.Piece = kind;
                row.Opening = ring.Name;
                row.Islands = joined;
                row.Area = (float)area;
                row.Depth = h;
                row.Width = wdt;
                row.At = G.X[arc[0].p];
                row.Ragged = amp;
                row.MeanEdge = m;
                row.StartRing = 0f;
                // the operation: kind brush with the arc's points bound as its path (at most 64), the sides opened by tearOpen
                w.Open(TearOpen);
                var path = new List<float3>();
                int stride = Math.Max(1, (arc.Count + 63) / 64);
                for (int i = 0; i < arc.Count; i += stride) { int ap = arc[i].p; path.Add(Bind(ap, G.X[ap])); row.Points.Add(G.X[ap]); }
                var op = w.Op(ClothTearOp.KindBrush, row.Seed, float3.zero, path, 0f);
                op.Group = p.Group;
                op.Flags = FlagsLine;
                if (!ApplyTearWork(w, op)) { row.Redrawn.Add("refused: " + TearWhy); break; }
                row.CutMs = LastApplyMs;
                Result.Clipped += w.Clipped;
                Result.Splits += w.Pairs.Count;
                row.Flags = FlagsLine;
                row.Op = Target.TornLog.Operations.Count - 1;
                row.Made = true;
                var all = new List<int>();
                foreach (var c in cut) all.AddRange(c.particles);
                all.Sort();
                p.PendingPiece = all.ToArray();
                p.PendingKind = kind;
                p.PendingTarget = (float)target;
                cutMade = true;
                break;
            }
            row.Places = places;
            if (!row.Made && TearWhy == null)
            {
                p.PieceSkipped++;
                if (removedSoFar >= 0.5 * p.T * p.Area0) p.PieceSkippedLate++;
                B.Quick.PiecesSkipped++;
                B.Quick.Skipped++;
            }
            if (cutMade) yield return true;
        }

        /// <summary>A ring's arc as particles with their arclength: the whole ring (a tube), else the particles with arclength in [s0, s0 + w] round the closed ring
        /// (at least the one nearest s0).</summary>
        static List<(int p, double s)> ArcOf(QuickGeo G, DamageRing ring, bool whole, double s0, double w)
        {
            var res = new List<(int p, double s)>();
            int m = ring.P.Length;
            double L = ring.Length, acc = 0;
            int nearest = -1;
            double nd = double.PositiveInfinity;
            for (int i = 0; i < m; i++)
            {
                double s = acc;
                acc += math.distance(G.X[ring.P[i]], G.X[ring.P[(i + 1) % m]]);
                if (whole) { res.Add((ring.P[i], s)); continue; }
                double rel = s - s0;
                rel -= L * Math.Floor(rel / L);
                if (rel <= w) res.Add((ring.P[i], s0 + rel));
                double d = Math.Min(rel, L - rel);
                if (d < nd) { nd = d; nearest = ring.P[i]; }
            }
            if (res.Count == 0 && nearest >= 0) res.Add((nearest, s0));
            return res;
        }

        /// <summary>(the pace set) A piece try's results and its active time (its longest uninterrupted step).</summary>
        sealed class PieceOut
        {
            public ClothTearWork W;
            public int InBand, Walked;
            public string Joined;
            public double Ms, StepMaxMs;
        }

        /// <summary>
        /// (the lead's ruling after the diagnostics of 2026-11-12: over the ring's island and every island the attachments join to it, across the attachment links,
        /// so the cut goes through each layer - a sewn-on waistband with its skirt, a shell with its lining - as 7.3's line cut does; the operation is the same kind
        /// brush in its resolved form, the log's version 1)
        /// A piece's work by its value field (the lead's ruling for spec 9.7): per particle of the arc's island its geodesic distance d over the graph's edges to the
        /// arc (Dijkstra, positions now) and the arclength s of the arc particle it is nearest; the value d - h + the ragged term at s (period L for a tube), +1 where the
        /// band does not reach; 7.3's ClipWalked over every drawn triangle whose corners' values change sign, the open's direction away from the nearest arc point.
        /// (the pace set, the lead's ruling (c)) <see cref="PieceOut"/>'s work over frames under the budget: the islands and the graph, the field
        /// (Dijkstra, a yield every 256 settled particles when the budget is spent), the values, the walk.
        /// </summary>
        IEnumerator<bool> PieceWorkRun(List<(int p, double s)> arc, int island, float h, uint seed, double amp, double tooth, double period, float me, PieceOut o)
        {
            var seg = System.Diagnostics.Stopwatch.StartNew();
            void Mark() { double t = seg.Elapsed.TotalMilliseconds; o.Ms += t; o.StepMaxMs = Math.Max(o.StepMaxMs, t); }
            int inBand = 0, walkedTris = 0;
            string joined;
            var w = Target.NewWork();
            o.W = w;
            var g = Target.Sim.Graph;
            int n = w.Particles;
            // (the lead's ruling after the diagnostics) the field runs over the ring's island and every island the graph's attachments join to it (a lining or
            // a band sewn on), across the attachments too, so the band is cut through every layer and the dry run can separate it
            var att = g.Attach;
            var islands = new HashSet<int> { island };
            for (bool grew = true; grew;)
            {
                grew = false;
                for (int i = 0; i < att.Length; i++)
                {
                    int x0 = att[i].x, y0 = att[i].y;
                    if (x0 < 0 || y0 < 0 || x0 >= g.Island.Length || y0 >= g.Island.Length) continue;
                    int ia = g.Island[x0], ib = g.Island[y0];
                    if (islands.Contains(ia) != islands.Contains(ib)) { islands.Add(ia); islands.Add(ib); grew = true; }
                }
            }
            joined = string.Join("+", System.Linq.Enumerable.OrderBy(islands, i => i));
            var adj = new List<int>[n];
            var edges = g.Edges;
            for (int e = 0; e < edges.Length; e++)
            {
                int a = edges[e].x, b = edges[e].y;
                if (a >= n || b >= n || !islands.Contains(g.Island[a]) || !islands.Contains(g.Island[b])) continue;
                (adj[a] ??= new List<int>()).Add(b);
                (adj[b] ??= new List<int>()).Add(a);
            }
            for (int i = 0; i < att.Length; i++)
            {
                int a = att[i].x, b = att[i].y;
                if (a < 0 || b < 0 || a >= n || b >= n || !islands.Contains(g.Island[a])) continue;
                (adj[a] ??= new List<int>()).Add(b);
                (adj[b] ??= new List<int>()).Add(a);
            }
            o.Joined = joined;
            if (Over()) { Mark(); yield return false; seg.Restart(); }
            var dist = new double[n];
            var src = new double[n];
            for (int i = 0; i < n; i++) dist[i] = double.PositiveInfinity;
            var heap = new SortedSet<(double d, int p)>();
            foreach (var (ap, s) in arc)
            {
                if (ap >= n || dist[ap] == 0) continue;
                dist[ap] = 0;
                src[ap] = s;
                heap.Add((0, ap));
            }
            double cap = h + 2.5 * Math.Abs(amp) + 2 * me;
            int settled = 0;
            while (heap.Count > 0)
            {
                if ((++settled & 255) == 0 && Over()) { Mark(); yield return false; seg.Restart(); }
                var top = heap.Min;
                heap.Remove(top);
                if (top.d > cap) break;
                var l = adj[top.p];
                if (l == null) continue;
                foreach (int q in l)
                {
                    double nd = top.d + math.distance(w.X[top.p], w.X[q]);
                    if (nd >= dist[q]) continue;
                    if (!double.IsPositiveInfinity(dist[q])) heap.Remove((dist[q], q));
                    dist[q] = nd;
                    src[q] = src[top.p];
                    heap.Add((nd, q));
                }
            }
            if (Over()) { Mark(); yield return false; seg.Restart(); }
            var F = new double[n];
            for (int i = 0; i < n; i++)
            {
                double f = double.IsPositiveInfinity(dist[i]) ? 1.0 : dist[i] - h + ClothTopology.Rag(src[i], seed, amp, tooth, period);
                if (f > -1e-6 && f < 1e-6) f = 1e-6;
                F[i] = f;
                if (f < 0) inBand++;
            }
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            var walked = new List<int>();
            for (int i = 0; i < corners.Count; i++)
            {
                int3 c = corners[i];
                double f0 = F[w.R2P[c.x]], f1 = F[w.R2P[c.y]], f2 = F[w.R2P[c.z]];
                bool pos = f0 > 0 || f1 > 0 || f2 > 0, neg = f0 < 0 || f1 < 0 || f2 < 0;
                if (pos && neg) walked.Add(i);
            }
            walkedTris = walked.Count;
            o.InBand = inBand;
            o.Walked = walkedTris;
            if (walked.Count == 0) { Mark(); yield break; }
            if (Over()) { Mark(); yield return false; seg.Restart(); }
            var arcX = new List<float3>(arc.Count);
            foreach (var (ap, _) in arc) arcX.Add(w.X[ap]);
            float3 OpenAt(float3 q)
            {
                float best = float.PositiveInfinity;
                float3 a = q;
                foreach (var x in arcX) { float d = math.distancesq(x, q); if (d < best) { best = d; a = x; } }
                return math.normalizesafe(q - a, new float3(0f, 1f, 0f));
            }
            w.ClipWalked(ids, corners, walked, F, OpenAt);
            Mark();
        }

        /// <summary>A piece's removal (spec 9.7): 7.3's kind remove of the live triangles whose corners are all the cut-off island's, with the click's group and the
        /// flag "a piece's removal".</summary>
        IEnumerator<bool> DamageRemovalRun(DrapeQuickOp row)
        {
            var p = dmg;
            var set = new HashSet<int>(p.PendingPiece);
            row.Piece = p.PendingKind;
            row.Target = p.PendingTarget;
            p.PendingPiece = null;
            var torn = Target.Torn;
            var rp = Target.Sim.Graph.RenderToParticle;
            var tris = new List<int>();
            for (int t = 0; torn != null && t < torn.TriangleTotal; t++)
            {
                if (!torn.IsAlive(t)) continue;
                bool all = true;
                for (int c = 0; c < 3 && all; c++) { int v = torn.Corner(t, c); all = v >= 0 && v < rp.Length && set.Contains(rp[v]); }
                if (all) tris.Add(t);
            }
            if (tris.Count == 0) { row.Redrawn.Add("the piece holds no triangle"); B.Quick.Skipped++; yield break; }
            double before = DrawnRestArea();
            var w = Target.NewWork();
            w.RemoveTriangles(tris);
            const byte flags = ClothTearOp.FlagPiece | ClothTearOp.FlagDamage;
            var op = w.Op(ClothTearOp.KindRemove, row.Seed, float3.zero, null, 0f);
            op.Group = p.Group;
            op.Flags = flags;
            if (!ApplyTearWork(w, op)) { row.Redrawn.Add("refused: " + TearWhy); yield break; }
            Result.Removed += tris.Count;
            row.Flags = flags;
            row.Op = Target.TornLog.Operations.Count - 1;
            row.Triangles = tris.Count;
            row.Area = (float)(before - DrawnRestArea());
            p.PieceArea += row.Area;
            row.Made = true;
            row.Tries = 1;
            row.CutMs = LastApplyMs;
            B.Quick.Pieces++;
            yield return true;
        }

        /// <summary>
        /// The parts a work would cut off (CutOffShare's components read the other way, spec 9.7's dry run): per cut-off component its particles (ascending, the ids
        /// the torn graph gives them) and its drawn area in rest space (units squared).
        /// </summary>
        List<(int[] particles, double area)> CutOffParts(ClothTearWork w)
        {
            var res = new List<(int[] particles, double area)>();
            var g = Target.Sim.Graph;
            int nb = w.BaseParticles, n = w.Particles;
            var before = new int[nb];
            var after = new int[n];
            for (int i = 0; i < nb; i++) before[i] = i;
            for (int i = 0; i < n; i++) after[i] = i;
            int Find(int[] u, int i) { while (u[i] != i) { u[i] = u[u[i]]; i = u[i]; } return i; }
            void Join(int[] u, int a, int b) { a = Find(u, a); b = Find(u, b); if (a != b) { if (a < b) u[b] = a; else u[a] = b; } }
            var tris = g.Triangles;
            for (int i = 0; i < tris.Length; i++) { int3 c = tris[i]; Join(before, c.x, c.y); Join(before, c.y, c.z); }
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
            int Anc(int q) { while (q >= nb) q = w.Parents[q - nb].a; return q; }
            var sizes = new Dictionary<(int b, int a), int>();
            for (int q = 0; q < n; q++)
            {
                if (!drawn[q]) continue;
                var k = (Find(before, Anc(q)), Find(after, q));
                sizes[k] = (sizes.TryGetValue(k, out int s) ? s : 0) + 1;
            }
            var goesOn = new Dictionary<int, (int a, int size)>();
            foreach (var kv in sizes)
                if (!goesOn.TryGetValue(kv.Key.b, out var cur) || kv.Value > cur.size || (kv.Value == cur.size && kv.Key.a < cur.a)) goesOn[kv.Key.b] = (kv.Key.a, kv.Value);
            var members = new SortedDictionary<int, List<int>>();
            for (int q = 0; q < n; q++)
            {
                if (!drawn[q]) continue;
                int b = Find(before, Anc(q)), a = Find(after, q);
                if (goesOn[b].a == a) continue;
                if (!members.TryGetValue(a, out var l)) members[a] = l = new List<int>();
                l.Add(q);
            }
            foreach (var kv in members)
            {
                double area = 0;
                foreach (var c in corners)
                    if (Find(after, w.R2P[c.x]) == kv.Key) area += RestArea(w.Mesh, c);
                res.Add((kv.Value.ToArray(), area));
            }
            return res;
        }

        // ------------------------------------------------------------ small holes (spec 9.1, 10.3)

        /// <summary>The click's small holes on the garment as it stands after its mesh operations: radius U(0.015, 0.035 + 0.02 a), places by weight on the outer
        /// surface, the whole circle one mean edge from every boundary and apart from each other; the centre in rest space (the drawn triangle's corners' rest
        /// positions by the barycentric). Committed with the drape (DamageCommit).</summary>
        IEnumerator<bool> DamageSmallHolesRun()
        {
            var q = B.Quick;
            var p = dmg;
            if (p.Small <= 0) yield break;
            var G = QuickGeoNow();
            var cum = G.Eligible.Length > 0 ? DamageCum(G) : null;
            float2 rr = ClothDamage.SmallRadiusOf(p.A);
            var made = new List<(float3 c, float r)>();
            for (int k = 0; k < p.Small; k++)
            {
                if (Over()) yield return false;
                var row = NewRow("small");
                rowNow = row;
                row.Frames = 0;
                row.Radius = rr.x + (rr.y - rr.x) * (float)quickRng.Next01();
                int places = 0;
                while (cum != null && places < ClothDamage.Places)
                {
                    places++;
                    DamagePlace(G, cum, out int tri, out float3 c, out float3 bary);
                    float need = row.Radius + G.Me;
                    if (!QuickOuter(G, tri, c, out _) || QuickToBoundary(G, c, need) < need) continue;
                    bool near = false;
                    foreach (var (hc, hr) in made) if (math.distance(c, hc) < row.Radius + hr) near = true;
                    if (near) continue;
                    int3 t = G.Tri[tri];
                    float3 rest = bary.x * RestOfParticle(t.x) + bary.y * RestOfParticle(t.y) + bary.z * RestOfParticle(t.z);
                    var hole = ClothSmallHole.Of(rest.x, rest.y, rest.z, row.Radius, row.Seed, ClothSmallHole.FromDamage);
                    hole.Group = p.Group;
                    q.SmallMade.Add(hole);
                    made.Add((c, row.Radius));
                    row.At = c;
                    row.Made = true;
                    row.Tries = 1;
                    row.Region = ClothDamage.Regions[RegionOfTriangle(t)];
                    q.SmallHoles++;
                    break;
                }
                row.Places = places;
                if (!row.Made) q.Skipped++;
            }
        }

        /// <summary>A particle's rest position (its lowest render vertex's position in the torn arrays, or the source's): channel 6's xyz there.</summary>
        float3 RestOfParticle(int particle)
        {
            int v = Target.Sim.Graph.ParticleVertex[particle];
            var torn = Target.Torn;
            if (torn != null) return new float3(torn.Position(v, 0), torn.Position(v, 1), torn.Position(v, 2));
            var pos = Target.SourceArrays.Positions;
            return new float3(pos[3 * v], pos[3 * v + 1], pos[3 * v + 2]);
        }

        // ------------------------------------------------------------ areas (rest space)

        static double RestArea(ClothTornMesh m, int3 c)
        {
            double3 a = new double3(m.Position(c.x, 0), m.Position(c.x, 1), m.Position(c.x, 2));
            double3 b = new double3(m.Position(c.y, 0), m.Position(c.y, 1), m.Position(c.y, 2));
            double3 d = new double3(m.Position(c.z, 0), m.Position(c.z, 1), m.Position(c.z, 2));
            return 0.5 * math.length(math.cross(b - a, d - a));
        }

        /// <summary>The drawn triangles' area now in rest space (the working mesh, the definition's removed triangles left out).</summary>
        double DrawnRestArea()
        {
            var w = Target.NewWork();
            var ids = new List<int>();
            var corners = new List<int3>();
            w.Drawn(ids, corners);
            double s = 0;
            foreach (var c in corners) s += RestArea(w.Mesh, c);
            return s;
        }

        /// <summary>The garment's source area in rest space: the source's triangles but the definition's removed ones.</summary>
        double SourceRestArea(ClothMeshArrays sa)
        {
            int T = 0;
            foreach (var sm in sa.SubMeshes) T += sm.Length / 3;
            var removed = Target.Definition?.RemovedFor(T);
            var m = new ClothTornMesh(sa);
            double s = 0;
            int t0 = 0;
            foreach (var sm in sa.SubMeshes)
            {
                for (int j = 0; j + 2 < sm.Length; j += 3)
                {
                    int id = t0 + j / 3;
                    if (removed != null && id < removed.Length && removed[id]) continue;
                    s += RestArea(m, new int3(sm[j], sm[j + 1], sm[j + 2]));
                }
                t0 += sm.Length / 3;
            }
            return s;
        }

        // ------------------------------------------------------------ the commit

        /// <summary>
        /// (spec 9.1, 14.1) The click's small holes into the garment's `looks` entry of <paramref name="block"/> (the commit's copy), so the drape and the holes
        /// are one entry «Quick tear» and an undo gives them back together; the click changes no look value («Fray the hems» is its switch's alone, the lead's
        /// ruling R1 of 2026-11-13). Null, or why the entry could not take them.
        /// </summary>
        internal string DamageCommit(CharaCloth block, ClothGarmentKey key)
        {
            var q = B.Quick;
            if (q == null || dmg == null || q.SmallMade.Count == 0) return null;
            var e = ClothLooks.Ensure(block, key, out string why);
            if (e == null) return why;
            bool merged = false;
            foreach (var h in q.SmallMade) { ClothLooks.AddHole(e, h, out bool m); merged |= m; }   // AddHole keeps a copy of its argument
            q.HolesMerged = merged;
            ClothLooks.Prune(block, e);
            return null;
        }
    }
}
