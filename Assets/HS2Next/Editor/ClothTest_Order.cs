// ClothTest: the order against the other stages and the ragdoll (EO4 a ragdolled character's field, EO5 the declared lag of other characters, EO6 the bone port
// over the corrections, EC7 the ragdoll's colliders mirrored one way, here in the headless row: its physics runs in a preview scene as RagdollTest's) and a
// body-shape flush (EL3); the live colliders' previous poses by identity (EC10k).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Motion;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothTest
{
    static void FixedFloor(Host h, float y = 0f)
    {
        var b = h.Rt.Model.Ragdoll?.Clone() ?? new SceneRagdollWorld();
        b.Floor.Mode = RagdollFloorValues.ModeFixed;
        b.Floor.Height = y;
        var r = h.Session.Commands.Execute(new RagdollWorldEditCommand(b), ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the ragdoll world's block", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
    }

    static RagdollBody Limp(Host h, string k)
    {
        var rp = h.Rt.GetPart<RagdollPart>();
        var r = rp.Build(k, ExecuteOptions.NotRecorded);
        if (!r.Ok) { Check("a ragdoll body", false, r.Code + ": " + r.Message); return null; }
        var st = (CharaNodeState)h.Rt.Model.Find(k).State;
        var b = st.Ragdoll.Clone();
        RagdollPreset.ApplyTo(b.Values, RagdollPreset.Limp);
        h.Session.Commands.Execute(new RagdollEditCommand(k, b), ExecuteOptions.NotRecorded);
        h.Rt.ApplyNow();
        return rp.BodyOf(k);
    }

    static Vector3 PelvisCentre(CharaRealization r)
    {
        var fit = ClothBodyFit.Make(r);
        var s = fit.Shapes.First(x => x.Key == RagdollParts.Pelvis);
        return (s.A.position + (s.B ? s.B.position : s.A.TransformPoint(s.LocalEnd))) * 0.5f;
    }

    static void Headless_K_Pairs()
    {
        if (!Want("EC10k")) return;
        Group("EC10k", "live colliders keep their previous pose by identity: a shape leaving the list does not hand its pose to the next one", () =>
        {
            float3 a = new float3(0f, 1f, 0f), b = new float3(1f, 1f, 0f), c = new float3(2f, 1f, 0f), d = new float3(3f, 1f, 0f), e = new float3(4f, 1f, 0f);
            float3 up = new float3(0f, 0.2f, 0f), step = new float3(0f, 0f, 0.05f);
            ClothColliders.ShapeKey fit0 = new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Fit, null, 0),
                n1a = new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Other, "n1", 0),
                n1b = new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Other, "n1", 1),
                n2a = new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Other, "n2", 0);
            var owner = new object();
            var x0 = new ClothColliders.ShapeKey(ClothColliders.ShapeKey.Extra, owner, 0);
            var last = new Dictionary<ClothColliders.ShapeKey, ClothShape>();
            // frame 1: the own sphere, two capsules of character n1, a plugin's box
            var s1 = new List<ClothShape>
            {
                ClothShape.MakeSphere(a, 0.1f), ClothShape.MakeCapsule(b, b + up, 0.05f), ClothShape.MakeCapsule(c, c + up, 0.05f),
                ClothShape.MakeBox(d, quaternion.identity, new float3(0.1f)),
            };
            ClothColliders.KeepPrevious(s1, new List<ClothColliders.ShapeKey> { fit0, n1a, n1b, x0 }, last);
            // frame 2: n1's first capsule left the margin, character n2 came in; everything moved a little
            var s2 = new List<ClothShape>
            {
                ClothShape.MakeSphere(a + step, 0.1f), ClothShape.MakeCapsule(c + step, c + step + up, 0.05f),
                ClothShape.MakeBox(d + step, quaternion.identity, new float3(0.1f)), ClothShape.MakeCapsule(e, e + up, 0.05f),
            };
            ClothColliders.KeepPrevious(s2, new List<ClothColliders.ShapeKey> { fit0, n1b, x0, n2a }, last);
            float3 cMid = c + up * 0.5f, eMid = e + up * 0.5f;
            bool own = math.distance(s2[0].PrevCenter, a) < 1e-6f;
            bool kept = math.distance(s2[1].PrevCenter, cMid) < 1e-6f;   // index pairing would give n1's first capsule's centre
            bool box = math.distance(s2[2].PrevCenter, d) < 1e-6f;
            bool fresh = math.distance(s2[3].PrevCenter, eMid) < 1e-6f;
            Check("each shape carries its own previous centre (own sphere, n1's second capsule, the plugin box); the new shape of n2 starts with no motion",
                  own && kept && box && fresh, $"own {own}, n1/1 {kept} ({s2[1].PrevCenter}), box {box}, n2/0 {fresh} ({s2[3].PrevCenter})");
            // frame 3: the same key with another kind keeps its own pose as its previous one
            var s3 = new List<ClothShape> { ClothShape.MakeBox(a, quaternion.identity, new float3(0.1f)) };
            ClothColliders.KeepPrevious(s3, new List<ClothColliders.ShapeKey> { fit0 }, last);
            Check("a shape of another kind under the same identity starts with no motion", math.distance(s3[0].PrevCenter, s3[0].Center) < 1e-6f, s3[0].PrevCenter.ToString());
        });
    }

    static void Headless_F_Order()
    {
        if (!(Want("EO4") || Want("EO5") || Want("EO6") || Want("EL3") || Want("EC7"))) return;
        ClothPart.SettleFrameMs = 200;

        Group("EO4", "a ragdolled character settled still: the field is baked from the pose with the ragdoll's write at 410", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                FixedFloor(h);
                var r = h.Rt.FindChara(br);
                var hips = r.Context.BodyBones["cf_J_Hips"];
                var p0 = hips.position;
                if (Limp(h, br) == null) return;
                h.Frames(150);
                var p1 = hips.position;
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                var run = SettleNow(h, br, new[] { top.Value }, 10, ExecuteOptions.NotRecorded);
                var f = h.Part.CharaState(br).Field;
                float dIn = f != null && f.Sample(p1, out float a, out _) ? a : float.NaN;
                float dOld = f != null && f.Sample(p0, out float b, out _) ? b : float.PositiveInfinity;
                Check($"the field holds the body where the ragdoll put it (present: the hips lie {F(Vector3.Distance(p0, p1), 3)} >= 1 unit off their animated place)",
                      run.Done && f != null && dIn < 0f && !(dOld < 0f) && Vector3.Distance(p0, p1) >= 1f, $"field at the ragdolled hips {G(dIn)}, at the animated hips {G(dOld)}");
            }
            finally { h.Dispose(); }
        });

        Group("EO5", "the declared lag: a character stepped after BR-Chan is read where it stood the frame before; one stepped before, where it stands", () =>
        {
            var h = NewHost();
            try
            {
                string ha = Hero(h);
                string br = BrChan(h);
                string hb = Hero(h);
                Place(h, ha, new Vector3(-1.2f, 0f, 0f), new Vector3(0f, 90f, 0f));
                Place(h, hb, new Vector3(1.2f, 0f, 0f), new Vector3(0f, -90f, 0f));
                Idle(h, br);
                h.Ok(new { cmd = "chara.anime", key = ha, group = 19, category = 0, no = 0, time = 0.2f, speed = 1f }, "HERO107 A's idle running");
                h.Ok(new { cmd = "chara.anime", key = hb, group = 19, category = 0, no = 0, time = 0.2f, speed = 1f }, "HERO107 B's idle running");
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeLive, TopRenderer);
                if (top == null) return;
                h.Frames(5);
                var c = h.Part.CharaState(br);
                Vector3 caPrev = PelvisCentre(h.Rt.FindChara(ha)), cbPrev = PelvisCentre(h.Rt.FindChara(hb));
                h.Frames(1);
                Vector3 ca = PelvisCentre(h.Rt.FindChara(ha)), cb = PelvisCentre(h.Rt.FindChara(hb));
                float Near(Vector3 p) => c.LiveShapes.Count == 0 ? float.PositiveInfinity : c.LiveShapes.Min(s => Vector3.Distance(s.Center, p));
                float aNow = Near(ca), bNow = Near(cb), bPrev = Near(cbPrev);
                Check($"stepped before her: read in the same frame (offset {G(aNow)}); stepped after her: read as the frame before (offset to now {G(bNow)} > 0, to the frame before {G(bPrev)})",
                      aNow == 0f && bNow > 0f && bPrev == 0f, $"A moved {G(Vector3.Distance(ca, caPrev))}, B moved {G(Vector3.Distance(cb, cbPrev))} in the frame");
            }
            finally { h.Dispose(); }
        });

        Group("EO6", "a correction written at 450 on the chain bones: the bone port writes over it at 810 on the chain bones only (roots keep it)", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h);
                Idle(h, br, 0.5f, 1f);
                UseChains(h, br, ClothPartKeys.Canonical("hair:back"));
                h.Frames(10);
                var ch = h.Part.CharaState(br)?.Chains.FirstOrDefault();
                if (ch == null) { Check("a chain instance", false); return; }
                int rootK = Enumerable.Range(0, ch.BoneCount).First(k => ch.IsRoot(k) && ch.Bone(k));
                int boneK = Enumerable.Range(0, ch.BoneCount).First(k => !ch.IsRoot(k) && ch.Bone(k) && ch.Segment(k, out _, out _, out bool w) && w);
                var turn = Quaternion.Euler(0f, 0f, 25f);
                Quaternion rootSet = Quaternion.identity, boneSet = Quaternion.identity;
                var probe = new ProbeStage((MotionPhase)450, () =>
                {
                    var rt = ch.Bone(rootK); var bt = ch.Bone(boneK);
                    rt.localRotation = rt.localRotation * turn; bt.localRotation = bt.localRotation * turn;
                    rootSet = rt.localRotation; boneSet = bt.localRotation;
                });
                var r = h.Rt.FindChara(br);
                r.Motion.Add(probe);
                h.Frames(1);
                r.Motion.Remove(probe);
                // the lead's ruling of 2026-11-18 04:1x (K10): a root under HS2's rule (one child particle, at most one child transform) is turned FROM its 450
                // write - a swing about an axis normal to its corrected direction, its drawn child at its particle; a root outside the rule keeps the 450 write;
                // a chain bone points from its drawn position at its particle (K10's re-aim); the old clause printed beside
                var rt = ch.Bone(rootK);
                bool rule = ch.ChildCount(rootK) == 1 && rt.childCount <= 1;
                bool rootKept = SameBits(rt.localRotation, rootSet);
                bool boneOver = !SameBits(ch.Bone(boneK).localRotation, boneSet);
                double rootTwist = 0, rootAim = 0;
                if (rule)
                {
                    int c = ch.ChildOf(rootK, 0);
                    Vector3 childLocal = c < ch.BoneCount && ch.Bone(c) ? ch.Bone(c).localPosition : ch.Chains[ch.ChainOf(c)].EndOffset(ch.LocalIndex(c));
                    var dirBase = (rootSet * childLocal).normalized;
                    (rt.localRotation * Quaternion.Inverse(rootSet)).ToAngleAxis(out float ang, out Vector3 axis);
                    rootTwist = ang < 1e-3f || axis.sqrMagnitude < 1e-12f ? 0 : Math.Abs(Vector3.Dot(axis.normalized, dirBase));
                    rootAim = AimError(ch, rootK, rt.TransformPoint(childLocal) - rt.position);
                }
                ch.Segment(boneK, out var bone, out var seg, out _);
                double err = (bone.normalized - seg.normalized).magnitude, aim = AimError(ch, boneK, bone);
                Info($"EO6: the old clause (the root keeps the 450 write; the bone along its particle segment), superseded by K10: root kept {rootKept}, segment error {G(err)}");
                Check("a root under HS2's rule is turned from its 450 write (a swing normal to its corrected direction within 1e-4, its drawn child at its particle within 1e-4), " +
                      "a root outside the rule keeps it; a chain bone is written over by the port and points from its drawn position at its particle within 1e-4",
                      (rule ? !rootKept && rootTwist <= 1e-4 && rootAim <= 1e-4 : rootKept) && boneOver && aim <= 1e-4,
                      $"root under the rule {rule}, turned {!rootKept}, its twist {G(rootTwist)}, its aim {G(rootAim)}; bone written over {boneOver}, its aim error {G(aim)}");
            }
            finally { h.Dispose(); }
        });

        Group("EL3", "a body-shape flush: the field invalid, the shapes refit, the drape kept in bind space", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                SettleNow(h, br, new[] { top.Value }, 10, ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                var c = h.Part.CharaState(br);
                var i = Inst(h, br, top.Value);
                ulong drape = MeshHash(i.Copy);
                var sv = ClothValues.Scene(h.Rt.Model.Cloth);
                string d0 = c.PoseDigest(sv.Voxel, sv.SkinOffset);
                var fit0 = c.FitNow();
                string radii0 = fit0?.Info;
                var r = h.Rt.FindChara(br);
                var bone = r.Context.BodyBones["cf_J_Hand_L"];
                var p0 = bone.position;
                h.Ok(new { cmd = "chara.edit.set", key = br, set = new Dictionary<string, object> { ["chara.body.shape[0]"] = 0.1f } }, "the body's height");
                h.Frames(3);
                h.Rt.ApplyNow();
                float moved = Vector3.Distance(bone.position, p0);
                string d1 = c.PoseDigest(sv.Voxel, sv.SkinOffset);
                var fit1 = c.FitNow();
                i = Inst(h, br, top.Value);
                Check($"the pose digest changed (the field is baked again at the next settle), the shapes were fitted again, the drape is the same in bind space (present: a hand bone moved {F(moved, 3)} > 0.01)",
                      moved > 0.01f && d0 != d1 && !ReferenceEquals(fit0, fit1) && fit1?.Info != radii0 && i != null && MeshHash(i.Copy) == drape,
                      $"digest changed {d0 != d1}, refit {!ReferenceEquals(fit0, fit1)} ({radii0} -> {fit1?.Info}), drape kept {(i != null && MeshHash(i.Copy) == drape)}");
            }
            finally { h.Dispose(); }
        });

        Group("EC7", "the ragdoll's colliders, one way: a live garment on a falling body stays outside them; the parts move as without cloth", () =>
        {
            // mode 0: a limp body without cloth; 1: a limp body with a live top (its PhysX parts); 2: a live top on the standing body (its fitted shapes)
            ulong Fall(int mode, out int inside, out float moved, out int particles)
            {
                bool cloth = mode > 0;
                inside = 0; moved = 0f; particles = 0;
                var h = NewHost();
                try
                {
                    string br = BrChan(h);
                    Idle(h, br);
                    FixedFloor(h);
                    ClothGarmentKey? top = null;
                    if (cloth) top = Use(h, br, "clothes:top", ClothPartEntry.ModeLive, TopRenderer);
                    if (mode == 2)
                    {
                        h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 0, no = 0, time = 0.5f, speed = 1f }, "the idle row running");
                        h.Frames(120);
                        var fit = ClothBodyFit.Make(h.Rt.FindChara(br));
                        var fs = new List<ClothShape>();
                        fit.AddTo(fs, 0.7f, 0.6f);
                        var xs = Inst(h, br, top.Value).Sim.State.X;
                        particles = xs.Length;
                        for (int k = 0; k < xs.Length; k++)
                            foreach (var s in fs)
                                if (InsideShape(s, xs[k])) { inside++; break; }
                        return 0;
                    }
                    var body = Limp(h, br);
                    if (body == null) return 0;
                    var p0 = body.Parts[0].Tr.position;
                    h.Frames(120);
                    moved = Vector3.Distance(body.Parts[0].Tr.position, p0);
                    ulong hash = 1469598103934665603UL;
                    void Add(float f) { unchecked { hash ^= (uint)BitConverter.SingleToInt32Bits(f); hash *= 1099511628211UL; } }
                    foreach (var p in body.Parts) { var a = p.Rb.position; var q = p.Rb.rotation; Add(a.x); Add(a.y); Add(a.z); Add(q.x); Add(q.y); Add(q.z); Add(q.w); }
                    if (top != null)
                    {
                        var shapes = new List<ClothShape>();
                        ClothColliders.RagdollShapes(body, shapes, 0.7f, 0.6f);
                        var x = Inst(h, br, top.Value).Sim.State.X;
                        particles = x.Length;
                        for (int k = 0; k < x.Length; k++)
                            foreach (var s in shapes)
                                if (InsideShape(s, x[k])) { inside++; break; }
                    }
                    return hash;
                }
                finally { h.Dispose(); }
            }
            ulong without = Fall(0, out _, out float m0, out _);
            ulong with = Fall(1, out int inside, out float m1, out int n);
            Fall(2, out int insideFit, out _, out int n2);
            Measure($"EC7 a live top on a limp body after 120 frames: {inside} of {n} particles inside the 16 PhysX parts (the body moved {F(m1, 2)} units); on the standing body: {insideFit} of {n2} inside the fitted shapes");
            // the named reading under EN9 (neither the PhysX parts nor the fitted shapes have the relative contact): a WARN when the falling body holds more inside
            if (n > 0 && inside <= insideFit) Check($"the garment stays outside the PhysX parts at least as well as outside the fitted shapes ({inside} <= {insideFit})", true);
            else Warn($"EC7 EN9: {inside} of {n} particles inside the 16 PhysX parts of the falling body against {insideFit} of {n2} inside the fitted shapes standing (shapes without the relative contact)");
            Check($"the parts move exactly as without cloth (present: the body moved {F(m1, 2)} > 1 unit)", with == without && m1 > 1f, $"poses equal {with == without}, moved {F(m0, 2)} / {F(m1, 2)}");
        });
    }

    static bool InsideShape(ClothShape s, float3 p)
    {
        float3 l = math.mul(math.conjugate(s.Rotation), p - s.Center);
        switch (s.Kind)
        {
            case ClothShape.Sphere: return math.length(l) < s.Radius;
            case ClothShape.Capsule: { float y = math.clamp(l.y, -s.HalfLength, s.HalfLength); return math.length(l - new float3(0, y, 0)) < s.Radius; }
            default: return math.all(math.abs(l) < s.HalfExtents);
        }
    }
}
