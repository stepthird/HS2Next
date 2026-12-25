// DrapeTest, the session, the field and the re-settle on BR-Chan (Idle_00 paused, physics and look off):
//   DF1  field progress: a bake at 0.05 reads at least 3 distinct progress values rising to 1 (the values printed)
//   DF2  cancel: at progress > 0 CancelField reads cancelled in the same frame; a waiting settle ends with no entry; the drape unchanged; the field's
//        bytes 0 after its jobs end (present: a settle was waiting)
//   DF3  a cancel and a request in one frame give one bake; a newer request supersedes
//   DD1  (spec 7.4a) the top's front hem particle nearest cf_J_Spine01 + (0, -1.5, 1) in that bone's space lifted 1 unit along the bone's up axis
//        (radius 0.4, strength 1, 120 steps): centre at release >= 0.9; relax settled within 120; centre at commit >= 0.9 x at release; nothing below
//        -0.3 in the field; one entry «Drag»; undo gives the drape before bit for bit
//   DD15 (spec 7.4a, P2c) U's play gesture of DD3 through the API at 12 particles of the rested top (every n/120-th: a press, the target 0.4 then 0.8
//        down over two frames, held 10 frames, a plain release): >= 11 settle within 120; each commit / release ratio >= 0.9
//   DD1x (spec 7.4a) S0-2's forward pull of the top (3 units in front of cf_J_Spine01 to 1 forward and 0.5 down): centre at commit >= 0.9 x at release;
//        the session commits (at the relax's cap allowed); DN6 printed (the release's contacts-only passes, the relax)
//   DD4  a cancel of a scripted drag: the drape bit-equal to before, no entry (present: the drag had moved > 0.1)
//   DJ1  a keep-shape re-settle Idle_00 t 0 -> 0.5 of the draped top: settled within the cap; moves p50 <= 0.02; pins follow (<= 1e-5 of the skinned
//        drape; pins and frozen set on particles' representative vertices); frozen particles 0 in the solve and their render vertices' bind offsets
//        bit-equal after the commit (spec 7.4a); seams kept; one entry «Drape» keeping the frozen render vertices (present: the pose moved >= 1,000 vertices)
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

public static partial class DrapeTest
{
    /// <summary>A fresh host with BR-Chan paused at Idle_00 t (physics and look off) and her top as a still instance; null key when it failed.</summary>
    static (Host h, string br, ClothGarmentKey? top) TopScene(float time = 0f)
    {
        var h = NewHost();
        string br = BrChan(h, physics: false);
        Idle(h, br, time, 0f);
        h.Frames(5);
        var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
        return (h, br, top);
    }

    static ClothRun SettleNow(Host h, string k, IReadOnlyList<ClothGarmentKey> keys, int? steps, ExecuteOptions o)
    {
        var run = h.Part.Settle(k, keys, steps, o);
        h.Until(() => run.Done);
        if (!run.Done) Check("the settle ended within 120 s", false);
        h.Rt.ApplyNow();
        return run;
    }

    static DrapeRun RunSession(Host h, string k, ClothGarmentKey key, DrapeBegin b, ExecuteOptions o, Action<DrapeRun> eachFrame = null)
    {
        var run = h.Part.BeginSession(k, key, b, o);
        h.Until(() => { eachFrame?.Invoke(run); return run.Done; });
        if (!run.Done) Check("the session ended within 120 s", false);
        h.Rt.ApplyNow();
        return run;
    }

    static string Res(DrapeRun r) => r == null ? "null" : (r.ErrorCode != null ? r.ErrorCode + ": " + r.Error + "; " : "") +
        (r.Session == null ? "" : $"{r.Session.Mode}: centre {r.Session.Centre}, steps {r.Session.Steps} + relax {r.Session.RelaxSteps}, settled {r.Session.Settled}, moved {G(r.Session.Moved)}, touched {r.Session.Touched}, committed {r.Session.Committed}, cancelled {r.Session.Cancelled}");

