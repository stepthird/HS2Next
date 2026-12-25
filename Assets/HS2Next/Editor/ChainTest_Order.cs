// ChainTest, the order of every consumer of chain bones and the entry's life (spec 15.3, 15.4, 16.2, 17): the stage lists (IO1, IE8), a pose source on a
// chain bone shapes the rest (IO3, IO4), the jiggle values reach the mapping (IO8), the ref check (IS5r), a 7.1 entry replays as the new chain (IS6r),
// the undo of an entry (IU2) and the suspend of a thumbnail (IU4).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    static List<string> StageNames(Host h, string k) => h.Rt.FindChara(k).Motion.Stages.Select(s => s.Name).ToList();

    /// <summary>A change of a character's cloth block (no history unless recorded), applied at once.</summary>
    static CommandResult EditBlock(Host h, string k, Func<CharaCloth, string> change, bool record = false)
    {
        var b = (BlockOf(h, k) ?? new CharaCloth()).Clone();
        string why = change(b);
        if (why != null) { Check("the cloth block", false, why); return null; }
        var r = h.Session.Commands.Execute(new ClothEditCommand(k, b, ClothEditCommand.LabelCloth), record ? ExecuteOptions.From(CommandSource.User) : ExecuteOptions.NotRecorded);
        if (!r.Ok) Check("the cloth block's edit", false, r.Code + ": " + r.Message);
        h.Rt.ApplyNow();
        return r;
    }

    static void Headless_H_Order()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            Idle(h, br);
            string hair = ClothPartKeys.Canonical("hair:back"), top = ClothPartKeys.Canonical("clothes:top");

            Group("IO1", "the stage list: an instance adds cloth.restore (-97) and cloth.step (810) and nothing else moves; without one it is the list before", () =>
            {
                var before = StageNames(h, br);
                HairUse(h, br, hair);
                h.Frames(2);
                var with = StageNames(h, br);
                HairUse(h, br, hair, false);
                h.Frames(2);
                var after = StageNames(h, br);
                var added = with.Except(before).ToList();
                bool same = with.Where(n => !n.StartsWith("cloth.", StringComparison.Ordinal)).SequenceEqual(before);
                Check($"with an entry: +[{string.Join(", ", added)}], the other {before.Count} stages in their order; without: the list before ({after.Count} = {before.Count})",
                      added.Count == 2 && added.Contains(ClothRestoreStage.StageName) && added.Contains(ClothStepStage.StageName) && same && after.SequenceEqual(before), "");
            });

            Group("IO4", "a 20-degree correction (450) on a non-root chain bone shows in the chain's still shape: the bone within 2 degrees of the corrected rest", () =>
            {
                HairUse(h, br, hair);
                var ch = Inst(h, br, hair);
                h.Frames(120);
                int k = Enumerable.Range(0, ch.BoneCount).FirstOrDefault(i => !ch.IsRoot(i) && ch.Bone(i) && ch.ChildCount(i) == 1 && ch.PortWritten(i));
                if (k <= 0) { Check("a written non-root bone", false); return; }
                var bone = ch.Bone(k);
                string address = AdvancedPoseResolver.Bones(h.Rt.FindChara(br)).FirstOrDefault(x => x.Bone == bone)?.Address;
                Vector3 a0 = (Vector3)(ch.State.A[ch.ChildOf(k, 0)] - ch.State.A[k]);
                h.Ok(new { cmd = "pose.bones.set", key = br, bone = address, rot = new[] { 0f, 0f, 20f } }, "a 20-degree correction on " + bone.name);
                h.Frames(180);
                ch.Segment(k, out var dir, out _, out _);
                Vector3 rest = (Vector3)(ch.State.A[ch.ChildOf(k, 0)] - ch.State.A[k]);
                double moved = Vector3.Angle(a0, rest), off = Vector3.Angle(dir, rest);
                h.Ok(new { cmd = "pose.bones.clear", key = br, bone = address }, "the correction off");
                h.Frames(30);
                Check($"{bone.name}: the bone's direction within 2 degrees of the corrected rest ({F(off, 3)} deg; present: the correction turned the rest {F(moved, 2)} > 10 deg)",
                      off <= 2 && moved > 10, address);
            });

            Group("IO8", "a jiggle elasticity change reaches the new chain's mapping (the kernel's pull changes)", () =>
            {
                var ch = Inst(h, br, hair);
                var rows = h.Ok(new { cmd = "pose.chains", key = br }, "pose.chains")["chains"] as JArray;
                string address = rows?.Select(x => (string)x["chain"] ?? (string)x["address"]).FirstOrDefault(a => a != null && a.StartsWith("hair:0/", StringComparison.Ordinal));
                if (address == null) { Check("a back hair chain address", false, Short(h.LastText)); return; }
                var pull0 = ch.State.Pull.ToArray();
                h.Ok(new { cmd = "pose.chains.set", key = br, chain = address, elasticity = 0.5 }, "jiggle elasticity 0.5");
                h.Frames(2);
                var pull1 = ch.State.Pull.ToArray();
                int changed = 0;
                for (int i = 0; i < pull0.Length; i++) if (pull0[i] != pull1[i]) changed++;
                h.Ok(new { cmd = "pose.chains.set", key = br, chain = address, elasticity = (float?)null }, "the jiggle value back");
                h.Frames(2);
                Check($"{address}: elasticity 0.5 changed the mapped pull of {changed} particles (first {G(pull0.FirstOrDefault(p => p > 0))} -> {G(pull1.FirstOrDefault(p => p > 0))})", changed > 0, "");
            });

            Group("IO3", "a pose source on a skirt chain bone (a driven bone at 440: no plain clip animates them) moves the chain's rest every frame", () =>
            {
                HairUse(h, br, top);
                var ch = Inst(h, br, top);
                h.Frames(30);
                int k = ch == null ? -1 : Enumerable.Range(0, ch.BoneCount).FirstOrDefault(i => !ch.IsRoot(i) && ch.Bone(i) && ch.ChildCount(i) == 1);
                if (k <= 0) { Check("a skirt chain bone of BR-Chan's top", false); return; }
                var bone = ch.Bone(k);
                var r = h.Rt.FindChara(br);
                string address = AdvancedPoseResolver.Bones(r).FirstOrDefault(x => x.Bone == bone)?.Address;
                var e = address != null ? DrivenPoseDriver.Bind(r, address) : null;
                if (e == null) { Check("a driven entry on " + bone.name, false); return; }
                var c = ch.ChildOf(k, 0);
                float3 t0 = ch.State.A[c];
                e.SetRot(bone.localRotation * Quaternion.Euler(0f, 0f, 20f));
                h.Frames(30);
                double moved = math.distance(t0, ch.State.A[c]);
                e.Clear(HS2Next.Motion.AdvancedPose.DrivenChannels.Rotation);
                h.Frames(5);
                HairUse(h, br, top, false);
                Check($"{bone.name}: the child's animated place (the chain's rest) moved {F(moved)} > 0.01", moved > 0.01, "");
            });

            Group("IS5r", "the ref check: after a swap the entry is inactive (kept, missing), its part's HS2 chains run; a swap back revives the instance", () =>
            {
                HairUse(h, br, hair);
                h.Frames(2);
                string refA = h.Part.Worn(br).First(p => p.Part == hair).Ref;
                h.Ok(new { cmd = "chara.edit.item", key = br, path = "chara.hair.back.item", @ref = VanillaBackHair }, "swap the back hair");
                h.Rt.ApplyNow(); h.Frames(2);
                var cc = Chara(h, br);
                bool inactive = Inst(h, br, hair) == null && cc != null && cc.MissingChains.Any(e => ClothPartKeys.Same(e.Part, hair) && e.Ref == refA)
                                && BlockOf(h, br).Chains.Any(e => e.Ref == refA);
                var db = Db(h, br);
                int hs2On = db.Chains.Count(c => c.Category == DynamicBoneCategory.Hair && c.Kind == 0 && c.Active);
                h.Ok(new { cmd = "chara.edit.item", key = br, path = "chara.hair.back.item", @ref = refA }, "swap it back");
                h.Rt.ApplyNow(); h.Frames(2);
                bool revived = Inst(h, br, hair) != null && !Chara(h, br).MissingChains.Any(e => ClothPartKeys.Same(e.Part, hair));
                Check($"after the swap: no instance, the entry kept and missing, the new hair's HS2 chains on ({hs2On} > 0); swapped back: the instance again", inactive && hs2On > 0 && revived, $"{inactive} / {revived}");
            });

            Group("IS6r", "a 7.1 entry (values chainReach) replays as the new chain; the member is kept", () =>
            {
                EditBlock(h, br, b =>
                {
                    var e = b.Chains.FirstOrDefault(x => ClothPartKeys.Same(x.Part, hair));
                    if (e == null) return "no back hair entry";
                    e.Values = ClothValueSet.From(new JObject { ["chainReach"] = 0.25 });
                    return null;
                });
                h.Frames(2);
                var ch = Inst(h, br, hair);
                bool kept = BlockOf(h, br).Chains.First(x => ClothPartKeys.Same(x.Part, hair)).Values.Has("chainReach");
                Check($"the instance runs the new chain (a kernel state, {ch?.Particles ?? 0} particles) and the entry keeps chainReach", ch?.State != null && kept, "");
            });

            Group("IU2", "an undo of a chain entry re-syncs: the instance goes and its bones are at the start pose at once", () =>
            {
                HairUse(h, br, hair, false);
                h.Frames(2);
                var r = h.Ok(new { cmd = "hair.use", key = br, part = hair }, "hair.use (recorded)");
                h.Rt.ApplyNow();
                // the swing: a turn under the carry rule's 45 degrees, not recorded (the undo below takes the hair.use back)
                h.Session.Set(br, "transform.rot", new Vec3(0f, 40f, 0f), HS2Next.Scenes.ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                h.Frames(5);
                var ch = Inst(h, br, hair);
                double swung = Swing(ch);
                var chains = ch?.Chains.ToList() ?? new List<DynamicBoneChain>();
                // a diagnostic (printed): each bone's turn from its start pose before the undo and whether the port wrote it
                var pre = new List<string>();
                if (ch != null)
                    for (int k = 0; k < ch.BoneCount; k++)
                        if (ch.Bone(k) && !ch.IsRoot(k))
                            pre.Add($"{ch.Bone(k).name} {G(Deg(ch.Bone(k).localRotation, ch.Chains[ch.ChainOf(k)].RestLocalRotation(ch.LocalIndex(k))))} deg (written {ch.PortWritten(k)}, children {ch.ChildCount(k)})");
                Info("before the undo: " + string.Join("; ", pre));
                // the lead's ruling of 19:1x: «at once» = right after the undo command, before the next apply or frame; the HS2 chain's first step
                // (the side chains sag under its gravity: its ordinary motion) printed beside
                List<double> Turns() => chains.SelectMany(c => Enumerable.Range(1, c.ParticleCount - 1)
                    .Where(i => c.ParticleTransform(i) && c.Parent(i) >= 0).Select(i => Deg(c.ParticleTransform(i).localRotation, c.RestLocalRotation(i)))).ToList();
                // «at once» (spec 16.2, the lead's 19:1x): the moment the instance goes. AppCore.Call pumps frames until the reply, so the command's own
                // frame (the HS2 chain on again takes its first step there) runs before a read after it: the bones are read inside the instance's Dispose
                // (the tests-only hook ChainInstance.DisposeStepForTests: after the restore, and after the hand-back), the read after the command beside
                List<double> atDrop = null;
                var steps = new List<string>();
                ChainInstance.DisposeStepForTests = (x, step) => { var t = Turns(); steps.Add(step + " [" + string.Join(", ", t.Select(G)) + "]"); if (step == "released") atDrop = t; };
                try { h.Ok(new { cmd = "undo" }, "undo"); }
                finally { ChainInstance.DisposeStepForTests = null; }
                bool gone = Inst(h, br, hair) == null;
                var afterCommand = Turns();
                h.Frames(1);
                var afterFrame = Turns();
                var judged = atDrop ?? new List<double>();
                int bones = judged.Count, atRest = judged.Count(d => d <= 1e-4);
                double worst = judged.Count > 0 ? judged.Max() : double.NaN;
                Info($"the bones' turns from their start pose inside the drop: {(steps.Count > 0 ? string.Join("; ", steps) : "(no drop inside the undo)")}; after the command's frame (the HS2 chain's first step) [{string.Join(", ", afterCommand.Select(G))}]; after one more frame [{string.Join(", ", afterFrame.Select(G))}]");
                h.Session.Set(br, "transform.rot", new Vec3(0f, 0f, 0f), HS2Next.Scenes.ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                h.Frames(2);
                Check($"after the undo: no instance ({gone}), every chain bone at its start pose at once (at the instance's drop, after the hand-back: {atRest} of {bones} within 1e-4 deg, worst {G(worst)}; present: it swung {F(swung)} > 0.01)",
                      gone && atDrop != null && atRest == bones && bones > 0 && swung > 0.01, "");
            });
        }
        finally { h.Dispose(); }

        Group("IE8", "the stage lists of characters without chain entries hold no cloth.* stage (a sample of 20 cards; the lists' lengths printed)", () =>
        {
            var h2 = NewHost();
            try
            {
                int n = 0, bad = 0, total = 0;
                var lengths = new List<int>();
                foreach (var card in MakerCoreTest.SampleCards(20))
                {
                    var add = h2.Rt.Ops.AddCharaFromCard(card);
                    if (add == null || !add.Ok) continue;
                    h2.Rt.ApplyNow();
                    h2.Frames(1);
                    var cr = h2.Rt.FindChara(add.NewId);
                    if (cr?.Motion == null) continue;
                    n++;
                    var l = cr.Motion.Stages;
                    total += l.Count; lengths.Add(l.Count);
                    if (l.Any(s => s.Name.StartsWith("cloth.", StringComparison.Ordinal))) bad++;
                    h2.Ok(new { cmd = "delete", key = add.NewId, undo = false }, "delete");
                }
                Info("stage list lengths: " + string.Join(" ", lengths));
                Check($"no character of the sample has a cloth.* stage, the part idle (present: {n} characters, {total} stages)", n > 0 && bad == 0 && !h2.Part.Active, $"{bad} with one");
            }
            finally { h2.Dispose(); }
        });
    }
}
