// ChainTest.RunSplit (K13, the lead's 05:1x; Editor, printed, not judged): stage 810's split (ChainStageTimes) on BR-Chan, HERO107 and the
// chain-rich variant, every chain part under hair physics, dance_00, frame-pumped, with K13's reduction R1 off (the K12 product) and on (the
// skin matrices' Burst gather and SetSkin's Burst job); rounds alternate; the median of the rounds per part. (R3, the garment slots by the
// reach spheres, and R5, the pose read by a Burst job, were measured on 2026-11-18 05:5x without a gain and left out.) Report
// Spike/out/chain/chain_split_report.txt (-report).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class ChainTest
{
    public static void RunSplit()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        var head = new StringBuilder();
        var makeScene = RagdollWorld.MakeScene;
        var freeScene = RagdollWorld.FreeScene;
        RagdollWorld.MakeScene = () => EditorSceneManager.NewPreviewScene();
        RagdollWorld.FreeScene = s => EditorSceneManager.ClosePreviewScene(s);
        bool r1 = ChainBoneMatrices.UseJob, r6 = ClothChara.BodyAfterGarments;
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"ChainTest.RunSplit (Unity {Application.unityVersion}); {Load()}");
            // K14: K13 (R1 on, R6 off) against R6 on, each with the parts' split and with the stage alone (the product's overlap)
            var variants = new (string name, bool r1, bool r6, bool stageOnly)[] { ("K13 split", true, false, false), ("R6 split", true, true, false), ("K13 stage", true, false, true), ("R6 stage", true, true, true) };
            foreach (var (fx, build) in new (string, Func<Host, string>)[] { ("BR-Chan", BrChan), ("HERO107", Hero), ("chain-rich", ChainRich) })
            {
                current = "split " + fx;
                var h = NewHost();
                try
                {
                    var k = build(h);
                    var l = AllUnder(h, k);
                    Anime(h, k, 11, 5, 0, 0f, 1f);
                    h.Frames(120);
                    var rows = variants.ToDictionary(v => v.name, v => new List<ChainStageSplit>());
                    for (int round = 0; round < 5; round++)
                        foreach (var v in variants)
                        {
                            ChainBoneMatrices.UseJob = v.r1; ClothChara.BodyAfterGarments = v.r6; ChainStageTimes.StageOnly = v.stageOnly;
                            h.Frames(10);
                            ChainStageTimes.Reset();
                            ChainStageTimes.On = true;
                            h.Frames(60);
                            ChainStageTimes.On = false;
                            rows[v.name].Add(ChainStageTimes.Read(true));
                        }
                    foreach (var v in variants)
                    {
                        var rs = rows[v.name];
                        double M(Func<ChainStageSplit, double> f) { var o = rs.Select(f).OrderBy(x => x).ToList(); return o[o.Count / 2]; }
                        Info($"K13 split {fx} ({l.Count} instances) {v.name}: gather {M(x => x.Gather):0.0000}, settings {M(x => x.Settings):0.0000}, body {M(x => x.Body):0.0000}, garments {M(x => x.Garments):0.0000}, " +
                             $"collide {M(x => x.Collide):0.0000}, wait garments {M(x => x.WaitGarments):0.0000}, wait chains {M(x => x.WaitChains):0.0000}, port {M(x => x.Port):0.0000}, orient {M(x => x.Orient):0.0000}; " +
                             $"parts {M(x => x.Parts):0.0000}, stage {M(x => x.Stage):0.0000} ms (median of {rs.Count} rounds of 60 frames); body: blend {M(x => x.BodyBlend):0.0000}, gather {M(x => x.BodyGather):0.0000}, setSkin {M(x => x.BodySetSkin):0.0000}; " +
                             $"garments: sync {M(x => x.GarmentsSync):0.0000}, spheres {M(x => x.GarmentsSpheres):0.0000}, slots {M(x => x.GarmentsSlots):0.0000}, occupancy {M(x => x.GarmentsOcc):0.0000}, skinning {M(x => x.GarmentsSkin):0.0000}, triangles {M(x => x.GarmentsTris):0.0000}, hash {M(x => x.GarmentsHash):0.0000}");
                    }
                }
                finally { h.Dispose(); }
            }
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        finally
        {
            ChainBoneMatrices.UseJob = r1; ClothChara.BodyAfterGarments = r6;
            ChainStageTimes.StageOnly = false;
            ChainStageTimes.On = false;
        }
        RagdollWorld.MakeScene = makeScene;
        RagdollWorld.FreeScene = freeScene;
        End(Arg("-report") ?? Path.Combine(OutDir, "chain_split_report.txt"), sw, "ChainTest.RunSplit (headless)");
        services?.Catalog?.UnloadAll();
        Debug.Log($"CHAIN SPLIT DONE: {passes} PASS, {fails} FAIL");
    }
}
