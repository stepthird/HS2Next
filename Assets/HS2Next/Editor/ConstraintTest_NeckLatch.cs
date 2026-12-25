// ConstraintTest, a constraint on the neck and the neck look's latch (7.4a package R, the hole 6.7 closed for the ragdoll's set).
//   CO20  the twins on the dance row at 0.3, the animation stage off (nothing else writes the neck), A's cf_J_Neck under a rotation constraint: at every
//         frame of 1,200 what the pose sources leave on A's neck (the driven set's base) against B's neck, by their bits; the neck look finds its own write
//         by the bits, and the restore at -99 gives the base back through the rotation setter. Present: B's neck takes values that do not hold under a
//         self-set (else the restore could not change a bit), the constraint shows on A, and before the add A's neck equals B's by the bits. The twins
//         are loaded in one batch so they stand in step: the constraint comes inside the neck look's type blend after the load (one second), the only
//         time this pose moves the neck, and the look's ANIMATION pattern keeps a lost latch for good. Loaded one after the other, A was 2 steps ahead
//         in that blend (0.78 degrees apart), an offset that faded over the first ~50 frames: the fixture's, not the product's. Settled first (90
//         frames), nothing moved the neck: a settled look does not exercise the restore, and the row could not show the hole (0 apart with and
//         without the fix). Keep the fixture as it is.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next.Motion.AdvancedPose;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class ConstraintTest
{
    static void Headless_G_NeckLatch()
    {
        Group("CO20", "a constraint on the neck keeps the neck look's latch", CO20);
    }

    static bool CO20Bits(Quaternion a, Quaternion b) =>
        BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x) && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) &&
        BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z) && BitConverter.SingleToInt32Bits(a.w) == BitConverter.SingleToInt32Bits(b.w);

    static void CO20()
    {
        const int Frames = 1200;
        var h = NewHost();
        try
        {
            var added = h.Ok(new { cmd = "batch", cmds = new object[] { new { cmd = "chara.load", path = femaleRel, sex = "female" }, new { cmd = "chara.load", path = femaleRel, sex = "female" } } }, "CO20: the twins in one batch");
            string a = (string)added["results"]?[0]?["added"]?[0]?["key"], b = (string)added["results"]?[1]?["added"]?[0]?["key"];
            if (!Check("CO20: the twins' keys", a != null && b != null)) return;
            h.Ok(new { cmd = "batch", cmds = new object[]
            {
                new { cmd = "chara.motion", key = a, physics = false }, new { cmd = "chara.motion", key = b, physics = false },
                new { cmd = "chara.anime", key = a, group = 11, category = 5, no = 0, time = 0.3f, speed = 0f },
                new { cmd = "chara.anime", key = b, group = 11, category = 5, no = 0, time = 0.3f, speed = 0f },
            } }, "CO20: physics off and the dance row at 0.3, in one batch");
            var ra = h.Rt.FindChara(a); var rb = h.Rt.FindChara(b);
            foreach (var r in new[] { ra, rb }) foreach (var s in r.Motion.Stages) if (s.Name == "anim") s.Enabled = false;
            h.Frames(3);
            string src = Node(h, "CO20: the source");
            Place(h, src, new Vector3(0.5f, 14f, 1f), new Vector3(15f, 25f, -10f));
            Check("CO20 Present: before the add A's neck equals B's by the bits", CO20Bits(B(ra, "cf_J_Neck").localRotation, B(rb, "cf_J_Neck").localRotation),
                $"{Deg(B(ra, "cf_J_Neck").localRotation, B(rb, "cf_J_Neck").localRotation):G3} degrees apart");
            Put(h, "CO20: a rotation constraint on A's cf_J_Neck", CEntry(new ConstraintEnd(src), new ConstraintEnd(a, "cf_J_Neck"), ConstraintComponents.Rotation));
            h.Frames(1);
            var neckA = B(ra, "cf_J_Neck"); var neckB = B(rb, "cf_J_Neck");
            var entry = DrivenPoseDriver.Of(ra)?.Set?.Of(neckA);
            if (!Check("CO20: A's neck is in its driven set", entry != null)) return;
            Check("CO20 Present: the constraint shows on A's neck", Deg(neckA.localRotation, neckB.localRotation) > 1.0,
                $"{Deg(neckA.rotation, h.Rt.HolderOf(src).rotation):G3} degrees from the source, {Deg(neckA.localRotation, neckB.localRotation):G3} from B's neck");
            var scratch = new GameObject("CO20 self-set").transform;
            int first = -1, apart = 0, notHeld = 0;
            double worst = 0;
            var at = new StringBuilder();
            try
            {
                for (int j = 1; j <= Frames; j++)
                {
                    h.Frames(1);
                    var baseA = entry.BaseRot; var qb = neckB.localRotation;
                    if (!CO20Bits(baseA, qb)) { apart++; if (first < 0) first = j; }
                    worst = Math.Max(worst, Deg(baseA, qb));
                    scratch.localRotation = qb;
                    if (!CO20Bits(scratch.localRotation, qb)) notHeld++;
                    if (j == 1 || j == 10 || j == 60 || j == 300 || j == 600 || j == Frames) at.Append($"{j}: {Deg(baseA, qb):G3}, ");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(scratch.gameObject); }
            Check("CO20 Present: B's neck took values that do not hold under a self-set", notHeld > 0, $"{notHeld} of {Frames} frames");
            Check($"CO20: what the pose sources leave on A's neck equals B's neck by the bits at each of {Frames} frames", apart == 0,
                $"{apart} frames apart, the first at frame {first}, at most {worst:G3} degrees; degrees by frame: {at}");
            Measure($"CO20: {apart} of {Frames} frames apart (first {first}), at most {worst:G3} degrees; {notHeld} frames of B's neck do not hold under a self-set");
        }
        finally { h.Dispose(); }
    }
}
