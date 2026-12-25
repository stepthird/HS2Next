// ClothTest: a settle runs from the inputs of the frame it was requested in (EK9, the lead's check for ZQ17): two fresh builds of the same scene with
// the idle row running (the bust and the chains swing), the top's settle requested at the same frame number; in one build the field is ready at the
// first frame after the request, in the other the frames go on while it bakes. The two drapes are the same bytes.
using System;
using System.Linq;
using System.Threading;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class ClothTest
{
    static void Headless_J_Request()
    {
        if (!Want("EK9")) return;
        Group("EK9", "a settle requested at the same frame of two builds with the body moving gives the same drape, whenever its field is ready", () =>
        {
            var drape = new string[2];
            var wait = new int[2];
            var moved = new float[2];
            var res = new string[2];
            for (int pass = 0; pass < 2; pass++)
            {
                var h = NewHost();
                ClothPart.SettleFrameMs = 200;
                try
                {
                    string br = BrChan(h);
                    Idle(h, br, 0.5f, 1f);   // the idle row running: the bust and the chains swing from frame to frame
                    var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                    if (top == null) return;
                    h.Frames(30);            // the request frame, by hand: the same in both builds
                    var c = h.Part.CharaState(br);
                    var bones = Inst(h, br, top.Value).Smr.bones;
                    var at = bones.Select(b => b ? b.position : Vector3.zero).ToArray();
                    var run = h.Part.Settle(br, new[] { top.Value }, 200, ExecuteOptions.NotRecorded);
                    if (run.Done) { Check("the settle was requested", false, Res(run)); return; }
                    if (pass == 0)
                    {
                        // no frame until the field's jobs are done: the field is ready at the first frame after the request
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        while (!c.BakeJobsDone && sw.ElapsedMilliseconds < 120000) Thread.Sleep(5);
                    }
                    int f = 0;
                    while (!c.SettleBegun && !run.Done && f < 20000) { h.Frames(1); f++; if (pass == 1 && !c.SettleBegun) Thread.Sleep(1); }
                    // how far the garment's bones went between the request and the settle's start
                    for (int k = 0; k < bones.Length; k++) if (bones[k]) moved[pass] = Mathf.Max(moved[pass], Vector3.Distance(bones[k].position, at[k]));
                    while (!run.Done && f < 20000) { h.Frames(1); f++; }
                    h.Rt.ApplyNow();
                    wait[pass] = c.LastFieldWait;
                    res[pass] = Res(run);
                    drape[pass] = BlockOf(h, br).Find(top.Value)?.Drape;
                    Info($"build {pass + 1}: the field ready {wait[pass]} frames after the request; the top's bones moved {F(moved[pass], 4)} meanwhile; {res[pass]}; drape {drape[pass] ?? "null"}");
                }
                finally { h.Dispose(); }
            }
            Measure($"EK9 the field ready {wait[0]} and {wait[1]} frames after the request; the bones moved {F(moved[0], 4)} and {F(moved[1], 4)} by the settle's start; drapes {drape[0]} / {drape[1]}");
            Check($"the two drapes are the same bytes (present: the field ready at frames {wait[0]} and {wait[1]} after the request, the bones moved {F(moved[1], 4)} > 0.001 meanwhile)",
                  drape[0] != null && drape[0] == drape[1] && wait[0] >= 0 && wait[1] >= 0 && wait[0] != wait[1] && moved[1] > 1e-3f,
                  $"{drape[0] ?? "null"} / {drape[1] ?? "null"}");
        });
    }
}
