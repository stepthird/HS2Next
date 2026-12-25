// UndressTest: «Quick tear» (73f package Q, the owner's trial of 7.3: a tear look in one click; StudioOps.UndressQuickTear, DrapeQuickTear.cs), headless, on
// BR-Chan's top and bottom in both variants (the plain use at the origin, the panel's «Make cloth» with her root at (0, 10, 0)), each group from a new host:
//   OQ1   one click: one entry «Quick tear»; since 7.3a the damage set at the garment's default «Damage» 50 % (QI9's restatement,
//         the lead's ruling of 2026-11-12): 2 tears and 1 rip (kind brush, 0.55-1.0 units), 1 mesh hole (radius 0.18-0.35), 6 small holes, no piece, frayHems
//         left false (the click never sets it: the lead's ruling R1 of 2026-11-13);
//         every one placed; the operations' seeds S + their row; one group with the damage flag, the small holes in it; every tear and rip passes the walk's
//         terms for an open line (no LATERAL or other no-value stop on its main touched island; no piece of an island over 1 %, read from the instance after the
//         click); the hole keeps off the tears (the rips come after it); the sides apart; undo gives the copy, its vertex count and the drape before bit for bit,
//         redo the torn ones; «Mend the last tear» takes back the click's whole group with its small holes
//   OQ2   the same seed on the same state twice: the same log (SHA-256 of section 5) and drape; another seed: another log; a further click adds its operations
//         (rips + tears + holes + 2 x pieces)
//   OQ3   saved and loaded: the same log, copy and digest
//   OQ4   a garment with nothing to place on (its definition keeps one triangle in four: every point lies within one mean edge of a boundary): no operation,
//         no small hole, no entry, the run ends ok with nothing placed (every row asked counted skipped)
// Every click's rows are printed (per tear or hole: made, places drawn, walked tries, sizes, the walk's numbers, why each try was drawn again).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>The seeds of OQ (fixed, set before the first run).</summary>
    const uint QuickSeedA = 0x51A7E001u, QuickSeedB = 0x0BADC0DEu, QuickSeedC = 0x73F0000Fu;

    /// <summary>A «Quick tear» click through StudioOps (a user's operation, no label: the op's own), run to its end by real time, applied.</summary>
    static DrapeRun QuickRun(Host h, string k, ClothGarmentKey key, uint seed, out OpResult r)
    {
        r = h.Ops.UndressQuickTear(k, key.Part, key.Renderer, seed, false, ExecuteOptions.From(CommandSource.User));
        var run = r.Ok ? r.Value as DrapeRun : null;
        if (run != null) h.Until(() => run.Done, 180);
        h.Rt.ApplyNow();
        h.Frames(2);
        return run;
    }

    /// <summary>SHA-256 of a drape's section 5 as the save writes it (16 hex digits); "-" when untorn.</summary>
    static string LogSha(ClothDrape d)
    {
        if (d?.Tear == null) return "-";
        var m = typeof(ClothBlobs).GetMethod("WriteTearLog", BindingFlags.NonPublic | BindingFlags.Static);
        var bytes = (byte[])m.Invoke(null, new object[] { d.Tear, d.Tear.Vertices });
        using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(bytes).Take(8).Select(b => b.ToString("x2")));
    }

    /// <summary>A click's rows in words.</summary>
    static string QuickText(DrapeQuickTear q)
    {
        if (q == null) return "no record";
        var rows = q.Ops.Select((o, i) => $"#{i} {o.Kind} seed {o.Seed:x8} {(o.Made ? "made" : "SKIPPED")}: places {o.Places}, tries {o.Tries}, " +
                                          (o.Kind == "tear" ? $"length {F(o.Length, 3)}, on the cloth {F(o.OnCloth, 3)}, main island {o.MainIsland}, no-value stops {o.Lateral}" : $"radius {F(o.Radius, 3)}") +
                                          $", at {V(o.At)}, cut off {F(100f * o.CutOff, 2)} % in {o.CutOffParts} part(s)" + (o.Redrawn.Count > 0 ? ", drawn again: " + string.Join(" / ", o.Redrawn) : ""));
        return $"seed {q.Seed:x8}: tears {q.Tears} of {q.TearsWanted}, holes {q.Holes} of {q.HolesWanted}, skipped {q.Skipped} [{string.Join("; ", rows)}]";
    }

    static float PolylineDistance(Vector3 p, List<Vector3> pts)
    {
        float best = float.PositiveInfinity;
        for (int i = 0; i + 1 < pts.Count; i++) best = Math.Min(best, ClothTopology.DistToSegment(p, pts[i], pts[i + 1]));
        return best;
    }

    static void Headless_Q_Quick()
    {
        Group("OQ1", "«Quick tear»: one entry; the damage set at 50 % as designed; the walk's terms; the hole off the tears; undo and redo bit for bit; «Mend the last tear» takes the click", () =>
        {
            foreach (bool panel in Variants)
                foreach (bool top in new[] { true, false })
                {
                    variantTag = " [" + (top ? "top" : "bottom") + (panel ? "; " + VariantText(true) : "") + "]";
                    var (h, k, key) = TearTarget(false, top ? "clothes:top" : "clothes:bottom", top ? TopRenderer : BottomRenderer, panel);
                    try
                    {
                        var inst = Inst(h, k, key);
                        int v0 = inst.Copy.vertexCount, undo0 = h.Session.Commands.UndoList.Count;
                        ulong copy0 = MeshHash(inst.Copy);
                        string drape0 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                        var pre = PreOf(h, k, key);
                        float open = inst.Values.TearOpen;
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        var run = QuickRun(h, k, key, QuickSeedA, out var r);
                        double secs = sw.Elapsed.TotalSeconds;
                        var s = run?.Session;
                        var q = s?.Quick;
                        inst = Inst(h, k, key);
                        var d = DrapeOf(h, k, key);
                        var ops = d?.Tear?.Operations ?? new List<ClothTearOp>();
                        int undo1 = h.Session.Commands.UndoList.Count;
                        string top1 = Top(h);
                        Measure($"OQ1{variantTag}: {QuickText(q)}; splits {s?.Splits}, clipped {s?.Clipped}, removed {s?.Removed}, added {s?.Added}, relax {s?.RelaxSteps}; tearOpen {F(open, 3)}; " +
                                $"log operations {ops.Count} (kinds {string.Join(",", ops.Select(o => o.Kind))}, seeds {string.Join(",", ops.Select(o => o.Seed.ToString("x8")))}); {F(secs, 2)} s; vertices {v0} -> {inst.Copy.vertexCount}");
                        CheckV("OQ1: one entry «Quick tear» (the run ends ok and commits)", r.Ok && run != null && run.ErrorCode == null && s != null && s.Committed && undo1 == undo0 + 1 && top1 == "Quick tear",
                               $"{(r.Ok ? "" : r.Code + " " + r.Message)} run {run?.ErrorCode} {run?.Error}; committed {s?.Committed}; entries +{undo1 - undo0} «{top1}»");
                        // (7.3a, QI9) the damage set at the default 50 %: its mesh rows in the click's order (tears, the hole, the rip) are the log's operations
                        var meshRows = q?.Ops.Where(o => o.Made && (o.Kind == "tear" || o.Kind == "hole" || o.Kind == "rip")).ToList() ?? new List<DrapeQuickOp>();
                        bool kinds = q != null && ops.Count == q.Rips + q.Tears + q.Holes + 2 * q.Pieces && ops.Count == meshRows.Count
                                     && Enumerable.Range(0, ops.Count).All(i => ops[i].Kind == (meshRows[i].Kind == "hole" ? ClothTearOp.KindHole : ClothTearOp.KindBrush));
                        bool seeds = q != null && kinds && Enumerable.Range(0, ops.Count).All(i => ops[i].Seed == meshRows[i].Seed && meshRows[i].Seed == unchecked(q.Seed + (uint)q.Ops.IndexOf(meshRows[i])));
                        bool sizes = q != null && q.Ops.All(o => o.Kind == "tear" || o.Kind == "rip" ? o.Length >= 0.55f && o.Length <= 1.0f : o.Kind == "hole" ? o.Radius >= 0.18f && o.Radius <= 0.35f : o.Radius >= 0.015f && o.Radius <= 0.045f)
                                     && ops.Where(o => o.Kind == ClothTearOp.KindHole).Select(o => o.Radius).SequenceEqual(q.Ops.Where(o => o.Kind == "hole" && o.Made).Select(o => o.Radius));
                        var look1 = BlockOf(h, k).FindLook(key);
                        int holesOfGroup = look1?.Holes.Count(x => q != null && x.Group == q.Group) ?? 0;
                        bool fray = look1 != null && ClothValues.Look(look1.Values, key.Part, key.Renderer).FrayHems;
                        bool group = q != null && q.Group != 0 && ops.All(o => o.Group == q.Group && (o.Flags & ClothTearOp.FlagDamage) != 0 && (o.Flags & ClothTearOp.FlagRagged) != 0);
                        // (F1, the lead's ruling R1 of 2026-11-13, a restated term) the click never turns «Fray the hems» on: frayHems stays false (it was "frayHems" at 50 %)
                        CheckV("OQ1: the damage set at 50 % as designed: 2 tears and 1 rip (kind brush, 0.55-1.0 units), 1 mesh hole (radius 0.18-0.35), 6 small holes (0.015-0.045), no piece, frayHems not set by the click; every one placed; seeds S + row; one group with the damage flag, the small holes in it",
                               q != null && q.Tears == 2 && q.Rips == 1 && q.Holes == 1 && q.SmallHoles == 6 && q.Pieces == 0 && q.Skipped == 0 && kinds && seeds && sizes && group && holesOfGroup == 6 && !fray,
                               $"tears {q?.Tears}, rips {q?.Rips}, holes {q?.Holes}, small holes {q?.SmallHoles} ({holesOfGroup} in the group), pieces {q?.Pieces}, frayHems {fray}, skipped {q?.Skipped}; kinds {kinds}, seeds {seeds}, sizes {sizes}, group {group}");
                        var lines = q?.Ops.Where(o => (o.Kind == "tear" || o.Kind == "rip") && o.Made).ToList() ?? new List<DrapeQuickOp>();
                        var tears = q?.Ops.Where(o => o.Kind == "tear" && o.Made).ToList() ?? new List<DrapeQuickOp>();
                        var islN = new Dictionary<int, int>();
                        foreach (int isl in pre.Island) if (isl >= 0) islN[isl] = islN.TryGetValue(isl, out int c0) ? c0 + 1 : 1;
                        var pieceText = new List<string>();
                        float worstPiece = 0f;
                        foreach (var set in inst.PieceSets)
                        {
                            var per = set.GroupBy(p => SrcIsland(inst, pre, p)).ToList();
                            foreach (var g in per) if (islN.TryGetValue(g.Key, out int nIsl) && nIsl > 0) worstPiece = Math.Max(worstPiece, g.Count() / (float)nIsl);
                            pieceText.Add(set.Length + " particles on " + string.Join(",", per.Select(g => g.Key)));
                        }
                        CheckV("OQ1: every tear and rip passes the walk's terms for an open line: no LATERAL (or other no-value) stop on its main touched island, and no piece of an island over 1 % after the click (present: 3 lines)",
                               lines.Count == 3 && lines.All(o => o.Lateral == 0 && o.MainIsland >= 0) && worstPiece <= 0.01f,
                               $"no-value stops {string.Join(",", lines.Select(o => o.Lateral))}; pieces {inst.PieceSets.Count} ({string.Join("; ", pieceText)}), the largest share of an island {F(100f * worstPiece, 2)} %");
                        var holes = q?.Ops.Where(o => o.Kind == "hole" && o.Made).ToList() ?? new List<DrapeQuickOp>();
                        var gaps = holes.Select(hh => tears.Count == 0 ? float.PositiveInfinity : tears.Min(t => PolylineDistance(hh.At, t.Points)) - hh.Radius).ToList();
                        CheckV("OQ1: the hole keeps off the click's tears (the rip comes after it): its centre at least its radius from every tear's line (present: holes)",
                               holes.Count > 0 && gaps.All(g => g >= 0f), "the clear distance beyond each radius " + string.Join(", ", gaps.Select(g => F(g, 3))));
                        var sides = SidesApart(h, k, key);
                        CheckV("OQ1: the tears stand open: the split pairs >= 0.03 apart at the median", sides.pairs > 0 && sides.median >= 0.03f,
                               $"median {F(sides.median, 4)}, widest {F(sides.max, 4)} over {sides.pairs}");
                        int v1 = inst.Copy.vertexCount;
                        ulong copy1 = MeshHash(inst.Copy);
                        string drape1 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                        h.Session.Commands.Undo();
                        h.Rt.ApplyNow(); h.Frames(2);
                        inst = Inst(h, k, key);
                        bool undone = inst.Copy.vertexCount == v0 && MeshHash(inst.Copy) == copy0 && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drape0 && inst.Torn == null;
                        h.Session.Commands.Redo();
                        h.Rt.ApplyNow(); h.Frames(2);
                        inst = Inst(h, k, key);
                        bool redone = inst.Copy.vertexCount == v1 && MeshHash(inst.Copy) == copy1 && (BlockOf(h, k).Find(key)?.Drape ?? "-") == drape1 && inst.TearOperations == ops.Count;
                        CheckV("OQ1: undo gives the copy, its vertex count and the drape before bit for bit (untorn); redo the torn ones",
                               undone && redone && v1 > v0, $"vertices {v0} -> {v1}, undone {undone}, redone {redone}");
                        int u2 = h.Session.Commands.UndoList.Count;
                        var m = h.Ops.UndressUntear(k, key.Part, key.Renderer, true, ExecuteOptions.From(CommandSource.User));
                        h.Rt.ApplyNow(); h.Frames(2);
                        var dm = DrapeOf(h, k, key);
                        var left = dm?.Tear?.Operations ?? new List<ClothTearOp>();
                        int holesLeft = BlockOf(h, k).FindLook(key)?.Holes.Count(x => q != null && x.Group == q.Group) ?? 0;
                        CheckV("OQ1: «Mend the last tear» takes back the click's whole group with its small holes (one entry «Mend tears»)",
                               m.Ok && left.Count == 0 && holesLeft == 0 && h.Session.Commands.UndoList.Count == u2 + 1 && Top(h) == "Mend tears",
                               $"{ops.Count} -> {left.Count} operations, the click's small holes left {holesLeft}, entries +{h.Session.Commands.UndoList.Count - u2} «{Top(h)}» {(m.Ok ? "" : m.Code + " " + m.Message)}");
                    }
                    finally { h.Dispose(); }
                }
            variantTag = "";
        });

        Group("OQ2", "«Quick tear»'s seed: the same seed on the same state gives the same log; another seed another; a further click adds", () =>
        {
            foreach (bool panel in Variants)
            {
                variantTag = panel ? " [" + VariantText(true) + "]" : "";
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    ulong copy0 = MeshHash(Inst(h, k, key).Copy);
                    var run1 = QuickRun(h, k, key, QuickSeedA, out _);
                    var d1 = DrapeOf(h, k, key);
                    string sha1 = LogSha(d1), drape1 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                    int n1 = d1?.Tear?.Operations.Count ?? 0;
                    h.Session.Commands.Undo();
                    h.Rt.ApplyNow(); h.Frames(2);
                    bool back = MeshHash(Inst(h, k, key).Copy) == copy0;
                    var run2 = QuickRun(h, k, key, QuickSeedA, out _);
                    string sha2 = LogSha(DrapeOf(h, k, key)), drape2 = BlockOf(h, k).Find(key)?.Drape ?? "-";
                    Measure($"OQ2{variantTag}: seed {QuickSeedA:x8} twice: log {sha1} / {sha2} ({n1} operations), drape {drape1} / {drape2}, the state back between {back}; {QuickText(run2?.Session?.Quick)}");
                    CheckV("OQ2: the same seed on the same state twice gives the same log (SHA-256 of section 5) and the same drape (present: operations, the state back between)",
                           back && n1 > 0 && sha1 != "-" && sha1 == sha2 && drape1 == drape2, $"{sha1} / {sha2}, drape {drape1 == drape2}, operations {n1}");
                    h.Session.Commands.Undo();
                    h.Rt.ApplyNow(); h.Frames(2);
                    var run3 = QuickRun(h, k, key, QuickSeedB, out _);
                    var d3 = DrapeOf(h, k, key);
                    string sha3 = LogSha(d3);
                    int n3 = d3?.Tear?.Operations.Count ?? 0;
                    Measure($"OQ2{variantTag}: seed {QuickSeedB:x8}: log {sha3}; {QuickText(run3?.Session?.Quick)}");
                    CheckV("OQ2: another seed gives another log", n3 > 0 && sha3 != "-" && sha3 != sha1, $"{sha3} vs {sha1}");
                    int u0 = h.Session.Commands.UndoList.Count;
                    var run4 = QuickRun(h, k, key, QuickSeedC, out _);
                    var q4 = run4?.Session?.Quick;
                    int n4 = DrapeOf(h, k, key)?.Tear?.Operations.Count ?? 0;
                    Measure($"OQ2{variantTag}: a further click (seed {QuickSeedC:x8}): {n3} -> {n4} operations; {QuickText(q4)}; pieces {Inst(h, k, key).PieceSets.Count}");
                    CheckV("OQ2: a further click adds its own operations (rips + tears + holes + 2 x pieces) in one more entry «Quick tear» (present: it placed some)",
                           q4 != null && q4.Rips + q4.Tears + q4.Holes > 0 && n4 == n3 + q4.Rips + q4.Tears + q4.Holes + 2 * q4.Pieces && h.Session.Commands.UndoList.Count == u0 + 1 && Top(h) == "Quick tear",
                           $"{n3} -> {n4}, placed rips {q4?.Rips} + tears {q4?.Tears} + holes {q4?.Holes} + pieces {q4?.Pieces}, entries +{h.Session.Commands.UndoList.Count - u0} «{Top(h)}»");
                }
                finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OQ3", "«Quick tear» saved and loaded: the same log, copy and digest", () =>
        {
            foreach (bool panel in Variants)
            {
                variantTag = panel ? " [" + VariantText(true) + "]" : "";
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    QuickRun(h, k, key, QuickSeedA, out _);
                    var inst = Inst(h, k, key);
                    var d0 = DrapeOf(h, k, key);
                    string sha0 = LogSha(d0);
                    ulong copy0 = MeshHash(inst.Copy);
                    int ops0 = inst.TearOperations;
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_oq3", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "save")["path"];
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Rt.ApplyNow(); h.Frames(3);
                    var inst2 = h.Part.CharaState(k)?.Instances.FirstOrDefault(i => i.Key.Equals(key));
                    var d1 = inst2 != null ? DrapeOf(h, k, key) : null;
                    bool digest = d1?.Tear != null && inst2.Torn != null && inst2.Torn.ComputeDigest().SequenceEqual(d0.Tear.Digest);
                    CheckV("OQ3: loaded: the same log (SHA), operations, copy bit for bit and digest (present: operations)",
                           ops0 > 0 && inst2 != null && inst2.TearOperations == ops0 && LogSha(d1) == sha0 && MeshHash(inst2.Copy) == copy0 && digest,
                           $"operations {ops0} / {inst2?.TearOperations}, log {sha0} / {LogSha(d1)}, copy {(inst2 != null ? MeshHash(inst2.Copy) : 0):x16} / {copy0:x16}, digest {digest}");
                }
                finally { h.Dispose(); }
            }
            variantTag = "";
        });

        Group("OQ4", "«Quick tear» on a garment with nothing to place on: no operation, no entry, the run ends ok with nothing placed", () =>
        {
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, false);
            try
            {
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
                var g = Inst(h, k, key).Sim.Graph;
                int drawnTris = g.Triangles.Length, islands = g.IslandCount;   // read before the click (its end rebuilds the instance and its graph)
                float meanEdge = g.MeanEdge;
                int u0 = h.Session.Commands.UndoList.Count;
                var run = QuickRun(h, k, key, QuickSeedA, out var r);
                var q = run?.Session?.Quick;
                Measure($"OQ4: the top keeping one triangle in four ({drawnTris} drawn triangles, {islands} islands, mean edge {F(meanEdge, 3)}): {QuickText(q)}; run {run?.ErrorCode ?? "ok"} {run?.Error}; entries +{h.Session.Commands.UndoList.Count - u0}");
                Check("OQ4: nothing placed: the run ends ok, nothing committed, no entry, no operation, no small hole; every row asked counted skipped (present: the click asked for its tears, holes, rips and small holes)",
                      r.Ok && run != null && run.ErrorCode == null && run.Session != null && !run.Session.Committed && q != null && q.Tears + q.Holes + q.Rips + q.SmallHoles == 0
                      && q.Skipped == q.TearsWanted + q.HolesWanted + q.RipsWanted + q.SmallWanted && q.Skipped >= 4 && h.Session.Commands.UndoList.Count == u0 && Inst(h, k, key).TearOperations == 0
                      && (BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0) == 0,
                      $"{(r.Ok ? "" : r.Code + " " + r.Message)} run {run?.ErrorCode}; committed {run?.Session?.Committed}; placed {q?.Tears} + {q?.Holes} + {q?.Rips} + {q?.SmallHoles}, skipped {q?.Skipped} of {q?.TearsWanted} + {q?.HolesWanted} + {q?.RipsWanted} + {q?.SmallWanted}; entries +{h.Session.Commands.UndoList.Count - u0}; operations {Inst(h, k, key).TearOperations}");
            }
            finally { h.Dispose(); }
        });
    }
}
