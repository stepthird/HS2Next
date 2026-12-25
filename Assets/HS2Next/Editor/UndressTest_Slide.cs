// UndressTest: the slide (spec 7.2 with the lead's rules of 03:21, 03:36 and 03:40: the main opening is a band, the path is the body's chain).
//   OD2  cloth.slide's session of BR-Chan's bottom's waist band by +10.5 (whole by default): the garment's highest point below the soles; steps <= 960 (the
//        lead's ruling 02:59); strain p99 <= 1.5 against the start; one entry «Slide»; undo gives the drape before bit for bit (present: the ring moved >= 10)
//   OD3  the body field holds through OD2 and OD4: no particle deeper than 0.05 inside the body other than the garment's own start penetration (counts every
//        10 stages printed; present: the start count)
//   OD4  her top _t_a's hem band by +7.5 (whole): its lowest point above the head's top; inside 0 at the end (present: the ring moved >= 7)
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>A still instance's world positions now (EN11; a session's while one runs).</summary>
    static Vector3[] Here(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        var a = new Vector3[inst.Sim.Graph.ParticleCount];
        h.Part.WorldNow(k, key, a);
        return a;
    }

    /// <summary>Per edge of the instance's graph its length in <paramref name="x"/>.</summary>
    static float[] EdgeLengths(ClothInstance inst, Vector3[] x)
    {
        var e = inst.Sim.Graph.Edges;
        var l = new float[e.Length];
        for (int i = 0; i < e.Length; i++) l[i] = Vector3.Distance(x[e[i].x], x[e[i].y]);
        return l;
    }

    static (float p50, float p99, float max) StrainOf(float[] now, float[] start)
    {
        var r = new List<float>();
        for (int i = 0; i < now.Length && i < start.Length; i++) if (start[i] > 1e-6f) r.Add(now[i] / start[i]);
        if (r.Count == 0) return (0f, 0f, 0f);
        r.Sort();
        float Q(double q) => r[(int)Math.Min(r.Count - 1, Math.Floor(q * (r.Count - 1)))];
        return (Q(0.5), Q(0.99), r[r.Count - 1]);
    }

    /// <summary>Particles deeper than <paramref name="depth"/> inside the body field (a set).</summary>
    static HashSet<int> Deep(BodyField f, Vector3[] x, float depth)
    {
        var s = new HashSet<int>();
        for (int i = 0; i < x.Length; i++) if (f.Sample(x[i], out float d, out _) && d < -depth) s.Add(i);
        return s;
    }

    /// <summary>The body field's lowest and highest inside nodes (y).</summary>
    static (float lo, float hi) BodySpan(BodyField f)
    {
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
        int sy = f.Dims.x, sz = f.Dims.x * f.Dims.y;
        for (int k = 0; k < f.Dims.z; k++)
            for (int j = 0; j < f.Dims.y; j++)
                for (int i = 0; i < f.Dims.x; i++)
                    if (f.Grid[i + j * sy + k * sz] <= 0f) { float y = f.Origin.y + j * f.Voxel; lo = Math.Min(lo, y); hi = Math.Max(hi, y); }
        return (lo, hi);
    }

    /// <summary>
    /// The panel's way of making cloth (the lead's rule of 05:47: every OB and OD group has this variant): her root at (0, 10, 0), the part made cloth by the
    /// panel's «Make cloth» (masks, avoidOthers, the inner flaps removed when the field is ready); the field ready, nothing running. The key, or null.
    /// </summary>
    static ClothGarmentKey? PanelCloth(Host h, string br, string part, string renderer, bool place = true)
    {
        if (place)
        {
            h.Ok(new { cmd = "obj.transform", key = br, pos = new[] { 0f, 10f, 0f } }, "her root at (0, 10, 0)");
            h.Rt.ApplyNow();
            h.Frames(3);
        }
        var mk = h.Ops.DrapeMakeCloth(br, part, renderer, true, true, ExecuteOptions.From(CommandSource.User));
        var made = mk.Value as DrapeMakeResult;
        if (!Check("«Make cloth» on " + renderer + " (present)", mk.Ok && made != null, mk.Message)) return null;
        h.Until(() => made.Flaps.All(x => x.Done) && h.Part.DrapeField(br).State == "ready" && h.Part.Busy(br) == ClothBusy.None, 60);
        h.Rt.ApplyNow();
        h.Frames(2);
        var w = Worn(h, br, part, renderer);
        if (!Check("«Make cloth» on " + renderer + ": the instance, the field ready, nothing running (present)", w != null && h.Part.Instance(br, w.Key) != null && h.Part.DrapeField(br).State == "ready" && h.Part.Busy(br) == ClothBusy.None,
                   $"instance {(w == null ? "none" : (h.Part.Instance(br, w.Key) != null).ToString())}, field {h.Part.DrapeField(br).State}, busy {h.Part.Busy(br)}, flaps {made.Flaps.Count} done {made.Flaps.All(x => x.Done)}")) return null;
        return w.Key;
    }

    /// <summary>The two variants of a group (the lead's rule of 05:47): the fixture's plain use at the origin, and the panel's way at (0, 10, 0).</summary>
    static readonly bool[] Variants = { false, true };
    static string VariantText(bool panel) => panel ? "panel: root (0, 10, 0), «Make cloth»" : "use at the origin";

    /// <summary>The particles of an instance in no kept triangle (strays: pinned to the skin, never drawn).</summary>
    static bool[] StrayMask(ClothInstance inst)
    {
        var f = inst.Sim.State.Flags;
        var m = new bool[f.Length];
        for (int i = 0; i < m.Length; i++) m[i] = (f[i] & ClothFlags.Stray) != 0;
        return m;
    }

    static void Headless_C_Slide()
    {
        foreach (var (id, part, renderer, by, below, floor) in new[]
        {
            ("OD2", "clothes:bottom", BottomRenderer, 10.5f, true, "none"), ("OD2", "clothes:bottom", BottomRenderer, 10.5f, true, "feet"),
            ("OD4", "clothes:top", TopRenderer, 7.5f, false, (string)null),
        })
        foreach (bool panel in Variants)
        {
            Group(id, below ? $"cloth.slide of BR-Chan's bottom's waist band by +10.5 (floor {floor}): at its end at the feet, steps <= 4 ceil(L / 0.05) + 120, strain p99 <= 1.5, one entry, undo bit for bit (the lead's terms of 03:51)"
                            : "cloth.slide of BR-Chan's top's hem band by +7.5 (whole): above the head's top, inside 0 at the end", () =>
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    if (floor != null) h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor } }, "floor " + floor);
                    var key = panel ? PanelCloth(h, br, part, renderer) : Use(h, br, part, ClothPartEntry.ModeStill, renderer);
                    if (key == null) return;
                    var field = BakeField(h, br);
                    if (field == null) return;
                    Info($"variant: {VariantText(panel)}");
                    string vt = panel ? "; " + VariantText(panel) : "";
                    var (soles, headTop) = BodySpan(field);
                    float floorY = ClothFloor.FeetOf(h.Rt.FindChara(br));
                    var rows = h.Part.Openings(br, key.Value);
                    var main = rows?.FirstOrDefault(o => o.Main);
                    Info($"{renderer}: openings {string.Join(", ", rows.Select(o => o.Name + (o.Kind == ClothOpeningKinds.Band ? "[band " + o.Particles.Length + "]" : "#" + o.Loop) + (o.Main ? "*" : "") + " remaining " + F(o.Remaining, 3)))}; body y {F(soles, 3)} .. {F(headTop, 3)}; the feet's floor {F(floorY, 3)}");
                    if (!Check($"{id}: a main band (present: the openings listed)", main != null && main.Kind == ClothOpeningKinds.Band, main == null ? "none" : main.Name)) return;
                    var inst = Inst(h, br, key.Value);
                    var x0 = Here(h, br, key.Value);
                    var l0 = EdgeLengths(inst, x0);
                    var own = Deep(field, x0, 0.05f);
                    var ring = new HashSet<int>(main.Particles);
                    ulong copyBefore = MeshHash(inst.Copy);
                    string drapeBefore = BlockOf(h, br).Find(key.Value)?.Drape ?? "-";
                    int undoBefore = h.Session.Commands.UndoList.Count;
                    float planned = below ? Math.Min(by, main.Remaining) : by;
                    int bound = 4 * (int)Math.Ceiling(planned / 0.05) + 120;
                    // OD3b (the lead's 04:03 (3)): every step, the particles deeper than 0.05 beyond the start's own (depth, steps), the inside streaks of the
                    // particles that start outside, the ring particles deeper than 0.15 for 3 consecutive steps (the parts `crossed` must name)
                    int worstCount = 0, worstStep = -1;
                    float worstDepth = 0f;
                    var deepSeen = new Dictionary<int, (int first, int last, float depth)>();
                    var startInside = new HashSet<int>();
                    for (int p = 0; p < x0.Length; p++) if (field.Sample(x0[p], out float ds, out _) && ds < 0f) startInside.Add(p);
                    var streak = new int[x0.Length];
                    var maxStreak = new int[x0.Length];
                    var deepRun = new int[x0.Length];
                    var crossedSeen = new List<string>();
                    float heldDeepest = 0f;
                    var cs = h.Part.CharaState(br);
                    var deepStreak = new int[x0.Length];
                    var windows = new List<string>();
                    var open = new (int first, int last, int count, float deepest, int deepP, int streak)?[2];
                    var classStreak = new int[2];
                    void Close(int c)
                    {
                        if (open[c] == null) return;
                        var w = open[c].Value;
                        cs.NearestPartName(Here(h, br, key.Value)[w.deepP], out string wp);
                        windows.Add($"{(c == 0 ? "ring" : "held/free")} steps {w.first}-{w.last}: at most {w.count} at once, deepest {F(w.deepest, 4)} (particle {w.deepP}, nearest {wp}), longest streak {w.streak}");
                        open[c] = null;
                    }
                    ClothPart.SessionStepProbe = (node, i, step) =>
                    {
                        if (node != br || !i.Key.Equals(key.Value)) return;
                        var x = i.Sim.State.X;
                        int count = 0;
                        for (int p = 0; p < x.Length; p++)
                        {
                            bool got = field.Sample(x[p], out float d, out _);
                            bool inside = got && d < 0f;
                            streak[p] = inside && !startInside.Contains(p) ? streak[p] + 1 : 0;
                            if (streak[p] > maxStreak[p]) maxStreak[p] = streak[p];
                            if (ring.Contains(p))
                            {
                                deepRun[p] = got && d < -0.15f ? deepRun[p] + 1 : 0;
                                if (deepRun[p] == 3) { cs.NearestPartName(x[p], out string part); if (part != null && !crossedSeen.Contains(part)) crossedSeen.Add(part); }
                            }
                            if (own.Contains(p) || !got || !(d < -0.05f)) continue;
                            count++;
                            if (-d > worstDepth) worstDepth = -d;
                            if (!ring.Contains(p) && -d > heldDeepest) heldDeepest = -d;
                            deepSeen[p] = deepSeen.TryGetValue(p, out var e) ? (e.first, step, Math.Max(e.depth, -d)) : (step, step, -d);
                        }
                        if (count > worstCount) { worstCount = count; worstStep = step; }
                        // the windows of each class: a particle deeper than 0.05 beyond the start's own
                        for (int c = 0; c < 2; c++)
                        {
                            int n = 0, dp = -1, longest = 0;
                            float deepest = 0f;
                            for (int p = 0; p < x.Length; p++)
                            {
                                if ((c == 0) != ring.Contains(p)) continue;
                                bool deep = !own.Contains(p) && field.Sample(x[p], out float dd, out _) && dd < -0.05f && (deepest = Math.Max(deepest, -dd)) >= 0f;
                                if (deep && field.Sample(x[p], out float d2, out _) && -d2 >= deepest) dp = p;
                                deepStreak[p] = deep ? deepStreak[p] + 1 : 0;
                                if (deep) { n++; longest = Math.Max(longest, deepStreak[p]); }
                            }
                            if (n == 0) { Close(c); continue; }
                            classStreak[c] = Math.Max(classStreak[c], longest);
                            var w = open[c] ?? (step, step, 0, 0f, dp, 0);
                            open[c] = (w.first, step, Math.Max(w.count, n), Math.Max(w.deepest, deepest), deepest >= w.deepest ? dp : w.deepP, Math.Max(w.streak, longest));
                        }
                    };
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = "Slide";
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    DrapeRun run;
                    int frames;
                    try
                    {
                        run = h.Part.BeginSession(br, key.Value, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = by, Relax = true }, o);
                        frames = h.Until(() => run.Done, 180);
                    }
                    finally { ClothPart.SessionStepProbe = null; }
                    Close(0);
                    Close(1);
                    double secs = sw.Elapsed.TotalSeconds;
                    var r = run.Session;
                    var x1 = Here(h, br, key.Value);
                    var st = StrainOf(EdgeLengths(inst, x1), l0);
                    // the lead's 05:47 (A): what a slide did is measured on the DRAWN garment (particles in a kept triangle); strays stay on the skin (7.2's
                    // stray rule) and are printed apart
                    var stray = StrayMask(inst);
                    var drawn = Enumerable.Range(0, x1.Length).Where(p => !stray[p]).Select(p => x1[p]).ToList();
                    var strays = Enumerable.Range(0, x1.Length).Where(p => stray[p]).Select(p => x1[p]).ToList();
                    int insideEnd = 0;
                    foreach (var p in drawn) if (field.Sample(p, out float d, out _) && d < 0f) insideEnd++;
                    float hi = drawn.Max(p => p.y), lo = drawn.Min(p => p.y);
                    Info($"strays (in no triangle, not judged in a slide): {strays.Count}{(strays.Count > 0 ? ", y " + F(strays.Min(p => p.y), 3) + " .. " + F(strays.Max(p => p.y), 3) : "")}");
                    var after = h.Part.Openings(br, key.Value)?.FirstOrDefault(q => q.Main);
                    float bandRemaining = after?.Remaining ?? float.NaN;
                    Info($"run {(run.ErrorCode == null ? "ok" : run.ErrorCode + " " + run.Error)} in {F(secs, 2)} s ({frames} frames); steps {r?.Steps} (bound {bound} for L {F(planned, 3)}), relax {r?.RelaxSteps}, settled {r?.Settled}, moved {F(r?.Moved ?? 0, 3)}, atEnd {r?.AtEnd}, stuck {r?.Stuck} {r?.StuckAt}; garment y {F(lo, 3)} .. {F(hi, 3)}; the band's remaining arclength now {F(bandRemaining, 3)}; strain p50 {F(st.p50, 3)}, p99 {F(st.p99, 3)}, max {F(st.max, 3)}; inside now {insideEnd}");
                    // OD3's location (report: the lead reads it before anything changes)
                    var located = deepSeen.OrderByDescending(kv => kv.Value.depth).Take(8).Select(kv =>
                    {
                        int p = kv.Key;
                        string kind = ring.Contains(p) ? "ring" : (main.Hold == ClothSlideHold.Garment ? "held" : "free");
                        var xp = x0[p];
                        string crease = "-";
                        if (field.Sample(xp, out float d0, out Unity.Mathematics.float3 g0) && Unity.Mathematics.math.lengthsq(g0) > 1e-12f)
                        {
                            var gn = Unity.Mathematics.math.normalize(g0);
                            var q = (Unity.Mathematics.float3)xp - gn * d0;
                            if (field.Sample(q, out float d1, out Unity.Mathematics.float3 g1) && Unity.Mathematics.math.lengthsq(g1) > 1e-12f)
                                crease = (Unity.Mathematics.math.dot(gn, Unity.Mathematics.math.normalize(g1)) < 0f).ToString();
                        }
                        h.Part.CharaState(br).NearestPartName(xp, out string nearPart);
                        return $"particle {p} ({kind}) steps {kv.Value.first}-{kv.Value.last}, depth {F(kv.Value.depth, 4)}, start {V(xp)}, nearest part {nearPart}, a crease at its start {crease}";
                    }).ToList();
                    Info($"OD3 every step: the most particles deeper than 0.05 beyond the start's own {worstCount} (at step {worstStep}), the deepest {F(worstDepth, 4)}, particles seen {deepSeen.Count}: {string.Join("; ", located)}; the start's own {own.Count}");
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var undo = h.Session.Commands.UndoList;
                    if (below)
                    {
                        float belowFloor = 0f;
                        foreach (var p in drawn) belowFloor = Math.Max(belowFloor, floorY - p.y);
                        bool floorOk = floor != "feet" || belowFloor <= 0.02f;
                        Check($"OD2 (floor {floor}{vt}): atEnd, not stuck, the band within 0.5 of the end, the highest point within 0.5 above the ankles, steps <= {bound}, p99 <= 1.5, one entry «Slide»{(floor == "feet" ? ", none more than 0.02 below the floor" : "")} (present: the band moved >= 8)",
                              run.ErrorCode == null && r != null && r.AtEnd && !r.Stuck && r.Moved >= 8f && bandRemaining <= 0.5f && hi - main.LimbEnd.y <= 0.5f && r.Steps <= bound && st.p99 <= 1.5f && undo.Count == undoBefore + 1 && undo[0].Label == "Slide" && floorOk,
                              $"moved {F(r?.Moved ?? 0, 3)}, atEnd {r?.AtEnd}, stuck {r?.Stuck}, remaining {F(bandRemaining, 3)}, highest {F(hi, 3)} vs the ankles' height {F(main.LimbEnd.y, 3)}, steps {r?.Steps}, p99 {F(st.p99, 3)}, entries {undoBefore} -> {undo.Count}, below the floor by at most {F(belowFloor, 3)}");
                    }
                    else
                        Check($"OD4{vt}: above the head's top, inside 0 at the end (present: the ring moved >= 7)",
                              run.ErrorCode == null && r != null && r.Moved >= 7f && lo > headTop && insideEnd == 0,
                              $"moved {F(r?.Moved ?? 0, 3)}, lowest {F(lo, 3)} vs the head's top {F(headTop, 3)}, inside {insideEnd}, steps {r?.Steps}, p99 {F(st.p99, 3)}");
                    current = "OD3";
                    string tag = id + (floor != null ? " floor " + floor : "") + vt;
                    int deepAfter = Deep(field, x1, 0.05f).Count(q => !own.Contains(q));
                    Check($"OD3a ({tag}): after the release and the relax no particle deeper than 0.05 beyond the start's own (present: the start count {own.Count})", deepAfter == 0, $"{deepAfter} deeper");
                    int heldStreak = 0, ringStreak = 0;
                    for (int q = 0; q < maxStreak.Length; q++) { if (ring.Contains(q)) ringStreak = Math.Max(ringStreak, maxStreak[q]); else heldStreak = Math.Max(heldStreak, maxStreak[q]); }
                    var crossed = r?.Crossed ?? new List<string>();
                    bool sameParts = new HashSet<string>(crossed).SetEquals(crossedSeen);
                    Info($"OD3b ({tag}, report only, the lead's 04:13 (5)): windows {windows.Count}: {string.Join("; ", windows)}; Crossed [{string.Join(", ", crossed)}] (the test's own count of ring particles deeper than 0.15 for 3 steps: [{string.Join(", ", crossedSeen)}]); held / free deepest {F(heldDeepest, 4)}; the most at once {worstCount} at step {worstStep}, deepest overall {F(worstDepth, 4)}");
                    Check($"OD3b ({tag}): no ring particle deeper than 0.05 for more than 60 steps; held / free never deeper than 0.2 nor deeper than 0.05 for more than 40 steps; Crossed names exactly the parts of the ring particles deeper than 0.15 for 3 steps (present: windows {windows.Count})",
                          classStreak[0] <= 60 && heldDeepest <= 0.2f && classStreak[1] <= 40 && sameParts,
                          $"ring longest {classStreak[0]}, held / free longest {classStreak[1]}, held / free deepest {F(heldDeepest, 4)}, Crossed [{string.Join(", ", crossed)}] vs [{string.Join(", ", crossedSeen)}]");
                    current = id;
                    var u = h.Session.Commands.Undo();
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    inst = Inst(h, br, key.Value);
                    ulong copyUndo = MeshHash(inst.Copy);
                    string drapeUndo = BlockOf(h, br).Find(key.Value)?.Drape ?? "-";
                    if (below)
                        Check($"OD2 (floor {floor}{vt}): undo gives the drape before bit for bit", u.Ok && copyUndo == copyBefore && drapeUndo == drapeBefore,
                              $"undo {u.Code ?? "ok"}, copy {copyUndo:x16} vs {copyBefore:x16}, drape {drapeUndo} vs {drapeBefore}");
                    Measure($"{id}{(floor != null ? " floor " + floor : "")}{vt} slide by {by}: {r?.Steps} steps + relax {r?.RelaxSteps}, {F(secs, 2)} s (Editor; {Load()})");
                }
                finally { ClothPart.SessionStepProbe = null; h.Dispose(); }
            });
        }
    }

    /// <summary>OD11 (the lead's 04:30 (5)): the way back - four trips; the way back not stuck and equal to the way out within 0.05; each particle's distance
    /// from its start <= 0.4 on average and <= 1.0 at p95; p99 strain printed (the bottom's <= 2.0). ON10: the way back is not an undo.</summary>
    static void Headless_E_WayBack()
    {
        Group("OD11", "the way back: her bottom to the ankles and back, down 4 and back; her top's hem up 3 and back, up 1 and back", () =>
        {
            foreach (var (part, renderer, by) in new[] { ("clothes:bottom", BottomRenderer, 10.5f), ("clothes:bottom", BottomRenderer, 4f), ("clothes:top", TopRenderer, 3f), ("clothes:top", TopRenderer, 1f) })
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    var key = panel ? PanelCloth(h, br, part, renderer) : Use(h, br, part, ClothPartEntry.ModeStill, renderer);
                    if (key == null || BakeField(h, br) == null) continue;
                    string vt = panel ? " (" + VariantText(panel) + ")" : "";
                    var main = h.Part.Openings(br, key.Value)?.FirstOrDefault(o => o.Main);
                    if (main == null) { Check($"OD11 {renderer}{vt}: a main band", false, "none"); continue; }
                    var inst = Inst(h, br, key.Value);
                    var x0 = Here(h, br, key.Value);
                    var l0 = EdgeLengths(inst, x0);
                    var crossed = new List<string>();
                    int steps = 0;
                    float outMoved = 0f, backMoved = 0f;
                    bool backStuck = true;
                    string backAt = null;
                    foreach (bool back in new[] { false, true })
                    {
                        float amount = back ? -outMoved : by;
                        double ringArc = double.NaN, targetArc = double.NaN;
                        ClothPart.SessionStepProbe = (node, si, step) =>
                        {
                            if (node != br) return;
                            var sx = si.Sim.State.X;
                            var gr = si.Sim.Grabs;
                            double pr = 0, pt = 0;
                            int nr = 0;
                            for (int gi = 0; gi < gr.Id.Length; gi++)
                            {
                                int id = gr.Id[gi] - 0x73100000;
                                if (id < 0 || id >= main.Particles.Length) continue;
                                pr += main.ProjectOnPath(sx[gr.Particle[gr.Start[gi]]]);
                                pt += main.ProjectOnPath(gr.Target1[gi]);
                                nr++;
                            }
                            if (nr > 0) { ringArc = pr / nr; targetArc = pt / nr; }
                        };
                        DrapeRun run;
                        try
                        {
                            run = h.Part.BeginSession(br, key.Value, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = amount, Relax = true }, ExecuteOptions.NotRecorded);
                            h.Until(() => run.Done, 180);
                        }
                        finally { ClothPart.SessionStepProbe = null; }
                        // R-F (the stuck rule's sign): a slide is called stuck only when its ring is BEHIND its targets in the move's direction
                        float dirMove = amount < 0f ? -1f : 1f;
                        bool stuckNow = run.Session?.Stuck ?? false;
                        Check($"OD11 {renderer} {F(by, 1)} {(back ? "back" : "out")}{vt}: called stuck only when the ring is behind its targets in the move's direction",
                              !stuckNow || dirMove * (targetArc - ringArc) > 0.0,
                              $"stuck {stuckNow}, the ring's mean arclength at the last step {F(ringArc, 4)}, its targets' {F(targetArc, 4)} (the move's direction {dirMove})");
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var r = run.Session;
                        if (!back) outMoved = r?.Moved ?? 0f;
                        else { backMoved = r?.Moved ?? 0f; backStuck = r == null || r.Stuck; backAt = r?.StuckAt; }
                        steps += (r?.Steps ?? 0) + (r?.RelaxSteps ?? 0);
                        foreach (var c in r?.Crossed ?? new List<string>()) if (!crossed.Contains(c)) crossed.Add(c);
                        Info($"{renderer}: by {F(amount, 3)}: {(run.ErrorCode ?? "ok")} moved {F(r?.Moved ?? 0, 3)}, steps {r?.Steps} + relax {r?.RelaxSteps} (settled {r?.Settled}), atEnd {r?.AtEnd}, stuck {r?.Stuck} {r?.StuckAt}, Crossed [{string.Join(", ", r?.Crossed ?? new List<string>())}]");
                    }
                    var x1 = Here(h, br, key.Value);
                    // the drawn garment (the lead's 05:47 (A)): strays stay on the skin in a slide
                    var stray = StrayMask(inst);
                    var dist = x0.Select((p, i) => (p, i)).Where(t => !stray[t.i]).Select(t => Vector3.Distance(t.p, x1[t.i])).OrderBy(v => v).ToList();
                    var st = StrainOf(EdgeLengths(inst, x1), l0);
                    float mean = dist.Average(), p95 = dist[(int)Math.Min(dist.Count - 1, Math.Floor(0.95 * (dist.Count - 1)))];
                    bool bottom = part == "clothes:bottom";
                    Check($"OD11 {renderer} {F(by, 1)} and back{vt}: the way back not stuck and equal to the way out within 0.05, each particle within 0.4 of its start on average and 1.0 at p95{(bottom ? ", p99 strain <= 2.0" : "")} (present: the way out moved {F(outMoved, 3)})",
                          !backStuck && Math.Abs(outMoved + backMoved) <= 0.05f && mean <= 0.4f && p95 <= 1.0f && (!bottom || st.p99 <= 2.0f) && outMoved > 0.5f,
                          $"out {F(outMoved, 3)}, back {F(backMoved, 3)} (stuck {backStuck} {backAt}); distance mean {F(mean, 4)}, p95 {F(p95, 4)}, max {F(dist[dist.Count - 1], 4)}; strain p50 {F(st.p50, 3)}, p99 {F(st.p99, 3)}; steps {steps}; Crossed [{string.Join(", ", crossed)}]");
                    Measure($"OD11 {renderer} {F(by, 1)} and back{vt}: mean {F(mean, 4)}, p95 {F(p95, 4)}, p99 strain {F(st.p99, 3)}");
                }
                finally { h.Dispose(); }
            }
        });
    }

    /// <summary>
    /// OD13 (the lead's ruling after C53, 04:5x): a slide cancelled after it moved >= 0.5 (a command's, the tool's press, the press's catch-up after its release)
    /// restores the shape and makes no entry: the run cancelled, the copy's bits and the block's drape as before, the undo list unchanged, no exception logged.
    /// OD14 (contract R11): a slide's and a take-off's entry while the character plays answer busy cloth.followPlays after the wait by real time (at most
    /// 0.5 s + 1 s) and start nothing; the same entries on the still character begin after it was watched 0.5 s.
    /// OD15: a capture's wait (FinishSessionNow) while the tool's slide catches up after its release runs the catch-up, the release and the relax to the
    /// commit: true, the session gone, one entry, not busy.
    /// </summary>
    static void Headless_C3_SlideCancel()
    {
        Group("OD13", "a slide cancelled after it moved >= 0.5 (command, press, catch-up): no entry, the copy bit-equal, no exception", () =>
        {
            foreach (var how in new[] { "command", "press", "catch-up" })
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                string vt = panel ? " (" + VariantText(panel) + ")" : "";
                var logged = new List<string>();
                Application.LogCallback hook = (msg, stack, type) => { if (type == LogType.Exception || type == LogType.Error) logged.Add(type + ": " + msg); };
                Application.logMessageReceived += hook;
                try
                {
                    if (keys == null) continue;
                    var key = keys[0];
                    var inst = Inst(h, br, key);
                    ulong before = MeshHash(inst.Copy);
                    string drape0 = BlockOf(h, br).Find(key)?.Drape ?? "-";
                    int undo0 = h.Session.Commands.UndoList.Count;
                    var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                    if (!Check($"OD13 {how}{vt}: the main band (present)", main != null, "none")) continue;
                    var x0 = Here(h, br, key);
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = "Slide";
                    DrapeRun run;
                    if (how == "command") run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = 3f, Relax = true }, o);
                    else
                    {
                        run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, At = main.Centre, Radius = 0.4f, Relax = true }, o);
                        h.Until(() => run.Done || (h.Part.SessionOf(br)?.Steps ?? 0) > 0 || h.Part.SessionMove(br, main.PointOnPath(main.ProjectOnPath(main.Centre) + 3f)), 30);
                        h.Part.SessionMove(br, main.PointOnPath(main.ProjectOnPath(main.Centre) + 3f));
                        if (how == "catch-up")
                        {
                            h.Until(() => run.Done || (h.Part.SessionOf(br)?.Steps ?? 0) >= 20, 30);
                            h.Part.SessionRelease(br, true);
                        }
                    }
                    h.Until(() => run.Done || (h.Part.SessionOf(br)?.Steps ?? 0) >= 60, 60);
                    int steps = h.Part.SessionOf(br)?.Steps ?? -1;
                    var x = Here(h, br, key);
                    float moved = 0f;
                    for (int i = 0; i < x.Length && i < x0.Length; i++) moved = Math.Max(moved, Vector3.Distance(x[i], x0[i]));
                    int cancelled = -1;
                    string threw = null;
                    try { cancelled = h.Part.CancelSession(br); }
                    catch (Exception e) { threw = e.GetType().Name + ": " + e.Message; }
                    h.Until(() => run.Done, 10);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    inst = Inst(h, br, key);
                    ulong after = MeshHash(inst.Copy);
                    string drape1 = BlockOf(h, br).Find(key)?.Drape ?? "-";
                    Check($"OD13 {how}{vt}: cancelled after it moved >= 0.5, no entry, the copy's bits and the drape as before, no exception",
                          moved >= 0.5f && threw == null && cancelled == 1 && run.Done && run.ErrorCode == ClothPart.Unavailable && h.Session.Commands.UndoList.Count == undo0 &&
                          after == before && drape1 == drape0 && logged.Count == 0 && h.Part.Busy(br) == ClothBusy.None,
                          $"steps at the cancel {steps}, moved (largest particle) {F(moved, 3)}, cancelled {cancelled}, threw {threw ?? "none"}, run {run.ErrorCode} {run.Error}, " +
                          $"undo {h.Session.Commands.UndoList.Count} vs {undo0}, copy {after:x16} vs {before:x16}, drape {(drape1 == drape0 ? "same" : drape1 + " vs " + drape0)}, " +
                          $"logged {logged.Count}{(logged.Count > 0 ? " (" + Short(logged[0]) + ")" : "")}, busy {h.Part.Busy(br)}");
                }
                finally { Application.logMessageReceived -= hook; h.Dispose(); }
            }
        });

        Group("OD15", "a capture's wait during a released slide's catch-up runs it to its commit: one entry, not busy", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                string vt = panel ? " (" + VariantText(panel) + ")" : "";
                try
                {
                    if (keys == null) continue;
                    var key = keys[0];
                    int undo0 = h.Session.Commands.UndoList.Count;
                    var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                    if (!Check($"OD15{vt}: the main band (present)", main != null, "none")) continue;
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = "Slide";
                    var run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, At = main.Centre, Radius = 0.4f, Relax = true }, o);
                    h.Until(() => run.Done || (h.Part.SessionOf(br)?.Steps ?? 0) > 0 || h.Part.SessionMove(br, main.PointOnPath(main.ProjectOnPath(main.Centre) + 3f)), 30);
                    h.Part.SessionMove(br, main.PointOnPath(main.ProjectOnPath(main.Centre) + 3f));
                    h.Until(() => run.Done || (h.Part.SessionOf(br)?.Steps ?? 0) >= 20, 30);
                    h.Part.SessionRelease(br, true);
                    var info = h.Part.SessionOf(br);
                    if (!Check($"OD15{vt}: the released slide is catching up (present)", !run.Done && info != null && info.CatchingUp,
                               info == null ? "no session, run " + run.ErrorCode + " " + run.Error : $"catching up {info.CatchingUp}, relaxing {info.Relaxing}, steps {info.Steps}")) continue;
                    bool ok = h.Part.FinishSessionNow(br);
                    h.Rt.ApplyNow();
                    int undo = h.Session.Commands.UndoList.Count;
                    Check($"OD15{vt}: a capture's wait during a released slide's catch-up runs it to its commit: true, the session gone, one entry «Slide», not busy",
                          ok && h.Part.SessionOf(br) == null && run.Done && run.ErrorCode == null && undo == undo0 + 1 && h.Part.Busy(br) == ClothBusy.None,
                          $"finished {ok}, session {(h.Part.SessionOf(br) == null ? "gone" : "still there")}, run done {run.Done} {run.ErrorCode} {run.Error}, " +
                          $"undo {undo} vs {undo0}, busy {h.Part.Busy(br)}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OD14", "R11: a slide and a take-off while the character plays: busy cloth.followPlays after the wait, nothing started; still: they begin after 0.5 s watched", () =>
        {
            // R4: both variants (the lead's 10:2x)
            foreach (bool panel in Variants)
            {
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
            try
            {
                if (keys == null) continue;
                var key = keys[0];
                var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                if (!Check("OD14: the main band (present)" + vt, main != null, "none")) continue;
                int stepsSeen = 0;
                ClothPart.SessionStepProbe = (node, i, step) => { if (node == br) stepsSeen++; };
                try
                {
                    // playing: the idle row at speed 1 (physics and look stay off)
                    Idle(h, br, 0f, 1f);
                    h.Frames(10);
                    bool plays = h.Part.Plays(br);
                    int undo0 = h.Session.Commands.UndoList.Count;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = 1f, Relax = true }, ExecuteOptions.NotRecorded);
                    bool waited = !run.Done;
                    var busyWhile = h.Part.Busy(br);
                    var infoWhile = h.Part.SessionOf(br);
                    h.Until(() => run.Done, 10);
                    Check("OD14 (R-F (i)): while the slide's entry waits, SessionOf reports it: mode slide, the garment, steps 0, stage wait" + vt,
                          infoWhile != null && infoWhile.Mode == DrapeModes.Slide && infoWhile.Key.Equals(key) && infoWhile.Steps == 0 && infoWhile.Stage == ClothPart.WaitStage,
                          infoWhile == null ? "null" : $"mode {infoWhile.Mode}, key {infoWhile.Key.Renderer}, steps {infoWhile.Steps}, stage {infoWhile.Stage}");
                    double secs = sw.Elapsed.TotalSeconds;
                    Check("OD14: a slide while she plays waits, then answers busy cloth.followPlays; no step ran, no entry" + vt,
                          plays && waited && busyWhile == ClothBusy.Session && run.ErrorCode == CommandCodes.Busy && run.Error != null && run.Error.StartsWith(ClothFindings.FollowPlays + ": ") &&
                          run.Error.EndsWith("plays; pause it first") && secs >= 1.4 && secs < 3.0 && stepsSeen == 0 && h.Session.Commands.UndoList.Count == undo0,
                          $"plays {plays}, waited {waited}, busy while waiting {busyWhile}, run {run.ErrorCode} \"{run.Error}\" after {F(secs, 2)} s, steps {stepsSeen}");
                    sw.Restart();
                    var tr = h.Part.TakeOff(br, new TakeOffBegin { Part = "clothes:bottom", StageD = f => OpResult.Success() });
                    bool twaited = !tr.Done;
                    var tinfo = h.Part.SessionOf(br);
                    h.Until(() => tr.Done, 10);
                    Check("OD14 (R-F (i)): while the take-off's entry waits, SessionOf reports it: mode takeoff, the garment, steps 0, stage wait" + vt,
                          tinfo != null && tinfo.Mode == DrapeModes.TakeOff && tinfo.Key.Equals(key) && tinfo.Steps == 0 && tinfo.Stage == ClothPart.WaitStage,
                          tinfo == null ? "null" : $"mode {tinfo.Mode}, key {tinfo.Key.Renderer}, steps {tinfo.Steps}, stage {tinfo.Stage}");
                    secs = sw.Elapsed.TotalSeconds;
                    Check("OD14: a take-off while she plays waits, then answers busy cloth.followPlays; no step ran" + vt,
                          twaited && tr.ErrorCode == CommandCodes.Busy && tr.Error != null && tr.Error.StartsWith(ClothFindings.FollowPlays + ": ") && secs >= 1.4 && secs < 3.0 && stepsSeen == 0 &&
                          (tr.Result?.SlideSteps ?? -1) == 0,
                          $"waited {twaited}, run {tr.ErrorCode} \"{tr.Error}\" after {F(secs, 2)} s, steps {stepsSeen}, slide steps {tr.Result?.SlideSteps}");
                    // a cancel of a waiting entry: cancelled, nothing ran
                    var run3 = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = 1f, Relax = true }, ExecuteOptions.NotRecorded);
                    int c3 = h.Part.CancelSession(br);
                    Check("OD14: a waiting entry is cancelled by CancelSession (no step)" + vt, c3 == 1 && run3.Done && run3.ErrorCode == ClothPart.Unavailable && stepsSeen == 0,
                          $"cancelled {c3}, run {run3.ErrorCode} \"{run3.Error}\", steps {stepsSeen}");
                    // still again (speed 0): the entry begins after she was watched 0.5 s
                    Idle(h, br, 0f, 0f);
                    sw.Restart();
                    var run2 = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = 0.5f, Relax = true }, ExecuteOptions.NotRecorded);
                    h.Until(() => run2.Done, 60);
                    secs = sw.Elapsed.TotalSeconds;
                    Check("OD14: still, the slide begins after the watch and ends ok (steps > 0)" + vt, run2.ErrorCode == null && stepsSeen > 0 && (run2.Session?.Steps ?? 0) > 0,
                          $"run {run2.ErrorCode} {run2.Error} after {F(secs, 2)} s, steps {run2.Session?.Steps}");
                }
                finally { ClothPart.SessionStepProbe = null; }
            }
            finally { h.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ R-F: OD5-OD8 (the stage-1 checks never run before) and the UI's placement

    const string ObstacleCube = "illusion.hs2#400";

    /// <summary>
    /// BR-Chan as the UI's add leaves her (U's play row): her root at (0, 10, 0), physics and look on (the defaults), the pose as loaded; the part made cloth by
    /// the panel's «Make cloth» (masks, avoidOthers, the inner flaps removed when the field is ready), its field ready, she standing still. The key, or null
    /// (a failed setup is a FAIL of PanelCloth's checks).
    /// </summary>
    static ClothGarmentKey? UiPlaced(Host h, string br, string part, string renderer)
    {
        var k = PanelCloth(h, br, part, renderer);
        if (k != null) h.Until(() => h.Part.StillFor(br) >= 0.8, 15);
        return k;
    }

    /// <summary>An item made a box obstacle of the scene (7.1 EC8's way): the base game's cube scaled to <paramref name="size"/> at <paramref name="centre"/>;
    /// null (a failed setup check) when the box as it acts is not that.</summary>
    static string BoxObstacle(Host h, Vector3 centre, Vector3 size)
    {
        string cube = Key(h.Ok(new { cmd = "item.add", @ref = ObstacleCube }, "the cube"));
        h.Rt.ApplyNow();
        var holder = h.Rt.FindItem(cube).Holder;
        var native = ClothColliders.ItemBox(holder, out var nb, 0.7f, 0.6f) ? (Vector3)(nb.HalfExtents * 2f) : Vector3.one;
        // placed and scaled by the documented obj.transform (R-F: Session.Set of transform.scl left the item at its native size, a unit cube)
        h.Ok(new { cmd = "obj.transform", key = cube, pos = new[] { centre.x, centre.y, centre.z }, scale = new[] { size.x / native.x, size.y / native.y, size.z / native.z } }, "the cube placed and scaled");
        h.Rt.ApplyNow();
        var w = h.Rt.Model.Cloth?.Clone() ?? new SceneClothWorld();
        string why = ClothEdits.SetObstacle(w, cube, true, "box", out _);
        if (why != null) { Check("the obstacle " + cube, false, why); return null; }
        var r = h.Session.Commands.Execute(new ClothWorldEditCommand(w.IsEmpty ? null : w), ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the scene's cloth block (the obstacle)", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
        // report only (R-F, OD5 / OB7): the box as it acts
        bool got = ClothColliders.ItemBox(holder, out var acts, 0.7f, 0.6f);
        string info = $"asked centre {V(centre)}, size {V(size)}; as it acts: {(got ? "centre " + V((Vector3)acts.Center) + ", size " + V((Vector3)(acts.HalfExtents * 2f)) : "no box")}, state {h.Part.ObstacleState(cube) ?? "none"}";
        // a fixture that is not what it claims stops its check (the lead's ruling after R-F's located OD5 / OB7)
        bool right = Check("the box obstacle acts at the asked centre and size within 0.01 (setup)",
              got && h.Part.ObstacleState(cube) == "box" && Vector3.Distance((Vector3)acts.Center, centre) <= 0.01f && Vector3.Distance((Vector3)(acts.HalfExtents * 2f), size) <= 0.01f, info);
        return right ? cube : null;
    }

    /// <summary>The panel's 5 cm button through StudioOps (action: 16 ms a frame): the run, the times of the first visible motion (the band's centre >= 0.05 along
    /// the start axis) and of the end, by real time from the call (ms), and the frames.</summary>
    static DrapeRun ActionSlide(Host h, string br, string part, string renderer, ClothOpeningRow main, float by, out double first, out double done, out int frames, out string refused)
    {
        var x0 = Here(h, br, Worn(h, br, part, renderer).Key);
        var ring = main.Particles;
        var c0 = ring.Aggregate(Vector3.zero, (a, p) => a + x0[p]) / ring.Length;
        var axis = main.Axis;
        var o = ExecuteOptions.From(CommandSource.User);
        o.Label = "Slide";
        first = done = -1;
        frames = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = h.Ops.UndressSlide(br, part, renderer, main.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), by, null, action: true, o: o);
        refused = res.Ok ? null : res.Code + " " + res.Message;
        var run = res.Value as DrapeRun;
        var key = Worn(h, br, part, renderer).Key;
        while (run != null && !run.Done && sw.Elapsed.TotalSeconds < 30)
        {
            h.App.Frame(Dt);
            frames++;
            if (first < 0)
            {
                var x = Here(h, br, key);
                var c = ring.Aggregate(Vector3.zero, (a, p) => a + x[p]) / ring.Length;
                if (Math.Abs(Vector3.Dot(c - c0, axis)) >= 0.05f) first = sw.Elapsed.TotalMilliseconds;
            }
            System.Threading.Thread.Sleep(1);
        }
        done = sw.Elapsed.TotalMilliseconds;
        h.Rt.ApplyNow();
        h.Frames(2);
        return run;
    }

    static void Headless_C4_SlideMore()
    {
        Group("OD6", "the panel's 5 cm buttons through StudioOps (action): the session's Moved 0.5 +- 0.05 along its path (the lead's 05:47, ON11), one entry «Slide»; her bottom's waist band and her top's hem band, both ways; at the origin, and as the UI adds her (root (0, 10, 0), physics and look on, «Make cloth»)", () =>
        {
            foreach (bool ui in Variants)
                foreach (var (part, renderer) in new[] { ("clothes:bottom", BottomRenderer), ("clothes:top", TopRenderer) })
                {
                    var h = NewHost();
                    try
                    {
                        string br = ui ? BrChan(h) : BrChan(h, physics: false);
                        ClothGarmentKey? key;
                        if (ui) key = UiPlaced(h, br, part, renderer);
                        else
                        {
                            Idle(h, br);
                            key = Use(h, br, part, ClothPartEntry.ModeStill, renderer);
                            if (key != null && BakeField(h, br) == null) key = null;
                        }
                        if (key == null) continue;
                        string place = ui ? "root (0, 10, 0), physics and look on, «Make cloth»" : "use at the origin";
                        foreach (float by in new[] { 0.5f, -0.5f })
                        {
                            h.Until(() => h.Part.Busy(br) == ClothBusy.None && (!ui || h.Part.StillFor(br) >= 0.8), 15);
                            var main = h.Part.Openings(br, key.Value)?.FirstOrDefault(o => o.Main);
                            if (!Check($"OD6 {renderer} ({place}): a main band (present)", main != null, "none")) break;
                            int undo0 = h.Session.Commands.UndoList.Count;
                            var run = ActionSlide(h, br, part, renderer, main, by, out double first, out double done, out int frames, out string refused);
                            var r = run?.Session;
                            var undo = h.Session.Commands.UndoList;
                            int entries = undo.Count - undo0;
                            Check($"OD6 {renderer} by {F(by, 1)} ({place}): the session's Moved {F(by, 1)} +- 0.05 along the path, one entry «Slide»",
                                  refused == null && run != null && run.ErrorCode == null && r != null && Math.Abs(r.Moved - by) <= 0.05f && entries == 1 && undo[0].Label == "Slide",
                                  $"{refused ?? run?.ErrorCode ?? "ok"} {run?.Error}; commanded {F(by, 3)} along the path, moved {F(r?.Moved ?? 0, 4)}, steps {r?.Steps} + relax {r?.RelaxSteps}, atEnd {r?.AtEnd}, stuck {r?.Stuck} {r?.StuckAt}; entries {entries} ({(entries > 0 ? undo[0].Label : "-")})");
                            Measure($"OD6 {renderer} by {F(by, 1)} ({place}): the first motion >= 0.05 at {F(first, 0)} ms, the end (entry) at {F(done, 0)} ms, {frames} frames, steps {r?.Steps} + relax {r?.RelaxSteps} (headless Editor; {Load()})");
                        }
                    }
                    finally { h.Dispose(); }
                }
        });

        Group("OD5", "stuck: BR-Chan's bottom's waist band slid down against a box obstacle under the garment stops with stuck true, stuckAt named, and commits what it reached (present: the ring stopped >= 0.5 short)", () =>
        {
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    var key = panel ? PanelCloth(h, br, "clothes:bottom", BottomRenderer) : Use(h, br, "clothes:bottom", ClothPartEntry.ModeStill, BottomRenderer);
                    if (key == null) continue;
                    string vt = panel ? " (" + VariantText(panel) + ")" : "";
                    var inst = Inst(h, br, key.Value);
                    var stray = StrayMask(inst);
                    var x0 = Here(h, br, key.Value).Where((p, i) => !stray[i]).ToList();
                    float lo = x0.Min(p => p.y);
                    float x1 = x0.Min(p => p.x), x2 = x0.Max(p => p.x), z1 = x0.Min(p => p.z), z2 = x0.Max(p => p.z);
                    // the box: a seat under the hips standing on the floor (the lead's ruling after R-F's probe: a 0.4 slab is pulled through, ON12): its top
                    // 0.25 under the drawn garment's lowest point, its bottom on the feet's floor, wider and deeper than the garment by 1 unit on every side
                    float top = lo - 0.25f, floorY = ClothFloor.FeetOf(h.Rt.FindChara(br));
                    var size = new Vector3(x2 - x1 + 2f, top - floorY, z2 - z1 + 2f);
                    if (BoxObstacle(h, new Vector3(0.5f * (x1 + x2), 0.5f * (top + floorY), 0.5f * (z1 + z2)), size) == null) continue;
                    if (BakeField(h, br) == null) continue;
                    var main = h.Part.Openings(br, key.Value)?.FirstOrDefault(o => o.Main);
                    if (!Check($"OD5{vt}: the main band (present)", main != null, "none")) continue;
                    float by = (main.Centre.y - top) + 1.5f;
                    int undo0 = h.Session.Commands.UndoList.Count;
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = "Slide";
                    var run = h.Part.BeginSession(br, key.Value, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = by, Relax = true }, o);
                    h.Until(() => run.Done, 180);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var r = run.Session;
                    var undo = h.Session.Commands.UndoList;
                    Check($"OD5{vt}: stuck true, stuckAt named, one entry «Slide» with what it reached (present: the ring stopped >= 0.5 short)",
                          run.ErrorCode == null && r != null && r.Stuck && !string.IsNullOrEmpty(r.StuckAt) && r.Moved <= by - 0.5f && r.Moved > 0f && undo.Count == undo0 + 1 && undo[0].Label == "Slide",
                          $"{run.ErrorCode ?? "ok"} {run.Error}; by {F(by, 3)} (the box's top {F(top, 3)}, the band's centre {F(main.Centre.y, 3)}); moved {F(r?.Moved ?? 0, 3)}, stuck {r?.Stuck} at {r?.StuckAt}, steps {r?.Steps} + relax {r?.RelaxSteps}; entries {undo.Count - undo0}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OD7", "«Loosen»: BR-Chan's bottom's maxDistance set to 1.0 (10 cm) through StudioOps, then the automatic «Let it fall»: entries «Cloth» then «Drape»; the bottom moves p50 >= 0.1", () =>
        {
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    var key = panel ? PanelCloth(h, br, "clothes:bottom", BottomRenderer) : Use(h, br, "clothes:bottom", ClothPartEntry.ModeStill, BottomRenderer);
                    if (key == null || BakeField(h, br) == null) continue;
                    string vt = panel ? " (" + VariantText(panel) + ")" : "";
                    var stray = StrayMask(Inst(h, br, key.Value));
                    var x0 = Here(h, br, key.Value);
                    int undo0 = h.Session.Commands.UndoList.Count;
                    var o1 = ExecuteOptions.From(CommandSource.User);
                    o1.Label = "Cloth";
                    var set = h.Ops.ClothSet(br, "clothes:bottom", BottomRenderer, new Newtonsoft.Json.Linq.JObject { [ClothValues.MaxDistance] = 1.0 }, StudioOps.ClothScopePart, o1);
                    var o2 = ExecuteOptions.From(CommandSource.User);
                    o2.Label = "Drape";
                    var fall = h.Ops.ClothSettle(br, new[] { "clothes:bottom" }, null, o2);
                    h.Until(() => h.Part.Busy(br) == ClothBusy.None, 120);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var x1 = Here(h, br, key.Value);
                    var d = x0.Select((p, i) => (p, i)).Where(t => !stray[t.i]).Select(t => Vector3.Distance(t.p, x1[t.i])).OrderBy(v => v).ToList();
                    float p50 = d[d.Count / 2];
                    var undo = h.Session.Commands.UndoList;
                    int entries = undo.Count - undo0;
                    Check($"OD7{vt}: entries «Cloth» then «Drape»; the bottom's particles moved p50 >= 0.1",
                          set.Ok && fall.Ok && entries == 2 && undo[1].Label == "Cloth" && undo[0].Label == "Drape" && p50 >= 0.1f,
                          $"set {(set.Ok ? "ok" : set.Code + " " + set.Message)}, fall {(fall.Ok ? "ok" : fall.Code + " " + fall.Message)}; entries {entries} ({string.Join(", ", undo.Take(Math.Max(0, entries)).Reverse().Select(u => u.Label))}); moved p50 {F(p50, 4)}, max {F(d[d.Count - 1], 4)}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OD8", "pull out: HERO107's right sleeve slid past the hand (its remaining arclength + its radius + 0.3) reads left (present: the ring moved >= its remaining arclength to the hand)", () =>
        {
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string he = Hero(h, physics: false);
                    Idle(h, he);
                    var key = panel ? PanelCloth(h, he, "clothes:top", HeroTopRenderer) : Use(h, he, "clothes:top", ClothPartEntry.ModeStill, HeroTopRenderer);
                    if (key == null || BakeField(h, he) == null) continue;
                    string vt = panel ? " (" + VariantText(panel) + ")" : "";
                    var sl = h.Part.Openings(he, key.Value)?.FirstOrDefault(o => o.Name == ClothOpeningNames.SleeveR);
                    if (!Check($"OD8{vt}: HERO107's top has a right sleeve (present)", sl != null, "none")) continue;
                    float by = sl.Remaining + sl.Radius + 0.3f;
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = "Slide";
                    var run = h.Part.BeginSession(he, key.Value, new DrapeBegin { Mode = DrapeModes.Slide, Opening = sl.Index, By = by, Relax = true }, o);
                    h.Until(() => run.Done, 180);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var r = run.Session;
                    var after = h.Part.Openings(he, key.Value)?.FirstOrDefault(q => q.Name == ClothOpeningNames.SleeveR);
                    Check($"OD8{vt}: the right sleeve reads left after the slide (present: moved >= its remaining arclength)",
                          run.ErrorCode == null && r != null && r.Moved >= sl.Remaining && after != null && after.Left,
                          $"{run.ErrorCode ?? "ok"} {run.Error}; by {F(by, 3)} (remaining {F(sl.Remaining, 3)}, radius {F(sl.Radius, 3)}); moved {F(r?.Moved ?? 0, 3)}, stuck {r?.Stuck} {r?.StuckAt}, steps {r?.Steps} + relax {r?.RelaxSteps}; after: left {after?.Left}, remaining {F(after?.Remaining ?? float.NaN, 3)}, centre to the path's end {(after == null ? "-" : F(after.ProjectOnPath(after.Centre) - after.PathLength, 3))}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
