// ChainTest, the skinned body (spec 8.1, 8.3): an expression rebakes and the old field acts until the new one is done (IC4), a falling ragdoll's chains
// stay out of the body (IC5), an accessory's collider keeps a strand out (IC6), a thumbnail's suspend restores and the resume jump-resets (IU4).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>A limp ragdoll body on a fixed floor at 0 (ClothTest EC7's way).</summary>
    static void LimpOnFloor(Host h, string k)
    {
        var rw = h.Rt.Model.Ragdoll?.Clone() ?? new SceneRagdollWorld();
        rw.Floor.Mode = RagdollFloorValues.ModeFixed;
        rw.Floor.Height = 0f;
        var r0 = h.Session.Commands.Execute(new RagdollWorldEditCommand(rw), ExecuteOptions.NotRecorded);
        if (!r0.Ok) Check("the ragdoll world's block", false, r0.Code + ": " + r0.Message);
        h.Rt.ApplyNow();
        var rp = h.Rt.GetPart<RagdollPart>();
        var built = rp.Build(k, ExecuteOptions.NotRecorded);
        if (!built.Ok) { Check("a ragdoll body", false, built.Code + ": " + built.Message); return; }
        var st = ((CharaNodeState)h.Rt.Model.Find(k).State).Ragdoll.Clone();
        RagdollPreset.ApplyTo(st.Values, RagdollPreset.Limp);
        h.Session.Commands.Execute(new RagdollEditCommand(k, st), ExecuteOptions.NotRecorded);
        h.Rt.ApplyNow();
    }

    static void WaitField(Host h, ClothChara cc, double seconds = 120)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (cc != null && (cc.ChainBody != "field" || cc.ChainFieldBaking) && sw.Elapsed.TotalSeconds < seconds) { h.Frames(1); System.Threading.Thread.Sleep(1); }
    }

    static void Headless_J_Body()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            Idle(h, br);
            string hair = ClothPartKeys.Canonical("hair:back");
            HairUse(h, br, hair);
            var cc = Chara(h, br);
            WaitField(h, cc);
            var ch = Inst(h, br, hair);

            Group("IC4", "an expression change rebakes the head; the old field acts until the new one completes (body field throughout)", () =>
            {
                int bakes0 = cc.SkinnedBakes;
                h.Ok(new { cmd = "chara.face", key = br, mouth = 5 }, "chara.face mouth 5");
                bool fieldThroughout = true;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                h.Frames(1);
                bool started = cc.SkinnedBakes > bakes0;
                while (cc.ChainFieldBaking && sw.Elapsed.TotalSeconds < 120) { fieldThroughout &= cc.ChainBody == "field"; h.Frames(1); System.Threading.Thread.Sleep(1); }
                fieldThroughout &= cc.ChainBody == "field";
                Check($"a bake started ({cc.SkinnedBakes - bakes0} after the mouth change: the head's blend weights moved), body \"field\" in every frame until it ended ({F(sw.Elapsed.TotalSeconds, 2)} s)",
                      started && fieldThroughout && !cc.ChainFieldBaking, "");
                h.Ok(new { cmd = "chara.face", key = br, mouth = 0 }, "chara.face mouth 0");
                WaitField(h, cc);
            });

            Group("IC6", "an accessory's collider of an earlier slot keeps a strand out (a sphere on the strand's path)", () =>
            {
                // a sphere collider placed on a back hair strand, as an accessory's own collider would stand there: the part's own colliders are the
                // instance's list (spec 8.3); here one is added to the instance's own list through a test object under the accessory
                var acc = h.Rt.FindChara(br).Context.Accessories?.FirstOrDefault(a => a != null && a.Object);
                if (acc == null || ch == null) { Check("an accessory object and the back hair", false); return; }
                int tip = ch.Strands[0].Particles[ch.Strands[0].Particles.Length - 1];
                var go = new GameObject("chaintest_collider");
                go.transform.SetParent(acc.Object.transform, false);
                go.transform.position = (Vector3)ch.State.X[tip];
                var col = go.AddComponent<global::DynamicBoneCollider>();
                col.m_Radius = 0.3f; col.m_Height = 0f; col.m_Bound = 0;
                try
                {
                    foreach (var c in ch.Chains) c.Source.m_Colliders.Add(col);
                    ch.Retake(ch.Entry);   // the instance takes its chains' lists again
                    bool listed = ch.OwnColliders.Contains(col);
                    h.Frames(60);
                    double inside = 0;
                    float radius = HS2Next.Motion.DynamicBones.DynamicBoneColliders.FromCollider(col, false).Radius;
                    for (int i = 0; i < ch.Particles; i++) if (!ch.IsRoot(i)) inside = Math.Max(inside, radius - math.distance(ch.State.X[i], (float3)go.transform.position));
                    Check($"the collider is the instance's own ({listed}); no particle inside it by more than 1e-3 (deepest {G(inside)}; present: the strand's tip stood at its centre)", listed && inside <= 1e-3, "");
                }
                finally
                {
                    foreach (var c in ch.Chains) c.Source.m_Colliders.Remove(col);
                    UnityEngine.Object.DestroyImmediate(go);
                    ch.Retake(ch.Entry);
                    h.Frames(5);
                }
            });

            Group("IU4", "a thumbnail's suspend restores the bones and stands down; the resume jump-resets", () =>
            {
                Place(h, br, Vector3.zero, new Vector3(0f, 50f, 0f));
                h.Frames(4);
                double swung = Swing(ch);
                var root = h.Rt.FindChara(br).Root;
                var resume = ClothDriver.Instance.Suspend(root);
                int atRest = 0, bones = 0;
                foreach (var c in ch.Chains)
                    for (int i = 1; i < c.ParticleCount; i++)
                    {
                        var t = c.ParticleTransform(i);
                        if (!t) continue;
                        bones++;
                        if (SameBits(t.localRotation, c.RestLocalRotation(i))) atRest++;
                    }
                bool down = ch.Chains.All(c => !c.Foundation);
                resume?.Dispose();
                double after = 0;
                for (int i = 0; i < ch.Particles; i++) after = Math.Max(after, math.distance(ch.State.X[i], ch.State.A[i]));
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(5);
                Check($"suspended: {atRest} of {bones} chain bones at the start pose, the chains given back ({down}); resumed: particles at the animated pose (worst {G(after)} <= 1e-6) (present: it swung {F(swung)} > 0.01)",
                      resume != null && atRest == bones && bones > 0 && down && after <= 1e-6 && swung > 0.01, "");
            });
        }
        finally { h.Dispose(); }

        Group("IC5", "a falling ragdoll: the chain-rich chains' points inside the skinned field at most 1 % (the body moves over 1 unit)", () =>
        {
            var h2 = NewHost();
            try
            {
                var k = ChainRich(h2);
                Idle(h2, k);
                var l = AllUnder(h2, k);
                var cc = Chara(h2, k);
                WaitField(h2, cc);
                var hips = h2.Rt.FindChara(k).Context.BodyBones["cf_J_Hips"];
                var p0 = hips.position;
                LimpOnFloor(h2, k);
                int pts = 0, inside = 0;
                for (int f = 0; f < 120; f++)
                {
                    h2.Frames(1);
                    if (f % 10 != 9) continue;
                    foreach (var c in l)
                        for (int i = 0; i < c.Particles; i++)
                        {
                            if (c.IsRoot(i)) continue;
                            pts++;
                            if (BodyAt(cc, c.State.X[i], out float d, out _) && d < -0.0125f) inside++;
                        }
                }
                double moved = Vector3.Distance(p0, hips.position);
                h2.Call(new { cmd = "ragdoll.release", key = k, undo = false });
                double share = pts > 0 ? 100.0 * inside / pts : 100;
                Check($"{inside} of {pts} chain points inside the skinned field by more than 0.0125 ({F(share, 2)} % <= 1 %; present: the hips moved {F(moved, 2)} > 1 unit)", share <= 1 && moved > 1 && pts > 0, "");
            }
            finally { h2.Dispose(); }
        });
    }
}
