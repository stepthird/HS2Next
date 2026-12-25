// The drape tools' edits on the bus (ClothEditCommand, ClothWorldEditCommand with the drape tools' labels). DU1 (the model's half) every operation that lasts — a body-mask switch,
// a freeze stroke and «Freeze all», a pin stroke, a drag's commit (a drape of version 2 with frozen vertices), inner flaps removed and restored (section 5), a weight re-paint (weights
// and added bones), double-sided on, a button added and removed, a store row applied, the automatic re-settle switched — is one history entry that undo and redo restore to the
// byte, the drape blob's name (its SHA-256) included, every blob a state names in the scene's resources, one change record per apply and revert. DU4 the new values dragged merge
// into one entry. DS7 (the duplicate's half) a duplicated character's grabs whose target was copied in the same duplicate (the character itself included) follow the copy, others stay;
// the original keeps its block. A saved session holds the new members and blobs and loads them back. Synthetic ids and values only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save;
    using HS2Next.Save.Tests;

    public static class SceneTests_DrapeEdit
    {
        static string AddChara(TestRunner t, SceneSession s) => s.AddChara(new CharaAppearance { Stored = Kit.GoldenContainer(t, true).Charas[Kit.GoldenChara].Clone() }).NewIds[0];

        static CharaNodeState St(SceneSession s, string id) => (CharaNodeState)s.Model.Find(id).State;
        static int U16(byte[] b, int at) => b[at] | b[at + 1] << 8;
        static ResStore Res(SceneSession s) => s.Model.File.Res;

        static readonly ClothGarmentKey Top = new ClothGarmentKey("clothes:top", "o_top_test", "test.mod#205", 240, 4212);
        const int TopTriangles = 6000;

        // The drape tools' history labels (the ops' constants are C's; the bus takes any label).
        const string LabelDrag = "Drag", LabelFreeze = "Freeze", LabelPin = "Pin", LabelButton = "Button", LabelFlaps = "Inner flaps", LabelWeights = "Weights";
        const string LabelMasks = "Body masks", LabelDoubleSided = "Double-sided";

        static CommandResult Run(SceneSession s, ISceneCommand c, string key = null) => s.Commands.Execute(c, new ExecuteOptions { MergeKey = key, Record = HistoryMode.Record });

        public static void Run(TestRunner t)
        {
            Steps(t);
            Merge(t);
            Duplicate(t);
        }

        static ClothDrape DrapeOf(SceneSession s, ClothPartEntry e)
        {
            if (e.Drape == null) return new ClothDrape(e.Vertices);
            return ClothBlobs.ReadDrape(Res(s).Get(e.Drape));
        }

        // ---------------- DU1: one entry per operation ----------------

        static void Steps(TestRunner t)
        {
            var s = Kit.Session();
            string id = AddChara(t, s);
            int n0 = s.Commands.UndoList.Count;
            var states = new List<string> { St(s, id).Cloth.ToJson() };
            var drapes = new List<string> { null };
            var labels = new List<string>();
            var rec = new EventRecorder(s);
            CharaCloth Copy() => St(s, id).Cloth.Clone();
            void Step(CharaCloth after, string label, string op)
            {
                rec.Clear();
                Kit.Ok(t, Run(s, new ClothEditCommand(id, after, label)), "DU1: " + op);
                states.Add(St(s, id).Cloth.ToJson());
                drapes.Add(St(s, id).Cloth.Find(Top)?.Drape);
                labels.Add(op);
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].NodeId == id && rec.Batches[0].Changes[0].Path == ClothEditCommand.ChangePath,
                    "DU1: " + op + " reports one NodeChanged(id, \"chara.cloth\")");
                t.Equal(label, s.Commands.UndoList[0].Label, "DU1: " + op + ": its history label");
            }

            // «Make cloth»: the use and the masks all coverage in one entry.
            var b = Copy();
            ClothEdits.Use(b, Top, null, null, out _);
            t.Check(ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool ch) == null && ch, "DU1: «Make cloth» sets the masks");
            ClothEdits.SetValues(b.Find(Top), JObject.Parse("{\"avoidOthers\": true}"), out _);
            Step(b, ClothEditCommand.LabelCloth, "Make cloth (use, masks, avoid others)");
            // A mask switch.
            b = Copy();
            ClothEdits.SetMasks(b, ClothMaskSet.Off, null, ClothMaskSet.Game, out _);
            Step(b, LabelMasks, "cloth.masks");
            // A freeze stroke: a drape of version 2 (offsets zero, four vertices frozen).
            b = Copy();
            var d = DrapeOf(s, b.Find(Top));
            t.Equal(4, ClothEdits.SetFrozen(d, new[] { 10, 11, 12, 13 }, true), "DU1: a freeze stroke freezes four vertices");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            t.Check(U16(Res(s).Get(b.Find(Top).Drape), 4) == 2, "DU1: the drape with frozen vertices is version 2");
            Step(b, LabelFreeze, "a freeze stroke");
            // A drag's commit: the offsets move, the frozen set stays.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            for (int i = 0; i < 300; i++) d.Offsets[i] = 0.001f * (i % 17) - 0.008f;
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelDrag, "a drag's commit");
            // «Freeze all»: every vertex.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            ClothEdits.SetFrozen(d, Enumerable.Range(0, Top.Vertices), true);
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelFreeze, "Freeze all");
            // «Thaw all»: back to version 1 (offsets only).
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            t.Equal(Top.Vertices, ClothEdits.ThawAll(d), "DU1: «Thaw all» thaws every vertex");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            t.Check(U16(Res(s).Get(b.Find(Top).Drape), 4) == 1, "DU1: thawed, the drape of offsets only is version 1 again");
            Step(b, LabelFreeze, "Thaw all");
            // A pin stroke: the definition's multipliers.
            b = Copy();
            var def = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out string why);
            ClothEdits.Pin(def, new[] { 0, 1 });
            ClothEdits.StoreDefinition(b.Find(Top), def, Res(s));
            Step(b, LabelPin, "a pin stroke");
            // Inner flaps removed: section 5.
            b = Copy();
            def = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            var removed = new bool[TopTriangles];
            for (int i = 100; i < 160; i++) removed[i] = true;
            t.Equal(60, ClothEdits.SetRemoved(def, removed), "DU1: sixty triangles removed");
            ClothEdits.StoreDefinition(b.Find(Top), def, Res(s));
            Step(b, LabelFlaps, "inner flaps removed");
            // Double-sided on: a value of the entry.
            b = Copy();
            t.Check(ClothEdits.SetValues(b.Find(Top), JObject.Parse("{\"doubleSided\": true}"), out ch) == null && ch, "DU1: doubleSided on");
            Step(b, LabelDoubleSided, "double-sided on");
            // A weight re-paint: weights and one added bone in the drape.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            d.BoneIndices = new ushort[4 * Top.Vertices];
            d.BoneWeights = new float[4 * Top.Vertices];
            for (int v = 0; v < Top.Vertices; v++) { d.BoneIndices[4 * v] = (ushort)(v % 40); d.BoneWeights[4 * v] = 1f; }
            d.AddedBones.Add(new ClothAddedBone { Path = "cf_J_Spine01/cf_J_Spine02/cf_J_Spine03" });
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            long v2 = Res(s).Get(b.Find(Top).Drape).LongLength;
            Step(b, LabelWeights, "a weight re-paint");
            // A button added, then removed.
            b = Copy();
            def = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            t.Equal(0, ClothEdits.AddSeam(def, 20, 40, ClothSeam.DefaultBreak, ClothSeam.KindButton, out why), "DU1: a button added (" + why + ")");
            ClothEdits.StoreDefinition(b.Find(Top), def, Res(s));
            Step(b, LabelButton, "a button added");
            b = Copy();
            def = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            t.Check(ClothEdits.RemoveSeam(def, b.Find(Top), 0) == null, "DU1: the button removed");
            ClothEdits.StoreDefinition(b.Find(Top), def, Res(s));
            Step(b, LabelButton, "a button removed");
            // Inner flaps restored.
            b = Copy();
            def = ClothEdits.DefinitionOf(b.Find(Top), Res(s), out why);
            ClothEdits.SetRemoved(def, null);
            ClothEdits.StoreDefinition(b.Find(Top), def, Res(s));
            Step(b, LabelFlaps, "inner flaps restored");
            // A store row applied.
            string user = Path.Combine(t.TempDir ?? Path.GetTempPath(), "drape72_scene_store");
            if (Directory.Exists(user)) Directory.Delete(user, true);
            var store = GarmentStore.ForUserData(user);
            var stored = new ClothDefinition(Top) { Layer = 2 };
            ClothValues.SetMany(stored.Values, JObject.Parse("{\"shrink\": 0.1}"), Top.Part, ClothValueScope.Part, out _);
            var row = store.Save(stored, "Top, saved", new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc));
            b = Copy();
            t.Check(ClothEdits.ApplyStoreRow(b.Find(Top), store, row.No, Res(s), out why) != null && why == null, "DU1: cloth.def.apply (" + why + ")");
            Step(b, ClothEditCommand.LabelCloth, "cloth.def.apply");
            // The re-settle's end: the drape («Drape»).
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            d.Offsets[0] = 0.25f;
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, ClothEditCommand.LabelDrape, "a re-settle's end");

            t.Info("DU1: present: " + labels.Count + " operations, one entry each; a version-2 drape of " + v2 + " bytes");
            t.Equal(n0 + labels.Count, s.Commands.UndoList.Count, "DU1: one entry per operation");
            t.Check(drapes.Where(x => x != null).Distinct().Count() >= 6, "DU1: the drape's name changed with the drape");
            for (int i = labels.Count - 1; i >= 0; i--)
            {
                rec.Clear();
                Kit.Ok(t, s.Commands.Undo(), "DU1: undo " + labels[i]);
                t.Equal(states[i], St(s, id).Cloth.ToJson(), "DU1: undo " + labels[i] + " restores the block to the byte");
                t.Equal(drapes[i], St(s, id).Cloth.Find(Top)?.Drape, "DU1: undo " + labels[i] + " restores the drape (its SHA-256)");
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1, "DU1: undo " + labels[i] + " reports it");
            }
            for (int i = 0; i < labels.Count; i++)
            {
                Kit.Ok(t, s.Commands.Redo(), "DU1: redo " + labels[i]);
                t.Equal(states[i + 1], St(s, id).Cloth.ToJson(), "DU1: redo " + labels[i]);
            }
            foreach (var n in states.SelectMany(x => CharaCloth.Parse(x).ResNames()).Distinct())
                t.Check(Res(s).Contains(n), "DU1: every blob a state names is in the scene's resources: " + n.Substring(4, 8));

            // The scene's automatic re-settle: one world entry, undone and redone.
            int nw = s.Commands.UndoList.Count;
            var w = s.Model.Cloth?.Clone() ?? new SceneClothWorld();
            t.Check(ClothValues.SetMany(w, JObject.Parse("{\"resettleAuto\": true}"), out ch) == null && ch, "DU1: «Re-settle after pose changes» on");
            rec.Clear();
            Kit.Ok(t, Run(s, new ClothWorldEditCommand(w)), "DU1: resettleAuto");
            t.Check(s.Commands.UndoList.Count == nw + 1 && s.Model.Cloth.ResettleAuto && rec.Batches.Count == 1 && rec.Batches[0].Changes[0].Path == ClothWorldEditCommand.ChangePath, "DU1: one entry, SceneChanged(\"cloth\")");
            Kit.Ok(t, s.Commands.Undo(), "DU1: undo resettleAuto");
            t.Check(s.Model.Cloth == null, "DU1: undone, the scene has no block");
            Kit.Ok(t, s.Commands.Redo(), "DU1: redo resettleAuto");
            t.Check(s.Model.Cloth != null && s.Model.Cloth.ResettleAuto, "DU1: redone");

            // A saved session holds the new members and blobs and loads them back to the byte.
            var opts = Kit.FixedSave(ThumbnailMode.Placeholder, new ExtRegistry());
            var file = s.ToBytes(opts);
            var s2 = Kit.Session();
            var l = s2.Load(file, new LoadOptions { Registry = new ExtRegistry() });
            t.Check(l.Ok && !l.Findings.Any(x => x.Code.StartsWith("cloth.", StringComparison.Ordinal)), "DU1 file: it loads with no cloth finding (" + l + "; the golden character's own findings aside)");
            if (l.Ok)
            {
                t.Equal(St(s, id).Cloth.ToJson(), St(s2, id).Cloth.ToJson(), "DU1 file: the block with its masks comes back");
                t.Check(s2.Model.Cloth != null && s2.Model.Cloth.ResettleAuto, "DU1 file: resettleAuto comes back");
                t.Check(St(s2, id).Cloth.ResNames().All(n => s2.Model.File.Res.Contains(n)) && Kit.Same(file, s2.ToBytes(opts)), "DU1 file: with its blobs, and a save gives the same file");
            }
        }

        // ---------------- DU4: the new values dragged merge ----------------

        static void Merge(TestRunner t)
        {
            var s = Kit.Session();
            string id = AddChara(t, s);
            var b0 = new CharaCloth();
            ClothEdits.Use(b0, Top, null, null, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b0)), "DU4: cloth.use");
            foreach (var (name, from, step) in new[] { ("shrink", 0.04, 0.005), ("compression", 0.9, -0.02), ("shrinkMoved", 0.02, 0.01), ("weightReach", 0.3, 0.05) })
            {
                int n = s.Commands.UndoList.Count;
                string start = St(s, id).Cloth.ToJson();
                for (int i = 1; i <= 20; i++)
                {
                    var b = St(s, id).Cloth.Clone();
                    t.Check(ClothEdits.SetValues(b.Parts[0], new JObject { [name] = from + i * step }, out _) == null, "DU4: " + name + " step " + i + " within its limits");
                    Kit.Ok(t, Run(s, new ClothEditCommand(id, b), name + ":" + id), "DU4: " + name + " step " + i);
                }
                t.Check(s.Commands.UndoList.Count == n + 1 && Math.Abs(St(s, id).Cloth.Parts[0].Values.Get(name).Value<double>() - (from + 20 * step)) < 1e-5, "DU4: a drag of " + name + " is one entry");
                Kit.Ok(t, s.Commands.Undo(), "DU4: undo the " + name + " drag");
                t.Equal(start, St(s, id).Cloth.ToJson(), "DU4: undo goes back before the drag of " + name);
                Kit.Ok(t, s.Commands.Redo(), "DU4: redo");
            }
            t.Info("DU4: present: four drags of 20 steps (shrink, compression, shrinkMoved, weightReach)");
            int m = s.Commands.UndoList.Count;
            for (int i = 0; i < 5; i++)
            {
                var b = St(s, id).Cloth.Clone();
                ClothEdits.SetValues(b.Parts[0], new JObject { ["doubleSided"] = i % 2 == 0 }, out _);
                Kit.Ok(t, Run(s, new ClothEditCommand(id, b), "doubleSided:" + id), "DU4: a switch flicked " + i);
            }
            t.Equal(m + 1, s.Commands.UndoList.Count, "DU4: a switch flicked under one merge key is one entry");
        }

        // ---------------- DS7: the duplicate's grabs ----------------

        static void Duplicate(TestRunner t)
        {
            var s = Kit.Session();
            string a = AddChara(t, s);
            string other = AddChara(t, s);
            string item = s.AddItem(new ItemNodeState { Ref = "test.mod#1" }).NewIds[0];
            var b = new CharaCloth();
            var e = ClothEdits.Use(b, Top, null, null, out _);
            ClothEdits.Grab(e, 1, 0.05f, ClothPoint.World(new Vec3(0, 10, 1)), 1e-6f, out _);
            ClothEdits.Grab(e, 2, 0.05f, ClothPoint.Of(a, "cf_J_Hand_R", Vec3.Zero), 1e-6f, out _);
            ClothEdits.Grab(e, 3, 0.05f, ClothPoint.Of(item, "", new Vec3(0, 0.5f, 0)), 1e-6f, out _);
            ClothEdits.Grab(e, 4, 0.05f, ClothPoint.Of(other, "cf_J_Hand_L", Vec3.Zero), 1e-6f, out _);
            ClothEdits.SetMasks(b, ClothMaskSet.Coverage, null, null, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(a, b)), "DS7 duplicate: the block with four grabs");
            string origJson = St(s, a).Cloth.ToJson();
            t.Info("DS7 duplicate: present: grabs to a world point, the character itself, an item, another character");

            // The character and the item together: both targets follow the copies, the other character stays.
            int n = s.Commands.UndoList.Count;
            var r = s.Duplicate(new[] { a, item });
            Kit.Ok(t, r, "DS7 duplicate: the character and the item");
            t.Check(r.NewIds.Count == 2 && s.Commands.UndoList.Count == n + 1, "DS7 duplicate: two copies, one entry");
            string ca = r.NewIds.FirstOrDefault(x => s.Model.Find(x)?.State is CharaNodeState), ci = r.NewIds.FirstOrDefault(x => s.Model.Find(x)?.State is ItemNodeState);
            var g = St(s, ca).Cloth.Find(Top).Grabs;
            t.Check(g.Count == 4 && g[0].To.IsWorld && g[1].To.Key == ca && g[1].To.Bone == "cf_J_Hand_R" && g[2].To.Key == ci && g[3].To.Key == other,
                "DS7 duplicate: the copy's grabs: itself and the copied item under the copies' ids, the other character and the world point as they were");
            t.Equal("g1,g2,g3,g4", string.Join(",", g.Select(x => x.Id)), "DS7 duplicate: the grab ids kept");
            t.Check(St(s, ca).Cloth.Masks.Upper == ClothMaskSet.Coverage, "DS7 duplicate: the masks copied");
            t.Equal(origJson, St(s, a).Cloth.ToJson(), "DS7 duplicate: the original's block unchanged");
            Kit.Ok(t, s.Commands.Undo(), "DS7 duplicate: undo");
            t.Check(s.Model.Find(ca) == null && St(s, a).Cloth.ToJson() == origJson, "DS7 duplicate: undone, the copies gone, the original as it was");

            // The character alone: the item is not copied, so its grab keeps the original item.
            r = s.Duplicate(new[] { a });
            Kit.Ok(t, r, "DS7 duplicate: the character alone");
            g = St(s, r.NewIds[0]).Cloth.Find(Top).Grabs;
            t.Check(g[1].To.Key == r.NewIds[0] && g[2].To.Key == item && g[3].To.Key == other, "DS7 duplicate: itself follows the copy, the item and the other character stay");
        }
    }
}
