// TearLookTest (Phase 7.3a, R3): damage sets - «Quick tear» at a «Damage» amount (8.4, 9; ClothDamage.cs), headless, on the clothed
// targets and the trial outfit, the plain use at the origin and the panel's «Make cloth» with the root at (0, 10, 0) (UndressTest's harness, parts LookH_D):
//   QD1   each level (light 25 %, medium 50 %, 70 %, heavy 85 %; and 100 %) asks for spec 9.1's counts on both targets' tops and bottoms and the trial jacket and skirt;
//         every row made or counted skipped; the click's operations one group with the damage flag; frayHems never set by a click (the lead's ruling R1 of
//         2026-11-13; it was "from 40 %"); the open share printed per level and garment
//   QD8   torn-away pieces (the lead's reading): the open share at 25 / 50 / 70 / 85 / 100 % in 0 / 0.1-2 / 5-8 / 15-25 / 30-40 % (every fixture garment and
//         variant: both targets' tops and bottoms, the trial jacket and skirt) and not falling from 50 % upward on one seed; under 70 % no piece; each piece a cut and a kind-5 removal
//         (flag bit 4) in the click's group; a garment with no piece named; «Mend the last tear» brings the source's area back
//   QE4   (headless part) a heavy set's flapped hole on BR-Chan's top: k tongues, each at least one mean edge long, its tip at least 0.05 units out of the
//         hole's plane after the relax, no tongue particle deeper than 0.02 in the body field
//   QD2   rips start within 0.02 of a named opening's ring and cut the outer surface along half their length at least; over 50 seeds (20 in the panel's variant) the share of tear and hole starts on shoulder, chest,
//         hips and thigh triangles is above their share of the area
//   QE2   along the weave: every weave tear's first segment within 12 degrees of P_u or P_v of its start triangle; a seam tear's within 20 degrees of its seam's
//         first edge (the product's seam rule: the chain is followed while it turns under 20 degrees a node; the lead's ruling after R3b's bisect) (the runs of QD2)
//   QD4   one click = one entry «Quick tear» and one group (the small holes carry it); «Mend the last tear» takes the whole click back; undo
//         gives the state before bit for bit
//   QD5   the same seed and amount give the same log SHA, holes and values; another seed another SHA;  QR2  a heavy set's log SHA three times from one state
//   QD6   a garment without an opening (HERO107's shoes plain, BR-Chan's boots' op01 panel) gives its rips to the tears;  QD7  nothing placed: no operation, no entry
//   QE1   damage paths are ragged (A = 1.0 m (0.5 + a)), restated by the lead after R3b's bisect (QN20: a tear's cut line is ragged only as far as the mesh
//         allows): at 50 % and 85 % the click's tears summed - lip over span over the tears whose cloth.tear control reads under 1.3 - printed against 1.05 and the control's sum + 0.03 (no judged ratio: QN20);
//         Present: tears >= 3; the per-tear table printed; rips left out (a rip at a folded hem cuts two layers of one island)
//   QE5   the commands' cuts are 73f's: cloth.tear and cloth.cut on OR1's fixture give OR1's drape SHAs
//   QW7   (print; the one-second rule) the click with the panel's frame budget at 50 % and 85 % on BR-Chan's top and bottom: the first cut, the entry, the rows'
//         times by part (QD1 prints the click at 85 % on every garment)
// Every click's rows are printed. Nothing is viewed.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>R3's seeds (fixed before the first run).</summary>
    const uint DmSeedA = 0x7A3D0A01u, DmSeedB = 0x7A3D0B02u, DmSeedC = 0x7A3D0C03u;
    /// <summary>The levels QD1 and QD8 click (light, medium, 70 % where the pieces start, heavy, the slider's end).</summary>
    static readonly float[] DmAmounts = { ClothDamage.Light, ClothDamage.Medium, ClothDamage.PiecesFrom, ClothDamage.Heavy, 1f };

    // ------------------------------------------------------------ helpers

    /// <summary>The largest look derivation of the last DmClick's frames (ClothLook.Row.DeriveMs, QW4's print) and its stream writes.</summary>
    static double dmDeriveMs;
    static long dmStreamWrites;
    /// <summary>The Stopwatch timestamp of the last DmClick's op call (QW7's way to the first cut).</summary>
    static long dmCallTs;
    /// <summary>DmClick's clicks in this process, and its frames (QW8).</summary>
    static int dmClicks, dmFrames;

    /// <summary>Milliseconds between two Stopwatch timestamps (-1: one not reached).</summary>
    static double DmTsMs(long a, long b) => a == 0 || b == 0 ? -1 : (b - a) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    /// <summary>A click's way from the op's call to its first cut, by part (QW7; the lead's request of 2026-11-12).</summary>
    static string DmWay(DrapeQuickTear q) => q == null ? "no record" :
        $"the call to the drape's begin {F(DmTsMs(dmCallTs, q.EnterTs), 1)} ms, to the session made {F(DmTsMs(q.EnterTs, q.BeginTs), 1)} ms (the stillness wait), its pose {F(DmTsMs(q.BeginTs, q.PosedTs), 1)} ms, " +
        $"the field {F(DmTsMs(q.PosedTs, q.FieldTs), 1)} ms ({(q.FieldReady ? "ready" : "baked, " + q.FieldWaited + " frames waited")}), the settle's start {F(DmTsMs(q.FieldTs, q.SettledTs), 1)} ms, " +
        $"the solver's start {F(DmTsMs(q.SettledTs, q.StartedTs), 1)} ms, to the first frame of work {F(DmTsMs(q.StartedTs, q.FirstWorkTs), 1)} ms, the first frame's work to the first cut " +
        $"{F(DmTsMs(q.FirstWorkTs, q.FirstCutTs), 1)} ms; the call to the first cut {F(DmTsMs(dmCallTs, q.FirstCutTs), 1)} ms, the call to the session made {F(DmTsMs(dmCallTs, q.BeginTs), 1)} ms";

    /// <summary>A click at <paramref name="amount"/>: the garment's `damage` value set (not recorded), then the button's path (StudioOps.UndressQuickTear) run to
    /// its end by real time (a frame, then 1 ms; at most 180 s), the look's derivation read at every frame; applied.</summary>
    static DrapeRun DmClick(Host h, string k, ClothGarmentKey key, float amount, uint seed, out OpResult r, out double ms, bool action = false)
    {
        TearValues(h, k, key, new { damage = amount });
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long w0 = ClothLook.StreamWrites;
        dmDeriveMs = 0;
        dmCallTs = System.Diagnostics.Stopwatch.GetTimestamp();
        dmClicks++;
        r = h.Ops.UndressQuickTear(k, key.Part, key.Renderer, seed, action, ExecuteOptions.From(CommandSource.User));
        var run = r.Ok ? r.Value as DrapeRun : null;
        while (run != null && !run.Done && sw.Elapsed.TotalSeconds < 180)
        {
            dmFrames++;
            h.App.Frame(Dt);
            var row = h.Part.CharaState(k)?.Look?.RowOf(key);
            if (row != null) dmDeriveMs = Math.Max(dmDeriveMs, row.DeriveMs);
            System.Threading.Thread.Sleep(1);
        }
        ms = sw.Elapsed.TotalMilliseconds;
        h.Rt.ApplyNow();
        h.Frames(2);
        var after = h.Part.CharaState(k)?.Look?.RowOf(key);
        if (after != null) dmDeriveMs = Math.Max(dmDeriveMs, after.DeriveMs);
        dmStreamWrites = ClothLook.StreamWrites - w0;
        return run;
    }

    /// <summary>A click's rows in words.</summary>
    static string DmText(DrapeQuickTear q)
    {
        if (q == null) return "no record";
        var rows = q.Ops.Select((o, i) => $"#{i} {o.Kind}{(o.Piece != null ? "/" + o.Piece : "")} {(o.Made ? "made" : "SKIPPED")}" +
                                          (o.Kind == "small" ? $" r {F(o.Radius, 3)}" : o.Kind == "hole" ? $" r {F(o.Radius, 3)} (drawn {F(o.RadiusDrawn, 3)}) flaps {o.Flaps}{(o.Islands != null ? " islands " + o.Islands : "")}{(o.Made ? $" triangles outer {o.LayerOuter} under {o.LayerUnder}" : "")}" : o.Kind == "removal" ? $" triangles {o.Triangles} area {F(o.Area, 3)}" :
                                           o.Kind == "piece" ? $" target {F(o.Target, 3)} area {F(o.Area, 3)} h {F(o.Depth, 2)} w {F(o.Width, 2)} {o.Opening}{(o.Islands != null ? " islands " + o.Islands : "")}{(o.Made ? $" triangles outer {o.LayerOuter} under {o.LayerUnder}" : "")}, dry runs {F(o.DryMs, 0)} ms" : $" length {F(o.Length, 2)} on the cloth {F(o.OnCloth, 2)}") +
                                          (o.Kind == "tear" && o.Made ? $", placed at place {o.Places}" : "") +
                                          (o.Kind == "rip" && o.Made ? $" from {o.Opening} on the outer surface {F(o.OuterShare * o.OnCloth, 2)} of {F(o.OnCloth, 2)}, cut off {F(100f * o.CutOff, 2)} %, placed at place {o.Places}" : "") +
                                          (o.Region != null ? " " + o.Region : "") + $" places {o.Places} tries {o.Tries}, {F(o.Ms, 0)} ms in {o.Frames} frame(s), the cut {F(o.CutMs, 1)} ms" + (o.Redrawn.Count > 0 ? " [" + string.Join(" / ", o.Redrawn.Take(4)) + (o.Redrawn.Count > 4 ? " / ..." : "") + "]" : ""));
        return $"seed {q.Seed:x8} amount {F(q.AmountUsed, 2)} group {q.Group}: asked tears {q.TearsWanted} holes {q.HolesWanted} rips {q.RipsWanted} small {q.SmallWanted} T {F(q.PieceShare, 3)}; " +
               $"made tears {q.Tears} holes {q.Holes} rips {q.Rips} pieces {q.Pieces} small {q.SmallHoles}, skipped {q.Skipped} (pieces {q.PiecesSkipped}); " +
               $"the piece stage: {q.Pieces} made, {q.PiecesSkipped} skipped, ended by {q.PieceStageEnd ?? "-"}, {F(q.PieceStageMs, 0)} ms, its longest step {F(q.PieceStepMaxMs, 0)} ms; open {F(100.0 * q.Open, 2)} %, " +
               $"openings {q.Openings} [{q.OpeningsText}]; times: the start {F(q.StartMs, 0)} ms, the openings {F(q.RingsMs, 0)} ms, the rips' distance fields {F(q.RipFieldMs, 1)} ms ({q.RipFields}), the session's begin to the first cut {F(q.FirstOpMs, 0)} ms, the click's work {F(q.Ms, 0)} ms in {q.Frames} frames [{string.Join("; ", rows)}]";
    }

    /// <summary>
    /// (the lead's ruling after b0b6ead0) QD8's named findings of the row of record: a (garment, variant, level) whose open share was recorded off its range
    /// prints as WARN with the finding's words while its share stays within <see cref="DmNamedDrift"/> points of the recorded one. (The lead's ruling after
    /// R3b's fix of the rip's stop term, 2026-11-13: the table rewritten from R3b's run runs\f1 - the cases out of range with the fix; the trial jacket's
    /// plain 100 % and panel 70 % / 100 % came into range and left it.)
    /// </summary>
    static readonly (string garment, bool panel, int level, double share, string words)[] DmNamed =
    {
        ("BR-Chan's top", false, 70, 4.8645, "named finding: the 70 % share under its range with its pieces"),
        ("BR-Chan's bottom", false, 70, 4.8174, "named finding: the 70 % share under its range with its pieces"),
        ("BR-Chan's bottom", true, 70, 4.9984, "named finding: the 70 % share under its range with its pieces"),
        ("BR-Chan's bottom", true, 100, 16.1741, "named finding: the share off its range on a garment with joined islands; 100 % under 85 %"),
        ("HERO107's top", true, 70, 4.9301, "named finding: the 70 % share under its range with its pieces"),
        ("the trial jacket", false, 70, 4.8640, "named finding: the 70 % share under its range with its pieces"),
    };

    /// <summary>How far (points of open share) a named case may move before it fails again: the finding itself changed.</summary>
    const double DmNamedDrift = 0.5;

    static (double share, string words) DmNamedShare(string garment, bool panel, float amount)
    {
        int level = (int)Math.Round(100 * amount);
        foreach (var n in DmNamed)
            if (n.panel == panel && n.level == level && garment.StartsWith(n.garment, StringComparison.Ordinal)) return (n.share, n.words);
        return (0, null);
    }

    /// <summary>(QD10) The source triangles a click's pieces removed, by the graph's island of their first corner ("none" when none).</summary>
    static string DmRemovedByIsland(ClothInstance inst)
    {
        var rem = inst?.RemovedSource;
        if (rem == null) return "none";
        var sa = inst.SourceArrays;
        var g = inst.Sim.Graph;
        var by = new SortedDictionary<int, int>();
        int st = 0;
        foreach (var sm in sa.SubMeshes)
            for (int j = 0; j + 2 < sm.Length; j += 3, st++)
            {
                if (st >= rem.Length || !rem[st]) continue;
                int v = sm[j];
                int isl = v < g.RenderToParticle.Length ? g.Island[g.RenderToParticle[v]] : -1;
                by[isl] = by.TryGetValue(isl, out int c) ? c + 1 : 1;
            }
        return by.Count == 0 ? "none" : string.Join(", ", by.Select(kv => kv.Key + ": " + kv.Value));
    }

    /// <summary>The drawn triangles' area of an instance in rest space (the working torn mesh, or the source; the definition's removed ones left out).</summary>
    static double DmArea(ClothInstance inst)
    {
        double s = 0;
        double A(float3 a, float3 b, float3 c) => 0.5 * math.length(math.cross((double3)b - a, (double3)c - a));
        if (inst.Torn != null)
        {
            var t = inst.Torn;
            var rem = inst.RemovedSource;
            for (int i = 0; i < t.TriangleTotal; i++)
            {
                if (!t.IsAlive(i)) continue;
                int p = t.ParentOf(i);
                if (rem != null && p < rem.Length && rem[p]) continue;
                s += A(TP(t, t.Corner(i, 0)), TP(t, t.Corner(i, 1)), TP(t, t.Corner(i, 2)));
            }
            return s;
        }
        var sa = inst.SourceArrays;
        var removed = inst.Definition?.RemovedFor(inst.SourceTriangleCount);
        int st = 0;
        float3 P(int v) => new float3(sa.Positions[3 * v], sa.Positions[3 * v + 1], sa.Positions[3 * v + 2]);
        foreach (var sm in sa.SubMeshes)
            for (int j = 0; j + 2 < sm.Length; j += 3, st++)
            {
                if (removed != null && st < removed.Length && removed[st]) continue;
                s += A(P(sm[j]), P(sm[j + 1]), P(sm[j + 2]));
            }
        return s;
    }

    /// <summary>(a named behaviour, the lead's ruling) The click's rips that cross one of its mesh holes (a point of the rip's line within the hole's radius of its
    /// centre; the rips are drawn after the holes, so nothing keeps them off): (crossing, rips).</summary>
    static (int crossing, int rips) DmRipsThroughHoles(DrapeQuickTear q)
    {
        if (q == null) return (0, 0);
        var holes = q.Ops.Where(o => o.Kind == "hole" && o.Made).ToList();
        var rips = q.Ops.Where(o => o.Kind == "rip" && o.Made).ToList();
        int n = rips.Count(rp => holes.Any(hh => rp.Points.Count > 1 && PolylineDistance(hh.At, rp.Points) < hh.Radius));
        return (n, rips.Count);
    }

    static List<ClothTearOp> DmOps(Host h, string k, ClothGarmentKey key) => DrapeOf(h, k, key)?.Tear?.Operations ?? new List<ClothTearOp>();

    /// <summary>Back to before a click (its entry undone and applied).</summary>
    static void DmUndo(Host h)
    {
        h.Session.Commands.Undo();
        h.Rt.ApplyNow();
        h.Frames(2);
    }

    /// <summary>The garments of QD1 / QD8: BR-Chan's top and bottom, HERO107's top and bottom, the trial jacket and skirt (on BR-Chan).</summary>
    static readonly (string name, bool hero, bool trial, string part, string renderer, bool qd8)[] DmGarments =
    {
        ("BR-Chan's top", false, false, "clothes:top", TopRenderer, true),
        ("BR-Chan's bottom", false, false, "clothes:bottom", BottomRenderer, true),
        ("HERO107's top", true, false, "clothes:top", HeroTopRenderer, true),
        ("HERO107's bottom", true, false, "clothes:bottom", "o_bot_01_cm", true),
        ("the trial jacket", false, true, "clothes:top", null, true),
        ("the trial skirt", false, true, "clothes:bottom", null, true),
    };

    /// <summary>A new host with the garment cloth (TearTarget's terms; the trial outfit put on BR-Chan first); (null, ...) when the outfit is absent.</summary>
    static (Host h, string k, ClothGarmentKey key) DmTarget(bool hero, bool trial, string part, string renderer, bool panel)
    {
        if (!trial) return TearTarget(hero, part, renderer, panel);
        var h = NewHost();
        string k = BrChan(h, physics: false);
        Idle(h, k);
        int put = 0;
        foreach (var (path, guid, id, what) in TrialOutfit)
        {
            string rf = TrialRef(h, k, path, guid, id);
            if (rf == null) { Warn($"development input absent: {what} ({guid}#{id}) is not in the catalogue; it is not worn"); continue; }
            var op = h.Ops.ChangeItem(new[] { k }, "appearance." + path, rf);
            if (op != null && !op.Ok) { Warn($"{what}: {path} {rf}: {op.Code} {op.Message}"); continue; }
            put++;
        }
        h.Rt.ApplyNow();
        h.Frames(3);
        Idle(h, k);
        if (put < 2) return (h, k, default);
        var key = panel ? PanelCloth(h, k, part, renderer) : Use(h, k, part, ClothPartEntry.ModeStill, renderer);
        if (key == null || (!panel && BakeField(h, k) == null)) return (h, k, default);
        return (h, k, key.Value);
    }

    // ------------------------------------------------------------ QD1, QD8, QE4: the levels

    /// <summary>One click of QD1 / QD8 (the garment untorn before it).</summary>
    sealed class DmLevel
    {
        public string Garment;
        public bool Panel, Qd8, Ran;
        public float Amount;
        public DrapeQuickTear Q;
        public string RunError, Top;
        public int Entries;
        public List<ClothTearOp> Ops = new List<ClothTearOp>();
        public double Source, Before, After, Mended, Ms;
        public string MendError;
        public List<ClothSmallHole> Holes = new List<ClothSmallHole>();
        public bool FrayHems;
        // QE4 (heavy, BR-Chan's top)
        public List<string> Tongues = new List<string>();
        public bool FlapsOk;
        public int FlapCount = -1;
        public string Text;
    }

    static List<DmLevel> dmLevels;
    /// <summary>Rips that crossed one of their click's mesh holes over the clicks of QD1 / QD2, and all rips (a print).</summary>
    static int dmRipsCrossing, dmRipsAll;

    static List<DmLevel> DmLevelsRun()
    {
        if (dmLevels != null) return dmLevels;
        dmLevels = new List<DmLevel>();
        // -dmgarments 0,1 runs those garments of DmGarments only (the lead's rule of 5-minute chunks); absent: all
        var selArg = Arg("-dmgarments");
        var sel = selArg == null ? null : new HashSet<int>(selArg.Split(',', '+').Select(x => int.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)));
        if (sel != null) Info("QD1 / QD8 / QE4: the garments " + string.Join(", ", sel.OrderBy(x => x).Select(i => DmGarments[i].name)) + " (-dmgarments)");
        for (int gi = 0; gi < DmGarments.Length; gi++)
            foreach (bool panel in Variants)
            {
                var gm = DmGarments[gi];
                if (sel != null && !sel.Contains(gi)) continue;
                var (h, k, key) = DmTarget(gm.hero, gm.trial, gm.part, gm.renderer, panel);
                try
                {
                    if (Inst(h, k, key) == null)
                    {
                        dmLevels.Add(new DmLevel { Garment = gm.name, Panel = panel, RunError = "no instance (the garment is not worn or not made cloth)" });
                        continue;
                    }
                    double source = DmArea(Inst(h, k, key));
                    foreach (float a in DmAmounts)
                    {
                        var L = new DmLevel { Garment = gm.name + " (" + key.Renderer + ")", Panel = panel, Qd8 = gm.qd8, Amount = a, Source = source, Ran = true };
                        L.Before = DmArea(Inst(h, k, key));
                        int e0 = Entries(h), n0 = DmOps(h, k, key).Count;
                        var run = DmClick(h, k, key, a, DmSeedA, out var r, out L.Ms);
                        L.Q = run?.Session?.Quick;
                        L.RunError = !r.Ok ? r.Code + " " + r.Message : run?.ErrorCode != null ? run.ErrorCode + " " + run.Error : null;
                        L.Entries = Entries(h) - e0;
                        L.Top = Top(h);
                        L.Ops = DmOps(h, k, key).Skip(n0).ToList();
                        L.After = DmArea(Inst(h, k, key));
                        var le = BlockOf(h, k).FindLook(key);
                        L.Holes = le?.Holes.Select(x => x.Clone()).ToList() ?? new List<ClothSmallHole>();
                        L.FrayHems = le != null && ClothValues.Look(le.Values, key.Part, key.Renderer).FrayHems;
                        L.Text = DmText(L.Q);
                        // QE4: the heavy set's flapped hole (its tongues where the relax left them)
                        var fh = L.Q?.Ops.FirstOrDefault(o => o.Kind == "hole" && o.Made && o.Flaps > 0);
                        if (fh != null)
                        {
                            var x = Here(h, k, key);
                            var field = h.Part.CharaState(k)?.Field;
                            bool ok = fh.Flaps >= 3 && fh.Flaps <= 5 && fh.FlapTips.Count == fh.Flaps;
                            for (int j = 0; j < fh.FlapTips.Count; j++)
                            {
                                int tip = fh.FlapTips[j];
                                float outv = tip >= 0 && tip < x.Length ? Vector3.Dot(x[tip] - fh.At, fh.Axis) : float.NaN;
                                float deepest = float.PositiveInfinity;
                                foreach (int pp in fh.FlapTongues[j])
                                    if (pp < x.Length && field != null && field.Sample(x[pp], out float d, out _)) deepest = Math.Min(deepest, d);
                                bool tongueOk = fh.FlapLengths[j] >= fh.MeanEdge && outv >= 0.05f && !(deepest < -0.02f) && fh.FlapTongues[j].Length > 0;
                                ok &= tongueOk;
                                L.Tongues.Add($"tongue {j}: {fh.FlapTongues[j].Length} particles, length {F(fh.FlapLengths[j], 3)} (mean edge {F(fh.MeanEdge, 3)}), tip {tip} out {F(outv, 3)}, deepest in the field {(float.IsInfinity(deepest) ? "-" : F(deepest, 3))}");
                            }
                            L.FlapsOk = ok;
                            L.FlapCount = fh.Flaps;
                        }
                        if (Math.Abs(a - ClothDamage.Heavy) < 1e-4f)
                            Measure($"QW4{Vt(panel)} {L.Garment} at 85 % (print; {Load()}): the look's derivation at most {F(dmDeriveMs, 2)} ms a frame over the click, {dmStreamWrites} channel-6 writes; " +
                                    $"QW7 (print, headless Editor) the click to its entry {F(L.Ms, 0)} ms, its own work {F(L.Q?.Ms ?? 0, 0)} ms");
                        Measure($"QD1{Vt(panel)} {L.Garment} at {F(100 * a, 0)} %: {L.Text}; entries +{L.Entries} «{L.Top}»; operations {L.Ops.Count} (kinds {string.Join(",", L.Ops.Select(o => o.Kind))}, groups {string.Join(",", L.Ops.Select(o => o.Group).Distinct())}, " +
                                $"flags {string.Join(",", L.Ops.Select(o => o.Flags))}); area {F(L.Before, 3)} -> {F(L.After, 3)} of {F(source, 3)} (open {F(100 * (L.Before - L.After) / Math.Max(1e-9, source), 2)} %); small holes held {L.Holes.Count}, frayHems {L.FrayHems}; " +
                                $"the click {F(L.Ms, 0)} ms (QW7 headless at 85 %){(L.RunError != null ? "; run " + L.RunError : "")}");
                        if (L.Tongues.Count > 0) Info($"QE4{Vt(panel)} {L.Garment} at {F(100 * a, 0)} %: {string.Join("; ", L.Tongues)}");
                        var rh = DmRipsThroughHoles(L.Q);
                        dmRipsCrossing += rh.crossing;
                        dmRipsAll += rh.rips;
                        // «Mend the last tear» (7.3's path, the last group), then back to before the click
                        if (L.Ops.Count > 0)
                        {
                            var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, true, ExecuteOptions.From(CommandSource.User));
                            h.Rt.ApplyNow(); h.Frames(2);
                            L.MendError = m.Ok ? null : m.Code + " " + m.Message;
                            L.Mended = DmArea(Inst(h, k, key));
                            if (m.Ok) DmUndo(h);
                        }
                        if (L.Entries > 0) DmUndo(h);
                        dmLevels.Add(L);
                    }
                }
                finally { h.Dispose(); }
            }
        return dmLevels;
    }

    static void LookH_D1_Levels()
    {
        Group("QD1", "each level makes spec 9.1's counts (made or counted skipped) on both targets' tops and bottoms and the trial outfit, one group with the damage flag; the open share per level", () =>
        {
            foreach (var L in DmLevelsRun())
            {
                string vt = Vt(L.Panel);
                if (!L.Ran) { Check($"QD1{vt} {L.Garment}: the garment (present)", false, L.RunError); continue; }
                var q = L.Q;
                string at = $"{L.Garment} at {F(100 * L.Amount, 0)} %";
                if (!Check($"QD1{vt} {at}: the click ran and made one entry «Quick tear» (present: a record)", q != null && L.RunError == null && (L.Entries == 1 && L.Top == "Quick tear" || q.Tears + q.Holes + q.Rips + q.SmallHoles == 0),
                           $"{L.RunError}; entries +{L.Entries} «{L.Top}»")) continue;
                int rips = q.Openings > 0 ? ClothDamage.RipsOf(L.Amount) : 0, tears = ClothDamage.TearsOf(L.Amount) + (q.Openings > 0 ? 0 : ClothDamage.RipsOf(L.Amount));
                int Rows(string kind) => q.Ops.Count(o => o.Kind == kind);
                int Made(string kind) => q.Ops.Count(o => o.Kind == kind && o.Made);
                bool asked = q.TearsWanted == tears && q.HolesWanted == ClothDamage.HolesOf(L.Amount) && q.RipsWanted == rips && q.SmallWanted == ClothDamage.SmallHolesOf(L.Amount);
                bool rows = Rows("tear") == q.TearsWanted && Rows("hole") == q.HolesWanted && Rows("rip") == q.RipsWanted && Rows("small") == q.SmallWanted;
                bool made = Made("tear") == q.Tears && Made("hole") == q.Holes && Made("rip") == q.Rips && Made("small") == q.SmallHoles && Made("removal") == q.Pieces;
                bool skipped = q.Skipped == q.Ops.Count(o => !o.Made);
                Check($"QD1{vt} {at}: spec 9.1's counts asked (tears {tears}, holes {ClothDamage.HolesOf(L.Amount)}, rips {rips}, small holes {ClothDamage.SmallHolesOf(L.Amount)}), each made or counted skipped",
                      asked && rows && made && skipped, $"asked {asked}, rows {rows}, made {made}, skipped {skipped}: {q.TearsWanted}/{q.HolesWanted}/{q.RipsWanted}/{q.SmallWanted}; made {q.Tears}/{q.Holes}/{q.Rips}/{q.SmallHoles}, pieces {q.Pieces}, skipped {q.Skipped}");
                bool group = L.Ops.Count == q.Tears + q.Holes + q.Rips + 2 * q.Pieces && L.Ops.All(o => o.Group == q.Group && o.Group != 0 && (o.Flags & ClothTearOp.FlagDamage) != 0);
                bool holesGroup = L.Holes.Count(x => x.Group == q.Group) == q.SmallHoles;
                // (F1, the lead's ruling R1 of 2026-11-13, a restated term: it was "frayHems from 40 %") a click never turns «Fray the hems» on, at any amount
                Check($"QD1{vt} {at}: the click's operations are one group with the damage flag, its small holes carry the group, frayHems not set by the click", group && holesGroup && !L.FrayHems,
                      $"operations {L.Ops.Count} groups [{string.Join(",", L.Ops.Select(o => o.Group).Distinct())}] of {q.Group}; holes of the group {L.Holes.Count(x => x.Group == q.Group)} of {q.SmallHoles}; frayHems {L.FrayHems}");
                Measure($"QD1{vt} {at}: the open share {F(100 * (L.Before - L.After) / Math.Max(1e-9, L.Source), 2)} % (the click's own reading {F(100.0 * q.Open, 2)} %), pieces {q.Pieces}");
            }
            Measure($"QD1 (a named behaviour, print): rips that crossed their click's mesh hole so far {dmRipsCrossing} of {dmRipsAll}");
        });

        Group("QD8", "torn-away pieces: the open share at 25 / 50 / 70 / 85 / 100 % in spec 9.1's ranges (0; 0.1-2 %; 5-8 %; 15-25 %; 30-40 %) and non-decreasing from 50 % on one seed; none under 70 %; a cut and a kind-5 removal (flag bit 4) each, in the click's group; «Mend the last tear» brings the source's area back", () =>
        {
            var byGarment = new Dictionary<string, List<(float a, double open)>>();
            foreach (var L in DmLevelsRun())
            {
                if (!L.Ran || L.Q == null) continue;
                string vt = Vt(L.Panel);
                var q = L.Q;
                string at = $"{L.Garment} at {F(100 * L.Amount, 0)} %";
                double open = (L.Before - L.After) / Math.Max(1e-9, L.Source);
                string gk = L.Garment + vt;
                if (!byGarment.TryGetValue(gk, out var series)) byGarment[gk] = series = new List<(float, double)>();
                series.Add((L.Amount, open));
                // spec 9.1's range of the level (the lead's reading of QD8, 2026-11-12); "0" is read as |open| under 0.1 % (the lead's ruling after d2a: the
                // tears change the drawn rest area by rounding, so the share comes out a hair below 0)
                double lo = L.Amount < 0.4f ? 0.0 : L.Amount < 0.6f ? 0.001 : L.Amount < 0.8f ? 0.05 : L.Amount < 0.99f ? 0.15 : 0.30;
                double hi = L.Amount < 0.4f ? 0.001 : L.Amount < 0.6f ? 0.02 : L.Amount < 0.8f ? 0.08 : L.Amount < 0.99f ? 0.25 : 0.40;
                string range = L.Amount < 0.4f ? "0 % (|open| under 0.1 %)" : $"{F(100 * lo, 1)}-{F(100 * hi, 0)} %";
                bool inRange = L.Amount < 0.4f ? Math.Abs(open) < 0.001 : open >= lo && open <= hi;
                if (L.Qd8)
                {
                    string got = $"{F(100 * open, 4)} % (pieces {q.Pieces}, their area {F(q.PieceArea, 3)} of {F(L.Source, 3)}, skipped pieces {q.PiecesSkipped})";
                    // (the lead's ruling after b0b6ead0) a named finding of the row of record prints as WARN while its share stays within 0.5 points of the
                    // recorded one; any other case out of range, or a named one that moved, still fails
                    var nf = DmNamedShare(L.Garment, L.Panel, L.Amount);
                    if (!inRange && nf.words != null && Math.Abs(100 * open - nf.share) <= DmNamedDrift)
                        Warn($"QD8{vt} {at}: the open share in {range}: {nf.words} (recorded {F(nf.share, 4)} %)  {got}");
                    else Check($"QD8{vt} {at}: the open share in {range}", inRange, got);
                }
                else Measure($"QD8{vt} {at} (reported, not one of QD8's garments): the open share {F(100 * open, 2)} % against {range}");
                if (L.Amount < ClothDamage.PiecesFrom)
                    Check($"QD8{vt} {at}: no piece under 70 %", q.Pieces == 0 && !L.Ops.Any(o => o.Kind == ClothTearOp.KindRemove), $"pieces {q.Pieces}");
                else
                {
                    var removals = Enumerable.Range(0, L.Ops.Count).Where(i => L.Ops[i].Kind == ClothTearOp.KindRemove).ToList();
                    bool form = removals.All(i => i > 0 && L.Ops[i - 1].Kind == ClothTearOp.KindBrush && (L.Ops[i].Flags & ClothTearOp.FlagPiece) != 0 && L.Ops[i].Group == q.Group && L.Ops[i - 1].Group == q.Group);
                    if (q.Pieces == 0)
                        Measure($"QD8{vt} {at}: NO PIECE could be placed on this garment (a named finding): " + string.Join(" / ", q.Ops.Where(o => o.Kind == "piece").Select(o => string.Join(", ", o.Redrawn.Take(6)))));
                    Check($"QD8{vt} {at}: each piece is a cut and a kind-5 removal with flag bit 4 in the click's group (present: pieces >= 1)", q.Pieces >= 1 && removals.Count == q.Pieces && form,
                          $"pieces {q.Pieces}, removals {removals.Count}, form {form}");
                    Check($"QD8{vt} {at}: «Mend the last tear» brings the source's area back (present: the click opened some)", L.MendError == null && open > 0 && Math.Abs(L.Mended - L.Before) <= 1e-6 * Math.Max(1.0, L.Before),
                          $"area {F(L.Before, 4)} -> {F(L.After, 4)} -> mended {F(L.Mended, 4)}{(L.MendError != null ? "; " + L.MendError : "")}");
                }
            }
            foreach (var kv in byGarment)
            {
                var up = kv.Value.Where(x => x.a >= ClothDamage.Medium - 1e-4f).OrderBy(x => x.a).ToList();
                bool mono = Enumerable.Range(1, Math.Max(0, up.Count - 1)).All(i => up[i].open >= up[i - 1].open);
                bool judged = DmGarments.Any(gm => gm.qd8 && kv.Key.StartsWith(gm.name, StringComparison.Ordinal));
                string text = string.Join(" -> ", up.Select(x => $"{F(100 * x.a, 0)} %: {F(100 * x.open, 2)} %"));
                // (the lead's ruling) the named fall of BR-Chan's bottom in the panel variant (85 % 19.89 -> 100 % 16.17) prints as WARN while both shares stay
                // within 0.5 points of the recorded ones
                double s85 = 100 * (up.FirstOrDefault(x => Math.Abs(x.a - ClothDamage.Heavy) < 1e-4f).open), s100 = 100 * (up.FirstOrDefault(x => x.a > 0.99f).open);
                bool namedFall = kv.Key.StartsWith("BR-Chan's bottom", StringComparison.Ordinal) && kv.Key.Contains("[panel") && !mono && up.Count >= 4 &&
                                 Math.Abs(s85 - 19.8860) <= DmNamedDrift && Math.Abs(s100 - 16.1741) <= DmNamedDrift;
                if (judged && namedFall)
                    Warn($"QD8 {kv.Key}: the open share does not fall from 50 % upward on one seed: named finding: 100 % under 85 % (recorded 19.89 -> 16.17 %; the stage ended by 8 skips)  {text}");
                else if (judged) Check($"QD8 {kv.Key}: the open share does not fall from 50 % upward on one seed (present: {up.Count} levels)", up.Count >= 4 && mono, text);
                else Measure($"QD8 {kv.Key} (reported): {text}");
            }
        });

        Group("QE4", "(headless part) a heavy set's flapped hole on a garment that has a place for one - BR-Chan's top in the plain variant and the trial skirt in both (the lead's ruling): 3-5 tongues (k by radius) each at least one mean edge long, tips at least 0.05 out after the relax, none deeper than 0.02 in the body field", () =>
        {
            var levels = DmLevelsRun();
            if (!levels.Any(L => L.Garment.StartsWith("the trial skirt", StringComparison.Ordinal)))
                Info("QE4: the trial skirt is not among this run's garments (-dmgarments); its two lines are not read here");
            foreach (var L in levels)
            {
                bool brTop = L.Garment.StartsWith("BR-Chan's top", StringComparison.Ordinal), skirt = L.Garment.StartsWith("the trial skirt", StringComparison.Ordinal);
                if (skirt && !L.Ran) { Warn($"development input absent: the trial skirt{Vt(L.Panel)} ({L.RunError}); QE4 not read there"); continue; }
                if (!L.Ran || L.Q == null || Math.Abs(L.Amount - ClothDamage.Heavy) > 1e-4f || !(brTop || skirt)) continue;
                if (brTop && L.Panel)
                {
                    // the panel variant misses a place by a millimetre: its named line printed, not judged for flaps
                    var f0 = L.Q.Ops.FirstOrDefault(o => o.Kind == "hole");
                    Info($"QE4{Vt(L.Panel)} {L.Garment} (not judged, the lead's ruling): {(L.Q.NoFlapPlace ? L.Q.NoFlapText : "a place for a hole with flaps")}; the first hole " +
                         (f0 == null ? "-" : $"{(f0.Made ? "made" : "SKIPPED")} r {F(f0.Radius, 3)} (drawn {F(f0.RadiusDrawn, 3)}) flaps {f0.Flaps}" + (f0.Redrawn.Count > 0 ? " [" + string.Join(" / ", f0.Redrawn) + "]" : "")));
                    continue;
                }
                // the lead's ruling: "a heavy set always has a flapped hole" reads "... on a garment that has a place for one"; the fixture's place shown by the tally
                var first = L.Q.Ops.FirstOrDefault(o => o.Kind == "hole");
                string tally = first == null ? "no hole row" : $"the first hole {(first.Made ? "made" : "SKIPPED")} r {F(first.Radius, 3)} (drawn {F(first.RadiusDrawn, 3)}) at place {first.Places}" +
                                                               (first.Redrawn.Count > 0 ? " [" + string.Join(" / ", first.Redrawn) + "]" : "");
                Check($"QE4{Vt(L.Panel)} {L.Garment}: the heavy set's flapped hole on a garment with a place for one: its tongues as designed after the relax (present: tongues >= 3; the place by the first hole's tally)",
                      L.FlapCount >= 3 && L.FlapsOk && !L.Q.NoFlapPlace,
                      (L.FlapCount < 0 ? "no flapped hole" : $"k {L.FlapCount}: " + string.Join("; ", L.Tongues)) + "; " + tally + (L.Q.NoFlapPlace ? "; " + L.Q.NoFlapText : ""));
            }
        });
    }

    // ------------------------------------------------------------ QD2, QE2: places and the weave

    sealed class DmPlaces
    {
        public bool Panel;
        public int Seeds, Openings;
        public double AreaShare;   // shoulder, chest, hips, thigh
        public string AreaText;
        public List<DrapeQuickOp> Rows = new List<DrapeQuickOp>();
        public string Error;
    }

    static List<DmPlaces> dmPlaces;
    static readonly HashSet<string> DmFavoured = new HashSet<string> { "shoulder", "chest", "hips", "thigh" };

    /// <summary>The area share of the regions per spec 9.3's rule (a particle triangle's dominant bone group by its corners' source weights), where it is now.</summary>
    static Dictionary<string, double> DmRegionAreas(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        var g = inst.Sim.Graph;
        var x = Here(h, k, key);
        var sa = inst.SourceArrays;
        var bones = inst.Bones;
        int n = sa.VertexCount, R = ClothDamage.Regions.Length;
        var rw = new double[n * R];
        if (sa.BonesPerVertex != null)
        {
            int at = 0;
            for (int v = 0; v < n; v++)
                for (int j = 0; j < sa.BonesPerVertex[v]; j++, at++)
                {
                    int bi = sa.BoneIndices[at];
                    rw[v * R + (bi >= 0 && bi < bones.Length && bones[bi] ? ClothDamage.RegionOf(bones[bi].name) : ClothDamage.Other)] += sa.BoneWeights[at];
                }
        }
        int Src(int p) { int v = g.ParticleVertex[p]; return inst.Torn != null && v >= n ? inst.Torn.RootOf(v) : v; }
        var area = new Dictionary<string, double>();
        foreach (var r in ClothDamage.Regions) area[r] = 0;
        for (int t = 0; t < g.Triangles.Length; t++)
        {
            int3 c = g.Triangles[t];
            int a = Src(c.x), b = Src(c.y), d = Src(c.z);
            int best = ClothDamage.Other;
            double bw = -1;
            for (int r = 0; r < R; r++)
            {
                double s = rw[a * R + r] + rw[b * R + r] + rw[d * R + r];
                if (s > bw) { bw = s; best = r; }
            }
            area[ClothDamage.Regions[best]] += 0.5 * Vector3.Cross(x[c.y] - x[c.x], x[c.z] - x[c.x]).magnitude;
        }
        return area;
    }

    static List<DmPlaces> DmPlacesRun()
    {
        if (dmPlaces != null) return dmPlaces;
        dmPlaces = new List<DmPlaces>();
        foreach (bool panel in Variants)
        {
            var P = new DmPlaces { Panel = panel, Seeds = panel ? 20 : 50 };
            dmPlaces.Add(P);
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
            try
            {
                if (Inst(h, k, key) == null) { P.Error = "no instance"; continue; }
                var areas = DmRegionAreas(h, k, key);
                double total = areas.Values.Sum();
                P.AreaShare = areas.Where(kv => DmFavoured.Contains(kv.Key)).Sum(kv => kv.Value) / Math.Max(1e-9, total);
                P.AreaText = string.Join(", ", areas.Where(kv => kv.Value > 0).Select(kv => kv.Key + " " + F(100 * kv.Value / total, 1) + " %"));
                for (int s = 0; s < P.Seeds; s++)
                {
                    var run = DmClick(h, k, key, ClothDamage.Medium, unchecked(DmSeedB + (uint)(1000 * s)), out var r, out _);
                    var q = run?.Session?.Quick;
                    if (q == null) continue;
                    P.Openings = Math.Max(P.Openings, q.Openings);
                    P.Rows.AddRange(q.Ops.Where(o => o.Made));
                    var rh = DmRipsThroughHoles(q);
                    dmRipsCrossing += rh.crossing;
                    dmRipsAll += rh.rips;
                    if (s < 3 || q.Skipped > 0) Info($"QD2{Vt(panel)} seed {s}: {DmText(q)}");
                    if (run.Session.Committed) DmUndo(h);
                }
            }
            finally { h.Dispose(); }
        }
        return dmPlaces;
    }

    /// <summary>The angle in degrees between two lines (directions without sign).</summary>
    static float DmLineAngle(Vector3 a, Vector3 b)
    {
        if (a.sqrMagnitude < 1e-12f || b.sqrMagnitude < 1e-12f) return 180f;
        return Mathf.Rad2Deg * Mathf.Acos(Mathf.Clamp(Mathf.Abs(Vector3.Dot(a.normalized, b.normalized)), 0f, 1f));
    }

    static void LookH_D2_Places()
    {
        Group("QD2", "places: rips start within 0.02 of a named opening's ring; over the seeds the tear and hole starts on shoulder, chest, hips and thigh exceed their area share", () =>
        {
            foreach (var P in DmPlacesRun())
            {
                string vt = Vt(P.Panel);
                if (!Check($"QD2{vt}: BR-Chan's top clicked {P.Seeds} times at 50 % (present: openings >= 1)", P.Error == null && P.Openings >= 1 && P.Rows.Count > 0, P.Error ?? $"openings {P.Openings}, rows made {P.Rows.Count}")) continue;
                var rips = P.Rows.Where(o => o.Kind == "rip").ToList();
                Check($"QD2{vt}: every rip starts within 0.02 of its opening's ring (present: rips)", rips.Count > 0 && rips.All(o => o.StartRing <= 0.02f),
                      $"{rips.Count} rips, the farthest {F(rips.Count > 0 ? rips.Max(o => o.StartRing) : float.NaN, 4)}; openings {string.Join(",", rips.Select(o => o.Opening).Distinct())}");
                Check($"QD2{vt}: every placed rip's cut splits the outer surface along at least half its length (present: rips)", rips.Count > 0 && rips.All(o => o.OuterShare >= 0.5f),
                      $"the least outer share {F(rips.Count > 0 ? rips.Min(o => o.OuterShare) : float.NaN, 3)} over {rips.Count} rips");
                var starts = P.Rows.Where(o => o.Kind == "tear" || o.Kind == "hole").ToList();
                double share = starts.Count == 0 ? 0 : starts.Count(o => o.Region != null && DmFavoured.Contains(o.Region)) / (double)starts.Count;
                Measure($"QD2{vt}: starts by region {string.Join(", ", starts.GroupBy(o => o.Region ?? "-").OrderByDescending(gr => gr.Count()).Select(gr => gr.Key + " " + gr.Count()))}; the area {P.AreaText}");
                Check($"QD2{vt}: the share of tear and hole starts on shoulder, chest, hips and thigh is above their area share", starts.Count >= P.Seeds && share > P.AreaShare,
                      $"{F(100 * share, 1)} % of {starts.Count} starts against {F(100 * P.AreaShare, 1)} % of the area");
            }
        });

        Group("QD2R", "(print) rips that crossed their click's mesh hole over the clicks of QD1 and QD2 (a named behaviour: the rips are drawn after the holes)", () =>
        {
            DmPlacesRun();
            Measure($"QD2R: rips that crossed one of their click's mesh holes {dmRipsCrossing} of {dmRipsAll} (the clicks run so far in this process)");
        });

        Group("QE2", "along the weave: every weave tear's first segment within 12 degrees of P_u or P_v of its start triangle; a seam tear's within 20 degrees of its seam's first edge (the product's seam rule; the lead's ruling after R3b's bisect) (the runs of QD2)", () =>
        {
            foreach (var P in DmPlacesRun())
            {
                string vt = Vt(P.Panel);
                var tears = P.Rows.Where(o => o.Kind == "tear").ToList();
                var bad = new List<string>();
                int seams = 0;
                var seamOver = new List<string>();
                foreach (var o in tears)
                {
                    float ang = o.AlongSeam ? DmLineAngle(o.FirstDir, o.Seam) : Math.Min(DmLineAngle(o.FirstDir, o.Pu), DmLineAngle(o.FirstDir, o.Pv));
                    float bar = o.AlongSeam ? DmSeamTurnDeg : 12f;
                    if (o.AlongSeam)
                    {
                        seams++;
                        if (ang > 12f) seamOver.Add($"seed {o.Seed:x8} {F(ang, 1)} deg");
                    }
                    if (!(ang <= bar)) bad.Add($"seed {o.Seed:x8}{(o.AlongSeam ? " (seam)" : "")} {F(ang, 1)} deg");
                }
                Check($"QE2{vt}: every weave tear's first segment within 12 degrees of the weave, every seam tear's within {F(DmSeamTurnDeg, 0)} degrees of its seam's first edge (present: tears >= 20 over 10 seeds)", tears.Count >= 20 && bad.Count == 0,
                      $"{tears.Count} tears ({seams} along a seam; seam tears over 12 degrees: {(seamOver.Count == 0 ? "none" : string.Join(", ", seamOver))}), outside: {(bad.Count == 0 ? "none" : string.Join(", ", bad.Take(10)))}");
            }
        });
    }

    // ------------------------------------------------------------ QD4, QD5, QR2: the entry, the group, the seed

    static string DmHolesText(ClothLookEntry e) => e == null ? "-" : string.Join(";", e.Holes.Select(x => $"{x.At.X:R},{x.At.Y:R},{x.At.Z:R},{x.R:R},{x.Seed},{x.From},{x.Group}"));
    static string DmValuesText(ClothLookEntry e) => e?.Values == null ? "-" : e.Values.ToString();

    static void LookH_D3_Entry()
    {
        Group("QD4", "one click = one entry and one group (its small holes carry it); «Mend the last tear» takes the whole click back; undo gives the state before bit for bit", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    // a first click (the 73f-shaped one: the button at the garment's default damage), then the second whose group is mended
                    QuickRun(h, k, key, DmSeedA, out _);
                    string drape1 = DrapeName(h, k, key), holes1 = DmHolesText(BlockOf(h, k).FindLook(key)), values1 = DmValuesText(BlockOf(h, k).FindLook(key));
                    ulong copy1 = MeshHash(Inst(h, k, key).Copy);
                    int n1 = DmOps(h, k, key).Count, e1 = Entries(h);
                    var run = QuickRun(h, k, key, DmSeedB, out var r);
                    var q = run?.Session?.Quick;
                    var ops = DmOps(h, k, key);
                    var mine = ops.Skip(n1).ToList();
                    var le = BlockOf(h, k).FindLook(key);
                    int holesG = le?.Holes.Count(x => x.Group == (q?.Group ?? 0)) ?? 0;
                    Measure($"QD4{vt}: the second click {DmText(q)}; operations {n1} -> {ops.Count}");
                    Check($"QD4{vt}: one entry «Quick tear» and one group for the click (present: set operations >= 3, small holes)",
                          q != null && Entries(h) == e1 + 1 && Top(h) == "Quick tear" && mine.Count >= 3 && mine.All(o => o.Group == q.Group) && q.Group != 0 && ops.Take(n1).All(o => o.Group != q.Group) && holesG == q.SmallHoles && q.SmallHoles > 0,
                          $"entries +{Entries(h) - e1} «{Top(h)}», operations {mine.Count} in groups [{string.Join(",", mine.Select(o => o.Group).Distinct())}] (the click's {q?.Group}), holes of the group {holesG} of {q?.SmallHoles}");
                    string drape2 = DrapeName(h, k, key), holes2 = DmHolesText(BlockOf(h, k).FindLook(key));
                    var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, true, ExecuteOptions.From(CommandSource.User));
                    h.Rt.ApplyNow(); h.Frames(2);
                    var left = DmOps(h, k, key);
                    int holesLeft = BlockOf(h, k).FindLook(key)?.Holes.Count(x => x.Group == q?.Group) ?? 0;
                    Check($"QD4{vt}: «Mend the last tear» removes the whole click and its small holes (one entry «Mend tears»)",
                          m.Ok && left.Count == n1 && holesLeft == 0 && Top(h) == "Mend tears", $"{ops.Count} -> {left.Count} operations (the first click's {n1}); the click's holes left {holesLeft}{(m.Ok ? "" : "; " + m.Code + " " + m.Message)}");
                    DmUndo(h);
                    bool redo = DrapeName(h, k, key) == drape2 && DmHolesText(BlockOf(h, k).FindLook(key)) == holes2;
                    DmUndo(h);
                    bool back = DrapeName(h, k, key) == drape1 && DmHolesText(BlockOf(h, k).FindLook(key)) == holes1 && DmValuesText(BlockOf(h, k).FindLook(key)) == values1 && MeshHash(Inst(h, k, key).Copy) == copy1;
                    Check($"QD4{vt}: undo of the mend gives the click back, undo of the click the state before it bit for bit (drape, holes, values, the copy)", redo && back, $"the mend undone {redo}, the click undone {back}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QD10", "(the lead's ruling) a piece across joined islands - BR-Chan's bottom at 85 %: «Mend the last tear» restores the source on every layer, undo bit for bit, and saved and loaded the same mesh SHA and log SHA", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    string drape0 = DrapeName(h, k, key);
                    ulong copy0 = MeshHash(Inst(h, k, key).Copy);
                    double area0 = DmArea(Inst(h, k, key));
                    var run = DmClick(h, k, key, ClothDamage.Heavy, DmSeedA, out _, out _);
                    var q = run?.Session?.Quick;
                    var joined = q?.Ops.Where(o => o.Kind == "piece" && o.Made && o.Islands != null && o.Islands.Contains("+")).ToList() ?? new List<DrapeQuickOp>();
                    string byIsland = DmRemovedByIsland(Inst(h, k, key));
                    Measure($"QD10{vt}: {DmText(q)}; removed source triangles by island {byIsland}");
                    // «Mend the last tear»: the click's group goes, every layer's source triangles come back
                    var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, true, ExecuteOptions.From(CommandSource.User));
                    h.Rt.ApplyNow(); h.Frames(2);
                    string afterMend = DmRemovedByIsland(Inst(h, k, key));
                    double area2 = DmArea(Inst(h, k, key));
                    Check($"QD10{vt}: «Mend the last tear» on a joined-island piece restores the source on every layer (present: a piece across joined islands)",
                          joined.Count > 0 && m.Ok && afterMend == "none" && Math.Abs(area2 - area0) < 1e-6 * Math.Max(1.0, area0),
                          $"joined pieces {joined.Count} ({string.Join(", ", joined.Select(o => o.Islands))}); removed by island after the click {byIsland}, after the mend {afterMend}; area {F(area0, 4)} -> {F(area2, 4)}");
                    DmUndo(h);
                    DmUndo(h);
                    Check($"QD10{vt}: undo of the mend and of the click gives the state before bit for bit (drape, the copy)", DrapeName(h, k, key) == drape0 && MeshHash(Inst(h, k, key).Copy) == copy0,
                          $"drape {DrapeName(h, k, key) == drape0}, copy {MeshHash(Inst(h, k, key).Copy):x16} / {copy0:x16}");
                    // the same click again, saved and loaded: a 73f player's replay of the log gives the same mesh
                    var run2 = DmClick(h, k, key, ClothDamage.Heavy, DmSeedA, out _, out _);
                    var d0 = DrapeOf(h, k, key);
                    string sha0 = LogSha(d0);
                    var inst = Inst(h, k, key);
                    ulong copy1 = MeshHash(inst.Copy);
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "tearlook_qd10", overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "save")["path"];
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Rt.ApplyNow(); h.Frames(3);
                    var inst2 = h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Key.Equals(key));
                    var d1 = inst2 != null ? DrapeOf(h, k, key) : null;
                    bool digest = d1?.Tear != null && inst2.Torn != null && inst2.Torn.ComputeDigest().SequenceEqual(d0.Tear.Digest);
                    Check($"QD10{vt}: BR-Chan's bottom at 85 % saved and loaded: the same log SHA and mesh SHA (and digest; present: a piece)",
                          (run2?.Session?.Quick?.Pieces ?? 0) > 0 && inst2 != null && LogSha(d1) == sha0 && MeshHash(inst2.Copy) == copy1 && digest,
                          $"log {sha0} / {LogSha(d1)}, mesh {copy1:x16} / {(inst2 != null ? MeshHash(inst2.Copy) : 0):x16}, digest {digest}, pieces {run2?.Session?.Quick?.Pieces}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QD5", "the same seed and amount give the same log SHA, holes and values; another seed another SHA", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    var shas = new List<string>();
                    var holes = new List<string>();
                    var vals = new List<string>();
                    foreach (uint seed in new[] { DmSeedA, DmSeedA, DmSeedC })
                    {
                        var run = DmClick(h, k, key, ClothDamage.Medium, seed, out _, out _);
                        shas.Add(LogSha(DrapeOf(h, k, key)));
                        holes.Add(DmHolesText(BlockOf(h, k).FindLook(key)));
                        vals.Add(DmValuesText(BlockOf(h, k).FindLook(key)));
                        if (run?.Session?.Committed == true) DmUndo(h);
                    }
                    Measure($"QD5{vt}: logs {string.Join(" / ", shas)}; holes equal {holes[0] == holes[1]}, values equal {vals[0] == vals[1]}");
                    Check($"QD5{vt}: the same seed and amount twice: the same log SHA, holes and values (present: a log)", shas[0] != "-" && shas[0] == shas[1] && holes[0] == holes[1] && vals[0] == vals[1] && holes[0] != "-", $"{shas[0]} / {shas[1]}");
                    Check($"QD5{vt}: another seed gives another log SHA", shas[2] != "-" && shas[2] != shas[0], $"{shas[2]} vs {shas[0]}");
                    // the one-second rule's spread (the lead's ruling): the same seed placed at once (ClothDamage.SpreadOff) gives the same set
                    string onceSha, onceHoles;
                    try
                    {
                        ClothDamage.SpreadOff = true;
                        var run1 = DmClick(h, k, key, ClothDamage.Medium, DmSeedA, out _, out _);
                        onceSha = LogSha(DrapeOf(h, k, key));
                        onceHoles = DmHolesText(BlockOf(h, k).FindLook(key));
                        if (run1?.Session?.Committed == true) DmUndo(h);
                    }
                    finally { ClothDamage.SpreadOff = false; }
                    Check($"QD5{vt}: the click spread over frames gives the set placed at once (the log SHA and the holes)", onceSha == shas[0] && onceHoles == holes[0] && shas[0] != "-",
                          $"spread {shas[0]}, at once {onceSha}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QW7", "(print; the one-second rule) the click with the panel's frame budget at 50 % and 85 % on BR-Chan's top and bottom: the op's call to the session's begin by part, the session's begin to the first cut, the click to its entry, the frames, the rows' times; the CPU", () =>
        {
            // -only QW7 alone in a fresh process: its first click is the process's first damage click (cold)
            bool firstClick = dmClicks == 0;
            foreach (var (part, renderer) in new[] { ("clothes:top", TopRenderer), ("clothes:bottom", BottomRenderer) })
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, k, key) = TearTarget(false, part, renderer, panel);
                    try
                    {
                        if (Inst(h, k, key) == null) continue;
                        foreach (float a in new[] { ClothDamage.Medium, ClothDamage.Heavy })
                            foreach (bool once in new[] { false, true })
                            {
                                // the spread click, then the same click placed at once (the committed set's form) for the comparison
                                string form = once ? "placed at once" : "spread";
                                string load = Load();
                                DrapeRun run;
                                double ms;
                                try
                                {
                                    ClothDamage.SpreadOff = once;
                                    run = DmClick(h, k, key, a, DmSeedA, out _, out ms, action: true);
                                }
                                finally { ClothDamage.SpreadOff = false; }
                                var q = run?.Session?.Quick;
                                Measure($"QW7{vt} {renderer} at {F(100 * a, 0)} %, {form} ({load}){(firstClick ? " THE PROCESS'S FIRST CLICK" : "")}: the session's begin to the first cut {F(q?.FirstOpMs ?? 0, 0)} ms, the click to its entry {F(ms, 0)} ms, " +
                                        $"the click's work {F(q?.Ms ?? 0, 0)} ms in {q?.Frames} frames, relax {run?.Session?.RelaxSteps} steps; the way: {DmWay(q)}; {DmText(q)}");
                                firstClick = false;
                                Check($"QW7{vt} {renderer} at {F(100 * a, 0)} %, {form}: the click ran (print only)", run != null && run.Done && run.ErrorCode == null, run?.ErrorCode ?? "");
                                if (run?.Session?.Committed == true) DmUndo(h);
                            }
                    }
                    finally { h.Dispose(); }
                }
        });

        Group("QD9", "(print; the lead's request after Rc's QV2) the masked outfit's bottom: cloth.cut hole radius 0.5 over the member's region, then cloth.damage 0.85 seed 7302 - the click's rows, its mesh holes' tallies and its flapped operations", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                try
                {
                    if (keys == null) continue;
                    var key = keys[0];
                    var (hole, at, dist) = HoleOverRegion(h, br, MaskedBottom, key, 0.5f);
                    h.Frames(WalkFrames);
                    var dmg = Wait(h, h.Ops.UndressDamage(br, MaskedBottom, key.Renderer, 0.85f, 7302u, false, ExecuteOptions.From(CommandSource.User)), "cloth.damage 0.85");
                    var q = dmg.Session?.Quick;
                    var log = DrapeOf(h, br, key)?.Tear;
                    int flapped = log?.Operations.Count(o => (o.Flags & ClothTearOp.FlagFlaps) != 0) ?? 0;
                    Measure($"QD9{vt} {key.Renderer}: the hole {hole.ErrorCode ?? "ok"} (removed {hole.Session?.Removed}, {F(dist, 3)} from the region's centre); the heavy set {dmg.ErrorCode ?? "ok"}: " +
                            $"operations {log?.Operations.Count ?? 0}, flapped {flapped}; {DmText(q)}");
                    Check($"QD9{vt}: the click ran (print only)", dmg.ErrorCode == null && q != null, $"{dmg.ErrorCode} {dmg.Error}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QW8", "(print; the pace, the lead's questions after U's play rows and the pace set) U's two play clicks replayed headless with the panel's budget on BR-Chan's top and the trial jacket in both variants, spread and placed at once: the frames by kind (a cut, the budget), the longest frame and the frames over 35 ms, the rows' ms and frames, the frames to the entry", () =>
        {
            var cases = new[]
            {
                ("BR-Chan's top", false, "clothes:top", TopRenderer, new[] { (ClothDamage.Medium, 2741229374u), (ClothDamage.Heavy, 1242917248u) }),
                ("the trial jacket", true, "clothes:top", (string)null, new[] { (ClothDamage.Heavy, 1242917248u) }),
            };
            foreach (var (name, trial, part, renderer, clicks) in cases)
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, k, key) = DmTarget(false, trial, part, renderer, panel);
                    try
                    {
                        if (Inst(h, k, key) == null)
                        {
                            if (trial) Warn($"development input absent: {name}{vt}; QW8 not read there");
                            continue;
                        }
                        foreach (var (a, seed) in clicks)
                            foreach (bool once in new[] { false, true })
                            {
                                DrapeRun run;
                                double ms;
                                int frames0 = dmFrames;
                                try
                                {
                                    ClothDamage.SpreadOff = once;
                                    run = DmClick(h, k, key, a, seed, out _, out ms, action: true);
                                }
                                finally { ClothDamage.SpreadOff = false; }
                                var q = run?.Session?.Quick;
                                Measure($"QW8{vt} {name} at {F(100 * a, 0)} % seed {seed}, {(once ? "placed at once" : "spread")} ({Load()}): the click to its entry {F(ms, 0)} ms in {dmFrames - frames0} frames; " +
                                        $"the click's work {F(q?.Ms ?? 0, 0)} ms in {q?.Frames} frames ({q?.CutFrames} ended at a cut, {q?.BudgetFrames} at the budget of {F(q?.BudgetMs ?? 0, 0)} ms), the longest {F(q?.MaxFrameMs ?? 0, 1)} ms, " +
                                        $"{q?.FramesOver35} over 35 ms; the start {F(q?.StartMs ?? 0, 0)} ms; relax {run?.Session?.RelaxSteps} steps; {DmText(q)}");
                                Check($"QW8{vt} {name} at {F(100 * a, 0)} %, {(once ? "placed at once" : "spread")}: the click ran (print only)", run != null && run.Done && run.ErrorCode == null, run?.ErrorCode ?? "");
                                if (run?.Session?.Committed == true) DmUndo(h);
                            }
                    }
                    finally { h.Dispose(); }
                }
        });

        Group("QD11", "(print; the lead's (d) tally) every row's place index at success (<= 32, <= 128, <= 256, <= 512) and the rows that fail every place, by kind, over the garments x both variants x 50 / 85 / 100 % x the seeds (-dmgarments, -dmseeds a-b; placed at once)", () =>
        {
            var selArg = Arg("-dmgarments");
            var sel = selArg == null ? null : new HashSet<int>(selArg.Split(',', '+').Select(x => int.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)));
            var seedArg = Arg("-dmseeds") ?? "0-19";
            var sr = seedArg.Split('-');
            int s0 = int.Parse(sr[0], System.Globalization.CultureInfo.InvariantCulture), s1 = int.Parse(sr[sr.Length - 1], System.Globalization.CultureInfo.InvariantCulture);
            string[] kinds = { "tear", "hole", "rip", "piece" };
            int[] edges = { 32, 128, 256, 512 };
            var all = kinds.ToDictionary(x => x, x => new int[edges.Length + 1]);
            string Hist(Dictionary<string, int[]> hh) => string.Join("; ", kinds.Select(kd => $"{kd} <=32 {hh[kd][0]}, <=128 {hh[kd][1]}, <=256 {hh[kd][2]}, <=512 {hh[kd][3]}, failed {hh[kd][4]}"));
            for (int gi = 0; gi < DmGarments.Length; gi++)
            {
                if (sel != null && !sel.Contains(gi)) continue;
                var gm = DmGarments[gi];
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, k, key) = DmTarget(gm.hero, gm.trial, gm.part, gm.renderer, panel);
                    try
                    {
                        if (Inst(h, k, key) == null) { if (gm.trial) Warn($"development input absent: {gm.name}{vt}; QD11 not read there"); continue; }
                        foreach (float a in new[] { ClothDamage.Medium, ClothDamage.Heavy, 1f })
                        {
                            var hh = kinds.ToDictionary(x => x, x => new int[edges.Length + 1]);
                            var late = new List<string>();
                            var stage = new List<string>();
                            int clicks = 0;
                            for (int si = s0; si <= s1; si++)
                            {
                                uint seed = 0x7A3D1000u + (uint)si;
                                DrapeRun run;
                                try
                                {
                                    ClothDamage.SpreadOff = true;
                                    run = DmClick(h, k, key, a, seed, out _, out _);
                                }
                                finally { ClothDamage.SpreadOff = false; }
                                var q = run?.Session?.Quick;
                                if (q != null)
                                {
                                    clicks++;
                                    if (a >= ClothDamage.PiecesFrom) stage.Add($"{q.Pieces}/{q.PiecesSkipped}/{F(q.PieceStageMs, 0)}/{q.PieceStageEnd}");
                                    foreach (var o in q.Ops)
                                    {
                                        if (!hh.ContainsKey(o.Kind)) continue;
                                        int b = !o.Made ? edges.Length : Array.FindIndex(edges, e => o.Places <= e);
                                        if (b < 0) b = edges.Length - 1;
                                        hh[o.Kind][b]++;
                                        all[o.Kind][b]++;
                                        if (o.Made && o.Places > 128) late.Add($"{o.Kind} at place {o.Places} (seed {seed:x8})");
                                    }
                                }
                                if (run?.Session?.Committed == true) DmUndo(h);
                            }
                            Measure($"QD11{vt} {gm.name} at {F(100 * a, 0)} % over {clicks} seeds ({s0}-{s1}): {Hist(hh)}{(late.Count > 0 ? "; made after place 128: " + string.Join(", ", late) : "")}" +
                                    (stage.Count > 0 ? "; the piece stage per click (made / skipped / ms / ended by): " + string.Join("; ", stage) : ""));
                        }
                    }
                    finally { h.Dispose(); }
                }
            }
            Measure($"QD11 all (this run's garments): {Hist(all)}");
            Check("QD11: the tally ran (print only)", all.Values.Sum(x => x.Sum()) > 0, "");
        });

        Group("QR2", "a heavy set's log SHA from one seed in one process three times (pieces included)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    var shas = new List<string>();
                    int pieces = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        var run = DmClick(h, k, key, ClothDamage.Heavy, DmSeedC, out _, out _);
                        pieces = run?.Session?.Quick?.Pieces ?? 0;
                        shas.Add(LogSha(DrapeOf(h, k, key)) + "|" + DmHolesText(BlockOf(h, k).FindLook(key)).GetHashCode().ToString("x8"));
                        if (run?.Session?.Committed == true) DmUndo(h);
                    }
                    Check($"QR2{vt}: three heavy clicks from one state give one log SHA and the same holes (present: pieces {pieces})", shas.Distinct().Count() == 1 && !shas[0].StartsWith("-", StringComparison.Ordinal), string.Join(" / ", shas));
                }
                finally { h.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ QD6, QD7, QE1, QE5

    /// <summary>(the lead's ruling after R3b's bisect, QN20) QE1's control at or above this ratio: the lip measure follows the clip's crossings in both forms; the
    /// tear is left out of the click's sum.</summary>
    const double DmQe1Zigzag = 1.3;
    /// <summary>QE1's summed line judged (after its trial at 85 % held with 0.01 to spare on each term, the lead's ruling) or printed (QN20).</summary>
    static readonly bool DmQe1SumJudged = false;
    /// <summary>(the lead's ruling after R3b's bisect) QE2's bar for a seam tear: the product's seam rule (the seam's chain followed while it turns under 20 degrees
    /// a node, DrapeSession.SeamTurnCos).</summary>
    const float DmSeamTurnDeg = 20f;

    /// <summary>
    /// QE1's measure of a line operation (in rest space): its clip's edge vertices on its main island (the island of most of them), ordered by their place along the
    /// operation's path (bind space), the polyline through them over the path's span they cover. (lip length, span, ratio).
    /// </summary>
    static (double lip, double span, int n) DmLip(ClothInstance inst, ClothDrape d, int op)
    {
        var log = d.Tear;
        int baseV = d.Vertices;
        for (int i = 0; i < op; i++) baseV += log.Operations[i].Vertices.Count;
        var o = log.Operations[op];
        var path = new List<Vector3>();
        for (int i = 0; i + 2 < o.Path.Length; i += 3) path.Add(new Vector3(o.Path[i], o.Path[i + 1], o.Path[i + 2]));
        if (path.Count < 2 || inst.Torn == null) return (0, 0, 0);
        var g = inst.Sim.Graph;
        var cands = new List<(int v, int island)>();
        for (int j = 0; j < o.Vertices.Count; j++)
        {
            if (o.Vertices[j].IsSplit) continue;
            int v = baseV + j;
            if (v >= g.RenderToParticle.Length) continue;
            cands.Add((v, g.Island[g.RenderToParticle[v]]));
        }
        if (cands.Count < 2) return (0, 0, cands.Count);
        int main = cands.GroupBy(c => c.island).OrderByDescending(gr => gr.Count()).ThenBy(gr => gr.Key).First().Key;
        var pts = new List<(double s, Vector3 p)>();
        foreach (var (v, isl) in cands)
        {
            if (isl != main) continue;
            var p = (Vector3)TP(inst.Torn, v);
            double best = double.PositiveInfinity, sAt = 0, acc = 0;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var a = path[i];
                var ab = path[i + 1] - a;
                float l2 = ab.sqrMagnitude;
                // the place along the line, unclamped past its two ends (the clip reaches a mean edge beyond them)
                float t = l2 > 0 ? Vector3.Dot(p - a, ab) / l2 : 0f;
                t = Mathf.Clamp(t, i == 0 ? float.NegativeInfinity : 0f, i == path.Count - 2 ? float.PositiveInfinity : 1f);
                float dd = Vector3.Distance(p, a + ab * t);
                if (dd < best) { best = dd; sAt = acc + t * Math.Sqrt(l2); }
                acc += Math.Sqrt(l2);
            }
            pts.Add((sAt, p));
        }
        pts.Sort((x, y) => x.s.CompareTo(y.s));
        double lip = 0;
        for (int i = 0; i + 1 < pts.Count; i++) lip += Vector3.Distance(pts[i].p, pts[i + 1].p);
        return (lip, pts[pts.Count - 1].s - pts[0].s, pts.Count);
    }

    static void LookH_D4_Edges()
    {
        Group("QD6", "a garment without an opening gives its rips to the tears (HERO107's shoes plain; BR-Chan's boots' op01 in the panel variant, where HERO107's shoes have two leg openings: the lead's ruling)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                bool hero = !panel;
                string rn = panel ? "cf_shoes_himoboots_op01" : "o_shoes_01_cm";
                var (h, k, key) = TearTarget(hero, "clothes:shoes", rn, panel);
                try
                {
                    if (!Check($"QD6{vt}: {(hero ? "HERO107's shoes" : "BR-Chan's boots' op01")} as cloth (present)", Inst(h, k, key) != null, "no instance")) continue;
                    var run = DmClick(h, k, key, ClothDamage.Medium, DmSeedA, out _, out _);
                    var q = run?.Session?.Quick;
                    Measure($"QD6{vt}: {DmText(q)}");
                    Check($"QD6{vt}: no opening, so no rip asked and the tears asked are spec 9.1's tears + rips (present: the fixture's openings {q?.Openings})",
                          q != null && q.Openings == 0 && q.RipsWanted == 0 && q.Rips == 0 && q.TearsWanted == ClothDamage.TearsOf(ClothDamage.Medium) + ClothDamage.RipsOf(ClothDamage.Medium),
                          $"openings {q?.Openings}, rips asked {q?.RipsWanted}, tears asked {q?.TearsWanted}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QD7", "nothing placed (the top keeping one triangle in four: every point within one mean edge of a boundary): no operation, no entry, the run ends ok", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    var res = h.Rt.Model.File.Res;
                    int T = Inst(h, k, key).SourceTriangleCount;
                    Edit(h, k, b =>
                    {
                        var e = b.Find(key);
                        var def = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(key);
                        var rem = new bool[T];
                        for (int t = 0; t < T; t++) rem[t] = t % 4 != 0;
                        ClothEdits.SetRemoved(def, rem);
                        ClothEdits.StoreDefinition(e, def, res);
                        return null;
                    });
                    h.Frames(2);
                    h.Rt.ApplyNow();
                    int u0 = Entries(h);
                    var run = DmClick(h, k, key, ClothDamage.Medium, DmSeedA, out var r, out _);
                    var q = run?.Session?.Quick;
                    Measure($"QD7{vt}: {DmText(q)}; entries +{Entries(h) - u0}");
                    Check($"QD7{vt}: nothing placed: the run ends ok, nothing committed, no entry, no operation, no small hole (present: rows asked)",
                          r.Ok && run != null && run.ErrorCode == null && run.Session != null && !run.Session.Committed && q != null && q.Ops.Count >= 4 && q.Ops.All(o => !o.Made)
                          && Entries(h) == u0 && Inst(h, k, key).TearOperations == 0 && (BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0) == 0,
                          $"rows {q?.Ops.Count}, made {q?.Ops.Count(o => o.Made)}; committed {run?.Session?.Committed}; entries +{Entries(h) - u0}; operations {Inst(h, k, key).TearOperations}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QE1", "damage paths are ragged (the lead's ruling after R3b's bisect, QN20): at 50 % and 85 % on BR-Chan's top the click's tears summed - lip over span over the tears whose cloth.tear control reads under 1.3 - printed (no judged ratio: QN20); Present: tears >= 3; the per-tear table printed; rips left out", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    foreach (float level in new[] { ClothDamage.Medium, ClothDamage.Heavy })
                    {
                        string at = $"QE1{vt} at {F(100 * level, 0)} %";
                        var tears = new List<(DrapeQuickOp row, double lip, double span, int nv, List<Vector3> pts)>();
                        for (int s = 0; s < 6 && tears.Count < 3; s++)
                        {
                            var run = DmClick(h, k, key, level, unchecked(DmSeedA + (uint)s), out _, out _);
                            var q = run?.Session?.Quick;
                            var d = DrapeOf(h, k, key);
                            var inst = Inst(h, k, key);
                            if (q != null && d?.Tear != null)
                                foreach (var row in q.Ops.Where(o => o.Made && o.Kind == "tear" && o.Op >= 0))
                                {
                                    var (lip, span, nv) = DmLip(inst, d, row.Op);
                                    if (span <= 0) continue;
                                    tears.Add((row, lip, span, nv, row.Points.ToList()));
                                }
                            if (run?.Session?.Committed == true) DmUndo(h);
                        }
                        // the same points through cloth.tear (7.3's command: no ragged term)
                        var ctrl = new List<(double lip, double span, int nv, string err)>();
                        foreach (var tr in tears)
                        {
                            int n0 = DmOps(h, k, key).Count;
                            string err = RunErr(h, h.Ops.UndressTear(k, key.Part, key.Renderer, tr.pts, null, ExecuteOptions.From(CommandSource.User)), "tear");
                            var d = DrapeOf(h, k, key);
                            if (err == null && d?.Tear != null && d.Tear.Operations.Count > n0)
                            {
                                var (lip, span, nv) = DmLip(Inst(h, k, key), d, n0);
                                ctrl.Add((lip, span, nv, null));
                                DmUndo(h);
                            }
                            else ctrl.Add((0, 0, 0, "cloth.tear: " + (err ?? "no operation")));
                        }
                        double rl = 0, rs = 0, cl = 0, cs = 0;
                        int used = 0;
                        var table = new List<string>();
                        for (int i = 0; i < tears.Count; i++)
                        {
                            var tr = tears[i];
                            var c = ctrl[i];
                            double r = tr.lip / tr.span, cr = c.span > 0 ? c.lip / c.span : double.NaN;
                            bool use = c.err == null && c.span > 0 && cr < DmQe1Zigzag;
                            if (use) { rl += tr.lip; rs += tr.span; cl += c.lip; cs += c.span; used++; }
                            float m = tr.row.MeanEdge > 0 ? tr.row.MeanEdge : 1f;
                            table.Add($"row {tr.row.Seed:x8} at place {tr.row.Places}: {F(r, 3)} vs the control's {F(cr, 3)} ({tr.nv} / {c.nv} edge vertices), length {F(tr.row.Length / m, 2)} mean edges, A {F(tr.row.Ragged / m, 3)} m" +
                                      (use ? "" : c.err != null ? " - left out: " + c.err : " - left out: the control reads 1.3 or more (the lip measure follows the clip's crossings)"));
                        }
                        double ragged = rs > 0 ? rl / rs : 0, control = cs > 0 ? cl / cs : 0;
                        string sums = $"the click's tears summed over {used} of {tears.Count}: {F(ragged, 4)} against the control's {F(control, 4)}; the terms' spare {F(ragged - 1.05, 4)} over 1.05, {F(ragged - control - 0.03, 4)} over the control + 0.03";
                        Check($"{at}: tears >= 3 measured (present)", tears.Count >= 3, $"{tears.Count} tears");
                        if (DmQe1SumJudged)
                            Check($"{at}: the click's tears summed (lip over span, the tears whose control reads under 1.3) >= 1.05 and >= the control's sum + 0.03 (present: tears summed)", used > 0 && ragged >= 1.05 && ragged >= control + 0.03, sums);
                        else Measure($"{at} (print; QN20, no judged ratio): {sums}");
                        foreach (var line in table) Info($"{at}: {line}");
                    }
                }
                finally { h.Dispose(); }
            }
        });

        Group("QE5", "the commands' cuts are 73f's: cloth.tear and cloth.cut on OR1's fixture give OR1's drape SHAs (the log's resolved operations)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var user = ExecuteOptions.From(CommandSource.User);
                    string d0 = DrapeName(h, br, key);
                    var stroke = FrontLine(h, br, key, 0.25f, 0.5f, 8, out _);
                    var line = FrontLine(h, br, key, -0.25f, 0.5f, 8, out _);
                    string want = panel ? "res/afe0ffbd1386fc997900d59650cb12a6a08a8eb884426b6c76d637901dfcaaa5.bin" : "res/04c19c271e69bdea6b220a469cb9bd09fe8efc077e07f245fcd7729932fbfa98.bin";
                    string err = RunErr(h, h.Ops.UndressTear(br, key.Part, key.Renderer, stroke, null, user), "tear");
                    string got = DrapeName(h, br, key);
                    Check($"QE5{vt}: cloth.tear gives OR1's drape (present: the drape moved)", err == null && got != d0 && got == want, $"{got} (OR1 {want}){(err != null ? "; " + err : "")}");
                    if (err == null) DmUndo(h);
                    want = panel ? "res/b183889e8c2219dc81909fcfe190e2ce50452a65ef753cd4b0cf67631714de91.bin" : "res/1b62545d42daa2acf3922c07bb2aafd8ac218c4b0eec7588639e80990d57d424.bin";
                    err = RunErr(h, h.Ops.UndressCut(br, key.Part, key.Renderer, "line", line, o: user), "cut");
                    got = DrapeName(h, br, key);
                    Check($"QE5{vt}: cloth.cut gives OR1's drape (present: the drape moved)", err == null && got != d0 && got == want, $"{got} (OR1 {want}){(err != null ? "; " + err : "")}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
