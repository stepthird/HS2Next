// ClothTest: the jump rule (EJ4-EJ6), the stages (EO2, EO3), the bone port (ER7) and in frames of no time (ER7p), a chain part switched on in a swing (ER9)
// and the live collider set's bounds (EO7) on BR-Chan: a live top, her back hair under hair physics, a still drape.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Motion;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothTest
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

    /// <summary>A stage that runs a callback (a probe placed between two stages).</summary>
    sealed class ProbeStage : IMotionStage
    {
        readonly Action run;
        readonly MotionPhase phase;
        public ProbeStage(MotionPhase p, Action a) { phase = p; run = a; }
        public MotionPhase Phase => phase;
        public string Name => "test.probe";
        public bool Enabled { get; set; } = true;
        public void Step(in MotionFrame frame) => run();
        public void Reset() { }
    }

    static List<(string name, int phase)> StageList(CharaRealization r) => r.Motion.Stages.Select(s => (s.Name, (int)s.Phase)).ToList();
    static string StageText(IEnumerable<(string name, int phase)> l) => string.Join(" ", l.Select(x => x.name + "@" + x.phase));

    static bool SameBits(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
    static bool SameBits(Quaternion a, Quaternion b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;

    /// <summary>The centre of the bounds of the states' anchors; <paramref name="n"/> the anchors counted.</summary>
    static Vector3 AnchorCentre(IEnumerable<HS2Next.ClothKernel.ClothState> states, out int n)
    {
        var b = new Bounds();
        n = 0;
        foreach (var s in states)
        {
            var a = s.Anchor;
            for (int k = 0; k < a.Length; k++)
            {
                if (n++ == 0) b = new Bounds(a[k], Vector3.zero);
                else b.Encapsulate(a[k]);
            }
        }
        return b.center;
    }

    static void Headless_B_Jumps()
    {
        if (!(Want("EJ4") || Want("EJ5") || Want("EJ6") || Want("EO2") || Want("EO3") || Want("ER7") || Want("ER7p") || Want("ER9") || Want("EO7"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            string br = BrChan(h);
            Idle(h, br, 0.5f, 1f);
            var r = h.Rt.FindChara(br);
            var db = r.Motion.Get<DynamicBoneStage>();

            Group("EJ6", "stage lists: no jumps.* stage without a jump; an armed jump shows jumps.restore and jumps.reset for one frame", () =>
            {
                var plain = StageList(r);
                Info("BR-Chan without cloth: " + plain.Count + " stages: " + StageText(plain));
                Check("a character without cloth and without a jump has no jumps.* and no cloth.* stage",
                      !plain.Any(x => x.name.StartsWith("jumps.", StringComparison.Ordinal) || x.name.StartsWith("cloth.", StringComparison.Ordinal)), plain.Count + " stages");
                bool armed = PhysicsJumps.ArmNextStep(r, PhysicsJumps.Timeline);
                var during = StageList(r);
                h.Frames(1);
                var after = StageList(r);
                var j = during.Where(x => x.name.StartsWith("jumps.", StringComparison.Ordinal)).ToList();
                Check("an armed jump (the Timeline's restart) adds jumps.restore at -1 and jumps.reset at 740, and no timeline.chains* stage",
                      armed && j.Count == 2 && j[0] == ("jumps.restore", -1) && j[1] == ("jumps.reset", 740) && !during.Any(x => x.name.StartsWith("timeline.chains", StringComparison.Ordinal)), StageText(j));
                Check("after the frame's motion they are off the motion again", after.SequenceEqual(plain), StageText(after.Except(plain)));
            });

            Group("EJ5", "the restore at -1: after a jump every active chain bone equals its start pose before the pose sources", () =>
            {
                h.Frames(20);
                var chains = db.Chains.Where(c => c.Active).ToList();
                double movedDeg = 0, movedPos = 0; string legsk = "not found";
                int bones = 0, differ = 0;
                string first = "";
                var before = new ProbeStage((MotionPhase)(-2), () =>
                {
                    foreach (var c in chains)
                        for (int i = 0; i < c.ParticleCount; i++)
                        {
                            var t = c.ParticleTransform(i);
                            if (!t) continue;
                            movedDeg = Math.Max(movedDeg, Quaternion.Angle(t.localRotation, c.RestLocalRotation(i)));
                            movedPos = Math.Max(movedPos, Vector3.Distance(t.localPosition, c.RestLocalPosition(i)));
                        }
                });
                PhysicsJumps.ArmNextStep(r, "test");
                var afterProbe = new ProbeStage((MotionPhase)(-1), () =>
                {
                    foreach (var c in chains)
                        for (int i = 0; i < c.ParticleCount; i++)
                        {
                            var t = c.ParticleTransform(i);
                            if (!t) continue;
                            bones++;
                            t.GetLocalPositionAndRotation(out var lp, out var lr);
                            bool same = SameBits(lp, c.RestLocalPosition(i)) && SameBits(lr, c.RestLocalRotation(i));
                            if (t.name == "cf_J_Legsk_05_01") legsk = same ? "at its start pose" : "differs";
                            if (!same) { differ++; if (first.Length == 0) first = t.name; }
                        }
                });
                r.Motion.Add(before);
                r.Motion.Add(afterProbe);
                h.Frames(1);
                r.Motion.Remove(before);
                r.Motion.Remove(afterProbe);
                Check($"every bone of the {chains.Count} active chains is at its start pose after the restore (cf_J_Legsk_05_01 {legsk}; present: before it the chains had moved them by {F(movedDeg, 3)} degrees, {F(movedPos, 4)} units)",
                      bones > 0 && differ == 0 && legsk == "at its start pose" && (movedDeg > 0.01 || movedPos > 0.01), $"{bones} bones, {differ} differ{(differ > 0 ? " (first " + first + ")" : "")}");
            });

            // the foundation on her: a live top, her back hair under hair physics, a still drape on another clothes part
            var top = Use(h, br, "clothes:top", ClothPartEntry.ModeLive, TopRenderer);
            var hairPart = ClothPartKeys.Canonical("hair:back");
            var hairChains = h.Part.Worn(br).FirstOrDefault(p => p.Part == hairPart)?.Chains ?? 0;
            var hairDb = db.Chains.Where(c => c.Category == DynamicBoneCategory.Hair && c.Kind == 0).ToList();
            h.Frames(20);   // the hair moves under the idle (the last frame may have been a jump's reset, which leaves it at its start pose)
            // the back hair as DynamicBone's last write left it (no frame runs between this and the switch below)
            double swungDeg = 0;
            foreach (var c in hairDb)
                for (int i = 1; i < c.ParticleCount; i++)
                {
                    var t = c.ParticleTransform(i);
                    if (t) swungDeg = Math.Max(swungDeg, Quaternion.Angle(t.localRotation, c.RestLocalRotation(i)));
                }
            UseChains(h, br, hairPart);
            var hairCi = h.Part.CharaState(br)?.Chains.FirstOrDefault(c => ClothPartKeys.Same(c.Part, hairPart));
            float3[] ref1 = hairCi?.Sim != null ? hairCi.Sim.Graph.Reference.ToArray() : null;

            Group("ER9", "a chain part switched on while the hair swings takes its rests from the start pose (= a rebuild)", () =>
            {
                var entry = BlockOf(h, br).AppliedChains().FirstOrDefault(c => ClothPartKeys.Same(c.Part, hairPart));
                if (hairCi == null || ref1 == null || entry == null) { Check("the back hair's chain instance and its entry", false, $"instance {hairCi != null}, particles {ref1 != null}, entry {entry != null}"); return; }
                // a rebuild of the same instance: from the bones as they stand now, still the frame of the switch (no frame pumped since)
                hairCi.ApplyValues(entry, true);
                var ref2 = hairCi.Sim?.Graph.Reference;
                double worst = double.PositiveInfinity;
                if (ref2 != null && ref2.Value.Length == ref1.Length)
                {
                    worst = 0;
                    for (int i = 0; i < ref1.Length; i++) worst = Math.Max(worst, math.distance(ref1[i], ref2.Value[i]));
                }
                Check($"the particles' rests (Graph.Reference) of the switch equal a rebuild's within 1e-6 (present: the hair had swung {F(swungDeg, 3)} > 0.01 degrees)",
                      worst <= 1e-6 && swungDeg > 0.01, $"{ref1.Length} particles, worst {G(worst)}");
            });
            var other = h.Part.Worn(br).FirstOrDefault(p => p.Part.StartsWith("clothes:", StringComparison.Ordinal) && !ClothPartKeys.Same(p.Part, "clothes:top") && p.Renderers.Any(x => x.Readable));
            ClothGarmentKey? still = other != null ? Use(h, br, other.Part, ClothPartEntry.ModeStill) : null;
            if (still != null) SettleNow(h, br, new[] { still.Value }, 20, ExecuteOptions.NotRecorded);
            Info($"a live top {top}, the back hair's chains under hair physics ({hairChains}), a still drape on {still?.ToString() ?? "no other clothes part"}");
            var c0 = h.Part.CharaState(br);

            Group("EO2", "with an instance: cloth.restore at -97 and cloth.step at 810, in that order against 800 and 900", () =>
            {
                var l = StageList(r);
                int iR = l.FindIndex(x => x.name == ClothRestoreStage.StageName), iS = l.FindIndex(x => x.name == ClothStepStage.StageName);
                int iDb = l.FindIndex(x => x.phase == 800);
                int iFinal = l.FindIndex(x => x.phase >= 900);
                Info(StageText(l));
                Check("cloth.restore at -97 before the pose sources, cloth.step at 810 after the dynamic bones and before 900",
                      iR >= 0 && iS > iR && l[iR].phase == -97 && l[iS].phase == 810 && iDb >= 0 && iS > iDb && (iFinal < 0 || iS < iFinal) && !l.Take(iR).Any(x => x.phase >= 0),
                      $"restore {iR}, step {iS}, dynbone {iDb}, first >= 900 {iFinal}");
            });

            Group("EO3", "the opted-in parts' chains are off while they are cloth or under hair physics, on again after; the renderers sharing their bones", () =>
            {
                var topDb = h.Part.CharaState(br) != null ? db.Chains.Where(c => c.Category == DynamicBoneCategory.Clothes && c.Kind == 0).ToList() : new List<DynamicBoneChain>();
                bool off = hairDb.Count > 0 && hairDb.All(c => !c.Active && c.Foundation) && topDb.All(c => !c.Active && c.Foundation);
                int atRest = 0, bones = 0;
                foreach (var c in hairDb)
                    for (int i = 0; i < c.ParticleCount; i++)
                    {
                        var t = c.ParticleTransform(i);
                        if (!t || i == 0) continue;
                        bones++;
                        if (SameBits(t.localPosition, c.RestLocalPosition(i))) atRest++;
                    }
                Info("renderers weighted to the bones of the chains the cloth parts switched off: " + string.Join(", ", h.Part.SharedChainBones(br)));
                Check($"the back hair's {hairDb.Count} chains and the top's {topDb.Count} are off and the foundation's (present: chains {hairDb.Count + topDb.Count} > 0)", off && hairDb.Count + topDb.Count > 0,
                      string.Join(", ", hairDb.Concat(topDb).Select(c => c.RootName + (c.Active ? " on" : " off"))));
                Check("the chain bones' positions are their start pose's", atRest == bones && bones > 0, $"{atRest} of {bones}");
            });

            Group("ER7", "bone port: a chain bone points along its particle segment; positions are not written, a root only under HS2's rule", () =>
            {
                var ch = c0?.Chains.FirstOrDefault();
                if (ch == null) { Check("a chain instance", false); return; }
                var rootRot = Enumerable.Range(0, ch.BoneCount).Where(ch.IsRoot).Where(k => ch.Bone(k)).ToDictionary(k => k, k => ch.Bone(k).localRotation);
                var pos = Enumerable.Range(0, ch.BoneCount).Where(k => ch.Bone(k)).ToDictionary(k => k, k => ch.Bone(k).localPosition);
                // swing: the body turns while the hair hangs (7.4: 40 degrees, under the carry rule's 45; a 60-degree turn is carried and does not
                // swing; the lead's ruling of 2026-11-17 16:5x, spec 19.8)
                Place(h, br, new Vector3(0f, 0f, 0f), new Vector3(0f, 40f, 0f));
                // the lead's ruling of 2026-11-17 19:2x: the port check and its presence over the same window, frames 1-20 after the turn (the presence
                // is the largest swing in the window, its frame printed; the 20th frame's swing printed beside, the old reading)
                double worst = 0, worstAim = 0, swing = 0, swing20 = 0;
                int written = 0, rootsMoved = 0, posMoved = 0, swingFrame = 0;
                for (int f = 1; f <= 20; f++)
                {
                    h.Frames(1);
                    int wf = 0;
                    for (int k = 0; k < ch.BoneCount; k++)
                    {
                        if (!ch.Segment(k, out var bone, out var seg, out bool wr)) continue;
                        if (!wr) continue;
                        wf++;
                        worst = Math.Max(worst, (bone.normalized - seg.normalized).magnitude);
                        worstAim = Math.Max(worstAim, AimError(ch, k, bone));
                    }
                    written = Math.Max(written, wf);
                    var x = ch.Sim.State.X; var a = ch.Sim.State.Anchor;
                    double sf = 0;
                    for (int i = 0; i < x.Length; i++) sf = Math.Max(sf, math.distance(x[i], a[i]));
                    if (sf > swing) { swing = sf; swingFrame = f; }
                    if (f == 20) swing20 = sf;
                }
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
                Info($"ER7: the largest swing over frames 1-20 {F(swing)} at frame {swingFrame}; the 20th frame's {F(swing20)} (7.1's reading)");
                Info($"ER7: the old clause (a written bone along its particle segment within 1e-4), superseded by K10's re-aim: worst {G(worst)}");
                Check($"every written bone points from its drawn position at its particle within 1e-4 over frames 1-20 (K10's re-aim; present: the chain swings {F(swing)} > 0.05 from its animated place in them)",
                      written > 0 && worstAim <= 1e-4 && swing > 0.05, $"{written} bones written, worst {G(worstAim)}");
                Check("positions are never written; a root is written only under HS2's rule (one child particle, at most one child transform)", rootsMoved == 0 && posMoved == 0, $"roots turned outside the rule {rootsMoved} of {rootRot.Count - rootsRule}; under the rule {rootsRuleTurned} of {rootsRule} turned (printed); positions moved {posMoved} of {pos.Count}");
            });

            Group("ER7p", "bone port in frames of no time: a paused scene and a paused character hold the chain bones; Hair FK while paused only switches a chain off", () =>
            {
                var ch = c0?.Chains.FirstOrDefault();
                if (ch == null) { Check("a chain instance", false); return; }
                // the worst written bone's direction against the direction from its drawn position at its particle (K10's re-aim); the old clause's
                // (along its particle segment) as 'old'
                double Worst(out int written, out double old)
                {
                    double worst = 0;
                    old = 0;
                    written = 0;
                    for (int k = 0; k < ch.BoneCount; k++)
                    {
                        if (!ch.Segment(k, out var bone, out var seg, out bool wr) || !wr) continue;
                        written++;
                        old = Math.Max(old, (bone.normalized - seg.normalized).magnitude);
                        worst = Math.Max(worst, AimError(ch, k, bone));
                    }
                    return worst;
                }
                // swing: the body turned to 40 degrees and back while the hair hangs (7.4: under the carry rule's 45 degrees, as ER7)
                Place(h, br, Vector3.zero, new Vector3(0f, 40f, 0f));   // where ER7 leaves her (a no-op after ER7)
                h.Frames(5);
                Place(h, br, Vector3.zero, Vector3.zero);
                h.Frames(5);
                // the presence over the window judged (the lead's ruling of 19:2x): the paused frames hold this pose, so its swing is the window's
                double swing = 0;
                var x = ch.Sim.State.X; var a = ch.Sim.State.Anchor;
                for (int i = 0; i < x.Length; i++) swing = Math.Max(swing, math.distance(x[i], a[i]));
                try
                {
                    h.Ok(new { cmd = "scene.pause", paused = true }, "the global pause");
                    h.Frames(3);
                    double wScene = Worst(out int nScene, out double oScene);
                    Info($"ER7p: the old clause (along the particle segments within 1e-4), superseded by K10's re-aim: paused scene worst {G(oScene)}");
                    Check($"a paused scene holds the chain bones pointing from their drawn positions at their particles within 1e-4 (K10's re-aim; present: the chain swings {F(swing)} > 0.05)",
                          nScene > 0 && wScene <= 1e-4 && swing > 0.05, $"{nScene} bones written, worst {G(wScene)}");
                    h.Ok(new { cmd = "scene.pause", paused = false }, "resume");
                    h.Frames(1);
                    h.Ok(new { cmd = "chara.motion", key = br, paused = true }, "her motion paused");
                    h.Frames(3);
                    double wChara = Worst(out int nChara, out double oChara);
                    Info($"ER7p: the old clause (along the particle segments within 1e-4), superseded by K10's re-aim: paused character worst {G(oChara)}");
                    Check("a paused character holds the chain bones pointing from their drawn positions at their particles within 1e-4 (K10's re-aim)", nChara > 0 && wChara <= 1e-4, $"{nChara} bones written, worst {G(wChara)}");
                    h.Ok(new { cmd = "chara.motion", key = br, paused = false }, "her motion runs");
                    // the FK switch while paused: off at once, on again only in a running frame
                    h.Ok(new { cmd = "scene.pause", paused = true }, "the global pause");
                    db.SetHairFk(true);
                    h.Frames(1);
                    bool offNow = !ch.Active;
                    db.SetHairFk(false);
                    h.Frames(2);
                    bool stillOff = !ch.Active;
                    h.Ok(new { cmd = "scene.pause", paused = false }, "resume");
                    h.Frames(1);
                    bool onAgain = ch.Active;
                    Check("Hair FK turned on while paused turns the chain off at once", offNow);
                    Check("Hair FK turned off again while paused: the chain waits for a running frame", stillOff);
                    Check("... and the chain runs again in the first running frame", onAgain);
                }
                finally
                {
                    db.SetHairFk(false);
                    h.Call(new { cmd = "chara.motion", key = br, paused = false });
                    h.Call(new { cmd = "scene.pause", paused = false });
                }
            });

            Group("EJ4", "a jump resets the live cloth and the chains to their anchors with no velocity; a still drape stays", () =>
            {
                h.Frames(10);
                var hips = r.Context.BodyBones["cf_J_Hips"];
                var p0 = hips.position;
                var stillInst = still != null ? Inst(h, br, still.Value) : null;
                ulong stillHash = stillInst != null ? MeshHash(stillInst.Copy) : 0;
                Place(h, br, new Vector3(2f, 0f, 0f), new Vector3(0f, 60f, 0f));
                float jump = Vector3.Distance(hips.position, p0);
                PhysicsJumps.ResetNow(r, "test", includeInactiveChains: false);
                double worstX = 0, worstV = 0;
                int n = 0;
                foreach (var i in c0.Instances.Where(i => i.IsLive && i.Sim != null))
                {
                    var s = i.Sim.State;
                    for (int k = 0; k < s.Count; k++)
                    {
                        float3 want = (s.Flags[k] & HS2Next.ClothKernel.ClothFlags.Pinned) != 0 ? s.Anchor[k] : s.AnchorOut[k];
                        worstX = Math.Max(worstX, math.distance(s.X[k], want)); worstV = Math.Max(worstV, math.length(s.V[k])); n++;
                    }
                }
                foreach (var ch in c0.Chains.Where(c => c.Sim != null))
                {
                    var s = ch.Sim.State;
                    for (int k = 0; k < s.Count; k++)
                    {
                        float3 want = (s.Flags[k] & HS2Next.ClothKernel.ClothFlags.Pinned) != 0 ? s.Anchor[k] : s.AnchorOut[k];
                        worstX = Math.Max(worstX, math.distance(s.X[k], want)); worstV = Math.Max(worstV, math.length(s.V[k])); n++;
                    }
                }
                Check($"every live particle at a' within 1e-6 with v = 0 in the frame of the jump (present: the bones jumped {F(jump, 3)} >= 1 unit)", n > 0 && worstX <= 1e-6 && worstV == 0 && jump >= 1f,
                      $"{n} particles, worst |x - a'| {G(worstX)}, worst |v| {G(worstV)}");
                if (stillInst != null) Check("the still drape is unchanged", MeshHash(stillInst.Copy) == stillHash);
            });

            // the last group: it takes the top and the still drape off
            Group("EO7", "the live collider set's bounds: what the live solve steps (a still drape left behind and a chains-only character)", () =>
            {
                // (a) the character moved away from her still drape
                Place(h, br, new Vector3(8f, 0f, 0f), new Vector3(0f, 60f, 0f));
                h.Frames(3);
                var liveStates = c0.Chains.Where(c => c.Sim != null && (c.Active || c.Wanted(db))).Select(c => c.Sim.State)
                    .Concat(c0.Instances.Where(i => i.IsLive && !i.Sleeping && i.Sim != null && !i.Suspended).Select(i => i.Sim.State));
                var liveCentre = AnchorCentre(liveStates, out int nLive);
                float liveOff = Vector3.Distance(c0.LiveFloor.Centre, liveCentre);
                var stillInst = still != null ? Inst(h, br, still.Value) : null;
                if (stillInst?.Sim == null)
                {
                    Info("no still drape on her: the still drape's distance is not measured");
                    Check($"the floor patch's centre follows the live top and chains within {ClothFloor.Refresh}", nLive > 0 && liveOff <= ClothFloor.Refresh,
                          $"{nLive} anchors, patch centre {c0.LiveFloor.Centre}, live centre {liveCentre}, off {F(liveOff, 3)}");
                }
                else
                {
                    var stillCentre = AnchorCentre(new[] { stillInst.Sim.State }, out int _);
                    float stillDistance = Vector3.Distance(stillCentre, liveCentre);
                    Check($"the floor patch's centre follows the live top and chains within {ClothFloor.Refresh} (present: the still drape's anchors stand {F(stillDistance, 2)} > 4 units away)",
                          nLive > 0 && liveOff <= ClothFloor.Refresh && stillDistance > 4f, $"{nLive} anchors, patch centre {c0.LiveFloor.Centre}, live centre {liveCentre}, off {F(liveOff, 3)}");
                }
                // (b) chains only, away from the world origin
                Unuse(h, br, "clothes:top");
                if (still != null && other != null) Unuse(h, br, other.Part);
                Place(h, br, new Vector3(-6f, 0f, 4f));
                h.Frames(3);
                var chainCentre = AnchorCentre(c0.Chains.Where(c => c.Sim != null && (c.Active || c.Wanted(db))).Select(c => c.Sim.State), out int nChain);
                int instLeft = c0.Instances.Count;
                float chainOff = Vector3.Distance(c0.LiveFloor.Centre, chainCentre);
                Check($"chains only: the floor patch's centre at the chains' anchors within {ClothFloor.Refresh} (not the world origin)",
                      nChain > 0 && instLeft == 0 && chainOff <= ClothFloor.Refresh, $"{nChain} anchors, {instLeft} cloth instances left, patch centre {c0.LiveFloor.Centre}, chains' centre {chainCentre}, off {F(chainOff, 3)}");
            });
        }
        finally { h.Dispose(); }
    }
}
