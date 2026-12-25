// AdvancedPoseTest, a bone correction on the neck and the neck look's latch (7.4a package R, R3; the sibling of ConstraintTest CO20).
//   AB17  the twins on the dance row at 0.3, the animation stage off (nothing else writes the neck), a rotation correction on A's cf_J_Neck
//         through chara.advancedPose.bones: at every frame of 1,200 what the pose sources leave on A's neck (the correction's base) against
//         B's neck, by their bits; the neck look finds its own write by the bits, and the corrections' restore at -100 gives the base back
//         through the rotation setter. Present: before the correction A's neck equals B's by the bits; the correction shows on A; B's neck
//         takes values that do not hold under a self-set (else the restore could not change a bit). The fixture is CO20's: the twins are
//         loaded in one batch so they stand in step, and the correction comes inside the neck look's type blend after the load (one second),
//         the only time this pose moves the neck; the look's ANIMATION pattern keeps a lost latch for good. Loaded one after the other the
//         twins stand 2 steps apart in that blend, and settled first nothing moves the neck: a settled look does not exercise the restore.
using System;
using System.Text;
using HS2Next.Motion.AdvancedPose;
using HS2Next.Save;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class AdvancedPoseTest
{
    static void Headless_N_NeckLatch()
    {
        Group("AB17", "a correction on the neck keeps the neck look's latch", AB17);
    }

    static bool AB17Bits(Quaternion a, Quaternion b) =>
        BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x) && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) &&
        BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z) && BitConverter.SingleToInt32Bits(a.w) == BitConverter.SingleToInt32Bits(b.w);

    static void AB17()
    {
        const int Frames = 1200;
        var h = NewHost();
        try
        {
            var added = h.Ok(new { cmd = "batch", cmds = new object[] { new { cmd = "chara.load", path = femaleRel, sex = "female" }, new { cmd = "chara.load", path = femaleRel, sex = "female" } } }, "AB17: the twins in one batch");
            string a = (string)added["results"]?[0]?["added"]?[0]?["key"], b = (string)added["results"]?[1]?["added"]?[0]?["key"];
            if (!Check("AB17: the twins' keys", a != null && b != null)) return;
            h.Ok(new { cmd = "batch", cmds = new object[]
            {
                new { cmd = "chara.motion", key = a, physics = false }, new { cmd = "chara.motion", key = b, physics = false },
                new { cmd = "chara.anime", key = a, group = 11, category = 5, no = 0, time = 0.3f, speed = 0f },
                new { cmd = "chara.anime", key = b, group = 11, category = 5, no = 0, time = 0.3f, speed = 0f },
            } }, "AB17: physics off and the dance row at 0.3, in one batch");
            var ra = h.Rt.FindChara(a); var rb = h.Rt.FindChara(b);
            foreach (var r in new[] { ra, rb }) foreach (var s in r.Motion.Stages) if (s.Name == "anim") s.Enabled = false;
            h.Frames(3);
            var neckA = Bone(ra, "cf_J_Neck"); var neckB = Bone(rb, "cf_J_Neck");
            if (!Check("AB17: both necks resolve", neckA && neckB)) return;
            Check("AB17 Present: before the correction A's neck equals B's by the bits", AB17Bits(neckA.localRotation, neckB.localRotation),
                $"{Angle(neckA.localRotation, neckB.localRotation):G3} degrees apart");
            SetBones(h, a, Map(("cf_J_Neck", Corr(rot: new Vec3(15f, -20f, 10f)))));
            h.Frames(1);
            var entry = AdvancedPoseDriver.Of(ra)?.Set?.Of(neckA);
            if (!Check("AB17: A's neck is in its corrections", entry != null)) return;
            Check("AB17 Present: the correction shows on A's neck", Angle(neckA.localRotation, neckB.localRotation) > 1.0, $"{Angle(neckA.localRotation, neckB.localRotation):G3} degrees from B's neck");
            var scratch = new GameObject("AB17 self-set").transform;
            int first = -1, apart = 0, notHeld = 0;
            double worst = 0;
            var at = new StringBuilder();
            try
            {
                for (int j = 1; j <= Frames; j++)
                {
                    h.Frames(1);
                    var baseA = entry.BaseRot; var qb = neckB.localRotation;
                    if (!AB17Bits(baseA, qb)) { apart++; if (first < 0) first = j; }
                    worst = Math.Max(worst, Angle(baseA, qb));
                    scratch.localRotation = qb;
                    if (!AB17Bits(scratch.localRotation, qb)) notHeld++;
                    if (j == 1 || j == 10 || j == 60 || j == 300 || j == 600 || j == Frames) at.Append($"{j}: {Angle(baseA, qb):G3}, ");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(scratch.gameObject); }
            Check("AB17 Present: B's neck took values that do not hold under a self-set", notHeld > 0, $"{notHeld} of {Frames} frames");
            Check($"AB17: what the pose sources leave on A's neck equals B's neck by the bits at each of {Frames} frames", apart == 0,
                $"{apart} frames apart, the first at frame {first}, at most {worst:G3} degrees; degrees by frame: {at}");
            Measure($"AB17: {apart} of {Frames} frames apart (first {first}), at most {worst:G3} degrees; {notHeld} frames of B's neck do not hold under a self-set");
        }
        finally { h.Dispose(); }
    }
}
