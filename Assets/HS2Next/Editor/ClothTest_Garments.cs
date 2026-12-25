// ClothTest: settles of the three Z5 garments (EG3, the named measurement: steps to the criterion or the cap, particles inside the body after, the last ten
// steps' largest move; WARN at the cap) and the shapes fitted to both targets (EC6: radii, and the share of a settled garment's particles inside the shapes but
// outside the body field, per part; reported for 7.5).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothTest
{
    /// <summary>The p50 bottom and the p90 body suit of 7.0's Z5, dressed on BR-Chan as its bottom, with their renderers.</summary>
    static readonly (string label, string item, string part, string renderer)[] Z5 =
    {
        ("BR-Chan's top", null, "clothes:top", TopRenderer),
        ("the p50 bottom", "MCM_ConstanceFE3H_Outfit#1", "clothes:bottom", null),
        ("the p90 body suit", "Cybor#0", "clothes:bottom", "Genesis8Female.Shape"),
    };

    /// <summary>Particles whose position lies inside the body field (distance under 0).</summary>
    static int Inside(BodyField f, NativeArrayView x)
    {
        if (f == null) return -1;
        int n = 0;
        for (int i = 0; i < x.Length; i++) if (f.Sample(x[i], out float d, out _) && d < 0f) n++;
        return n;
    }

    readonly struct NativeArrayView
    {
        readonly Unity.Collections.NativeArray<float3> a;
        public NativeArrayView(Unity.Collections.NativeArray<float3> a) { this.a = a; }
        public int Length => a.Length;
        public float3 this[int i] => a[i];
    }

    /// <summary>Frames until a bake run is done, by real time (a frame, then 1 ms for the workers; capped at 120 s, as the lead approved for C's
    /// deferred requests): the frames it took. The pose is frozen (Idle at speed 0), so the frames do not move it.</summary>
    static int WaitBake(Host h, ClothRun bake, double capMs = 120000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int f = 0;
        while (!bake.Done && sw.Elapsed.TotalMilliseconds < capMs) { h.Frames(1); f++; if (!bake.Done) System.Threading.Thread.Sleep(1); }
        if (!bake.Done) Check("the field's bake ended within " + F(capMs / 1000.0, 0) + " s", false, f + " frames");
        return f;
    }

    static void Headless_C_Garments()
    {
        if (!(Want("EG3") || Want("EC6"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            string br = BrChan(h);
            Idle(h, br);
            string he = Hero(h);
            Place(h, he, new Vector3(10f, 0f, 0f));
            Idle(h, he);
            var settled = new Dictionary<string, (ClothGarmentKey key, float3[] x)>();

            Group("EG3", "settles of the three Z5 garments on BR-Chan in Idle_00 (reported; WARN at the cap)", () =>
            {
                Info(Load());
                foreach (var g in Z5)
                {
                    if (g.item != null)
                    {
                        var op = new StudioOps(h.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes.bottom.item", g.item);
                        if (op == null || !op.Ok) { Check(g.label + " dressed on BR-Chan", false, op?.Code + " " + op?.Message); continue; }
                        h.Rt.ApplyNow();
                        h.Frames(3);
                    }
                    var key = Use(h, br, g.part, ClothPartEntry.ModeStill, g.renderer);
                    if (key == null) continue;
                    // the body at rest before the start (the bust and the other secondary motion still swing after the dress change; the settle starts
                    // from the bones as they stand when its field is ready, which is a real-time moment): 600 frames, the same for every garment and run
                    h.Frames(600);
                    var inst = Inst(h, br, key.Value);
                    var c = h.Part.CharaState(br);
                    // the field the settle bakes: read at the start, from the same pose
                    var bake = h.Part.Bake(br, 0.05f);
                    int bf = WaitBake(h, bake);
                    Info($"{g.label}: the field's bake: done {bake.Done} after {bf} frames (by real time), {bake.ErrorCode ?? "no error"} {bake.Error}, cached {bake.Cached}, the part's field {h.Part.Field(br).State} ({F(h.Part.Field(br).Ms, 0)} ms), the state's {(c.Field != null ? "set" : "null")}");
                    inst.StillHere();
                    int inStart = Inside(c.Field, new NativeArrayView(inst.Sim.State.X));
                    var run = SettleNow(h, br, new[] { key.Value }, null, ExecuteOptions.NotRecorded);
                    inst = Inst(h, br, key.Value);
                    var res = run.Results.FirstOrDefault();
                    // the drape as the block holds it now, skinned: where the particles rest
                    inst.StillHere();
                    int inEnd = Inside(c.Field, new NativeArrayView(inst.Sim.State.X));
                    string line = $"{g.label} {key.Value.Renderer} ({inst.Sim.Graph.ParticleCount} particles): {res?.Steps} steps, settled {res?.Settled}, {F(res?.Ms ?? 0, 0)} ms in steps " +
                                  $"({F((res?.Ms ?? 0) / Math.Max(1, res?.Steps ?? 1), 2)} ms a step), inside the body {inStart} at the start -> {inEnd} after, max move of the last 10 steps {G(res?.MaxMove ?? 0)}";
                    Measure("EG3 " + line);
                    Check(g.label + ": the settle ended (present: particles inside the body at the start " + inStart + ")", run.Done && run.ErrorCode == null && inStart >= 0, Res(run));
                    if (res != null && !res.Settled) Warn(g.label + " ended at the cap (" + res.Steps + " steps)");
                    if (g.item == null) settled["top"] = (key.Value, inst.Sim.State.X.ToArray());
                    Unuse(h, br, g.part);
                }
            });

            Group("EC6", "the shapes fitted to both targets: radii; the share of the settled top's particles inside the shapes and outside the field, per part (reported)", () =>
            {
                foreach (var (name, id) in new[] { ("BR-Chan", br), ("HERO107", he) })
                {
                    var fit = ClothBodyFit.Make(h.Rt.FindChara(id));
                    int parts = fit?.Shapes.Count(s => !s.Key.StartsWith("breast", StringComparison.Ordinal)) ?? 0;
                    int breasts = fit?.Shapes.Count(s => s.Key.StartsWith("breast", StringComparison.Ordinal)) ?? 0;
                    Measure($"EC6 {name}: {parts} shapes + {breasts} breasts; radii {fit?.Info}");
                    Check($"{name}: 16 shapes{(id == br ? " + 2 breasts" : "")}", parts == 16 && (id != br || breasts == 2), $"{parts} + {breasts}");
                }
                if (!settled.TryGetValue("top", out var top)) { Check("BR-Chan's settled top", false); return; }
                var fb = h.Part.Bake(br, 0.05f);
                int ff = WaitBake(h, fb);
                var c = h.Part.CharaState(br);
                Info($"the field's bake: done {fb.Done} after {ff} frames (by real time), {fb.ErrorCode ?? "no error"} {fb.Error}, cached {fb.Cached}, the part's field {h.Part.Field(br).State} ({F(h.Part.Field(br).Ms, 0)} ms), the state {(c == null ? "none" : c.Field != null ? "field set" : "field null")}");
                var fitB = ClothBodyFit.Make(h.Rt.FindChara(br));
                var field = c?.Field;
                var per = new SortedDictionary<string, int>(StringComparer.Ordinal);
                int inside = 0, outsideField = 0;
                foreach (var p in top.x)
                {
                    string part = fitB.Inside(p);
                    if (part == null) continue;
                    inside++;
                    if (field != null && field.Sample(p, out float d, out _) && d < 0f) continue;
                    outsideField++;
                    per.TryGetValue(part, out int n);
                    per[part] = n + 1;
                }
                Measure($"EC6 BR-Chan's settled top: {top.x.Length} particles, {inside} inside the shapes, {outsideField} of them outside the field ({F(100.0 * outsideField / Math.Max(1, top.x.Length), 1)} %); per part: " +
                        string.Join(", ", per.Select(kv => kv.Key + " " + kv.Value)));
                Check("the share is measured on a settled top", top.x.Length > 0 && field != null);
            });
        }
        finally { h.Dispose(); }
    }
}
