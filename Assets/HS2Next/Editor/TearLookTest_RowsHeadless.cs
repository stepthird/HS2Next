// TearLookTest (Phase 7.3a, package R's rows written by agent Re, 7.7, 9.4, 17.2, 17.3): headless parts LookH_X* (TearLookTest.Run),
// both variants (the plain use at the origin; the panel's «Make cloth» with the root at (0, 10, 0)). Nothing is viewed: every result is a number.
//   QD3   weak spots: BR-Chan's top's definition painted on the back only by the tool's «Weak spots» strokes (StudioOps.UndressWeakSpots: every particle lowered to
//         0, the back half's raised to 255); a medium and a heavy click put every place drawn by the weights (tears, mesh holes, small holes) on a triangle with a
//         painted corner (its weight above 0, spec 9.4); rips and pieces start at openings and are printed only; then every byte lowered to 0: a click places
//         nothing - no operation, no entry, no small hole, the record's NoWeakSpots (the source of the command's warning and the panel's status line)
//         (present: painted vertices >= 100)
//   QU6c  the positive control of QU6 (QU6 itself is TearLookTest_Look.cs's): the new material copies of a rebuild (read at SceneRuntime.CharaBuilt, after the
//         build's writers and the masks hook, before the cloth part's sync re-applies the look) and of a part's reload (a swap's undo; read at
//         SceneRuntime.ContentChanged, raised in the flush's scene step before ClothPart.AfterFlush) carry no mark, and the mark is on them after the apply;
//         a 6.4 float edit: whether it replaced the copies is printed (kept: the mark stays on the same objects, nothing to re-apply)
//   QW4p  (print only; times under load are printed, not judged; spec 17.3 QW4) the look's derivation in the topology commits of a heavy click on BR-Chan's
//         top at «Bold» against the same click's rebuilds (the rows' cut times), the same at the widest values (DMax 1.30), and a load's derivation of a tear
//         of at least 100 splits (scene.save, scene.load)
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
    // ------------------------------------------------------------ QD3

    /// <summary>One «Weak spots» stroke set: <paramref name="particles"/> as points (chunks of the op's 1024), radius 0.01, strength 1; the vertices painted.</summary>
    static int XPaint(Host h, string k, ClothGarmentKey key, IList<int> particles, bool raise, out string error)
    {
        error = null;
        int painted = 0;
        for (int at = 0; at < particles.Count; at += StudioOps.UndressPointsMax)
        {
            var x = Here(h, k, key);   // where the particles are now (a stroke's commit may rebuild the instance)
            var pts = particles.Skip(at).Take(StudioOps.UndressPointsMax).Where(p => p < x.Length).Select(p => x[p]).ToList();
            if (pts.Count < 1) break;
            var r = h.Ops.UndressWeakSpots(k, key.Part, key.Renderer, pts, StudioOps.DrapeRadiusMin, 1f, raise, ExecuteOptions.From(CommandSource.User));
            if (!r.Ok && r.Status != CommandStatus.NoOp) { error = r.Code + " " + r.Message; return painted; }
            if (r.Value is int n) painted += n;
            h.Rt.ApplyNow();
        }
        h.Frames(2);
        return painted;
    }

    /// <summary>The weak-spot bytes the damage reads now (the instance's definition, null: not painted).</summary>
    static byte[] XSpots(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        return inst?.Definition?.WeakSpotsFor(inst.SourceArrays.VertexCount);
    }

    static void LookH_X1_WeakSpots()
    {
        Group("QD3", "weak spots: a definition painted on the back only puts every place the weights draw (tears, mesh holes, small holes) on a painted triangle; all zero: no operation, no entry, the record's line (present: painted vertices >= 100)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    var inst = Inst(h, k, key);
                    if (!Check($"QD3{vt}: the top as cloth (setup)", inst != null, "none")) continue;
                    var g = inst.Sim.Graph;
                    int n = inst.SourceArrays.VertexCount, P = g.ParticleCount;
                    var x0 = Here(h, k, key);
                    var kept = KeptParticles(h, k, key);
                    var (fwd, _) = Axes(h, k);
                    var c = Vector3.zero; int nk = 0;
                    for (int p = 0; p < P; p++) if (kept[p]) { c += x0[p]; nk++; }
                    c /= Math.Max(1, nk);
                    var back = Enumerable.Range(0, P).Where(p => kept[p] && Vector3.Dot(x0[p] - c, fwd) < 0f).ToList();
                    var every = Enumerable.Range(0, P).ToList();
                    int e0 = Entries(h);
                    int lowered = XPaint(h, k, key, every, false, out string err1);
                    int raised = err1 == null ? XPaint(h, k, key, back, true, out err1) : 0;
                    var spots = XSpots(h, k, key);
                    int paintedV = spots?.Count(b => b > 0) ?? 0;
                    // of the painted vertices, those on the back half (their particle; the graph read again: a stroke's commit may rebuild the instance)
                    inst = Inst(h, k, key);
                    if (inst?.Sim == null || inst.Sim.Graph.ParticleCount != P) { Check($"QD3{vt}: the top as cloth after the strokes (setup)", false, $"particles {inst?.Sim?.Graph.ParticleCount} of {P}"); continue; }
                    g = inst.Sim.Graph;
                    var rp = g.RenderToParticle;
                    var backSet = new HashSet<int>(back);
                    // painted vertices by their particle: on the back half; off it but within the stroke's radius (0.01) of a back particle (the brush's reach); farther; no particle
                    int paintedBack = 0, paintedReach = 0, paintedFar = 0, paintedLoose = 0;
                    if (spots != null)
                        for (int v = 0; v < n; v++)
                        {
                            if (spots[v] == 0) continue;
                            int p = v < rp.Length ? rp[v] : -1;
                            if (p < 0 || p >= P) { paintedLoose++; continue; }
                            if (backSet.Contains(p)) { paintedBack++; continue; }
                            bool reach = false;
                            foreach (int bq in back) if ((x0[bq] - x0[p]).sqrMagnitude <= StudioOps.DrapeRadiusMin * StudioOps.DrapeRadiusMin) { reach = true; break; }
                            if (reach) paintedReach++; else paintedFar++;
                        }
                    Info($"QD3{vt}: {P} particles ({nk} kept, {back.Count} on the back half), {n} source vertices; strokes: lowered {lowered}, raised {raised}, entries +{Entries(h) - e0} «{Top(h)}»; " +
                         $"bytes {(spots == null ? "none" : spots.Length.ToString())}, painted (> 0) {paintedV}: on the back half {paintedBack}, within the stroke's radius of it {paintedReach}, farther {paintedFar}, without a particle {paintedLoose}; at 255 {spots?.Count(b => b == 255) ?? 0}");
                    if (!Check($"QD3{vt}: the definition is painted on the back only: every painted vertex's particle on the back half or within the stroke's radius of it (farther {paintedFar}, without a particle {paintedLoose}) (present: painted vertices {paintedV} >= 100)",
                               err1 == null && spots != null && paintedV >= 100 && paintedFar == 0 && paintedLoose == 0, err1 ?? $"painted {paintedV}, farther {paintedFar}, without a particle {paintedLoose}")) continue;
                    foreach (float amount in new[] { ClothDamage.Medium, ClothDamage.Heavy })
                    {
                        // the drawn triangles before the click (the session's start shape: she is still)
                        var gc = Inst(h, k, key).Sim.Graph;
                        var tris = new List<int3>();
                        for (int t = 0; t < gc.Triangles.Length; t++) tris.Add(gc.Triangles[t]);
                        var pv = gc.ParticleVertex.ToArray();
                        x0 = Here(h, k, key);
                        bool Painted(int p) { int v = p < pv.Length ? pv[p] : -1; return v >= 0 && v < spots.Length && spots[v] > 0; }
                        int u0 = Entries(h);
                        var run = DmClick(h, k, key, amount, DmSeedA, out var r, out _);
                        var q = run?.Session?.Quick;
                        Measure($"QD3{vt} at {F(100 * amount, 0)} %: {DmText(q)}; entries +{Entries(h) - u0}");
                        var placed = q?.Ops.Where(o => o.Made && (o.Kind == "tear" || o.Kind == "hole" || o.Kind == "small")).ToList() ?? new List<DrapeQuickOp>();
                        var exempt = q?.Ops.Where(o => o.Made && !(o.Kind == "tear" || o.Kind == "hole" || o.Kind == "small")).Select(o => o.Kind).ToList() ?? new List<string>();
                        int there = 0;
                        var lines = new List<string>();
                        foreach (var o in placed)
                        {
                            float dmin = float.PositiveInfinity;
                            var near = new List<int3>();
                            foreach (var t in tris)
                            {
                                float d = (o.At - ClosestOnTri(o.At, x0[t.x], x0[t.y], x0[t.z])).magnitude;
                                if (d < dmin - 1e-4f) { dmin = d; near.Clear(); near.Add(t); }
                                else if (d <= dmin + 1e-4f) near.Add(t);
                            }
                            bool ok = dmin <= 0.002f && near.Any(t => Painted(t.x) || Painted(t.y) || Painted(t.z));
                            if (ok) there++;
                            if (!ok || lines.Count < 6) lines.Add($"{o.Kind} at {V(o.At)}: {(ok ? "painted" : "NOT PAINTED")} (the nearest drawn triangle {F(dmin, 4)} away, {near.Count} within 1e-4; back side {F(Vector3.Dot(o.At - c, fwd), 3)})");
                        }
                        Info($"QD3{vt} at {F(100 * amount, 0)} %: places {placed.Count} ({string.Join(", ", placed.GroupBy(o => o.Kind).Select(gg => gg.Key + " " + gg.Count()))}), on a painted triangle {there}; printed only (from openings): {string.Join(", ", exempt.GroupBy(s => s).Select(gg => gg.Key + " " + gg.Count()))}; {string.Join("; ", lines)}");
                        Check($"QD3{vt} at {F(100 * amount, 0)} %: every place the weights drew lies on a painted triangle ({there} of {placed.Count}) (present: places {placed.Count} >= 1; painted vertices {paintedV})",
                              r.Ok && run?.ErrorCode == null && placed.Count >= 1 && there == placed.Count, $"{r.Code} {run?.ErrorCode} {run?.Error}");
                        if (run?.Session?.Committed == true) DmUndo(h);
                    }
                    // all zero: every byte lowered (the paint kept as a section of zeros)
                    int lowered2 = XPaint(h, k, key, every, false, out string err2);
                    var zero = XSpots(h, k, key);
                    bool none = zero != null && ClothWeakSpots.TakesNoDamage(zero);
                    if (!Check($"QD3{vt}: all zero (setup: every byte lowered, {lowered2} vertices; the section held {(zero == null ? "no" : zero.Length.ToString())} bytes, max {(zero == null || zero.Length == 0 ? -1 : zero.Max())})", err2 == null && none, err2)) continue;
                    int u1 = Entries(h), ops1 = Inst(h, k, key).TearOperations, holes1 = BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0;
                    var run0 = DmClick(h, k, key, ClothDamage.Heavy, DmSeedA, out var r0, out _);
                    var q0 = run0?.Session?.Quick;
                    Measure($"QD3{vt} all zero at 85 %: {DmText(q0)}; NoWeakSpots {q0?.NoWeakSpots}; entries +{Entries(h) - u1}");
                    Check($"QD3{vt}: all zero: no operation, no entry, no small hole, nothing committed, the record's line (NoWeakSpots {q0?.NoWeakSpots}) (present: the click ran: {(r0.Ok ? "ok" : r0.Code)})",
                          r0.Ok && run0 != null && run0.ErrorCode == null && q0 != null && q0.NoWeakSpots && !(run0.Session?.Committed ?? false) && Entries(h) == u1
                          && Inst(h, k, key).TearOperations == ops1 && (BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0) == holes1,
                          $"committed {run0?.Session?.Committed}, entries +{Entries(h) - u1}, operations {Inst(h, k, key).TearOperations - ops1}, holes {(BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0) - holes1}, {run0?.ErrorCode} {run0?.Error}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ QU6c

    /// <summary>The materials of the renderer named <paramref name="name"/> under the character's root now: those whose shader declares the mark, those marked, the objects.</summary>
    static (int declared, int marked, Material[] mats) XMarkOf(GameObject root, string name)
    {
        if (!root) return (0, 0, null);
        var s = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == name);
        if (!s) return (0, 0, null);
        var ms = s.sharedMaterials;
        int d = 0, m = 0;
        foreach (var mat in ms) { var kw = ClothLook.KeywordOf(mat); if (!kw.isValid) continue; d++; if (mat.IsKeywordEnabled(kw)) m++; }
        return (d, m, ms);
    }

    static void LookH_X2_ReapplyControl()
    {
        Group("QU6c", "QU6's positive control: the new material copies of a rebuild (read at CharaBuilt) and of a part's reload (read at ContentChanged) carry no mark before the look re-applies it, and carry it after; a 6.4 float edit: copies kept or replaced (printed)", () =>
        {
            if (!MarkDeclared) { Warn("QU6c: the garment shaders do not declare _HS2_TEAR in this tree: not checked"); return; }
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (!Check($"QU6c{vt}: the top as cloth (setup)", Inst(h, br, key) != null, "none")) continue;
                    string err = TearAndHole(h, br, key);
                    var smr = SmrOf(h, br, key);
                    var mats0 = smr ? smr.sharedMaterials : null;
                    var (m0, _) = MarkState(smr, null);
                    if (!Check($"QU6c{vt}: the torn top is marked (setup; present: {m0} marked)", err == null && m0 > 0, err)) continue;
                    // a rebuild: chara.change to the same card; the new copies read when the runtime raises CharaBuilt for her
                    (int d, int m, Material[] mats)? atBuilt = null;
                    int builtRaised = 0;
                    Action<CharaRealization> onBuilt = cr =>
                    {
                        if (cr == null || cr.NodeId != br) return;
                        builtRaised++;
                        if (atBuilt == null) atBuilt = XMarkOf(cr.Root, key.Renderer);
                    };
                    h.Rt.CharaBuilt += onBuilt;
                    try
                    {
                        h.Ok(new { cmd = "chara.change", key = br, path = femaleRel, sex = "female" }, "chara.change to the same card");
                        h.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the change");
                        h.Rt.ApplyNow();
                        h.Frames(3);
                    }
                    finally { h.Rt.CharaBuilt -= onBuilt; }
                    h.Until(() => Inst(h, br, key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var smr1 = SmrOf(h, br, key);
                    var (m1, same1) = MarkState(smr1, mats0);
                    var b = atBuilt ?? (0, 0, null);
                    bool newAtBuilt = b.mats != null && mats0 != null && b.mats.All(x => Array.IndexOf(mats0, x) < 0);
                    Check($"QU6c{vt}: a rebuild: the new copies carry no mark at CharaBuilt ({b.m} of {b.d} declaring it marked) and the mark after the apply ({m1}) (present: CharaBuilt raised {builtRaised} time(s), the copies at it new {newAtBuilt}, declaring {b.d} >= 1)",
                          builtRaised >= 1 && b.d >= 1 && b.m == 0 && newAtBuilt && m1 > 0 && !same1 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn,
                          $"at CharaBuilt: declared {b.d}, marked {b.m}, new {newAtBuilt}; after: marked {m1}, row {LookRow(h, br, key)?.Mark ?? "none"}");
                    // a part's reload: the top swapped for another and the swap undone; the copies read when the flush raises ContentChanged for her
                    var mats1 = smr1 ? smr1.sharedMaterials : null;
                    const string path = "coord.clothes.top.item";
                    var list = h.Call(new { cmd = "chara.edit.list", key = br, path, limit = 60, current = true });
                    var rows = (list["rows"] as Newtonsoft.Json.Linq.JArray) ?? (list["result"]?["rows"] as Newtonsoft.Json.Linq.JArray) ?? new Newtonsoft.Json.Linq.JArray();
                    string other = rows.Where(r => r.Value<bool?>("current") != true).Select(r => (string)r["ref"]).FirstOrDefault(r => r != null && r.StartsWith("illusion.hs2#", StringComparison.Ordinal));
                    if (Check($"QU6c{vt}: another top of the base game (setup)", other != null, Short(h.LastText)))
                    {
                        var op = h.Ops.ChangeItem(new[] { br }, "appearance." + path, other, ExecuteOptions.From(CommandSource.User));
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        (int d, int m, Material[] mats)? atContent = null;
                        int contentRaised = 0;
                        Action<NodeRealization> onContent = nr =>
                        {
                            if (nr == null || nr.NodeId != br) return;
                            contentRaised++;
                            var root = h.Rt.FindChara(br)?.Root;
                            var now = XMarkOf(root, key.Renderer);
                            if (atContent == null && now.mats != null) atContent = now;
                        };
                        h.Rt.ContentChanged += onContent;
                        CommandResult u;
                        try
                        {
                            u = h.Session.Commands.Undo();
                            h.Rt.ApplyNow();
                            h.Frames(3);
                        }
                        finally { h.Rt.ContentChanged -= onContent; }
                        h.Until(() => Inst(h, br, key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var smr2 = SmrOf(h, br, key);
                        var (m2, same2) = MarkState(smr2, mats1);
                        var cc = atContent ?? (0, 0, null);
                        bool newAtContent = cc.mats != null && mats1 != null && cc.mats.All(x => Array.IndexOf(mats1, x) < 0);
                        Check($"QU6c{vt}: a part's reload (the swap's undo): the new copies carry no mark at ContentChanged ({cc.m} of {cc.d} marked) and the mark after the apply ({m2}) (present: ContentChanged raised {contentRaised} time(s), the copies at it new {newAtContent}, declaring {cc.d} >= 1)",
                              op?.Ok == true && u.Ok && contentRaised >= 1 && cc.d >= 1 && cc.m == 0 && newAtContent && m2 > 0 && !same2 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn,
                              $"swap {op?.Code ?? "ok"}, undo {u.Code ?? "ok"}; at ContentChanged: declared {cc.d}, marked {cc.m}, new {newAtContent}; after: marked {m2}, row {LookRow(h, br, key)?.Mark ?? "none"}");
                    }
                    // a 6.4 edit (QU6's float of the top's first marked material): are the copies replaced?
                    var smr3 = SmrOf(h, br, key);
                    var mats3 = smr3 ? smr3.sharedMaterials : null;
                    var mat = smr3 ? smr3.sharedMaterials.FirstOrDefault(m => ClothLook.KeywordOf(m).isValid) : null;
                    string prop = null;
                    if (mat)
                        for (int i = 0; i < mat.shader.GetPropertyCount() && prop == null; i++)
                        {
                            var t = mat.shader.GetPropertyType(i);
                            string nm = mat.shader.GetPropertyName(i);
                            if ((t == UnityEngine.Rendering.ShaderPropertyType.Float || t == UnityEngine.Rendering.ShaderPropertyType.Range) && !ClothLook.IsLookProperty(nm) && nm.StartsWith("_", StringComparison.Ordinal) && !nm.StartsWith("_alpha", StringComparison.Ordinal)) prop = nm;
                        }
                    if (Check($"QU6c{vt}: a float property for a 6.4 edit (setup)", prop != null, mat ? mat.shader.name : "no material"))
                    {
                        string matName = mat.name.Replace(" (Instance)", "");
                        float v0 = mat.GetFloat(prop);
                        long w0 = ClothLook.MarkWrites;
                        var me = h.Ops.SetMaterial(MaterialEditTarget.Clothes(br, 0), MaterialEditRequest.Float(matName, prop.Substring(1), v0 + 0.01f), ExecuteOptions.From(CommandSource.User));
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        var smr4 = SmrOf(h, br, key);
                        var (m4, same4) = MarkState(smr4, mats3);
                        Info($"QU6c{vt}: a 6.4 edit ({prop} of {matName}, {(me.Ok ? "ok" : me.Code)}): the copies {(same4 ? "KEPT (the same objects: the mark stays on them; no new copy to read before the hook)" : "REPLACED (new objects)")}, marked after {m4}, the look's mark writes in the edit {ClothLook.MarkWrites - w0}");
                        Check($"QU6c{vt}: a 6.4 edit: the mark is on after it ({m4}) (present: the edit {(me.Ok ? "ran" : "refused")}, copies {(same4 ? "kept" : "replaced")})", me.Ok && m4 > 0, me.Code + " " + me.Message);
                    }
                }
                finally { h.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ QW4p

    /// <summary>A click as DmClick (the panel's budget path, by real time), every frame's look derivation read (the row's DeriveMs when its count of derivations moved).</summary>
    static DrapeRun XClick(Host h, string k, ClothGarmentKey key, float amount, uint seed, List<double> derives)
    {
        TearValues(h, k, key, new { damage = amount });
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = h.Ops.UndressQuickTear(k, key.Part, key.Renderer, seed, false, ExecuteOptions.From(CommandSource.User));
        var run = r.Ok ? r.Value as DrapeRun : null;
        int seen = h.Part.CharaState(k)?.Look?.RowOf(key)?.Derivations ?? 0;
        void Read()
        {
            var row = h.Part.CharaState(k)?.Look?.RowOf(key);
            if (row != null && row.Derivations != seen) { derives.Add(row.DeriveMs); seen = row.Derivations; }
        }
        while (run != null && !run.Done && sw.Elapsed.TotalSeconds < 180)
        {
            h.App.Frame(Dt);
            Read();
            System.Threading.Thread.Sleep(1);
        }
        h.Rt.ApplyNow();
        Read();
        h.Frames(2);
        Read();
        return run;
    }

    static string XStats(IList<double> v)
    {
        if (v == null || v.Count == 0) return "none";
        var s = v.OrderBy(x => x).ToList();
        return $"n {s.Count}, median {F(s[s.Count / 2], 2)} ms, max {F(s[s.Count - 1], 2)} ms";
    }

    static void LookH_X3_DeriveTimes()
    {
        Group("QW4p", "(print only, times under load) the look's derivation in a heavy click's topology commits on BR-Chan's top at «Bold» against the click's rebuilds, the same at the widest values (DMax 1.30), and a load's derivation of a tear of at least 100 splits", () =>
        {
            foreach (bool panel in Variants)
                foreach (bool widest in new[] { false, true })
                {
                    string vt = Vt(panel);
                    var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (!Check($"QW4p{vt}: the top as cloth (setup)", Inst(h, k, key) != null, "none")) continue;
                        string why = widest ? LookValues(h, k, key, new { frayWidth = ClothValues.MaxFrayWidth, ragged = ClothValues.MaxRagged, edgeBand = ClothValues.MaxEdgeBand }) : null;
                        var derives = new List<double>();
                        string load = Load();
                        var run = XClick(h, k, key, ClothDamage.Heavy, DmSeedA, derives);
                        var q = run?.Session?.Quick;
                        var row = LookRow(h, k, key);
                        var cuts = q?.Ops.Where(o => o.Made && o.CutMs > 0).Select(o => o.CutMs).ToList() ?? new List<double>();
                        double medD = derives.Count > 0 ? derives.OrderBy(x => x).ElementAt(derives.Count / 2) : double.NaN;
                        double medC = cuts.Count > 0 ? cuts.OrderBy(x => x).ElementAt(cuts.Count / 2) : double.NaN;
                        Measure($"QW4p{vt} {(widest ? "the widest values" : "«Bold»")} (print; {load}): the reach DMax {F(row?.Values?.DMax ?? -1f, 3)} (written for {F(row?.Reach ?? -1f, 3)}), d < far on {row?.Reached} vertices; " +
                                $"the derivations over the click {XStats(derives)}; the rows' rebuilds (cut times) {XStats(cuts)}; median derivation / median rebuild {F(medD / medC, 3)} (bar: <= {(widest ? "1" : "1/2")} of the same frame's rebuild, read by T quiet); " +
                                $"{(why == null ? "" : "values refused: " + why + "; ")}{DmText(q)}");
                        Check($"QW4p{vt} {(widest ? "widest" : "«Bold»")}: printed (present: derivations {derives.Count} >= 1, rebuilds {cuts.Count} >= 1)", why == null && run?.ErrorCode == null && derives.Count >= 1 && cuts.Count >= 1,
                              $"{why} {run?.ErrorCode} {run?.Error}");
                    }
                    finally { h.Dispose(); }
                }
            // a load's derivation: «Tear» strokes across her top's back until the splits reach 100 (at most 12 strokes of 1.8 units), saved, loaded
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (!Check($"QW4p{vt}: the top as cloth (setup, the load)", Inst(h, k, key) != null, "none")) continue;
                    var user = ExecuteOptions.From(CommandSource.User);
                    int splits = 0, added = 0, strokes = 0;
                    string err = null;
                    var x = Here(h, k, key);
                    var kept = KeptParticles(h, k, key);
                    var (fwd, right) = Axes(h, k);
                    int bp = BackParticle(h, k, key, x);
                    for (int s = 0; s < 12 && splits < 100; s++)
                    {
                        x = Here(h, k, key);
                        kept = KeptParticles(h, k, key);
                        var mid = x[bp] + Vector3.up * (0.12f * (s - 5.5f));
                        var line = SurfaceLine(x, kept, mid - right * 0.9f, mid + right * 0.9f, 16);
                        var run = Wait(h, h.Ops.UndressTear(k, key.Part, key.Renderer, line, null, user), "tear " + s);
                        strokes++;
                        if (run.ErrorCode != null) { err = run.ErrorCode + " " + run.Error; break; }
                        splits += run.Session?.Splits ?? 0;
                        added += run.Session?.Added ?? 0;
                    }
                    int ops = Inst(h, k, key)?.TearOperations ?? 0;
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "qw4p_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "scene.save")["path"];
                    string load = Load();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Rt.ApplyNow();
                    double loadMs = sw.Elapsed.TotalMilliseconds;
                    h.Frames(2);
                    string k2 = OnlyChara(h) ?? k;
                    h.Until(() => Inst(h, k2, key)?.Sim != null && h.Part.Busy(k2) == ClothBusy.None, 60);
                    h.Rt.ApplyNow();
                    var row = LookRow(h, k2, key);
                    Measure($"QW4p{vt} a load (print; {load}): {strokes} strokes, {ops} operations, {splits} splits, {added} added vertices; scene.load + apply {F(loadMs, 0)} ms; the look's derivation at the load {F(row?.DeriveMs ?? -1, 2)} ms " +
                            $"(derivations {row?.Derivations}, d < far on {row?.Reached}; bar <= 5 ms, read by T quiet){(err == null ? "" : "; stopped: " + err)}");
                    Check($"QW4p{vt}: the load printed (present: splits {splits} >= 100, the loaded row derived {row?.Derivations ?? 0} >= 1)", err == null && splits >= 100 && row != null && row.Derivations >= 1, err ?? $"splits {splits}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
