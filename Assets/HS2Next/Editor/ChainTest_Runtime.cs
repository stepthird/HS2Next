// ChainTest, R's runtime groups on the targets (spec 19.2): the instance's life without and with an entry (IE3), the bone port (IM6), the restore at -97
// (IO2), the HS2 stage's switch (IO5), the FK group (IO6), the jump reset (IJ1), a part without neighbours (IL5), a driven entry's base on a chain bone
// under hair physics (IO4d, the lead's ruling Q2 of 2026-11-17).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Motion.AdvancedPose;
using HS2Next.Motion.DynamicBones;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.Save;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>(K10's re-aim, the lead's ruling of 2026-11-18 04:1x) How far a written bone's drawn direction is from the direction from its drawn position at
    /// its (first) child particle's output: |drawn^ - (XOut[child] - bone position)^|.</summary>
    static double AimError(ChainInstance ch, int k, Vector3 bone)
    {
        var t = ch.Bone(k);
        if (!t || ch.ChildCount(k) < 1) return 0;
        Vector3 aim = (Vector3)ch.State.XOut[ch.ChildOf(k, 0)] - t.position;
        return aim.sqrMagnitude < 1e-20f || bone.sqrMagnitude < 1e-20f ? 0 : (bone.normalized - aim.normalized).magnitude;
    }

    static void Headless_B_Runtime()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            var r = h.Rt.FindChara(br);
            Anime(h, br, 19, 0, 0, 0f, 1f);   // Idle_00 running
            h.Frames(30);
            var parts = ChainParts(h, br);
            Info("BR-Chan's parts with chains: " + string.Join(", ", parts));
            string hair = ClothPartKeys.Canonical("hair:back");
            ChainInstance ch = null;

            Group("IE3", "no cloth state, stage or job without an instance; with one: present", () =>
            {
                bool noneBefore = Chara(h, br) == null && !r.Motion.Stages.Any(s => s.Name.StartsWith("cloth.", StringComparison.Ordinal));
                HairUse(h, br, hair);
                h.Frames(2);
                ch = Inst(h, br, hair);
                bool present = Chara(h, br) != null && ch != null && ch.Particles > 0 && ch.State != null && r.Motion.Stages.Any(s => s.Name == ClothStepStage.StageName);
                Check($"without an entry: no cloth state and no cloth.* stage; with the back hair's entry: the state, the instance ({ch?.Particles ?? 0} particles) and cloth.step present",
                      noneBefore && present, $"before {noneBefore}, after {present}");
            });
            if (ch == null) { Check("the back hair's chain instance", false); return; }

            Group("IM6", "the port: a written bone points along its particle segment (one child); positions are not written, a root only under HS2's rule", () =>
            {
                var rootRot = Enumerable.Range(0, ch.BoneCount).Where(ch.IsRoot).Where(k => ch.Bone(k)).ToDictionary(k => k, k => ch.Bone(k).localRotation);
                var pos = Enumerable.Range(0, ch.BoneCount).Where(k => ch.Bone(k)).ToDictionary(k => k, k => ch.Bone(k).localPosition);
                Place(h, br, Vector3.zero, new Vector3(0f, 60f, 0f));
                h.Frames(20);
                double worst = 0, worstAim = 0;
                int written = 0, rootsMoved = 0, posMoved = 0;
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    if (ch.ChildCount(k) != 1 || !ch.Segment(k, out var bone, out var seg, out bool wr) || !wr) continue;
                    written++;
                    worst = Math.Max(worst, (bone.normalized - seg.normalized).magnitude);
                    worstAim = Math.Max(worstAim, AimError(ch, k, bone));
                }
                double swing = Swing(ch);
                int rootsRule = 0, rootsRuleTurned = 0;
                // HS2 DynamicBone's root rule (K10, the lead's ruling of 2026-11-18 03:2x): a root with one child particle and at most one child transform is turned
                foreach (var kv in rootRot)
                {
                    bool rule = ch.ChildCount(kv.Key) == 1 && ch.Bone(kv.Key).childCount <= 1;
                    bool turned = !SameBits(ch.Bone(kv.Key).localRotation, kv.Value);
                    if (rule) rootsRule++;
                    if (turned && rule) rootsRuleTurned++;
                    if (turned && !rule) rootsMoved++;
                }
                foreach (var kv in pos) if (!SameBits(ch.Bone(kv.Key).localPosition, kv.Value)) posMoved++;
                Info($"IM6: the old clause (a written bone along its particle segment within 1e-4), superseded by K10's re-aim: worst {G(worst)}");
                Check($"every written one-child bone points from its drawn position at its particle within 1e-4 (K10's re-aim; present: the chain swings {F(swing)} > 0.05 from its animated place)",
                      written > 0 && worstAim <= 1e-4 && swing > 0.05, $"{written} bones written, worst {G(worstAim)}");
                Check("positions are never written; a root is written only under HS2's rule (one child particle, at most one child transform)", rootsMoved == 0 && posMoved == 0, $"roots turned outside the rule {rootsMoved} of {rootRot.Count - rootsRule}; under the rule {rootsRuleTurned} of {rootsRule} turned (printed); positions moved {posMoved} of {pos.Count}");
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(10);
            });

            Group("IO2", "the restore at -97: after a frame with a write, every written bone at its start pose (the chain's captured rest)", () =>
            {
                Place(h, br, Vector3.zero, new Vector3(0f, -45f, 0f));
                h.Frames(4);
                double turned = 0;
                int written = 0;
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    if (!ch.PortWritten(k)) continue;
                    written++;
                    var c = ch.Chains[ch.ChainOf(k)];
                    turned = Math.Max(turned, Deg(ch.Bone(k).localRotation, c.RestLocalRotation(ch.LocalIndex(k))));
                }
                Chara(h, br).RestoreBones();   // what cloth.restore runs at -97
                int atRest = 0, bones = 0;
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    if (ch.IsRoot(k) || !ch.Bone(k) || ch.ChildCount(k) == 0) continue;
                    bones++;
                    var c = ch.Chains[ch.ChainOf(k)];
                    if (SameBits(ch.Bone(k).localRotation, c.RestLocalRotation(ch.LocalIndex(k)))) atRest++;
                }
                Check($"every written bone at its captured start pose, bit for bit (present: {written} bones written, the port turned one {F(turned, 2)} > 1 degree)",
                      atRest == bones && bones > 0 && turned > 1, $"{atRest} of {bones}");
                h.Frames(1);
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(10);
            });

            Group("IO5", "the HS2 stage: the part's chains are off under the entry, on under the A/B switch (game), off again after it", () =>
            {
                var db = Db(h, br);
                var mine = ch.Chains.ToList();
                bool offUnder = mine.Count > 0 && mine.All(c => !db.WantActive(c) && !c.Active);
                ch.SetShowGame(true, db);
                h.Frames(2);
                int on = mine.Count(c => db.WantActive(c) && c.Active);
                bool instOff = !ch.Active;
                ch.SetShowGame(false, db);
                h.Frames(2);
                bool offAgain = mine.All(c => !db.WantActive(c) && !c.Active) && ch.Active;
                Check($"WantActive false under the entry; true under the switch ({on} of {mine.Count} chains on, the instance stood down {instOff}); false again after",
                      offUnder && on == mine.Count && on > 0 && instOff && offAgain, $"under {offUnder}, game {on}, after {offAgain}");
            });

            Group("IO6", "Hair FK: on puts the bones at rest that frame; off swings again in the next running frame", () =>
            {
                var db = Db(h, br);
                Place(h, br, Vector3.zero, new Vector3(0f, 40f, 0f));   // under the carry rule's 45 degrees (a carried turn does not swing)
                h.Frames(3);
                double before = Swing(ch);
                db.SetHairFk(true);
                h.Frames(1);
                int atRest = 0, bones = 0;
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    if (ch.IsRoot(k) || !ch.Bone(k) || ch.ChildCount(k) == 0) continue;
                    bones++;
                    var c = ch.Chains[ch.ChainOf(k)];
                    if (SameBits(ch.Bone(k).localRotation, c.RestLocalRotation(ch.LocalIndex(k)))) atRest++;
                }
                bool off = !ch.Active;
                db.SetHairFk(false);
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(1);
                bool onAgain = ch.Active;
                h.Frames(3);
                Check($"FK on: off at once, every chain bone at its start pose (present: it swung {F(before)} > 0.01); off: on in the next running frame",
                      off && atRest == bones && bones > 0 && onAgain && before > 0.01, $"{atRest} of {bones} at rest, on again {onAgain}");
                h.Frames(10);
            });

            Group("IJ1", "PhysicsJumps.ResetNow reaches a chain instance: x = a, v = 0", () =>
            {
                Place(h, br, new Vector3(0.5f, 0f, 0f), new Vector3(0f, 40f, 0f));
                h.Frames(3);
                double swung = Swing(ch);
                PhysicsJumps.ResetNow(r, "test", includeInactiveChains: false);
                double worstX = 0, worstV = 0;
                for (int i = 0; i < ch.State.Count; i++) { worstX = Math.Max(worstX, math.distance(ch.State.X[i], ch.State.A[i])); worstV = Math.Max(worstV, math.length(ch.State.V[i])); }
                Check($"every particle at its animated place within 1e-6 with v = 0 (present: the chain had swung {F(swung)} > 0.01)", worstX <= 1e-6 && worstV == 0 && swung > 0.01,
                      $"{ch.State.Count} particles, worst |x - a| {G(worstX)}, worst |v| {G(worstV)}");
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(10);
            });

            Group("IO4d", "a new driven entry on a chain bone under hair physics takes its base at the start pose (the port's write is restored at -97 first)", () =>
            {
                // a written bone the port turned more than 1 degree in the frame before
                Place(h, br, Vector3.zero, new Vector3(0f, -60f, 0f));
                h.Frames(3);
                int pick = -1; double turned = 0;
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    if (!ch.PortWritten(k)) continue;
                    var c = ch.Chains[ch.ChainOf(k)];
                    double d = Deg(ch.Bone(k).localRotation, c.RestLocalRotation(ch.LocalIndex(k)));
                    if (d > turned) { turned = d; pick = k; }
                }
                if (pick < 0) { Check("a bone the port turned", false); return; }
                var bone = ch.Bone(pick);
                var rest = ch.Chains[ch.ChainOf(pick)].RestLocalRotation(ch.LocalIndex(pick));
                string address = AdvancedPoseResolver.Bones(r).FirstOrDefault(x => x.Bone == bone)?.Address;
                var e = address != null ? DrivenPoseDriver.Bind(r, address) : null;
                if (e == null) { Check("the bone's driven entry", false, "address " + (address ?? "none")); return; }
                e.SetPos(bone.localPosition);   // a value on the position channel: the rotation channel stays the pose's, the base is taken at the first write
                h.Frames(1);
                double baseDeg = Deg(e.BaseRot, rest);
                Check($"the driven entry's base rotation equals the start pose's within 1e-6 degrees-equivalent (present: the port turned the bone {F(turned, 2)} > 1 degree the frame before)",
                      baseDeg <= 1e-4 && turned > 1, $"base vs start pose {G(baseDeg)} degrees, quaternion distance {G(Math.Abs(1 - Math.Abs(Quaternion.Dot(e.BaseRot, rest))))}");
                e.Clear(DrivenChannels.Position);
                h.Frames(2);
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(10);
            });

            Group("IL5", "a part with no neighbour pair: hair.noNeighbours (a one-strand accessory); a part with pairs has none", () =>
            {
                string acc = parts.FirstOrDefault(p => p.StartsWith("acc:", StringComparison.Ordinal));
                if (acc == null) { Check("BR-Chan has an accessory with chains", false); return; }
                HairUse(h, br, acc);
                h.Frames(2);
                var a = Inst(h, br, acc);
                bool none = a != null && a.Neighbours.Rule == ChainNeighbourRule.None && a.Findings.Contains(ChainFindings.NoNeighbours);
                bool hairHas = ch.Neighbours.Rule != ChainNeighbourRule.None && !ch.Findings.Contains(ChainFindings.NoNeighbours);
                Info($"{acc}: {a?.Strands.Count ?? 0} strands, rule {a?.Neighbours.Rule}; back hair: {ch.Strands.Count} strands, rule {ch.Neighbours.Rule}, {ch.Neighbours.Pairs.Count} pairs");
                Check($"the accessory has the finding and no pair; the back hair has pairs and no finding", none && hairHas, $"accessory {none}, back hair {hairHas}");
                HairUse(h, br, acc, false);
            });
        }
        finally { h.Dispose(); }
    }
}
