// The tear look on the bus, the model's half: QU1 the cloth block with `looks` through ClothEditCommand — a small hole on a garment that is not cloth
// (Hole), its look values (Tear look, a slider's drag one entry under one merge key), a damage click on a cloth garment (its operations one group of the log, its small holes and
// Fray the hems: Quick tear), Mend the last tear taking the whole click back and Remove small holes (Mend tears) — each one entry that undo and redo restore to the byte,
// the drape blob's name included; a saved session loads them back and saves the same file. The runtime's half (the look stream, the mark, the reveal) is R's. Synthetic meshes,
// ids and values only.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save;
    using HS2Next.Save.Tests;

    public static class SceneTests_TearLook73a
    {
        static string AddChara(TestRunner t, SceneSession s) => s.AddChara(new CharaAppearance { Stored = Kit.GoldenContainer(t, true).Charas[Kit.GoldenChara].Clone() }).NewIds[0];
        static CharaNodeState St(SceneSession s, string id) => (CharaNodeState)s.Model.Find(id).State;
        static ResStore Res(SceneSession s) => s.Model.File.Res;
        static CommandResult Run(SceneSession s, ISceneCommand c, string key = null) => s.Commands.Execute(c, new ExecuteOptions { MergeKey = key, Record = HistoryMode.Record });

        const int W = 6;
        const int N = (W + 1) * (W + 1);
        static readonly ClothGarmentKey Top = new ClothGarmentKey("clothes:top", "o_top_look", "test.mod#205", 240, N);
        static readonly ClothGarmentKey Skirt = new ClothGarmentKey("clothes:bottom", "o_bot_look", "test.mod#206", 241, 300);

        // The labels of 15.3 (the ops' constants are C's; the bus takes any label).
        const string LabelHole = "Hole", LabelLook = "Tear look", LabelQuick = "Quick tear", LabelMend = "Mend tears";

        public static void Run(TestRunner t)
        {
            Steps(t);
            GroupHoles(t);
        }

        // A damage click's small holes carry its group (the R-C contract): «Mend the last tear» takes the click's operations and holes in one entry; a shot's hole stays.
        static void GroupHoles(TestRunner t)
        {
            var src = Grid();
            var s = Kit.Session();
            string id = AddChara(t, s);
            var b0 = new CharaCloth();
            ClothEdits.Use(b0, Top, null, null, out _);
            ClothLooks.AddHole(ClothLooks.Ensure(b0, Top, out _), ClothSmallHole.Of(0.55f, 0.55f, 0, 0.05f, 77, ClothSmallHole.FromShot), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b0)), "QU1 group: cloth.use and a shot's hole");
            // the click: two splits of one group and two small holes of that group
            var b = St(s, id).Cloth.Clone();
            var d = DrapeOf(s, b.Find(Top));
            var w = new ClothTornMesh(src);
            var le = b.FindLook(Top);
            uint g = ClothLooks.NextGroup(d.Tear, le);
            foreach (int v in new[] { 16, 30 })
                t.Check(ClothEdits.AppendTear(d, SplitOp(w, v, 900 + (uint)v, g, ClothTearOp.FlagDamage), w, out string why) >= 0, "QU1 group: the click's split " + v + " (" + why + ")");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.15f, 0.25f, 0, 0.02f, 950, ClothSmallHole.FromDamage, g), out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.35f, 0.15f, 0, 0.03f, 951, ClothSmallHole.FromDamage, g), out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b, LabelQuick)), "QU1 group: the click");
            string afterClick = St(s, id).Cloth.ToJson();
            // «Mend the last tear»: the last group's id read first, then the operations and the holes of that group, one entry
            b = St(s, id).Cloth.Clone();
            d = DrapeOf(s, b.Find(Top));
            uint last = d.Tear.LastGroupId();
            t.Check(last == g && ClothEdits.Untear(d, true, src, out _, out _) == 0, "QU1 group: the click's operations mended (group " + last + ")");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            t.Equal(2, ClothLooks.RemoveHolesOfGroup(b, Top, last), "QU1 group: the click's two small holes removed");
            int n0 = s.Commands.UndoList.Count;
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b, LabelMend)), "QU1 group: «Mend the last tear»");
            var lt = St(s, id).Cloth.FindLook(Top);
            t.Check(s.Commands.UndoList.Count == n0 + 1 && lt != null && lt.Holes.Count == 1 && lt.Holes[0].Seed == 77 && !DrapeOf(s, St(s, id).Cloth.Find(Top)).HasTear,
                "QU1 group: one entry; the shot's hole stays, the drape untorn");
            string afterMend = St(s, id).Cloth.ToJson();
            Kit.Ok(t, s.Commands.Undo(), "QU1 group: undo");
            t.Equal(afterClick, St(s, id).Cloth.ToJson(), "QU1 group: undo gives the click back to the byte (its holes with their group)");
            Kit.Ok(t, s.Commands.Redo(), "QU1 group: redo");
            t.Equal(afterMend, St(s, id).Cloth.ToJson(), "QU1 group: redo");
            t.Info("QU1 group: present: the click's group " + g + ", 2 operations and 2 small holes of it, 1 shot hole of group 0");
        }

        static ClothMeshArrays Grid()
        {
            var m = new ClothMeshArrays { VertexCount = N, Positions = new float[3 * N] };
            for (int j = 0; j <= W; j++)
                for (int i = 0; i <= W; i++)
                {
                    int v = j * (W + 1) + i;
                    m.Positions[3 * v] = i * 0.1f;
                    m.Positions[3 * v + 1] = j * 0.1f;
                }
            var ix = new List<int>();
            for (int j = 0; j < W; j++)
                for (int i = 0; i < W; i++)
                {
                    int a = j * (W + 1) + i, b = a + 1, c = a + W + 1, d = c + 1;
                    ix.AddRange(new[] { a, b, d, a, d, c });
                }
            m.SubMeshes.Add(ix.ToArray());
            return m;
        }

        /// <summary>A split of vertex v: the live triangles round it whose centroid lies right of it take a copy.</summary>
        static ClothTearOp SplitOp(ClothTornMesh w, int v, uint seed, uint group, byte flags)
        {
            var op = new ClothTearOp { Kind = ClothTearOp.KindBrush, Seed = seed, Group = group, Flags = flags, Path = new[] { w.Position(v, 0), w.Position(v, 1), w.Position(v, 2) } };
            int dup = w.VertexCount;
            op.Vertices.Add(ClothTearVertex.Split(v));
            for (int id = 0; id < w.TriangleTotal; id++)
            {
                if (!w.IsAlive(id)) continue;
                var c = new[] { w.Corner(id, 0), w.Corner(id, 1), w.Corner(id, 2) };
                if (!c.Contains(v)) continue;
                double cx = (w.Position(c[0], 0) + w.Position(c[1], 0) + w.Position(c[2], 0)) / 3.0;
                if (cx > w.Position(v, 0)) op.Triangles.Add(ClothTriangleChange.RepointOf(id, c[0] == v ? dup : c[0], c[1] == v ? dup : c[1], c[2] == v ? dup : c[2]));
            }
            return op;
        }

        static ClothDrape DrapeOf(SceneSession s, ClothPartEntry e) => e.Drape == null ? new ClothDrape(e.Vertices) : ClothBlobs.ReadDrape(Res(s).Get(e.Drape));

        static void Steps(TestRunner t)
        {
            var src = Grid();
            var s = Kit.Session();
            string id = AddChara(t, s);
            var b0 = new CharaCloth();
            ClothEdits.Use(b0, Top, null, null, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b0)), "QU1: cloth.use (the top)");
            int n0 = s.Commands.UndoList.Count;
            var states = new List<string> { St(s, id).Cloth.ToJson() };
            var labels = new List<string>();
            var rec = new EventRecorder(s);
            CharaCloth Copy() => St(s, id).Cloth.Clone();
            void Step(CharaCloth after, string label, string op, string key = null)
            {
                rec.Clear();
                Kit.Ok(t, Run(s, new ClothEditCommand(id, after, label), key), "QU1: " + op);
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].Path == ClothEditCommand.ChangePath, "QU1: " + op + " reports one NodeChanged(id, \"chara.cloth\")");
                states.Add(St(s, id).Cloth.ToJson());
                labels.Add(op);
                t.Equal(label, s.Commands.UndoList[0].Label, "QU1: " + op + ": its history label");
            }

            // Hole: a small hole on the skirt, which is not cloth (a look entry alone)
            var b = Copy();
            ClothLooks.AddHole(ClothLooks.Ensure(b, Skirt, out _), ClothSmallHole.Of(0.1f, 0.4f, 0.02f, 0.05f, 11, ClothSmallHole.FromTool), out _);
            Step(b, LabelHole, "a small hole on a garment that is not cloth");
            // Tear look: Fray width dragged over ten steps on the skirt: one entry under the drag's merge key
            int before = s.Commands.UndoList.Count;
            for (int i = 1; i <= 10; i++)
            {
                b = Copy();
                t.Check(ClothLooks.SetValues(b, Skirt, new JObject { [ClothValues.FrayWidth] = 0.1 + 0.01 * i }, out _) == null, "QU1: fray width step " + i);
                Kit.Ok(t, Run(s, new ClothEditCommand(id, b, LabelLook), "frayWidth:" + id), "QU1: fray width step " + i);
            }
            t.Check(s.Commands.UndoList.Count == before + 1 && s.Commands.UndoList[0].Label == LabelLook, "QU1: the slider's drag is one entry Tear look");
            states.Add(St(s, id).Cloth.ToJson());
            labels.Add("Fray width dragged");
            // Quick tear: three splits of one click (one group, from a damage set), two small holes and Fray the hems on the top
            b = Copy();
            var d = DrapeOf(s, b.Find(Top));
            var w = new ClothTornMesh(src);
            uint g = (d.Tear ?? new ClothTearLog()).NextGroup();
            foreach (int v in new[] { 9, 16, 23 })
                t.Check(ClothEdits.AppendTear(d, SplitOp(w, v, 500 + (uint)v, g, ClothTearOp.FlagDamage | ClothTearOp.FlagRagged), w, out string why) >= 0, "QU1: the click's split " + v + " (" + why + ")");
            ClothEdits.SetTornOffsets(d, ClothTearLog.TornOffsets(d));
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            var le = ClothLooks.Ensure(b, Top, out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.45f, 0.15f, 0, 0.02f, 600, ClothSmallHole.FromDamage), out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.15f, 0.45f, 0, 0.03f, 601, ClothSmallHole.FromDamage), out _);
            ClothLooks.SetValues(le, new JObject { [ClothValues.FrayHems] = true }, out _);
            Step(b, LabelQuick, "a damage click (one group of 3 operations, 2 small holes, frayed hems)");
            string tornDrape = St(s, id).Cloth.Find(Top).Drape;
            var dl = ClothBlobs.ReadDrape(Res(s).Get(tornDrape));
            t.Check(dl.Tear.Operations.Count == 3 && dl.Tear.GroupCount == 1 && dl.Tear.LastGroup().Count == 3, "QU1: the click's operations are one group in the stored drape");
            // Mend the last tear: the whole click back, with its small holes and frayed hems
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            t.Equal(0, ClothEdits.Untear(d, true, src, out _, out string why2), "QU1: Mend the last tear takes the click's 3 operations (" + why2 + ")");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            var lt = b.FindLook(Top);
            ClothLooks.RemoveHoles(lt, lt.Holes.Select((h, i) => (h, i)).Where(x => x.h.From == ClothSmallHole.FromDamage).Select(x => x.i).ToList());
            ClothLooks.SetValues(lt, new JObject { [ClothValues.FrayHems] = JValue.CreateNull() }, out _);
            ClothLooks.Prune(b, lt);
            Step(b, LabelMend, "Mend the last tear (the click whole)");
            t.Check(St(s, id).Cloth.FindLook(Top) == null && !DrapeOf(s, St(s, id).Cloth.Find(Top)).HasTear, "QU1: the top untorn, its look entry gone");
            // Remove small holes on the skirt
            b = Copy();
            ClothLooks.ClearHoles(b.FindLook(Skirt));
            Step(b, LabelMend, "Remove small holes");

            t.Info("QU1: present: " + labels.Count + " operations (" + string.Join(", ", labels) + ")");
            t.Equal(n0 + labels.Count, s.Commands.UndoList.Count, "QU1: one entry per operation");
            t.Check(states.Distinct().Count() == states.Count && states.Any(x => x.Contains("\"looks\"")), "QU1: present: every state differs, looks among them");
            for (int i = labels.Count - 1; i >= 0; i--)
            {
                Kit.Ok(t, s.Commands.Undo(), "QU1: undo " + labels[i]);
                t.Equal(states[i], St(s, id).Cloth.ToJson(), "QU1: undo " + labels[i] + " restores the block to the byte");
            }
            for (int i = 0; i < labels.Count; i++)
            {
                Kit.Ok(t, s.Commands.Redo(), "QU1: redo " + labels[i]);
                t.Equal(states[i + 1], St(s, id).Cloth.ToJson(), "QU1: redo " + labels[i]);
            }
            // back to the click: the drape's name is the stored one
            Kit.Ok(t, s.Commands.Undo(), "QU1: undo Remove small holes");
            Kit.Ok(t, s.Commands.Undo(), "QU1: undo the mend");
            t.Check(St(s, id).Cloth.Find(Top).Drape == tornDrape && Res(s).Contains(tornDrape) && St(s, id).Cloth.FindLook(Top).Holes.Count == 2, "QU1: undone, the torn drape (its SHA-256) and the click's holes are back");

            // a saved session holds the looks and the drape and loads them back
            var opts = Kit.FixedSave(ThumbnailMode.Placeholder, new ExtRegistry());
            var file = s.ToBytes(opts);
            var s2 = Kit.Session();
            var l = s2.Load(file, new LoadOptions { Registry = new ExtRegistry() });
            t.Check(l.Ok && !l.Findings.Any(x => x.Code.StartsWith("cloth.", StringComparison.Ordinal)), "QU1 file: it loads with no cloth finding (" + l + ")");
            if (l.Ok)
                t.Check(St(s, id).Cloth.ToJson() == St(s2, id).Cloth.ToJson() && Kit.Same(file, s2.ToBytes(opts)), "QU1 file: the block with its looks and the same file again");
        }
    }
}
