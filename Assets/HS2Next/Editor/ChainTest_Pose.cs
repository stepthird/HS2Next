// ChainTest, the chains beside the pose's other consumers (spec 10.7's table): IU3 an undo of a pose while paused settles the chains (IPhysicsStage),
// IU7 a bake (6.8) reads the frame's final chain bones, IU9 the pose digest (cloth stillness and the field's digest) reads no chain bone.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>The world places of an instance's bones by particle (a placed tip has no bone: zero).</summary>
    static List<Vector3> BoneSpots(ChainInstance ch) =>
        Enumerable.Range(0, ch?.BoneCount ?? 0).Select(b => ch.Bone(b) ? ch.Bone(b).position : Vector3.zero).ToList();

    static double Farthest(List<Vector3> a, List<Vector3> b)
    {
        if (a.Count != b.Count) return double.PositiveInfinity;
        double m = 0;
        for (int i = 0; i < a.Count; i++) m = Math.Max(m, (a[i] - b[i]).magnitude);
        return m;
    }

    static readonly System.Reflection.MethodInfo BodyRenderersR = typeof(ClothChara).GetMethod("BodyRenderers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    static bool SameSpots(List<Vector3> a, List<Vector3> b) => a.Count == b.Count && a.Zip(b, (x, y) => SameBits(x, y)).All(x => x);

    static void Headless_Q_Pose()
    {
        Group("IU3", "an undo of a pose while paused settles the chains (one settle each way, the times stand, the hair follows, still after the settle)", () =>
        {
            var h = NewHost();
            try
            {
                var k = BrChan(h);
                Idle(h, k, 0.5f, 1f);
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h, k, hair);
                h.Frames(60);
                var ch = Inst(h, k, hair);
                var r = h.Rt.FindChara(k);
                if (ch == null || r?.Motion == null) { Check("the back hair's instance", false); return; }
                h.Ok(new { cmd = "scene.pause", paused = true }, "the global pause");
                h.Frames(3);
                var before = BoneSpots(ch);
                var roots = Enumerable.Range(0, ch.BoneCount).Where(ch.IsRoot).ToList();
                int s0 = r.Motion.Settles;
                float mt = r.Motion.Time;
                double ct = h.Rt.Clock.Time;
                // the pose: the neck turned 35 degrees (an advanced pose correction, one history entry)
                var map = new SortedDictionary<string, BoneCorrection>(StringComparer.Ordinal)
                {
                    ["cf_J_Neck"] = new BoneCorrection(new Vec3(0f, 0f, 0f), new Vec3(0f, 35f, 0f), new Vec3(1f, 1f, 1f)),
                };
                h.Session.Set(k, "chara.advancedPose.bones", map);
                h.Rt.ApplyNow();
                h.Frames(5);
                int s1 = r.Motion.Settles;
                var posed = BoneSpots(ch);
                double moved = Farthest(posed, before);
                h.Ok(new { cmd = "undo" }, "undo the pose");
                h.Rt.ApplyNow();
                h.Frames(5);
                int s2 = r.Motion.Settles;
                var back = BoneSpots(ch);
                h.Frames(5);
                var held = BoneSpots(ch);
                double rootsBack = roots.Count == 0 ? double.PositiveInfinity : roots.Max(i => (back[i] - before[i]).magnitude);
                // a second settle at the same pose: the undo's settle is a settle
                r.Motion.RequestSettle();
                h.Frames(3);
                var again = BoneSpots(ch);
                double vsAgain = Farthest(again, back);
                bool timesStand = r.Motion.Time == mt && h.Rt.Clock.Time == ct;
                h.Ok(new { cmd = "scene.pause", paused = false }, "resume");
                Info($"settles {s0} -> {s1} (the pose) -> {s2} (the undo); the bones moved {F(moved, 4)} with the pose; the roots back within {G(rootsBack)}; a second settle differs by {G(vsAgain)}");
                Check($"one settle at the pose and one at its undo ({s0} -> {s1} -> {s2}); the times stand; the hair followed the neck ({F(moved, 4)} > 0.01); the roots back after the undo ({G(rootsBack)} <= 1e-5); "
                      + $"still over 5 paused frames after the settle (bit-equal); the undo's result equals a second settle's ({G(vsAgain)} <= 1e-5)",
                      s1 == s0 + 1 && s2 == s1 + 1 && timesStand && moved > 0.01 && rootsBack <= 1e-5 && SameSpots(back, held) && vsAgain <= 1e-5, "");
            }
            finally { h.Dispose(); }
        });

        Group("IU7", "a bake (6.8) reads the frame's final bones: the baked chain bones equal the frame's within 1e-6 while the chains swing", () =>
        {
            var h = NewHost();
            BakeJob job = null;
            try
            {
                var k = ChainRich(h);
                var l = AllUnder(h, k);
                Anime(h, k, 11, 5, 0, 0f, 1f);
                h.Frames(90);
                var c = h.Rt.FindChara(k);
                var want = new Dictionary<Transform, (Vector3 p, Quaternion r)>();
                foreach (var ch in l)
                    for (int b = 0; b < ch.BoneCount; b++)
                    {
                        var t = ch.Bone(b);
                        if (t && !want.ContainsKey(t)) want[t] = (t.localPosition, t.localRotation);
                    }
                double swing = l.Count == 0 ? 0 : l.Max(Swing);
                job = new BakeJob();
                var res = BakeCapture.Chara(c, new BakeOptions(), job);
                job.Capture = res;
                int found = 0;
                double worstR = 0, worstP = 0;
                for (int i = 0; i < res.LiveNodes.Count && i < res.Bake.Nodes.Count; i++)
                {
                    var t = res.LiveNodes[i];
                    if (t == null || !want.TryGetValue(t, out var w)) continue;
                    var nd = res.Bake.Nodes[i];
                    found++;
                    worstR = Math.Max(worstR, Math.Max(Math.Max(Math.Abs(nd.R.x - w.r.x), Math.Abs(nd.R.y - w.r.y)), Math.Max(Math.Abs(nd.R.z - w.r.z), Math.Abs(nd.R.w - w.r.w))));
                    worstP = Math.Max(worstP, (nd.P - w.p).magnitude);
                }
                Check($"{found} of {want.Count} chain bones in the bake; their local rotations within 1e-6 of the frame's (worst {G(worstR)}) and positions within 1e-6 (worst {G(worstP)}) "
                      + $"(present: {l.Count} instances swinging {F(swing, 4)} > 0.02 from their animated places)",
                      want.Count > 0 && found == want.Count && worstR <= 1e-6 && worstP <= 1e-6 && swing > 0.02, "");
            }
            finally { job?.Dispose(); h.Dispose(); }
        });

        Group("IU9", "the pose digest's renderers (body, head) carry no chain bone: BR-Chan, HERO107, the chain-rich variant (mod bodies with skirt bones in the body renderer: no fixture, named)", () =>
        {
            foreach (var who in new[] { "BR-Chan", "HERO107", "chain-rich" })
            {
                var h = NewHost();
                try
                {
                    var k = who == "HERO107" ? Hero(h) : who == "chain-rich" ? ChainRich(h) : BrChan(h);
                    var l = AllUnder(h, k);
                    Idle(h, k);
                    h.Frames(30);
                    var cc = Chara(h, k);
                    // the digest's renderers through ClothChara's own private list (as ChainKernelTest_Field reads it)
                    var renderers = (List<SkinnedMeshRenderer>)BodyRenderersR.Invoke(cc, null);
                    var digestBones = new HashSet<Transform>(renderers.SelectMany(s => s.bones).Where(b => b));
                    var chainBones = l.SelectMany(ch => Enumerable.Range(0, ch.BoneCount).Select(ch.Bone)).Where(b => b).Distinct().ToList();
                    var shared = chainBones.Where(digestBones.Contains).Select(b => b.name).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    // the digest across a frame with the body held, without and then with a kick of the chains
                    string d0 = cc.PoseDigest(0.01f, 0f);
                    h.Frames(1);
                    string d1 = cc.PoseDigest(0.01f, 0f);
                    var spots = l.Select(BoneSpots).ToList();
                    foreach (var ch in l)
                    {
                        var v = ch.State.V;
                        for (int i = 0; i < ch.State.Count; i++) if (!ch.IsRoot(i)) v[i] = v[i] + new float3(0.6f, 0f, 0.3f);
                        ch.State.Wake();
                    }
                    h.Frames(1);
                    string d2 = cc.PoseDigest(0.01f, 0f);
                    double kicked = l.Count == 0 ? 0 : l.Select((ch, i) => Farthest(BoneSpots(ch), spots[i])).Max();
                    Info($"{who}: {digestBones.Count} digest bones, {chainBones.Count} chain bones, shared [{string.Join(", ", shared)}]; the digest still without a kick: {d0 == d1}, "
                         + $"after a kick that moved the chain bones {F(kicked, 4)}: {d1 == d2}");
                    bool judged = d0 == d1;
                    Check($"{who}: no chain bone among the digest's bones (present: {chainBones.Count} chain bones)"
                          + (judged ? $"; a kick of the chains ({F(kicked, 4)} > 0.001) leaves the digest unchanged" : "; the digest after a kick not judged (the body moved without it)"),
                          chainBones.Count > 0 && shared.Count == 0 && (!judged || (kicked > 0.001 && d1 == d2)), "");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
