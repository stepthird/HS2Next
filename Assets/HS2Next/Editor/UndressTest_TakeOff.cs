// UndressTest: the take-off (spec 7.5; the R-C contract's section 3, T1-T5).
//   OB0  (R's proof, headless; risk first) the transaction: stages A-C over frames, stage D called once in the frame the last fall ended with the fallen shapes
//        on the copies (a throwaway stage D in the test: one transaction «Take off» joining the clothes state op; with a graphics device also 6.8's bake);
//        while D runs: Busy reads the session, the stage reads "item", FinishSessionNow answers true; after it: the instance back to its block (the copy's
//        bits as before), one entry; undo gives the state and the copy back in one step, redo the state off again; a cancel during stage A leaves no entry,
//        the copy's bits as before and the state as it was.
//   OB10 (report only) stage A's order on HERO107's top: mainFirst and limbsFirst (steps, stuck, forced, each move).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>The bits of a mesh's positions, normals and tangents (FNV-1a 64).</summary>
    static ulong MeshHash(Mesh m)
    {
        ulong hsh = 1469598103934665603UL;
        void Add(float f) { unchecked { hsh ^= (uint)BitConverter.SingleToInt32Bits(f); hsh *= 1099511628211UL; } }
        foreach (var v in m.vertices) { Add(v.x); Add(v.y); Add(v.z); }
        foreach (var v in m.normals) { Add(v.x); Add(v.y); Add(v.z); }
        foreach (var v in m.tangents) { Add(v.x); Add(v.y); Add(v.z); Add(v.w); }
        return hsh;
    }

    static int[] ClothesStates(Host h, string k) => (int[])(((CharaNodeState)h.Rt.Model.Find(k).State).State.Clothes ?? new int[8]).Clone();

    /// <summary>What the throwaway stage D saw (T2) and made.</summary>
    sealed class ProofD
    {
        public int Calls;
        public ClothBusy Busy;
        public string Stage;
        public bool FinishNow;
        public int FellVertices = -1;
        public ulong CopyAtD;
        public bool CaptureEqualsCopy;
        public string CaptureInfo = "no capture (headless)";
        public string Item;
        public int LeftOutActive = -1;
    }

    /// <summary>
    /// The throwaway stage D of the proof (the shape C's StudioOps.Undress will have): one transaction «Take off» (BeginOrJoin), with a graphics device 6.8's
    /// BakeMake of the part (Centre, no hide, no store) after a capture compared with the copy, the slot off through SetClothesStates, the commit.
    /// </summary>
    static Func<TakeOffFallen, OpResult> ProofStageD(Host h, string k, int kind, ProofD seen)
    {
        return f =>
        {
            seen.Calls++;
            seen.Busy = h.Part.Busy(k);
            seen.Stage = h.Part.SessionOf(k)?.Stage;
            seen.FinishNow = h.Part.FinishSessionNow(k);
            var inst = Inst(h, k, f.Fell[0]);
            seen.FellVertices = inst?.Copy ? inst.Copy.vertexCount : -1;
            seen.CopyAtD = inst?.Copy ? MeshHash(inst.Copy) : 0;
            var r = h.Rt.FindChara(k);
            seen.LeftOutActive = 0;
            foreach (var name in f.LeftOut)
                foreach (var smr in r.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.name == name && smr.gameObject.activeInHierarchy) seen.LeftOutActive++;
            var o = ExecuteOptions.From(CommandSource.User);
            o.Label = "Take off";
            var tx = h.Session.Commands.BeginOrJoin("Take off", o);
            if (!tx.IsOpen) return OpResult.Fail(CommandCodes.Busy, "the bus is busy");
            using (tx)
            {
                if (StudioOps.BakeHasDevice)
                {
                    // the capture of this frame against the copy written in this frame (the own route reads the copy: OB5's form)
                    var job = BakeJob.OfChara(r, new BakeOptions { Parts = new List<string> { "clothes" + kind } });
                    try
                    {
                        var b = job.Capture.Bake;
                        int ri = b.Renderers.FindIndex(x => x.Node >= 0 && x.Node < b.Nodes.Count && b.Nodes[x.Node].Name == inst.Smr.name && x.Mesh >= 0);
                        var md = ri >= 0 ? b.Meshes[b.Renderers[ri].Mesh].Data : null;
                        var copy = inst.Copy;
                        bool v = md != null && md.V.SequenceEqual(copy.vertices);
                        bool tri = md != null && md.Idx.Length == copy.subMeshCount && Enumerable.Range(0, copy.subMeshCount).All(s => md.Idx[s].SequenceEqual(copy.GetTriangles(s)));
                        seen.CaptureEqualsCopy = v && tri;
                        seen.CaptureInfo = $"capture renderers {b.Renderers.Count} ({string.Join(", ", b.Renderers.Where(x => x.Node >= 0 && x.Node < b.Nodes.Count).Select(x => b.Nodes[x.Node].Name))}), route {md?.Route}, vertices equal {v}, triangles equal {tri}";
                    }
                    finally { job.Dispose(); }
                    var bm = h.Ops.BakeMake(new[] { k }, new BakeMakeOptions { Parts = new[] { "clothes" + kind }, Centre = true, Hide = false, Store = false, Name = f.Renderers[0] + " (taken off)" },
                                            new ExecuteOptions { Record = HistoryMode.Record, Source = CommandSource.User, Label = "Take off" });
                    if (!bm.Ok) return bm;
                    seen.Item = (bm.Value as BakeMakeResult)?.Items.FirstOrDefault();
                }
                var st = h.Ops.SetClothesStates(new[] { k }, new List<(int, int)> { (kind, 2) }, true, new ExecuteOptions { Record = HistoryMode.Record, Source = CommandSource.User, Label = "Take off" });
                if (!st.Ok) return st;
                var c = tx.Commit();
                if (c.Status == CommandStatus.Error) return OpResult.From(c);
            }
            return OpResult.Success();
        };
    }

    static void Headless_B_TakeOff() => TakeOffProof(false);
    static void Render_B_TakeOff() => TakeOffProof(true);

    static void TakeOffProof(bool graphics)
    {
        Group(graphics ? "OB0g" : "OB0", "the take-off's transaction (R's proof of contract T1-T5): stages A-C, stage D once, one entry, undo and redo, a cancel", () =>
        {
            // R4: headless in both variants (the lead's 05:47); the graphics row keeps the plain one
            foreach (bool panel in graphics ? new[] { false } : Variants)
            {
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            var h = NewHost();
            try
            {
                string he = Hero(h, physics: false);
                Idle(h, he);
                var key = panel ? PanelCloth(h, he, "clothes:top", HeroTopRenderer) : Use(h, he, "clothes:top", ClothPartEntry.ModeStill, HeroTopRenderer);
                if (key == null) continue;
                if (!panel && BakeField(h, he) == null) continue;
                var inst = Inst(h, he, key.Value);
                ulong before = MeshHash(inst.Copy);
                string drapeBefore = BlockOf(h, he).Find(key.Value)?.Drape ?? "-";
                var statesBefore = ClothesStates(h, he);
                int undoBefore = h.Session.Commands.UndoList.Count;
                var openings = h.Part.Openings(he, key.Value);
                Info($"HERO107's top {key.Value.Renderer}: openings {string.Join(", ", openings.Select(o => o.Name + "#" + o.Loop + (o.Main ? "*" : "") + " r " + F(o.Radius, 3) + " limb end " + F(Vector3.Dot(o.LimbEnd - o.Centre, o.Axis), 3)))}; copy {before:x16}");

                // T1-T4: the whole take-off with the throwaway stage D
                var seen = new ProofD();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var run = h.Part.TakeOff(he, new TakeOffBegin { Part = "clothes:top", StageD = ProofStageD(h, he, 0, seen) });
                int frames = h.Until(() => run.Done, 180);
                double secs = sw.Elapsed.TotalSeconds;
                h.Rt.ApplyNow();
                h.Frames(2);
                var res = run.Result;
                Info($"run {(run.ErrorCode == null ? "ok" : run.ErrorCode + " " + run.Error)} after {frames} frames, {F(secs, 2)} s; steps slide {res.SlideSteps}, lift {res.LiftSteps}, fall {res.FallSteps}, settled {res.Settled}, stuck {res.Stuck} {res.StuckAt}, forced {res.Forced} ({string.Join("; ", res.OpeningsForced)}), renderers {string.Join(", ", res.Renderers)}, left out {string.Join(", ", res.LeftOut)}");
                foreach (var row in res.Instances)
                    Info($"  {row.Renderer}: slide {row.Slide} ({string.Join("; ", row.Moves)}), lift {row.Lift}, fall {row.Fall} (mean height {F(row.FallFrom, 3)} -> {F(row.FallTo, 3)}, lowest {F(row.Lowest, 3)}, settled {row.Settled}), forced {row.Forced}");
                Info($"stage D: calls {seen.Calls}, Busy {seen.Busy}, stage {seen.Stage}, FinishSessionNow {seen.FinishNow}, the copy at D {seen.CopyAtD:x16} ({seen.FellVertices} vertices), left-out renderers active during D {seen.LeftOutActive}; {seen.CaptureInfo}; item {seen.Item ?? "none"}");
                var undo = h.Session.Commands.UndoList;
                var statesAfter = ClothesStates(h, he);
                inst = Inst(h, he, key.Value);
                ulong after = inst?.Copy ? MeshHash(inst.Copy) : 0;
                string drapeAfter = BlockOf(h, he).Find(key.Value)?.Drape ?? "-";
                Check("T1-T2: stages A-C ran and stage D was called once in the frame the fall ended, the session busy and at its stage item, FinishSessionNow true (present: the fall moved the garment down by more than 1 unit)" + vt,
                      run.ErrorCode == null && seen.Calls == 1 && seen.Busy == ClothBusy.Session && seen.Stage == "item" && seen.FinishNow && res.FallSteps > 0 && res.Instances.Count == 1 && res.Instances[0].FallFrom - res.Instances[0].FallTo > 1f && seen.CopyAtD != before,
                      $"calls {seen.Calls}, busy {seen.Busy}, stage {seen.Stage}, finish {seen.FinishNow}, copy at D differs from before {seen.CopyAtD != before}");
                Check("T3-T4: one entry «Take off»; the slot off; the instance back to its block (the copy's bits as before, the block's drape unchanged)" + vt,
                      undo.Count == undoBefore + 1 && undo[0].Label == "Take off" && statesAfter[0] == 2 && after == before && drapeAfter == drapeBefore,
                      $"entries {undoBefore} -> {undo.Count} ({(undo.Count > 0 ? undo[0].Label : "-")}), top state {statesBefore[0]} -> {statesAfter[0]}, copy {after:x16} vs {before:x16}, drape {drapeBefore} -> {drapeAfter}");
                if (graphics)
                    Check("OB5 (proof): the capture in stage D's frame equals the copy (vertices, triangles) and the item exists", seen.CaptureEqualsCopy && seen.Item != null && h.Rt.Model.Find(seen.Item) != null, seen.CaptureInfo + "; item " + seen.Item);

                // T5: undo and redo are the bus's
                var u = h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                h.Frames(2);
                var su = ClothesStates(h, he);
                inst = Inst(h, he, key.Value);
                ulong afterUndo = inst?.Copy ? MeshHash(inst.Copy) : 0;
                bool itemGone = seen.Item == null || h.Rt.Model.Find(seen.Item) == null;
                var rd = h.Session.Commands.Redo();
                h.Rt.ApplyNow();
                h.Frames(2);
                var sr = ClothesStates(h, he);
                bool itemBack = seen.Item == null || h.Rt.Model.Find(seen.Item) != null;
                Check("T5 (OU3's form): undo puts the state and the item back in one step (the copy's bits as before), redo makes them again" + vt,
                      u.Ok && su[0] == statesBefore[0] && afterUndo == before && itemGone && rd.Ok && sr[0] == 2 && itemBack,
                      $"undo {u.Code ?? "ok"}: state {su[0]}, copy {afterUndo:x16}, item gone {itemGone}; redo {rd.Code ?? "ok"}: state {sr[0]}, item back {itemBack}");
                Measure($"OB0{vt} HERO107's top: steps {res.SlideSteps} / {res.LiftSteps} / {res.FallSteps}, {F(secs, 2)} s ({frames} frames; {Load()})");

                // T1: a cancel during stage A
                h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                h.Frames(2);
                inst = Inst(h, he, key.Value);
                ulong before2 = MeshHash(inst.Copy);
                int undo2 = h.Session.Commands.UndoList.Count;
                var seen2 = new ProofD();
                var run2 = h.Part.TakeOff(he, new TakeOffBegin { Part = "clothes:top", StageD = ProofStageD(h, he, 0, seen2) });
                h.Until(() => run2.Done || (run2.Result.SlideSteps >= 40), 60);
                int slid = run2.Result.SlideSteps;
                int cancelled = h.Part.CancelSession(he);
                h.Until(() => run2.Done, 10);
                h.Rt.ApplyNow();
                h.Frames(2);
                inst = Inst(h, he, key.Value);
                ulong after2 = MeshHash(inst.Copy);
                Check("T1: a cancel during stage A: no entry, D never called, the copy's bits as before, the state unchanged (present: stage A had stepped)" + vt,
                      slid >= 40 && cancelled == 1 && run2.Done && run2.ErrorCode == ClothPart.Unavailable && run2.Result.Cancelled && seen2.Calls == 0 && h.Session.Commands.UndoList.Count == undo2 && after2 == before2 && ClothesStates(h, he)[0] == statesBefore[0],
                      $"slide steps {slid}, cancelled {cancelled}, run {run2.ErrorCode} {run2.Error}, D calls {seen2.Calls}, entries {undo2} -> {h.Session.Commands.UndoList.Count}, copy {after2:x16} vs {before2:x16}");
            }
            finally { h.Dispose(); }
            }
        });

        if (graphics) return;
        Group("OB10", "(report only) stage A's order on HERO107's top: mainFirst and limbsFirst", () =>
        {
            int ran = 0;
            foreach (bool panel in Variants)
            foreach (var order in new[] { TakeOffPlan.MainFirst, TakeOffPlan.LimbsFirst })
            {
                string vt = panel ? " (" + VariantText(panel) + ")" : "";
                var h = NewHost();
                try
                {
                    string he = Hero(h, physics: false);
                    Idle(h, he);
                    var key = panel ? PanelCloth(h, he, "clothes:top", HeroTopRenderer) : Use(h, he, "clothes:top", ClothPartEntry.ModeStill, HeroTopRenderer);
                    if (key == null || (!panel && BakeField(h, he) == null)) continue;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var run = h.Part.TakeOff(he, new TakeOffBegin { Part = "clothes:top", Order = order, StageD = f => OpResult.Success() });
                    int frames = h.Until(() => run.Done, 180);
                    var res = run.Result;
                    if (run.Done && run.ErrorCode == null) ran++;
                    Info($"{order}{vt}: {(run.ErrorCode ?? "ok")} in {F(sw.Elapsed.TotalSeconds, 2)} s; steps slide {res.SlideSteps}, lift {res.LiftSteps}, fall {res.FallSteps}; stuck {res.Stuck} {res.StuckAt}; forced {res.Forced} ({string.Join("; ", res.OpeningsForced)}); settled {res.Settled}");
                    foreach (var row in res.Instances) Info($"  moves: {string.Join("; ", row.Moves)}; fall mean height {F(row.FallFrom, 3)} -> {F(row.FallTo, 3)}, lowest {F(row.Lowest, 3)}");
                    Measure($"OB10 {order}{vt}: slide {res.SlideSteps}, stuck {res.Stuck}, forced {res.Forced}");
                }
                finally { h.Dispose(); }
            }
            Check("OB10 reported (present: both orders ran in both variants)", ran == 4, $"{ran} of 4 ran without an error code");
        });
    }

    /// <summary>One take-off on BR-Chan with the throwaway stage D (the slot off in one entry); its numbers, the floor and the attachments seen in D.</summary>
    sealed class TakeOffCase
    {
        public TakeOffRun Run;
        public double Secs;
        public float Floor = float.NaN, Lowest = float.NaN, AttachWorst = float.NaN;
        /// <summary>(R-F (e)) The fallen shapes' highest point and how many fallen particles lie within 0.25 units of the worn garment's place (any particle's
        /// position when worn); the floor under them (the scene's mode for the fallen bounds).</summary>
        public float Highest = float.NaN, FloorUnder = float.NaN;
        /// <summary>The strays (in no kept triangle, never drawn) apart: their count and height range (the lead's 05:47 (A): not in the extents).</summary>
        public int Strays;
        public float StrayLowest = float.NaN, StrayHighest = float.NaN;
        public int InWorn = -1;
        /// <summary>(R-F (g)) With the panel's action: the real time (ms from the call) the main band's centre first moved 0.05 and 0.2 units along its path's
        /// direction; -1 when it did not.</summary>
        public double First005 = -1, First02 = -1;
        public int Attachments;
        public float Moved;
        public ulong CopyBefore, CopyAfter;
        public string DrapeBefore, DrapeAfter;
        public int StateBefore = -1, StateAfter = -1, Entries;
        public int Calls;
    }

    static TakeOffCase TakeOffOn(Host h, string k, string part, int kind, List<ClothGarmentKey> keys, int steps = 0, Action<TakeOffRun> during = null, bool action = false)
    {
        var c = new TakeOffCase();
        var inst = Inst(h, k, keys[0]);
        var x0 = Here(h, k, keys[0]);
        // the worn place: every particle of the part's instances where worn, in cells of 0.25
        const float wornReach = 0.25f;
        var worn = new Dictionary<Vector3Int, List<Vector3>>();
        foreach (var wk in keys)
            foreach (var p in Here(h, k, wk))
            {
                var cell = Vector3Int.FloorToInt(p / wornReach);
                if (!worn.TryGetValue(cell, out var l)) worn[cell] = l = new List<Vector3>();
                l.Add(p);
            }
        bool InWornPlace(Vector3 p)
        {
            var cell = Vector3Int.FloorToInt(p / wornReach);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (worn.TryGetValue(cell + new Vector3Int(dx, dy, dz), out var l))
                            foreach (var q in l) if ((q - p).sqrMagnitude < wornReach * wornReach) return true;
            return false;
        }
        c.CopyBefore = MeshHash(inst.Copy);
        c.DrapeBefore = BlockOf(h, k).Find(keys[0])?.Drape ?? "-";
        c.StateBefore = ClothesStates(h, k)[kind];
        int undo0 = h.Session.Commands.UndoList.Count;
        var r = h.Rt.FindChara(k);
        float feet = ClothFloor.FeetOf(r);
        var seen = new ProofD();
        var d = ProofStageD(h, k, kind, seen);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // the panel's «Take off» is an action (16 ms a frame): its first visible motion is timed on the main band (U's OP3 compares)
        var mainBand = action ? h.Part.Openings(k, keys[0])?.FirstOrDefault(o => o.Main) : null;
        Vector3 bandC0 = mainBand == null ? Vector3.zero : mainBand.Particles.Aggregate(Vector3.zero, (acc, q) => acc + x0[q]) / mainBand.Particles.Length;
        sw.Restart();
        c.Run = h.Part.TakeOff(k, new TakeOffBegin
        {
            Part = part, Steps = steps, Action = action,
            StageD = f =>
            {
                c.Calls++;
                // the fallen shapes: their lowest and highest points, the particles still in the worn place, the floor under them and the island
                // attachments' lengths against 1.5 x rest + 0.01
                c.Lowest = float.PositiveInfinity;
                c.Highest = float.NegativeInfinity;
                c.InWorn = 0;
                c.AttachWorst = 0f;
                var fb = new Bounds();
                bool fbSet = false;
                foreach (var key in f.Fell)
                {
                    var i = Inst(h, k, key);
                    var x = i.Sim.State.X;
                    var strayAt = StrayMask(i);
                    for (int p = 0; p < x.Length; p++)
                    {
                        if (InWornPlace(x[p])) c.InWorn++;
                        if (strayAt[p])
                        {
                            c.Strays++;
                            c.StrayLowest = float.IsNaN(c.StrayLowest) ? x[p].y : Math.Min(c.StrayLowest, x[p].y);
                            c.StrayHighest = float.IsNaN(c.StrayHighest) ? x[p].y : Math.Max(c.StrayHighest, x[p].y);
                            continue;
                        }
                        c.Lowest = Math.Min(c.Lowest, x[p].y);
                        c.Highest = Math.Max(c.Highest, x[p].y);
                        if (!fbSet) { fb = new Bounds(x[p], Vector3.zero); fbSet = true; } else fb.Encapsulate(x[p]);
                    }
                    if (key.Equals(keys[0]))
                    {
                        double m = 0;
                        for (int p = 0; p < x.Length && p < x0.Length; p++) m += Vector3.Distance(x[p], x0[p]);
                        c.Moved = (float)(m / Math.Max(1, x.Length));
                    }
                    var g = i.Sim.Graph;
                    if (fbSet)
                    {
                        var fl = new ClothFloor();
                        fl.Build(h.Rt, r, fb, ClothValues.Scene(h.Rt.Model.Cloth).Floor);
                        c.FloorUnder = fl.On && fl.Heights != null && fl.Heights.Length > 0 ? fl.Heights.Max() : feet;
                    }
                    for (int a = 0; a < g.Attach.Length; a++)
                    {
                        float rest = g.AttachRest[a];
                        float len = Unity.Mathematics.math.distance(x[g.Attach[a].x], x[g.Attach[a].y]);
                        c.AttachWorst = Math.Max(c.AttachWorst, len / (1.5f * rest + 0.01f));
                        c.Attachments++;
                    }
                }
                return d(f);
            },
        });
        int frames = h.Until(() =>
        {
            during?.Invoke(c.Run);
            if (mainBand != null && c.First02 < 0 && !c.Run.Done)
            {
                var xn = Here(h, k, keys[0]);
                var cn = mainBand.Particles.Aggregate(Vector3.zero, (acc, q) => acc + xn[q]) / mainBand.Particles.Length;
                float along = Math.Abs(Vector3.Dot(cn - bandC0, mainBand.Axis));
                double ms = sw.Elapsed.TotalMilliseconds;
                if (c.First005 < 0 && along >= 0.05f) c.First005 = ms;
                if (along >= 0.2f) c.First02 = ms;
            }
            return c.Run.Done;
        }, 180);
        c.Secs = sw.Elapsed.TotalSeconds;
        h.Rt.ApplyNow();
        h.Frames(2);
        c.Floor = feet;
        inst = Inst(h, k, keys[0]);
        c.CopyAfter = inst?.Copy ? MeshHash(inst.Copy) : 0;
        c.DrapeAfter = BlockOf(h, k).Find(keys[0])?.Drape ?? "-";
        c.StateAfter = ClothesStates(h, k)[kind];
        c.Entries = h.Session.Commands.UndoList.Count - undo0;
        var res = c.Run.Result;
        Info($"{part}: {(c.Run.ErrorCode == null ? "ok" : c.Run.ErrorCode + " " + c.Run.Error)} in {F(c.Secs, 2)} s ({frames} frames); steps slide {res.SlideSteps}, lift {res.LiftSteps}, fall {res.FallSteps}, settled {res.Settled}, stuck {res.Stuck} {res.StuckAt}, forced {res.Forced} ({string.Join("; ", res.OpeningsForced)}), renderers {string.Join(", ", res.Renderers)}, left out {string.Join(", ", res.LeftOut)}; lowest {F(c.Lowest, 3)} vs the feet's floor {F(c.Floor, 3)}, highest {F(c.Highest, 3)} (the drawn garment; strays apart: {c.Strays}{(c.Strays > 0 ? " y " + F(c.StrayLowest, 3) + " .. " + F(c.StrayHighest, 3) : "")}), fallen particles within 0.25 of the worn place {c.InWorn} (strays included); island attachments {c.Attachments}, worst length / (1.5 rest + 0.01) {F(c.AttachWorst, 3)}; state {c.StateBefore} -> {c.StateAfter}; entries +{c.Entries}; the garment's mean move from where it was worn {F(c.Moved, 3)}");
        foreach (var row in res.Instances)
            Info($"  {row.Renderer}: slide {row.Slide} ({string.Join("; ", row.Moves)}), lift {row.Lift}, fall {row.Fall} (mean height {F(row.FallFrom, 3)} -> {F(row.FallTo, 3)}, lowest {F(row.Lowest, 3)}, settled {row.Settled}), forced {row.Forced}");
        return c;
    }

    /// <summary>
    /// BR-Chan with the part's renderers made cloth (physics and look off, the idle row); with <paramref name="ui"/> as the UI's add places her and the panel
    /// makes cloth (R-F): her root at (0, 10, 0) and the panel's «Make cloth» on the first renderer (masks, avoidOthers, the inner flaps removed when the field
    /// is ready), the others used.
    /// </summary>
    static (Host h, string br, List<ClothGarmentKey> keys) BrChanWith(bool ui, string part, params string[] renderers)
    {
        var h = NewHost();
        string br = BrChan(h, physics: false);
        Idle(h, br);
        var keys = new List<ClothGarmentKey>();
        if (ui)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                var ki = PanelCloth(h, br, part, renderers[i], i == 0);
                if (ki == null) return (h, br, null);
                keys.Add(ki.Value);
            }
            return (h, br, keys);
        }
        foreach (var r in renderers)
        {
            var k = Use(h, br, part, ClothPartEntry.ModeStill, r);
            if (k == null) return (h, br, null);
            keys.Add(k.Value);
        }
        if (BakeField(h, br) == null) return (h, br, null);
        return (h, br, keys);
    }

    static void Headless_D_TakeOffRows()
    {
        // OB1 (her bottom) and OB1T (her top, R-F (d)): at the origin with the fixture's use, and as the UI places and makes it (root (0, 10, 0), «Make cloth»)
        foreach (var (id, part, renderer, kind, what) in new[] { ("OB1", "clothes:bottom", BottomRenderer, 1, "bottom"), ("OB1T", "clothes:top", TopRenderer, 0, "top") })
            Group(id, $"cloth.takeoff of BR-Chan's {what} headless (the throwaway stage D: the slot off in one entry), at the origin and as the UI places and makes it", () =>
            {
                foreach (bool ui in new[] { false, true })
                {
                    var (h, br, keys) = BrChanWith(ui, part, renderer);
                    try
                    {
                        if (keys == null) continue;
                        string place = ui ? "root (0, 10, 0), «Make cloth»" : "root at the origin";
                        var c = TakeOffOn(h, br, part, kind, keys, 0, null, ui);
                        var res = c.Run.Result;
                        float fell = res.Instances.Count > 0 ? res.Instances[0].FallFrom - res.Instances[0].FallTo : 0f;
                        if (ui) Measure($"{id} BR-Chan's {what} (the panel's action, 16 ms a frame): the main band moved 0.05 at {F(c.First005, 0)} ms and 0.2 at {F(c.First02, 0)} ms, the end at {F(c.Secs * 1000.0, 0)} ms (headless Editor)");
                        float fwd = res.Instances.Count > 0 ? res.Instances[0].AsideForward : 0f;
                        Check($"{id} ({place}; the lead's terms of 03:51): stage A <= 1200, forced 0, the fall ends <= 300 steps with the lowest point within 0.03 of the floor, the slot off, the drape before bit-equal, island attachments within 1.5 x rest + 0.01, one entry (present: the garment moved >= 2.5 forward in stage B)",
                              c.Run.ErrorCode == null && res.SlideSteps <= 1200 && res.Forced == 0 && res.FallSteps <= 300 && Math.Abs(c.Lowest - c.Floor) <= 0.03f && c.StateAfter == 2 && c.CopyAfter == c.CopyBefore && c.DrapeAfter == c.DrapeBefore && c.AttachWorst <= 1f && c.Entries == 1 && fwd >= 2.5f,
                              $"slide {res.SlideSteps}, forced {res.Forced} ({string.Join("; ", res.OpeningsForced)}), fall {res.FallSteps}, lowest {F(c.Lowest, 3)} vs floor {F(c.Floor, 3)}, state {c.StateAfter}, copy same {c.CopyAfter == c.CopyBefore}, attachments worst {F(c.AttachWorst, 3)} of {c.Attachments}, entries {c.Entries}; stage B forward {F(fwd, 3)}; the fall's own drop {F(fell, 3)}; moved from where it was worn {F(c.Moved, 3)}");
                        Check($"{id} ({place}; R-F (e)): after the fall the garment's highest point is not more than 2.5 above the floor under it, and no particle lies within 0.25 of the worn garment's place",
                              c.Run.ErrorCode == null && c.Highest - c.FloorUnder <= 2.5f && c.InWorn == 0,
                              $"highest {F(c.Highest, 3)}, the floor under it {F(c.FloorUnder, 3)} ({F(c.Highest - c.FloorUnder, 3)} above), in the worn place {c.InWorn}");
                        Measure($"{id} BR-Chan's {what} ({place}): steps {res.SlideSteps} / {res.LiftSteps} / {res.FallSteps}, {F(c.Secs, 2)} s (Editor)");
                    }
                    finally { h.Dispose(); }
                }
            });

        Group("OB2", "forced: the same with a stage A cap of 60 steps: forced > 0 and named; the removal still ends", () =>
        {
            foreach (bool panel in Variants)
            {
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
            try
            {
                if (keys == null) continue;
                var c = TakeOffOn(h, br, "clothes:bottom", 1, keys, steps: 60);
                var res = c.Run.Result;
                Check($"OB2{vt}: forced > 0, the openings named, the removal ended (the slot off)", c.Run.ErrorCode == null && res.SlideSteps <= 60 && res.Forced > 0 && res.OpeningsForced.Count > 0 && c.StateAfter == 2,
                      $"slide {res.SlideSteps}, forced {res.Forced} ({string.Join("; ", res.OpeningsForced)}), state {c.StateAfter}");
            }
            finally { h.Dispose(); }
            }
            // host-free: the finding's text with and without a classified opening
            var noOpening = new TakeOffResult { Forced = 12 };
            noOpening.Renderers.Add("r0");
            var withOpening = new TakeOffResult { Forced = 12 };
            withOpening.OpeningsForced.Add("r0: waist");
            string wNone = HS2Next.App.Commands.UndressCommands.TakeOffForcedWarning(noOpening), wOne = HS2Next.App.Commands.UndressCommands.TakeOffForcedWarning(withOpening);
            Check("OB2: cloth.takeoffForced names the renderers when no opening was classified, the openings otherwise",
                  wNone.Contains("r0") && !wNone.Contains("out of )") && wOne.EndsWith("(the limb had not come out of r0: waist)"), wNone + " | " + wOne);
        });

        Group("OB3", "a cancel during stage A: no entry, the drape bit-equal, the state unchanged (present: stage A had moved >= 0.5)", () =>
        {
            foreach (bool panel in Variants)
            {
            var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            try
            {
                if (keys == null) continue;
                var inst = Inst(h, br, keys[0]);
                ulong before = MeshHash(inst.Copy);
                int undo0 = h.Session.Commands.UndoList.Count;
                int calls = 0;
                var run = h.Part.TakeOff(br, new TakeOffBegin { Part = "clothes:bottom", StageD = f => { calls++; return OpResult.Success(); } });
                // stage A's ring moved >= 0.5 units: 10 stages of 0.05 (40 steps) and more
                h.Until(() => run.Done || run.Result.SlideSteps >= 60, 60);
                int slid = run.Result.SlideSteps;
                var x = Here(h, br, keys[0]);
                int cancelled = h.Part.CancelSession(br);
                h.Until(() => run.Done, 10);
                h.Rt.ApplyNow();
                h.Frames(2);
                inst = Inst(h, br, keys[0]);
                ulong after = MeshHash(inst.Copy);
                var y0 = Here(h, br, keys[0]);
                float moved = 0f;
                for (int i = 0; i < x.Length && i < y0.Length; i++) moved = Math.Max(moved, Vector3.Distance(x[i], y0[i]));
                Check($"OB3{vt}: no entry, D never called, the copy's bits as before, the state on", slid >= 60 && moved >= 0.5f && cancelled == 1 && run.ErrorCode == ClothPart.Unavailable && calls == 0 && h.Session.Commands.UndoList.Count == undo0 && after == before && ClothesStates(h, br)[1] == 0,
                      $"slide steps {slid}, moved at the cancel (largest particle) {F(moved, 3)}, cancelled {cancelled}, run {run.ErrorCode}, D calls {calls}, copy {after:x16} vs {before:x16}");
            }
            finally { h.Dispose(); }
            }
        });

        Group("OB9", "BR-Chan's boots taken off: no main, each leg opening slid along its own path, the removal ends; forced printed", () =>
        {
            foreach (bool panel in Variants)
            {
            var h = NewHost();
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            try
            {
                string br = BrChan(h, physics: false);
                Idle(h, br);
                var keys = new List<ClothGarmentKey>();
                var k1 = panel ? PanelCloth(h, br, "clothes:shoes", "cf_shoes_himoboots") : Use(h, br, "clothes:shoes", ClothPartEntry.ModeStill, "cf_shoes_himoboots");
                if (k1 == null || BakeField(h, br) == null) continue;
                keys.Add(k1.Value);
                var rows = h.Part.Openings(br, k1.Value);
                Info($"the boots' openings: {string.Join(", ", rows.Select(o => o.Name + (o.Kind == ClothOpeningKinds.Band ? "[band]" : "#" + o.Loop) + (o.Main ? "*" : "") + "/" + o.Hold + " remaining " + F(o.Remaining, 3)))}");
                var c = TakeOffOn(h, br, "clothes:shoes", 7, keys);
                var res = c.Run.Result;
                Check($"OB9{vt}: no main, the legs slid, the removal ended (the slot off); left out names the boots' other renderer (present: the legs listed)",
                      rows.Count(o => o.Name == ClothOpeningNames.LegL || o.Name == ClothOpeningNames.LegR) == 2 && !rows.Any(o => o.Main) && c.Run.ErrorCode == null && c.StateAfter == 2,
                      $"openings {rows.Count}, slide {res.SlideSteps}, forced {res.Forced}, left out {string.Join(", ", res.LeftOut)}, state {c.StateAfter}");
            }
            finally { h.Dispose(); }
            }
        });

        Group("OB11", "a part with two active cloth renderers (BR-Chan's top's upper and lower halves): both fall in the one session; with one of them cloth the other is left out", () =>
        {
            foreach (bool panel in Variants)
            {
            string vt = panel ? " (" + VariantText(panel) + ")" : "";
            var (h, br, keys) = BrChanWith(panel, "clothes:top", TopRenderer, "o_top_h2main_2_b_a");
            try
            {
                if (keys == null) continue;
                var c = TakeOffOn(h, br, "clothes:top", 0, keys);
                var res = c.Run.Result;
                Check($"OB11{vt}: both renderers fell (one session, one entry), none left out", c.Run.ErrorCode == null && res.Renderers.Count == 2 && res.LeftOut.Count == 0 && c.Entries == 1 && c.StateAfter == 2,
                      $"renderers {string.Join(", ", res.Renderers)}, left out {string.Join(", ", res.LeftOut)}, entries {c.Entries}; per instance steps {string.Join("; ", res.Instances.Select(i => i.Renderer + " " + i.Slide + "/" + i.Lift + "/" + i.Fall))}");
                Measure($"OB11{vt} BR-Chan's top part: steps {res.SlideSteps} / {res.LiftSteps} / {res.FallSteps}, {F(c.Secs, 2)} s (Editor)");
            }
            finally { h.Dispose(); }
            var (h2, br2, keys2) = BrChanWith(panel, "clothes:top", TopRenderer);
            try
            {
                if (keys2 == null) continue;
                var c = TakeOffOn(h2, br2, "clothes:top", 0, keys2);
                var res = c.Run.Result;
                Check($"OB11{vt}: with the upper half cloth only, the lower half is left out (it does not fall)", c.Run.ErrorCode == null && res.Renderers.Count == 1 && res.LeftOut.Contains("o_top_h2main_2_b_a"),
                      $"renderers {string.Join(", ", res.Renderers)}, left out {string.Join(", ", res.LeftOut)}");
            }
            finally { h2.Dispose(); }
            }
        });

        Group("OB12", "the bake part of an accessory behind an empty card slot: acc<build slot>, not acc<list index>", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h, physics: false);
                Idle(h, br);
                var ids = StudioOps.AccessoryIdsOf(h.Rt.Model.Find(br));
                if (!Check("present: BR-Chan wears an accessory", ids != null && ids.Count > 0)) return;
                string id = ids[0];
                var free = StudioOps.AccessorySlotsOf(h.Rt.Model.Find(br))?.FreeSlots().Where(s => s > 0 && s < AccessorySlotRule.BaseSlots).ToList();
                if (!Check("present: a free slot of 1..19", free != null && free.Count > 0)) return;
                int slot = free.Max();
                var mv = h.Ops.MoveAccessoryToSlot(br, id, slot, ExecuteOptions.From(CommandSource.User));
                h.Rt.ApplyNow();
                h.Frames(2);
                var n = h.Rt.Model.Find(br);
                var c = h.Rt.FindChara(br);
                if (!Check("present: the first accessory of the list stands in build slot " + slot + " (> 0), the character built again",
                           mv.Ok && StudioOps.AccessoryIdsOf(n)[0] == id && StudioOps.AccessorySlotOf(n, id) == slot && c != null && c.State == RealizationState.Built,
                           $"move {mv.Code ?? "ok"}, slot {StudioOps.AccessorySlotOf(n, id)}, state {c?.State}")) return;
                var m = typeof(StudioOps).GetMethod("UndressBakePart", BindingFlags.Instance | BindingFlags.NonPublic);
                string part = (string)m.Invoke(h.Ops, new object[] { br, ClothPartKeys.AccessoryPrefix + id });
                string want = "acc" + slot;
                Check("OB12: the bake part is acc<build slot>, not acc<list index>", part == want, $"{part} (want {want}, list index 0)");
                var ctx = c.Context;
                // the id's build slot in the character's current slot table (the edit context's: a list edit replaces it, while
                // ctx.Input.Slots stays the table of the last full build)
                int built = HS2Next.Chara.Edit.AccessoryReport.SlotOfAccessory(ctx, id);
                var obj = ctx?.AccessoryObject(built);
                var roots = BakeCapture.PartRoots(ctx);
                Check("OB12: the bake's part list holds that key with the accessory's object", obj != null && roots.Any(p => p.Key == part && p.Root == obj),
                      $"object {(obj ? obj.name : "none")} (build slot {built}); parts {string.Join(", ", roots.Select(p => p.Key))}");
            }
            finally { h.Dispose(); }
        });
    }

    /// <summary>
    /// OB7 (its headless part): BR-Chan's bottom taken off with `at` above a box obstacle beside her: its lowest point within 0.05 of the box's top (present: the
    /// drop >= 2 units); the map's part (illusion.hs2#10) needs a loaded map and the item, a graphics row's (not run here).
    /// </summary>
    static void Headless_D2_Landing()
    {
        Group("OB7", "the landing, headless part: BR-Chan's bottom dropped with `at` above a box obstacle: its lowest point within 0.05 of the box's top (present: the drop >= 2); the map's part is a graphics row's", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                string vt = panel ? " (" + VariantText(panel) + ")" : "";
                try
                {
                    if (keys == null) continue;
                    var r = h.Rt.FindChara(br);
                    float feet = ClothFloor.FeetOf(r);
                    var hips = r.Context.BodyBones["cf_J_Hips"];
                    var fwd = Vector3.ProjectOnPlane(r.Root.transform.forward, Vector3.up).normalized;
                    // the box: 6 x 0.5 x 6 units, 7 units in front of her hips, its top 1 unit above the feet's floor
                    float top = feet + 1f;
                    var centre = new Vector3(hips.position.x, top - 0.25f, hips.position.z) + fwd * 7f;
                    if (BoxObstacle(h, centre, new Vector3(6f, 0.5f, 6f)) == null) continue;
                    if (BakeField(h, br) == null) continue;
                    var at = new Vector3(centre.x, top + 3f, centre.z);
                    var x0 = Here(h, br, keys[0]);
                    var stray = StrayMask(Inst(h, br, keys[0]));
                    float lowest = float.NaN;
                    int calls = 0;
                    var run = h.Part.TakeOff(br, new TakeOffBegin
                    {
                        Part = "clothes:bottom", At = at,
                        StageD = f =>
                        {
                            calls++;
                            var x = Inst(h, br, keys[0]).Sim.State.X;
                            lowest = float.PositiveInfinity;
                            for (int p = 0; p < x.Length; p++) if (!stray[p]) lowest = Math.Min(lowest, x[p].y);
                            return OpResult.Success();
                        },
                    });
                    h.Until(() => run.Done, 180);
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var res = run.Result;
                    var row = res.Instances.FirstOrDefault();
                    float drop = row != null ? row.FallFrom - row.FallTo : 0f;
                    Check($"OB7{vt}: dropped with `at` above a box: its lowest point within 0.05 of the box's top (present: the drop >= 2)",
                          run.ErrorCode == null && calls == 1 && Math.Abs(lowest - top) <= 0.05f && drop >= 2f,
                          $"{run.ErrorCode ?? "ok"} {run.Error}; lowest {F(lowest, 4)} vs the box's top {F(top, 4)} ({F(lowest - top, 4)}), the fall's drop {F(drop, 3)}, steps {res.SlideSteps} / {res.LiftSteps} / {res.FallSteps}, settled {res.Settled}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
