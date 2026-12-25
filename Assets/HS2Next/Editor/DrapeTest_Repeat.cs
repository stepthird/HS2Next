// DrapeTest, repeatability and EN11 on BR-Chan's top (Idle_00 paused, physics and look off):
//   DK1  the same cloth.drag three times from one state in one process, with budgets 2 ms, 8 ms and none: one drape SHA (present: it differs from before)
//   DK3  EN11: two reads of a still instance at two points of one paused frame and after 3 frames are bit-equal; after a pose change the read equals the
//        drape skinned with the bones then (the kernel's skinning of the drape's bind positions with the matrices read at that moment), bit for bit
//        (present: the pose change moved >= 1,000 particles)
//   DK5  cloth.stroke (each tool) and cloth.resettle repeat bit for bit (twice from one state; a stroke's own entry undone, none when it made none);
//        present: no error code, each tool touched particles and every tool but thaw and unpin committed, the re-settle changed the drape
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
    static string DrapeName(Host h, string k, ClothGarmentKey key) => BlockOf(h, k).Find(key)?.Drape ?? "none";
    static string DefName(Host h, string k, ClothGarmentKey key) => BlockOf(h, k).Find(key)?.Def ?? "none";

    static DrapeBegin S02Drag(Host h, string k)
    {
        var spine = Bone(h, k, "cf_J_Spine01");
        return new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, At = spine.TransformPoint(new Vector3(0, 0, 3)), Points = new List<Vector3> { spine.TransformPoint(new Vector3(0, -0.25f, 3.5f)), spine.TransformPoint(new Vector3(0, -0.5f, 4)) }, StepsPer = 30, Relax = true };
    }

    static void Headless_C_Repeat()
    {
        if (!(Want("DK1") || Want("DK3") || Want("DK5"))) return;
        int toolMs = ClothPart.ToolFrameMs;
        try
        {
            Group("DK1", "the same cloth.drag three times from one state, budgets 2 ms, 8 ms and none: one drape SHA", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    string d0 = DrapeName(h, br, top.Value);
                    var names = new List<string>();
                    foreach (int ms in new[] { 2, 8, 0 })
                    {
                        ClothPart.ToolFrameMs = ms;
                        var run = RunSession(h, br, top.Value, S02Drag(h, br), new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                        names.Add(DrapeName(h, br, top.Value));
                        Info($"budget {ms} ms: {Res(run)}; drape {names.Last()}");
                        h.Session.Commands.Undo();
                        h.Rt.ApplyNow();
                    }
                    Check($"present: the drape differs from before ({d0} -> {names[0]})", names[0] != d0 && names[0] != "none");
                    Check("one drape SHA for the three budgets", names.Distinct().Count() == 1, string.Join(" ", names));
                }
                finally { ClothPart.ToolFrameMs = toolMs; h.Dispose(); }
            });

            Group("DK3", "EN11: reads of a still instance are one computation (bit-equal in a paused frame and after 3 frames; after a pose change the drape skinned with the bones then)", () =>
            {
                var (h, br, top) = TopScene(0f);
                try
                {
                    if (top == null) return;
                    ClothPart.SettleFrameMs = 200;
                    // the window between the settle's end and the next Apply: the read gives the solver's X bit for bit (spec 7.6, 7.1's ReadPositions)
                    var srun = h.Part.Settle(br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                    h.Until(() => srun.Done);
                    var win = World(h, br, top.Value);
                    var xw = Inst(h, br, top.Value).Sim.State.X;
                    var xa = new Vector3[xw.Length];
                    for (int i = 0; i < xa.Length; i++) xa[i] = xw[i];
                    bool windowSame = win.Length == xa.Length && Bits(win) == Bits(xa);
                    h.Rt.ApplyNow();
                    var a = World(h, br, top.Value);
                    var b = World(h, br, top.Value);
                    var p = new Vector3[a.Length];
                    h.Part.ReadPositions(br, top.Value, p);
                    h.Frames(3);
                    var c = World(h, br, top.Value);
                    bool same = Bits(a) == Bits(b) && Bits(a) == Bits(c) && Bits(a) == Bits(p);
                    Idle(h, br, 0.5f, 0f);
                    h.Frames(3);
                    var d = World(h, br, top.Value);
                    int moved = 0;
                    for (int i = 0; i < d.Length; i++) if ((d[i] - a[i]).magnitude > 0.01f) moved++;
                    var inst = Inst(h, br, top.Value);
                    var mats = new NativeArray<float4x4>(inst.Bindposes.Length, Allocator.TempJob);
                    var exp = new NativeArray<float3>(inst.Sim.Graph.ParticleCount, Allocator.TempJob);
                    float worst = 0f;
                    try
                    {
                        var bones = inst.Bones;
                        for (int k = 0; k < mats.Length; k++) mats[k] = k < bones.Length && bones[k] ? (float4x4)(bones[k].localToWorldMatrix * inst.Bindposes[k]) : float4x4.zero;
                        ClothSolver.SkinAnchors(inst.Sim.Graph, inst.BindPositions, mats, exp);
                        for (int i = 0; i < d.Length; i++) worst = Mathf.Max(worst, (d[i] - (Vector3)exp[i]).magnitude);
                    }
                    finally { mats.Dispose(); exp.Dispose(); }
                    Info($"reads a, b (one frame), ReadPositions, c (3 frames later): equal {same}; after the pose change {moved} particles moved > 0.01, largest difference from the drape skinned with the bones then {G(worst)}");
                    Check($"present: the pose change moved >= 1,000 particles ({moved})", moved >= 1000);
                    Check("a read between the settle's end and the next Apply equals the solver's X bit for bit", windowSame);
                    Check("the reads in one paused frame, ReadPositions and the read 3 frames later are bit-equal", same);
                    Check("after the pose change the read equals the drape skinned with the bones then, bit for bit", worst == 0f, G(worst));
                }
                finally { h.Dispose(); }
            });

            Group("DK5", "cloth.stroke (each tool) and cloth.resettle repeat bit for bit from one state", () =>
            {
                var (h, br, top) = TopScene(0f);
                try
                {
                    if (top == null) return;
                    ClothPart.SettleFrameMs = 200;
                    SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                    var spine = Bone(h, br, "cf_J_Spine01");
                    var eye = spine.TransformPoint(new Vector3(0, 0, 8));
                    var pts = new List<Vector3>();
                    for (int i = 0; i < 8; i++) pts.Add(spine.TransformPoint(new Vector3(-0.4f + 0.1f * i, 0.2f, 1.0f)));
                    int bad = 0, ran = 0;
                    foreach (var mode in DrapeModes.Strokes)
                    {
                        var got = new List<string>();
                        bool okMode = true;
                        for (int pass = 0; pass < 2; pass++)
                        {
                            var b = new DrapeBegin { Mode = mode, Radius = 0.4f, Strength = 1f, Points = pts, Eye = (mode == DrapeModes.Freeze || mode == DrapeModes.Pin) ? eye : (Vector3?)null, StepsPer = 4, Amount = 0.01f, Relax = true };
                            var run = RunSession(h, br, top.Value, b, new ExecuteOptions { Source = CommandSource.User });
                            got.Add(DrapeName(h, br, top.Value) + "|" + DefName(h, br, top.Value) + " " + run.Session?.Touched);
                            if (pass == 0) Info($"{mode}: {Res(run)}");
                            // present: thaw and unpin on a garment nothing froze or pinned commit nothing, so only they may end uncommitted
                            bool okPass = run.ErrorCode == null && run.Session != null && run.Session.Touched > 0 &&
                                          (run.Session.Committed || mode == DrapeModes.Thaw || mode == DrapeModes.Unpin);
                            if (!okPass) Info($"{mode} pass {pass}: not run as expected: {Res(run)}");
                            okMode &= okPass;
                            // undo the stroke's own entry only (a stroke that changed nothing commits none)
                            if (run.Session?.Committed == true) h.Session.Commands.Undo();
                            h.Rt.ApplyNow();
                        }
                        if (okMode) ran++;
                        if (got[0] != got[1]) { bad++; Info($"{mode} differs: {got[0]} / {got[1]}"); }
                    }
                    Idle(h, br, 0.5f, 0f);
                    h.Frames(3);
                    string pre = DrapeName(h, br, top.Value);
                    bool rsOk = true;
                    var rs = new List<string>();
                    for (int pass = 0; pass < 2; pass++)
                    {
                        var run = h.Part.Resettle(br, null, null, ExecuteOptions.From(CommandSource.User));
                        h.Until(() => run.Done);
                        h.Rt.ApplyNow();
                        if (run.ErrorCode != null) { rsOk = false; Info($"re-settle pass {pass}: {Res(run)}"); }
                        rs.Add(DrapeName(h, br, top.Value));
                        h.Session.Commands.Undo();
                        h.Rt.ApplyNow();
                    }
                    Check($"present: every tool ran without an error, touched particles and (but thaw and unpin) committed ({ran} of {DrapeModes.Strokes.Length})", ran == DrapeModes.Strokes.Length);
                    Check($"each stroke tool twice from one state gives the same drape and definition ({DrapeModes.Strokes.Length} tools)", bad == 0, $"{bad} differ");
                    Check("a re-settle twice from one state gives one drape, different from the drape before the pose change", rsOk && rs[0] == rs[1] && rs[0] != "none" && rs[0] != pre, pre + " -> " + string.Join(" ", rs));
                }
                finally { h.Dispose(); }
            });
        }
        finally { ClothPart.ToolFrameMs = toolMs; }
    }
}
