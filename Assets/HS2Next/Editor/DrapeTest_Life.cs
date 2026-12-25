// DrapeTest, the session's lifecycle (spec 15.8) and the history, headless, on BR-Chan (Idle_00 paused, physics and look off). An interactive drag is held
// (a press: SessionMove frames) when the path runs; each row checks the session is gone with its run cancelled ("cancelled: ..."), no entry was made and
// the drape is the one before; with masks at coverage the coverage numbers follow the block afterwards.
//   DL1 part swap   DL2 clothes state half   DL3 a body flush   DL4 chara.change   DL5 delete and its undo   DL6 suspend (thumbnail) and resume
//   DL7 scene new and load   DL8 a Maker edit
//   DU2 a session's frames make no entry, its commit one, a cancel none     DU3 an undo during a session cancels it first, then undoes the entry before
//   DU5 the history size counts a version-2 drape blob (present: a blob >= 40 KB)
//   DU6 a press during the relax of the previous gesture: the relax commits as it stands (its entry), the new session runs and commits (a second entry)
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class DrapeTest
{
    /// <summary>An interactive drag pressed on the top and moved a little over a few frames; the run (not done).</summary>
    static DrapeRun Press(Host h, string br, ClothGarmentKey top)
    {
        var spine = Bone(h, br, "cf_J_Spine01");
        var run = h.Part.BeginSession(br, top, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, At = spine.TransformPoint(new Vector3(0, 0, 3)) }, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
        h.Until(() => run.Done || (h.Part.SessionOf(br) != null && h.Part.DrapeField(br).State == "ready"), 60);
        for (int i = 1; i <= 5; i++) { h.Part.SessionMove(br, spine.TransformPoint(new Vector3(0, -0.05f * i, 3 + 0.1f * i))); h.Frames(1); }
        return run;
    }

    static bool Cancelled(DrapeRun r) => r.Done && r.ErrorCode == ClothPart.Unavailable && (r.Error ?? "").StartsWith("cancelled:", StringComparison.Ordinal) && r.Session?.Cancelled == true;

    static void Headless_E_Life()
    {
        if (!(Want("DL1") || Want("DL2") || Want("DL3") || Want("DL4") || Want("DL5") || Want("DL6") || Want("DL7") || Want("DL8") || Want("DU2") || Want("DU3") || Want("DU5") || Want("DU6"))) return;
        var paths = new List<(string id, string title, Func<Host, string, string> act)>
        {
            ("DL1", "the target's part swapped", (h, br) => { var op = new StudioOps(h.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes.top.item", "illusion.hs2#2"); h.Rt.ApplyNow(); h.Frames(2); return op?.Ok == true ? null : op?.Code + " " + op?.Message; }),
            ("DL2", "the top's clothes state half (the target hides)", (h, br) => { h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["top"] = 1 } }, "top half"); h.Frames(2); return null; }),
            ("DL3", "a flush of the character (the skin colour)", (h, br) => { h.Ok(new { cmd = "chara.edit.swatch", key = br, path = "chara.body.skin.color", @ref = "illusion.hs2#3" }, "a body edit"); h.Frames(2); return null; }),
            ("DL4", "chara.change to the same card", (h, br) => { h.Ok(new { cmd = "chara.change", key = br, path = femaleRel, sex = "female" }, "chara.change"); h.Frames(3); return null; }),
            ("DL5", "the node deleted (and the undo of it)", (h, br) => { h.Ok(new { cmd = "delete", key = br }, "delete"); h.Frames(2); return null; }),
            ("DL6", "a thumbnail's suspend (and the resume)", (h, br) => { var handle = CharaPoseDrivers.SuspendAll(h.Rt.FindChara(br).Root); h.Frames(1); handle?.Dispose(); h.Frames(1); return handle != null ? null : "no suspend handle"; }),
            ("DL7", "scene new", (h, br) => { h.Ok(new { cmd = "scene.new" }, "scene.new"); h.Frames(2); return null; }),
            ("DL8", "a Maker edit of the character", (h, br) => { h.Ok(new { cmd = "chara.edit.swatch", key = br, path = "chara.body.skin.color", @ref = "illusion.hs2#5" }, "a Maker edit"); h.Frames(2); return null; }),
        };
        foreach (var (id, title, act) in paths)
        {
            Group(id, title + ": a held drag is cancelled (no entry, the drape before); the masks' coverage follows the block", () =>
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                    ClothPart.SettleFrameMs = 200;
                    SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                    string drape0 = DrapeName(h, br, top.Value);
                    ulong mesh0 = MeshHash(Inst(h, br, top.Value).Copy);
                    // the session's entries: those labelled as the held drag («Drag»); the path's own entries (a swap, a delete, a scene's clear) are not the session's
                    int Drags() => h.Session.Commands.UndoList.Count(e => e.Label == "Drag");
                    int n0 = Drags();
                    var run = Press(h, br, top.Value);
                    bool held = !run.Done && h.Part.SessionOf(br) != null;
                    string err = act(h, br);
                    h.Rt.ApplyNow();
                    h.Frames(1);
                    bool gone = h.Part.SessionOf(br) == null;
                    int entries = Drags() - n0;
                    string after = "";
                    bool drapeSame = true;
                    if (id == "DL5")
                    {
                        // the delete is an entry; its undo brings the character back with its drape
                        h.Session.Commands.Undo();
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var inst = Inst(h, br, top.Value);
                        drapeSame = inst != null && MeshHash(inst.Copy) == mesh0;
                        after = $"undone: instance {(inst != null)}, drape same {drapeSame}";
                    }
                    else if (id == "DL7") { drapeSame = Inst(h, br, top.Value) == null; after = "scene new: no instance"; }
                    else if (id == "DL1") { drapeSame = Inst(h, br, top.Value) == null; after = "swapped: no instance of the old top"; }
                    else if (id == "DL2" || id == "DL3" || id == "DL4" || id == "DL6" || id == "DL8")
                    {
                        var inst = Inst(h, br, top.Value);
                        drapeSame = inst != null && DrapeName(h, br, top.Value) == drape0 && (id == "DL2" || MeshHash(inst.Copy) == mesh0);
                        after = $"instance {(inst != null)}, drape {DrapeName(h, br, top.Value) == drape0}, mesh {(inst != null && MeshHash(inst.Copy) == mesh0)}";
                    }
                    var cov = id == "DL7" ? null : h.Part.Coverage(br);
                    Info($"{title}: {err ?? "ok"}; held {held}; session gone {gone}; run {Res(run)}; {after}; coverage upper {cov?.Upper.State} {cov?.Upper.Vertices} / {cov?.Upper.Revealed}");
                    Check("present: the drag was held when the path ran", held);
                    Check("the session is cancelled (unavailable \"cancelled: ...\"), no entry of it, the drape as before", err == null && gone && Cancelled(run) && entries == 0 && drapeSame,
                          $"{err}; gone {gone}, cancelled {Cancelled(run)}, entries {entries}, drape {drapeSame}");
                }
                finally { h.Dispose(); }
            });
        }

        Group("DU2", "a session's frames make no entry; its commit one; a cancel none", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                int n0 = h.Session.Commands.UndoList.Count;
                var run = Press(h, br, top.Value);
                int during = h.Session.Commands.UndoList.Count - n0;
                h.Part.SessionRelease(br, false);
                h.Until(() => run.Done);
                int afterCommit = h.Session.Commands.UndoList.Count - n0;
                var run2 = Press(h, br, top.Value);
                h.Part.CancelSession(br);
                int afterCancel = h.Session.Commands.UndoList.Count - n0;
                Info($"entries during {during}, after the commit {afterCommit}, after a cancel {afterCancel}; {Res(run)}; {Res(run2)}");
                Check("no entry during the frames, one at the commit, none at a cancel", during == 0 && afterCommit == 1 && afterCancel == 1 && run.ErrorCode == null && Cancelled(run2),
                      $"{during} / {afterCommit} / {afterCancel}");
            }
            finally { h.Dispose(); }
        });

        Group("DU3", "an undo during a session cancels it first, then undoes the entry before", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ulong mesh0 = MeshHash(Inst(h, br, top.Value).Copy);
                var d1 = RunSession(h, br, top.Value, S02Drag(h, br), new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                int n1 = h.Session.Commands.UndoList.Count;
                var run = Press(h, br, top.Value);
                bool ran = !run.Done && h.Part.SessionOf(br) != null && h.Part.SessionOf(br).Steps > 0;
                h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                bool back = MeshHash(Inst(h, br, top.Value).Copy) == mesh0;
                Info($"first drag {Res(d1)}; the held session ran {ran}; after the undo: {Res(run)}, entries {h.Session.Commands.UndoList.Count} (were {n1}), mesh before the first drag {back}");
                Check("present: the session ran", ran);
                Check("the undo cancelled the session and undid the drag before it", Cancelled(run) && h.Session.Commands.UndoList.Count == n1 - 1 && back, $"cancelled {Cancelled(run)}, back {back}");
            }
            finally { h.Dispose(); }
        });

        Group("DU5", "the history size counts a version-2 drape blob", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                long s0 = h.Session.Commands.UndoList.Sum(x => x.EstimatedBytes);
                var spine = Bone(h, br, "cf_J_Spine01");
                var run = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Freeze, Radius = 0.5f, Strength = 1f, Points = new List<Vector3> { spine.TransformPoint(new Vector3(0, 0, 3)) } }, new ExecuteOptions { Source = CommandSource.User, Label = "Freeze" });
                long s1 = h.Session.Commands.UndoList.Sum(x => x.EstimatedBytes);
                var e = BlockOf(h, br).Find(top.Value);
                var blob = e?.Drape != null ? h.Rt.Model.File.Res.Get(e.Drape) : null;
                int ver = blob != null && blob.Length > 5 ? blob[4] : 0;
                Info($"{Res(run)}; drape {e?.Drape}, {blob?.Length} bytes, version {ver}; history {s0} -> {s1} bytes");
                Check($"present: a version-2 drape blob >= 40 KB ({blob?.Length} bytes, version {ver})", blob != null && blob.Length >= 40000 && ver == 2);
                Check("the history grew by at least the blob", s1 - s0 >= blob.Length, $"{s1 - s0}");
            }
            finally { h.Dispose(); }
        });

        Group("DU6", "a press during the relax of the previous gesture: the relax committed (its entry), the new session runs and commits (a second entry)", () =>
        {
            var (h, br, top) = TopScene();
            int toolMs = ClothPart.ToolFrameMs;
            try
            {
                if (top == null) return;
                ClothPart.ToolFrameMs = 2;   // the relax runs over several frames (as DD4)
                int n0 = h.Session.Commands.UndoList.Count;
                var run1 = Press(h, br, top.Value);
                h.Part.SessionRelease(br, true);
                h.Frames(1);
                bool relaxing = h.Part.SessionOf(br)?.Relaxing == true;
                var run2 = Press(h, br, top.Value);
                h.Frames(3);
                bool running = !run2.Done && h.Part.SessionOf(br) != null;
                h.Part.SessionRelease(br, false);
                h.Until(() => run2.Done);
                h.Rt.ApplyNow();
                int entries = h.Session.Commands.UndoList.Count - n0;
                Info($"relaxing at the second press {relaxing}; second session running {running}; {Res(run1)}; {Res(run2)}; entries {entries}");
                Check("present: the first gesture was relaxing when the second press came", relaxing);
                Check("the relax committed as it stood, the new session survived the sync and committed: two entries, neither run cancelled",
                      run1.Done && run1.ErrorCode == null && running && run2.ErrorCode == null && !Cancelled(run2) && entries == 2,
                      $"run1 done {run1.Done} error {run1.ErrorCode ?? "none"}, run2 running {running} error {run2.ErrorCode ?? "none"} cancelled {Cancelled(run2)}, entries {entries}");
            }
            finally { ClothPart.ToolFrameMs = toolMs; h.Dispose(); }
        });
    }
}
