// TearLookTest.render, R's probes after T1's 22:20 run (report only, the lead's rule: measure before naming a cause): QPR1 BR-Chan's bottom with QB1's fixture
// (why the front view drew no cut: the row's mark, stream and reach near the hole, the drawn cut px); QPR2 QV5's scene (what stays shown on her after the
// take-off and bake.make hide: the active renderers and the clothes states). Numbers and names only.
// The lead's 22:54 asks (report only): QPR4 BR-Chan's bottom: (a) what lies in front of QB1's hole along the front camera's rays (the garment's own layers by
// CPU rays) and the cut measured alone / with every renderer shown, by colour and by depth; (b) a «Cut» click placed by the product's pick (the viewport
// picker's own code) through the same screen point; (c) a damage click (85 %, seed 7) seen from four full-length views. QPR5 QB1's top at 1.25 units: (a) the
// item's and the garment's cut sets by term (both given the same uniforms by ClothLook.ApplyRecord); (b) every vertex stream, item against the live copy;
// (c) the two draws' per-object state.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>The px a renderer covers with its mark off, drawn alone (QPR3 (b): the mesh's own outline).</summary>
    static bool[] CoverAt(Host h, Renderer r, IEnumerable<Renderer> hide, Vector3 from, Vector3 at)
    {
        var off = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            var cam = LookCam(h, from, at, 30f);
            SwitchMark(r, false);
            r.forceRenderingOff = false;
            var plain = LookShot(h, cam);
            r.forceRenderingOff = true;
            var refOff = LookShot(h, cam);
            return DiffMask(plain, refOff);
        }
        finally { SwitchMark(r, true); r.forceRenderingOff = rOff; foreach (var x in off) if (x) x.forceRenderingOff = false; }
    }

    static void LookR_A4_Probe()
    {
        Group("QPR1", "report only: BR-Chan's bottom with QB1's fixture (a mesh hole r 0.2 at its front, two small holes): the row, its stream near the hole, the drawn cut", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR1: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, false);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QPR1: her bottom as cloth", false, "none"); return; }
                    FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
                    var x = Here(h, br, key);
                    var holeAt = x[front];
                    var hole = Wait(h, h.Ops.UndressCut(br, "clothes:bottom", key.Renderer, "hole", at: holeAt, radius: 0.2f, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
                    var inst = Inst(h, br, key);
                    var sp = inst.SourcePositions;
                    AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                    h.Frames(2);
                    inst = Inst(h, br, key);
                    var row = LookRow(h, br, key);
                    var st = row?.Stream;
                    int n = st == null ? 0 : st.Length / 4, below = 0, near = 0;
                    float minD = float.PositiveInfinity;
                    for (int v = 0; v < n; v++) { float d = st[4 * v + 3]; if (d < row.Values.Reach) below++; if (d < minD) minD = d; if (d < 0.3f) near++; }
                    var mats = string.Join(", ", inst.Smr.sharedMaterials.Select(m => m ? m.shader.name + (ClothLook.KeywordOf(m).isValid && m.IsKeywordEnabled(ClothLook.KeywordOf(m)) ? " [mark]" : "") : "null"));
                    // the lead's 22:3x asks: d < Far, the tear edges by class, the islands the hole's rim touches, the small holes against the camera
                    int belowFar = 0;
                    for (int v = 0; v < n; v++) if (st[4 * v + 3] < ClothLookDerive.Far) belowFar++;
                    var ed = row?.Edges;
                    Info($"QPR1: channel 6: d < Far on {belowFar} of {n}; tear edges {ed?.Count ?? -1}, boundary {ed?.Boundary ?? -1}, hems {ed?.Hems ?? -1} (frayed {ed?.HemsFrayed ?? -1}), islands {ed?.Islands ?? -1} (largest {ed?.LargestIsland ?? -1} particles)");
                    var g = inst.Sim.Graph;
                    var xNow = Here(h, br, key);
                    var kept = KeptParticles(h, br, key);
                    var rim = new SortedDictionary<int, int>();
                    for (int p = 0; p < xNow.Length; p++) if (kept[p] && Vector3.Distance(xNow[p], holeAt) < 0.3f) { int isl = g.Island.IsCreated && p < g.Island.Length ? g.Island[p] : -1; rim[isl] = rim.TryGetValue(isl, out int c0) ? c0 + 1 : 1; }
                    Info($"QPR1: kept particles within 0.3 of the hole's point by island: {string.Join(", ", rim.Select(kv => kv.Key + ": " + kv.Value))} (islands {g.IslandCount})");
                    var (fwd0, _) = Axes(h, br);
                    var cen = Vector3.zero; int nk = 0;
                    for (int p = 0; p < xNow.Length; p++) if (kept[p]) { cen += xNow[p]; nk++; }
                    cen /= Math.Max(1, nk);
                    var rp = g.RenderToParticle;
                    foreach (var sh in row?.Holes ?? new List<ClothSmallHole>())
                    {
                        int best = -1; float bd = float.PositiveInfinity;
                        for (int v = 0; v < sp.Length && v < rp.Length; v++) { float d = Vector3.Distance((Vector3)sp[v], new Vector3(sh.At.X, sh.At.Y, sh.At.Z)); if (d < bd) { bd = d; best = v; } }
                        var w = best >= 0 && rp[best] >= 0 ? xNow[rp[best]] : Vector3.zero;
                        Info($"QPR1: small hole r {F(sh.R, 3)}: the nearest source vertex {F(bd, 4)} away in rest space, drawn at {V(w)}: {(Vector3.Dot(w - cen, fwd0) >= 0f ? "front" : "back")} of the garment (forward offset {F(Vector3.Dot(w - cen, fwd0), 3)}), {F(Vector3.Distance(w, holeAt), 3)} from the mesh hole");
                    }
                    Info($"QPR1: the hole {(hole.ErrorCode ?? "made")} at {V(holeAt)} (removed {hole.Session?.Removed}); operations {inst.TearOperations}; row mark {row?.Mark}, holes {row?.Holes.Count}, reach R {F(row?.Values?.Reach ?? -1f, 4)}, DMax written {F(row?.Reach ?? -1f, 4)}, edges {row?.Edges?.ToString() ?? "-"}, reached {row?.Reached}, derivations {row?.Derivations}; stream {n} vertices, d < R on {below}, d < 0.3 on {near}, min d {F(minD, 4)}; the renderer draws the row's copy {inst.Smr.sharedMesh == row?.CopyNow}, channel 6 on it {HasChannel6(inst.Smr.sharedMesh)}; materials {mats}");
                    var (fwd, _) = Axes(h, br);
                    var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).ToList();
                    foreach (float dist in new[] { 2.5f, 1.25f })
                    {
                        var s = CutSetAt(h, inst.Smr, all, holeAt + fwd * dist, holeAt);
                        var sb = CutSetAt(h, inst.Smr, all, holeAt - fwd * dist, holeAt);
                        Info($"QPR1: at {F(dist, 2)} units in front: {s}; behind: {sb}");
                    }
                    Check("QPR1: the probe ran (present: an operation)", inst.TearOperations > 0, hole.ErrorCode);
                }
                finally { h.Dispose(); }
            }
        });

        Group("QPR3", "report only (the lead's 22:3x ask for QB1): (a) per vertex the item's world position against the garment's at the bake pose (max, mean, p99, in units and in px at 1.25 / 2.5 / 5 units); (b) at 1.25 units the garment's and the item's covered sets with the mark off (the mesh's own outline) beside the cut sets; (c) the far differing px's distance from the cut boundary in units", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR3: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QPR3" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = TearAndHole(h, br, key, out Vector3 holeAt);
                        var inst = Inst(h, br, key);
                        var sp = inst.SourcePositions;
                        AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                        h.Frames(2);
                        inst = Inst(h, br, key);
                        var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = false, store = false, name = "qpr3" }, "bake.make of her top");
                        string item = (string)mk["items"]?[0];
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var it = item == null ? null : h.Rt.FindItem(item);
                        var ir = it?.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
                        if (!Check($"QPR3{vt}: the frayed top and its item (present)", err == null && ir != null, err)) continue;
                        Vector3[] World(SkinnedMeshRenderer r) { var m = new Mesh(); try { r.BakeMesh(m, true); var tr = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); return m.vertices.Select(v => tr.MultiplyPoint3x4(v)).ToArray(); } finally { UnityEngine.Object.DestroyImmediate(m); } }
                        var a = World(inst.Smr); var b = World(ir);
                        var d = Enumerable.Range(0, Math.Min(a.Length, b.Length)).Select(i => Vector3.Distance(a[i], b[i])).OrderBy(x => x).ToArray();
                        double mean = d.Length > 0 ? d.Average() : double.NaN, max = d.Length > 0 ? d[d.Length - 1] : double.NaN, p99 = d.Length > 0 ? d[(int)Math.Floor(0.99 * (d.Length - 1))] : double.NaN;
                        string Px(double u) => string.Join(" / ", new[] { 1.25, 2.5, 5.0 }.Select(D => F(u / (2.0 * D * Math.Tan(15.0 * Math.PI / 180.0) / LookH), 2)));
                        Info($"QPR3{vt} (a): {a.Length} / {b.Length} vertices; item - garment distance max {G((float)max)} (px at 1.25 / 2.5 / 5 u: {Px(max)}), mean {G((float)mean)} ({Px(mean)}), p99 {G((float)p99)} ({Px(p99)})");
                        var (fwd, _) = Axes(h, br);
                        var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
                        var s1 = CutSetAt(h, inst.Smr, all, holeAt + fwd * 1.25f, holeAt);
                        var s2 = CutSetAt(h, ir, all, holeAt + fwd * 1.25f, holeAt);
                        var c1 = CoverAt(h, inst.Smr, all, holeAt + fwd * 1.25f, holeAt);
                        var c2 = CoverAt(h, ir, all, holeAt + fwd * 1.25f, holeAt);
                        var locCut = LocateDiff(s1.Mask, s2.Mask, LookW, LookH);
                        var locCov = LocateDiff(c1, c2, LookW, LookH);
                        double pxUnits = 2.0 * 1.25 * Math.Tan(15.0 * Math.PI / 180.0) / LookH;
                        Info($"QPR3{vt} (b) at 1.25 u: the covered sets with the mark off (the mesh's own outline): {locCov}; the cut sets (the look): {locCut}");
                        Info($"QPR3{vt} (c): a px at 1.25 u is {G((float)pxUnits)} units; the cut sets' differing px beyond 2 px lie {locCut.Far[1] + locCut.Far[2] + locCut.Far[3] + locCut.Far[4]} px at 3-5 px or more, i.e. {G((float)(3 * pxUnits))}-{G((float)(5 * pxUnits))} units and more from the boundary");
                    }
                    finally { h.Dispose(); }
                }
            }
        });

        Group("QPR2", "report only: QV5's scene after the take-off of her top and bake.make of her bottom with hide: what is shown on her (active renderers, clothes states)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR2: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                var (h, br, keys) = WalkScene(false, true, KindsFrom(3), MaskedTop, MaskedBottom);
                try
                {
                    if (keys == null) return;
                    string Shown() => string.Join(", ", h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(false).Where(r => r && r.enabled && !r.forceRenderingOff && !(r is ParticleSystemRenderer)).Select(r => r.name).Distinct().OrderBy(s => s, StringComparer.Ordinal));
                    Info("QPR2: shown before: " + Shown());
                    string e1 = TearAndHole(h, br, keys[0]), e2 = TearAndHole(h, br, keys[1]);
                    var (run, madeTop) = TakeOffItem(h, br, MaskedTop);
                    Info("QPR2: shown after the take-off: " + Shown());
                    var mk = h.Call(new { cmd = "bake.make", key = br, parts = new[] { "clothes1" }, hide = true, store = false, name = "qpr2" });
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    Info("QPR2: bake.make (hide) " + Short(mk.ToString()));
                    Info("QPR2: shown after the bake: " + Shown());
                    var ctx = h.Rt.FindChara(br).Context;
                    Info($"QPR2: the member's region centre {(MosaicTest.UndressRegionCentre(ctx) is Vector3 c ? V(c) : "none")}; the set's size {MosaicTest.UndressSetSize(ctx)}");
                    Check("QPR2: the probe ran (present: the take-off's item)", madeTop?.Item != null, $"{e1} {e2} {run?.ErrorCode}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("QPR4", "report only (the lead's 22:54 ask): BR-Chan's bottom (plain): (a) what lies in front of QB1's hole from the front, by the garment's layers along the camera's rays and by the cut measured alone and with every renderer shown; (b) a «Cut» click placed by the product's pick through the same screen point; (c) a damage click (85 %, seed 7) from four full-length views", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR4: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                Qpr4A();
                Qpr4B();
                Qpr4C();
            }
        });

        Group("QPR6", "report only (the lead's 23:1x ask for QV5): QV5's scene with the 22:54 fixture (top taken off, bake.make of the bottom without hide, her bottom off by state): per walk view, the renderer nearest over the member o_mnpb (CPU rays to its vertices); the two items' holders against her root; the bake's item moved sideways by 1, 3 and 6 units (restored after)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR6: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                foreach (bool panel in Variants) Qpr6(panel);
            }
        });

        Group("QPR7", "report only (the lead's 23:4x ruling: the measurement that rules the bone weights out of QN16, moved out of QB1): QB1's top, both variants: the bake's bone weights against the live copy's, then the item's mesh given the copy's weights drawn at 1.25 units with the threads on", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR7: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QPR7" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = TearAndHole(h, br, key, out Vector3 holeAt);
                        var inst = Inst(h, br, key);
                        var sp = inst.SourcePositions;
                        AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                        h.Frames(2);
                        inst = Inst(h, br, key);
                        var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = false, store = false, name = "qpr7" }, "bake.make of her top");
                        string item = (string)mk["items"]?[0];
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var it = item == null ? null : h.Rt.FindItem(item);
                        var ir = it?.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
                        if (!Check($"QPR7{vt}: the frayed top and its item (present)", err == null && ir != null, err)) continue;
                        var (fwd, _) = Axes(h, br);
                        var all = CharaRenderers(h, br).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
                        Qpr7WeightControl(h, vt, inst.Smr, ir, all, holeAt, fwd);
                    }
                    finally { h.Dispose(); }
                }
            }
        });

        Group("QPR5", "report only (the lead's 22:54 ask for QB1): her top at 1.25 units, both variants: (a) the item's and the garment's cut sets by term, both given the same uniforms by ClothLook.ApplyRecord; (b) every vertex stream the marked passes read, the item's mesh against the live copy (raw and skinned); (c) the two draws' per-object state", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!pl.Ok) { Check("QPR5: a graphics device", false, SystemInfo.graphicsDeviceType.ToString()); return; }
                foreach (bool panel in Variants) Qpr5(panel);
            }
        });
    }

    // ------------------------------------------------------------ QPR4

    /// <summary>(QPR4) A garment's drawn triangles as baked now, world, with each triangle's island (its first corner's particle) and half (a doubled copy's back).</summary>
    sealed class BakedSurface
    {
        public Vector3[] W;
        public int[] Tris, TriIsland;
        public bool[] TriBack;
        public int Front;
        public int Count => Tris.Length / 3;
    }

    static BakedSurface BakeSurface(ClothInstance inst)
    {
        var m = new Mesh();
        try
        {
            inst.Smr.BakeMesh(m, true);
            var lv = m.vertices;
            var tris = m.triangles;
            var tw = Matrix4x4.TRS(inst.Smr.transform.position, inst.Smr.transform.rotation, Vector3.one);
            var s = new BakedSurface { W = new Vector3[lv.Length], Tris = tris, Front = inst.Doubled ? lv.Length / 2 : lv.Length };
            for (int i = 0; i < lv.Length; i++) s.W[i] = tw.MultiplyPoint3x4(lv[i]);
            var g = inst.Sim.Graph;
            var rp = g.RenderToParticle;
            s.TriIsland = new int[s.Count];
            s.TriBack = new bool[s.Count];
            for (int t = 0; t < s.Count; t++)
            {
                int a = tris[3 * t];
                s.TriBack[t] = a >= s.Front;
                int va = a >= s.Front ? a - s.Front : a;
                int p = va < rp.Length ? rp[va] : -1;
                s.TriIsland[t] = p >= 0 && g.Island.IsCreated && p < g.Island.Length ? g.Island[p] : -1;
            }
            return s;
        }
        finally { UnityEngine.Object.DestroyImmediate(m); }
    }

    /// <summary>Every triangle of <paramref name="s"/> a ray meets, nearest first (distance along the unit direction, triangle).</summary>
    static List<(float t, int tri)> RayHits(BakedSurface s, Vector3 o, Vector3 d)
    {
        var l = new List<(float t, int tri)>();
        for (int t = 0; t < s.Count; t++)
            if (RayTri(o, d, s.W[s.Tris[3 * t]], s.W[s.Tris[3 * t + 1]], s.W[s.Tris[3 * t + 2]], out float tt)) l.Add((tt, t));
        l.Sort((a, b) => a.t.CompareTo(b.t));
        return l;
    }

    static Vector3 TriCentre(BakedSurface s, int t) => (s.W[s.Tris[3 * t]] + s.W[s.Tris[3 * t + 1]] + s.W[s.Tris[3 * t + 2]]) / 3f;

    /// <summary>The winding's normal of a triangle against the ray: "+" when cross(b - a, c - a) points back along the ray, else "-".</summary>
    static string Winding(BakedSurface s, int t, Vector3 d)
    {
        var a = s.W[s.Tris[3 * t]];
        var n = Vector3.Cross(s.W[s.Tris[3 * t + 1]] - a, s.W[s.Tris[3 * t + 2]] - a);
        return Vector3.Dot(n, d) < 0f ? "+" : "-";
    }

    /// <summary>(QPR4) A hole's cylinder as the session cut it (ClothTearLast): centre, axis, radius, reach inward and outward.</summary>
    sealed class HoleCyl
    {
        public Vector3 C, N;
        public float R, In, Out;
        public bool Inside(Vector3 q)
        {
            var d = q - C;
            float a = Vector3.Dot(d, N);
            return a <= Out && a >= -In && (d - a * N).sqrMagnitude < R * R;
        }
        public static HoleCyl Last() => new HoleCyl { C = ClothTearLast.HoleCentre, N = ClothTearLast.HoleAxis, R = ClothTearLast.HoleRadius, In = ClothTearLast.HoleIn, Out = ClothTearLast.HoleOut };
        public override string ToString() => $"centre {V(C)}, axis {V(N)}, radius {F(R, 3)}, reach inward {F(In, 3)} and outward {F(Out, 3)}";
    }

    /// <summary>
    /// (QPR4) The layers along the camera's rays at a hole: the triangles of <paramref name="before"/> the cylinder held (by island and half), the surfaces on the
    /// central ray before the cut (distance from the hole's point, positive behind it), and over a grid of rays within 0.8 of the radius: whether a kept surface
    /// lay in front of the hole's own surface before the cut, and what the first drawn surface is after it (in front of the cut surface by more than 0.02: an
    /// uncut cover; behind it by more than 0.02: the opening is seen).
    /// </summary>
    static string HoleLayers(string tag, BakedSurface before, BakedSurface after, HoleCyl cyl, Vector3 cam, Vector3 at)
    {
        var inCyl = new bool[before.Count];
        var byIsl = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int t = 0; t < before.Count; t++)
        {
            if (!cyl.Inside(TriCentre(before, t))) continue;
            inCyl[t] = true;
            string k = "island " + before.TriIsland[t] + (before.TriBack[t] ? " (back half)" : "");
            byIsl[k] = byIsl.TryGetValue(k, out int c0) ? c0 + 1 : 1;
        }
        var d0 = (at - cam).normalized;
        float tAt = Vector3.Distance(cam, at);
        var central = RayHits(before, cam, d0);
        string stack = string.Join("; ", central.Take(10).Select(q => $"{F(q.t - tAt, 3)} {(inCyl[q.tri] ? "in the cylinder" : "outside it")}, island {before.TriIsland[q.tri]}{(before.TriBack[q.tri] ? " back half" : "")}, winding {Winding(before, q.tri, d0)}"));
        var r1 = Vector3.Cross(Vector3.up, d0).normalized;
        var u1 = Vector3.Cross(d0, r1).normalized;
        int rays = 0, own = 0, coverBefore = 0, coverAfter = 0, seen = 0, near = 0, none = 0;
        var coverIsl = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var gapB = new List<float>();
        var gapA = new List<float>();
        var behind = new List<float>();
        float rr = 0.8f * cyl.R;
        for (int i = -6; i <= 6; i++)
            for (int j = -6; j <= 6; j++)
            {
                float u = i / 6f * rr, v = j / 6f * rr;
                if (u * u + v * v > rr * rr) continue;
                rays++;
                var d = (at + r1 * u + u1 * v - cam).normalized;
                var hb = RayHits(before, cam, d);
                int k = hb.FindIndex(q => inCyl[q.tri]);
                if (k < 0) continue;
                own++;
                float tOwn = hb[k].t;
                if (k > 0 && hb[0].t < tOwn - 0.002f)
                {
                    coverBefore++;
                    gapB.Add(tOwn - hb[0].t);
                    string key = "island " + before.TriIsland[hb[0].tri] + (before.TriBack[hb[0].tri] ? " (back half)" : "");
                    coverIsl[key] = coverIsl.TryGetValue(key, out int c1) ? c1 + 1 : 1;
                }
                var ha = RayHits(after, cam, d);
                if (ha.Count == 0) none++;
                else if (ha[0].t < tOwn - 0.02f) { coverAfter++; gapA.Add(tOwn - ha[0].t); }
                else if (ha[0].t > tOwn + 0.02f) { seen++; behind.Add(ha[0].t - tOwn); }
                else near++;
            }
        string Med(List<float> l) { if (l.Count == 0) return "-"; l.Sort(); return $"{F(l[0], 3)} / {F(l[l.Count / 2], 3)} / {F(l[l.Count - 1], 3)}"; }
        return $"{tag}: the cylinder held {inCyl.Count(b => b)} of {before.Count} triangles before the cut ({string.Join(", ", byIsl.Select(kv => kv.Key + ": " + kv.Value))}); " +
               $"the central ray before the cut met (distance from the hole's point, + behind it): {stack}; " +
               $"{rays} rays within 0.8 of the radius, {own} meet the cylinder's triangles: a kept surface in front of the hole's own surface before the cut on {coverBefore} (by {string.Join(", ", coverIsl.Select(kv => kv.Key + ": " + kv.Value))}; gap min / median / max {Med(gapB)}); " +
               $"after the cut the first drawn surface lies in front of it (an uncut cover) on {coverAfter} (gap {Med(gapA)}), behind it (the opening seen) on {seen} (min / median / max {Med(behind)}), within 0.02 on {near}, nothing on {none}";
    }

    /// <summary>(QPR4 (a)) How QB1's bottom row placed its hole: FrontLine's front particle (the most forward kept particle within 0.3 of the centroid's height - 0.2).</summary>
    static string Qpr4Placed(ClothInstance inst, Vector3[] x, bool[] kept, int front, Vector3 fwd)
    {
        var g = inst.Sim.Graph;
        var cen = Vector3.zero;
        int n = 0;
        for (int i = 0; i < x.Length; i++) if (kept[i]) { cen += x[i]; n++; }
        cen /= Math.Max(1, n);
        int Isl(int p) => g.Island.IsCreated && p < g.Island.Length ? g.Island[p] : -1;
        var band = Enumerable.Range(0, x.Length).Where(i => kept[i] && Math.Abs(x[i].y - (cen.y - 0.2f)) <= 0.3f).OrderByDescending(i => Vector3.Dot(x[i], fwd)).Take(6).ToList();
        return $"QPR4 (a): the row's hole point is FrontLine's front particle {front} (island {Isl(front)}) at {V(x[front])}, {F(Vector3.Dot(x[front] - cen, fwd), 3)} forward of the kept centroid; " +
               $"the most forward kept particles of the band (id island forward): {string.Join(", ", band.Select(i => $"{i} {Isl(i)} {F(Vector3.Dot(x[i] - cen, fwd), 3)}"))}; islands {g.IslandCount}";
    }

    /// <summary>Every renderer of the character (shown or not), the list the cut measures hide when drawing one alone.</summary>
    static List<Renderer> CharaRenderers(Host h, string br) => h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).ToList();

    /// <summary>(QPR4) The cut of a garment from one camera, four ways: alone and with every renderer shown, by colour (CutSetAt) and by depth (DepthCutAt).</summary>
    static string CutFourWays(Host h, LookDepthRig rig, ClothInstance inst, bool[] kept, List<Renderer> all, Vector3 from, Vector3 at)
    {
        var none = new List<Renderer>();
        var cA = CutSetAt(h, inst.Smr, all, from, at);
        var cS = CutSetAt(h, inst.Smr, none, from, at);
        var dA = DepthCutAt(rig, inst, kept, all, from, at);
        var dS = DepthCutAt(rig, inst, kept, none, from, at);
        return $"by colour alone: {cA}; by colour with every renderer shown: {cS}; by depth alone: {dA}; by depth with every renderer shown: {dS}";
    }

    static void Qpr4A()
    {
        var user = ExecuteOptions.From(CommandSource.User);
        var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, false);
        try
        {
            if (Inst(h, br, key) == null) { Check("QPR4 (a): her bottom as cloth", false, "none"); return; }
            FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
            var x = Here(h, br, key);
            var holeAt = x[front];
            var inst = Inst(h, br, key);
            var (fwd, _) = Axes(h, br);
            Info(Qpr4Placed(inst, x, KeptParticles(h, br, key), front, fwd));
            var before = BakeSurface(inst);
            var hole = Wait(h, h.Ops.UndressCut(br, "clothes:bottom", key.Renderer, "hole", at: holeAt, radius: 0.2f, o: user), "cloth.cut hole");
            var cyl = HoleCyl.Last();
            inst = Inst(h, br, key);
            var sp = inst.SourcePositions;
            AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
            h.Frames(2);
            inst = Inst(h, br, key);
            var after = BakeSurface(inst);
            Info($"QPR4 (a): the hole {(hole.ErrorCode ?? "made")} (removed {hole.Session?.Removed}); its cylinder {cyl}; the cylinder's axis against her forward {F(Vector3.Dot(cyl.N, fwd), 3)}; doubled {inst.Doubled}");
            foreach (float dist in new[] { 2.5f, 1.25f })
                Info(HoleLayers($"QPR4 (a) from {F(dist, 2)} units in front", before, after, cyl, holeAt + fwd * dist, holeAt));
            var all = CharaRenderers(h, br);
            var kept = KeptParticles(h, br, key);
            using (var rig = new LookDepthRig())
                foreach (float dist in new[] { 2.5f, 1.25f })
                    Info($"QPR4 (a) the cut from {F(dist, 2)} units in front: {CutFourWays(h, rig, inst, kept, all, holeAt + fwd * dist, holeAt)}");
            Check("QPR4 (a): the probe ran (present: the hole made)", hole.ErrorCode == null && inst.TearOperations > 0, hole.ErrorCode + " " + hole.Error);
        }
        finally { h.Dispose(); }
    }

    /// <summary>(QPR4 (b)) The viewport picker's own surface pick (ViewportPicker.PickNodes, the code the tool's pointer reads), default filter, every node allowed.</summary>
    static HS2Next.Api.Unity.ToolPick ProductPick(Host h, Ray ray)
    {
        var pick = new HS2Next.Api.Unity.ToolPick();
        var picker = new HS2Next.UI.Viewport.ViewportPicker(null);
        var mi = typeof(HS2Next.UI.Viewport.ViewportPicker).GetMethod("PickNodes", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi == null) { Info("QPR4 (b): ViewportPicker.PickNodes not found"); return pick; }
        mi.Invoke(picker, new object[] { h.Rt, ray, default(HS2Next.Api.Unity.ToolPickFilter), pick });
        return pick;
    }

    static int Differ(Color32[] a, Color32[] b) => DiffMask(a, b).Count(v => v);

    static void Qpr4B()
    {
        var user = ExecuteOptions.From(CommandSource.User);
        var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, false);
        try
        {
            if (Inst(h, br, key) == null) { Check("QPR4 (b): her bottom as cloth", false, "none"); return; }
            FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
            var at0 = Here(h, br, key)[front];
            var (fwd, _) = Axes(h, br);
            var camAt = at0 + fwd * 2.5f;
            var cam = LookCam(h, camAt, at0, 30f);
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var pick = ProductPick(h, ray);
            DrapeHit dh = default;
            bool cloth = pick.Hit && pick.Renderer && h.Part.HitOf(pick.Renderer, pick.Triangle, pick.Point, out dh);
            var inst = Inst(h, br, key);
            int isl = cloth && dh.Particle >= 0 && inst.Sim.Graph.Island.IsCreated && dh.Particle < inst.Sim.Graph.Island.Length ? inst.Sim.Graph.Island[dh.Particle] : -1;
            Info($"QPR4 (b): the front camera at {V(camAt)} (2.5 units in front of the row's point {V(at0)}), the screen's centre: the product's pick {(pick.Hit ? $"hit {(pick.Renderer ? pick.Renderer.name : "-")} (node {pick.NodeId}, part {pick.Part ?? "-"}) at {V(pick.Point)}, {F(pick.Distance, 3)} from the camera, {F(Vector3.Dot(pick.Point - at0, fwd), 3)} forward of the row's point and {F(Vector3.Distance(pick.Point, at0), 3)} from it, triangle {pick.Triangle}" : "missed")}; " +
                 $"as cloth: {(cloth ? $"{dh.Key.Renderer} ({dh.Mode}), source triangle {dh.Triangle}, vertex {dh.Vertex}, particle {dh.Particle} (island {isl}); the row's garment {dh.Key.Equals(key)}" : "no")}");
            if (!cloth || !dh.Key.Equals(key)) { Check("QPR4 (b): the pick lands on her bottom (present)", false, pick.Renderer ? pick.Renderer.name : "missed"); return; }
            var before = BakeSurface(inst);
            var s25 = LookShot(h, LookCam(h, camAt, at0, 30f));
            var s125 = LookShot(h, LookCam(h, at0 + fwd * 1.25f, at0, 30f));
            var op = h.Ops.UndressCutClick(dh.NodeId, dh.Key, pick.Point, 0.2f, user);
            string branch;
            if (op.Ok && op.Value is DrapeRun)
            {
                var run = Wait(h, op, "the «Cut» click");
                branch = $"a mesh hole ({run.ErrorCode ?? "made"}, removed {run.Session?.Removed})";
            }
            else branch = op.Ok ? "a small hole (the radius under 1.5 mean edges)" : "refused " + op.Code + " " + op.Message;
            var cyl = HoleCyl.Last();
            h.Rt.ApplyNow();
            h.Frames(2);
            inst = Inst(h, br, key);
            var after = BakeSurface(inst);
            Info($"QPR4 (b): the «Cut» click (StudioOps.UndressCutClick at the pick's point, radius 0.2 as QB1's hole): {branch}; its cylinder {cyl}; the axis against her forward {F(Vector3.Dot(cyl.N, fwd), 3)}; operations {inst.TearOperations}");
            Info(HoleLayers("QPR4 (b) from 2.5 units in front", before, after, cyl, camAt, pick.Point));
            var a25 = LookShot(h, LookCam(h, camAt, at0, 30f));
            var a125 = LookShot(h, LookCam(h, at0 + fwd * 1.25f, at0, 30f));
            SwitchMark(inst.Smr, false);
            var o25 = LookShot(h, LookCam(h, camAt, at0, 30f));
            SwitchMark(inst.Smr, true);
            Info($"QPR4 (b): every renderer shown, the px that differ before / after the click (look on): {Differ(s25, a25)} at 2.5 units, {Differ(s125, a125)} at 1.25 units (of {LookW * LookH}); at 2.5 units with the look off after: {Differ(s25, o25)}; the look's own px (on against off, after): {Differ(o25, a25)}");
            var all = CharaRenderers(h, br);
            var kept = KeptParticles(h, br, key);
            using (var rig = new LookDepthRig())
                Info($"QPR4 (b) the cut from 2.5 units in front: {CutFourWays(h, rig, inst, kept, all, camAt, at0)}");
            Check("QPR4 (b): the probe ran (present: the click answered)", op.Ok, op.Code + " " + op.Message);
        }
        finally { h.Dispose(); }
    }

    static void Qpr4C()
    {
        var user = ExecuteOptions.From(CommandSource.User);
        var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, false);
        try
        {
            if (Inst(h, br, key) == null) { Check("QPR4 (c): her bottom as cloth", false, "none"); return; }
            var shown = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(false).Where(r => r && r.enabled && !r.forceRenderingOff && !(r is ParticleSystemRenderer)).ToList();
            var bb = shown[0].bounds;
            foreach (var r in shown) bb.Encapsulate(r.bounds);
            var (fwd, right) = Axes(h, br);
            float dist = bb.extents.y * 1.1f / Mathf.Tan(15f * Mathf.Deg2Rad) + Mathf.Max(bb.extents.x, bb.extents.z);
            var views = new[] { ("front", fwd), ("back", -fwd), ("her left", -right), ("her right", right) };
            var before = views.Select(v => LookShot(h, LookCam(h, bb.center + v.Item2 * dist, bb.center, 30f))).ToArray();
            var inst = Inst(h, br, key);
            int ops0 = inst.TearOperations;
            var op = h.Ops.UndressDamage(br, "clothes:bottom", key.Renderer, 0.85f, 7u, false, user);
            var run = Wait(h, op, "cloth.damage 0.85 seed 7");
            h.Frames(2);
            inst = Inst(h, br, key);
            var row = LookRow(h, br, key);
            Info($"QPR4 (c): the damage click (85 %, seed 7): {(op.Ok ? run.ErrorCode ?? "done" : "refused " + op.Code)}; operations {ops0} -> {inst.TearOperations}, small holes {row?.Holes.Count ?? 0}, mark {row?.Mark ?? "-"}; warnings [{string.Join("; ", op.Warnings)}]; the views from {F(dist, 2)} units at the character's box centre {V(bb.center)} (box height {F(2 * bb.extents.y, 2)})");
            var lines = new List<string>();
            for (int i = 0; i < views.Length; i++)
            {
                var cam = LookCam(h, bb.center + views[i].Item2 * dist, bb.center, 30f);
                var a = LookShot(h, cam);
                SwitchMark(inst.Smr, false);
                var o = LookShot(h, cam);
                SwitchMark(inst.Smr, true);
                lines.Add($"{views[i].Item1}: {Differ(before[i], a)} px differ before / after (look on), {Differ(before[i], o)} with the look off after, the look's own {Differ(o, a)}");
            }
            Info($"QPR4 (c): every renderer shown, of {LookW * LookH} px a view: " + string.Join("; ", lines));
            Check("QPR4 (c): the probe ran (present: the click answered)", op.Ok, op.Code + " " + op.Message);
        }
        finally { h.Dispose(); }
    }

    // ------------------------------------------------------------ QPR7

    /// <summary>
    /// (QPR7, print only; the lead's 23:4x ruling: the measurement that rules the bone weights out of QN16) The bake's bone weights against the live copy's (value or
    /// order of the influences), then the item's mesh, as a copy, given the live copy's weights as they are and drawn again at 1.25 units with the threads on.
    /// </summary>
    static void Qpr7WeightControl(Host h, string vt, Renderer garmentR, Renderer itemR, List<Renderer> all, Vector3 at, Vector3 fwd)
    {
        var garment = garmentR as SkinnedMeshRenderer;
        var item = itemR as SkinnedMeshRenderer;
        if (!garment || !item) { Info($"QPR7{vt}: the renderers are not skinned"); return; }
        var live = garment.sharedMesh;
        var im = item.sharedMesh;
        var bpvA = live.GetBonesPerVertex(); var wA = live.GetAllBoneWeights();
        var bpvB = im.GetBonesPerVertex(); var wB = im.GetAllBoneWeights();
        int nv = Math.Min(bpvA.Length, bpvB.Length), diff = 0, orderOnly = 0, value = 0, oa = 0, ob = 0;
        double maxW = 0;
        for (int v = 0; v < nv; v++)
        {
            int ca = bpvA[v], cb = bpvB[v];
            var la = new List<BoneWeight1>(); var lb = new List<BoneWeight1>();
            for (int k = 0; k < ca; k++) la.Add(wA[oa + k]);
            for (int k = 0; k < cb; k++) lb.Add(wB[ob + k]);
            oa += ca; ob += cb;
            if (ca == cb && Enumerable.Range(0, ca).All(k => la[k].boneIndex == lb[k].boneIndex && la[k].weight == lb[k].weight)) continue;
            diff++;
            var da = la.Where(x => x.weight != 0f).OrderBy(x => x.boneIndex).ThenBy(x => x.weight).ToList();
            var db = lb.Where(x => x.weight != 0f).OrderBy(x => x.boneIndex).ThenBy(x => x.weight).ToList();
            if (da.Count == db.Count && Enumerable.Range(0, da.Count).All(k => da[k].boneIndex == db[k].boneIndex && da[k].weight == db[k].weight)) { orderOnly++; continue; }
            value++;
            foreach (int bi in da.Select(x => x.boneIndex).Union(db.Select(x => x.boneIndex)))
                maxW = Math.Max(maxW, Math.Abs(da.Where(x => x.boneIndex == bi).Sum(x => x.weight) - db.Where(x => x.boneIndex == bi).Sum(x => x.weight)));
        }
        bool bonesSame = garment.bones.Length == item.bones.Length && Enumerable.Range(0, garment.bones.Length).All(i => garment.bones[i] && item.bones[i] && garment.bones[i].name == item.bones[i].name);
        Info($"QPR7{vt}: the bake's bone weights against the live copy's: {diff} of {nv} vertices differ, {orderOnly} only in the order of their influences, {value} in value (the largest difference on one bone {G(maxW)}); influences {wA.Length} / {wB.Length}; the bones by name in the same order {bonesSame}");
        var copy = UnityEngine.Object.Instantiate(im);
        try
        {
            copy.SetBoneWeights(bpvA, wA);
            item.sharedMesh = copy;
            var (g, i, loc) = Qb1Pair(h, null, garment, item, all, at + fwd * 1.25f, at, false);
            Info($"QPR7{vt}: the item's mesh (a copy) given the live copy's bone weights as they are, at 1.25 units with the threads on: garment cut {g} px, item cut {i} px; {loc}");
        }
        finally { item.sharedMesh = im; UnityEngine.Object.DestroyImmediate(copy); }
    }

    // ------------------------------------------------------------ QPR6

    /// <summary>(QPR6) A shown renderer's triangles in world as drawn now (a skinned one baked), with its owner's name.</summary>
    sealed class WorldTris
    {
        public Renderer R;
        public string Owner;
        public Vector3[] W;
        public int[] T;
        public Bounds B;
    }

    static WorldTris TrisOf(Renderer r, string owner)
    {
        if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) return null;
        Mesh m;
        bool baked = false;
        Matrix4x4 tw;
        if (r is SkinnedMeshRenderer s)
        {
            if (!s.sharedMesh) return null;
            m = new Mesh();
            s.BakeMesh(m, true);
            baked = true;
            tw = Matrix4x4.TRS(s.transform.position, s.transform.rotation, Vector3.one);
        }
        else
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) return null;
            m = mf.sharedMesh;
            tw = r.localToWorldMatrix;
        }
        try
        {
            var v = m.vertices;
            var w = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) w[i] = tw.MultiplyPoint3x4(v[i]);
            if (w.Length == 0) return null;
            var b = new Bounds(w[0], Vector3.zero);
            foreach (var p in w) b.Encapsulate(p);
            b.Expand(0.01f);
            return new WorldTris { R = r, Owner = owner, W = w, T = m.triangles, B = b };
        }
        finally { if (baked) UnityEngine.Object.DestroyImmediate(m); }
    }

    /// <summary>(QPR6) The nearest triangle's renderer on the segment from <paramref name="o"/> towards <paramref name="p"/>, closer than <paramref name="p"/> by
    /// more than 0.005 (null: nothing in front of the point).</summary>
    static WorldTris NearestBefore(List<WorldTris> all, Vector3 o, Vector3 p, WorldTris skip)
    {
        var d = (p - o).normalized;
        float tp = Vector3.Distance(o, p) - 0.005f, best = tp;
        WorldTris hit = null;
        var ray = new Ray(o, d);
        foreach (var x in all)
        {
            if (x == skip || !x.B.IntersectRay(ray, out float bd) || bd > best) continue;
            for (int t = 0; t + 2 < x.T.Length; t += 3)
                if (RayTri(o, d, x.W[x.T[t]], x.W[x.T[t + 1]], x.W[x.T[t + 2]], out float tt) && tt < best) { best = tt; hit = x; }
        }
        return hit;
    }

    static void Qpr6(bool panel)
    {
        string vt = Vt(panel);
        var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedTop, MaskedBottom);
        try
        {
            if (keys == null) return;
            string e1 = TearAndHole(h, br, keys[0]), e2 = TearAndHole(h, br, keys[1]);
            var (run, madeTop) = TakeOffItem(h, br, MaskedTop);
            var mk = h.Call(new { cmd = "bake.make", key = br, parts = new[] { "clothes1" }, hide = false, store = false, name = "qpr6" });
            string baked = (string)mk["items"]?[0] ?? (string)mk["result"]?["items"]?[0];
            h.Rt.ApplyNow();
            var off1 = h.Ops.SetClothesStates(new[] { br }, new List<(int, int)> { (1, 2) }, false, ExecuteOptions.NotRecorded);
            h.Rt.ApplyNow();
            h.Frames(2);
            var chara = h.Rt.FindChara(br);
            var ctx = chara.Context;
            var root = chara.Root.transform;
            var hips = ctx.BodyBones["cf_J_Hips"];
            string Rel(Vector3 p) { var q = p - root.position; return $"right {F(Vector3.Dot(q, root.right), 3)}, up {F(Vector3.Dot(q, root.up), 3)}, forward {F(Vector3.Dot(q, root.forward), 3)}"; }
            var topHolder = madeTop?.Item == null ? null : h.Rt.FindItem(madeTop.Item)?.HolderObject;
            var bakeHolder = baked == null ? null : h.Rt.FindItem(baked)?.HolderObject;
            Bounds? Box(GameObject g) { if (!g) return null; var rs = g.GetComponentsInChildren<Renderer>(false).Where(r => r && r.enabled).ToList(); if (rs.Count == 0) return null; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            var bb = Box(bakeHolder);
            Info($"QPR6{vt}: the take-off {run?.ErrorCode ?? "done"}, the bake {(baked ?? "none")}, her bottom off by state {(off1.Ok ? "ok" : off1.Code)}, tears {e1 ?? "ok"} / {e2 ?? "ok"}; her root at {V(root.position)}, hips {Rel(hips.position)}; " +
                 $"the take-off's item holder {(topHolder ? Rel(topHolder.transform.position) : "none")} (box centre {(Box(topHolder) is Bounds tb ? Rel(tb.center) + ", size " + V(tb.size) : "-")}); " +
                 $"the bake's item holder {(bakeHolder ? Rel(bakeHolder.transform.position) : "none")} (box centre {(bb is Bounds b1 ? Rel(b1.center) + ", size " + V(b1.size) : "-")})");
            // the member and the shown renderers
            var member = chara.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == "o_mnpb");
            var centre = MosaicTest.UndressRegionCentre(ctx);
            if (!member || centre == null) { Check($"QPR6{vt}: the member o_mnpb and its region (present)", false, member ? "no region" : "no member"); return; }
            List<WorldTris> Shown()
            {
                var l = new List<WorldTris>();
                foreach (var r in chara.Root.GetComponentsInChildren<Renderer>(false)) { var x = TrisOf(r, "her " + r.name); if (x != null) l.Add(x); }
                if (topHolder) foreach (var r in topHolder.GetComponentsInChildren<Renderer>(false)) { var x = TrisOf(r, "the take-off's item " + r.name); if (x != null) l.Add(x); }
                if (bakeHolder) foreach (var r in bakeHolder.GetComponentsInChildren<Renderer>(false)) { var x = TrisOf(r, "the bake's item " + r.name); if (x != null) l.Add(x); }
                return l;
            }
            var mm = new Mesh();
            Vector3[] samples;
            try
            {
                member.BakeMesh(mm, true);
                var tw = Matrix4x4.TRS(member.transform.position, member.transform.rotation, Vector3.one);
                var mv = mm.vertices;
                int step = Math.Max(1, mv.Length / 40);
                samples = Enumerable.Range(0, mv.Length / step).Select(i => tw.MultiplyPoint3x4(mv[i * step])).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(mm); }
            var n = (hips.rotation * MosaicTest.UndressRender.LocalView(ctx)).normalized;
            var ax = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var ay = Vector3.Cross(n, ax);
            float c4 = Mathf.Cos(40f * Mathf.Deg2Rad), s4 = Mathf.Sin(40f * Mathf.Deg2Rad), c7 = Mathf.Cos(70f * Mathf.Deg2Rad), s7 = Mathf.Sin(70f * Mathf.Deg2Rad);
            var views = new[] { n, (c4 * n + s4 * ax).normalized, (c4 * n - s4 * ax).normalized, (c4 * n + s4 * ay).normalized, (c4 * n - s4 * ay).normalized,
                                (c7 * n + s7 * ax).normalized, (c7 * n - s7 * ax).normalized, (c7 * n + s7 * ay).normalized, (c7 * n - s7 * ay).normalized };
            string Survey(List<WorldTris> all, out int visibleAll)
            {
                visibleAll = 0;
                var self = all.FirstOrDefault(x => x.R == member);
                var parts = new List<string>();
                for (int v = 0; v < views.Length; v++)
                {
                    var cam = centre.Value + views[v] * 16f;
                    var by = new SortedDictionary<string, int>(StringComparer.Ordinal);
                    int open = 0;
                    foreach (var p in samples)
                    {
                        var hit = NearestBefore(all, cam, p, self);
                        if (hit == null) { open++; continue; }
                        by[hit.Owner] = by.TryGetValue(hit.Owner, out int c0) ? c0 + 1 : 1;
                    }
                    visibleAll += open;
                    parts.Add($"view {v}: {open} of {samples.Length} member points open" + (by.Count > 0 ? ", covered by " + string.Join(", ", by.Select(kv => kv.Key + " " + kv.Value)) : ""));
                }
                return string.Join("; ", parts);
            }
            Info($"QPR6{vt}: the member's region centre {Rel(centre.Value)}; per walk view (16 units, the nine directions round the hips' view): {Survey(Shown(), out int open0)}");
            if (bakeHolder)
            {
                var p0 = bakeHolder.transform.position;
                foreach (float d in new[] { 1f, 3f, 6f })
                {
                    bakeHolder.transform.position = p0 + root.right * d;
                    string s = Survey(Shown(), out int open1);
                    Info($"QPR6{vt}: the bake's item moved {F(d, 1)} units to her right: member points open in all nine views {open1} (as placed {open0}); {s}");
                }
                bakeHolder.transform.position = p0;
            }
            Check($"QPR6{vt}: the probe ran (present: both items, the member)", madeTop?.Item != null && baked != null, $"{e1} {e2} {run?.ErrorCode} {Short(mk.ToString())}");
        }
        finally { h.Dispose(); }
    }

    // ------------------------------------------------------------ QPR5

    static string StreamDiff(string name, IList<Vector4> a, IList<Vector4> b)
    {
        if ((a == null || a.Count == 0) && (b == null || b.Count == 0)) return name + ": absent in both";
        if (a == null || b == null || a.Count != b.Count) return $"{name}: {a?.Count ?? 0} / {b?.Count ?? 0} values";
        double max = 0;
        int diff = 0, big = 0;
        for (int i = 0; i < a.Count; i++)
        {
            var p = a[i]; var q = b[i];
            if (p.x == q.x && p.y == q.y && p.z == q.z && p.w == q.w) continue;
            diff++;
            double m = Math.Max(Math.Max(Math.Abs(p.x - q.x), Math.Abs(p.y - q.y)), Math.Max(Math.Abs(p.z - q.z), Math.Abs(p.w - q.w)));
            if (m > 1e-5) big++;
            if (m > max) max = m;
        }
        return $"{name}: {diff} of {a.Count} differ ({big} by more than 1e-5), max {G(max)}";
    }

    static List<Vector4> V4(IEnumerable<Vector3> v) => v.Select(p => new Vector4(p.x, p.y, p.z, 0f)).ToList();

    static string Layout(Mesh m) => string.Join(" ", m.GetVertexAttributes().Select(d => $"{d.attribute}:{d.format}x{d.dimension}@{d.stream}"));

    /// <summary>(QPR5 (b)) Every vertex stream of two meshes compared value for value.</summary>
    static string MeshStreams(Mesh a, Mesh b)
    {
        try
        {
            var l = new List<string>
            {
                $"vertices {a.vertexCount} / {b.vertexCount}, submeshes {a.subMeshCount} / {b.subMeshCount}, triangles equal {a.triangles.SequenceEqual(b.triangles)}",
                $"layout [{Layout(a)}] / [{Layout(b)}]",
                StreamDiff("position", V4(a.vertices), V4(b.vertices)),
                StreamDiff("normal", V4(a.normals), V4(b.normals)),
                StreamDiff("tangent", a.tangents, b.tangents),
                StreamDiff("colour", a.colors.Select(c => (Vector4)c).ToList(), b.colors.Select(c => (Vector4)c).ToList()),
            };
            var ta = a.tangents; var tb = b.tangents;
            if (ta.Length == tb.Length && ta.Length > 0) l.Add($"tangent w signs that differ {Enumerable.Range(0, ta.Length).Count(i => Math.Sign(ta[i].w) != Math.Sign(tb[i].w))}");
            foreach (int ch in new[] { 0, 1, 2, 3, 6 })
            {
                var ua = new List<Vector4>(); var ub = new List<Vector4>();
                a.GetUVs(ch, ua); b.GetUVs(ch, ub);
                l.Add(StreamDiff("uv" + ch, ua, ub));
            }
            var ba = a.bindposes; var bp = b.bindposes;
            l.Add($"bind poses {ba.Length} / {bp.Length}" + (ba.Length == bp.Length ? $", max {G(Enumerable.Range(0, ba.Length).Select(i => Enumerable.Range(0, 16).Max(k => Math.Abs(ba[i][k] - bp[i][k]))).DefaultIfEmpty(0f).Max())}" : ""));
            var wa = a.boneWeights; var wb = b.boneWeights;
            l.Add($"bone weights {wa.Length} / {wb.Length}" + (wa.Length == wb.Length ? $", differ on {Enumerable.Range(0, wa.Length).Count(i => !wa[i].Equals(wb[i]))}" : ""));
            return string.Join("; ", l);
        }
        catch (Exception e) { return "unreadable: " + e.Message; }
    }

    /// <summary>(QPR5 (b)) The skinned meshes as drawn (BakeMesh), normals and tangents turned into world.</summary>
    static string SkinnedStreams(SkinnedMeshRenderer a, SkinnedMeshRenderer b)
    {
        var ma = new Mesh(); var mb = new Mesh();
        try
        {
            a.BakeMesh(ma, true); b.BakeMesh(mb, true);
            var ra = a.transform.rotation; var rb = b.transform.rotation;
            var na = ma.normals.Select(n => ra * n).ToList(); var nb = mb.normals.Select(n => rb * n).ToList();
            var ta = ma.tangents.Select(t => { var v = ra * new Vector3(t.x, t.y, t.z); return new Vector4(v.x, v.y, v.z, t.w); }).ToList();
            var tb = mb.tangents.Select(t => { var v = rb * new Vector3(t.x, t.y, t.z); return new Vector4(v.x, v.y, v.z, t.w); }).ToList();
            return $"skinned (BakeMesh, world): {StreamDiff("normal", V4(na), V4(nb))}; {StreamDiff("tangent", ta, tb)}";
        }
        finally { UnityEngine.Object.DestroyImmediate(ma); UnityEngine.Object.DestroyImmediate(mb); }
    }

    /// <summary>(QPR5 (c)) A draw's per-object state and its materials' passes, keywords, cull and queue.</summary>
    static string DrawState(Renderer r)
    {
        if (!r) return "none";
        var t = r.transform;
        var l = new List<string> { $"{r.GetType().Name} {r.name}: scale {V(t.lossyScale, 4)}, matrix determinant {G(t.localToWorldMatrix.determinant)}" };
        if (r is SkinnedMeshRenderer s)
            l.Add($"root bone {(s.rootBone ? $"{s.rootBone.name} (scale {V(s.rootBone.lossyScale, 4)}, determinant {G(s.rootBone.localToWorldMatrix.determinant)})" : "none")}, quality {s.quality}, update when off-screen {s.updateWhenOffscreen}, skinned motion vectors {s.skinnedMotionVectors}, bones {s.bones?.Length ?? 0}");
        var lod = r.GetComponentInParent<LODGroup>();
        l.Add($"LOD group {(lod ? lod.name + " fade " + lod.fadeMode : "none")}; shadows {r.shadowCastingMode} / receive {r.receiveShadows}; motion vectors {r.motionVectorGenerationMode}; priority {r.rendererPriority}; sorting {r.sortingLayerID} / {r.sortingOrder}; rendering layers {r.renderingLayerMask}; light probes {r.lightProbeUsage}; reflection probes {r.reflectionProbeUsage}; property block {r.HasPropertyBlock()}; layer {r.gameObject.layer}");
        foreach (var m in r.sharedMaterials)
        {
            if (!m) { l.Add("material null"); continue; }
            var passes = Enumerable.Range(0, m.passCount).Select(i => m.GetPassName(i) + (m.GetShaderPassEnabled(m.GetPassName(i)) ? "" : " (off)"));
            string cull = m.HasProperty("_CullMode") ? G(m.GetFloat("_CullMode")) : m.HasProperty("_Cull") ? G(m.GetFloat("_Cull")) : "-";
            l.Add($"material {m.name}: shader {m.shader.name}, queue {m.renderQueue}, cull {cull}, keywords [{string.Join(" ", m.enabledKeywords.Select(k => k.name).OrderBy(k => k, StringComparer.Ordinal))}], passes [{string.Join(", ", passes)}]");
        }
        return string.Join("; ", l);
    }

    /// <summary>(QPR5 (c)) The declared properties whose values differ between the two renderers' materials slot by slot (textures by name and size).</summary>
    static string MaterialDiff(Renderer a, Renderer b)
    {
        var ma = a.sharedMaterials; var mb = b.sharedMaterials;
        if (ma.Length != mb.Length) return $"slots {ma.Length} / {mb.Length}";
        var l = new List<string>();
        for (int i = 0; i < ma.Length; i++)
        {
            var x = ma[i]; var y = mb[i];
            if (!x || !y) { l.Add($"slot {i}: {(x ? "" : "null")} / {(y ? "" : "null")}"); continue; }
            if (x.shader != y.shader) { l.Add($"slot {i}: shader {x.shader.name} / {y.shader.name}"); continue; }
            var sh = x.shader;
            for (int p = 0; p < sh.GetPropertyCount(); p++)
            {
                string n = sh.GetPropertyName(p);
                string vx, vy;
                switch (sh.GetPropertyType(p))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        { var tx = x.GetTexture(n); var ty = y.GetTexture(n); vx = tx ? $"{tx.name} {tx.width}x{tx.height}" : "null"; vy = ty ? $"{ty.name} {ty.width}x{ty.height}" : "null"; break; }
                    case UnityEngine.Rendering.ShaderPropertyType.Int: vx = x.GetInteger(n).ToString(); vy = y.GetInteger(n).ToString(); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color: vx = x.GetColor(n).ToString("G9"); vy = y.GetColor(n).ToString("G9"); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector: vx = x.GetVector(n).ToString("G9"); vy = y.GetVector(n).ToString("G9"); break;
                    default: vx = G(x.GetFloat(n)); vy = G(y.GetFloat(n)); break;
                }
                if (vx != vy) l.Add($"slot {i} {n}: {vx} / {vy}");
            }
            foreach (string id in new[] { ClothLook.PropertyPrefix + "Fray", ClothLook.PropertyPrefix + "Rag", ClothLook.PropertyPrefix + "Misc" })
                if (x.GetVector(id) != y.GetVector(id) || x.GetVector(id).ToString("G9") != y.GetVector(id).ToString("G9")) l.Add($"slot {i} {id}: {x.GetVector(id).ToString("G9")} / {y.GetVector(id).ToString("G9")}");
            var hx = x.GetTexture(ClothLook.PropertyPrefix + "HoleTex") as Texture2D; var hy = y.GetTexture(ClothLook.PropertyPrefix + "HoleTex") as Texture2D;
            string Hp(Texture2D tx) { if (!tx) return "null"; try { var d = tx.GetPixelData<float>(0); return string.Join(",", d.Take(16).Select(v => G(v))); } catch (Exception e) { return "unreadable " + e.Message; } }
            string px = Hp(hx), py = Hp(hy);
            if (px != py) l.Add($"slot {i} hole texture's first four texels: {px} / {py}");
        }
        return l.Count == 0 ? "no declared property differs (and the look's hidden vectors and hole texels are equal)" : string.Join("; ", l);
    }

    static void Qpr5(bool panel)
    {
        string vt = Vt(panel);
        var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
        var owned = new List<UnityEngine.Object>();
        try
        {
            if (Inst(h, br, key) == null) { Check("QPR5" + vt + ": the top as cloth", false, "none"); return; }
            string err = TearAndHole(h, br, key, out Vector3 holeAt);
            var inst = Inst(h, br, key);
            var sp = inst.SourcePositions;
            var holeRest = new[] { (Vector3)sp[sp.Length / 3], (Vector3)sp[2 * sp.Length / 3] };
            AddHoles(h, br, key, new[] { (holeRest[0], 0.05f), (holeRest[1], 0.05f) });
            h.Frames(2);
            inst = Inst(h, br, key);
            var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = false, store = false, name = "qpr5" }, "bake.make of her top");
            string item = (string)mk["items"]?[0];
            h.Rt.ApplyNow();
            h.Frames(2);
            var it = item == null ? null : h.Rt.FindItem(item);
            var ir = it?.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
            if (!Check($"QPR5{vt}: the frayed top and its item (present)", err == null && ir != null, err)) return;
            var row = LookRow(h, br, key);
            var (fwd, _) = Axes(h, br);
            var all = CharaRenderers(h, br).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
            void Pair(string label, Vector3 from, Vector3 at)
            {
                var s1 = CutSetAt(h, inst.Smr, all, from, at);
                var s2 = CutSetAt(h, ir, all, from, at);
                Info($"QPR5{vt} (a) {label}: garment {s1}; item {s2}; {LocateDiff(s1.Mask, s2.Mask, LookW, LookH)}");
            }
            var from0 = holeAt + fwd * 1.25f;
            Pair("as drawn (the row's own uniforms on the garment, the bake's record on the item)", from0, holeAt);
            if (!ClothLook.RecordOf(inst.Smr, out float[] vals, out List<Vector4> holes)) { Check($"QPR5{vt}: the garment's record (present)", false, "none"); return; }
            Info($"QPR5{vt} (a): the record's values {string.Join(", ", vals.Select(v => G(v)))}; holes {holes.Count}");
            void Both(float[] v)
            {
                int n1 = ClothLook.ApplyRecord(inst.Smr.sharedMaterials, v, holes, owned);
                int n2 = ClothLook.ApplyRecord(ir.sharedMaterials, v, holes, owned);
                if (n1 == 0 || n2 == 0) Info($"QPR5{vt} (a): ApplyRecord marked {n1} / {n2} materials");
            }
            float[] With(params (int i, float v)[] set) { var c = (float[])vals.Clone(); foreach (var (i, v) in set) c[i] = v; return c; }
            Both(vals);
            Pair("both given the record by ApplyRecord", from0, holeAt);
            Both(With((0, 0f)));
            Pair("threads off (frayWidth 0), raggedness on", from0, holeAt);
            Both(With((2, 0f)));
            Pair("the threads' share 0 (frayWidth kept), raggedness on", from0, holeAt);
            Both(With((4, 0f)));
            Pair("raggedness 0, threads on", from0, holeAt);
            Both(With((0, 0f), (4, 0f)));
            Pair("frayWidth 0 and raggedness 0 (the edge band alone)", from0, holeAt);
            Both(vals);
            // small holes only: each small hole seen from 1.25 units along its outward normal; the tear's edges near it counted (d < R within 0.4 units)
            var st = row?.Stream;
            var copyW = BakeSurface(inst).W;
            var kept = KeptParticles(h, br, key);
            var xs = Here(h, br, key);
            var cen = Vector3.zero; int nk = 0;
            for (int p = 0; p < xs.Length; p++) if (kept[p]) { cen += xs[p]; nk++; }
            cen /= Math.Max(1, nk);
            var rp = inst.Sim.Graph.RenderToParticle;
            float reach = row?.Values?.Reach ?? 0f;
            for (int k = 0; k < holeRest.Length; k++)
            {
                int best = -1; float bd = float.PositiveInfinity;
                for (int v = 0; v < sp.Length && v < rp.Length; v++) { float d = Vector3.Distance((Vector3)sp[v], holeRest[k]); if (d < bd) { bd = d; best = v; } }
                if (best < 0 || best >= copyW.Length) continue;
                var w = copyW[best];
                var n = FrontNormal(inst, rp[best], (w - cen).sqrMagnitude > 1e-8f ? (w - cen).normalized : fwd);
                int tearNear = 0;
                if (st != null) for (int v = 0; v < st.Length / 4 && v < copyW.Length; v++) if (st[4 * v + 3] < reach && Vector3.Distance(copyW[v], w) < 0.4f) tearNear++;
                Info($"QPR5{vt} (a) small hole {k + 1}: at {V(w)}, its vertex's d {(st != null && best < st.Length / 4 ? G(st[4 * best + 3]) : "-")} against R {G(reach)}; vertices within 0.4 units with d < R (a tear's edge in view): {tearNear}");
                Pair($"small hole {k + 1} from 1.25 units along its normal", w + n * 1.25f, w);
            }
            // (b) the vertex streams
            Info($"QPR5{vt} (b) raw meshes, the live copy against the item's: {MeshStreams(inst.Smr.sharedMesh, ir.sharedMesh)}");
            Info($"QPR5{vt} (b) {SkinnedStreams(inst.Smr, ir)}");
            // (c) the draws
            Info($"QPR5{vt} (c) the garment: {DrawState(inst.Smr)}");
            Info($"QPR5{vt} (c) the item: {DrawState(ir)}");
            Info($"QPR5{vt} (c) the materials, garment / item: {MaterialDiff(inst.Smr, ir)}");
        }
        finally
        {
            h.Dispose();
            foreach (var o in owned) if (o) UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