    static string Res(ClothRun r) => r == null ? "null" : r.ErrorCode != null ? r.ErrorCode + ": " + r.Error :
        string.Join("; ", r.Results.Select(x => $"{x.Key.Renderer}: {x.Steps} steps, settled {x.Settled}, {F(x.Ms, 0)} ms, max move {G(x.MaxMove)}"));

    static Vector3[] World(Host h, string k, ClothGarmentKey key)
    {
        var a = new Vector3[h.Part.Instance(k, key)?.Particles ?? 0];
        h.Part.WorldNow(k, key, a);
        return a;
    }

    static Transform Bone(Host h, string k, string name) => AdvancedPoseResolver.Resolve(h.Rt.FindChara(k), name);

    /// <summary>The particles on a garment's open borders (on an edge of one triangle).</summary>
    static HashSet<int> BorderParticles(ClothGraph g)
    {
        var use = new Dictionary<long, int>();
        void E(int a, int b) { long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; use[k] = use.TryGetValue(k, out int n) ? n + 1 : 1; }
        for (int t = 0; t < g.Triangles.Length; t++) { var f = g.Triangles[t]; E(f.x, f.y); E(f.y, f.z); E(f.z, f.x); }
        var s = new HashSet<int>();
        foreach (var kv in use) if (kv.Value == 1) { s.Add((int)(kv.Key >> 32)); s.Add((int)(kv.Key & 0xffffffff)); }
        return s;
    }

    /// <summary>Particles at or below -0.3 in the character's field (the field reads its band, -0.3, for anything deeper) and the deepest value read.</summary>
    static (int deeper, float deepest) Deeper(Host h, string k, Vector3[] x)
    {
        var f = h.Part.CharaState(k)?.Field;
        int n = 0;
        float m = float.MaxValue;
        if (f == null) return (-1, float.NaN);
        foreach (var p in x)
        {
            if (!f.Sample(p, out float d, out _)) continue;
            if (d <= -0.3f + 1e-6f) n++;
            m = Mathf.Min(m, d);
        }
        return (n, m);
    }

