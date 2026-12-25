// ClothTest: the lifecycle of instances (EL1-EL8), the instance findings (EL10), repeatability from the saved block (EK7), another writer's mesh (ER5; during a settle ER5s), other characters (EC10) and the
// stage lists of characters without cloth (EO1).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothTest
{
    const string P50Bottom = "MCM_ConstanceFE3H_Outfit#1", P90Suit = "Cybor#0";

    static string Sha(Unity.Collections.NativeArray<float3> x)
    {
        var b = new byte[x.Length * 12];
        for (int i = 0; i < x.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(x[i].x), 0, b, 12 * i, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(x[i].y), 0, b, 12 * i + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(x[i].z), 0, b, 12 * i + 8, 4);
        }
        using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").Substring(0, 16);
    }

    static void Dress(Host h, string k, string item)
    {
        var op = new StudioOps(h.Rt).ChangeItem(new[] { k }, "appearance.coord.clothes.bottom.item", item);
        if (op == null || !op.Ok) Check("the bottom " + item + " dressed", false, op?.Code + " " + op?.Message);
        h.Rt.ApplyNow();
        h.Frames(3);
    }

    static void Headless_D_Life()
    {
        if (!(Want("EL1") || Want("EL2") || Want("EL4") || Want("EL5") || Want("EL6") || Want("EL7") || Want("EL8") || Want("EL10") || Want("ER5") || Want("EO1"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            string br = BrChan(h);
            Idle(h, br);
            var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
            if (top == null) return;
            SettleNow(h, br, new[] { top.Value }, 30, ExecuteOptions.NotRecorded);
            h.Rt.ApplyNow();
            var topInst = Inst(h, br, top.Value);
            ulong draped = MeshHash(topInst.Copy);
            var topSmr = topInst.Smr;
            var topSource = topInst.Source;

            Group("EL7", "the Studio default pose and the thumbnails suspend (source meshes drawn), the resume restores (copies drawn), bit for bit", () =>
            {
                var r = h.Rt.FindChara(br);
                var copy = topSmr.sharedMesh;
                bool differs = MeshHash(copy) != MeshHash(topSource);
                var handle = CharaPoseDrivers.SuspendAll(r.Root);
                bool src = ReferenceEquals(topSmr.sharedMesh, topSource);
                handle?.Dispose();
                bool back = ReferenceEquals(topSmr.sharedMesh, copy) && MeshHash(copy) == draped;
                Check("suspended: the source mesh is drawn; resumed: the copy again, bit for bit (present: the drape differs from the source " + differs + ")", handle != null && src && back && differs,
                      $"handle {(handle != null)}, source while suspended {src}, copy after {back}");
            });

            Group("EL8", "the Maker's edits of the character (the Edit tab): the instances stay", () =>
            {
                var i0 = Inst(h, br, top.Value);
                h.Ok(new { cmd = "chara.edit.swatch", key = br, path = "chara.body.skin.color", @ref = "illusion.hs2#3" }, "a Maker edit: the skin colour");
                h.Frames(3);
                h.Rt.ApplyNow();
                var i1 = Inst(h, br, top.Value);
                Check("after a Maker edit the instance is the same one with its drape", i1 != null && ReferenceEquals(i0, i1) && MeshHash(i1.Copy) == draped && ReferenceEquals(topSmr.sharedMesh, i1.Copy),
                      $"same instance {ReferenceEquals(i0, i1)}, drape {(i1 != null && MeshHash(i1.Copy) == draped)}");
            });

            Group("EL4", "half and off states: the hidden renderer's instance sleeps and keeps its drape", () =>
            {
                h.Ok(new { cmd = "chara.clothes", key = br, states = new { top = 2 } }, "top off");
                h.Frames(3);
                var i = Inst(h, br, top.Value);
                bool sleeping = i != null && i.Sleeping;
                h.Ok(new { cmd = "chara.clothes", key = br, states = new { top = 0 } }, "top on");
                h.Frames(3);
                i = Inst(h, br, top.Value);
                Check("off: the instance sleeps and keeps its drape; on: the drape is drawn as before", sleeping && i != null && !i.Sleeping && MeshHash(i.Copy) == draped,
                      $"sleeping {sleeping}, instance after {(i != null)}, drape kept {(i != null && MeshHash(i.Copy) == draped)}");
            });

            Group("EL6", "hide: a still instance does nothing, a live one goes on", () =>
            {
                h.Ok(new { cmd = "obj.visible", key = br, visible = false, undo = false }, "hidden");
                h.Frames(5);
                var i = Inst(h, br, top.Value);
                Check("a hidden character's still drape is kept", i != null && MeshHash(i.Copy) == draped);
                Edit(h, br, b => ClothEdits.SetMode(b.Find(top.Value), ClothPartEntry.ModeLive, out _));
                h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 0, no = 0, time = 0.5f, speed = 1f }, "the idle row running");
                i = Inst(h, br, top.Value);
                long w0 = i.PortWrites;
                h.Frames(10);
                Check("a hidden character's live instance goes on solving and writing", i.PortWrites - w0 >= 10, $"port writes {i.PortWrites - w0} in 10 frames");
                h.Ok(new { cmd = "obj.visible", key = br, visible = true, undo = false }, "shown");
                Edit(h, br, b => ClothEdits.SetMode(b.Find(top.Value), ClothPartEntry.ModeStill, out _));
                var j = Inst(h, br, top.Value);
                Check("back to still: the copy is the drape again, as a load writes it", j != null && MeshHash(j.Copy) == draped,
                      j == null ? "no instance" : "same drape " + (MeshHash(j.Copy) == draped));
                Idle(h, br);
            });

            Group("EL10", "instance findings: a missing drape blob gives cloth.blobMissing; an apply without a rebuild and a rebuild keep it, once", () =>
            {
                var i = Inst(h, br, top.Value);
                if (i == null) { Check("the top's instance", false, "none"); return; }
                int Missing() => i.Findings.Count(f => f.StartsWith(ClothFindings.BlobMissing, StringComparison.Ordinal));
                // the entry as the instance takes it, its drape naming a blob the scene does not hold (the edit command refuses such a block)
                var e = BlockOf(h, br).Clone().Find(top.Value);
                e.Drape = "cloth.el10.missing";
                i.Apply(e);
                int built = Missing();
                i.Apply(e);
                int again = Missing();
                i.Rebuild();
                int rebuilt = Missing();
                Check("cloth.blobMissing once after the build, after an apply without a rebuild and after a rebuild", built == 1 && again == 1 && rebuilt == 1,
                      $"build {built}, apply {again}, rebuild {rebuilt}: {string.Join(" | ", i.Findings)}");
                i.Apply(BlockOf(h, br).Find(top.Value));
                Check("the entry's drape again: the copy is the drape, no finding of the missing blob", MeshHash(i.Copy) == draped && Missing() == 0,
                      $"same drape {MeshHash(i.Copy) == draped}, blobMissing {Missing()}");
            });

            Group("ER5", "another writer swaps the mesh: the same vertex count is adopted with the drape; another count drops the instance (cloth.meshChanged)", () =>
            {
                var i = Inst(h, br, top.Value);
                var other = UnityEngine.Object.Instantiate(i.Source);
                topSmr.sharedMesh = other;
                h.Part.CharaState(br).AfterFlush(false);
                i = Inst(h, br, top.Value);
                bool adopted = i != null && ReferenceEquals(i.Source, other) && ClothMeshes.IsOwned(topSmr.sharedMesh) && MeshHash(topSmr.sharedMesh) == draped;
                Check("the swap happened and a mesh of the same vertex count became the source, the drape kept bit for bit", adopted && i.Adopted == 1,
                      $"instance {(i != null)}, source = the new mesh {(i != null && ReferenceEquals(i.Source, other))}, drape kept {(MeshHash(topSmr.sharedMesh) == draped)}");
                var small = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
                topSmr.sharedMesh = small;
                h.Part.CharaState(br).AfterFlush(false);
                var gone = Inst(h, br, top.Value);
                var c = h.Part.CharaState(br);
                string why = c.Refused.TryGetValue(top.Value, out var w) ? w : null;
                Check("a mesh of another vertex count drops the instance with cloth.meshChanged", gone == null && why != null && why.StartsWith(ClothFindings.MeshChanged, StringComparison.Ordinal), why ?? "no finding");
                // the garment as dressed again: a rebuild of the character
                UnityEngine.Object.DestroyImmediate(small);
                topSmr.sharedMesh = other;
            });

            Group("EL2", "chara.change: instances rebuilt on the new bones, drapes applied", () =>
            {
                h.Ok(new { cmd = "chara.change", key = br, path = femaleRel, sex = "female" }, "chara.change to the same card");
                Idle(h, br);
                h.Rt.ApplyNow();
                var i = Inst(h, br, top.Value);
                var e = BlockOf(h, br).Find(top.Value);
                bool rebuilt = i != null && i.Smr != topSmr && e?.Drape != null;
                ulong now = i != null ? MeshHash(i.Copy) : 0;
                Check("the instance was rebuilt on the new character with its drape (bind space, bit for bit)", rebuilt && now == draped, $"rebuilt {rebuilt}, drape {e?.Drape ?? "null"}, same mesh {now == draped}");
                if (i != null) { topSmr = i.Smr; topSource = i.Source; }
            });

            Group("EL1", "a clothes swap of an opted-in part: instance gone, entry inactive; swap back: the instance again with its drape", () =>
            {
                Dress(h, br, P50Bottom);
                var bottom = Use(h, br, "clothes:bottom", ClothPartEntry.ModeStill);
                if (bottom == null) return;
                SettleNow(h, br, new[] { bottom.Value }, 20, ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                var bi = Inst(h, br, bottom.Value);
                ulong bDrape = MeshHash(bi.Copy);
                var bCopy = bi.Copy;
                Dress(h, br, P90Suit);
                var gone = Inst(h, br, bottom.Value);
                var e = BlockOf(h, br).Find(bottom.Value);
                bool worn = h.Part.Worn(br).Any(p => p.Renderers.Any(w => w.Key.Equals(bottom.Value)));
                Check("after the swap the instance is gone, its copy destroyed, its entry kept and inactive", gone == null && !bCopy && e != null && !worn,
                      $"instance {(gone != null)}, copy destroyed {!bCopy}, entry {(e != null)}, still worn {worn}");
                Dress(h, br, P50Bottom);
                var back = Inst(h, br, bottom.Value);
                Check("after the swap back the instance is there again with its drape, bit for bit", back != null && MeshHash(back.Copy) == bDrape, back == null ? "no instance" : "same drape " + (MeshHash(back.Copy) == bDrape));
                Unuse(h, br, "clothes:bottom");
            });

            Group("EL5", "node delete and undo; scene new and load", () =>
            {
                h.Ok(new { cmd = "delete", key = br }, "delete");
                h.Frames(2);
                var c = h.Part.CharaState(br);
                bool asleep = c != null && c.Buried && c.Instances.All(i => i.Sleeping);
                h.Ok(new { cmd = "undo" }, "undo the delete");
                h.Frames(2);
                var i2 = Inst(h, br, top.Value);
                Check("deleted: the instances sleep in the graveyard; undo: they are back as they were", asleep && i2 != null && !i2.Sleeping && MeshHash(i2.Copy) == draped,
                      $"asleep {asleep}, back {(i2 != null && MeshHash(i2.Copy) == draped)}");
                string path = (string)h.Ok(new { cmd = "scene.save", name = "cloth_el5", overwrite = true, thumb = "placeholder", clock = "2026-11-10T00:00:00Z" }, "save")["path"];
                h.Ok(new { cmd = "scene.new" }, "scene.new");
                h.Frames(2);
                bool cleared = h.Part.CharaCount == 0 && !h.Part.Active;
                h.Ok(new { cmd = "scene.load", path }, "scene.load");
                h.Frames(3);
                h.Rt.ApplyNow();
                string k2 = h.Rt.Charas().FirstOrDefault()?.NodeId;
                var i3 = k2 != null ? Inst(h, k2, top.Value) : null;
                Check("scene new clears every instance (the part idle again); a load builds them from the blocks with their drapes", cleared && i3 != null && MeshHash(i3.Copy) == draped,
                      $"cleared {cleared}, loaded instance {(i3 != null)}, same drape {(i3 != null && MeshHash(i3.Copy) == draped)}");
                br = k2;
            });

            Group("EO1", "the stage lists of characters without cloth hold no cloth.* and no jumps.* stage (the targets and a sample of 20 cards)", () =>
            {
                h.Ok(new { cmd = "scene.new" }, "scene.new");
                var cards = MakerCoreTest.SampleCards(20);
                int n = 0, bad = 0, total = 0;
                var lengths = new List<int>();
                foreach (var card in cards)
                {
                    var add = h.Rt.Ops.AddCharaFromCard(card);
                    if (add == null || !add.Ok) continue;
                    h.Rt.ApplyNow();
                    string k = add.NewId;
                    h.Frames(1);
                    var cr = h.Rt.FindChara(k);
                    if (cr?.Motion == null) continue;
                    n++;
                    var l = cr.Motion.Stages;
                    total += l.Count;
                    lengths.Add(l.Count);
                    if (l.Any(s => s.Name.StartsWith("cloth.", StringComparison.Ordinal) || s.Name.StartsWith("jumps.", StringComparison.Ordinal))) bad++;
                    h.Ok(new { cmd = "delete", key = k, undo = false }, "delete");
                }
                Info("stage list lengths: " + string.Join(" ", lengths));
                Check($"no character of the sample has a cloth.* or jumps.* stage, the part stays idle (present: {n} characters, {total} stages)", n > 0 && bad == 0 && !h.Part.Active, $"{bad} with one, part active {h.Part.Active}");
            });
        }
        finally { h.Dispose(); }
    }

    static void Headless_D2_SwapInSettle()
    {
        if (!Want("ER5s")) return;
        var h = NewHost();
        int frameMs = ClothPart.SettleFrameMs;
        ClothPart.SettleFrameMs = 200;
        Mesh other = null, small = null;
        try
        {
            string br = BrChan(h);
            Idle(h, br);
            var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
            if (top == null) return;
            SettleNow(h, br, new[] { top.Value }, 30, ExecuteOptions.NotRecorded);   // bakes the field the settles below take
            h.Rt.ApplyNow();
            var c = h.Part.CharaState(br);
            var topSmr = Inst(h, br, top.Value).Smr;
            var source0 = Inst(h, br, top.Value).Source;
            // a settle from the undraped garment over many frames: 2 ms a frame. It begins only when its field is ready: a bake of the request's
            // pose runs on worker threads for some hundred ms of real time, which a loop of headless frames does not wait for, so the wait is by
            // real time; then one frame of steps more
            ClothRun Running()
            {
                if (BlockOf(h, br).Find(top.Value)?.Drape != null) Edit(h, br, b => { ClothEdits.Reset(b.Find(top.Value)); return null; });
                ClothPart.SettleFrameMs = 2;
                var run = h.Part.Settle(br, new[] { top.Value }, 600, ExecuteOptions.NotRecorded);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (!run.Done && !c.SettleBegun && sw.Elapsed.TotalMilliseconds < 120000) { h.Frames(1); if (!c.SettleBegun) System.Threading.Thread.Sleep(1); }
                h.Frames(1);
                return run;
            }

            Group("ER5s", "another writer swaps the mesh during a multi-frame settle: the settle is cancelled (unavailable), then the mesh is adopted or the instance dropped as ER5", () =>
            {
                var run = Running();
                bool running = !run.Done && c.SettleBegun;
                var i = Inst(h, br, top.Value);
                other = UnityEngine.Object.Instantiate(i.Source);
                topSmr.sharedMesh = other;
                Exception thrown = null;
                try { for (int f = 0; f < 50 && !run.Done; f++) h.Frames(1); }
                catch (Exception e) { thrown = e; }
                i = Inst(h, br, top.Value);
                Check($"a same-count swap during a settle cancels it (unavailable), no exception, the mesh adopted (present: the settle ran at the swap {running})",
                      running && thrown == null && run.Done && run.ErrorCode == ClothPart.Unavailable && !c.IsSettling && i != null && i.Adopted == 1 && i.Sim != null && ReferenceEquals(i.Source, other),
                      $"exception {thrown?.GetType().Name ?? "none"}, done {run.Done}, {Res(run)}, settling {c.IsSettling}, adopted {i?.Adopted}, sim {(i?.Sim != null)}");

                var run2 = Running();
                bool running2 = !run2.Done && c.SettleBegun;
                small = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
                topSmr.sharedMesh = small;
                thrown = null;
                try
                {
                    c.AfterFlush(false);
                    for (int f = 0; f < 50 && !run2.Done; f++) h.Frames(1);
                }
                catch (Exception e) { thrown = e; }
                var gone = Inst(h, br, top.Value);
                string why = c.Refused.TryGetValue(top.Value, out var w) ? w : null;
                Check($"another-count swap during a settle cancels it (unavailable), no exception, then drops the instance (cloth.meshChanged) (present: the settle ran at the swap {running2})",
                      running2 && thrown == null && run2.Done && run2.ErrorCode == ClothPart.Unavailable && !c.IsSettling && gone == null && why != null && why.StartsWith(ClothFindings.MeshChanged, StringComparison.Ordinal),
                      $"exception {thrown?.GetType().Name ?? "none"}, done {run2.Done}, {Res(run2)}, settling {c.IsSettling}, instance {(gone != null)}, {why ?? "no finding"}");
                topSmr.sharedMesh = source0;
            });
        }
        finally
        {
            ClothPart.SettleFrameMs = frameMs;
            h.Dispose();
            if (small) UnityEngine.Object.DestroyImmediate(small);
            if (other) UnityEngine.Object.DestroyImmediate(other);
        }
    }

    static void Headless_E_Repeat()
    {
        if (!(Want("EK7") || Want("EC10"))) return;
        var h = NewHost();
        ClothPart.SettleFrameMs = 200;
        try
        {
            Group("EK7", "an instance rebuilt from its saved block gives the same next 600 live steps", () =>
            {
                string br = BrChan(h);
                Idle(h, br);
                h.Ok(new { cmd = "chara.motion", key = br, paused = true }, "her motion paused (no live step before the run)");
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeLive, TopRenderer);
                if (top == null) return;
                string path = (string)h.Ok(new { cmd = "scene.save", name = "cloth_ek7", overwrite = true, thumb = "placeholder", clock = "2026-11-10T00:00:00Z" }, "save")["path"];
                var runs = new List<List<string>>();
                int moved = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    h.Ok(new { cmd = "scene.load", path }, "load " + (pass + 1));
                    h.Rt.ApplyNow();
                    string k = h.Rt.Charas().First().NodeId;
                    h.Ok(new { cmd = "scene.pause", paused = true }, "pause");
                    h.Ok(new { cmd = "chara.motion", key = k, paused = false }, "her motion runs");
                    var i = Inst(h, k, top.Value);
                    var start = i.Sim.State.X.ToArray();
                    var shas = new List<string>();
                    for (int s = 0; s < 6; s++)
                    {
                        h.Rt.Step(100, Dt);
                        i = Inst(h, k, top.Value);
                        shas.Add(Sha(i.Sim.State.X));
                    }
                    if (pass == 0)
                    {
                        var x = i.Sim.State.X;
                        for (int q = 0; q < x.Length; q++) if (math.distance(x[q], start[q]) > 0.01f) moved++;
                    }
                    runs.Add(shas);
                    Info($"pass {pass + 1}: " + string.Join(" ", shas));
                }
                Check($"two instances built from the saved block give the same particles after every 100 of 600 live frames (present: {moved} particles moved > 0.01)",
                      runs[0].SequenceEqual(runs[1]) && moved >= 100, moved + " moved");
                h.Ok(new { cmd = "scene.new" }, "scene.new");
            });

            Group("EC10", "other characters: HERO107 overlapping BR-Chan's garment pushes it in a settle; with others false it does not", () =>
            {
                string br = BrChan(h);
                Idle(h, br);
                string he = Hero(h);
                Place(h, he, new Vector3(0.25f, 0f, 0.6f), new Vector3(0f, 180f, 0f));
                Idle(h, he);
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                float3[] With(bool others)
                {
                    var w = h.Rt.Model.Cloth?.Clone() ?? new SceneClothWorld();
                    ClothValues.Set(w, ClothValues.Others, Newtonsoft.Json.Linq.JToken.FromObject(others), out _);
                    h.Session.Commands.Execute(new ClothWorldEditCommand(w.IsEmpty ? null : w), ExecuteOptions.NotRecorded);
                    h.Rt.ApplyNow();
                    Edit(h, br, b => { ClothEdits.Reset(b.Find(top.Value)); return null; });
                    SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                    h.Rt.ApplyNow();
                    var i = Inst(h, br, top.Value);
                    i.StillHere();
                    return i.Sim.State.X.ToArray();
                }
                var a = With(true);
                var b2 = With(false);
                double most = 0;
                for (int q = 0; q < a.Length; q++) most = Math.Max(most, math.distance(a[q], b2[q]));
                Check($"the settle with the other character differs from the one without (present: the garment moved {F(most)} > 0.02)", most > 0.02, F(most));
            });
        }
        finally { h.Dispose(); }
    }
}
