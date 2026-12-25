// UndressTest: OB8, a piece taken off (spec 8.6, 7.5; the lead's design ruling 10:5x), in both variants. The fixture (the lead's): an open cut line from
// boundary to boundary - a "V" at the hem of BR-Chan's bottom (a point on the hem's edge given slightly below it, a point about 0.4 units up inside the cloth, a
// point on the hem's edge about 0.5 along) - and Present: Pieces holds a piece of the main island with at least 10 particles.
//   OB8  cloth.takeoff with piece (StudioOps, item true: headless no item with "the item needs the graphics device"): one entry «Take off», no state change; the
//        drape's log gains one operation of kind remove holding exactly the piece's live triangles; the garment's drawn triangles are what the new drape says
//        (the full lists put back after stage D); undo gives the drape and log bit-equal to before, the vertex and drawn triangle counts; redo the ones after;
//        both orders: taken off where the piece hangs, and after «Let it fall» (the fall then ends at once by the mean-height rule); a cancel before stage D
//        leaves the drawn triangle count as before
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>The drawn triangles of an instance's copy now (every submesh's index count / 3).</summary>
    static int Drawn(ClothInstance i)
    {
        if (i == null || !i.Copy) return -1;
        long n = 0;
        for (int s = 0; s < i.Copy.subMeshCount; s++) n += i.Copy.GetIndexCount(s);
        return (int)(n / 3);
    }

    /// <summary>What the instance's drape says it draws (the lead's 12:35 (3)): the torn mesh's index lists less the instance's removed source triangles
    /// (the flaps «Make cloth» removed), doubled for a double-sided copy; -1 without a torn mesh.</summary>
    static int DrawnSays(ClothInstance i)
    {
        var t = i?.Torn;
        if (t == null) return -1;
        int n = 0;
        for (int s = 0; s < t.SubMeshCount; s++) n += t.SubMeshIndices(s, i.RemovedSource).Length / 3;
        return n * (i.Doubled ? 2 : 1);
    }

    /// <summary>The V cut at the bottom's hem (the lead's fixture); the given points.</summary>
    static List<Vector3> HemV(Host h, string k, ClothGarmentKey key)
    {
        var x = Here(h, k, key);
        var kc = KeptParticles(h, k, key);
        var (fwd, right) = Axes(h, k);
        float lo = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++) if (kc[i]) lo = Math.Min(lo, x[i].y);
        // the hem's front: the kept particles within 0.15 of the lowest, the one farthest forward
        int f = -1;
        float bf = float.NegativeInfinity;
        for (int i = 0; i < x.Length; i++) { if (!kc[i] || x[i].y > lo + 0.15f) continue; float d = Vector3.Dot(x[i], fwd); if (d > bf) { bf = d; f = i; } }
        Vector3 Hem(Vector3 near)
        {
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int i = 0; i < x.Length; i++) { if (!kc[i] || x[i].y > lo + 0.15f) continue; float d = Vector3.Distance(x[i], near); if (d < bd) { bd = d; best = i; } }
            return best >= 0 ? x[best] : near;
        }
        var a = Hem(x[f] - right * 0.25f);
        var c = Hem(x[f] + right * 0.25f);
        var mid = (a + c) * 0.5f + Vector3.up * 0.4f;
        int m = NearestKeptIndex(x, kc, mid);
        return new List<Vector3> { a - Vector3.up * 0.05f, x[m], c - Vector3.up * 0.05f };
    }

    /// <summary>
    /// OB8g (graphics; the lead's 10:5x): the piece's item. (a) A take-off of the piece with a proof stage D (the shape C's has: the capture of this frame by
    /// 6.8's bake route, nothing stored): at D the copy draws exactly the piece's triangles, the capture equals the copy (vertices, triangles), the stage D input
    /// holds the remove operation; after it the garment draws all its triangles again (the lists put back). (b) StudioOps' take-off of the piece with the item:
    /// one entry «Take off», the item's triangles are the piece's triangles at D, the garment draws what its new drape says; undo removes the item and puts the
    /// piece back, redo makes them again.
    /// </summary>
    static void Render_L_Piece()
    {
        Group("OB8g", "a piece's item (graphics): at stage D the copy draws the piece alone and the capture equals it; the item holds the piece's triangles; the rest stays; undo / redo", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var cut = Wait(h, h.Ops.UndressCut(br, "clothes:bottom", key.Renderer, "line", HemV(h, br, key), o: ExecuteOptions.From(CommandSource.User)), "the V cut");
                    var big = (h.Part.Pieces(br, key) ?? new List<DrapePiece>()).OrderByDescending(p => p.Particles).FirstOrDefault();
                    if (!Check($"OB8g{vt}: present: the V cut made a piece of at least 10 particles", cut.ErrorCode == null && big != null && big.Particles >= 10, $"largest {big?.Particles}")) continue;
                    var inst = Inst(h, br, key);
                    int drawn0 = Drawn(inst);
                    // (a) the proof stage D
                    int atD = -1, kinds = -1;
                    bool capEq = false;
                    string capInfo = "no capture";
                    var run = h.Part.TakeOff(br, new TakeOffBegin
                    {
                        Part = "clothes:bottom", Piece = big.Index, Renderer = key.Renderer,
                        StageD = f =>
                        {
                            var i = Inst(h, br, key);
                            atD = Drawn(i);
                            kinds = f.Drapes.TryGetValue(key, out var dd) ? (int)(dd.Tear?.Operations.LastOrDefault()?.Kind ?? 0) : -1;
                            var job = BakeJob.OfChara(h.Rt.FindChara(br), new BakeOptions { Parts = new List<string> { "clothes1" } });
                            try
                            {
                                var b = job.Capture.Bake;
                                int ri = b.Renderers.FindIndex(x => x.Node >= 0 && x.Node < b.Nodes.Count && b.Nodes[x.Node].Name == i.Smr.name && x.Mesh >= 0);
                                var md = ri >= 0 ? b.Meshes[b.Renderers[ri].Mesh].Data : null;
                                var copy = i.Copy;
                                bool v = md != null && md.V.SequenceEqual(copy.vertices);
                                bool tri = md != null && md.Idx.Length == copy.subMeshCount && Enumerable.Range(0, copy.subMeshCount).All(s => md.Idx[s].SequenceEqual(copy.GetTriangles(s)));
                                capEq = v && tri;
                                capInfo = $"capture renderers {b.Renderers.Count}, route {md?.Route}, vertices equal {v}, triangles equal {tri}";
                            }
                            finally { job.Dispose(); }
                            return OpResult.Success();
                        },
                    });
                    h.Until(() => run.Done, 180);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    int after = Drawn(Inst(h, br, key));
                    int pieceTris = big.Triangles * (inst.Doubled ? 2 : 1);
                    Info($"OB8g{vt} (a): {run.ErrorCode ?? "ok"}; drawn {drawn0}, at D {atD} (the piece's {pieceTris}), after {after}; the remove kind {kinds}; {capInfo}");
                    Check($"OB8g{vt}: at stage D the copy draws exactly the piece's triangles and the capture equals the copy; D's input holds the remove operation; after it the garment draws all its triangles again",
                          run.ErrorCode == null && atD == pieceTris && capEq && kinds == ClothTearOp.KindRemove && after == drawn0, $"at D {atD} vs {pieceTris}, capture {capEq}, kind {kinds}, after {after} vs {drawn0}");
                    // (b) the take-off with the item
                    int e0 = Entries(h);
                    var res = h.Ops.UndressTakeOff(br, "clothes:bottom", key.Renderer, true, null, big.Index, false, null, ExecuteOptions.From(CommandSource.User));
                    string err = RunErr(h, res, "the piece's take-off");
                    var made = (res.Value as TakeOffRun)?.Result?.StageD?.Value as TakeOffMade;
                    var item = made?.Item != null ? h.Rt.FindItem(made.Item) : null;
                    // the item's triangles: its renderers but 6.8's inside copies ("<renderer>~inside": a part bake's reversed copy 1 mm inside); every renderer
                    // printed; the holder must hold exactly the piece's renderer and its inside twin with the same triangles (the twin is not silently ignored)
                    int itemTris = -1, insideTris = -1;
                    var itemRends = new List<(string name, int tris)>();
                    if (item?.Holder)
                    {
                        foreach (var mf in item.Holder.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) itemRends.Add((mf.gameObject.name, mf.sharedMesh.triangles.Length / 3));
                        foreach (var sm in item.Holder.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sm.sharedMesh) itemRends.Add((sm.gameObject.name, sm.sharedMesh.triangles.Length / 3));
                        itemTris = itemRends.Where(x => !x.name.EndsWith(BakeInsides.Suffix, StringComparison.Ordinal)).Sum(x => x.tris);
                        insideTris = itemRends.Where(x => x.name.EndsWith(BakeInsides.Suffix, StringComparison.Ordinal)).Sum(x => x.tris);
                    }
                    string itemList = string.Join(", ", itemRends.Select(x => x.name + " " + x.tris));
                    bool twins = itemRends.Count == 2 && itemRends.Count(x => x.name == key.Renderer) == 1 && itemRends.Count(x => x.name == key.Renderer + BakeInsides.Suffix) == 1
                                 && insideTris == itemTris;
                    var i1 = Inst(h, br, key);
                    int drawnSays = DrawnSays(i1);
                    var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
                    var u = h.Session.Commands.Undo();
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    bool itemGone = made?.Item == null || h.Rt.Model.Find(made.Item) == null;
                    int drawnUndo = Drawn(Inst(h, br, key));
                    var rd = h.Session.Commands.Redo();
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    bool itemBack = made?.Item != null && h.Rt.Model.Find(made.Item) != null;
                    Info($"OB8g{vt} (b): {err ?? "ok"}; item {made?.Item ?? "null"} \"{made?.Unavailable}\" with {itemTris} triangles (its renderers: {itemList}); drawn after {Drawn(i1)} (the drape says {drawnSays}); entries [{string.Join(", ", labels)}]; undo {u.Code ?? "ok"}: item gone {itemGone}, drawn {drawnUndo} vs {drawn0}; redo {rd.Code ?? "ok"}: item back {itemBack}");
                    Check($"OB8g{vt}: one entry «Take off»; the item holds the piece's triangles (as the copy drew them at D) in the piece's renderer and its 6.8 inside twin (\"~inside\", the same triangles); the garment draws what its new drape says; undo removes the item and puts the piece back, redo makes them",
                          err == null && labels.Count == 1 && labels[0] == StudioOps.Labels.ClothTakeOff && item != null && itemTris == atD && twins && Drawn(i1) == drawnSays && u.Ok && itemGone && drawnUndo == drawn0 && rd.Ok && itemBack,
                          $"{err}; item {made?.Item}, triangles {itemTris} vs {atD}, renderers [{itemList}] (the twin {twins}, inside {insideTris}), drawn {Drawn(i1)} vs {drawnSays}, undo {itemGone}/{drawnUndo}, redo {itemBack}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    static void Headless_L_Piece()
    {
        Group("OB8", "a piece taken off: its own item (headless: none, the graphics device), a remove operation of its triangles, one entry; undo / redo; both orders; a cancel", () =>
        {
            foreach (bool panel in Variants)
            foreach (bool fellFirst in new[] { false, true })
            {
                string vt = Vt(panel) + (fellFirst ? " [after «Let it fall»]" : " [where it hangs]");
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var given = HemV(h, br, key);
                    var cut = Wait(h, h.Ops.UndressCut(br, "clothes:bottom", key.Renderer, "line", given, o: ExecuteOptions.From(CommandSource.User)), "the V cut");
                    var inst = Inst(h, br, key);
                    var pieces = h.Part.Pieces(br, key) ?? new List<DrapePiece>();
                    var g = inst.Sim.Graph;
                    var islandSize = new Dictionary<int, int>();
                    for (int i = 0; i < g.ParticleCount; i++) if (g.Island[i] >= 0) islandSize[g.Island[i]] = islandSize.TryGetValue(g.Island[i], out int c0) ? c0 + 1 : 1;
                    var big = pieces.OrderByDescending(p => p.Particles).FirstOrDefault();
                    Info($"OB8{vt}: the V cut {cut.ErrorCode ?? "ok"}: given {string.Join(" ", given.Select(p => V(p)))}; clipped {cut.Session?.Clipped}, added {cut.Session?.Added}, pieces {cut.Session?.Pieces}; Pieces [{string.Join(", ", pieces.Select(p => p.Index + ": " + p.Particles + " particles, " + p.Triangles + " triangles"))}]; {inst.LastTearStats}");
                    if (!Check($"OB8{vt}: present: the V cut made a piece of at least 10 particles", cut.ErrorCode == null && big != null && big.Particles >= 10, $"pieces {pieces.Count}, largest {big?.Particles}")) continue;
                    if (fellFirst)
                    {
                        var fall = h.Part.Settle(br, new[] { key }, null, ExecuteOptions.From(CommandSource.User));
                        h.Until(() => fall.Done, 180);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        Info($"OB8{vt}: «Let it fall» {fall.ErrorCode ?? "ok"}");
                        pieces = h.Part.Pieces(br, key) ?? new List<DrapePiece>();
                        big = pieces.OrderByDescending(p => p.Particles).FirstOrDefault();
                        if (big == null) { Check($"OB8{vt}: the piece after the fall", false, "none"); continue; }
                    }
                    inst = Inst(h, br, key);
                    var pieceParticles = new HashSet<int>(inst.PieceSets[big.Index]);
                    var rp = inst.Sim.Graph.RenderToParticle;
                    var t = inst.Torn;
                    var pieceTris = new List<int>();
                    for (int k = 0; k < t.TriangleTotal; k++)
                        if (t.IsAlive(k) && Enumerable.Range(0, 3).All(cc => { int v = t.Corner(k, cc); return v >= 0 && v < rp.Length && pieceParticles.Contains(rp[v]); })) pieceTris.Add(k);
                    var dBefore = DrapeOf(h, br, key);
                    string nBefore = DrapeName(h, br, key);
                    int ops0 = inst.TearOperations, verts0 = inst.Copy.vertexCount, drawn0 = Drawn(inst), live0 = t.LiveTriangles;
                    int state0 = ClothesStates(h, br)[1];
                    // a cancel during the fall (before stage D): nothing changes
                    var cres = h.Ops.UndressTakeOff(br, "clothes:bottom", key.Renderer, true, null, big.Index, false, null, ExecuteOptions.From(CommandSource.User));
                    var crun = cres.Value as TakeOffRun;
                    bool cancelledBeforeD = false;
                    if (crun != null)
                    {
                        h.Until(() => crun.Done || crun.Result.FallSteps >= 3, 30);
                        if (!crun.Done) { h.Part.CancelSession(br); cancelledBeforeD = true; }
                        h.Until(() => crun.Done, 30);
                    }
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var ic = Inst(h, br, key);
                    Check($"OB8{vt}: a cancel before stage D: no entry, the drape and the drawn triangles as before (present: the fall had begun)",
                          cres.Ok && cancelledBeforeD && crun.ErrorCode == ClothPart.Unavailable && DrapeName(h, br, key) == nBefore && Drawn(ic) == drawn0 && ic.TearOperations == ops0,
                          $"started {cres.Ok} {cres.Code}, cancelled before D {cancelledBeforeD}, run {crun?.ErrorCode} {crun?.Error}, drawn {Drawn(ic)} vs {drawn0}");
                    // the take-off of the piece
                    int e0 = Entries(h);
                    var res = h.Ops.UndressTakeOff(br, "clothes:bottom", key.Renderer, true, null, big.Index, false, null, ExecuteOptions.From(CommandSource.User));
                    string err = RunErr(h, res, "the piece's take-off");
                    var run = res.Value as TakeOffRun;
                    var r = run?.Result;
                    var made = r?.StageD?.Value as TakeOffMade;
                    var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
                    var inst1 = Inst(h, br, key);
                    var d1 = DrapeOf(h, br, key);
                    var last = d1?.Tear?.Operations.LastOrDefault();
                    var removed = last?.Triangles?.Select(tc => tc.Triangle).OrderBy(x => x).ToList() ?? new List<int>();
                    int drawnSays = DrawnSays(inst1);
                    string n1 = DrapeName(h, br, key);
                    Info($"OB8{vt}: {err ?? "ok"}; steps {r?.SlideSteps} / {r?.LiftSteps} / {r?.FallSteps} (fall {r?.Instances.FirstOrDefault()?.FallFrom} -> {r?.Instances.FirstOrDefault()?.FallTo}, settled {r?.Settled}), renderers [{string.Join(", ", r?.Renderers ?? new List<string>())}], left out [{string.Join(", ", r?.LeftOut ?? new List<string>())}]; item {made?.Item ?? "null"} \"{made?.Unavailable}\", states {made?.States.Count}; entries [{string.Join(", ", labels)}]; " +
                         $"the piece {pieceParticles.Count} particles, {pieceTris.Count} live triangles; log {ops0} -> {inst1?.TearOperations} (last kind {last?.Kind}, {removed.Count} removals); live {live0} -> {inst1?.Torn?.LiveTriangles}; drawn {drawn0} -> {Drawn(inst1)} (the drape says {drawnSays}); copy vertices {verts0} -> {inst1?.Copy.vertexCount}");
                    Check($"OB8{vt}: a piece's take-off leaves nothing out (the part stays worn; leftOut empty)", r != null && r.LeftOut.Count == 0, string.Join(", ", r?.LeftOut ?? new List<string>()));
                    if (fellFirst) Check($"OB8{vt}: after «Let it fall» the take-off's fall ended at once by the mean-height rule (<= 31 steps, settled)", r != null && r.FallSteps <= 31 && r.Settled, $"fall {r?.FallSteps}, settled {r?.Settled}");
                    Check($"OB8{vt}: one entry «Take off», no state change, no item headless (\"the item needs the graphics device\"); the log gains one remove operation holding exactly the piece's live triangles; the drawn triangles are what the new drape says, the piece's gone (present: the piece's triangles {pieceTris.Count} > 0)",
                          err == null && labels.Count == 1 && labels[0] == StudioOps.Labels.ClothTakeOff && ClothesStates(h, br)[1] == state0 && made != null && made.Item == null && (made.Unavailable ?? "").Contains("graphics device") && made.States.Count == 0 &&
                          inst1 != null && inst1.TearOperations == ops0 + 1 && last?.Kind == ClothTearOp.KindRemove && removed.SequenceEqual(pieceTris) && pieceTris.Count > 0 &&
                          inst1.Torn.LiveTriangles == live0 - pieceTris.Count && Drawn(inst1) == drawnSays && drawnSays >= 0 && pieceTris.All(k => !inst1.Torn.IsAlive(k)),
                          $"{err}; entries [{string.Join(", ", labels)}], ops {inst1?.TearOperations}, last {last?.Kind}, removals {removed.Count} vs {pieceTris.Count}, drawn {Drawn(inst1)} vs {drawnSays}");
                    var u = h.Session.Commands.Undo();
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    // the undo's numbers now, before the redo (the instance is one object, rebuilt in place: read after the redo it shows the redone state)
                    var iu = Inst(h, br, key);
                    var du = DrapeOf(h, br, key);
                    bool same = du != null && dBefore != null && ClothBlobs.WriteDrape(du).SequenceEqual(ClothBlobs.WriteDrape(dBefore));
                    string nUndo = DrapeName(h, br, key);
                    int opsUndo = iu?.TearOperations ?? -1, vertsUndo = iu != null && iu.Copy ? iu.Copy.vertexCount : -1, drawnUndo = Drawn(iu);
                    var rd = h.Session.Commands.Redo();
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    var ir = Inst(h, br, key);
                    string nRedo = DrapeName(h, br, key);
                    int opsRedo = ir?.TearOperations ?? -1, drawnRedo = Drawn(ir);
                    Check($"OB8{vt}: undo puts the piece back (the drape and its log bit-equal to before, the copy's vertices and drawn triangles); redo takes it off again",
                          u.Ok && same && nUndo == nBefore && opsUndo == ops0 && vertsUndo == verts0 && drawnUndo == drawn0 && rd.Ok && nRedo == n1 && opsRedo == ops0 + 1 && drawnRedo == drawnSays,
                          $"undo {u.Code ?? "ok"}: drape bits {same}, name as before {nUndo == nBefore}, ops {opsUndo} vs {ops0}, vertices {vertsUndo} vs {verts0}, drawn {drawnUndo} vs {drawn0}; redo {rd.Code ?? "ok"}: name as after {nRedo == n1}, ops {opsRedo}, drawn {drawnRedo} vs {drawnSays}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
