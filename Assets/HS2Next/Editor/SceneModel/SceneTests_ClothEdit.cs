// The cloth blocks on the bus (ClothEditCommand, ClothWorldEditCommand). EU1 every operation that lasts (cloth.use on and off, cloth.set, cloth.pin, cloth.unpin, cloth.grab,
// cloth.release, cloth.seam, cloth.reset, cloth.obstacle, hair.use, hair.set, the end of a settle) is one history entry that undo and redo restore to the byte, with one change record per
// apply and revert: NodeChanged(id, "chara.cloth"), SceneChanged("cloth"); a block in the model is replaced, never changed in place, and shares nothing with the caller or the history;
// the blobs an edit names are in the scene's resources. EU3 a drag of values merges into one entry, an edit of another node or under another key does not. EU4 with `undo: false` nothing
// is recorded and the history stays; a batch is one entry, an unrecorded batch none, a cancelled one leaves the blocks. EU5 an entry's size is 256 + twice the JSON of before and after +
// the bytes of the blobs only one side names. Refusals: no node, not a character, a limit, a grab id, a blob the scene does not hold, a block that cannot be written. A saved session holds
// both blocks and their blobs, a cleared one does not, a new scene has neither. Synthetic ids and values only.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save;
    using HS2Next.Save.Tests;

    public static class SceneTests_ClothEdit
    {
        static string Id(int n) => n.ToString("x32");

        static string AddChara(TestRunner t, SceneSession s) => s.AddChara(new CharaAppearance { Stored = Kit.GoldenContainer(t, true).Charas[Kit.GoldenChara].Clone() }).NewIds[0];

        static SceneSession NewSession(TestRunner t, out string chara, out string item)
        {
            var s = Kit.Session();
            chara = AddChara(t, s);
            item = s.AddItem(new ItemNodeState { Ref = "test.mod#1" }).NewIds[0];
            return s;
        }

        static CharaNodeState St(SceneSession s, string id) => (CharaNodeState)s.Model.Find(id).State;
        static ResStore Res(SceneSession s) => s.Model.File.Res;

        static readonly ClothGarmentKey Top = new ClothGarmentKey("clothes:top", "o_top_test", "test.mod#205", 240, 4212);
        static readonly ClothGarmentKey Skirt = new ClothGarmentKey("clothes:bottom", "o_bot_test", "test.mod#301", 241, 180);

        static CommandResult Run(SceneSession s, ISceneCommand c, string key = null, HistoryMode mode = HistoryMode.Record) =>
            s.Commands.Execute(c, new ExecuteOptions { MergeKey = key, Record = mode });

        static CharaCloth Used(params ClothGarmentKey[] keys)
        {
            var b = new CharaCloth();
            foreach (var k in keys) ClothEdits.Use(b, k, null, null, out _);
            return b;
        }

        public static void Run(TestRunner t)
        {
            Steps(t);
            WorldSteps(t);
            Copies(t);
            Merge(t);
            NoHistory(t);
            Batches(t);
            Sizes(t);
            Refusals(t);
            Saved(t);
        }

        // ---------------- EU1: one entry per operation ----------------

        static void Steps(TestRunner t)
        {
            var s = NewSession(t, out string id, out string item);
            int n0 = s.Commands.UndoList.Count;
            var states = new List<string> { St(s, id).Cloth.ToJson() };
            var labels = new List<string>();
            var rec = new EventRecorder(s);
            void Step(CharaCloth after, string label, string op)
            {
                rec.Clear();
                Kit.Ok(t, Run(s, new ClothEditCommand(id, after, label)), "EU1: " + op);
                states.Add(St(s, id).Cloth.ToJson());
                labels.Add(op);
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].Kind == SceneChangeKind.NodeChanged && rec.Batches[0].Changes[0].NodeId == id &&
                        rec.Batches[0].Changes[0].Path == ClothEditCommand.ChangePath, "EU1: " + op + " reports one NodeChanged(id, \"chara.cloth\")");
                t.Equal(label, s.Commands.UndoList[0].Label, "EU1: " + op + ": its history label");
            }
            CharaCloth Copy() => St(s, id).Cloth.Clone();
            t.Equal("chara.cloth", ClothEditCommand.ChangePath, "EU1: the change path");

            // cloth.use on (with a definition from the store: a copy in the scene)
            var b = Copy();
            var def = new ClothDefinition(Top);
            def.Layer = 1;
            var e = ClothEdits.Use(b, Top, ClothPartEntry.ModeStill, ClothBlobs.AddTo(Res(s), ClothBlobs.WriteDefinition(def)), out string why);
            t.Check(e != null && why == null, "EU1: cloth.use builds the entry (" + why + ")");
            Step(b, ClothEditCommand.LabelCloth, "cloth.use on");
            b = Copy();
            ClothEdits.Use(b, Skirt, ClothPartEntry.ModeLive, null, out _);
            Step(b, ClothEditCommand.LabelCloth, "cloth.use on, live");
            // cloth.set
            b = Copy();
            t.Check(ClothEdits.SetValues(b.Find(Top), JObject.Parse("{\"maxDistance\": 0.8, \"thickness\": 0.02}"), out bool ch) == null && ch, "EU1: cloth.set changes the values");
            Step(b, ClothEditCommand.LabelCloth, "cloth.set");
            // cloth.pin: the definition changes, a new blob
            b = Copy();
            var d = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            t.Check(ClothEdits.Pin(d, new[] { 0, 1, 2, 3 }) == 4, "EU1: four vertices pinned");
            ClothEdits.StoreDefinition(b.Find(Top), d, Res(s));
            Step(b, ClothEditCommand.LabelCloth, "cloth.pin");
            // cloth.unpin
            b = Copy();
            d = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            t.Check(ClothEdits.Unpin(d, new[] { 3 }) == 1 && d.MultiplierOf(3) == 1f && d.MultiplierOf(2) == 0f, "EU1: one unpinned");
            ClothEdits.StoreDefinition(b.Find(Top), d, Res(s));
            Step(b, ClothEditCommand.LabelCloth, "cloth.unpin");
            // cloth.grab (a point of a node and a bone)
            b = Copy();
            var g = ClothEdits.Grab(b.Find(Top), 812, 0.05f, ClothPoint.Of(id, "cf_J_Hand_R", Vec3.Zero), 1e-6f, out why);
            t.Check(g != null && g.Id == "g1", "EU1: the first grab is g1");
            Step(b, ClothEditCommand.LabelCloth, "cloth.grab");
            // cloth.release
            b = Copy();
            t.Equal(1, ClothEdits.Release(b.Find(Top), "g1"), "EU1: g1 released");
            Step(b, ClothEditCommand.LabelCloth, "cloth.release");
            // cloth.seam add, then broken (a settle tore it), then mend
            b = Copy();
            d = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            int seam = ClothEdits.AddSeam(d, 10, 11, 1.5f, ClothSeam.KindButton, out why);
            t.Check(seam == 0, "EU1: the first seam is 0 (" + why + ")");
            ClothEdits.StoreDefinition(b.Find(Top), d, Res(s));
            Step(b, ClothEditCommand.LabelCloth, "cloth.seam add");
            b = Copy();
            t.Check(ClothEdits.SetBroken(b.Find(Top), 0, true), "EU1: seam 0 broken");
            Step(b, ClothEditCommand.LabelCloth, "cloth.seam broken");
            b = Copy();
            t.Check(ClothEdits.SetBroken(b.Find(Top), 0, false), "EU1: seam 0 mended");
            Step(b, ClothEditCommand.LabelCloth, "cloth.seam mend");
            // the end of a settle: the drape
            b = Copy();
            var drape = new ClothDrape(Top.Vertices);
            for (int i = 0; i < drape.Offsets.Length; i++) drape.Offsets[i] = (i % 7) * 0.001f;
            ClothEdits.StoreDrape(b.Find(Top), drape, Res(s));
            Step(b, ClothEditCommand.LabelDrape, "a settle's end");
            // cloth.reset
            b = Copy();
            t.Check(ClothEdits.Reset(b.Find(Top)), "EU1: the drape dropped");
            Step(b, ClothEditCommand.LabelCloth, "cloth.reset");
            // hair.use, hair.set
            b = Copy();
            t.Check(ClothEdits.UseChain(b, "hair:back", "test.mod#77", out why) != null, "EU1: hair.use builds the chain entry");
            Step(b, ClothEditCommand.LabelHair, "hair.use");
            b = Copy();
            t.Check(ClothEdits.SetChainValues(b.FindChain("hair:0"), JObject.Parse("{\"shape\": 1.5}"), out ch) == null && ch, "EU1: hair.set changes the chain's values");
            Step(b, ClothEditCommand.LabelHair, "hair.set");
            // cloth.use off
            b = Copy();
            t.Equal(1, ClothEdits.Unuse(b, "clothes:1"), "EU1: the skirt taken back");
            Step(b, ClothEditCommand.LabelCloth, "cloth.use off");
            b = Copy();
            ClothEdits.Unuse(b, "clothes:top");
            ClothEdits.UnuseChain(b, "hair:back");
            t.Check(b.IsEmpty, "EU1: everything taken back");
            Step(b, ClothEditCommand.LabelCloth, "cloth.use off, the last");
            t.Check(St(s, id).Cloth.IsEmpty, "EU1: the block is empty again");
            t.Info("EU1: present: " + labels.Count + " operations, one entry each");
            t.Equal(n0 + labels.Count, s.Commands.UndoList.Count, "EU1: one entry per operation");

            for (int i = labels.Count - 1; i >= 0; i--)
            {
                rec.Clear();
                Kit.Ok(t, s.Commands.Undo(), "EU1: undo " + labels[i]);
                t.Equal(states[i], St(s, id).Cloth.ToJson(), "EU1: undo " + labels[i] + " restores the block to the byte");
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].Path == ClothEditCommand.ChangePath, "EU1: undo " + labels[i] + " reports it");
            }
            for (int i = 0; i < labels.Count; i++)
            {
                Kit.Ok(t, s.Commands.Redo(), "EU1: redo " + labels[i]);
                t.Equal(states[i + 1], St(s, id).Cloth.ToJson(), "EU1: redo " + labels[i]);
            }
            foreach (var n in states.SelectMany(x => CharaCloth.Parse(x).ResNames()).Distinct())
                t.Check(Res(s).Contains(n), "EU1: every blob a state names is in the scene's resources: " + n.Substring(4, 8));

            int entries = s.Commands.UndoList.Count;
            Kit.NoOp(t, Run(s, new ClothEditCommand(id, St(s, id).Cloth)), "EU1: an edit to the same block");
            Kit.NoOp(t, Run(s, new ClothEditCommand(id, null)), "EU1: null on an empty block");
            t.Equal(entries, s.Commands.UndoList.Count, "EU1: a no-op records nothing");
            t.Equal("Cloth|Drape|Hair physics", string.Join("|", ClothEditCommand.LabelCloth, ClothEditCommand.LabelDrape, ClothEditCommand.LabelHair), "EU1: the history labels");
            t.Equal("Cloth", new ClothEditCommand(id, null, null).Label, "EU1: a null label is the default");
        }

        static void WorldSteps(TestRunner t)
        {
            var s = NewSession(t, out string id, out string item);
            int n0 = s.Commands.UndoList.Count;
            t.Check(s.Model.Cloth == null, "EU1 world: a new scene has none");
            var states = new List<string> { null };
            var rec = new EventRecorder(s);
            void Step(SceneClothWorld after, string op)
            {
                rec.Clear();
                Kit.Ok(t, Run(s, new ClothWorldEditCommand(after)), "EU1 world: " + op);
                states.Add(s.Model.Cloth?.ToJson());
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].Kind == SceneChangeKind.SceneChanged && rec.Batches[0].Changes[0].Path == ClothWorldEditCommand.ChangePath,
                    "EU1 world: " + op + " reports one SceneChanged(\"cloth\")");
                t.Equal(ClothWorldEditCommand.LabelCloth, s.Commands.UndoList[0].Label, "EU1 world: its history label");
            }
            t.Equal("cloth", ClothWorldEditCommand.ChangePath, "EU1 world: the change path");
            var w = new SceneClothWorld();
            t.Check(ClothEdits.SetObstacle(w, item, true, "mesh", out _) == null, "EU1 world: cloth.obstacle");
            Step(w, "cloth.obstacle");
            w = s.Model.Cloth.Clone();
            t.Check(ClothValues.SetMany(w, JObject.Parse("{\"voxel\": 0.035, \"floor\": \"feet\"}"), out _) == null, "EU1 world: cloth.set {scope: scene}");
            Step(w, "cloth.set scene");
            w = s.Model.Cloth.Clone();
            ClothEdits.SetObstacle(w, item, false, null, out _);
            ClothValues.SetMany(w, JObject.Parse("{\"voxel\": null, \"floor\": null}"), out _);
            t.Check(w.IsEmpty, "EU1 world: back to the defaults");
            Step(w, "cloth.obstacle off");
            t.Check(s.Model.Cloth == null, "EU1 world: an empty block leaves the scene with none, never an empty one");
            t.Equal(n0 + 3, s.Commands.UndoList.Count, "EU1 world: one entry per edit");
            for (int i = 2; i >= 0; i--)
            {
                Kit.Ok(t, s.Commands.Undo(), "EU1 world: undo " + i);
                t.Equal(states[i], s.Model.Cloth?.ToJson(), "EU1 world: undo restores the block to the byte");
            }
            for (int i = 0; i < 3; i++)
            {
                Kit.Ok(t, s.Commands.Redo(), "EU1 world: redo " + i);
                t.Equal(states[i + 1], s.Model.Cloth?.ToJson(), "EU1 world: redo");
            }
            Kit.NoOp(t, Run(s, new ClothWorldEditCommand(null)), "EU1 world: null with none in the scene");
            Kit.NoOp(t, Run(s, new ClothWorldEditCommand(new SceneClothWorld())), "EU1 world: an empty block with none in the scene");
        }

        // A block is replaced, never changed in place, and shares nothing with the caller or the history.
        static void Copies(TestRunner t)
        {
            var s = NewSession(t, out string id, out _);
            var mine = Used(Top);
            var cmd = new ClothEditCommand(id, mine);
            ClothEdits.Use(mine, Skirt, null, null, out _);
            Kit.Ok(t, Run(s, cmd), "EU1 copies: an edit");
            t.Equal(1, St(s, id).Cloth.Parts.Count, "EU1 copies: the command took the block as it stood");
            t.Check(!ReferenceEquals(St(s, id).Cloth, mine), "EU1 copies: the caller's object is not the model's");
            var held = St(s, id).Cloth;
            var after = cmd.After;
            after.Parts.Clear();
            t.Check(St(s, id).Cloth.Parts.Count == 1 && ReferenceEquals(held, St(s, id).Cloth), "EU1 copies: After is a copy");
            var b = St(s, id).Cloth.Clone();
            ClothEdits.SetValues(b.Parts[0], JObject.Parse("{\"damping\": 3}"), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b)), "EU1 copies: another edit");
            t.Check(!ReferenceEquals(held, St(s, id).Cloth) && held.Parts[0].Values.IsEmpty, "EU1 copies: a new block object, the old one unchanged");
            Kit.Ok(t, s.Commands.Undo(), "EU1 copies: undo");
            t.Check(!ReferenceEquals(held, St(s, id).Cloth) && St(s, id).Cloth.ToJson() == held.ToJson(), "EU1 copies: undo puts a new object with the old text");
        }

        // ---------------- EU3: drags merge ----------------

        static void Merge(TestRunner t)
        {
            var s = NewSession(t, out string id, out _);
            string second = AddChara(t, s);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, Used(Top))), "EU3: cloth.use");
            int n = s.Commands.UndoList.Count;
            string start = St(s, id).Cloth.ToJson();
            var rec = new EventRecorder(s);
            for (int i = 1; i <= 40; i++)
            {
                var b = St(s, id).Cloth.Clone();
                ClothEdits.SetValues(b.Parts[0], new JObject { ["maxDistance"] = 0.5 + i * 0.01 }, out _);
                Kit.Ok(t, Run(s, new ClothEditCommand(id, b), "maxDistance:" + id), "EU3: step " + i);
            }
            t.Equal(40, rec.Batches.Count, "EU3: each step reports");
            t.Info("EU3: present: a drag of 40 steps");
            t.Check(s.Commands.UndoList.Count == n + 1 && Math.Abs(St(s, id).Cloth.Parts[0].Values.Get("maxDistance").Value<double>() - 0.9) < 1e-6, "EU3: a drag of forty steps is one entry");
            long size = s.Commands.UndoList[0].EstimatedBytes;
            t.Check(size > ClothEditCommand.BaseBytes && size < ClothEditCommand.BaseBytes + 2L * 2 * (start.Length + 60), "EU3: the entry's size counts two values, not forty (" + size + ")");
            string last = St(s, id).Cloth.ToJson();
            Kit.Ok(t, s.Commands.Undo(), "EU3: undo");
            t.Equal(start, St(s, id).Cloth.ToJson(), "EU3: undo goes back before the drag");
            Kit.Ok(t, s.Commands.Redo(), "EU3: redo");
            t.Equal(last, St(s, id).Cloth.ToJson(), "EU3: redo gives the drag's end");

            n = s.Commands.UndoList.Count;
            var a = St(s, id).Cloth.Clone();
            ClothEdits.SetValues(a.Parts[0], JObject.Parse("{\"damping\": 5}"), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, a), "damping:" + id), "EU3: another key");
            t.Equal(n + 1, s.Commands.UndoList.Count, "EU3: another key is another entry");
            Kit.Ok(t, Run(s, new ClothEditCommand(second, Used(Top)), "damping:" + id), "EU3: another node under the same key");
            t.Equal(n + 2, s.Commands.UndoList.Count, "EU3: another node is another entry");
            var other = new ClothEditCommand(id, Used(Top));
            t.Check(!other.TryMerge(new ClothEditCommand(second, Used(Top))), "EU3: TryMerge refuses another node");
            t.Check(!other.TryMerge(new SetPropertyCommand(id, "name", "x")), "EU3: and another command");

            // The scene's values dragged.
            n = s.Commands.UndoList.Count;
            for (int i = 1; i <= 10; i++)
            {
                var w = s.Model.Cloth?.Clone() ?? new SceneClothWorld();
                ClothValues.Set(w, "jumpDistance", 0.5 + i * 0.1, out _);
                Kit.Ok(t, Run(s, new ClothWorldEditCommand(w), "jump"), "EU3: scene step " + i);
            }
            t.Check(s.Commands.UndoList.Count == n + 1 && Math.Abs(s.Model.Cloth.JumpDistance - 1.5f) < 1e-5, "EU3: a drag of the scene's values is one entry");
            Kit.Ok(t, s.Commands.Undo(), "EU3: undo the scene's drag");
            t.Check(s.Model.Cloth == null, "EU3: back to none");
            t.Check(!new ClothWorldEditCommand(null).TryMerge(new ClothEditCommand(id, null)), "EU3: a world edit does not take a node's");
        }

        // ---------------- EU4: undo false, batches ----------------

        static void NoHistory(TestRunner t)
        {
            var s = NewSession(t, out string id, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, Used(Top))), "EU4: cloth.use");
            int n = s.Commands.UndoList.Count;
            long version = s.Commands.Version;
            var b = St(s, id).Cloth.Clone();
            ClothEdits.SetMode(b.Parts[0], ClothPartEntry.ModeLive, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b), null, HistoryMode.None), "EU4: an edit with undo false");
            t.Check(St(s, id).Cloth.Parts[0].IsLive, "EU4: it applied");
            t.Check(s.Commands.UndoList.Count == n && s.Commands.UndoList[0].Label == ClothEditCommand.LabelCloth, "EU4: nothing recorded, the history kept");
            t.Check(s.Commands.Version > version && s.Commands.IsDirty, "EU4: the scene's version moves");
            Kit.Ok(t, Run(s, new ClothWorldEditCommand(new SceneClothWorld { Others = false }), null, HistoryMode.None), "EU4: a world edit with undo false");
            t.Check(s.Model.Cloth != null && s.Commands.UndoList.Count == n, "EU4: applied, not recorded");
            Kit.Ok(t, s.Commands.Undo(), "EU4: the entry before them can still be undone");
            t.Check(St(s, id).Cloth.IsEmpty, "EU4: the block as it was before that entry");
        }

        static void Batches(TestRunner t)
        {
            var s = NewSession(t, out string id, out string item);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, Used(Top))), "EU4 batch: cloth.use");
            string start = St(s, id).Cloth.ToJson();
            int n = s.Commands.UndoList.Count;
            using (var tx = s.Commands.Begin("batch", new ExecuteOptions { Source = CommandSource.Bridge }))
            {
                var a = St(s, id).Cloth.Clone();
                ClothEdits.SetValues(a.Parts[0], JObject.Parse("{\"damping\": 5}"), out _);
                Kit.Ok(t, tx.Execute(new ClothEditCommand(id, a)), "EU4 batch: an edit inside");
                var w = new SceneClothWorld();
                ClothEdits.SetObstacle(w, item, true, null, out _);
                Kit.Ok(t, tx.Execute(new ClothWorldEditCommand(w)), "EU4 batch: a world edit inside");
                Kit.Ok(t, tx.Commit(), "EU4 batch: commit");
            }
            t.Check(s.Commands.UndoList.Count == n + 1 && St(s, id).Cloth.Parts[0].Values.Has("damping") && s.Model.Cloth != null, "EU4 batch: both edits in one entry");
            Kit.Ok(t, s.Commands.Undo(), "EU4 batch: undo");
            t.Check(St(s, id).Cloth.ToJson() == start && s.Model.Cloth == null, "EU4 batch: one undo takes both back");
            Kit.Ok(t, s.Commands.Redo(), "EU4 batch: redo");

            n = s.Commands.UndoList.Count;
            using (var tx = s.Commands.Begin("quiet", ExecuteOptions.NotRecorded))
            {
                var a = St(s, id).Cloth.Clone();
                ClothEdits.SetValues(a.Parts[0], JObject.Parse("{\"gravityScale\": 0.5}"), out _);
                Kit.Ok(t, tx.Execute(new ClothEditCommand(id, a)), "EU4 batch: an edit in an unrecorded batch");
                var w = s.Model.Cloth.Clone();
                ClothValues.Set(w, "substeps", 16, out _);
                Kit.Ok(t, tx.Execute(new ClothWorldEditCommand(w)), "EU4 batch: a world edit in an unrecorded batch");
                Kit.Ok(t, tx.Commit(), "EU4 batch: commit the unrecorded batch");
            }
            t.Check(s.Commands.UndoList.Count == n && St(s, id).Cloth.Parts[0].Values.Has("gravityScale") && s.Model.Cloth.Substeps == 16, "EU4 batch: applied, nothing recorded, the history kept");

            string before = St(s, id).Cloth.ToJson(), beforeWorld = s.Model.Cloth.ToJson();
            using (var tx = s.Commands.Begin("cancelled", new ExecuteOptions { Source = CommandSource.Bridge }))
            {
                Kit.Ok(t, tx.Execute(new ClothEditCommand(id, null)), "EU4 batch: an edit in a cancelled batch");
                Kit.Ok(t, tx.Execute(new ClothWorldEditCommand(null)), "EU4 batch: a world edit in a cancelled batch");
                tx.Cancel();
            }
            t.Check(St(s, id).Cloth.ToJson() == before && s.Model.Cloth?.ToJson() == beforeWorld, "EU4 batch: a cancelled batch leaves the blocks as they were");
        }

        // ---------------- EU5: entry sizes ----------------

        static void Sizes(TestRunner t)
        {
            var s = NewSession(t, out string id, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, Used(Top))), "EU5: cloth.use");
            var b = St(s, id).Cloth.Clone();
            var drape = new ClothDrape(Top.Vertices);
            for (int i = 0; i < drape.Offsets.Length; i++) drape.Offsets[i] = (i % 13) * 0.0005f;
            var drapeBytes = ClothBlobs.WriteDrape(drape);
            ClothEdits.StoreDrape(b.Parts[0], drape, Res(s));
            string beforeJson = St(s, id).Cloth.ToJson(), afterJson = b.ToJson();
            var settle = new ClothEditCommand(id, b, ClothEditCommand.LabelDrape);
            Kit.Ok(t, Run(s, settle), "EU5: a settle's end");
            var top = s.Commands.UndoList[0];
            long expect = ClothEditCommand.BaseBytes + 2L * (beforeJson.Length + afterJson.Length) + drapeBytes.Length;
            t.Info("EU5: present: a drape blob of " + drapeBytes.Length + " bytes");
            t.Check(drapeBytes.Length >= 40 * 1024, "EU5: the drape blob is 40 KB or more");
            t.Check(top.Label == ClothEditCommand.LabelDrape && top.EstimatedBytes == expect, "EU5: entry size = 256 + 2 x (before + after JSON) + the drape's bytes (" + top.EstimatedBytes + ", expected " + expect + ")");
            t.Equal((long)drapeBytes.Length, settle.BlobBytes, "EU5: the blob bytes the entry counts");

            // A second settle: the old drape and the new one are each named by one side only.
            var b2 = St(s, id).Cloth.Clone();
            var drape2 = new ClothDrape(Top.Vertices);
            drape2.Offsets[0] = 0.25f;
            var drape2Bytes = ClothBlobs.WriteDrape(drape2);
            ClothEdits.StoreDrape(b2.Parts[0], drape2, Res(s));
            string bj = St(s, id).Cloth.ToJson(), aj = b2.ToJson();
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b2, ClothEditCommand.LabelDrape)), "EU5: a second settle");
            t.Equal(ClothEditCommand.BaseBytes + 2L * (bj.Length + aj.Length) + drapeBytes.Length + drape2Bytes.Length, s.Commands.UndoList[0].EstimatedBytes, "EU5: both drapes counted");

            // A value: no blob changes hands, the JSON alone.
            var b3 = St(s, id).Cloth.Clone();
            ClothEdits.SetValues(b3.Parts[0], JObject.Parse("{\"damping\": 3}"), out _);
            bj = St(s, id).Cloth.ToJson();
            aj = b3.ToJson();
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b3), "drag"), "EU5: cloth.set");
            t.Equal(ClothEditCommand.BaseBytes + 2L * (bj.Length + aj.Length), s.Commands.UndoList[0].EstimatedBytes, "EU5: a value's entry counts no blob");
            // A drag that ends in a reset: the merged entry keeps its before and takes the reset's after, so the drape it drops is counted.
            var b4 = St(s, id).Cloth.Clone();
            ClothEdits.Reset(b4.Parts[0]);
            string a4 = b4.ToJson();
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b4), "drag"), "EU5: merged with a reset");
            t.Equal(ClothEditCommand.BaseBytes + 2L * (bj.Length + a4.Length) + drape2Bytes.Length, s.Commands.UndoList[0].EstimatedBytes, "EU5: the merged entry counts the dropped drape");
        }

        // ---------------- refusals ----------------

        static void Refusals(TestRunner t)
        {
            var s = NewSession(t, out string id, out string item);
            Kit.Fails(t, Run(s, new ClothEditCommand(Id(0xeeee), Used(Top))), CommandCodes.NotFound, "EU1: no such node");
            Kit.Fails(t, Run(s, new ClothEditCommand(item, Used(Top))), CommandCodes.WrongKind, "EU1: an item is no character");

            var many = new CharaCloth();
            for (int i = 0; i <= ClothLimits.MaxParts; i++) many.Parts.Add(new ClothPartEntry { Part = "acc:" + Id(0x500 + i), Renderer = "r", Ref = "test.mod#1", Category = 350, Vertices = 10 });
            var refused = Run(s, new ClothEditCommand(id, many));
            Kit.Fails(t, refused, CommandCodes.BadArgs, "EU1: a 65th part");
            t.Check(refused.Message.Contains(ClothFindings.Limit) && refused.Message.Contains("64"), "EU1: the refusal names the limit (" + refused.Message + ")");
            var grabs = Used(Top);
            for (int i = 0; i <= ClothLimits.MaxGrabs; i++) grabs.Parts[0].Grabs.Add(new ClothGrab { Id = "g" + (i + 1), Vertex = i });
            var rg = Run(s, new ClothEditCommand(id, grabs));
            Kit.Fails(t, rg, CommandCodes.BadArgs, "EU1: a 17th grab");
            t.Check(rg.Message.Contains(ClothFindings.Limit), "EU1: names cloth.limit (" + rg.Message + ")");
            var twice = Used(Top);
            twice.Parts[0].Grabs.Add(new ClothGrab { Id = "g1" });
            twice.Parts[0].Grabs.Add(new ClothGrab { Id = "g1" });
            Kit.Fails(t, Run(s, new ClothEditCommand(id, twice)), CommandCodes.BadArgs, "EU1: a grab id used twice");
            var dup = Used(Top);
            dup.Parts.Add(Used(Top).Parts[0]);
            Kit.Fails(t, Run(s, new ClothEditCommand(id, dup)), CommandCodes.BadArgs, "EU1: a second entry for one garment");
            var missing = Used(Top);
            missing.Parts[0].Drape = "res/" + new string('c', 64) + ".bin";
            var rm = Run(s, new ClothEditCommand(id, missing));
            Kit.Fails(t, rm, CommandCodes.BadArgs, "EU1: a drape the scene's resources do not hold");
            t.Check(rm.Message.Contains(ClothFindings.BlobMissing), "EU1: names cloth.blobMissing (" + rm.Message + ")");
            var nan = Used(Top);
            nan.Parts[0].Grabs.Add(new ClothGrab { Id = "g1", Radius = float.NaN });
            Kit.Fails(t, Run(s, new ClothEditCommand(id, nan)), CommandCodes.BadArgs, "EU1: a value that is not a number");
            var nul = Used(Top);
            nul.Parts[0].Renderer = null;
            Kit.Fails(t, Run(s, new ClothEditCommand(id, nul)), CommandCodes.BadArgs, "EU1: a null renderer");
            t.Check(St(s, id).Cloth.IsEmpty, "EU1: a refused edit changes nothing");

            // A file's excess may stay or shrink; a dangling blob a file brought may stay.
            St(s, id).Cloth = CharaCloth.Parse(many.ToJson());
            var edit = St(s, id).Cloth.Clone();
            ClothEdits.SetValues(edit.Parts[0], JObject.Parse("{\"damping\": 4}"), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, edit)), "EU1: a value of a block a file brought over the limit");
            var fewer = St(s, id).Cloth.Clone();
            fewer.Parts.RemoveAt(0);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, fewer)), "EU1: one part fewer");
            var more = St(s, id).Cloth.Clone();
            more.Parts.Add(new ClothPartEntry { Part = "acc:" + Id(0x999), Renderer = "r", Ref = "test.mod#1", Category = 350, Vertices = 10 });
            more.Parts.Add(new ClothPartEntry { Part = "acc:" + Id(0x998), Renderer = "r", Ref = "test.mod#1", Category = 350, Vertices = 10 });
            Kit.Fails(t, Run(s, new ClothEditCommand(id, more)), CommandCodes.BadArgs, "EU1: but not more than it held");
            St(s, id).Cloth = CharaCloth.Parse(missing.ToJson());
            var keep = St(s, id).Cloth.Clone();
            ClothEdits.SetValues(keep.Parts[0], JObject.Parse("{\"damping\": 4}"), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, keep)), "EU1: a drape a file named and the scene lacks may stay");

            var w = new SceneClothWorld();
            for (int i = 0; i <= ClothLimits.MaxObstacles; i++) w.Obstacles.Add(new ClothObstacle { Node = Id(0x700 + i) });
            var rw = Run(s, new ClothWorldEditCommand(w));
            Kit.Fails(t, rw, CommandCodes.BadArgs, "EU1 world: a 33rd obstacle");
            t.Check(rw.Message.Contains(ClothFindings.Limit) && s.Model.Cloth == null, "EU1 world: names cloth.limit, nothing changed (" + rw.Message + ")");
            Kit.Fails(t, Run(s, new ClothWorldEditCommand(new SceneClothWorld { Voxel = float.NaN })), CommandCodes.BadArgs, "EU1 world: a value that is not a number");
        }

        // ---------------- a saved session ----------------

        static void Saved(TestRunner t)
        {
            var s = NewSession(t, out string id, out string item);
            var opts = Kit.FixedSave(ThumbnailMode.Placeholder, new ExtRegistry());
            var b0 = s.ToBytes(opts);
            int FormatOf(byte[] f) => (int)JObject.Parse(Encoding.UTF8.GetString(ContainerReader.Read(f).Get("manifest.json").Data))["formatVersion"];
            string Scene(byte[] f) => Encoding.UTF8.GetString(ContainerReader.Read(f).Get("scene.json").Data);
            t.Check(!Scene(b0).Contains("\"cloth\""), "EU1 file: no block, no member (revision " + FormatOf(b0) + ")");

            var b = Used(Top);
            var d = new ClothDefinition(Top);
            ClothEdits.Pin(d, new[] { 0 });
            ClothEdits.StoreDefinition(b.Parts[0], d, Res(s));
            ClothEdits.StoreDrape(b.Parts[0], new ClothDrape(Top.Vertices), Res(s));
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b)), "EU1 file: a cloth part with a definition and a drape");
            var w = new SceneClothWorld();
            ClothEdits.SetObstacle(w, item, true, null, out _);
            Kit.Ok(t, Run(s, new ClothWorldEditCommand(w)), "EU1 file: an obstacle");
            var b1 = s.ToBytes(opts);
            t.Check(FormatOf(b1) == 6 && Scene(b1).Contains("\"cloth\": {"), "EU1 file: revision 6, with the members");
            t.Equal(2, JObject.Parse(Scene(b1)).Descendants().OfType<JProperty>().Count(p => p.Name == "cloth"), "EU1 file: both members");
            t.Equal(2, ContainerReader.Read(b1).Entries.Count(e => e.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsClothBlob(e.Data)), "EU1 file: both blobs in the file");

            var s2 = Kit.Session();
            var l = s2.Load(b1, new LoadOptions { Registry = new ExtRegistry() });
            t.Check(l.Ok, "EU1 file: it loads (" + l + ")");
            if (l.Ok)
            {
                t.Equal(St(s, id).Cloth.ToJson(), St(s2, id).Cloth.ToJson(), "EU1 file: the block comes back");
                t.Equal(s.Model.Cloth.ToJson(), s2.Model.Cloth?.ToJson(), "EU1 file: the scene block comes back");
                t.Check(St(s2, id).Cloth.ResNames().All(n => s2.Model.File.Res.Contains(n)), "EU1 file: with its blobs");
                t.Check(!s2.Commands.IsDirty, "EU1 file: a load is not an edit");
                t.Check(Kit.Same(b1, s2.ToBytes(opts)), "EU1 file: and a save gives the same file");
                s2.NewScene();
                t.Check(s2.Model.Cloth == null, "EU1 file: a new scene has no scene block");
            }

            Kit.Ok(t, Run(s, new ClothEditCommand(id, null)), "EU1 file: taken back");
            Kit.Ok(t, Run(s, new ClothWorldEditCommand(null)), "EU1 file: the scene block removed");
            var b2 = s.ToBytes(opts);
            t.Check(FormatOf(b2) == FormatOf(b0) && Kit.Same(b2, b0), "EU1 file: back to the revision before, the file as before (the blobs not written)");
            Kit.Ok(t, s.Commands.Undo(), "EU1 file: undo");
            Kit.Ok(t, s.Commands.Undo(), "EU1 file: undo");
            t.Check(!St(s, id).Cloth.IsEmpty && s.Model.Cloth != null && Kit.Same(b1, s.ToBytes(opts)), "EU1 file: the blocks are back, and the file with its blobs");
        }
    }
}
