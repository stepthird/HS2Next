// TearLookTest, R's stage 1 (7, 11, 14.5): the look stream after a commit and a load, the look copy, the reach, the 73f fixtures,
// identity without tear state and the reveal's paths; headless, both variants (the fixture's plain use at the origin; the panel's «Make cloth» at (0, 10, 0)).
//   QM1  channel 6's xyz equals the torn arrays' positions bit for bit on every vertex of BR-Chan's top after a fixed «Tear» stroke and a hole (7.3's
//        commands' path), both halves when double-sided, and again after a save and a load (present: added vertices > 0)
//   QM7  the look copy: made on a non-cloth garment's first small hole, released with its last (the source mesh object back); QU5: «Make cloth» afterwards
//        builds from the source and keeps the hole on the instance's copy (present: the copy existed)
//   QM8  DMax: raising «Fray width» from «Fine»'s to «Bold»'s rewrites channel 6 at the new reach; lowering it rewrites nothing
//   QS2  the nine 73f fixtures (seam 1, T0) replay to T0's counts and digests, the torn ones get the look stream (and the mark once the shaders declare it)
//   QI3  a garment without tear state: its materials, mesh and channel 6 as before; a mended garment's materials back as before the tear
//   QI8  with the look off the reveal is 7.2's (its path ran; present: the look on reveals more); the game column with the look (QL8's headless part)
//   QU6  the mark on again after a rebuild (chara.change to the same card), a part's reload (a swap and its undo) and a 6.4 edit (a float of the garment's
//        material; present: the material copies are new objects after the first two)
//   QS7  a look entry whose vertices is not the worn mesh's: kept, not drawn, cloth.look.mismatch once per character (control: a hole on the worn key
//        makes its row and no second finding)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>Channel 6 of an instance's copy against the torn (or untorn) arrays' positions, bit for bit, every half; the counts in words.</summary>
    static bool StreamMatches(ClothInstance inst, out string text)
    {
        var copy = inst.Copy;
        var ch = Channel6(copy);
        var a = inst.IsTorn ? inst.Torn.ToArrays(inst.RemovedSource) : inst.SourceArrays;
        int m = a.VertexCount, total = copy ? copy.vertexCount : 0;
        int halves = total == 2 * m ? 2 : total == m ? 1 : 0;
        int bad = 0, reached = 0, badW = 0;
        if (ch != null && halves > 0 && ch.Length == 4 * total)
            for (int hf = 0; hf < halves; hf++)
                for (int v = 0; v < m; v++)
                {
                    int o = 4 * (hf * m + v);
                    for (int c = 0; c < 3; c++) if (BitConverter.SingleToInt32Bits(ch[o + c]) != BitConverter.SingleToInt32Bits(a.Positions[3 * v + c])) bad++;
                    if (hf == 0 && ch[o + 3] < ClothLookDerive.Far) reached++;
                    if (hf == 1 && BitConverter.SingleToInt32Bits(ch[o + 3]) != BitConverter.SingleToInt32Bits(ch[4 * v + 3])) badW++;
                }
        text = $"channel 6 {(ch == null ? "absent" : (ch.Length / 4).ToString())} of {total} vertices ({halves} half(s) of {m}), xyz differing {bad}, back-half w differing {badW}, d below far on {reached}";
        return ch != null && halves > 0 && bad == 0 && badW == 0;
    }

    static void LookH_A1_Stream()
    {
        Group("QM1", "channel 6's xyz equals the torn arrays' positions bit for bit on every vertex after a «Tear» stroke and a hole, double-sided too, and after a load", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QM1" + vt + ": the top as cloth", false, "none"); continue; }
                    string err = TearAndHole(h, br, key);
                    var inst = Inst(h, br, key);
                    var row = LookRow(h, br, key);
                    Check($"QM1{vt}: the stroke and the hole made two operations and the top has a look row", err == null && inst.TearOperations == 2 && row != null,
                          $"{err ?? "ok"}; operations {inst.TearOperations}; row {(row == null ? "none" : row.Mark)}");
                    if (row == null) continue;
                    bool ok = StreamMatches(inst, out string t);
                    Info($"QM1{vt}: {t}; reach {F(row.Reach, 4)} (Bold's DMax {F(new ClothLookValues().DMax, 4)}), tear edges {row.Edges?.Count ?? 0}, derivations {row.Derivations}, the last {F(row.DeriveMs, 2)} ms (QW4 information, headless Editor; {Load()})");
                    Check($"QM1{vt}: channel 6's xyz equals the torn arrays' positions bit for bit on every vertex (present: added vertices {inst.AddedVertices} > 0)", ok && inst.AddedVertices > 0, t);
                    // double-sided: both halves
                    TearValues(h, br, key, new { doubleSided = true });
                    h.Frames(2);
                    inst = Inst(h, br, key);
                    row = LookRow(h, br, key);
                    ok = StreamMatches(inst, out t);
                    Check($"QM1{vt}: double-sided, both halves carry channel 6 (xyz bit for bit, the back half's w the front's; present: the copy has 2 x {inst.Torn?.VertexCount ?? 0} vertices)",
                          ok && row != null && inst.Doubled && inst.Copy.vertexCount == 2 * (inst.Torn?.VertexCount ?? -1), t);
                    // a save and a load: derived again from the replay, the same bits
                    ulong before = Bits(Channel6(inst.Copy) ?? Array.Empty<float>());
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "qm1_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "scene.save")["path"];
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Frames(3);
                    h.Until(() => h.Part.Instance(br, key) != null && h.Part.Busy(br) == ClothBusy.None, 30);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    inst = Inst(h, br, key);
                    row = LookRow(h, br, key);
                    ok = inst != null && StreamMatches(inst, out t);
                    ulong after = inst != null ? Bits(Channel6(inst.Copy) ?? Array.Empty<float>()) : 0;
                    Check($"QM1{vt}: after a save and a load channel 6 is derived from the replay with the same bits ({before:x16}; present: the row's derivations {row?.Derivations ?? 0} >= 1)",
                          ok && row != null && row.Derivations >= 1 && after == before, $"{t}; after {after:x16}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_A2_LookCopy()
    {
        Group("QM7", "the look copy of a garment that is not cloth: made with its first small hole, released with its last; «Make cloth» builds from the source (QU5)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var h = NewHost();
                try
                {
                    string k = BrChan(h, physics: false);
                    Idle(h, k);
                    var w = Worn(h, k, "clothes:top", TopRenderer);
                    if (w == null) { Check("QM7" + vt + ": the top", false, "not worn"); continue; }
                    var key = w.Key;
                    var smr = SmrOf(h, k, key);
                    var src = smr.sharedMesh;
                    var sv = src.vertices;
                    int copies0 = ClothLook.LookCopiesNow;
                    int vi = sv.Length / 2;
                    AddHoles(h, k, key, new[] { (sv[vi], 0.05f) });
                    var row = LookRow(h, k, key);
                    var ch = row?.LookCopy ? Channel6(row.LookCopy) : null;
                    int bad = 0, notFar = 0;
                    if (ch != null)
                        for (int v = 0; v < sv.Length && 4 * v + 3 < ch.Length; v++)
                        {
                            if (BitConverter.SingleToInt32Bits(ch[4 * v]) != BitConverter.SingleToInt32Bits(sv[v].x) || BitConverter.SingleToInt32Bits(ch[4 * v + 1]) != BitConverter.SingleToInt32Bits(sv[v].y) ||
                                BitConverter.SingleToInt32Bits(ch[4 * v + 2]) != BitConverter.SingleToInt32Bits(sv[v].z)) bad++;
                            if (ch[4 * v + 3] != ClothLookDerive.Far) notFar++;
                        }
                    Check($"QM7{vt}: the first small hole made a look copy on the renderer (owned, channel 6 = the source's positions bit for bit and far; present: the copy exists, copies {copies0} -> {ClothLook.LookCopiesNow})",
                          row != null && row.LookCopy && smr.sharedMesh == row.LookCopy && ClothMeshes.IsOwned(row.LookCopy) && ch != null && ch.Length == 4 * sv.Length && bad == 0 && notFar == 0 && ClothLook.LookCopiesNow == copies0 + 1,
                          $"row {(row == null ? "none" : row.Mark)}, on the renderer {(row != null && smr.sharedMesh == row.LookCopy)}, xyz differing {bad}, w not far {notFar}, channel 6 {(ch == null ? "absent" : (ch.Length / 4).ToString())} of {sv.Length}");
                    ClearHoles(h, k, key);
                    row = LookRow(h, k, key);
                    Check($"QM7{vt}: its last hole gone, the look copy is released: the source mesh object back on the renderer, no channel 6 on it, copies back to {copies0}",
                          row == null && smr.sharedMesh == src && !HasChannel6(src) && ClothLook.LookCopiesNow == copies0,
                          $"row {(row == null ? "none" : "kept")}, source back {smr.sharedMesh == src}, copies {ClothLook.LookCopiesNow}");
                    // QU5: a hole again, then «Make cloth»: the instance from the source, the hole on the instance's copy
                    AddHoles(h, k, key, new[] { (sv[vi], 0.05f) });
                    bool hadCopy = LookRow(h, k, key)?.LookCopy != null;
                    var made = panel ? PanelCloth(h, k, "clothes:top", TopRenderer) : Use(h, k, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var inst = made == null ? null : Inst(h, k, made.Value);
                    row = LookRow(h, k, key);
                    string t = "no instance";
                    bool streamOk = inst != null && StreamMatches(inst, out t);
                    Check($"QM7{vt} (QU5): «Make cloth» on the holed garment builds from the source mesh, the look copy is gone, the hole stays and the instance's copy carries channel 6 (present: the look copy existed before)",
                          hadCopy && inst != null && inst.Source == src && row != null && row.Instance == inst && row.LookCopy == null && row.Holes.Count == 1 && streamOk &&
                          ClothLook.LookCopiesNow == copies0 && smr.sharedMesh == inst.Copy,
                          $"instance {(inst == null ? "none" : "source " + (inst.Source == src))}; row {(row == null ? "none" : $"instance {row.Instance == inst}, look copy {(row.LookCopy ? "kept" : "gone")}, holes {row.Holes.Count}")}; {t}; copies {ClothLook.LookCopiesNow}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_A3_Reach()
    {
        Group("QM8", "DMax follows the values in use: raising «Fray width» from «Fine»'s to «Bold»'s rewrites channel 6 at the new reach; lowering it rewrites nothing", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QM8" + vt + ": the top as cloth", false, "none"); continue; }
                    string why = null;
                    Edit(h, br, b => { why = ClothLooks.SetPreset(b, key, ClothValues.PresetFine, out _); return why; });
                    string err = TearAndHole(h, br, key);
                    var row = LookRow(h, br, key);
                    if (!Check($"QM8{vt}: «Fine» set, then torn: a row", why == null && err == null && row != null, $"{why}; {err}")) continue;
                    int Reached(ClothLook.Row r) { int n = 0; for (int v = 3; v < r.Stream.Length; v += 4) if (r.Stream[v] < ClothLookDerive.Far) n++; return n; }
                    float r0 = row.Reach;
                    int n0 = Reached(row);
                    long w0 = ClothLook.StreamWrites;
                    LookValues(h, br, key, new { frayWidth = ClothValues.DefaultFrayWidth });
                    row = LookRow(h, br, key);
                    float r1 = row.Reach;
                    int n1 = Reached(row);
                    long w1 = ClothLook.StreamWrites;
                    Info($"QM8{vt}: «Fine» reach {F(r0, 4)}, vertices with d below far: {n0}; «Fray width» {F(ClothValues.DefaultFrayWidth, 3)}: reach {F(r1, 4)}, below far: {n1}; writes {w1 - w0}");
                    Check($"QM8{vt}: raising «Fray width» rewrote channel 6 at the new reach (present: the vertices with d below far grew {n0} -> {n1})",
                          w1 == w0 + 1 && r1 > r0 && n1 > n0 && Math.Abs(r1 - row.Values.DMax) < 1e-6f, $"writes {w1 - w0}, reach {F(r0, 4)} -> {F(r1, 4)}");
                    LookValues(h, br, key, new { frayWidth = ClothValues.FineFrayWidth });
                    row = LookRow(h, br, key);
                    Check($"QM8{vt}: lowering it again rewrote nothing (reach kept at {F(r1, 4)})", ClothLook.StreamWrites == w1 && row.Reach == r1 && Reached(row) == n1,
                          $"writes {ClothLook.StreamWrites - w1}, reach {F(row.Reach, 4)}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>T0's numbers of the nine 73f files (phase73a_T_fixtures\README.md): operations, added vertices, torn vertices, live triangles, the log's digest, particles.</summary>
    static readonly (string file, int ops, int added, int tornV, int liveT, string digest, int particles, bool cloth)[] Fixtures73fTable =
    {
        ("t73a_t0_f0_control.hs2nscene", 0, 0, 4212, 6260, null, 3363, true),
        ("t73a_t0_f1_quick.hs2nscene", 4, 166, 4378, 6399, "3940618318e8c38f8b4ac04b6b3d5fedcd7259a70681b37a2cc72ba427cdcc00", 3522, true),
        ("t73a_t0_f1p_quick_make.hs2nscene", 4, 81, 4293, 6343, "25842287228159e54e451c936d1c5c7c2f97d0c6918986ffefd3b3fe85ba168f", 3440, true),
        ("t73a_t0_f2_quick_grab.hs2nscene", 4, 166, 4378, 6399, "3940618318e8c38f8b4ac04b6b3d5fedcd7259a70681b37a2cc72ba427cdcc00", 3522, true),
        ("t73a_t0_f3a_cut_line.hs2nscene", 1, 80, 4292, 6340, "e929efa2c9151546dbd39f83e4bc57ef102f4592b82511b709542592467b5961", 3439, true),
        ("t73a_t0_f3b_cut_line_hole.hs2nscene", 2, 103, 4315, 6351, "ac37b5fd4906fdf8daa1c665dad545c7993a8b531eade27fa56a125c488ff914", 3462, true),
        ("t73a_t0_f3c_cut_line_hole_tear.hs2nscene", 3, 134, 4346, 6382, "5059ecce1136c1e8b4c68304ddd9357fa6ba76d7edfb4014d2eecc58274ef49a", 3493, true),
        ("t73a_t0_f4_stretch.hs2nscene", 1, 16, 4228, 6260, "c3291375f78f702f7077198eb8b6652e16252673e54b99fffa82e6772c5252d6", 3376, true),
        ("t73a_t0_fx_nocloth.hs2nscene", 0, 0, 0, 0, null, 0, false),
    };

    static void LookH_A4_Fixtures()
    {
        Group("QS2", "the 73f player's files (seam 1) replay in 7.3a to T0's counts and digests; the torn ones get the look stream (and the mark)", () =>
        {
            bool declared = MarkDeclared;
            if (!declared) Warn("QS2: the garment shaders do not declare _HS2_TEAR in this tree (G's set absent): the mark itself is not checked, only the stream");
            int present = 0;
            foreach (var f in Fixtures73fTable)
            {
                string path = Path.Combine(Fixtures73f, f.file);
                if (!File.Exists(path)) { Warn("QS2: development input absent: Cache/fixtures73a/" + f.file); continue; }
                present++;
                var h = NewHost();
                try
                {
                    h.Ok(new { cmd = "scene.load", path }, "scene.load " + f.file);
                    h.Frames(3);
                    string k = OnlyChara(h);
                    var w = k == null ? null : Worn(h, k, "clothes:top", TopRenderer);
                    if (!f.cloth)
                    {
                        Check($"QS2 {f.file}: no cloth, no look, no look copy", k != null && h.Part.CharaState(k)?.Instances.Count is null or 0 && h.Part.LookNow(k) == null,
                              $"chara {k}, look {(k == null ? "-" : (h.Part.LookNow(k) == null ? "none" : "made"))}");
                        continue;
                    }
                    if (w == null) { Check($"QS2 {f.file}: the top is worn", false, "none"); continue; }
                    var key = w.Key;
                    h.Until(() => h.Part.Instance(k, key) != null && h.Part.Busy(k) == ClothBusy.None, 30);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var inst = Inst(h, k, key);
                    if (inst == null) { Check($"QS2 {f.file}: an instance", false, string.Join(", ", h.Part.CharaState(k)?.Refused.Values ?? Enumerable.Empty<string>())); continue; }
                    int ops = inst.TearOperations, added = inst.AddedVertices, tornV = inst.Torn?.VertexCount ?? inst.SourceVertexCount;
                    int liveT = inst.Torn?.LiveTriangles ?? inst.SourceTriangleCount;
                    string digest = inst.Torn == null ? null : string.Concat(inst.Torn.ComputeDigest().Select(b => b.ToString("x2")));
                    int particles = inst.Sim?.Graph.ParticleCount ?? -1;
                    var mismatch = inst.Findings.Where(x => x.StartsWith(ClothFindings.TearMismatch, StringComparison.Ordinal)).ToList();
                    string got = $"ops {ops}, added {added}, torn V {tornV}, live T {liveT}, digest {(digest == null ? "-" : digest.Substring(0, 16))}, particles {particles}";
                    Info($"QS2 {f.file}: {got}; T0: ops {f.ops}, added {f.added}, torn V {f.tornV}, live T {f.liveT}, digest {(f.digest == null ? "-" : f.digest.Substring(0, 16))}, particles {f.particles}; findings [{string.Join("; ", inst.Findings)}]");
                    Check($"QS2 {f.file}: replays to T0's counts and digest (present: ops {f.ops})",
                          ops == f.ops && added == f.added && tornV == f.tornV && liveT == f.liveT && digest == f.digest && particles == f.particles && mismatch.Count == 0, got);
                    var row = LookRow(h, k, key);
                    if (f.ops == 0)
                    {
                        Check($"QS2 {f.file}: a drape without tears gets no look (no row, no channel 6)", row == null && !HasChannel6(inst.Copy), $"row {(row == null ? "none" : row.Mark)}");
                        continue;
                    }
                    bool ok = StreamMatches(inst, out string t);
                    Check($"QS2 {f.file}: the torn garment gets the look stream (ZQ69; present: a row, d below far somewhere)", row != null && ok && row.Stream.Where((x, i) => i % 4 == 3).Any(x => x < ClothLookDerive.Far), $"row {(row == null ? "none" : row.Mark)}; {t}");
                    if (declared) Check($"QS2 {f.file}: and the mark on its materials (present: {row?.MarkedMaterials ?? 0} marked)", row != null && row.Mark == ClothLook.MarkOn && row.MarkedMaterials > 0, row?.Mark ?? "no row");
                    else Info($"QS2 {f.file}: the row's mark {row?.Mark ?? "-"} (the shaders do not declare it yet)");
                }
                finally { h.Dispose(); }
            }
            Info($"QS2: {present} of {Fixtures73fTable.Length} files present");
        });
    }

    static void LookH_A5_Identity()
    {
        Group("QI3", "a garment without tear state: its materials, mesh and channel 6 as before; a mended garment's materials as before the tear", () =>
        {
            bool declared = MarkDeclared;
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QI3" + vt + ": the top as cloth", false, "none"); continue; }
                    var bw = Worn(h, br, "clothes:bottom", BottomRenderer);
                    var bsmr = bw == null ? null : SmrOf(h, br, bw.Key);
                    var topSmr = SmrOf(h, br, key);
                    string b0 = MaterialSig(bsmr), t0 = MaterialSig(topSmr);
                    var bmesh = bsmr ? bsmr.sharedMesh : null;
                    int copies0 = ClothLook.LookCopiesNow;
                    string err = TearAndHole(h, br, key);
                    var look = LookOf(h, br);
                    string b1 = MaterialSig(bsmr), t1 = MaterialSig(topSmr);
                    Check($"QI3{vt}: the bottom (no tear state) keeps its materials' keywords and values, its mesh and no channel 6; no look copy (present: the top tore, {Inst(h, br, key).TearOperations} operations)",
                          err == null && bsmr && b1 == b0 && bsmr.sharedMesh == bmesh && !HasChannel6(bmesh) && look?.RowOf(bw.Key) == null && ClothLook.LookCopiesNow == copies0 && Inst(h, br, key).TearOperations > 0,
                          $"{err}; bottom materials {(b1 == b0 ? "=" : "differ")}, mesh {(bsmr && bsmr.sharedMesh == bmesh ? "=" : "differs")}, channel 6 {HasChannel6(bmesh)}");
                    if (declared) Check($"QI3{vt}: the torn top's materials carry the mark (present for the next line: they differ from before)", t1 != t0 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn, LookRow(h, br, key)?.Mark ?? "no row");
                    else Warn($"QI3{vt}: the garment shaders do not declare _HS2_TEAR in this tree: the top's mark is not checked");
                    var mend = h.Ops.UndressUntear(br, key.Part, key.Renderer, false, ExecuteOptions.From(CommandSource.User));
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var inst = Inst(h, br, key);
                    string t2 = MaterialSig(topSmr);
                    Check($"QI3{vt}: «Mend all tears» takes the look away: no row, the top's materials as before the tear, no channel 6 on its copy",
                          mend.Ok && LookRow(h, br, key) == null && t2 == t0 && inst != null && !inst.IsTorn && !HasChannel6(inst.Copy),
                          $"{mend.Code ?? "ok"}; row {(LookRow(h, br, key) == null ? "none" : "kept")}; materials {(t2 == t0 ? "=" : "differ")}; channel 6 {(inst != null && HasChannel6(inst.Copy))}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_A6_Reveal()
    {
        Group("QI8", "the reveal: with the look off it is 7.2's coverage (its path ran; present: the look on reveals more); the game column with the look (QL8, headless)", () =>
        {
            if (!MarkDeclared) { Warn("QI8: the garment shaders do not declare _HS2_TEAR in this tree (G's set absent): no row cuts, not checked"); return; }
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QI8" + vt + ": the top as cloth", false, "none"); continue; }
                    string err = TearAndHole(h, br, key);
                    var src = SmrOf(h, br, key);
                    // four small holes on the front (rest positions of front render vertices)
                    var inst = Inst(h, br, key);
                    FrontLine(h, br, key, 0f, 0.3f, 3, out int front);
                    var rp = inst.Sim.Graph.RenderToParticle;
                    var sp = inst.SourcePositions;
                    var holes = new List<(Vector3, float)>();
                    for (int v = 0; v < rp.Length && holes.Count < 4; v++)
                        if (rp[v] == front || (holes.Count > 0 && v % 97 == 0 && rp[v] != front)) holes.Add((sp[v], 0.04f));
                    AddHoles(h, br, key, holes);
                    h.Frames(3);
                    var c = h.Part.CharaState(br);
                    if (panel)
                    {
                        // coverage (the panel's «Make cloth» set it): the look's clause on
                        long lc0 = ClothMasks.LookCoverages;
                        LookValues(h, br, key, new { look = true });
                        c.CoverageDirty = true; h.Frames(2);
                        var on = h.Part.Coverage(br).Upper;
                        long lc1 = ClothMasks.LookCoverages;
                        LookValues(h, br, key, new { look = false });
                        c.CoverageDirty = true; h.Frames(2);
                        var off = h.Part.Coverage(br).Upper;
                        long lc2 = ClothMasks.LookCoverages;
                        LookValues(h, br, key, new { look = true });
                        c.CoverageDirty = true; h.Frames(2);
                        var on2 = h.Part.Coverage(br).Upper;
                        Info($"QI8{vt}: coverage upper: look on {on.State} revealed {on.Revealed} of {on.Vertices}; off {off.State} {off.Revealed}; on again {on2.Revealed}; the look's clause ran {lc1 - lc0} / {lc2 - lc1} times");
                        Check($"QI8{vt}: with the look off the coverage ran 7.2's path (the clause not called) and reveals less than with it on (present: on {on.Revealed} > off {off.Revealed}); on again the same",
                              err == null && on.Vertices > 0 && lc1 > lc0 && lc2 == lc1 && on.Revealed > off.Revealed && on2.Revealed == on.Revealed && off.Vertices == on.Vertices,
                              $"{err}; on {on.Revealed}, off {off.Revealed}, again {on2.Revealed}; clause {lc1 - lc0} / {lc2 - lc1}");
                    }
                    else
                    {
                        // the game column: no masks member, a source garment with the look: a masks object reveals by the clause alone
                        var m = c?.Masks;
                        int rev = m != null ? m.Coverage.Upper.Revealed : -1;
                        Info($"QI8{vt} (QL8 headless): masks object {(m == null ? "none" : "made")}, the body's upper game column revealed {rev} (all game columns {(m == null ? -1 : m.LookRevealed)}); coverage row {h.Part.Coverage(br).Upper.State}");
                        Check($"QI8{vt} (QL8, headless part): with the look in the game column a masks object reveals by the clause (present: the body's upper column revealed {rev} > 0)", err == null && m != null && rev > 0, $"{err}; revealed {rev}");
                        LookValues(h, br, key, new { look = false });
                        h.Frames(2);
                        Check($"QI8{vt}: the look off: no masks object (the game's masks stand, 7.2)", h.Part.CharaState(br)?.Masks == null, h.Part.CharaState(br)?.Masks == null ? "none" : "kept");
                    }
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>The materials of a renderer that carry the mark now, and whether they are the objects of <paramref name="before"/>.</summary>
    static (int marked, bool same) MarkState(Renderer r, Material[] before)
    {
        if (!r) return (0, false);
        var ms = r.sharedMaterials;
        int n = ms.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); });
        bool same = before != null && ms.Length == before.Length && ms.Zip(before, (a, b) => ReferenceEquals(a, b)).All(x => x);
        return (n, same);
    }

    static void LookH_A7_Reapply()
    {
        Group("QU6", "the mark on again after a rebuild, a part's reload (a swap and its undo) and a 6.4 edit of the garment (present: the material copies are new objects)", () =>
        {
            if (!MarkDeclared) { Warn("QU6: the garment shaders do not declare _HS2_TEAR in this tree (G's set absent): not checked"); return; }
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QU6" + vt + ": the top as cloth", false, "none"); continue; }
                    string err = TearAndHole(h, br, key);
                    var smr = SmrOf(h, br, key);
                    var mats0 = smr.sharedMaterials;
                    var (m0, _) = MarkState(smr, null);
                    if (!Check($"QU6{vt}: the torn top is marked (present: {m0} marked)", err == null && m0 > 0, err)) continue;
                    // a rebuild: chara.change to the same card
                    var root0 = h.Rt.FindChara(br)?.Root;
                    h.Ok(new { cmd = "chara.change", key = br, path = femaleRel, sex = "female" }, "chara.change to the same card");
                    h.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the change");
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    h.Until(() => Inst(h, br, key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var smr1 = SmrOf(h, br, key);
                    var (m1, same1) = MarkState(smr1, mats0);
                    bool rebuilt = h.Rt.FindChara(br)?.Root != root0;
                    Check($"QU6{vt}: after a rebuild the new material copies carry the mark (present: rebuilt {rebuilt}, the copies are new {!same1})", rebuilt && !same1 && m1 > 0 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn,
                          $"rebuilt {rebuilt}, new copies {!same1}, marked {m1}, row {LookRow(h, br, key)?.Mark ?? "none"}");
                    // a part's reload: the top swapped for another and the swap undone
                    var mats1 = smr1 ? smr1.sharedMaterials : null;
                    const string path = "coord.clothes.top.item";
                    var list = h.Call(new { cmd = "chara.edit.list", key = br, path, limit = 60, current = true });
                    var rows = (list["rows"] as Newtonsoft.Json.Linq.JArray) ?? (list["result"]?["rows"] as Newtonsoft.Json.Linq.JArray) ?? new Newtonsoft.Json.Linq.JArray();
                    string other = rows.Where(r => r.Value<bool?>("current") != true).Select(r => (string)r["ref"]).FirstOrDefault(r => r != null && r.StartsWith("illusion.hs2#", StringComparison.Ordinal));
                    if (Check($"QU6{vt}: another top of the base game (setup)", other != null, Short(h.LastText)))
                    {
                        var op = h.Ops.ChangeItem(new[] { br }, "appearance." + path, other, ExecuteOptions.From(CommandSource.User));
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        var away = LookRow(h, br, key);
                        var u = h.Session.Commands.Undo();
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        h.Until(() => Inst(h, br, key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var smr2 = SmrOf(h, br, key);
                        var (m2, same2) = MarkState(smr2, mats1);
                        Check($"QU6{vt}: after the swap's undo (a reload of the part) the new copies carry the mark again (present: no row while swapped, the copies are new {!same2})",
                              op?.Ok == true && away == null && u.Ok && !same2 && m2 > 0 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn,
                              $"swap {op?.Code ?? "ok"}, row while swapped {(away == null ? "none" : away.Mark)}, undo {u.Code ?? "ok"}, new copies {!same2}, marked {m2}");
                    }
                    // a 6.4 edit of the garment: a float of its first material, in the stored form
                    var smr3 = SmrOf(h, br, key);
                    var mat = smr3 ? smr3.sharedMaterials.FirstOrDefault(m => ClothLook.KeywordOf(m).isValid) : null;
                    string prop = null;
                    if (mat)
                        for (int i = 0; i < mat.shader.GetPropertyCount() && prop == null; i++)
                        {
                            var t = mat.shader.GetPropertyType(i);
                            string n = mat.shader.GetPropertyName(i);
                            if ((t == UnityEngine.Rendering.ShaderPropertyType.Float || t == UnityEngine.Rendering.ShaderPropertyType.Range) && !ClothLook.IsLookProperty(n) && n.StartsWith("_", StringComparison.Ordinal) && !n.StartsWith("_alpha", StringComparison.Ordinal)) prop = n;
                        }
                    if (Check($"QU6{vt}: a float property of the top's material for a 6.4 edit (setup)", prop != null, mat ? mat.shader.name : "no material"))
                    {
                        string matName = mat.name.Replace(" (Instance)", "");
                        float v0 = mat.GetFloat(prop), want = v0 + 0.01f;
                        var me = h.Ops.SetMaterial(MaterialEditTarget.Clothes(br, 0), MaterialEditRequest.Float(matName, prop.Substring(1), want), ExecuteOptions.From(CommandSource.User));
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        var smr4 = SmrOf(h, br, key);
                        var (m4, _) = MarkState(smr4, null);
                        var mat4 = smr4 ? smr4.sharedMaterials.FirstOrDefault(m => m && m.name.Replace(" (Instance)", "") == matName && m.HasProperty(prop)) : null;
                        float v4 = mat4 ? mat4.GetFloat(prop) : float.NaN;
                        bool landed = mat4 && v4 != v0 && Math.Abs(v4 - want) < 1e-6f;
                        Check($"QU6{vt}: a 6.4 edit ({prop} of {matName}: {G(v0)} -> {G(want)}) landed on the material and the mark is on after it (present: the material reads {G(v4)})",
                              me.Ok && landed && m4 > 0 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn, $"edit {me.Code ?? "ok"} {me.Message}, value {G(v4)}, marked {m4}");
                    }
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void LookH_A8_BakeRecord()
    {
        Group("QB1j", "the bake's look record in the main JSON (15.4): absent when not set (bytes kept), read back bit for bit and written last in its renderer; a reader that does not know it keeps it as an unknown member", () =>
        {
            string mesh = new string('a', 64), tex = new string('b', 64);
            var m0 = HS2Next.Save.Tests.DocTests_Bake.HandMain("0000000073a000000000000000000b11", mesh, tex);
            var b0 = m0.ToJsonBytes();
            string j0 = System.Text.Encoding.UTF8.GetString(b0);
            var re0 = HS2Next.Scenes.Bake.BakeMain.Parse(b0).ToJsonBytes();
            Check($"QB1j: a main without a look record writes no member look and keeps its bytes through a read and a write (present: {m0.Renderers.Count} renderers, {b0.Length} bytes)",
                  m0.Renderers.Count > 0 && !j0.Contains("\"look\"") && re0.SequenceEqual(b0), $"look member {j0.Contains("\"look\"")}, round trip {(re0.SequenceEqual(b0) ? "equal" : "differs")}");
            var m1 = HS2Next.Scenes.Bake.BakeMain.Parse(b0);
            var values = Enumerable.Range(0, 12).Select(i => 0.0137f * (i + 1) - 0.05f).ToArray();
            var holes = new List<float[]> { new[] { 0.1f, -0.2f, 1.3f, 0.05f }, new[] { -0.4f, 1.5f, 0.25f, 0.031f } };
            m1.Renderers[0].Look = new HS2Next.Scenes.Bake.BakeMainLook { Values = (float[])values.Clone(), Holes = holes.ConvertAll(h => (float[])h.Clone()) };
            var b1 = m1.ToJsonBytes();
            string j1 = System.Text.Encoding.UTF8.GetString(b1);
            var r1 = HS2Next.Scenes.Bake.BakeMain.Parse(b1);
            var l1 = r1.Renderers[0].Look;
            bool bits = l1 != null && l1.Values.Length == 12 && Enumerable.Range(0, 12).All(i => BitConverter.SingleToInt32Bits(l1.Values[i]) == BitConverter.SingleToInt32Bits(values[i])) &&
                        l1.Holes.Count == 2 && Enumerable.Range(0, 2).All(k => Enumerable.Range(0, 4).All(c => BitConverter.SingleToInt32Bits(l1.Holes[k][c]) == BitConverter.SingleToInt32Bits(holes[k][c])));
            int at0 = j1.IndexOf("\"renderers\"", StringComparison.Ordinal);
            int iInside = j1.IndexOf("\"inside\"", at0, StringComparison.Ordinal), iLook = j1.IndexOf("\"look\"", StringComparison.Ordinal);
            Check($"QB1j: the record reads back bit for bit (12 values, 2 holes), writes back the same bytes and stands after its renderer's last 6.8 member (present: {b1.Length - b0.Length} bytes more)",
                  bits && r1.ToJsonBytes().SequenceEqual(b1) && iLook > iInside && iInside > at0 && r1.Renderers.Skip(1).All(x => x.Look == null), $"bits {bits}, inside at {iInside}, look at {iLook}");
            // a 6.8-only reader: its renderer does not know the member; the same JSON with the member under a name this reader does not know stands for it
            var b2 = System.Text.Encoding.UTF8.GetBytes(j1.Replace("\"look\"", "\"lookFromLater\""));
            var m2 = HS2Next.Scenes.Bake.BakeMain.Parse(b2);
            var w2 = m2.ToJsonBytes();
            Check("QB1j: a reader that does not know the member keeps it as an unknown member and writes it back byte for byte in the same place (6.8's JSON rule; present: the member is in the bytes)",
                  m2.Renderers[0].Look == null && w2.SequenceEqual(b2) && System.Text.Encoding.UTF8.GetString(b2).Contains("\"lookFromLater\""), $"typed {(m2.Renderers[0].Look != null)}, written back {(w2.SequenceEqual(b2) ? "equal" : "differs")}");
        });
    }

    static void LookH_A9_Mismatch()
    {
        Group("QS7", "a look entry whose vertices is not the worn mesh's: kept, inactive, cloth.look.mismatch once", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var h = NewHost();
                try
                {
                    string k = BrChan(h, physics: false);
                    Idle(h, k);
                    var w = Worn(h, k, "clothes:top", TopRenderer);
                    if (w == null) { Check("QS7" + vt + ": the top", false, "not worn"); continue; }
                    var key = w.Key;
                    var bad = new ClothGarmentKey(key.Part, key.Renderer, key.Ref, key.Category, key.Vertices + 1);
                    var sv = SmrOf(h, k, key).sharedMesh.vertices;
                    var at = sv[sv.Length / 2];
                    int n0 = FindingCount(h, ClothFindings.LookMismatch, k);
                    AddHoles(h, k, bad, new[] { (at, 0.05f) });
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    int n1 = FindingCount(h, ClothFindings.LookMismatch, k);
                    bool kept = BlockOf(h, k).FindLook(bad)?.Holes.Count == 1;
                    Check($"QS7{vt}: a small hole on the top's key with {bad.Vertices} vertices (the worn mesh {key.Vertices}) is kept, nothing is drawn and cloth.look.mismatch is reported once (present: the entry is kept {kept})",
                          kept && n0 == 0 && n1 == 1 && LookRow(h, k, key) == null && LookRow(h, k, bad) == null,
                          $"findings {n0} -> {n1}, row of the worn key {(LookRow(h, k, key) == null ? "none" : "made")}, row of the entry's key {(LookRow(h, k, bad) == null ? "none" : "made")}");
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    AddHoles(h, k, key, new[] { (at, 0.05f) });
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    int n2 = FindingCount(h, ClothFindings.LookMismatch, k);
                    Check($"QS7{vt}: control: a small hole on the worn key makes its row; the mismatch is not reported again (findings {n2})",
                          LookRow(h, k, key) != null && n2 == 1 && BlockOf(h, k).FindLook(bad) != null, $"row {(LookRow(h, k, key) == null ? "none" : "made")}, findings {n2}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ stage 4 (headless): the «Mend» brush and mending undone

    /// <summary>A mend or an undo applied and the instance rebuilt, nothing running.</summary>
    static void MendSettle(Host h, string k, ClothGarmentKey key)
    {
        h.Rt.ApplyNow();
        h.Frames(2);
        h.Until(() => Inst(h, k, key)?.Sim != null && h.Part.Busy(k) == ClothBusy.None, 30);
        h.Rt.ApplyNow();
        h.Frames(2);
    }

    /// <summary>The garment's torn state in words: section 5's SHA, sections 1 and 6 bits, the instance's operations, its copy and channel 6, the small holes' bits.</summary>
    static string TornState(Host h, string k, ClothGarmentKey key)
    {
        var d = DrapeOf(h, k, key);
        var inst = Inst(h, k, key);
        var holes = BlockOf(h, k).FindLook(key)?.Holes ?? new List<ClothSmallHole>();
        ulong hb = Bits(holes.SelectMany(x => new[] { x.At.X, x.At.Y, x.At.Z, x.R, (float)x.Seed, (float)x.Group }));
        var copy = inst?.Copy;
        return $"log {LogSha(d)}, section 1 {Bits(d?.Offsets ?? Array.Empty<float>()):x16}, section 6 {Bits(d?.TearOffsets ?? Array.Empty<float>()):x16}, operations {inst?.TearOperations ?? -1}, " +
               $"copy {(copy ? copy.vertexCount : -1)} vertices, channel 6 {Bits(Channel6(copy) ?? Array.Empty<float>()):x16}, small holes {holes.Count} {hb:x16}";
    }

    static void LookH_M1_Mend()
    {
        Group("QM5", "the «Mend» brush over one of three tears removes that group and its dependents (S's RemoveOps to the bit, section 6 kept), the small hole under it and no other; QU2: the brush, «Mend the last tear» and «Mend all tears», each undone, give the torn state back bit for bit", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QM5" + vt + ": the top as cloth", false, "none"); continue; }
                    var user = ExecuteOptions.From(CommandSource.User);
                    var x = Here(h, br, key);
                    var kept = KeptParticles(h, br, key);
                    int back = BackParticle(h, br, key, x);
                    var (_, right) = Axes(h, br);
                    var strokes = new List<List<Vector3>>();
                    string err = null;
                    // three vertical «Tear» strokes on the back panel, 0.7 apart (7.3's commands' path), each one operation of its own group
                    foreach (float s in new[] { -0.7f, 0f, 0.7f })
                    {
                        x = Here(h, br, key);
                        kept = KeptParticles(h, br, key);
                        var c = x[back] + right * s;
                        var stroke = SurfaceLine(x, kept, c + Vector3.up * 0.3f, c - Vector3.up * 0.3f, 6);
                        int o0 = Inst(h, br, key).TearOperations;
                        if (err == null) err = RunErr(h, h.Ops.UndressTear(br, key.Part, key.Renderer, stroke, null, user), "the stroke at " + G(s));
                        if (err == null && Inst(h, br, key).TearOperations != o0 + 1) err = $"the stroke at {G(s)} made {Inst(h, br, key).TearOperations - o0} operations";
                        strokes.Add(stroke);
                    }
                    var inst = Inst(h, br, key);
                    var rv = RenderHere(h, br, key);
                    var sp = inst.SourcePositions;
                    Vector3 RestNear(Vector3 w)
                    {
                        int best = 0;
                        float bd = float.PositiveInfinity;
                        for (int v = 0; v < sp.Length && v < rv.Length; v++) { float dd = (rv[v] - w).sqrMagnitude; if (dd < bd) { bd = dd; best = v; } }
                        return sp[best];
                    }
                    var mid = strokes[1][strokes[1].Count / 2];
                    var restUnder = RestNear(mid);
                    var restAway = RestNear(mid + right * 0.35f);
                    AddHoles(h, br, key, new[] { (restUnder, 0.04f), (restAway, 0.04f) });
                    MendSettle(h, br, key);
                    inst = Inst(h, br, key);
                    var d0 = DrapeOf(h, br, key);
                    var row = LookRow(h, br, key);
                    int holes0 = BlockOf(h, br).FindLook(key)?.Holes.Count ?? 0;
                    if (!Check($"QM5{vt}: three tears and two small holes (present: operations {inst.TearOperations}, groups {d0?.Tear?.GroupCount ?? 0}, holes {holes0})",
                               err == null && inst.TearOperations == 3 && d0?.Tear != null && d0.Tear.GroupCount == 3 && holes0 == 2 && row != null, err)) continue;
                    string s0 = TornState(h, br, key);
                    // the brush along the middle stroke, radius 0.15: the expected result is S's RemoveOps of the touched groups on the log before
                    const float radius = 0.15f;
                    var pts = strokes[1];
                    var touched = LookOf(h, br).TouchedOps(row, pts, radius) ?? new List<int>();
                    var source = h.Part.SourceMesh(br, key);
                    var expected = d0.Tear.RemoveOps(d0.Tear.GroupsOf(touched), source, out _, out var removedX, out int depX, out var keptV, out string codeOut, out string whyX);
                    var exp6 = new List<float>();
                    var off0 = d0.TearOffsets ?? Array.Empty<float>();
                    bool sixShape = keptV != null && off0.Length == 3 * keptV.Length;
                    if (sixShape) for (int i = 0; i < keptV.Length; i++) if (keptV[i]) { exp6.Add(off0[3 * i]); exp6.Add(off0[3 * i + 1]); exp6.Add(off0[3 * i + 2]); }
                    Check($"QM5{vt}: the brush along the middle tear touches its operation only (touched [{string.Join(", ", touched)}]; S's closure: removed [{string.Join(", ", removedX ?? Array.Empty<int>())}], dependents {depX})",
                          touched.Count == 1 && touched[0] == 1 && expected != null, codeOut == null ? "" : codeOut + " " + whyX);
                    var mr = h.Ops.UndressMend(br, key.Part, key.Renderer, pts, radius, user);
                    MendSettle(h, br, key);
                    var res = mr.Value as UndressMendResult;
                    var d1 = DrapeOf(h, br, key);
                    var le1 = BlockOf(h, br).FindLook(key);
                    string shaX = expected == null ? "-" : LogSha(new ClothDrape { Tear = expected }), sha1 = LogSha(d1);
                    ulong six1 = Bits(d1?.TearOffsets ?? Array.Empty<float>()), sixX = Bits(exp6);
                    Info($"QM5{vt}: the result: mended {res?.Mended}, operations {res?.Operations}, dependents {res?.Dependents}, small holes {res?.Holes}, left {res?.Left}; log {LogSha(d0)} -> {sha1} (S's RemoveOps {shaX}); section 6 {six1:x16} (expected {sixX:x16}, shape {(sixShape ? "ok" : "differs")})");
                    Check($"QM5{vt}: one entry mends that group and its dependents: the log left equals S's RemoveOps of the log before to the bit and section 6 keeps the staying added vertices' values (present: operations 3 -> {d1?.Tear?.Operations.Count ?? 0})",
                          mr.Ok && res != null && res.Mended == 1 && res.Operations == (removedX?.Length ?? -1) && res.Dependents == depX && d1?.Tear != null &&
                          d1.Tear.Operations.Count == 3 - removedX.Length && sha1 == shaX && sixShape && six1 == sixX, $"{mr.Code ?? "ok"} {mr.Message}");
                    var leftHole = le1?.Holes.Count == 1 ? le1.Holes[0] : null;
                    Check($"QM5{vt}: the small hole under the brush is removed and the other one stays (present: holes 2 -> {le1?.Holes.Count ?? 0})",
                          res?.Holes == 1 && leftHole != null && leftHole.At.X == restAway.x && leftHole.At.Y == restAway.y && leftHole.At.Z == restAway.z,
                          leftHole == null ? "no single hole left" : $"left at ({G(leftHole.At.X)}, {G(leftHole.At.Y)}, {G(leftHole.At.Z)})");
                    // QU2: each mend undone
                    var u1 = h.Session.Commands.Undo();
                    MendSettle(h, br, key);
                    string s1 = TornState(h, br, key);
                    Check($"QU2{vt}: the brush undone gives the torn state back bit for bit (present: {s0})", mr.Ok && u1.Ok && s1 == s0, $"undo {u1.Code ?? "ok"}; after {s1}");
                    var ml = h.Ops.UndressUntear(br, key.Part, key.Renderer, true, user);
                    MendSettle(h, br, key);
                    int opsL = Inst(h, br, key)?.TearOperations ?? -1;
                    var u2 = h.Session.Commands.Undo();
                    MendSettle(h, br, key);
                    string s2 = TornState(h, br, key);
                    Check($"QU2{vt}: «Mend the last tear» (operations 3 -> {opsL}) undone gives the torn state back bit for bit", ml.Ok && opsL == 2 && u2.Ok && s2 == s0, $"mend {ml.Code ?? "ok"}, undo {u2.Code ?? "ok"}; after {s2}");
                    var ma = h.Ops.UndressUntear(br, key.Part, key.Renderer, false, user);
                    MendSettle(h, br, key);
                    int opsA = Inst(h, br, key)?.TearOperations ?? -1, holesA = BlockOf(h, br).FindLook(key)?.Holes.Count ?? 0;
                    var u3 = h.Session.Commands.Undo();
                    MendSettle(h, br, key);
                    string s3 = TornState(h, br, key);
                    Check($"QU2{vt}: «Mend all tears» (operations 3 -> {opsA}, small holes 2 -> {holesA}) undone gives the torn state back bit for bit", ma.Ok && opsA == 0 && holesA == 0 && u3.Ok && s3 == s0,
                          $"mend {ma.Code ?? "ok"}, undo {u3.Code ?? "ok"}; after {s3}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>A flat grid z = <paramref name="z"/> of (n + 1)^2 vertices <paramref name="step"/> apart centred on the origin, and its triangles.</summary>
    static (Unity.Mathematics.float3[] v, int[] t) FlatGrid(int n, float step, float z)
    {
        var v = new Unity.Mathematics.float3[(n + 1) * (n + 1)];
        var t = new List<int>();
        for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) v[j * (n + 1) + i] = new Unity.Mathematics.float3((i - n * 0.5f) * step, (j - n * 0.5f) * step, z);
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        return (v, t.ToArray());
    }

    static void LookH_M2_HoleScale()
    {
        Group("QL8s", "small holes stay small (the lead's 19:53 ruling): the reveal's clause compares a hole by (|p - c| - r) / sigma; a 5 mm hole at «Bold» reveals within r + sigma x R of its centre and not beyond (the positive control: sigma 1 reveals to r + R); a slit's reveal unchanged; on BR-Chan's top a 5 mm hole still reveals", () =>
        {
            var v = new ClothLookValues();
            float r = 0.05f, sigma = ClothLook.HoleScaleOf(v, r), R = v.Reach;
            var (sv, st) = FlatGrid(150, 0.02f, 0f);
            var (mv, mt) = FlatGrid(200, 0.01f, -0.05f);
            // the slit: a segment at y = 0.6 from x = -0.8 to 0.8 (the edge distance of the source vertices, rest = position)
            float SlitD(Unity.Mathematics.float3 p) { float x = Math.Max(-0.8f, Math.Min(0.8f, p.x)); float dx = p.x - x, dy = p.y - 0.6f; return (float)Math.Sqrt(dx * dx + dy * dy + p.z * p.z); }
            byte[] Run(float scale, bool slit, out int uncovered, out float maxIn, out float minOut)
            {
                using (var masked = new Unity.Collections.NativeArray<Unity.Mathematics.float3>(mv, Unity.Collections.Allocator.TempJob))
                using (var mi = new Unity.Collections.NativeArray<int>(mt, Unity.Collections.Allocator.TempJob))
                using (var source = new Unity.Collections.NativeArray<Unity.Mathematics.float3>(sv, Unity.Collections.Allocator.TempJob))
                using (var si = new Unity.Collections.NativeArray<int>(st, Unity.Collections.Allocator.TempJob))
                using (var look = new Unity.Collections.NativeArray<Unity.Mathematics.float4>(sv.Select(p => new Unity.Mathematics.float4(p, slit ? SlitD(p) : ClothLookDerive.Far)).ToArray(), Unity.Collections.Allocator.TempJob))
                using (var lookRow = new Unity.Collections.NativeArray<int>(sv.Length, Unity.Collections.Allocator.TempJob))
                using (var holes = new Unity.Collections.NativeArray<Unity.Mathematics.float4>(new[] { new Unity.Mathematics.float4(0f, 0f, 0f, r) }, Unity.Collections.Allocator.TempJob))
                using (var hs = new Unity.Collections.NativeArray<float>(new[] { scale }, Unity.Collections.Allocator.TempJob))
                using (var rowHoles = new Unity.Collections.NativeArray<Unity.Mathematics.int2>(new[] { new Unity.Mathematics.int2(0, 1) }, Unity.Collections.Allocator.TempJob))
                using (var rowReach = new Unity.Collections.NativeArray<float>(new[] { R }, Unity.Collections.Allocator.TempJob))
                using (var covered = new Unity.Collections.NativeArray<byte>(mv.Length, Unity.Collections.Allocator.TempJob))
                using (var reveal = new Unity.Collections.NativeArray<byte>(mv.Length, Unity.Collections.Allocator.TempJob))
                {
                    HS2Next.ClothKernel.ClothCoverage.CoveredLook(masked, mi, source, si, look, lookRow, holes, hs, rowHoles, rowReach, ClothPart.CoverReach, false, covered, reveal);
                    var o = covered.ToArray();
                    uncovered = 0; maxIn = 0f; minOut = float.PositiveInfinity;
                    for (int i = 0; i < mv.Length; i++)
                    {
                        float rad = (float)Math.Sqrt(mv[i].x * mv[i].x + mv[i].y * mv[i].y);
                        if (o[i] == 0) { uncovered++; if (!slit) maxIn = Math.Max(maxIn, rad); }
                        else minOut = Math.Min(minOut, rad);
                    }
                    return o;
                }
            }
            var a = Run(sigma, false, out int ua, out float maxA, out float minA);
            var b = Run(1f, false, out int ub, out float maxB, out float minB);
            float edgeA = r + sigma * R, edgeB = r + R;
            Info($"QL8s: «Bold» R {F(R, 4)}, a hole of r {F(r, 3)}: sigma {F(sigma, 4)}; reveal with sigma: {ua} masked vertices (step 0.01), the farthest {F(maxA, 4)}, the nearest covered {F(minA, 4)} (r + sigma R {F(edgeA, 4)}); with 1: {ub}, {F(maxB, 4)}, {F(minB, 4)} (r + R {F(edgeB, 4)})");
            Check($"QL8s: a 5 mm hole at «Bold» reveals within r + sigma x R = {F(edgeA, 4)} of its centre and not beyond (sigma {F(sigma, 4)}; present: revealed {ua} > 0)",
                  ua > 0 && Math.Abs(sigma - Math.Min(1f, r / (2f * v.Ragged + v.FrayWidth))) < 1e-6f && maxA <= edgeA + 1e-4f && minA >= edgeA - 1e-4f, $"farthest {F(maxA, 4)}, nearest covered {F(minA, 4)}");
            Check($"QL8s: the positive control, sigma 1, reveals to r + R = {F(edgeB, 4)} ({ub} vertices, the farthest {F(maxB, 4)}), far beyond the scaled hole ({ua})",
                  ub > 10 * ua && maxB <= edgeB + 1e-4f && maxB >= edgeB - 0.0142f, $"farthest {F(maxB, 4)}");
            var s1 = Run(sigma, true, out int us1, out _, out _);
            var s2 = Run(1f, true, out int us2, out _, out _);
            int differ = 0, outside = 0;
            for (int i = 0; i < mv.Length; i++)
            {
                float rad = (float)Math.Sqrt(mv[i].x * mv[i].x + mv[i].y * mv[i].y);
                if (rad <= edgeB + 0.02f) continue;
                outside++;
                if (s1[i] != s2[i]) differ++;
            }
            Check($"QL8s: a slit's reveal is unchanged by the hole scale (beyond the hole's widest reach the flags with sigma and with 1 are equal: {differ} of {outside} differ; present: the slit with the hole reveals {us1} and {us2})",
                  differ == 0 && outside > 0 && us1 > ua && us2 >= us1, $"differ {differ}");
            // the runtime path: BR-Chan's top (panel variant: coverage) with one 5 mm small hole and no tear reveals through ClothMasks with the scale
            var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, true);
            try
            {
                if (Inst(h, br, key) == null) { Check("QL8s [panel]: the top as cloth", false, "none"); return; }
                FrontLine(h, br, key, 0f, 0.3f, 3, out int front);
                var inst = Inst(h, br, key);
                var rp = inst.Sim.Graph.RenderToParticle;
                var sp = inst.SourcePositions;
                int fv = Enumerable.Range(0, rp.Length).FirstOrDefault(x => rp[x] == front);
                long lc0 = ClothMasks.LookCoverages;
                AddHoles(h, br, key, new[] { ((Vector3)sp[fv], r) });
                var c = h.Part.CharaState(br);
                c.CoverageDirty = true; h.Frames(3);
                var up = h.Part.Coverage(br).Upper;
                var row = LookRow(h, br, key);
                Info($"QL8s [panel]: one 5 mm small hole on the top's front (no tear): row {(row == null ? "none" : row.Mark)}, coverage upper {up.State} revealed {up.Revealed} of {up.Vertices}; the look's clause ran {ClothMasks.LookCoverages - lc0} times");
                Check($"QL8s [panel]: through ClothMasks a 5 mm hole on BR-Chan's top still reveals (present: revealed {up.Revealed} > 0, the clause ran)", row != null && up.Revealed > 0 && ClothMasks.LookCoverages > lc0, $"revealed {up.Revealed}");
            }
            finally { h.Dispose(); }
        });
    }
}
