// Undressing, tearing and grabbing on the bus, the model's half: OU1 every operation that lasts — a slide's commit, a tear, a cut, a hole,
// «Mend tears», a grab re-targeted, a grab released, a follow's commit, tearable switched on, and a take-off (the item, the clothes state and the cloth block in one transaction) —
// is one history entry with its label that undo and redo restore to the byte, the drape blob's name (its SHA-256) included, and the torn mesh the drape replays to (its vertex
// count); a saved session loads them back. OU4 the tear values dragged merge into one entry. The runtime's half (the instance, the bake, the solve) is R's and C's. Synthetic
// meshes, ids and values only.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Tests
{
    using HS2Next.Save;
    using HS2Next.Save.Tests;

    public static class SceneTests_Tear73
    {
        static string AddChara(TestRunner t, SceneSession s) => s.AddChara(new CharaAppearance { Stored = Kit.GoldenContainer(t, true).Charas[Kit.GoldenChara].Clone() }).NewIds[0];

        static CharaNodeState St(SceneSession s, string id) => (CharaNodeState)s.Model.Find(id).State;
        static ResStore Res(SceneSession s) => s.Model.File.Res;

        const int W = 4;
        const int N = (W + 1) * (W + 1);
        static readonly ClothGarmentKey Top = new ClothGarmentKey("clothes:top", "o_top_tear", "test.mod#205", 240, N);

        // The labels (the ops' constants are C's; the bus takes any label).
        const string LabelSlide = "Slide", LabelTakeOff = "Take off", LabelTear = "Tear", LabelCut = "Cut", LabelHole = "Hole", LabelMend = "Mend tears";
        const string LabelGrab = "Grab", LabelRelease = "Release grab", LabelFollow = "Grab follows";

        static CommandResult Run(SceneSession s, ISceneCommand c, string key = null) => s.Commands.Execute(c, new ExecuteOptions { MergeKey = key, Record = HistoryMode.Record });

        public static void Run(TestRunner t)
        {
            Steps(t);
            Merge(t);
        }

        /// <summary>A 4 x 4 grid, one submesh, positions and one UV channel.</summary>
        static ClothMeshArrays Grid()
        {
            var m = new ClothMeshArrays { VertexCount = N, Positions = new float[3 * N] };
            m.UvDims[0] = 2;
            m.Uvs[0] = new float[2 * N];
            for (int j = 0; j <= W; j++)
                for (int i = 0; i <= W; i++)
                {
                    int v = j * (W + 1) + i;
                    m.Positions[3 * v] = i * 0.1f;
                    m.Positions[3 * v + 1] = j * 0.1f;
                    m.Uvs[0][2 * v] = i / (float)W;
                    m.Uvs[0][2 * v + 1] = j / (float)W;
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

        /// <summary>A split of vertex <paramref name="v"/>: the live triangles round it whose centroid lies right of it take a copy.</summary>
        static ClothTearOp SplitOp(ClothTornMesh w, int v, byte kind)
        {
            var op = new ClothTearOp { Kind = kind, Pull = new[] { 1f, 0f, 0f }, Path = new[] { w.Position(v, 0), w.Position(v, 1), w.Position(v, 2) } };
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

        /// <summary>A cut through triangle <paramref name="id"/>: a vertex half-way along its first edge, the triangle re-pointed to one half and the other half appended from it, then
        /// the new vertex split so the appended half takes the copy.</summary>
        static ClothTearOp CutOp(ClothTornMesh w, int id)
        {
            var op = new ClothTearOp { Kind = ClothTearOp.KindCut, Path = new[] { 0f, 0f, 0f, 0.1f, 0.1f, 0f } };
            int c0 = w.Corner(id, 0), c1 = w.Corner(id, 1), c2 = w.Corner(id, 2);
            int x = w.VertexCount, y = x + 1;
            op.Vertices.Add(new ClothTearVertex(Math.Min(c0, c1), Math.Max(c0, c1), 0.5f));
            op.Vertices.Add(ClothTearVertex.Split(x));
            op.Triangles.Add(ClothTriangleChange.RepointOf(id, x, c1, c2));
            op.Triangles.Add(ClothTriangleChange.AppendOf(id, c0, y, c2, w.SubMeshOf(id)));
            return op;
        }

        static ClothDrape DrapeOf(SceneSession s, ClothPartEntry e) => e.Drape == null ? new ClothDrape(e.Vertices) : ClothBlobs.ReadDrape(Res(s).Get(e.Drape));

        /// <summary>The vertex count of the torn mesh the entry's drape replays to (n untorn), or -1 when it does not replay.</summary>
        static int TornCount(SceneSession s, ClothPartEntry e, ClothMeshArrays src)
        {
            if (e == null) return -1;
            var m = ClothTearLog.ReplayOf(DrapeOf(s, e), src, out _, out _);
            return m?.VertexCount ?? -1;
        }

        // ---------------- OU1: one entry per operation ----------------

        static void Steps(TestRunner t)
        {
            var src = Grid();
            var s = Kit.Session();
            string id = AddChara(t, s);
            var rec = new EventRecorder(s);
            var b0 = new CharaCloth();
            ClothEdits.Use(b0, Top, null, null, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b0)), "OU1: cloth.use");
            int n0 = s.Commands.UndoList.Count;
            var states = new List<string> { St(s, id).Cloth.ToJson() };
            var drapes = new List<string> { St(s, id).Cloth.Find(Top)?.Drape };
            var counts = new List<int> { TornCount(s, St(s, id).Cloth.Find(Top), src) };
            var items = new List<int> { s.Model.Count };
            var labels = new List<string>();
            CharaCloth Copy() => St(s, id).Cloth.Clone();
            void Done(string label, string op)
            {
                states.Add(St(s, id).Cloth.ToJson());
                drapes.Add(St(s, id).Cloth.Find(Top)?.Drape);
                counts.Add(TornCount(s, St(s, id).Cloth.Find(Top), src));
                items.Add(s.Model.Count);
                labels.Add(op);
                t.Equal(label, s.Commands.UndoList[0].Label, "OU1: " + op + ": its history label");
            }
            void Step(CharaCloth after, string label, string op)
            {
                rec.Clear();
                Kit.Ok(t, Run(s, new ClothEditCommand(id, after, label)), "OU1: " + op);
                t.Check(rec.Batches.Count == 1 && rec.Batches[0].Changes.Count == 1 && rec.Batches[0].Changes[0].Path == ClothEditCommand.ChangePath, "OU1: " + op + " reports one NodeChanged(id, \"chara.cloth\")");
                Done(label, op);
            }
            // The drape's working mesh: the replay of what the block holds now.
            ClothTornMesh Working(ClothDrape d) => ClothTearLog.ReplayOf(d, src, out _, out _);

            // «Cloth»: tearable switched on.
            var b = Copy();
            t.Check(ClothEdits.SetValues(b.Find(Top), JObject.Parse("{\"tearable\": true}"), out bool ch) == null && ch, "OU1: «Tears when pulled» on");
            Step(b, ClothEditCommand.LabelCloth, "tearable on");
            // A slide's commit: the drape's offsets (untorn).
            b = Copy();
            var d = DrapeOf(s, b.Find(Top));
            for (int i = 0; i < 3 * N; i++) d.Offsets[i] = -0.01f * (i % 3 == 1 ? 1 : 0);
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelSlide, "a slide's commit");
            // A tear: a split of the middle vertex.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            var w = Working(d);
            t.Equal(0, ClothEdits.AppendTear(d, SplitOp(w, 12, ClothTearOp.KindBrush), w, out string why), "OU1: the tear appended (" + why + ")");
            ClothEdits.SetTornOffsets(d, ClothTearLog.TornOffsets(d));
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelTear, "a tear");
            // A cut through triangle 0.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            w = Working(d);
            t.Equal(1, ClothEdits.AppendTear(d, CutOp(w, 0), w, out why), "OU1: the cut appended (" + why + ")");
            var torn = ClothTearLog.TornOffsets(d);
            torn[3 * (N + 2)] += 0.02f;
            ClothEdits.SetTornOffsets(d, torn);
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelCut, "a cut");
            // A hole: the last two triangles removed.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            w = Working(d);
            var hole = new ClothTearOp { Kind = ClothTearOp.KindHole, Path = new[] { 0.35f, 0.35f, 0f }, Radius = 0.05f };
            hole.Triangles.Add(ClothTriangleChange.RemoveOf(30));
            hole.Triangles.Add(ClothTriangleChange.RemoveOf(31));
            t.Equal(2, ClothEdits.AppendTear(d, hole, w, out why), "OU1: the hole appended (" + why + ")");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelHole, "a hole");
            // «Mend the last tear».
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            t.Equal(2, ClothEdits.Untear(d, true, src, out var wm, out why), "OU1: the last tear mended (" + why + ")");
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelMend, "Mend the last tear");
            // A grab made and re-targeted («Grab», cloth.grab.move), then released.
            b = Copy();
            ClothEdits.Grab(b.Find(Top), 7, 0.05f, ClothPoint.World(new Vec3(0, 10, 1)), 1.6e-6f, out _);
            Step(b, LabelGrab, "a grab made");
            b = Copy();
            t.Check(ClothEdits.MoveGrab(b.Find(Top), "g1", ClothPoint.Of(id, "cf_J_Hand_R", Vec3.Zero), out ch) == null && ch, "OU1: the grab re-targeted to the hand");
            t.Check(ClothEdits.MoveGrab(b.Find(Top), "g9", ClothPoint.World(Vec3.Zero), out _) != null, "OU1: a grab that is not there is refused");
            Step(b, LabelGrab, "cloth.grab.move");
            // A follow's commit: the drape's offsets over the torn mesh.
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            torn = ClothTearLog.TornOffsets(d);
            for (int i = 0; i < torn.Length; i++) torn[i] += 0.005f;
            ClothEdits.SetTornOffsets(d, torn);
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            Step(b, LabelFollow, "a follow's commit");
            b = Copy();
            t.Equal(1, ClothEdits.Release(b.Find(Top), "g1"), "OU1: the grab released");
            Step(b, LabelRelease, "Release grab");
            // «Take off»: the item, the clothes state and the cloth block in one transaction.
            rec.Clear();
            var tx = s.Commands.Begin(LabelTakeOff);
            string item = s.NewId();
            var r1 = tx.Execute(new AddNodesCommand(new[] { new NodeSpec { Doc = NodeDefaults.Item(item, new ItemNodeState { Ref = "test.mod#9" }) } }, LabelTakeOff));
            var clothes = (int[])(St(s, id).State.Clothes ?? new int[8]).Clone();
            clothes[0] = 2;
            var r2 = tx.Set(id, "chara.state.clothes", clothes);
            b = Copy();
            d = DrapeOf(s, b.Find(Top));
            d.Offsets[0] = 0.25f;
            ClothEdits.StoreDrape(b.Find(Top), d, Res(s));
            var r3 = tx.Execute(new ClothEditCommand(id, b, LabelTakeOff));
            Kit.Ok(t, tx.Commit(), "OU1: the take-off's transaction (" + r1.Status + ", " + r2.Status + ", " + r3.Status + ")");
            t.Check(s.Model.Find(item) != null && St(s, id).State.Clothes[0] == 2, "OU1: the item there, the top's state off");
            Done(LabelTakeOff, "Take off");

            t.Info("OU1: present: " + labels.Count + " operations (" + string.Join(", ", labels) + "); torn vertex counts " + string.Join(",", counts));
            t.Equal(n0 + labels.Count, s.Commands.UndoList.Count, "OU1: one entry per operation");
            t.Check(counts.Max() > N && drapes.Where(x => x != null).Distinct().Count() >= 6, "OU1: present: the tears changed the mesh and the drape's name");
            for (int i = labels.Count - 1; i >= 0; i--)
            {
                Kit.Ok(t, s.Commands.Undo(), "OU1: undo " + labels[i]);
                var e = St(s, id).Cloth.Find(Top);
                t.Check(states[i] == St(s, id).Cloth.ToJson() && drapes[i] == e?.Drape && counts[i] == TornCount(s, e, src) && items[i] == s.Model.Count,
                    "OU1: undo " + labels[i] + " restores the block to the byte, the drape (its SHA-256), the torn mesh (" + counts[i] + " vertices) and the nodes");
            }
            t.Check(St(s, id).State.Clothes == null || St(s, id).State.Clothes[0] != 2, "OU1: undone, the top's state is on again");
            for (int i = 0; i < labels.Count; i++)
            {
                Kit.Ok(t, s.Commands.Redo(), "OU1: redo " + labels[i]);
                var e = St(s, id).Cloth.Find(Top);
                t.Check(states[i + 1] == St(s, id).Cloth.ToJson() && drapes[i + 1] == e?.Drape && counts[i + 1] == TornCount(s, e, src) && items[i + 1] == s.Model.Count, "OU1: redo " + labels[i]);
            }
            foreach (var nm in states.SelectMany(x => CharaCloth.Parse(x).ResNames()).Distinct())
                t.Check(Res(s).Contains(nm), "OU1: every blob a state names is in the scene's resources: " + nm.Substring(4, 8));

            // A saved session holds the torn drape and loads it back.
            var opts = Kit.FixedSave(ThumbnailMode.Placeholder, new ExtRegistry());
            var file = s.ToBytes(opts);
            var s2 = Kit.Session();
            var l = s2.Load(file, new LoadOptions { Registry = new ExtRegistry() });
            t.Check(l.Ok && !l.Findings.Any(x => x.Code.StartsWith("cloth.", StringComparison.Ordinal)), "OU1 file: it loads with no cloth finding (" + l + ")");
            if (l.Ok)
            {
                var e2 = St(s2, id).Cloth.Find(Top);
                t.Check(St(s, id).Cloth.ToJson() == St(s2, id).Cloth.ToJson() && TornCount(s2, e2, src) == counts[counts.Count - 1] && Kit.Same(file, s2.ToBytes(opts)),
                    "OU1 file: the block, the torn drape (" + counts[counts.Count - 1] + " vertices) and the same file again");
            }
        }

        // ---------------- OU4: the tear values dragged merge ----------------

        static void Merge(TestRunner t)
        {
            var s = Kit.Session();
            string id = AddChara(t, s);
            var b0 = new CharaCloth();
            ClothEdits.Use(b0, Top, null, null, out _);
            Kit.Ok(t, Run(s, new ClothEditCommand(id, b0)), "OU4: cloth.use");
            foreach (var (name, from, step) in new[] { ("tearLimit", 6.0, 0.5), ("tearOpen", 0.02, 0.002) })
            {
                int n = s.Commands.UndoList.Count;
                string start = St(s, id).Cloth.ToJson();
                for (int i = 1; i <= 20; i++)
                {
                    var b = St(s, id).Cloth.Clone();
                    t.Check(ClothEdits.SetValues(b.Parts[0], new JObject { [name] = from + i * step }, out _) == null, "OU4: " + name + " step " + i + " within its limits");
                    Kit.Ok(t, Run(s, new ClothEditCommand(id, b), name + ":" + id), "OU4: " + name + " step " + i);
                }
                t.Check(s.Commands.UndoList.Count == n + 1 && Math.Abs(St(s, id).Cloth.Parts[0].Values.Get(name).Value<double>() - (from + 20 * step)) < 1e-5, "OU4: a drag of " + name + " is one entry");
                Kit.Ok(t, s.Commands.Undo(), "OU4: undo the " + name + " drag");
                t.Equal(start, St(s, id).Cloth.ToJson(), "OU4: undo goes back before the drag of " + name);
                Kit.Ok(t, s.Commands.Redo(), "OU4: redo");
            }
            t.Info("OU4: present: two drags of 20 steps (tearLimit 6 -> 16, tearOpen 0.02 -> 0.06)");
            int m = s.Commands.UndoList.Count;
            for (int i = 0; i < 5; i++)
            {
                var b = St(s, id).Cloth.Clone();
                ClothEdits.SetValues(b.Parts[0], new JObject { ["tearable"] = i % 2 == 0 }, out _);
                Kit.Ok(t, Run(s, new ClothEditCommand(id, b), "tearable:" + id), "OU4: «Tears when pulled» flicked " + i);
            }
            t.Equal(m + 1, s.Commands.UndoList.Count, "OU4: a switch flicked under one merge key is one entry");
            t.Check(St(s, id).Cloth.Parts[0].Values.Get("tearable")?.Value<bool>() == true, "OU4: it ends on");
        }
    }
}
