// TearLookTest.render (Phase 7.3a, package R's rows written by agent Re, 15.4, 17.2): graphics parts LookR_X1 (QB2, QB3; QL6 and QL1h are in TearLookTest_RowsPass.cs) (TearLookTest.RunRender,
// -syncShaders, the production URP asset), images in memory only and judged by numbers; nothing is written as an image. Both variants (the plain use at the origin;
// the panel's «Make cloth» with the root at (0, 10, 0)).
//   QB2  a torn, frayed top taken off (7.3's take-off) is an item with the look (the bake's record: the 12 values and the holes; its materials marked; its mesh with
//        channel 6); a loose piece (7.3's OT8 octagon cut on her back, the lead's ruling after the 23:54 result) taken off is an item with the look too, its
//        channel 6 the garment's own (every piece vertex's rest xyz and distance found among the copy's) (from Rd's draft TearLookTest_Items.draft.txt)
//   QB3  a cut (6.8's Cutter, cut.make with a plane marker through the middle) of a frayed baked item: its pieces keep the look record and the mark (each piece's
//        renderers read from its own prototype, the lead's ruling after the 23:54 result), and channel 6 stays continuous: every new vertex the cut made is the
//        lerp of its source edge's two ends at its t (rest xyz and d, residual <= 1e-5; the lead's ruling after QPR8 - the first metric, the largest distance
//        step over edges with no end at the far value, counted half of an item edge whose other end is at the far value, and is printed as information)
//        (present: pieces >= 2, each with new vertices)
//   QPR8 probe, print only (the lead's ruling after QB3's 00:35 result): the frayed renderer's pieces' edges whose distance step is over 0.5, by kind, the worst
//        three, the new vertices against their source edges, d against the far value and DMax
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class UndressTest
{
    // ------------------------------------------------------------ QB2, QB3 helpers (Rd's draft)

    /// <summary>An item's renderer named <paramref name="rn"/>: the prototype's look record, the renderer and its marked materials.</summary>
    static (BakeData.RendData rd, Renderer r, int marked) XItemLook(Host h, string item, string rn)
    {
        var it = item == null ? null : h.Rt.FindItem(item);
        var proto = it == null ? null : BakeCache.PrototypeOf(it);
        BakeData.RendData rd = null;
        if (proto != null)
        {
            var b = proto.Bake;
            int ri = b.Renderers.FindIndex(q => q.Node >= 0 && q.Node < b.Nodes.Count && b.Nodes[q.Node].Name == rn && q.Mesh >= 0);
            rd = ri >= 0 ? b.Renderers[ri] : null;
        }
        var r = it?.Instance ? it.Instance.GetComponentsInChildren<Renderer>(true).FirstOrDefault(s => s.name == rn) : null;
        int marked = r ? r.sharedMaterials.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); }) : 0;
        return (rd, r, marked);
    }

    static Mesh XMeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r ? r.GetComponent<MeshFilter>()?.sharedMesh : null;

    static bool XSameValues(float[] a, float[] b) => a != null && b != null && a.Length == b.Length && Enumerable.Range(0, a.Length).All(i => BitConverter.SingleToInt32Bits(a[i]) == BitConverter.SingleToInt32Bits(b[i]));

    static string XWords(float[] v) => v == null ? "none" : string.Join(", ", v.Select(x => G(x)));

    /// <summary>The vertices of <paramref name="piece"/>'s channel 6 that are not among <paramref name="whole"/>'s (rest xyz and distance, bit for bit).</summary>
    static int XNotAmong(float[] piece, float[] whole)
    {
        if (piece == null || whole == null) return -1;
        var set = new HashSet<(int, int, int, int)>();
        for (int v = 0; v + 3 < whole.Length; v += 4)
            set.Add((BitConverter.SingleToInt32Bits(whole[v]), BitConverter.SingleToInt32Bits(whole[v + 1]), BitConverter.SingleToInt32Bits(whole[v + 2]), BitConverter.SingleToInt32Bits(whole[v + 3])));
        int n = 0;
        for (int v = 0; v + 3 < piece.Length; v += 4)
            if (!set.Contains((BitConverter.SingleToInt32Bits(piece[v]), BitConverter.SingleToInt32Bits(piece[v + 1]), BitConverter.SingleToInt32Bits(piece[v + 2]), BitConverter.SingleToInt32Bits(piece[v + 3])))) n++;
        return n;
    }

    /// <summary>(QB3) Over a mesh's triangle edges: the longest rest-space length (channel 6's xyz) and the largest step of the distance (w), distances below
    /// <paramref name="far"/> only (the far value is a constant, not a distance).</summary>
    static (double rest, double step) XSpans(Mesh m, float far)
    {
        var c = Channel6(m);
        if (c == null) return (-1, -1);
        var t = m.triangles;
        double rest = 0, step = 0;
        for (int i = 0; i + 2 < t.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = t[i + e], b = t[i + (e + 1) % 3];
                double dx = c[4 * a] - c[4 * b], dy = c[4 * a + 1] - c[4 * b + 1], dz = c[4 * a + 2] - c[4 * b + 2];
                rest = Math.Max(rest, Math.Sqrt(dx * dx + dy * dy + dz * dz));
                if (c[4 * a + 3] < far && c[4 * b + 3] < far) step = Math.Max(step, Math.Abs(c[4 * a + 3] - c[4 * b + 3]));
            }
        return (rest, step);
    }

    /// <summary>(QB2's loose piece, the lead's ruling) 7.3's OT8 closed cut: an octagon of radius OctR about the kept particle farthest back at the garment's mean
    /// height, its points moved onto that island's kept triangles, closed, cut through the session (one entry «Cut cloth»).</summary>
    static DrapeRun XOctagonCut(Host h, string k, ClothGarmentKey key)
    {
        var x = Here(h, k, key);
        var (fwd, _) = Axes(h, k);
        var kc = KeptParticles(h, k, key);
        var mc = Vector3.zero;
        int nmc = 0;
        for (int i = 0; i < x.Length; i++) if (kc[i]) { mc += x[i]; nmc++; }
        mc /= Math.Max(1, nmc);
        int c = 0;
        float best = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - mc.y) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f < best) { best = f; c = i; } }
        var at = x[c];
        var g0 = Inst(h, k, key).Sim.Graph;
        var isl = g0.Island.ToArray();
        int island = isl[c];
        var nrm = -fwd;
        var e1 = Vector3.ProjectOnPlane(Vector3.up, nrm).normalized;
        var e2 = Vector3.Cross(nrm, e1).normalized;
        var tris = g0.Triangles.ToArray().Where(t => kc[t.x] && kc[t.y] && kc[t.z] && isl[t.x] == island && isl[t.y] == island && isl[t.z] == island).ToList();
        var ring = new List<Vector3>();
        for (int j = 0; j < 8; j++)
        {
            var q = at + OctR * (Mathf.Cos(j * Mathf.PI / 4f) * e1 + Mathf.Sin(j * Mathf.PI / 4f) * e2);
            var p = q;
            float bd = float.PositiveInfinity;
            foreach (var t in tris)
            {
                var cp = ClosestOnTri(q, x[t.x], x[t.y], x[t.z]);
                float d = (cp - q).sqrMagnitude;
                if (d < bd) { bd = d; p = cp; }
            }
            ring.Add(p);
        }
        ring.Add(ring[0]);
        return TearRun(h, k, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = ring }, "Cut cloth");
    }

    /// <summary>(QB3, the lead's ruling) Every renderer with a mesh in an item's own prototype: its node name, look record, the instance's renderer and its marked materials.</summary>
    static List<(string name, BakeData.RendData rd, Renderer r, int marked)> XItemRenderers(Host h, string item)
    {
        var l = new List<(string, BakeData.RendData, Renderer, int)>();
        var it = item == null ? null : h.Rt.FindItem(item);
        var proto = it == null ? null : BakeCache.PrototypeOf(it);
        if (proto == null) return l;
        var b = proto.Bake;
        foreach (var q in b.Renderers)
        {
            if (q.Mesh < 0 || q.Node < 0 || q.Node >= b.Nodes.Count) continue;
            string name = b.Nodes[q.Node].Name;
            var r = it.Instance ? it.Instance.GetComponentsInChildren<Renderer>(true).FirstOrDefault(s => s.name == name) : null;
            int marked = r ? r.sharedMaterials.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); }) : 0;
            l.Add((name, q, r, marked));
        }
        return l;
    }

    // XFrayedTop (QB1's fixture: a «Tear» stroke on the back, a hole at the front, two small holes) is in TearLookTest_RowsPass.cs (moved there by Rf so that
    // file compiles alone).

    /// <summary>(QPR8) A vertex's channel 6 as bits (rest xyz and the distance).</summary>
    static (int, int, int, int) XBits4(float[] c, int i) =>
        (BitConverter.SingleToInt32Bits(c[4 * i]), BitConverter.SingleToInt32Bits(c[4 * i + 1]), BitConverter.SingleToInt32Bits(c[4 * i + 2]), BitConverter.SingleToInt32Bits(c[4 * i + 3]));

    /// <summary>(QPR8) A mesh's triangle edges, each once (ordered by its two ends).</summary>
    static List<(int a, int b)> XEdgesOf(int[] t)
    {
        var seen = new HashSet<long>();
        var l = new List<(int, int)>();
        for (int i = 0; i + 2 < t.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = t[i + e], b = t[i + (e + 1) % 3];
                if (a > b) { int s = a; a = b; b = s; }
                if (seen.Add(((long)a << 32) | (uint)b)) l.Add((a, b));
            }
        return l;
    }

    /// <summary>(QPR8) A new vertex's source edge in the item's mesh: the edge whose rest-space segment holds the vertex's rest point (the cutter lerps every
    /// channel at one parameter t); its ends' distances, t and the residual; null when no edge holds it within 1e-4.</summary>
    static (int a, int b, double t, double res, float da, float db)? XSourceEdge(float[] c0, List<(int a, int b)> edges0, float[] c, int n)
    {
        double px = c[4 * n], py = c[4 * n + 1], pz = c[4 * n + 2];
        (int, int, double, double, float, float)? best = null;
        double bestRes = 1e-4;
        foreach (var (a, b) in edges0)
        {
            double ax = c0[4 * a], ay = c0[4 * a + 1], az = c0[4 * a + 2];
            double vx = c0[4 * b] - ax, vy = c0[4 * b + 1] - ay, vz = c0[4 * b + 2] - az;
            double l2 = vx * vx + vy * vy + vz * vz;
            if (l2 < 1e-14) continue;
            double t = ((px - ax) * vx + (py - ay) * vy + (pz - az) * vz) / l2;
            if (t < -1e-4 || t > 1 + 1e-4) continue;
            double rx = ax + t * vx - px, ry = ay + t * vy - py, rz = az + t * vz - pz;
            double res = Math.Sqrt(rx * rx + ry * ry + rz * rz);
            if (res < bestRes) { bestRes = res; best = (a, b, t, res, c0[4 * a + 3], c0[4 * b + 3]); }
        }
        return best;
    }

    static void LookR_X1_Items()
    {
        var user = ExecuteOptions.From(CommandSource.User);

        Group("QB2", "a torn, frayed top taken off is an item with the look; a loose piece of a damage set taken off too, its channel 6 the garment's own", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QB2: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QB2" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = XFrayedTop(h, br, key, out _);
                        var inst = Inst(h, br, key);
                        var row = LookRow(h, br, key);
                        string rn = inst.Smr.name;
                        var values = row?.Values.Uniforms(row.Holes.Count);
                        var (run, made) = TakeOffItem(h, br, "clothes:top");
                        var (rd, ir, marked) = XItemLook(h, made?.Item, rn);
                        var uv = Channel6(XMeshOf(ir));
                        Check($"QB2{vt}: the taken-off top is an item with the look: its record holds the 12 values bit for bit and {row?.Holes.Count ?? 0} holes, its materials the mark, its mesh channel 6 (present: the item {made?.Item ?? "none"}, marked {marked}, channel 6 {(uv == null ? "absent" : (uv.Length / 4).ToString())} vertices)",
                              err == null && made?.Item != null && rd?.Look != null && XSameValues(rd.Look.Values, values) && rd.Look.Holes.Count == row.Holes.Count && marked > 0 && uv != null && uv.Length / 4 == XMeshOf(ir).vertexCount,
                              $"tear {err ?? "ok"}, take-off {run?.ErrorCode ?? "ok"}, record {(rd?.Look == null ? "absent" : XWords(rd.Look.Values) + " / holes " + rd.Look.Holes.Count)}, row {XWords(values)}");
                    }
                    finally { h.Dispose(); }
                    // a loose piece (the lead's ruling after the 23:54 result: 7.3's OT8 closed cut, the octagon of radius 0.5 on her top's back), then «Take off piece»
                    (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QB2" + vt + ": the top as cloth (piece)", false, "none"); continue; }
                        var dmg = XOctagonCut(h, br, key);
                        var inst = Inst(h, br, key);
                        int pieces = inst?.PieceSets.Count ?? 0;
                        var row = LookRow(h, br, key);
                        string rn = inst.Smr.name;
                        var values = row?.Values.Uniforms(row.Holes.Count);
                        var whole = Channel6(inst.Copy);
                        Info($"QB2{vt}: OT8's octagon cut {(dmg.ErrorCode ?? "done")}: operations {inst.TearOperations}, loose pieces {pieces} ({string.Join(", ", inst.PieceSets.Select(s => s.Length))} particles), mark {row?.Mark ?? "-"}");
                        if (!Check($"QB2{vt}: a loose piece to take off, the look on (present: pieces {pieces} >= 1, mark {row?.Mark ?? "-"})", dmg.ErrorCode == null && pieces >= 1 && row?.Mark == ClothLook.MarkOn, dmg.ErrorCode + " " + dmg.Error)) continue;
                        var op = h.Ops.UndressTakeOff(br, "clothes:top", key.Renderer, true, null, 0, false, "qb2 piece", user);
                        TakeOffMade made = null;
                        if (op.Ok && op.Value is TakeOffRun tr) { h.Until(() => tr.Done, 180); h.Rt.ApplyNow(); h.Frames(2); made = tr.Result?.StageD?.Value as TakeOffMade; }
                        var (rd, ir, marked) = XItemLook(h, made?.Item, rn);
                        var uv = Channel6(XMeshOf(ir));
                        int foreign = XNotAmong(uv, whole);
                        Check($"QB2{vt}: the taken-off piece is an item with the look: its record holds the values and the holes, its materials the mark, its channel 6 the garment's own ({foreign} of {(uv?.Length ?? 0) / 4} vertices not among the copy's {(whole?.Length ?? 0) / 4}) (present: the item {made?.Item ?? "none"}, marked {marked})",
                              op.Ok && made?.Item != null && rd?.Look != null && XSameValues(rd.Look.Values, values) && rd.Look.Holes.Count == (row?.Holes.Count ?? -1) && marked > 0 && uv != null && foreign == 0,
                              $"take-off piece {(op.Ok ? "ok" : op.Code + " " + op.Message)}, record {(rd?.Look == null ? "absent" : XWords(rd.Look.Values) + " / holes " + rd.Look.Holes.Count)}, row {XWords(values)}");
                    }
                    finally { h.Dispose(); }
                }
            }
        });

        Group("QB3", "a cut of a frayed baked item (a plane through its middle): the pieces keep the look record and the mark; channel 6 stays continuous (present: pieces >= 2)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QB3: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QB3" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = XFrayedTop(h, br, key, out _);
                        var inst = Inst(h, br, key);
                        string rn = inst.Smr.name;
                        var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = true, store = false, name = "qb3" }, "bake.make of her top");
                        string item = (string)mk["items"]?[0];
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var (rd0, ir0, marked0) = XItemLook(h, item, rn);
                        var m0 = XMeshOf(ir0);
                        var (rest0, step0) = XSpans(m0, ClothLookDerive.Far);
                        if (!Check($"QB3{vt}: the frayed item (present: the record {(rd0?.Look != null)}, marked {marked0})", err == null && rd0?.Look != null && marked0 > 0 && m0, err)) continue;
                        var c0 = Channel6(m0);
                        var edges0 = c0 == null ? new List<(int a, int b)>() : XEdgesOf(m0.triangles);
                        var known = new HashSet<(int, int, int, int)>();
                        if (c0 != null) for (int i = 0; i < c0.Length / 4; i++) known.Add(XBits4(c0, i));
                        // the plane at the frayed renderer's drawn centroid (the lead's ruling after the 00:11 result: its bounds centre lies below it, at her hips)
                        var centre = ir0.bounds.center;
                        if (ir0 is SkinnedMeshRenderer isk)
                        {
                            var bm = new Mesh();
                            try
                            {
                                isk.BakeMesh(bm, true);
                                var tw = Matrix4x4.TRS(isk.transform.position, isk.transform.rotation, Vector3.one);
                                var vs = bm.vertices;
                                var acc = Vector3.zero;
                                foreach (var v in vs) acc += tw.MultiplyPoint3x4(v);
                                if (vs.Length > 0) centre = acc / vs.Length;
                            }
                            finally { Object.DestroyImmediate(bm); }
                        }
                        Info($"QB3{vt}: the plane marker at the frayed renderer's drawn centroid {V(centre)} (its bounds centre {V(ir0.bounds.center)})");
                        string marker = (string)h.Ok(new { cmd = "cut.marker", kind = "plane", target = item }, "cut.marker plane on the item")["key"];
                        h.Ok(new { cmd = "obj.transform", key = marker, pos = new[] { centre.x, centre.y, centre.z }, undo = false }, "the marker at the item's middle");
                        var cut = h.Ok(new { cmd = "cut.make", key = item, marker }, "cut.make of the item by the plane");
                        var pieces = (cut["pieces"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        // each piece's renderers from its own prototype (the lead's ruling after the 23:54 result); judged on the pieces that hold the frayed renderer
                        // (by its name; the lead's ruling after the 00:11 result): each carries the item's record and the mark; the untorn renderers' pieces printed
                        int frayed = 0, markedAll = 0, same = 0;
                        double rest1 = 0, step1 = 0;
                        // channel 6's continuity (the lead's ruling after QPR8, a change of the check after the 00:35 result): every new vertex of the frayed
                        // renderer's pieces (made by the cut: its channel 6 not among the item's) equals the lerp of its source edge's two ends at its t (rest xyz
                        // and d), residual <= 1e-5; present: new vertices > 0 on each piece; the source edges with an end at the far value printed
                        int newAll = 0, lerpOk = 0, noSource = 0, farEnds = 0, piecesWithNew = 0;
                        double resMax = 0;
                        float far = ClothLookDerive.Far;
                        var lines = new List<string>();
                        foreach (var p in pieces)
                        {
                            var rs0 = XItemRenderers(h, p);
                            var words = new List<string>();
                            foreach (var (name, rd, ir, marked) in rs0)
                            {
                                var m = XMeshOf(ir);
                                var (rs, st) = XSpans(m, far);
                                string cont = "";
                                if (name == rn)
                                {
                                    frayed++;
                                    if (marked > 0) markedAll++;
                                    if (rd?.Look != null && XSameValues(rd.Look.Values, rd0.Look.Values) && rd.Look.Holes.Count == rd0.Look.Holes.Count) same++;
                                    if (rs > 0) rest1 = Math.Max(rest1, rs);
                                    var c = Channel6(m);
                                    int nNew = 0, nOk = 0, nFar = 0;
                                    if (c != null && c0 != null)
                                    {
                                        for (int i = 0; i < c.Length / 4; i++)
                                        {
                                            if (known.Contains(XBits4(c, i))) continue;
                                            nNew++;
                                            var se = XSourceEdge(c0, edges0, c, i);
                                            if (se == null) { noSource++; continue; }
                                            var (sa, sb, tt, _, _, _) = se.Value;
                                            if (c0[4 * sa + 3] >= far || c0[4 * sb + 3] >= far) nFar++;
                                            double r = 0;
                                            for (int q = 0; q < 4; q++) r = Math.Max(r, Math.Abs(c0[4 * sa + q] + tt * (c0[4 * sb + q] - c0[4 * sa + q]) - c[4 * i + q]));
                                            resMax = Math.Max(resMax, r);
                                            if (r <= 1e-5) nOk++;
                                        }
                                        // the largest step among edges with no end at the far value (information; the old metric)
                                        if (st > 0) step1 = Math.Max(step1, st);
                                    }
                                    newAll += nNew; lerpOk += nOk; farEnds += nFar;
                                    if (nNew > 0) piecesWithNew++;
                                    cont = $", new vertices {nNew} (the lerp of their source edge {nOk}; source edges with an end at the far value {nFar})";
                                }
                                words.Add($"{name}{(name == rn ? " (frayed)" : "")}: instance renderer {(ir ? ir.name : "none")}, vertices {(m ? m.vertexCount : 0)}, record {(rd?.Look != null)}, marked {marked}, rest span {G(rs)}, distance step {G(st)}{cont}");
                            }
                            lines.Add($"{p} ({rs0.Count} renderer(s) with a mesh in its prototype): {string.Join(" / ", words)}");
                        }
                        Info($"QB3{vt}: the item's frayed renderer spans at most {G(rest0)} in rest space and steps the distance by at most {G(step0)} (edges with no end at the far value); pieces: " + string.Join("; ", lines));
                        Info($"QB3{vt}: information (the old metric): the largest step among the pieces' edges with no end at the far value {G(step1)}; the rest span {G(rest1)}");
                        Check($"QB3{vt}: every piece of the frayed renderer keeps the item's look record and the mark ({same} of {frayed} with the same record, {markedAll} marked) (present: pieces of the frayed renderer {frayed} >= 2, of {pieces.Count})",
                              frayed >= 2 && same == frayed && markedAll == frayed, Short(cut.ToString()));
                        Check($"QB3{vt}: channel 6 stays continuous: every new vertex of the frayed renderer's pieces is the lerp of its source edge's ends at its t ({lerpOk} of {newAll}; no source edge {noSource}; the largest residual {G(resMax)} <= 1e-5); source edges with an end at the far value {farEnds} (present: pieces with new vertices {piecesWithNew} of {frayed} >= 2)",
                              frayed >= 2 && piecesWithNew == frayed && newAll > 0 && lerpOk == newAll && noSource == 0 && resMax <= 1e-5, $"new {newAll}, lerp {lerpOk}, no source {noSource}, residual {G(resMax)}");
                    }
                    finally { h.Dispose(); }
                }
            }
        });

        Group("QPR8", "probe (print only, the lead's ruling after the 00:35 run): QB3's cut of a frayed baked item - the frayed renderer's pieces' edges whose distance step is over 0.5 (both ends under the far value, QB3's rule), by kind (both ends kept from the item, one new, both new; triangles with three new vertices), the worst three, the new vertices against their source edges, d against the far value and DMax", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QPR8: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                float far = ClothLookDerive.Far;
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QPR8" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = XFrayedTop(h, br, key, out _);
                        var inst = Inst(h, br, key);
                        string rn = inst.Smr.name;
                        var lrow = LookRow(h, br, key);
                        float dmax = lrow?.Reach ?? -1f;
                        var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = true, store = false, name = "qpr8" }, "bake.make of her top");
                        string item = (string)mk["items"]?[0];
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var (rd0, ir0, marked0) = XItemLook(h, item, rn);
                        var m0 = XMeshOf(ir0);
                        var centre = ir0 ? ir0.bounds.center : Vector3.zero;
                        if (ir0 is SkinnedMeshRenderer isk)
                        {
                            var bm = new Mesh();
                            try
                            {
                                isk.BakeMesh(bm, true);
                                var tw = Matrix4x4.TRS(isk.transform.position, isk.transform.rotation, Vector3.one);
                                var vs = bm.vertices;
                                var acc = Vector3.zero;
                                foreach (var v in vs) acc += tw.MultiplyPoint3x4(v);
                                if (vs.Length > 0) centre = acc / vs.Length;
                            }
                            finally { Object.DestroyImmediate(bm); }
                        }
                        var pieces = new List<string>();
                        if (m0)
                        {
                            string marker = (string)h.Ok(new { cmd = "cut.marker", kind = "plane", target = item }, "cut.marker plane on the item")["key"];
                            h.Ok(new { cmd = "obj.transform", key = marker, pos = new[] { centre.x, centre.y, centre.z }, undo = false }, "the marker at the item's middle");
                            var cut = h.Ok(new { cmd = "cut.make", key = item, marker }, "cut.make of the item by the plane");
                            pieces = (cut["pieces"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
                            h.Rt.ApplyNow();
                            h.Frames(2);
                        }
                        var c0 = Channel6(m0);
                        if (!Check($"QPR8{vt}: the frayed item and its cut (setup; present: the item's mesh {(m0 ? m0.vertexCount : 0)} vertices, channel 6 {(c0 != null ? "present" : "absent")}, pieces {pieces.Count})", err == null && m0 && c0 != null && pieces.Count >= 2, err)) continue;
                        var edges0 = XEdgesOf(m0.triangles);
                        var known = new HashSet<(int, int, int, int)>();
                        for (int i = 0; i < c0.Length / 4; i++) known.Add(XBits4(c0, i));
                        double item05 = 0; int itemOver = 0;
                        foreach (var (a, b) in edges0)
                            if (c0[4 * a + 3] < far && c0[4 * b + 3] < far) { double s = Math.Abs(c0[4 * a + 3] - c0[4 * b + 3]); item05 = Math.Max(item05, s); if (s > 0.5) itemOver++; }
                        Info($"QPR8{vt}: the item's frayed renderer: {c0.Length / 4} vertices, {edges0.Count} edges, the largest step {G(item05)}, edges over 0.5: {itemOver}; the far value {G(far)}, the row's DMax (reach) {G(dmax)}");
                        foreach (var p in pieces)
                            foreach (var (name, rd, ir, marked) in XItemRenderers(h, p))
                            {
                                if (name != rn) continue;
                                var m = XMeshOf(ir);
                                var c = Channel6(m);
                                if (c == null) { Info($"QPR8{vt} piece {p}: no channel 6"); continue; }
                                int nv = c.Length / 4;
                                var isNew = new bool[nv];
                                int newCount = 0;
                                for (int i = 0; i < nv; i++) if (!known.Contains(XBits4(c, i))) { isNew[i] = true; newCount++; }
                                var tris = m.triangles;
                                var edges = XEdgesOf(tris);
                                var cnt = new int[3]; var mx = new double[3];
                                var worst = new List<(double s, int a, int b)>();
                                foreach (var (a, b) in edges)
                                {
                                    float da = c[4 * a + 3], db = c[4 * b + 3];
                                    if (!(da < far && db < far)) continue;
                                    double s = Math.Abs(da - db);
                                    if (s <= 0.5) continue;
                                    int kind = (isNew[a] ? 1 : 0) + (isNew[b] ? 1 : 0);
                                    cnt[kind]++; mx[kind] = Math.Max(mx[kind], s);
                                    worst.Add((s, a, b));
                                }
                                int allNewTris = 0, allNewOver = 0;
                                for (int i = 0; i + 2 < tris.Length; i += 3)
                                {
                                    int a = tris[i], b = tris[i + 1], d = tris[i + 2];
                                    if (!(isNew[a] && isNew[b] && isNew[d])) continue;
                                    allNewTris++;
                                    bool over = false;
                                    foreach (var (u, v) in new[] { (a, b), (b, d), (d, a) })
                                        if (c[4 * u + 3] < far && c[4 * v + 3] < far && Math.Abs(c[4 * u + 3] - c[4 * v + 3]) > 0.5) over = true;
                                    if (over) allNewOver++;
                                }
                                // the new vertices against their source edges (the cutter lerps every channel at one t)
                                int found = 0, between = 0, notBetween = 0, srcAtFar = 0, nearFar = 0;
                                double worstOff = 0;
                                for (int i = 0; i < nv; i++)
                                {
                                    if (!isNew[i]) continue;
                                    float dn = c[4 * i + 3];
                                    if (dn < far && dn > far - 0.5f) nearFar++;
                                    var se = XSourceEdge(c0, edges0, c, i);
                                    if (se == null) continue;
                                    found++;
                                    var (sa, sb, st, sres, sda, sdb) = se.Value;
                                    if (sda >= far || sdb >= far) srcAtFar++;
                                    double lo = Math.Min(sda, sdb) - 1e-5, hi = Math.Max(sda, sdb) + 1e-5;
                                    if (dn >= lo && dn <= hi) between++; else { notBetween++; worstOff = Math.Max(worstOff, dn < lo ? lo - dn : dn - hi); }
                                }
                                Info($"QPR8{vt} piece {p}: {nv} vertices ({newCount} new, made by the cut), {edges.Count} edges; edges with a step over 0.5 (both ends under the far value): both kept {cnt[0]} (largest {G(mx[0])}), one new {cnt[1]} (largest {G(mx[1])}), both new {cnt[2]} (largest {G(mx[2])}); triangles with three new vertices {allNewTris} ({allNewOver} with such an edge); " +
                                     $"new vertices with a source edge found {found} of {newCount}: d between the source edge's two d values {between}, not between {notBetween} (farthest outside {G(worstOff)}); source edges with an end at the far value {srcAtFar}; new vertices with d in (far - 0.5, far) {nearFar}");
                                foreach (var (s, a, b) in worst.OrderByDescending(x => x.s).Take(3))
                                {
                                    string End(int v)
                                    {
                                        float dv = c[4 * v + 3];
                                        string w = $"d {G(dv)} ({(isNew[v] ? "new" : "kept")}; far - d {G(far - dv)}, d - DMax {G(dv - dmax)})";
                                        if (!isNew[v]) return w;
                                        var se = XSourceEdge(c0, edges0, c, v);
                                        if (se == null) return w + ", no source edge found";
                                        var (sa, sb, st, sres, sda, sdb) = se.Value;
                                        return w + $", source edge {sa}-{sb} at t {G(st)} (residual {G(sres)}) with d {G(sda)} / {G(sdb)}";
                                    }
                                    double rx = c[4 * a] - c[4 * b], ry = c[4 * a + 1] - c[4 * b + 1], rz = c[4 * a + 2] - c[4 * b + 2];
                                    Info($"QPR8{vt} piece {p} worst: step {G(s)}, rest distance {G(Math.Sqrt(rx * rx + ry * ry + rz * rz))}; {End(a)} || {End(b)}");
                                }
                            }
                    }
                    finally { h.Dispose(); }
                }
            }
        });
    }
}