    static void Headless_B_Session()
    {
        if (!(Want("DF1") || Want("DF2") || Want("DF3") || Want("DD1") || Want("DD1x") || Want("DD15") || Want("DD4") || Want("DJ1"))) return;
        int toolMs = ClothPart.ToolFrameMs;
        try
        {
            Group("DF1", "field progress: a bake of BR-Chan Idle_00 at 0.05 reads at least 3 distinct progress values rising to 1", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    var run = h.Part.Bake(br, 0.05f);
                    var seen = new List<float>();
                    var states = new List<string>();
                    bool rising = true;
                    h.Until(() =>
                    {
                        var f = h.Part.DrapeField(br);
                        if (seen.Count == 0 || seen[seen.Count - 1] != f.Progress) { if (seen.Count > 0 && f.Progress < seen[seen.Count - 1]) rising = false; seen.Add(f.Progress); }
                        if (states.Count == 0 || states[states.Count - 1] != f.State) states.Add(f.State);
                        return run.Done && f.State == "ready";
                    });
                    var last = h.Part.DrapeField(br);
                    Info("progress values: " + string.Join(" ", seen.Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))) + "; states " + string.Join(" > ", states) + $"; {G(last.Ms)} ms, {last.Bytes} bytes");
                    Check($"at least 3 distinct progress values rising to 1 (present: {seen.Count} values)", seen.Count >= 3 && rising && seen[seen.Count - 1] == 1f && last.State == "ready",
                          $"{seen.Count} values, rising {rising}, last {seen.LastOrDefault()}, state {last.State}");
                }
                finally { h.Dispose(); }
            });

            Group("DF2", "cancel: the state is cancelled in the same frame; a waiting settle ends with no entry; the drape unchanged; the field's bytes 0 after its jobs end", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    var inst = Inst(h, br, top.Value);
                    ulong before = MeshHash(inst.Copy);
                    int n0 = h.Session.Commands.UndoList.Count;
                    var settle = h.Part.Settle(br, new[] { top.Value }, 50, ExecuteOptions.From(CommandSource.User));
                    var f0 = h.Part.DrapeField(br);
                    bool waiting = !settle.Done && f0.State == "baking";
                    h.Frames(1);
                    var f1 = h.Part.DrapeField(br);
                    int cancelled = h.Part.CancelField(br);
                    var f2 = h.Part.DrapeField(br);
                    bool settleEnded = settle.Done && settle.ErrorCode == ClothPart.Unavailable && (settle.Error ?? "").StartsWith("cancelled:", StringComparison.Ordinal);
                    h.Until(() => h.Part.CharaState(br)?.BakeJobsDone ?? true);
                    h.Frames(2);
                    var f3 = h.Part.DrapeField(br);
                    h.Rt.ApplyNow();
                    ulong after = MeshHash(Inst(h, br, top.Value).Copy);
                    Info($"states {f0.State} ({G(f0.Progress)}) > {f1.State} ({G(f1.Progress)}) > cancel {cancelled} > {f2.State} > after the jobs {f3.State}, bytes {f3.Bytes}; settle {Res(settle)}");
                    Check("present: a settle was waiting for the bake", waiting, f0.State);
                    Check("the state reads cancelled in the frame of the cancel; the waiting settle ended unavailable \"cancelled: ...\" with no entry; the drape unchanged; bytes 0 after the jobs",
                          cancelled == 1 && f2.State == "cancelled" && settleEnded && h.Session.Commands.UndoList.Count == n0 && before == after && f3.Bytes == 0,
                          $"cancel {cancelled}, state {f2.State}, settle ended {settleEnded}, entries +{h.Session.Commands.UndoList.Count - n0}, drape same {before == after}, bytes {f3.Bytes}");
                }
                finally { h.Dispose(); }
            });

            Group("DF3", "a cancel and a request in one frame give one bake; a newer request of the same pose joins the running bake", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    var c = h.Part.CharaState(br);
                    int b0 = c.BakesScheduled;
                    var r1 = h.Part.Bake(br, 0.05f);
                    var r2 = h.Part.Bake(br, 0.05f);
                    int cancelled = h.Part.CancelField(br);
                    var r3 = h.Part.Bake(br, 0.05f);
                    h.Until(() => r3.Done);
                    int bakes = c.BakesScheduled - b0;
                    Info($"bakes {bakes}; r1 {r1.ErrorCode ?? "ok"} r2 {r2.ErrorCode ?? "ok"} r3 {r3.ErrorCode ?? "ok"} cached {r3.Cached}; state {h.Part.DrapeField(br).State}");
                    Check("one bake for two requests, a cancel and a request in one frame; the last request ends with the field ready", bakes == 1 && cancelled == 1 && r3.Done && r3.ErrorCode == null && h.Part.DrapeField(br).State == "ready",
                          $"bakes {bakes}, cancel {cancelled}, r3 {r3.ErrorCode}");
                }
                finally { h.Dispose(); }
            });

            Group("DD1", "the top's front hem lifted 1 unit: centre at release >= 0.9, relax settled within 120, ratio >= 0.9, nothing below -0.3; one entry «Drag»; undo gives the drape before", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    // S0-2's scene: no floor; the top at rest under the edit solve first (a keep-shape re-settle from the garment as worn)
                    h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor = "none" } }, "floor none");
                    h.Rt.ApplyNow();
                    var pre = h.Part.Resettle(br, new[] { top.Value }, null, ExecuteOptions.NotRecorded);
                    h.Until(() => pre.Done);
                    h.Rt.ApplyNow();
                    Measure("DD1 the top at rest before the drag (a re-settle under the edit solve): " + Res(pre));
                    Check("present: the top came to rest under the edit solve before the drag", pre.ErrorCode == null && pre.Results.Count == 1 && pre.Results[0].Settled, Res(pre));
                    var inst = Inst(h, br, top.Value);
                    ulong before = MeshHash(inst.Copy);
                    var spine = Bone(h, br, "cf_J_Spine01");
                    var x = World(h, br, top.Value);
                    var p = spine.TransformPoint(new Vector3(0, -1.5f, 1));
                    int hem = BorderParticles(inst.Sim.Graph).OrderBy(i => (x[i] - p).sqrMagnitude).First();
                    var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = x[hem], Points = new List<Vector3> { x[hem] + spine.up.normalized * 1f }, StepsPer = 120, Relax = true };
                    int n0 = h.Session.Commands.UndoList.Count;
                    var run = h.Part.BeginSession(br, top.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                    h.Until(() => run.Done);
                    h.Rt.ApplyNow();
                    var entries = h.Session.Commands.UndoList;
                    string label = entries.FirstOrDefault()?.Label;
                    ulong draped = MeshHash(Inst(h, br, top.Value).Copy);
                    var (deeper, deepest) = Deeper(h, br, World(h, br, top.Value));
                    var r1 = run.Session;
                    Measure($"DD1 the hem particle {hem} lifted 1 unit: {Res(run)}; at release {G(r1?.MovedAtRelease ?? -1)}, at commit {G(r1?.Moved ?? -1)}; release passes {r1?.ContactsBefore} -> {r1?.ContactsAfter} in {r1?.ContactPasses}; deepest {G(deepest)}");
                    Info("relax max move per step: " + string.Join(" ", h.Part.CharaState(br).LastRelaxMoves.Select(v => G(v))));
                    Check($"the centre at the release >= 0.9 (present: {G(r1?.MovedAtRelease ?? 0)})", run.ErrorCode == null && r1 != null && r1.MovedAtRelease >= 0.9f, Res(run));
                    Check("the relax settled within 120 steps; the centre at the commit >= 0.9 x at the release; nothing below -0.3 in the field",
                          r1 != null && r1.Settled && r1.RelaxSteps <= 120 && r1.Moved >= 0.9f * r1.MovedAtRelease && deeper == 0,
                          $"relax {r1?.RelaxSteps} steps, settled {r1?.Settled}; ratio {G(r1 != null && r1.MovedAtRelease > 0 ? r1.Moved / r1.MovedAtRelease : -1)}; at or below -0.3: {deeper}");
                    Check("one entry «Drag»", entries.Count == n0 + 1 && label == "Drag" && r1.Committed && draped != before, $"entries +{entries.Count - n0}, label {label}, committed {r1?.Committed}");
                    h.Session.Commands.Undo();
                    h.Rt.ApplyNow();
                    ulong undone = MeshHash(Inst(h, br, top.Value).Copy);
                    h.Session.Commands.Redo();
                    h.Rt.ApplyNow();
                    ulong redone = MeshHash(Inst(h, br, top.Value).Copy);
                    Check("undo gives the drape before bit for bit; redo the drag's", undone == before && redone == draped, $"undo {undone == before}, redo {redone == draped}");
                }
                finally { h.Dispose(); }
            });

            Group("DD1x", "S0-2's forward pull of the top: centre at commit >= 0.9 x at release; the session commits (at the cap allowed); DN6 printed", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor = "none" } }, "floor none");
                    h.Rt.ApplyNow();
                    var pre = h.Part.Resettle(br, new[] { top.Value }, null, ExecuteOptions.NotRecorded);
                    h.Until(() => pre.Done);
                    h.Rt.ApplyNow();
                    var spine = Bone(h, br, "cf_J_Spine01");
                    var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = spine.TransformPoint(new Vector3(0, 0, 3)), Points = new List<Vector3> { spine.TransformPoint(new Vector3(0, -0.5f, 4)) }, StepsPer = 120, Relax = true };
                    var run = RunSession(h, br, top.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                    var r1 = run.Session;
                    Measure($"DD1x / DN6 S0-2's pull: pre-rest {Res(pre)}; {Res(run)}; at release {G(r1?.MovedAtRelease ?? -1)}, at commit {G(r1?.Moved ?? -1)}; the release's contacts-only passes: {r1?.ContactsBefore} inside before, {r1?.ContactsAfter} after {r1?.ContactPasses} passes");
                    Info("relax max move per step: " + string.Join(" ", h.Part.CharaState(br).LastRelaxMoves.Select(v => G(v))));
                    Check("the session commits (at the relax's cap allowed); the centre at the commit >= 0.9 x at the release",
                          run.ErrorCode == null && r1 != null && r1.Committed && r1.MovedAtRelease > 0f && r1.Moved >= 0.9f * r1.MovedAtRelease,
                          $"committed {r1?.Committed}, ratio {G(r1 != null && r1.MovedAtRelease > 0 ? r1.Moved / r1.MovedAtRelease : -1)}, settled {r1?.Settled}");
                }
                finally { h.Dispose(); }
            });

            Group("DD15", "DD3's gesture through the API at 12 particles of the rested top: >= 11 settle within 120; each commit / release ratio >= 0.9", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor = "none" } }, "floor none");
                    h.Rt.ApplyNow();
                    var pre = h.Part.Resettle(br, new[] { top.Value }, null, ExecuteOptions.NotRecorded);
                    h.Until(() => pre.Done);
                    h.Rt.ApplyNow();
                    int n = World(h, br, top.Value).Length, stride = Math.Max(1, n / 120);
                    int settled = 0, ratioOk = 0, ran = 0;
                    var lines = new List<string>();
                    for (int k = 0; k < 12; k++)
                    {
                        int i = k * stride;
                        var at = World(h, br, top.Value)[i];
                        var run = h.Part.BeginSession(br, top.Value, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, At = at }, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                        h.Until(() => run.Done || (h.Part.SessionOf(br) != null && h.Part.DrapeField(br).State == "ready"), 60);
                        h.Part.SessionMove(br, at + Vector3.down * 0.4f); h.Frames(1);
                        h.Part.SessionMove(br, at + Vector3.down * 0.8f); h.Frames(1);
                        h.Frames(10);
                        h.Part.SessionRelease(br, true);
                        h.Until(() => run.Done);
                        h.Rt.ApplyNow();
                        var r = run.Session;
                        if (r == null) { lines.Add($"{i}: {Res(run)}"); continue; }
                        ran++;
                        float ratio = r.MovedAtRelease > 0 ? r.Moved / r.MovedAtRelease : -1f;
                        if (r.Settled && r.RelaxSteps <= 120) settled++;
                        if (ratio >= 0.9f) ratioOk++;
                        lines.Add($"{i}: drag {r.Steps}, relax {r.RelaxSteps} {(r.Settled ? "settled" : "not settled")}, inside after the passes {r.ContactsAfter}, references re-taken {r.ContactsRetaken}, release {G(r.MovedAtRelease)}, ratio {G(ratio)}");
                        if (r.Committed) { h.Session.Commands.Undo(); h.Rt.ApplyNow(); }
                    }
                    Info("DD15 " + string.Join("; ", lines));
                    Check($"present: 12 gestures ran ({ran}); >= 11 settle within 120 ({settled}); each commit / release ratio >= 0.9 ({ratioOk})", ran == 12 && settled >= 11 && ratioOk == 12, $"settled {settled}, ratio ok {ratioOk} of {ran}");
                }
                finally { h.Dispose(); }
            });

            Group("DD4", "a cancel of a scripted drag: the drape bit-equal to before, no entry", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    ulong before = MeshHash(Inst(h, br, top.Value).Copy);
                    var spine = Bone(h, br, "cf_J_Spine01");
                    var pts = new List<Vector3>();
                    for (int i = 1; i <= 20; i++) pts.Add(spine.TransformPoint(new Vector3(0, -0.025f * i, 3 + 0.05f * i)));
                    var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = spine.TransformPoint(new Vector3(0, 0, 3)), Points = pts, StepsPer = 8, Relax = true };
                    int n0 = h.Session.Commands.UndoList.Count;
                    ClothPart.ToolFrameMs = 2;
                    var run = h.Part.BeginSession(br, top.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                    var start = World(h, br, top.Value);
                    float moved = 0f;
                    h.Until(() =>
                    {
                        var s = h.Part.SessionOf(br);
                        if (s == null || run.Done) return true;
                        var now = World(h, br, top.Value);
                        moved = 0f;
                        for (int i = 0; i < now.Length; i++) moved = Mathf.Max(moved, (now[i] - start[i]).magnitude);
                        return s.Steps >= 40;
                    });
                    int cancelled = h.Part.CancelSession(br);
                    h.Rt.ApplyNow();
                    ulong after = MeshHash(Inst(h, br, top.Value).Copy);
                    ClothPart.ToolFrameMs = toolMs;
                    Check($"present: the drag had moved > 0.1 (moved {G(moved)})", moved > 0.1f);
                    Check("cancelled: the drape bit-equal to before, no entry, the run unavailable \"cancelled: ...\"", cancelled == 1 && before == after && h.Session.Commands.UndoList.Count == n0 && run.Done && run.ErrorCode == ClothPart.Unavailable && run.Session?.Cancelled == true,
                          $"cancel {cancelled}, same {before == after}, entries +{h.Session.Commands.UndoList.Count - n0}, {Res(run)}");
                }
                finally { ClothPart.ToolFrameMs = toolMs; h.Dispose(); }
            });

            Group("DJ1", "a keep-shape re-settle Idle_00 t 0 -> 0.5 of the draped top: settled, moves p50 <= 0.02, pins follow, frozen at the carried drape, seams kept, one entry «Drape»", () =>
            {
                var (h, br, top) = TopScene(0f);
                try
                {
                    if (top == null) return;
                    ClothPart.SettleFrameMs = 200;
                    SettleNow(h, br, new[] { top.Value }, 300, ExecuteOptions.NotRecorded);
                    var res = h.Rt.Model.File.Res;
                    var inst = Inst(h, br, top.Value);
                    int nv = inst.Key.Vertices;
                    // pins (20 particles: the multiplier on each one's representative vertex, which ClothState.SetMaxDistance reads), frozen (20 other
                    // particles' representative vertices), one button: set in the block (no history)
                    var pvs = inst.Sim.Graph.ParticleVertex;
                    var pinV = Enumerable.Range(0, 20).Select(i => pvs[i * 7]).ToList();
                    var frozenV = Enumerable.Range(0, 20).Select(i => pvs[1000 + i * 11]).ToList();
                    Edit(h, br, bl =>
                    {
                        var e = bl.Find(top.Value);
                        var def = ClothEdits.DefinitionOf(e, res, out string w1) ?? new ClothDefinition(top.Value);
                        var m = def.MultipliersOrDefault();
                        foreach (var v in pinV) m[v] = 0;
                        def.Multipliers = m;
                        if (ClothEdits.AddSeam(def, 2000, 2010, 1.5f, 1, out string w2) < 0) return w2;
                        ClothEdits.StoreDefinition(e, def, res);
                        var d = ClothBlobs.ReadDrape(res.Get(e.Drape));
                        ClothEdits.SetFrozen(d, frozenV, true);
                        ClothEdits.StoreDrape(e, d, res);
                        return null;
                    });
                    inst = Inst(h, br, top.Value);
                    var drape0 = inst.Drape;
                    var at0 = World(h, br, top.Value);
                    Idle(h, br, 0.5f, 0f);
                    h.Frames(3);
                    var carried = World(h, br, top.Value);
                    int poseMoved = 0;
                    for (int i = 0; i < carried.Length; i++) if ((carried[i] - at0[i]).magnitude > 0.01f) poseMoved++;
                    int n0 = h.Session.Commands.UndoList.Count;
                    var run = h.Part.Resettle(br, null, null, new ExecuteOptions { Source = CommandSource.User });
                    h.Until(() => run.Done);
                    // the solve's end (the read before the next Apply gives the solver's X, spec 7.6)
                    var solved = World(h, br, top.Value);
                    h.Rt.ApplyNow();
                    var after = World(h, br, top.Value);
                    var moves = new List<float>();
                    for (int i = 0; i < after.Length; i++) moves.Add((after[i] - carried[i]).magnitude);
                    moves.Sort();
                    float p50 = moves.Count > 0 ? moves[moves.Count / 2] : 0f;
                    inst = Inst(h, br, top.Value);
                    var rp = inst.Sim.Graph.RenderToParticle;
                    float pinErr = 0f, frozenErr = 0f;
                    foreach (var v in pinV) pinErr = Mathf.Max(pinErr, (after[rp[v]] - carried[rp[v]]).magnitude);
                    foreach (var v in frozenV) frozenErr = Mathf.Max(frozenErr, (solved[rp[v]] - carried[rp[v]]).magnitude);
                    // the frozen particles' render vertices (every vertex of a frozen particle) and their bind offsets before and after the commit, by bits
                    var frozenP = new HashSet<int>(frozenV.Select(v => rp[v]));
                    var frozenVerts = Enumerable.Range(0, rp.Length).Where(v => frozenP.Contains(rp[v])).ToList();
                    int offDiff = 0;
                    var o0 = drape0?.Offsets;
                    var o1 = inst.Drape?.Offsets;
                    foreach (var v in frozenVerts)
                        for (int q = 0; q < 3; q++)
                            if (o0 == null || o1 == null || o0.Length != o1.Length || BitConverter.SingleToInt32Bits(o0[3 * v + q]) != BitConverter.SingleToInt32Bits(o1[3 * v + q])) { offDiff++; break; }
                    var row = h.Part.Instance(br, top.Value);
                    var last = h.Part.LastResettle(br);
                    var entries = h.Session.Commands.UndoList;
                    Measure($"DJ1 re-settle: {string.Join("; ", run.Results.Select(x => $"{x.Steps} steps, settled {x.Settled}, {G(x.Ms)} ms"))}; moves p50 {G(p50)}, max {G(moves.LastOrDefault())}; pins {G(pinErr)}, frozen {G(frozenErr)}; seams {row?.Seams} broken {row?.Broken}; last {last?.Steps} steps {last?.Settled} {G(last?.Ms ?? 0)} ms");
                    Check($"present: the pose moved >= 1,000 vertices by > 0.01 ({poseMoved} particles)", poseMoved >= 1000, poseMoved.ToString());
                    Check("settled within the cap; moves p50 <= 0.02", run.ErrorCode == null && run.Results.Count == 1 && run.Results[0].Settled && p50 <= 0.02f, $"{run.ErrorCode} p50 {G(p50)}");
                    Check("pins follow (<= 1e-5 of the skinned drape); frozen particles move 0 in the solve and their render vertices' bind offsets are bit-equal after the commit (spec 7.4a); the seam kept, none broken",
                          pinErr <= 1e-5f && frozenErr == 0f && offDiff == 0 && frozenVerts.Count > 0 && row != null && row.Seams == 1 && row.Broken == 0,
                          $"pins {G(pinErr)}, frozen in the solve {G(frozenErr)}, frozen vertices {frozenVerts.Count} with bind offsets not bit-equal {offDiff}, seams {row?.Seams}, broken {row?.Broken}");
                    Check("one entry «Drape»; the drape keeps its frozen set (the render vertices of the frozen particles)", entries.Count == n0 + 1 && entries[0].Label == ClothEditCommand.LabelDrape && (inst.Drape?.FrozenCount ?? 0) == frozenVerts.Count,
                          $"entries +{entries.Count - n0}, label {entries.FirstOrDefault()?.Label}, frozen {inst.Drape?.FrozenCount} of {frozenVerts.Count}");
                }
                finally { h.Dispose(); }
            });
        }
        finally { ClothPart.ToolFrameMs = toolMs; }
    }
}
