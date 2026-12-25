// UndressTest: grabs and the follow (Phase 7.3 stage 3, seam 4c, 17.2), each in two variants (the lead's rule of 05:47): the
// fixture's plain use at the origin, and the panel's way («Make cloth», her root at (0, 10, 0)). BR-Chan with physics and look off (the repeatability scenes),
// standing still at Idle_00 unless a check plays something.
//   OG1   the tool's grab path through StudioOps (a «Grab» press, a drag to her right hand, the release naming the hand by ClothPart.GrabTargetOf): one entry
//         «Grab», the entry's target the bone form of cf_J_Hand_R, the grabbed centre within 0.1 of the hand's skin after the relax (present: it started > 0.15)
//   OG2   then Chair_A: an automatic follow's stages begin within 1.0 s of real time after the pose change; it commits by itself one entry «Grab follows» (its
//         time printed, a guard of 10 s; the lead's 09:19 (4)), the centre within 0.15 of the hand's skin; an undo, a redo and a load start no follow (present:
//         the hand moved >= 3)
//   OG3   a grab to an item, the item moved 1 unit: the follow brings the centre within 0.05 of its target (present: the item moved 1)
//   OG4   a grab to a point, cloth.grab.move to another with fixed steps: reach <= 0.02; the same command again from the same state gives the same drape
//   OG5   a ragdoll's hand: a grab to cf_J_Hand_R, ragdoll.build, a push, scene.step 120, the scene paused: the follow brings the centre within 0.15 of the hand
//         (present: the hand moved >= 0.5)
//   OG6   a playing character: cloth.follow answers busy with cloth.followPlays (the follow's text) after the wait of R11; no session, no entry
//   OG7   the target deleted: the grab inert (cloth.grabs target missing, no follow); the undo of the delete revives it (no follow)
//   OG8   a Timeline with timed cloth.grab, cloth.grab.move (fixed steps) and cloth.release: the history unchanged, the drape equal to the same commands' run
//   OG9   a never-resting target (HERO107's right hand while his Idle_00 plays): the follow runs >= 30 frames and never commits; edits busy naming the target;
//         cloth.cancel restores the shape (cloth.followSuspended) and no follow starts while his hand moves; it starts once his hand has stood still
//   OG10  resettleAuto on, her pose moved with a grab on her own hand: one re-settle, no follow, no «Grab follows» entry; nothing follows after it
//   OG11  (the lead's 09:19 (5)) an item moved with a frame pumped (an automatic follow has begun), then cloth.follow with fixed steps takes it over: ok, one
//         entry, the drape equal to the same command's after a move without a frame (present: the follow's session existed; the drape differs from before)
//   OG12  a resting target: an item moved once (frames pumped), the automatic follow begun, cloth.cancel: the shape back and no follow starts over 2 s while
//         the item rests; the item moved again: the follow starts and commits (present: the follow had begun)
//   OG13  an automatic follow of the top running (its item moved): ClothPart.Follow of an unknown grab answers not_found and the follow runs on and commits;
//         ClothPart.Follow of a grab on the bottom ends ok and the top's follow then starts again and commits after it (present: the follow had begun)
//   OG14  cloth.follow (ClothPart.Follow, key null) over the top grabbed to a deleted item (inert) and the bottom grabbed to an item that moved: ok, the bottom
//         followed, the top unchanged, one entry «Grab follows»; with only the inert top: not_found (present: the top's grab reads target missing)
//   OI8   no grab: the watch samples nothing (present: with a grab, a point a frame)
//   OR1G  cloth.grab.move and cloth.follow repeated from one state, budgets 8 ms (three times), 2 ms and unlimited: one drape each (present: it differs from before)
//   OR4G  a Timeline with fixed-step cloth.grab.move played twice from a load: the same drape (the lead's 09:51: after each load physics and look off, nothing
//         busy, the field ready, she does not play; the whole duration played; present: the drape differs from the loaded one)
//   OW2H, OW7H  the numbers OW2 and OW7 need (headless, printed): the watch's cost a frame with a standing target and with none; an IK drag of her right hand by
//         1 unit and the follow's commit after its end
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    const string FollowLabel = "Grab follows", GrabLabel = "Grab";

    /// <summary>A scene for the grab checks: BR-Chan (physics and look off) still at Idle_00, her top made cloth by the variant, the field ready.</summary>
    static bool GrabScene(bool panel, out Host h, out string br, out ClothGarmentKey key, string part = "clothes:top", string renderer = TopRenderer)
    {
        h = NewHost();
        try
        {
            br = BrChan(h, physics: false);
            Idle(h, br);
            key = default;
            var k = panel ? PanelCloth(h, br, part, renderer) : Use(h, br, part, ClothPartEntry.ModeStill, renderer);
            if (k == null) return false;
            key = k.Value;
            if (BakeField(h, br) == null) return false;
            h.Rt.ApplyNow();
            h.Frames(2);
            Info($"variant: {VariantText(panel)}");
            return true;
        }
        catch
        {
            // the caller never gets the host when the setup throws: dispose it here
            h.Dispose();
            h = null;
            throw;
        }
    }

    /// <summary>(OG13, OG14) GrabScene with her bottom made still cloth too (the variant's way), the field baked again; the bottom's key in <paramref name="bottom"/>.</summary>
    static bool GrabSceneTwo(bool panel, out Host h, out string br, out ClothGarmentKey top, out ClothGarmentKey bottom)
    {
        bottom = default;
        if (!GrabScene(panel, out h, out br, out top)) return false;
        try
        {
            var k = panel ? PanelCloth(h, br, "clothes:bottom", BottomRenderer, false) : Use(h, br, "clothes:bottom", ClothPartEntry.ModeStill, BottomRenderer);
            if (k == null) return false;
            bottom = k.Value;
            if (BakeField(h, br) == null) return false;
            h.Rt.ApplyNow();
            h.Frames(2);
            return true;
        }
        catch
        {
            // the caller never gets the host when the setup throws: dispose it here
            h.Dispose();
            h = null;
            throw;
        }
    }

    /// <summary>An automatic follow of the character runs now.</summary>
    static bool AutoFollows(Host h, string br)
    {
        var s = h.Part.SessionOf(br);
        return s != null && s.Mode == DrapeModes.Follow && s.Automatic;
    }

    /// <summary>A grab's row by its garment and id (two garments may both have a g1).</summary>
    static DrapeGrabRow GrabRowOf(Host h, string k, ClothGarmentKey key, string grab) => h.Part.Grabs(k)?.FirstOrDefault(r => r.Grab == grab && r.Key.Equals(key));

    static string Vt(bool panel) => panel ? " [" + VariantText(panel) + "]" : "";

    /// <summary>The point of the body's skin nearest a bone (the field's zero level from the bone's position; the field of the pose now).</summary>
    static Vector3 SkinNear(Host h, string br, string bone, out Vector3 bonePos)
    {
        var t = AdvancedPoseResolver.Resolve(h.Rt.FindChara(br), bone);
        bonePos = t ? t.position : Vector3.zero;
        var f = h.Part.CharaState(br)?.Field;
        Vector3 p = bonePos;
        for (int i = 0; i < 12 && f != null; i++)
        {
            if (!f.Sample(p, out float d, out float3 g) || Mathf.Abs(d) < 1e-3f) break;
            float gl = math.length(g);
            if (gl < 1e-9f) break;
            p -= (Vector3)(g / gl) * d;
        }
        return p;
    }

    static Vector3 BonePos(Host h, string k, string bone)
    {
        var t = AdvancedPoseResolver.Resolve(h.Rt.FindChara(k), bone);
        return t ? t.position : new Vector3(float.NaN, float.NaN, float.NaN);
    }

    /// <summary>The free particle in a drawn triangle (not a stray) nearest to <paramref name="p"/>; -1 when none.</summary>
    static int NearestKeptFree(ClothInstance inst, Vector3[] x, Vector3 p, float atLeast = 0f)
    {
        var st = inst.Sim.State;
        int best = -1;
        float bd = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++)
        {
            if ((st.Flags[i] & (ClothFlags.Stray | ClothFlags.Frozen)) != 0 || st.InvMass[i] <= 0f) continue;
            float d = Vector3.Distance(x[i], p);
            if (d >= atLeast && d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// <summary>The free kept particle farthest along her front (+z) at the height of the middle of the garment (the top's front).</summary>
    static int FrontParticle(ClothInstance inst, Vector3[] x)
    {
        var st = inst.Sim.State;
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
        for (int i = 0; i < x.Length; i++) { lo = Math.Min(lo, x[i].y); hi = Math.Max(hi, x[i].y); }
        float y0 = lo + 0.3f * (hi - lo), y1 = lo + 0.6f * (hi - lo);
        int best = -1;
        float bz = float.NegativeInfinity;
        for (int i = 0; i < x.Length; i++)
        {
            if ((st.Flags[i] & (ClothFlags.Stray | ClothFlags.Frozen)) != 0 || st.InvMass[i] <= 0f || x[i].y < y0 || x[i].y > y1) continue;
            if (x[i].z > bz) { bz = x[i].z; best = i; }
        }
        return best;
    }

    static int Added(Host h, int before, string label) => h.Session.Commands.UndoList.Take(Math.Max(0, h.Session.Commands.UndoList.Count - before)).Count(x => x.Label == label);
    static string TopLabel(Host h) => h.Session.Commands.UndoList.Count > 0 ? h.Session.Commands.UndoList[0].Label : "-";
    static int Entries(Host h) => h.Session.Commands.UndoList.Count;
    static string DrapeName(Host h, string k, ClothGarmentKey key) => BlockOf(h, k).Find(key)?.Drape ?? "-";
    static int Begun(Host h, string k) => h.Part.CharaState(k)?.FollowsBegun ?? -1;
    static DrapeGrabRow GrabRow(Host h, string k, string grab) => h.Part.Grabs(k)?.FirstOrDefault(r => r.Grab == grab);
    static object Arr(Vector3 v) => new[] { v.x, v.y, v.z };

    /// <summary>A run of an op that started a session, waited by real time; its error or null.</summary>
    static DrapeRun Wait(Host h, OpResult r, string what, double cap = 180)
    {
        if (!r.Ok) { Info(what + ": refused " + r.Code + ": " + r.Message); return new DrapeRun { Done = true, ErrorCode = r.Code, Error = r.Message }; }
        var run = r.Value as DrapeRun;
        if (run == null) return new DrapeRun { Done = true, ErrorCode = "internal", Error = "no run" };
        h.Until(() => run.Done, cap);
        h.Rt.ApplyNow();
        h.Frames(2);
        return run;
    }

    /// <summary>A run waited by real time (a frame, then 1 ms; 180 s), then applied.</summary>
    static DrapeRun WaitRun(Host h, DrapeRun run)
    {
        if (run == null) return new DrapeRun { Done = true, ErrorCode = "internal", Error = "no run" };
        h.Until(() => run.Done, 180);
        h.Rt.ApplyNow();
        h.Frames(2);
        return run;
    }

    /// <summary>Frames by real time for <paramref name="seconds"/> (a frame, then 1 ms), or until <paramref name="stop"/>; the frames pumped.</summary>
    static int For(Host h, double seconds, Func<bool> stop = null) => h.Until(() => stop != null && stop(), seconds);

    static string GrabOf(JObject r) => (string)r?["grab"];

    /// <summary>(OG7's Present) The entry's grabs the solve takes: a one-step scripted drag far from them (no entry, its drape kept), counted at its first step.</summary>
    static int SolveGrabs(Host h, string br, ClothGarmentKey key, Vector3 at)
    {
        int n = -1;
        ClothPart.SessionStepProbe = (node, inst, steps) =>
        {
            if (node != br || steps != 1) return;
            var ids = inst.Sim.Grabs.Id;
            n = 0;
            for (int i = 0; i < ids.Length; i++) if (ids[i] < 0x7000) n++;
        };
        try
        {
            var run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Drag, At = at, Points = new List<Vector3> { at }, StepsPer = 1, Relax = false, Radius = 0.05f, Strength = 0.8f }, ExecuteOptions.NotRecorded);
            h.Until(() => run.Done, 60);
            h.Rt.ApplyNow();
            h.Frames(2);
        }
        finally { ClothPart.SessionStepProbe = null; }
        return n;
    }
    static double Clock() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    /// <summary>The last grab-mode session's phases (the lead's 08:35 (3)): stages, hold steps, the centre's distance every 8 hold steps, the times.</summary>
    static void Trace(Host h, string k, string tag) => Info(tag + " trace: " + (h.Part.CharaState(k)?.LastGrabTrace?.ToString() ?? "none"));

    /// <summary>The tool's grab path through StudioOps: a «Grab» press on her top's particle nearest her right hand's skin, a drag there in 12 moves, the release
    /// naming what lies at the skin point (ClothPart.GrabTargetOf), waited by real time.</summary>
    sealed class ToolGrab
    {
        public DrapeRun Run;
        public DrapeGrabTarget Target;
        public bool Held, Pressed;
        public string PressError;
        public Vector3 Skin, Hand;
        public int Particle;
        public float Start;
    }

    static ToolGrab ToolGrabToHand(Host h, string br, ClothGarmentKey key)
    {
        var o = new ToolGrab();
        var inst = Inst(h, br, key);
        o.Skin = SkinNear(h, br, ClothPart.HandR, out o.Hand);
        var x0 = Here(h, br, key);
        // the press on a particle at least 0.3 from the skin point (the nearest such), so the grab carries it there (OG1's present: start > 0.15)
        o.Particle = NearestKeptFree(inst, x0, o.Skin, 0.3f);
        o.Start = Vector3.Distance(x0[o.Particle], o.Skin);
        var res = h.Ops.UndressPress(br, key, new DrapeBegin { Mode = DrapeModes.Grab, At = x0[o.Particle], Radius = 0.2f, Strength = 0.8f, NearField = true }, ExecuteOptions.From(CommandSource.User));
        o.Pressed = res.Ok;
        if (!res.Ok) { o.PressError = res.Code + " " + res.Message; return o; }
        o.Run = (DrapeRun)res.Value;
        for (int k = 1; k <= 12; k++)
        {
            var target = Vector3.Lerp(x0[o.Particle], o.Skin, k / 12f);
            h.Until(() => h.Part.SessionMove(br, target) || o.Run.Done, 30);
            h.Frames(2);
        }
        o.Target = h.Part.GrabTargetOf(inst.Smr, -1, o.Skin, o.Skin);
        o.Held = h.Ops.UndressReleaseGrab(br, o.Target?.To, true);
        h.Until(() => o.Run.Done, 60);
        h.Rt.ApplyNow();
        h.Frames(2);
        return o;
    }

    static void Headless_G_Grab()
    {
        foreach (bool panel in Variants)
        {
            // ------------------------------------------------------------ OG1 and OG2 (one scene: the grab, then the pose)
            Host h = null;
            string brG = null;
            ClothGarmentKey keyG = default;
            try
            {
                Group("OG1", "the tool's grab path to cf_J_Hand_R through StudioOps: one entry «Grab», the bone form, the centre within 0.1 of the hand's skin after the relax", () =>
                {
                    if (!GrabScene(panel, out h, out string br, out var key)) return;
                    brG = br;
                    keyG = key;
                    int e0 = Entries(h);
                    var tg = ToolGrabToHand(h, br, key);
                    if (!Check("OG1" + Vt(panel) + ": the «Grab» press begins", tg.Pressed, tg.PressError)) return;
                    var run = tg.Run;
                    var t = tg.Target;
                    bool held = tg.Held;
                    var skin = tg.Skin;
                    var hand = tg.Hand;
                    int p0 = tg.Particle;
                    float start = tg.Start;
                    var r = run.Session;
                    var e = BlockOf(h, br).Find(key);
                    var g = e?.Grabs.FirstOrDefault(x => x.Id == r?.Grab);
                    var row = r?.Grab != null ? GrabRow(h, br, r.Grab) : null;
                    var x1 = Here(h, br, key);
                    int pc = g != null ? Inst(h, br, key).Sim.Graph.RenderToParticle[g.Vertex] : -1;
                    float dSkin = float.NaN;
                    string part = "-";
                    if (pc >= 0) { h.Part.CharaState(br).Field.Sample(x1[pc], out dSkin, out _); h.Part.CharaState(br).NearestPartName(x1[pc], out part); }
                    Info($"OG1{Vt(panel)}: the hand bone {V(hand)}, its skin point {V(skin)}, the target {t?.Kind} {t?.Bone} at {(t?.At.HasValue == true ? V(t.At.Value) : "-")}; particle {p0} at {F(start, 3)} from the skin; " +
                         $"steps {r?.Steps} + catch-up {r?.CatchUpSteps} + relax {r?.RelaxSteps}, reach at the commit {F(r?.Reach ?? -1, 4)}; the centre {pc} now {F(row?.Reach ?? -1, 4)} from the target, the field there {F(dSkin, 4)} (nearest part {part})");
                    Trace(h, br, "OG1" + Vt(panel));
                    Check($"OG1{Vt(panel)}: one entry «Grab», the entry's target {{key, bone cf_J_Hand_R}}, the centre within 0.1 of the hand's skin after the relax (present: it started {F(start, 3)} > 0.15)",
                          held && run.ErrorCode == null && r != null && r.Committed && Entries(h) == e0 + 1 && TopLabel(h) == GrabLabel && t?.Kind == "handR" && g != null && g.To.Key == br && g.To.Bone == ClothPart.HandR
                          && row?.Reach <= 0.1f && start > 0.15f,
                          $"held {held}, run {run.ErrorCode ?? "ok"} {run.Error}, committed {r?.Committed}, entries {e0} -> {Entries(h)} top «{TopLabel(h)}», kind {t?.Kind}, grab {g?.Id} to {g?.To?.Key == br}/{g?.To?.Bone}, reach {F(row?.Reach ?? -1, 4)}");
                });
                Group("OG2", "Chair_A (still): an automatic follow's stages begin within 1.0 s of real time and it commits «Grab follows» by itself (the lead's 09:19 (4)), the centre within 0.15 of the hand's skin; an undo, a redo and a load start no follow", () =>
                {
                    if (h == null || brG == null)
                    {
                        // OG1 not selected: its grab made here without its checks
                        h?.Dispose();
                        if (!GrabScene(panel, out h, out brG, out keyG)) return;
                        var tg = ToolGrabToHand(h, brG, keyG);
                        if (!Check("OG2" + Vt(panel) + ": the grab of OG1 made", tg.Run?.ErrorCode == null && tg.Run?.Session?.Committed == true, tg.PressError ?? tg.Run?.Error)) return;
                    }
                    string br = brG;
                    var cs = h.Part.CharaState(br);
                    var gi = cs?.Instances.FirstOrDefault(i => i.GrabCount > 0);
                    if (gi == null) { Check("OG2" + Vt(panel) + ": the grab of OG1 made", false, "OG1's grab was not made (its checks failed)"); return; }
                    var key = gi.Key;
                    string gid = BlockOf(h, br).Find(key).Grabs.Last().Id;
                    var hand0 = BonePos(h, br, ClothPart.HandR);
                    int b0 = Begun(h, br), e0 = Entries(h);
                    h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 1, no = 11, time = 0f, speed = 0f }, "Chair_A");
                    // the pose change ends when the command returns (speed 0: the pose is set at once); the lead's 08:35 (4): the follow's stages begin within 1.0 s
                    // of real time after it (0.5 s of stillness + the field's bake) and it commits within 4.0 s (OW7's bar)
                    double t0 = Clock();
                    int frames = h.Until(() => Entries(h) > e0 && TopLabel(h) == FollowLabel && h.Part.Busy(br) == ClothBusy.None, 10);
                    double secs = Clock() - t0;
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var hand1 = BonePos(h, br, ClothPart.HandR);
                    var row = GrabRow(h, br, gid);
                    var tr = cs.LastGrabTrace;
                    double begun = tr != null ? tr.Begun - t0 : double.NaN, started = tr != null ? tr.Started - t0 : double.NaN, ended = tr != null ? tr.Ended - t0 : double.NaN;
                    Info($"OG2{Vt(panel)}: the hand moved {F(Vector3.Distance(hand0, hand1), 3)}; after the pose change: the follow requested (stillness) {F(begun, 3)} s, its stages began (the bake) {F(started, 3)} s, " +
                         $"its last hold {F(tr != null ? tr.HoldBegan - t0 : double.NaN, 3)} s, its move ended {F(tr != null ? tr.MoveEnded - t0 : double.NaN, 3)} s, its release {F(tr != null ? tr.Released - t0 : double.NaN, 3)} s, " +
                         $"its commit {F(ended, 3)} s (the test saw it at {F(secs, 3)} s, {frames} frames); follows begun {Begun(h, br) - b0}; reach {F(row?.Reach ?? -1, 4)}; refused {cs.FollowRefused ?? "-"}");
                    Info($"OG2{Vt(panel)} trace: {tr}");
                    Measure($"OG2{Vt(panel)}: the follow's commit {F(ended, 3)} s after the pose change (Editor, headless; stages began {F(started, 3)} s)");
                    // the lead's ruling of 2026-11-13 (after results): the 1.0 s of the stages' start is a real-time line inside the noise of a batch; here it prints and
                    // is a WARN over 1.0 s, never a FAIL; it is judged alone on a quiet machine (UndressTest -only OG2, the median of at least seven runs a variant)
                    Check($"OG2{Vt(panel)}: an automatic follow starts after the pose change (its stages began {F(started, 3)} s; the 1.0 s bar is judged alone on a quiet machine) and commits by itself one entry «Grab follows» (guard 10 s), the centre within 0.15 of the hand's skin (present: the hand moved {F(Vector3.Distance(hand0, hand1), 3)} >= 3)",
                          TopLabel(h) == FollowLabel && Added(h, e0, FollowLabel) == 1 && tr != null && tr.Committed && tr.Automatic && !double.IsNaN(started) && row?.Reach <= 0.15f && Vector3.Distance(hand0, hand1) >= 3f,
                          $"top «{TopLabel(h)}», «Grab follows» entries {Added(h, e0, FollowLabel)}, stages began {F(started, 3)} s, committed {F(ended, 3)} s, reach {F(row?.Reach ?? -1, 4)}");
                    if (tr != null && started > 1.0)
                        Warn($"OG2{Vt(panel)}: the follow's stages began {F(started, 3)} s after the pose change, over the 1.0 s bar inside this batch (a real-time line: judged alone on a quiet machine, the median of at least seven runs)");
                    // an undo, a redo and a load start no follow
                    int b1 = Begun(h, br);
                    var u = h.Session.Commands.Undo();
                    For(h, 1.5);
                    int afterUndo = Begun(h, br) - b1;
                    var rd = h.Session.Commands.Redo();
                    For(h, 1.5);
                    int afterRedo = Begun(h, br) - b1;
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "og2_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "scene.save")["path"];
                    int bL = Begun(h, br);
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Frames(5);
                    For(h, 2.0);
                    var cs2 = h.Part.CharaState(br);
                    int afterLoad = cs2 == null ? -1 : ReferenceEquals(cs2, cs) ? cs2.FollowsBegun - bL : cs2.FollowsBegun;
                    bool anyFollow = h.Session.Commands.UndoList.Any(x => x.Label == FollowLabel);
                    Check($"OG2{Vt(panel)}: an undo, a redo and a load start no follow (counts 0; present: the undo and the redo ran)",
                          u.Ok && rd.Ok && afterUndo == 0 && afterRedo == 0 && afterLoad == 0 && !anyFollow,
                          $"undo {u.Code ?? "ok"} -> {afterUndo}, redo {rd.Code ?? "ok"} -> {afterRedo}, load -> {afterLoad} (a follow entry after the load {anyFollow})");
                });
            }
            finally { h?.Dispose(); }

            // ------------------------------------------------------------ OG3 a grab to an item
            Group("OG3", "a grab to an item; the item moved 1 unit: the follow brings the centre within 0.05 of its target", () =>
            {
                if (!GrabScene(panel, out var h3, out string br, out var key)) { h3?.Dispose(); return; }
                try
                {
                    var inst = Inst(h3, br, key);
                    var x0 = Here(h3, br, key);
                    int p = FrontParticle(inst, x0);
                    string item = Key(h3.Ok(new { cmd = "item.add", no = 399 }, "item.add"));
                    h3.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p] + new Vector3(0f, 0f, 0.3f)), undo = false }, "the item before her front");
                    h3.Frames(3);
                    var g = h3.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, -0.3f } }, undo = false }, "cloth.grab to the item");
                    string gid = GrabOf(g);
                    int b0 = Begun(h3, br), e0 = Entries(h3);
                    For(h3, 1.0);
                    int idle = Begun(h3, br) - b0;
                    var item0 = h3.Rt.HolderOf(item).position;
                    var sw = Stopwatch.StartNew();
                    h3.Ok(new { cmd = "obj.transform", key = item, pos = Arr(item0 + new Vector3(1f, 0f, 0f)) }, "the item moved 1 unit");
                    h3.Until(() => TopLabel(h3) == FollowLabel && h3.Part.Busy(br) == ClothBusy.None, 20);
                    double secs = sw.Elapsed.TotalSeconds;
                    h3.Rt.ApplyNow();
                    h3.Frames(2);
                    var row = GrabRow(h3, br, gid);
                    float moved = Vector3.Distance(item0, h3.Rt.HolderOf(item).position);
                    Info($"OG3{Vt(panel)}: particle {p}, follows before the move {idle}, the commit after {F(secs, 3)} s, follows {Begun(h3, br) - b0}, reach {F(row?.Reach ?? -1, 4)}, target {row?.Target?.Kind}");
                    Trace(h3, br, "OG3" + Vt(panel));
                    Check($"OG3{Vt(panel)}: the follow brings the centre within 0.05 of its target, one entry «Grab follows», none before the move (present: the item moved {F(moved, 3)})",
                          idle == 0 && TopLabel(h3) == FollowLabel && Added(h3, e0, FollowLabel) == 1 && row?.Reach <= 0.05f && Mathf.Abs(moved - 1f) < 1e-3f,
                          $"before {idle}, top «{TopLabel(h3)}», «Grab follows» entries {Added(h3, e0, FollowLabel)}, reach {F(row?.Reach ?? -1, 4)}");
                }
                finally { h3.Dispose(); }
            });

            // ------------------------------------------------------------ OG4 cloth.grab.move with fixed steps
            Group("OG4", "a grab to a point; cloth.grab.move to another with fixed steps: reach <= 0.02; the same command again from the same state gives the same drape", () =>
            {
                if (!GrabScene(panel, out var h4, out string br, out var key)) { h4?.Dispose(); return; }
                try
                {
                    var inst = Inst(h4, br, key);
                    var x0 = Here(h4, br, key);
                    int p = FrontParticle(inst, x0);
                    string gid = GrabOf(h4.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]), undo = false }, "cloth.grab to its point"));
                    For(h4, 0.3);
                    string d0 = DrapeName(h4, br, key);
                    int begun0 = Begun(h4, br);
                    var to = x0[p] + new Vector3(0f, 0f, 0.3f);
                    int steps = 4 * (int)Math.Ceiling(0.3 / 0.05) + 120;
                    var runs = new List<DrapeRun>();
                    var drapes = new List<string>();
                    for (int k = 0; k < 2; k++)
                    {
                        var run = Wait(h4, h4.Ops.UndressGrabMove(br, "clothes:top", key.Renderer, gid, ClothPoint.World(new Vec3(to.x, to.y, to.z)), steps, ExecuteOptions.From(CommandSource.User)), "cloth.grab.move");
                        runs.Add(run);
                        drapes.Add(DrapeName(h4, br, key));
                        if (k == 0) { h4.Session.Commands.Undo(); h4.Rt.ApplyNow(); h4.Frames(2); }
                    }
                    var r = runs[0].Session;
                    For(h4, 1.0);
                    Info($"OG4{Vt(panel)}: automatic follows begun over the two commands and 1 s after them: {Begun(h4, br) - begun0}");
                    Info($"OG4{Vt(panel)}: particle {p}, {steps} fixed steps: steps {r?.Steps} + relax {r?.RelaxSteps}, reach {F(r?.Reach ?? -1, 4)}, label «{TopLabel(h4)}»; drapes {drapes[0]} / {drapes[1]} (before {d0})");
                    Trace(h4, br, "OG4" + Vt(panel));
                    Check($"OG4{Vt(panel)}: reach <= 0.02 after {steps} fixed steps, «Grab», the same command again from the same state gives the same drape (present: it differs from before)",
                          runs.All(x => x.ErrorCode == null) && r != null && r.Steps == steps && r.Reach <= 0.02f && TopLabel(h4) == GrabLabel && drapes[0] == drapes[1] && drapes[0] != d0,
                          $"runs {string.Join(", ", runs.Select(x => x.ErrorCode ?? "ok"))}, steps {r?.Steps}, reach {F(r?.Reach ?? -1, 4)}, drapes {(drapes[0] == drapes[1] ? "equal" : "differ")}, before {(drapes[0] != d0 ? "differs" : "same")}");
                }
                finally { h4.Dispose(); }
            });

            // ------------------------------------------------------------ OG5 a ragdoll's hand
            Group("OG5", "a ragdoll's hand: a grab to cf_J_Hand_R, ragdoll.build, a push, scene.step 120, paused: the follow brings the centre within 0.15 of the hand's skin", () =>
            {
                if (!GrabScene(panel, out var h5, out string br, out var key)) { h5?.Dispose(); return; }
                try
                {
                    var inst = Inst(h5, br, key);
                    var skin = SkinNear(h5, br, ClothPart.HandR, out var hand0);
                    var x0 = Here(h5, br, key);
                    int p = NearestKeptFree(inst, x0, skin);
                    var ht = AdvancedPoseResolver.Resolve(h5.Rt.FindChara(br), ClothPart.HandR);
                    var off = ht.InverseTransformPoint(skin);
                    string gid = GrabOf(h5.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = br, bone = ClothPart.HandR, offset = Arr(off) }, radius = 0.2, undo = false }, "cloth.grab to her right hand"));
                    h5.Ok(new { cmd = "scene.pause", paused = true }, "pause");
                    h5.Ok(new { cmd = "ragdoll.build", key = br, undo = false }, "ragdoll.build");
                    h5.Frames(3);
                    h5.Ok(new { cmd = "ragdoll.push", key = br, part = "hand_R", impulse = new[] { 0f, 1.5f, 1.5f } }, "ragdoll.push the right hand");
                    h5.Ok(new { cmd = "scene.step", n = 120 }, "scene.step 120");
                    h5.Frames(3);
                    var hand1 = BonePos(h5, br, ClothPart.HandR);
                    int e0 = Entries(h5), b0 = Begun(h5, br);
                    var sw = Stopwatch.StartNew();
                    h5.Until(() => TopLabel(h5) == FollowLabel && h5.Part.Busy(br) == ClothBusy.None, 20);
                    double secs = sw.Elapsed.TotalSeconds;
                    h5.Rt.ApplyNow();
                    h5.Frames(2);
                    var row = GrabRow(h5, br, gid);
                    float moved = Vector3.Distance(hand0, hand1);
                    Info($"OG5{Vt(panel)}: the hand moved {F(moved, 3)} ({V(hand0)} -> {V(hand1)}); follows {Begun(h5, br) - b0}, the commit after {F(secs, 3)} s, reach {F(row?.Reach ?? -1, 4)}, refused {h5.Part.CharaState(br).FollowRefused ?? "-"}");
                    Trace(h5, br, "OG5" + Vt(panel));
                    Check($"OG5{Vt(panel)}: after the body rests the follow brings the centre within 0.15 of the hand's skin, «Grab follows» (present: the hand moved {F(moved, 3)} >= 0.5)",
                          TopLabel(h5) == FollowLabel && row?.Reach <= 0.15f && moved >= 0.5f, $"top «{TopLabel(h5)}», entries {e0} -> {Entries(h5)}, reach {F(row?.Reach ?? -1, 4)}");
                }
                finally { h5.Dispose(); }
            });

            // ------------------------------------------------------------ OG6 a playing character
            Group("OG6", "a playing character: cloth.follow answers busy with cloth.followPlays (the follow's text) after the wait; no session starts", () =>
            {
                if (!GrabScene(panel, out var h6, out string br, out var key)) { h6?.Dispose(); return; }
                try
                {
                    var inst = Inst(h6, br, key);
                    var x0 = Here(h6, br, key);
                    int p = FrontParticle(inst, x0);
                    h6.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p] + new Vector3(0f, 0f, 0.2f)), undo = false }, "cloth.grab to a point");
                    h6.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 0, no = 0, time = 0f, speed = 1f }, "Idle_00 playing");
                    h6.Frames(5);
                    var hips0 = BonePos(h6, br, "cf_J_Hips");
                    int e0 = Entries(h6), stepsSeen = 0;
                    ClothPart.SessionStepProbe = (n, i, s) => { if (n == br) stepsSeen++; };
                    var sw = Stopwatch.StartNew();
                    var res = h6.Ops.UndressFollow(br, 10, ExecuteOptions.From(CommandSource.User));
                    var run = res.Value as DrapeRun;
                    if (run != null) h6.Until(() => run.Done, 10);
                    double secs = sw.Elapsed.TotalSeconds;
                    ClothPart.SessionStepProbe = null;
                    float travel = Vector3.Distance(hips0, BonePos(h6, br, "cf_J_Hips"));
                    string err = run?.Error ?? res.Message;
                    Info($"OG6{Vt(panel)}: {res.Code ?? run?.ErrorCode} \"{err}\" after {F(secs, 2)} s; steps {stepsSeen}; the hips travelled {F(travel, 4)}");
                    Check($"OG6{Vt(panel)}: busy with cloth.followPlays and the follow's text after the wait, no step, no entry (present: she moved {F(travel, 4)} > 1e-3)",
                          (run?.ErrorCode ?? res.Code) == CommandCodes.Busy && err != null && err.Contains(ClothFindings.FollowPlays) && err.Contains("the grab follows when the motion stops") && stepsSeen == 0 && Entries(h6) == e0 && travel > 1e-3f,
                          $"code {run?.ErrorCode ?? res.Code}, steps {stepsSeen}, entries {e0} -> {Entries(h6)}");
                }
                finally { ClothPart.SessionStepProbe = null; h6.Dispose(); }
            });

            // ------------------------------------------------------------ OG7 the target deleted
            Group("OG7", "the target deleted: the grab inert, cloth.grabs reads target missing; the undo of the delete revives it; no follow", () =>
            {
                if (!GrabScene(panel, out var h7, out string br, out var key)) { h7?.Dispose(); return; }
                try
                {
                    var inst = Inst(h7, br, key);
                    var x0 = Here(h7, br, key);
                    int p = FrontParticle(inst, x0);
                    string item = Key(h7.Ok(new { cmd = "item.add", no = 399 }, "item.add"));
                    h7.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item at her front");
                    h7.Frames(3);
                    string gid = GrabOf(h7.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab to the item"));
                    For(h7, 0.5);
                    var far = x0[NearestKeptFree(inst, x0, x0[p], 1.0f)];
                    int before = SolveGrabs(h7, br, key, far);
                    int b0 = Begun(h7, br);
                    string d0 = DrapeName(h7, br, key);
                    h7.Ok(new { cmd = "delete", keys = new[] { item } }, "the item deleted");
                    For(h7, 1.0);
                    string dDel = DrapeName(h7, br, key);
                    int after = SolveGrabs(h7, br, key, far);
                    var gone = GrabRow(h7, br, gid);
                    var j = h7.Ok(new { cmd = "cloth.grabs", key = br }, "cloth.grabs");
                    string target = (string)(j["rows"] as JArray)?.OfType<JObject>().FirstOrDefault()?["target"];
                    int afterDelete = Begun(h7, br) - b0;
                    var u = h7.Session.Commands.Undo();
                    For(h7, 1.0);
                    var back = GrabRow(h7, br, gid);
                    int afterUndo = Begun(h7, br) - b0;
                    Info($"OG7{Vt(panel)}: deleted: kind {gone?.Target?.Kind}, reach {(gone?.Reach.HasValue == true ? F(gone.Reach.Value, 4) : "null")}, cloth.grabs target \"{target}\"; undo {u.Code ?? "ok"}: kind {back?.Target?.Kind}, reach {F(back?.Reach ?? -1, 4)}; follows {afterDelete} / {afterUndo}");
                    Check($"OG7{Vt(panel)}: the grab inert (target missing, no reach, out of the solve), the drape unchanged, the undo revives it (the item named again), no follow (present: the solve applied {before} grab before the delete, {after} after)",
                          gone?.Target?.Kind == "missing" && gone.Reach == null && target == "missing" && dDel == d0 && u.Ok && back?.Target?.Kind == "item" && back.Reach.HasValue && afterDelete == 0 && afterUndo == 0
                          && before == 1 && after == 0,
                          $"kind {gone?.Target?.Kind} / {back?.Target?.Kind}, cloth.grabs \"{target}\", follows {afterDelete} / {afterUndo}, the solve's grabs {before} / {after}");
                }
                finally { h7.Dispose(); }
            });

            // ------------------------------------------------------------ OG8 a Timeline
            Group("OG8", "a Timeline with timed cloth.grab, cloth.grab.move (fixed steps) and cloth.release: the history unchanged; the drape equals the same commands' run", () =>
            {
                string dA = null, dB = null;
                int e0 = -1, e1 = -1;
                bool grabbed = false, played = false;
                for (int pass = 0; pass < 2; pass++)
                {
                    if (!GrabScene(panel, out var h8, out string br, out var key)) { h8?.Dispose(); return; }
                    try
                    {
                        var inst = Inst(h8, br, key);
                        var x0 = Here(h8, br, key);
                        int p = FrontParticle(inst, x0);
                        var to = x0[p] + new Vector3(0f, 0f, 0.3f);
                        if (pass == 0)
                        {
                            var pb = h8.Rt.GetPart<TimelinePlayback>();
                            h8.Ok(new
                            {
                                cmd = "timeline.build", duration = 5, tracks = new object[0], play = false,
                                events = new object[]
                                {
                                    new { t = 0.1, @do = (object)new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]) } },
                                    new { t = 0.3, @do = (object)new { cmd = "cloth.grab.move", key = br, part = "clothes:top", renderer = key.Renderer, grab = "g1", to = Arr(to), steps = 60 } },
                                    // the release well after the move's end (its entry waits for her stillness by real time, R11, then 60 steps and the relax)
                                    new { t = 4.5, @do = (object)new { cmd = "cloth.release", key = br, grab = "g1" } },
                                },
                            }, "timeline.build");
                            e0 = Entries(h8);
                            h8.Ok(new { cmd = "timeline.play" }, "timeline.play");
                            int frames = 0;
                            while (pb.Player.Time < 4.95 && frames < 4000) { h8.App.Frame(Dt); frames++; grabbed |= BlockOf(h8, br).Find(key)?.Grabs.Count > 0; System.Threading.Thread.Sleep(1); }
                            h8.Frames(3);
                            pb.CollectReplies();
                            played = pb.EventErrors == 0;
                            h8.Ok(new { cmd = "timeline.stop" }, "timeline.stop");
                            h8.Until(() => h8.Part.Busy(br) == ClothBusy.None, 30);
                            h8.Rt.ApplyNow();
                            e1 = Entries(h8);
                            dA = DrapeName(h8, br, key);
                            Info($"OG8{Vt(panel)}: the Timeline: {frames} frames, errors {pb.EventErrors} {pb.LastEventError?.Message}, grabbed {grabbed}, entries {e0} -> {e1}, drape {dA}");
                        }
                        else
                        {
                            h8.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]), undo = false }, "cloth.grab");
                            h8.Frames(3);
                            var run = Wait(h8, h8.Ops.UndressGrabMove(br, "clothes:top", key.Renderer, "g1", ClothPoint.World(new Vec3(to.x, to.y, to.z)), 60, ExecuteOptions.NotRecorded), "cloth.grab.move");
                            h8.Ok(new { cmd = "cloth.release", key = br, grab = "g1", undo = false }, "cloth.release");
                            h8.Rt.ApplyNow();
                            dB = DrapeName(h8, br, key);
                            Info($"OG8{Vt(panel)}: the same commands: {run.ErrorCode ?? "ok"}, drape {dB}");
                        }
                    }
                    finally { h8.Dispose(); }
                }
                Check($"OG8{Vt(panel)}: the history unchanged (undo: false), the drape equals the same commands' run (present: the grab was there and went, the events fired)",
                      played && grabbed && e1 == e0 && dA != null && dA == dB && dA != "-", $"entries {e0} -> {e1}, drapes {dA} / {dB}");
            });

            // ------------------------------------------------------------ OG9 a never-resting target
            Group("OG9", "a never-resting target (HERO107's right hand while his Idle_00 plays, BR-Chan still): no commit; edits busy naming it; cancel restores and suspends until his hand stood still", () =>
            {
                if (!GrabScene(panel, out var h9, out string br, out var key)) { h9?.Dispose(); return; }
                try
                {
                    string hero = Hero(h9, physics: false);
                    var root = h9.Rt.HolderOf(br).position;
                    h9.Ok(new { cmd = "obj.transform", key = hero, pos = Arr(root + new Vector3(-1.5f, 0f, 1.5f)), undo = false }, "HERO107 beside her");
                    Idle(h9, hero);
                    var inst = Inst(h9, br, key);
                    var x0 = Here(h9, br, key);
                    int p = FrontParticle(inst, x0);
                    var ht = AdvancedPoseResolver.Resolve(h9.Rt.FindChara(hero), ClothPart.HandR);
                    var off = ht.InverseTransformPoint(x0[p]);
                    h9.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = hero, bone = ClothPart.HandR, offset = Arr(off) }, undo = false }, "cloth.grab to his right hand");
                    For(h9, 0.5);
                    ulong copy0 = MeshHash(Inst(h9, br, key).Copy);
                    int e0 = Entries(h9), b0 = Begun(h9, br);
                    var hand0 = ht.position;
                    h9.Ok(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0f, speed = 1f }, "his Idle_00 playing");
                    h9.Until(() => h9.Part.SessionOf(br)?.Mode == DrapeModes.Follow && h9.Part.SessionOf(br).Automatic, 10);
                    int ran = 0;
                    var swr = Stopwatch.StartNew();
                    while (swr.Elapsed.TotalSeconds < 2.0) { h9.App.Frame(Dt); System.Threading.Thread.Sleep(1); if (h9.Part.SessionOf(br)?.Mode == DrapeModes.Follow) ran++; }
                    var info = h9.Part.SessionOf(br);
                    float handMoved = Vector3.Distance(hand0, ht.position);
                    var busy = h9.Call(new { cmd = "cloth.slide", key = br, part = "clothes:top", renderer = key.Renderer, by = 0.5 });
                    string busyText = (string)busy["error"] ?? busy.ToString();
                    bool committed = Added(h9, e0, FollowLabel) > 0;
                    Info($"OG9{Vt(panel)}: the follow ran {ran} frames in 2 s (follows {Begun(h9, br) - b0}), automatic {info?.Automatic}, endless {info?.Endless}, following {info?.Following?.Kind} {info?.Following?.NodeId == hero}; his hand moved {F(handMoved, 4)}; a slide answered \"{Short(busyText)}\"");
                    Check($"OG9{Vt(panel)}: the follow never commits by itself, endless; another edit busy naming his right hand (present: it ran {ran} >= 30 frames)",
                          ran >= 30 && !committed && info?.Automatic == true && info.Endless && info.Following?.Kind == "handR" && (string)busy["code"] == CommandCodes.Busy && busyText.Contains("follows") && busyText.Contains("right hand"),
                          $"ran {ran}, committed {committed}, endless {info?.Endless}, busy {(string)busy["code"]}");
                    var cancel = h9.Ops.DrapeCancel(br, "session");
                    h9.Rt.ApplyNow();
                    h9.Frames(2);
                    ulong copy1 = MeshHash(Inst(h9, br, key).Copy);
                    int b1 = Begun(h9, br);
                    For(h9, 1.5);
                    int whileMoving = Begun(h9, br) - b1;
                    Check($"OG9{Vt(panel)}: cloth.cancel restores the shape with cloth.followSuspended; no follow starts while his hand moves (counts 0)",
                          cancel.Ok && cancel.Warnings.Any(w => w.StartsWith(ClothFindings.FollowSuspended, StringComparison.Ordinal)) && copy1 == copy0 && whileMoving == 0 && Added(h9, e0, FollowLabel) == 0,
                          $"cancel {cancel.Code ?? "ok"} [{string.Join("; ", cancel.Warnings)}], copy {copy1:x16} vs {copy0:x16}, follows while moving {whileMoving}, entries {e0} -> {Entries(h9)}");
                    h9.Ok(new { cmd = "chara.anime", key = hero, group = 19, category = 0, no = 0, time = 0.5f, speed = 0f }, "his Idle_00 stopped");
                    h9.Until(() => TopLabel(h9) == FollowLabel && h9.Part.Busy(br) == ClothBusy.None, 15);
                    Trace(h9, br, "OG9" + Vt(panel));
                    Check($"OG9{Vt(panel)}: once his hand has stood still the follow starts and commits (counts)", Begun(h9, br) - b1 >= 1 && TopLabel(h9) == FollowLabel,
                          $"follows {Begun(h9, br) - b1}, top «{TopLabel(h9)}»");
                }
                finally { h9.Dispose(); }
            });

            // ------------------------------------------------------------ OG10 resettleAuto
            Group("OG10", "resettleAuto on and a follow due in one still period: one re-settle, no follow session, no «Grab follows» entry; the points re-based", () =>
            {
                if (!GrabScene(panel, out var h10, out string br, out var key)) { h10?.Dispose(); return; }
                try
                {
                    var run0 = h10.Part.Settle(br, new[] { key }, null, ExecuteOptions.NotRecorded);
                    h10.Until(() => run0.Done, 120);
                    h10.Rt.ApplyNow();
                    var inst = Inst(h10, br, key);
                    var skin = SkinNear(h10, br, ClothPart.HandR, out _);
                    var x0 = Here(h10, br, key);
                    int p = NearestKeptFree(inst, x0, skin);
                    var ht = AdvancedPoseResolver.Resolve(h10.Rt.FindChara(br), ClothPart.HandR);
                    h10.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = br, bone = ClothPart.HandR, offset = Arr(ht.InverseTransformPoint(skin)) }, radius = 0.2, undo = false }, "cloth.grab to her right hand");
                    h10.Ok(new { cmd = "cloth.set", scope = "scene", values = new { resettleAuto = true }, undo = false }, "resettleAuto on");
                    For(h10, 1.0);
                    int a0 = h10.Part.AutoResettles, b0 = Begun(h10, br), e0 = Entries(h10);
                    h10.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 0, no = 0, time = 0.5f, speed = 0f }, "Idle_00 at 0.5");
                    h10.Until(() => h10.Part.AutoResettles > a0 && h10.Part.Busy(br) == ClothBusy.None, 20);
                    For(h10, 2.0);
                    var labels = h10.Session.Commands.UndoList.Take(Math.Max(0, Entries(h10) - e0)).Select(x => x.Label).ToList();
                    Info($"OG10{Vt(panel)}: re-settles {h10.Part.AutoResettles - a0}, follows {Begun(h10, br) - b0}, entries since: [{string.Join(", ", labels)}]");
                    Check($"OG10{Vt(panel)}: one re-settle, no follow session, no «Grab follows» entry, none after it (present: the re-settle ran)",
                          h10.Part.AutoResettles - a0 == 1 && Begun(h10, br) == b0 && !labels.Contains(FollowLabel), $"re-settles {h10.Part.AutoResettles - a0}, follows {Begun(h10, br) - b0}");
                }
                finally { h10.Dispose(); }
            });

            // ------------------------------------------------------------ OG11 a follow command takes an automatic follow over
            Group("OG11", "an item moved with a frame (an automatic follow has begun), then ClothPart.Follow (cloth.follow's entry point) with fixed steps takes it over: ok, one entry, the drape of the same command after a move without a frame", () =>
            {
                if (!GrabScene(panel, out var hx, out string br, out var key)) { hx?.Dispose(); return; }
                try
                {
                    var inst = Inst(hx, br, key);
                    var x0 = Here(hx, br, key);
                    int p = FrontParticle(inst, x0);
                    string item = Key(hx.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
                    hx.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item at her front");
                    hx.Frames(3);
                    hx.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab to the item");
                    For(hx, 0.5);
                    string d0 = DrapeName(hx, br, key);
                    var to = x0[p] + new Vector3(0.2f, 0f, 0.25f);
                    // A: the item moved without a frame, the command at once
                    int e0 = Entries(hx);
                    hx.Session.Set(item, "transform.pos", HS2Next.Scenes.Runtime.UnityObjects.V(to), ExecuteOptions.NotRecorded);
                    // one level down from cloth.follow (the lead's 09:3x: R's own entry point; the op's case is C53's)
                    var follow = new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.ClothFollow };
                    var runA = WaitRun(hx, hx.Part.Follow(br, null, null, null, 60, follow));
                    string dA = DrapeName(hx, br, key);
                    int entriesA = Entries(hx) - e0;
                    if (runA.Session?.Committed == true) hx.Session.Commands.Undo();
                    hx.Session.Set(item, "transform.pos", HS2Next.Scenes.Runtime.UnityObjects.V(x0[p]), ExecuteOptions.NotRecorded);
                    hx.Rt.ApplyNow();
                    For(hx, 1.0);
                    string dBack = DrapeName(hx, br, key);
                    // B: the item moved through a call that pumps frames: the automatic follow begins, then the command takes it over
                    int e1 = Entries(hx), b1 = Begun(hx, br);
                    hx.Ok(new { cmd = "obj.transform", key = item, pos = Arr(to), undo = false }, "the item moved (frames pumped)");
                    hx.Until(() => hx.Part.SessionOf(br)?.Mode == DrapeModes.Follow && hx.Part.SessionOf(br).Automatic, 5);
                    var auto = hx.Part.SessionOf(br);
                    bool autoRan = auto?.Mode == DrapeModes.Follow && auto.Automatic;
                    int autoSteps = auto?.Steps ?? -1;
                    var runB = WaitRun(hx, hx.Part.Follow(br, null, null, null, 60, follow));
                    string dB = DrapeName(hx, br, key);
                    var labelsB = hx.Session.Commands.UndoList.Take(Math.Max(0, Entries(hx) - e1)).Select(x => x.Label).ToList();
                    Info($"OG11{Vt(panel)}: A {runA.ErrorCode ?? "ok"} entries {entriesA} drape {dA}; back {dBack} (before {d0}); B: the automatic follow's session {(autoRan ? "ran, steps " + autoSteps : "none")}, follows begun {Begun(hx, br) - b1}, " +
                         $"ClothPart.Follow {runB.ErrorCode ?? "ok"} {runB.Error}, entries [{string.Join(", ", labelsB)}], drape {dB}");
                    Check($"OG11{Vt(panel)}: the command takes the automatic follow over: ok, one entry «Grab follows», the drape equals the same command's after a move without a frame (present: the automatic follow's session existed; the drape differs from before)",
                          autoRan && runB.ErrorCode == null && labelsB.Count == 1 && labelsB[0] == FollowLabel && runA.ErrorCode == null && dB == dA && dA != d0 && dBack == d0,
                          $"auto {autoRan}, B {runB.ErrorCode ?? "ok"}, entries [{string.Join(", ", labelsB)}], drapes A/B {(dA == dB ? "equal" : "differ")}, before {(dA != d0 ? "differs" : "same")}, back {(dBack == d0 ? "same" : "differs")}");
                }
                finally { hx.Dispose(); }
            });

            // ------------------------------------------------------------ OG12 a cancel on a resting target
            Group("OG12", "a resting target: an item moved once, the automatic follow begun, cloth.cancel: the shape back and no follow over 2 s while the item rests; the item moved again: the follow starts and commits", () =>
            {
                if (!GrabScene(panel, out var hc, out string br, out var key)) { hc?.Dispose(); return; }
                try
                {
                    var inst = Inst(hc, br, key);
                    var x0 = Here(hc, br, key);
                    int p = FrontParticle(inst, x0);
                    string item = Key(hc.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
                    hc.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item at her front");
                    hc.Frames(3);
                    hc.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab to the item");
                    For(hc, 0.5);
                    ulong copy0 = MeshHash(Inst(hc, br, key).Copy);
                    int e0 = Entries(hc);
                    hc.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p] + new Vector3(0.2f, 0f, 0.25f)), undo = false }, "the item moved (frames pumped)");
                    hc.Until(() => AutoFollows(hc, br), 5);
                    bool began = AutoFollows(hc, br);
                    int b1 = Begun(hc, br);
                    var cancel = hc.Ops.DrapeCancel(br, "session");
                    hc.Rt.ApplyNow();
                    hc.Frames(2);
                    ulong copy1 = MeshHash(Inst(hc, br, key).Copy);
                    For(hc, 2.0);
                    int whileResting = Begun(hc, br) - b1;
                    int entriesResting = Added(hc, e0, FollowLabel);
                    Info($"OG12{Vt(panel)}: the automatic follow {(began ? "began" : "none")}; cancel {cancel.Code ?? "ok"} [{string.Join("; ", cancel.Warnings)}]; follows over 2 s at rest {whileResting}, «Grab follows» entries {entriesResting}");
                    Check($"OG12{Vt(panel)}: cloth.cancel restores the shape with cloth.followSuspended; no follow starts over 2 s while the item rests (present: the automatic follow had begun)",
                          began && cancel.Ok && cancel.Warnings.Any(w => w.StartsWith(ClothFindings.FollowSuspended, StringComparison.Ordinal)) && copy1 == copy0 && whileResting == 0 && entriesResting == 0,
                          $"began {began}, cancel {cancel.Code ?? "ok"}, copy {copy1:x16} vs {copy0:x16}, follows at rest {whileResting}, entries {entriesResting}");
                    hc.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p] + new Vector3(-0.2f, 0f, 0.25f)), undo = false }, "the item moved again (frames pumped)");
                    hc.Until(() => TopLabel(hc) == FollowLabel && hc.Part.Busy(br) == ClothBusy.None, 20);
                    hc.Rt.ApplyNow();
                    hc.Frames(2);
                    Trace(hc, br, "OG12" + Vt(panel));
                    Check($"OG12{Vt(panel)}: once the item has moved again and stood still the follow starts and commits (counts)",
                          Begun(hc, br) - b1 >= 1 && TopLabel(hc) == FollowLabel && Added(hc, e0, FollowLabel) == 1,
                          $"follows {Begun(hc, br) - b1}, top «{TopLabel(hc)}», «Grab follows» entries {Added(hc, e0, FollowLabel)}");
                }
                finally { hc.Dispose(); }
            });

            // ------------------------------------------------------------ OG13 a refused follow command, and one for another garment
            Group("OG13", "an automatic follow of the top running: ClothPart.Follow of an unknown grab answers not_found and the follow runs on; ClothPart.Follow of a grab on the bottom ends ok and the top's follow then starts again and commits", () =>
            {
                if (!GrabSceneTwo(panel, out var hx, out string br, out var top, out var bottom)) { hx?.Dispose(); return; }
                try
                {
                    var x0 = Here(hx, br, top);
                    int p = FrontParticle(Inst(hx, br, top), x0);
                    var y0 = Here(hx, br, bottom);
                    int q = FrontParticle(Inst(hx, br, bottom), y0);
                    string item = Key(hx.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
                    hx.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item at her top's front");
                    hx.Frames(3);
                    hx.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = top.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab of the top to the item");
                    string gb = GrabOf(hx.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:bottom", renderer = bottom.Renderer, at = Arr(y0[q]), to = Arr(y0[q]), undo = false }, "cloth.grab of the bottom to its point"));
                    For(hx, 0.5);
                    var follow = new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.ClothFollow };
                    var grabMove = new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.ClothGrab };
                    // A: the item moved (frames pumped) until the automatic follow runs; a command refused (an unknown grab of the top) leaves it running
                    int e0 = Entries(hx);
                    hx.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p] + new Vector3(0.2f, 0f, 0.25f)), undo = false }, "the item moved (frames pumped)");
                    hx.Until(() => AutoFollows(hx, br), 5);
                    bool autoA = AutoFollows(hx, br);
                    var runA = hx.Part.Follow(br, top, "nope", null, 60, follow);
                    bool runsOn = AutoFollows(hx, br);
                    hx.Until(() => Added(hx, e0, FollowLabel) >= 1 && hx.Part.Busy(br) == ClothBusy.None, 20);
                    hx.Rt.ApplyNow();
                    hx.Frames(2);
                    int followsA = Added(hx, e0, FollowLabel);
                    Info($"OG13{Vt(panel)}: A: the automatic follow {(autoA ? "ran" : "none")}, ClothPart.Follow of \"nope\" {runA.ErrorCode ?? "ok"} {runA.Error}, the follow still running {runsOn}, «Grab follows» entries {followsA}");
                    Check($"OG13{Vt(panel)}: a follow command refused (not_found) leaves the automatic follow running; it commits «Grab follows» (present: the automatic follow had begun)",
                          autoA && runA.Done && runA.ErrorCode == CommandCodes.NotFound && runsOn && followsA == 1,
                          $"auto {autoA}, refused {runA.ErrorCode ?? "ok"}, running on {runsOn}, «Grab follows» entries {followsA}");
                    // B: the item moved back until the automatic follow runs; a cloth.grab.move of the bottom's grab ends it, the top is followed again after the command
                    string dTop0 = DrapeName(hx, br, top);
                    int e1 = Entries(hx);
                    hx.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item moved back (frames pumped)");
                    hx.Until(() => AutoFollows(hx, br), 5);
                    bool autoB = AutoFollows(hx, br);
                    var toB = y0[q] + new Vector3(0f, 0f, 0.1f);
                    var runB = WaitRun(hx, hx.Part.Follow(br, bottom, gb, ClothPoint.World(new Vec3(toB.x, toB.y, toB.z)), 60, grabMove));
                    hx.Until(() => Added(hx, e1, FollowLabel) >= 1 && hx.Part.Busy(br) == ClothBusy.None, 20);
                    hx.Rt.ApplyNow();
                    hx.Frames(2);
                    var labelsB = hx.Session.Commands.UndoList.Take(Math.Max(0, Entries(hx) - e1)).Select(x => x.Label).ToList();   // newest first
                    string dTop1 = DrapeName(hx, br, top);
                    Info($"OG13{Vt(panel)}: B: the automatic follow {(autoB ? "ran" : "none")}, ClothPart.Follow of the bottom's {gb} {runB.ErrorCode ?? "ok"} {runB.Error}, entries [{string.Join(", ", labelsB)}], the top's drape {dTop0} -> {dTop1}");
                    Check($"OG13{Vt(panel)}: a follow command for the bottom ends the top's automatic follow: ok «Grab», then the top's follow starts again and commits «Grab follows», its drape changed (present: the automatic follow had begun)",
                          autoB && runB.ErrorCode == null && labelsB.Count >= 2 && labelsB[0] == FollowLabel && labelsB.IndexOf(GrabLabel) > 0 && Added(hx, e1, FollowLabel) == 1 && dTop1 != dTop0,
                          $"auto {autoB}, B {runB.ErrorCode ?? "ok"}, entries [{string.Join(", ", labelsB)}], the top's drape {(dTop1 != dTop0 ? "changed" : "same")}");
                }
                finally { hx.Dispose(); }
            });

            // ------------------------------------------------------------ OG14 cloth.follow over a garment that cannot follow
            Group("OG14", "cloth.follow (ClothPart.Follow, key null) over the top grabbed to a deleted item (inert) and the bottom grabbed to an item that moved: ok, the bottom followed, the top unchanged, one entry «Grab follows»; with only the inert top: not_found", () =>
            {
                if (!GrabSceneTwo(panel, out var hy, out string br, out var top, out var bottom)) { hy?.Dispose(); return; }
                try
                {
                    var x0 = Here(hy, br, top);
                    int p = FrontParticle(Inst(hy, br, top), x0);
                    var y0 = Here(hy, br, bottom);
                    int q = FrontParticle(Inst(hy, br, bottom), y0);
                    string itemA = Key(hy.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add (A)"));
                    hy.Ok(new { cmd = "obj.transform", key = itemA, pos = Arr(x0[p]), undo = false }, "item A at her top's front");
                    string itemB = Key(hy.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add (B)"));
                    hy.Ok(new { cmd = "obj.transform", key = itemB, pos = Arr(y0[q]), undo = false }, "item B at her bottom's front");
                    hy.Frames(3);
                    string ga = GrabOf(hy.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = top.Renderer, at = Arr(x0[p]), to = new { key = itemA, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab of the top to item A"));
                    string gb = GrabOf(hy.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:bottom", renderer = bottom.Renderer, at = Arr(y0[q]), to = new { key = itemB, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab of the bottom to item B"));
                    For(hy, 0.5);
                    hy.Ok(new { cmd = "delete", keys = new[] { itemA } }, "item A deleted");
                    For(hy, 0.5);
                    string kindA = GrabRowOf(hy, br, top, ga)?.Target?.Kind;
                    string dTop0 = DrapeName(hy, br, top), dBot0 = DrapeName(hy, br, bottom);
                    // item B moved without a frame, the command at once (OG11's A)
                    int e0 = Entries(hy);
                    var toB = y0[q] + new Vector3(0f, 0f, 0.2f);
                    hy.Session.Set(itemB, "transform.pos", HS2Next.Scenes.Runtime.UnityObjects.V(toB), ExecuteOptions.NotRecorded);
                    var follow = new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.ClothFollow };
                    var run = WaitRun(hy, hy.Part.Follow(br, null, null, null, 60, follow));
                    var labels = hy.Session.Commands.UndoList.Take(Math.Max(0, Entries(hy) - e0)).Select(x => x.Label).ToList();
                    string dTop1 = DrapeName(hy, br, top), dBot1 = DrapeName(hy, br, bottom);
                    Info($"OG14{Vt(panel)}: the top's grab {ga} target {kindA}; ClothPart.Follow {run.ErrorCode ?? "ok"} {run.Error}, entries [{string.Join(", ", labels)}], the top's drape {dTop0} -> {dTop1}, the bottom's {dBot0} -> {dBot1}");
                    Check($"OG14{Vt(panel)}: cloth.follow leaves out the inert top: ok, the bottom followed, the top unchanged, one entry «Grab follows» (present: the top's grab reads target missing)",
                          kindA == "missing" && run.ErrorCode == null && labels.Count == 1 && labels[0] == FollowLabel && dBot1 != dBot0 && dTop1 == dTop0,
                          $"target {kindA}, run {run.ErrorCode ?? "ok"} {run.Error}, entries [{string.Join(", ", labels)}], the bottom's drape {(dBot1 != dBot0 ? "changed" : "same")}, the top's {(dTop1 == dTop0 ? "same" : "changed")}");
                    // only the inert top left with a grab: not_found with the single garment's words
                    var rel = WaitRun(hy, hy.Part.ReleaseGrab(br, bottom, gb, ExecuteOptions.NotRecorded));
                    bool released = rel.ErrorCode == null && GrabRowOf(hy, br, bottom, gb) == null;
                    var run2 = hy.Part.Follow(br, null, null, null, 60, follow);
                    if (!run2.Done) WaitRun(hy, run2);
                    string want = "no grab of " + top.Renderer + " has a target to follow";
                    Info($"OG14{Vt(panel)}: the bottom's grab released {rel.ErrorCode ?? "ok"} (gone {released}); ClothPart.Follow {run2.ErrorCode ?? "ok"} \"{run2.Error}\"");
                    Check($"OG14{Vt(panel)}: with only the inert top: not_found \"{want}\" (present: the bottom's grab released)",
                          released && run2.ErrorCode == CommandCodes.NotFound && run2.Error == want,
                          $"released {released}, run {run2.ErrorCode ?? "ok"} \"{run2.Error}\"");
                }
                finally { hy.Dispose(); }
            });

            // ------------------------------------------------------------ OI8 no grab: nothing sampled
            Group("OI8", "a character without grabs: the follow watch samples nothing (present: with a grab a point a frame)", () =>
            {
                if (!GrabScene(panel, out var hi, out string br, out var key)) { hi?.Dispose(); return; }
                try
                {
                    var cs = hi.Part.CharaState(br);
                    long s0 = cs.FollowSamples;
                    hi.Frames(60);
                    long none = cs.FollowSamples - s0;
                    var x0 = Here(hi, br, key);
                    int p = FrontParticle(Inst(hi, br, key), x0);
                    hi.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]), undo = false }, "cloth.grab");
                    hi.Frames(2);
                    long s1 = cs.FollowSamples;
                    hi.Frames(60);
                    long with = cs.FollowSamples - s1;
                    Check($"OI8{Vt(panel)}: no grab, 60 frames: 0 points sampled (present: with one grab {with} in 60 frames)", none == 0 && with >= 60, $"none {none}, with {with}");
                }
                finally { hi.Dispose(); }
            });

            // ------------------------------------------------------------ OR1G repeatability of cloth.grab.move and cloth.follow
            Group("OR1G", "cloth.grab.move and cloth.follow repeated from one state (budgets 8 ms three times, 2 ms, unlimited): one drape each", () =>
            {
                if (!GrabScene(panel, out var hr, out string br, out var key)) { hr?.Dispose(); return; }
                int frameMs = ClothPart.ToolFrameMs;
                try
                {
                    var inst = Inst(hr, br, key);
                    var x0 = Here(hr, br, key);
                    int p = FrontParticle(inst, x0);
                    string item = Key(hr.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
                    hr.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x0[p]), undo = false }, "the item at her front");
                    hr.Frames(3);
                    string gid = GrabOf(hr.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab to the item"));
                    For(hr, 0.3);
                    string d0 = DrapeName(hr, br, key);
                    var to = x0[p] + new Vector3(0.2f, 0f, 0.25f);
                    foreach (var what in new[] { "cloth.grab.move", "cloth.follow" })
                    {
                        var drapes = new List<string>();
                        var errs = new List<string>();
                        foreach (int ms in new[] { 8, 8, 8, 2, 0 })
                        {
                            ClothPart.ToolFrameMs = ms;
                            OpResult res;
                            if (what == "cloth.grab.move") res = hr.Ops.UndressGrabMove(br, "clothes:top", key.Renderer, gid, ClothPoint.World(new Vec3(to.x, to.y, to.z)), 60, ExecuteOptions.From(CommandSource.User));
                            else
                            {
                                // the item moved without a frame and the follow asked at once (the watch sees nothing before the command's session; C53's way)
                                hr.Session.Set(item, "transform.pos", HS2Next.Scenes.Runtime.UnityObjects.V(to), ExecuteOptions.NotRecorded);
                                res = hr.Ops.UndressFollow(br, 60, ExecuteOptions.From(CommandSource.User));
                            }
                            var run = Wait(hr, res, what);
                            errs.Add(run.ErrorCode ?? "ok");
                            drapes.Add(DrapeName(hr, br, key));
                            if (run.Session?.Committed == true) hr.Session.Commands.Undo();
                            if (what == "cloth.follow") hr.Session.Set(item, "transform.pos", HS2Next.Scenes.Runtime.UnityObjects.V(x0[p]), ExecuteOptions.NotRecorded);
                            hr.Rt.ApplyNow();
                            For(hr, 0.2);
                        }
                        ClothPart.ToolFrameMs = frameMs;
                        Info($"OR1G{Vt(panel)}: {what} 60 steps, budgets 8, 8, 8, 2, unlimited: {string.Join(", ", errs)}; drapes {string.Join(" ", drapes)} (before {d0})");
                        Check($"OR1G{Vt(panel)}: {what} with fixed steps gives one drape for every repeat and budget (present: it differs from before)",
                              errs.All(e => e == "ok") && drapes.Distinct().Count() == 1 && drapes[0] != d0, $"{drapes.Distinct().Count()} distinct, before {(drapes[0] != d0 ? "differs" : "same")}");
                    }
                }
                finally { ClothPart.ToolFrameMs = frameMs; hr.Dispose(); }
            });

            // ------------------------------------------------------------ OR4G a Timeline played twice from a load
            Group("OR4G", "a Timeline with a fixed-step cloth.grab.move played twice from a load: the same drape", () =>
            {
                if (!GrabScene(panel, out var h4, out string br, out var key)) { h4?.Dispose(); return; }
                try
                {
                    var inst = Inst(h4, br, key);
                    var x0 = Here(h4, br, key);
                    int p = FrontParticle(inst, x0);
                    var to = x0[p] + new Vector3(0f, 0f, 0.3f);
                    h4.Ok(new
                    {
                        cmd = "timeline.build", duration = 5, tracks = new object[0], play = false,
                        events = new object[]
                        {
                            new { t = 0.1, @do = (object)new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]) } },
                            new { t = 0.3, @do = (object)new { cmd = "cloth.grab.move", key = br, part = "clothes:top", renderer = key.Renderer, grab = "g1", to = Arr(to), steps = 60 } },
                        },
                    }, "timeline.build");
                    string path = (string)h4.Ok(new { cmd = "scene.save", name = "or4g_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "scene.save")["path"];
                    var drapes = new List<string>();
                    var loaded = new List<string>();
                    void Probe(string when)
                    {
                        var pbx = h4.Rt.GetPart<TimelinePlayback>();
                        var si = h4.Part.SessionOf(br);
                        Info($"OR4G{Vt(panel)} before {when}: busy {h4.Part.Busy(br)}, session {(si == null ? "none" : si.Mode + " steps " + si.Steps + " relaxing " + si.Relaxing + " scripted " + si.Scripted + " stage " + (si.Stage ?? "-"))}, " +
                             $"the timeline {pbx?.Player?.State} at {F(pbx?.Player?.Time ?? -1, 3)}, events fired {pbx?.EventsFired}, errors {pbx?.EventErrors} ({pbx?.LastEventError?.Message ?? "-"}), entries {Entries(h4)}, {DateTime.Now:HH:mm:ss.fff}");
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        Probe("scene.load " + k);
                        h4.Ok(new { cmd = "scene.load", path }, "scene.load");
                        h4.Frames(5);
                        h4.Until(() => h4.Part.Instance(br, key) != null && h4.Part.Busy(br) == ClothBusy.None, 30);
                        // the lead's 09:51: the motion switches and Plays after the load (measured), physics and look off, then nothing busy, the field ready and
                        // she does not play before the Timeline plays its whole duration
                        h4.Call(new { cmd = "chara.motion", key = br });
                        string motionAfterLoad = h4.LastText;
                        bool playsAfterLoad = h4.Part.Plays(br);
                        h4.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the load");
                        h4.Frames(3);
                        BakeField(h4, br);
                        h4.Until(() => h4.Part.Busy(br) == ClothBusy.None && h4.Part.DrapeField(br, true).State == "ready" && !h4.Part.Plays(br), 15);
                        Info($"OR4G{Vt(panel)} pass {k} after the load: chara.motion {Short(motionAfterLoad)}; plays at once {playsAfterLoad}; then busy {h4.Part.Busy(br)}, field {h4.Part.DrapeField(br, true).State}, plays {h4.Part.Plays(br)}");
                        loaded.Add(DrapeName(h4, br, key));
                        var pb = h4.Rt.GetPart<TimelinePlayback>();
                        h4.Ok(new { cmd = "timeline.play" }, "timeline.play");
                        int frames = 0;
                        while ((pb.Player.Time < 4.95 || h4.Part.Busy(br) != ClothBusy.None) && frames < 6000) { h4.App.Frame(Dt); frames++; System.Threading.Thread.Sleep(1); }
                        Info($"OR4G{Vt(panel)} pass {k}: {frames} frames played");
                        Probe("timeline.stop " + k);
                        h4.Ok(new { cmd = "timeline.stop" }, "timeline.stop");
                        Probe("after timeline.stop " + k);
                        h4.Until(() => h4.Part.Busy(br) == ClothBusy.None, 30);
                        h4.Rt.ApplyNow();
                        pb.CollectReplies();
                        drapes.Add(DrapeName(h4, br, key) + (pb.EventErrors > 0 ? " (errors " + pb.EventErrors + ")" : ""));
                    }
                    Info($"OR4G{Vt(panel)}: drapes {string.Join(" / ", drapes)}; loaded {string.Join(" / ", loaded)}");
                    Check($"OR4G{Vt(panel)}: played twice from a load, the same drape (present: it differs from the loaded drape)",
                          drapes[0] == drapes[1] && drapes[0] != "-" && !drapes[0].Contains("errors") && !drapes[1].Contains("errors") && drapes[0] != loaded[0] && loaded[0] == loaded[1],
                          $"{string.Join(" / ", drapes)}; loaded {string.Join(" / ", loaded)}");
                }
                finally { h4.Dispose(); }
            });

            // ------------------------------------------------------------ OW2H, OW7H: numbers
            Group("OW2H", "OW2's number headless: the follow watch's time a frame with a grab whose target stands, against none (printed)", () =>
            {
                if (!GrabScene(panel, out var hw, out string br, out var key)) { hw?.Dispose(); return; }
                try
                {
                    hw.Frames(30);
                    long t0 = ClothPart.WatchTicks;
                    var sw = Stopwatch.StartNew();
                    hw.Frames(600);
                    long dNone = ClothPart.WatchTicks - t0;
                    double frameNone = sw.Elapsed.TotalMilliseconds / 600, watchNone = dNone * 1000.0 / Stopwatch.Frequency / 600;
                    var x0 = Here(hw, br, key);
                    int p = FrontParticle(Inst(hw, br, key), x0);
                    var ht = AdvancedPoseResolver.Resolve(hw.Rt.FindChara(br), ClothPart.HandR);
                    hw.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = br, bone = ClothPart.HandR, offset = Arr(ht.InverseTransformPoint(x0[p])) }, undo = false }, "cloth.grab to her standing hand");
                    hw.Frames(30);
                    t0 = ClothPart.WatchTicks;
                    sw.Restart();
                    hw.Frames(600);
                    long dWith = ClothPart.WatchTicks - t0;
                    double frameWith = sw.Elapsed.TotalMilliseconds / 600, watchWith = dWith * 1000.0 / Stopwatch.Frequency / 600;
                    Measure($"OW2H{Vt(panel)}: the watch {F(watchNone, 5)} ms a frame without a grab, {F(watchWith, 5)} ms with one (target standing); the whole Editor frame {F(frameNone, 3)} / {F(frameWith, 3)} ms (600 frames each; {Load()})");
                    Check($"OW2H{Vt(panel)}: printed (present: 600 frames each, the watch ran in both windows)", dNone > 0 && dWith > 0, $"watch ticks without a grab {dNone}, with one {dWith}");
                }
                finally { hw.Dispose(); }
            });

            Group("OW7H", "OW7's number headless: an IK drag of her right hand by 1 unit (no panel), the follow's commit after the drag's end (printed)", () =>
            {
                if (!GrabScene(panel, out var hk, out string br, out var key)) { hk?.Dispose(); return; }
                try
                {
                    var inst = Inst(hk, br, key);
                    var skin = SkinNear(hk, br, ClothPart.HandR, out var hand0);
                    var x0 = Here(hk, br, key);
                    int p = NearestKeptFree(inst, x0, skin);
                    var ht = AdvancedPoseResolver.Resolve(hk.Rt.FindChara(br), ClothPart.HandR);
                    string gid = GrabOf(hk.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:top", renderer = key.Renderer, at = Arr(x0[p]), to = new { key = br, bone = ClothPart.HandR, offset = Arr(ht.InverseTransformPoint(skin)) }, radius = 0.2, undo = false }, "cloth.grab to her right hand"));
                    hk.Ok(new { cmd = "ik.enable", key = br, on = true, undo = false }, "ik.enable");
                    hk.Frames(3);
                    For(hk, 1.0);
                    int e0 = Entries(hk), b0 = Begun(hk, br);
                    var target0 = ht.position;
                    for (int k = 1; k <= 20; k++)
                    {
                        var t = target0 + new Vector3(0f, 0.6f, 0.8f) * (k / 20f);
                        hk.Ok(new { cmd = "ik.set", key = br, space = "world", targets = new JObject { ["RightHand"] = new JObject { ["pos"] = new JArray(t.x, t.y, t.z) } }, undo = false }, "ik.set");
                        hk.Frames(2);
                    }
                    var sw = Stopwatch.StartNew();
                    double began = -1, firstStep = -1;
                    hk.Until(() =>
                    {
                        if (began < 0 && Begun(hk, br) > b0) began = sw.Elapsed.TotalSeconds;
                        var si = hk.Part.SessionOf(br);
                        if (firstStep < 0 && si?.Mode == DrapeModes.Follow && si.Steps > 0) firstStep = sw.Elapsed.TotalSeconds;
                        return TopLabel(hk) == FollowLabel && hk.Part.Busy(br) == ClothBusy.None;
                    }, 20);
                    double secs = sw.Elapsed.TotalSeconds;
                    hk.Rt.ApplyNow();
                    hk.Frames(2);
                    var row = GrabRow(hk, br, gid);
                    float moved = Vector3.Distance(target0, ht.position);
                    Trace(hk, br, "OW7H" + Vt(panel));
                    Measure($"OW7H{Vt(panel)}: the hand moved {F(moved, 3)} by IK; after the drag's end the follow began {F(began, 3)} s, its first step {F(firstStep, 3)} s, its commit {F(secs, 3)} s (Editor, headless; the bar 4 s is the player's); reach {F(row?.Reach ?? -1, 4)}");
                    Check($"OW7H{Vt(panel)}: printed (present: the hand moved {F(moved, 3)} >= 0.9 and «Grab follows» was made)", moved >= 0.9f && TopLabel(hk) == FollowLabel, $"top «{TopLabel(hk)}»");
                }
                finally { hk.Dispose(); }
            });
        }
    }
}
