// The drape tools' additions to the cloth blocks and blobs (format revision 6 widened, no new revision): a character's `masks` (upper, lower, bra: game, off or coverage), the scene's
// `resettleAuto`, the garment definition's section 5 (removed triangles), the drape's version 2 with sections (frozen vertices, weights, added bones), the new values, the obstacles an
// import carries and the grabs it and a duplicate remap, a store row applied to a garment. DS1 every file and blob without the new members keeps its bytes (the committed fixture of
// revision 6, an offsets-only drape as version 1); DS2 a scene with every new member writes, reads and writes again byte for byte; DS3 version 2 read and written, unknown sections kept
// in order, an offsets-only drape written as version 1; DS4 section 5 bit by bit and a count that is not the mesh's (cloth.defMismatch); DS5 the limits and states (cloth.limit,
// cloth.range); DS6 the import's obstacles; DS7 the grab remap; DS8 a store row on a garment (cloth.defMismatch for another; the broken seams follow by vertex pair). The fixture
// Tests/SaveFormat/fixtures/cloth/scene_r6_drape.hs2nscene is what this writer writes for FixtureScene(). Synthetic ids and values only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save.Tests
{
    public static class DocTests_Drape72
    {
        static string Id(int n) => DocTests_Cloth.Id(n);

        public static readonly string CharaA = Id(0xe1), CharaB = Id(0xe2), CharaC = Id(0xe3), ItemA = Id(0xe4), ItemB = Id(0xe5);
        public const int TopTriangles = 30;

        static string Text(byte[] b) => new UTF8Encoding(false).GetString(b);
        static string Names(JToken o) => string.Join(",", ((JObject)o).Properties().Select(p => p.Name));
        static bool Same(byte[] a, byte[] b) => a != null && b != null && a.SequenceEqual(b);
        static int FormatOf(byte[] file) => (int)JObject.Parse(Text(ContainerReader.Read(file).Get("manifest.json").Data))["formatVersion"];
        static byte[] EntryBytes(byte[] file, string name) => ContainerReader.Read(file).Get(name)?.Data;
        static JObject Entry(byte[] file, string name) => JObject.Parse(Text(EntryBytes(file, name)));
        static CharaNodeState CharaOf(SceneContainer c, string id) => (CharaNodeState)c.Scene.Find(id).State;
        static string TempOf(TestRunner t) => t.TempDir ?? Path.GetTempPath();
        static bool Bits(float a, float b) => BitConverter.ToInt32(BitConverter.GetBytes(a), 0) == BitConverter.ToInt32(BitConverter.GetBytes(b), 0);

        // ---------------- the new members ----------------

        /// <summary>The top's definition of DocTests_Cloth with section 5 (triangles 0, 9, 10 and 29 of 30 removed), the drape tools' values and an unknown section 9.</summary>
        public static ClothDefinition Definition()
        {
            var d = DocTests_Cloth.Definition();
            var removed = new bool[TopTriangles];
            removed[0] = removed[9] = removed[10] = removed[29] = true;
            ClothEdits.SetRemoved(d, removed);
            ClothValues.SetMany(d.Values, JObject.Parse("{\"doubleSided\": true, \"shrink\": 0.06, \"compression\": 0.5}"), DocTests_Cloth.TopKey.Part, ClothValueScope.Part, out _);
            d.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 7, 7 } });
            return d;
        }

        /// <summary>A drape of the top with every section: offsets (DocTests_Cloth's floats at their ends), vertices 1, 5, 8, 23 frozen, weights on every vertex, two added bones and
        /// an unknown section 9.</summary>
        public static ClothDrape Drape(int vertices = DocTests_Cloth.TopVertices)
        {
            var d = DocTests_Cloth.Drape(vertices);
            ClothEdits.SetFrozen(d, new[] { 1, 5, 8, vertices - 1 }, true);
            d.BoneIndices = new ushort[4 * vertices];
            d.BoneWeights = new float[4 * vertices];
            for (int v = 0; v < vertices; v++)
            {
                for (int j = 0; j < 4; j++) d.BoneIndices[4 * v + j] = (ushort)((v + j * 3) % 12);
                d.BoneWeights[4 * v] = 0.5f;
                d.BoneWeights[4 * v + 1] = 0.25f;
                d.BoneWeights[4 * v + 2] = 0.2f + v * 1e-3f;
                d.BoneWeights[4 * v + 3] = 0.05f - v * 1e-3f;
            }
            d.AddedBones.Add(new ClothAddedBone { Path = "cf_J_Spine01/cf_J_Spine02", BindPose = Enumerable.Range(0, 16).Select(i => i % 5 == 0 ? 1f : i * 0.125f).ToArray() });
            d.AddedBones.Add(new ClothAddedBone { Path = "cf_J_Hips/腰", BindPose = Enumerable.Range(0, 16).Select(i => -0f + i * -0.0625f).ToArray() });
            d.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 1, 2, 3 } });
            return d;
        }

        /// <summary>DocTests_Cloth's block with this definition and drape on the top and the masks upper coverage, lower off; the blobs go into <paramref name="res"/> when given.</summary>
        public static CharaCloth Block(ResStore res = null)
        {
            var b = DocTests_Cloth.Block();
            var defBytes = ClothBlobs.WriteDefinition(Definition());
            var drapeBytes = ClothBlobs.WriteDrape(Drape());
            if (res != null)
            {
                ClothBlobs.AddTo(res, defBytes);
                ClothBlobs.AddTo(res, drapeBytes);
            }
            var top = b.Find(DocTests_Cloth.TopKey);
            top.Def = ClothBlobs.ResName(defBytes);
            top.Drape = ClothBlobs.ResName(drapeBytes);
            ClothValues.SetMany(top.Values, JObject.Parse("{\"avoidOthers\": true, \"shrinkMovedOnly\": false, \"shrinkMoved\": 0.05, \"weightReach\": 0.4}"), top.Part, ClothValueScope.Part, out _);
            ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Off, null, out _);
            return b;
        }

        /// <summary>A character's block with the bra's mask off and nothing else.</summary>
        public static CharaCloth MasksOnly()
        {
            var b = new CharaCloth();
            ClothEdits.SetMasks(b, null, null, ClothMaskSet.Off, out _);
            return b;
        }

        /// <summary>DocTests_Cloth's scene block with the automatic re-settle on.</summary>
        public static SceneClothWorld World()
        {
            var w = DocTests_Cloth.World();
            w.ResettleAuto = true;
            return w;
        }

        // ---------------- the fixture ----------------

        public const string FixtureFile = "scene_r6_drape.hs2nscene";
        public const string FixtureTitle = "Drape fixture scene";

        public static string FixturePath(string fixturesRoot) => Path.Combine(fixturesRoot ?? "", "fixtures", "cloth", FixtureFile);

        /// <summary>Three synthetic characters (no card data): the first with <see cref="Block"/>, the second with <see cref="MasksOnly"/>, the third with none; two items and
        /// <see cref="World"/> (obstacles on the two items).</summary>
        public static SceneContainer FixtureScene()
        {
            var s = new SceneContainer { Title = FixtureTitle };
            s.Scene.Nodes.Add(new SceneNode(CharaA, new CharaNodeState { Cloth = Block(s.Res) }) { Order = 0 });
            s.PlaceCharacter(CharaA, InfraFixtures.SmallChara(1));
            s.Scene.Nodes.Add(new SceneNode(CharaB, new CharaNodeState { Cloth = MasksOnly() }) { Order = 1 });
            s.PlaceCharacter(CharaB, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(CharaC, new CharaNodeState()) { Order = 2 });
            s.PlaceCharacter(CharaC, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(ItemA, new ItemNodeState { Ref = "test.mod#1" }) { Order = 3 });
            s.Scene.Nodes.Add(new SceneNode(ItemB, new ItemNodeState { Ref = "test.mod#2" }) { Order = 4 });
            var w = World();
            w.Obstacles.Clear();
            ClothEdits.SetObstacle(w, ItemA, true, ClothObstacle.ShapeMesh, out _);
            ClothEdits.SetObstacle(w, ItemB, true, null, out _);
            s.Scene.Cloth = w;
            return s;
        }

        /// <summary>Writes the fixture once (refuses an existing file); returns its size.</summary>
        public static long WriteFixture(string fixturesRoot)
        {
            string path = FixturePath(fixturesRoot);
            if (File.Exists(path)) throw new InvalidOperationException("the fixture is never regenerated: " + path + " exists");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var r = FixtureScene().Save(path, DocTests_Cloth.FixtureOptions());
            if (!r.Ok) throw new InvalidOperationException(r.Error.Message);
            return new FileInfo(path).Length;
        }

        public static void Run(TestRunner t)
        {
            DS1(t);
            DS2(t);
            DS3(t);
            DS4(t);
            DS5(t);
            DS6(t);
            DS7(t);
            DS8(t);
        }

        // ---------------- DS1: what holds no new member keeps its bytes ----------------

        static void DS1(TestRunner t)
        {
            // The committed fixture of revision 6 (7.1's members only): loaded and written again with its options, the whole file byte for byte; and what this writer writes for it.
            string path = DocTests_Cloth.FixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "DS1: 7.1's fixture " + path + " present"); return; }
            var file = File.ReadAllBytes(path);
            var l = SceneContainer.Load(file, InfraFixtures.LOpts());
            t.Check(l.Ok && !l.NewerFormat && l.Findings.Count == 0, "DS1: 7.1's cloth fixture loads with no finding (" + l + ")");
            if (!l.Ok) return;
            var again = l.Value.ToBytes(DocTests_Cloth.FixtureOptions());
            t.Check(Same(file, again), "DS1: 7.1's cloth fixture written again byte for byte (the whole file)\n    " + DocIo.FirstDiff(file, again));
            t.Check(Same(file, DocTests_Cloth.FixtureScene().ToBytes(DocTests_Cloth.FixtureOptions())), "DS1: and it is what this writer writes for 7.1's fixture scene");
            string sj = Text(EntryBytes(file, "scene.json"));
            t.Check(!sj.Contains("\"masks\"") && !sj.Contains("\"resettleAuto\""), "DS1: it holds no new member");
            int drapes = 0;
            foreach (var e in ContainerReader.Read(file).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsDrape(x.Data)))
            {
                drapes++;
                var d = ClothBlobs.ReadDrape(e.Data);
                var w = ClothBlobs.WriteDrape(d);
                t.Check(InfraFixtures.U16(e.Data, 4) == 1 && d.OffsetsOnly && Same(e.Data, w) && ClothBlobs.ResName(w) == e.Name, "DS1: its drape " + e.Name.Substring(4, 8) + " reads as version 1 and is written again to the byte, the same name");
            }
            t.Info("DS1: present: 7.1's fixture " + file.Length + " bytes, " + drapes + " drape blob(s); the committed files of every revision run in DocTests_Cloth's ES1, the real files on both save layers");
            t.Check(drapes >= 1, "DS1: present: a drape in 7.1's fixture (" + drapes + ")");

            // An offsets-only drape is version 1, whatever empty extras it holds: the bytes laid out by hand (header, then the floats).
            var plain = DocTests_Cloth.Drape(DocTests_Cloth.TopVertices, 3);
            var hand = new List<byte>();
            hand.AddRange(Encoding.ASCII.GetBytes("HNCS"));
            hand.AddRange(BitConverter.GetBytes((ushort)1));
            hand.AddRange(BitConverter.GetBytes((ushort)0));
            hand.AddRange(BitConverter.GetBytes((uint)plain.Vertices));
            foreach (var f in plain.Offsets) hand.AddRange(BitConverter.GetBytes(f));
            t.Check(Same(hand.ToArray(), ClothBlobs.WriteDrape(plain)), "DS1: an offsets-only drape: version 1, the bytes of revision 6's drapes");
            var extras = DocTests_Cloth.Drape(DocTests_Cloth.TopVertices, 3);
            extras.Frozen = new bool[extras.Vertices];
            t.Check(extras.OffsetsOnly && Same(hand.ToArray(), ClothBlobs.WriteDrape(extras)), "DS1: frozen flags all clear: still version 1, the same bytes");
            ClothEdits.SetFrozen(extras, new[] { 3 }, true);
            ClothEdits.SetFrozen(extras, new[] { 3 }, false);
            t.Check(extras.Frozen == null && Same(hand.ToArray(), ClothBlobs.WriteDrape(extras)), "DS1: frozen and thawed again: version 1, the same bytes");

            // Blocks without the new members: no member written, no revision raised by an all-game mask object.
            var small = DocTests_Cloth.Small();
            string before = small.ToJson();
            small.Masks = new ClothMaskSet();
            t.Check(small.ToJson() == before && !before.Contains("masks"), "DS1: masks all game write nothing");
            var empty = new CharaCloth();
            ClothEdits.SetMasks(empty, ClothMaskSet.Game, ClothMaskSet.Game, ClothMaskSet.Game, out bool chg);
            t.Check(empty.IsEmpty && !chg, "DS1: a block with every switch game is empty");
            var w0 = DocTests_Cloth.World();
            t.Check(!w0.ToJson().Contains("resettleAuto") && !w0.ResettleAuto, "DS1: the scene block without resettleAuto writes none");
            t.Check(new SceneClothWorld { ResettleAuto = false }.IsEmpty, "DS1: resettleAuto false is the default: an empty scene block");
            var s = InfraFixtures.SmallScene(1, 0);
            var b0 = s.ToBytes(InfraFixtures.Opts());
            ((CharaNodeState)s.Scene.Nodes[0].State).Cloth = empty;
            s.Scene.Cloth = new SceneClothWorld { ResettleAuto = false };
            t.Check(Same(b0, s.ToBytes(InfraFixtures.Opts())) && FormatOf(b0) == 1, "DS1: a scene given both at their defaults keeps its bytes and its revision");
        }

        // ---------------- DS2: round trip ----------------

        static void DS2(TestRunner t)
        {
            var res = new ResStore();
            var b = Block(res);
            var f = new FindingList();
            var back = CharaCloth.Parse(b.ToJson(), f);
            t.Check(Same(b.ToBytes(), back.ToBytes()) && f.Count == 0, "DS2: the block with masks: write -> read -> write byte-stable, no finding (" + f + ")");
            t.Equal("parts,chains,masks", Names(b.ToJObject()), "DS2: masks after chains");
            t.Equal("{\"upper\":\"coverage\",\"lower\":\"off\"}", b.ToJObject()["masks"].ToString(Newtonsoft.Json.Formatting.None), "DS2: each switch only when not game, in the order upper, lower, bra");
            t.Check(back.Masks.AppliedUpper == ClothMaskSet.Coverage && back.Masks.AppliedLower == ClothMaskSet.Off && back.Masks.AppliedBra == ClothMaskSet.Game, "DS2: the switches read back");
            var odd = CharaCloth.Parse("{\"masks\": {\"bra\": \"off\"}, \"strands\": {\"g\": 1}}");
            t.Equal("masks,strands", Names(odd.ToJObject()), "DS2: masks before strands");
            var mo = MasksOnly();
            t.Check(!mo.IsEmpty && mo.ToJson() == "{\n  \"masks\": {\n    \"bra\": \"off\"\n  }\n}", "DS2: a block holding only masks is not empty; its exact text");
            var top = (JObject)b.ToJObject()["parts"][1];
            t.Equal("maxDistance,friction,settleSteps,avoidOthers,shrinkMovedOnly,shrinkMoved,weightReach", Names(top["values"]), "DS2: the new values after 7.1's, in the table's order");

            var w = World();
            var fw = new FindingList();
            var wb = SceneClothWorld.Parse(w.ToJson(), fw);
            t.Check(Same(w.ToBytes(), wb.ToBytes()) && fw.Count == 0 && wb.ResettleAuto, "DS2: the scene block with resettleAuto: byte-stable, no finding");
            t.Equal("voxel,skinOffset,substeps,maxSubsteps,floor,others,jumpDistance,resettleAuto,obstacles", Names(w.ToJObject()), "DS2: resettleAuto after jumpDistance, before obstacles");
            t.Check(new SceneClothWorld { ResettleAuto = true }.ToJson() == "{\n  \"resettleAuto\": true\n}" && !new SceneClothWorld { ResettleAuto = true }.IsEmpty, "DS2: written only when true; a block holding only it is not empty");
            t.Check(ClothValues.Get(wb, ClothValues.ResettleAuto).Value<bool>() && ClothValues.Scene(wb).ResettleAuto && !ClothValues.Scene(null).ResettleAuto, "DS2: resettleAuto as it acts");

            // The blobs: write, read, write.
            var defBytes = ClothBlobs.WriteDefinition(Definition());
            var dback = ClothBlobs.ReadDefinition(defBytes);
            t.Check(Same(defBytes, ClothBlobs.WriteDefinition(dback)) && dback.RemovedCount == 4 && dback.Values.Has("doubleSided") && dback.Unknown.Count == 1, "DS2: the definition with section 5, new values and section 9: byte-stable");
            var pv = ClothValues.Part(null, dback.Values, dback.Layer, "clothes:top");
            t.Check(pv.DoubleSided && pv.Shrink == 0.06f && pv.Compression == 0.5f && !pv.AvoidOthers && pv.ShrinkMovedOnly && pv.ShrinkMoved == 0.02f && pv.WeightReach == 0.3f,
                "DS2: the definition's values act, the others at their defaults");
            var pe = ClothValues.Part(top["values"] is JObject jv ? ClothValueSet.From(jv) : null, dback.Values, dback.Layer, "clothes:top");
            t.Check(pe.AvoidOthers && !pe.ShrinkMovedOnly && pe.ShrinkMoved == 0.05f && pe.WeightReach == 0.4f && pe.DoubleSided, "DS2: the entry's over the definition's");
            var d0 = ClothValues.Part(null, null, null, "clothes:top");
            t.Check(!d0.DoubleSided && !d0.AvoidOthers && d0.Shrink == 0f && d0.ShrinkMovedOnly && d0.ShrinkMoved == 0.02f && d0.Compression == 0.9f && d0.WeightReach == 0.3f,
                "DS2: the new values' defaults as they act (14.4)");
            var drapeBytes = ClothBlobs.WriteDrape(Drape());
            t.Check(Same(drapeBytes, ClothBlobs.WriteDrape(ClothBlobs.ReadDrape(drapeBytes))), "DS2: the version-2 drape: byte-stable");

            // A scene with every new member: save -> load -> save byte-identical, revision 6.
            var sc = FixtureScene();
            var f1 = sc.ToBytes(DocTests_Cloth.FixtureOptions());
            t.Equal(6, FormatOf(f1), "DS2: written as revision 6");
            var l = SceneContainer.Load(f1, InfraFixtures.LOpts());
            t.Check(l.Ok && !l.NewerFormat && l.Findings.Count == 0, "DS2: it loads with no finding (" + l + ")");
            if (!l.Ok) return;
            var f2 = l.Value.ToBytes(DocTests_Cloth.FixtureOptions());
            t.Check(Same(f1, f2), "DS2: save -> load -> save byte-identical\n    " + DocIo.FirstDiff(f1, f2));
            t.Equal(Block().ToJson(), CharaOf(l.Value, CharaA).Cloth.ToJson(), "DS2: the block read back");
            t.Equal(MasksOnly().ToJson(), CharaOf(l.Value, CharaB).Cloth.ToJson(), "DS2: the masks-only block read back");
            t.Check(l.Value.Scene.Cloth != null && l.Value.Scene.Cloth.ResettleAuto, "DS2: the scene block read back with resettleAuto");
            var resEntries = ContainerReader.Read(f1).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal)).ToList();
            t.Check(resEntries.Count == 2 && resEntries.Any(x => Same(x.Data, defBytes)) && resEntries.Any(x => Same(x.Data, drapeBytes)), "DS2: the definition and the version-2 drape are the file's res entries");
            var onlyMasks = InfraFixtures.SmallScene(1, 0);
            ((CharaNodeState)onlyMasks.Scene.Nodes[0].State).Cloth = MasksOnly();
            t.Equal(6, FormatOf(onlyMasks.ToBytes(InfraFixtures.Opts())), "DS2: a character holding only masks makes the scene revision 6");
            var onlyAuto = InfraFixtures.SmallScene(1, 0);
            onlyAuto.Scene.Cloth = new SceneClothWorld { ResettleAuto = true };
            t.Equal(6, FormatOf(onlyAuto.ToBytes(InfraFixtures.Opts())), "DS2: a scene block holding only resettleAuto: revision 6");

            int present = new[] { b.ToJObject()["masks"]?["upper"], b.ToJObject()["masks"]?["lower"], mo.ToJObject()["masks"]?["bra"], w.ToJObject()["resettleAuto"] }.Count(x => x != null);
            present += new[] { "avoidOthers", "shrinkMovedOnly", "shrinkMoved", "weightReach" }.Count(n => top["values"]?[n] != null) + new[] { "doubleSided", "shrink", "compression" }.Count(n => dback.Values.Has(n));
            present += (dback.RemovedCount > 0 ? 1 : 0) + DrapeSections(drapeBytes).Count(id => id >= 1 && id <= 4);
            t.Info("DS2: present: " + present + " new members written (3 switches, resettleAuto, 7 values, section 5, drape sections 1-4)");
            t.Equal(16, present, "DS2: each new member present");

            // The committed fixture of the new members.
            string path = FixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "DS2: fixture " + path + " present"); return; }
            var fixture = File.ReadAllBytes(path);
            t.Check(Same(fixture, f1), "DS2: the committed fixture " + FixtureFile + " is what this writer writes for FixtureScene()\n    " + DocIo.FirstDiff(fixture, f1));
            var lf = SceneContainer.Load(fixture, InfraFixtures.LOpts());
            t.Check(lf.Ok && lf.Findings.Count == 0 && Same(fixture, lf.Value.ToBytes(DocTests_Cloth.FixtureOptions())), "DS2: and it reads and writes back byte for byte");
        }

        static List<int> DrapeSections(byte[] b)
        {
            var ids = new List<int>();
            if (InfraFixtures.U16(b, 4) != 2) return ids;
            int p = 12;
            for (int i = 0; i < InfraFixtures.U16(b, 6); i++)
            {
                ids.Add(InfraFixtures.U16(b, p));
                p += 6 + (int)InfraFixtures.U32(b, p + 2);
            }
            return ids;
        }

        // ---------------- DS3: the drape's version 2 ----------------

        static void DS3(TestRunner t)
        {
            var d = Drape();
            var bytes = ClothBlobs.WriteDrape(d);
            int n = d.Vertices;
            t.Check(bytes[0] == 'H' && bytes[1] == 'N' && bytes[2] == 'C' && bytes[3] == 'S' && InfraFixtures.U16(bytes, 4) == 2 && InfraFixtures.U16(bytes, 6) == 5 && InfraFixtures.U32(bytes, 8) == n,
                "DS3: the header: HNCS, version 2, five sections, the vertex count");
            t.Equal("1,2,3,4,9", string.Join(",", DrapeSections(bytes)), "DS3: sections by ascending id");
            int expected = 12 + 6 * 5 + 12 * n + (n + 7) / 8 + 24 * n + 4 + 2 * (4 + 64) + Encoding.UTF8.GetByteCount(d.AddedBones[0].Path) + Encoding.UTF8.GetByteCount(d.AddedBones[1].Path) + 3;
            t.Equal(expected, bytes.Length, "DS3: the length: header, section heads, offsets 12n, frozen ceil(n/8), weights 24n, bones, section 9");
            int p = 12 + 6;
            bool body = true;
            for (int i = 0; i < 3 * n; i++) body &= Bits(BitConverter.ToSingle(bytes, p + 4 * i), d.Offsets[i]);
            t.Check(body, "DS3: section 1 is version 1's body (the offsets, bit for bit)");
            p += 12 * n + 6;
            t.Check(bytes[p] == 0x22 && bytes[p + 1] == 0x01 && bytes[p + 2] == 0x80, "DS3: section 2 least significant bit first: vertices 1, 5 -> 0x22, 8 -> 0x01, 23 -> 0x80");
            p += (n + 7) / 8 + 6;
            t.Check(InfraFixtures.U16(bytes, p) == d.BoneIndices[0] && InfraFixtures.U16(bytes, p + 6) == d.BoneIndices[3] && BitConverter.ToSingle(bytes, p + 8) == 0.5f && BitConverter.ToSingle(bytes, p + 20) == d.BoneWeights[3],
                "DS3: section 3 per vertex: four u16 bone indices, then four f32 weights");

            var back = ClothBlobs.ReadDrape(bytes);
            bool same = back.Vertices == n && back.Offsets.Length == 3 * n && back.FrozenCount == 4 && back.IsFrozen(1) && back.IsFrozen(23) && !back.IsFrozen(2) &&
                        back.BoneIndices.SequenceEqual(d.BoneIndices) && back.AddedBones.Count == 2 && back.AddedBones[1].Path == "cf_J_Hips/腰" && back.Unknown.Count == 1 && back.Unknown[0].Id == 9;
            for (int i = 0; same && i < d.Offsets.Length; i++) same = Bits(back.Offsets[i], d.Offsets[i]);
            for (int i = 0; same && i < d.BoneWeights.Length; i++) same = Bits(back.BoneWeights[i], d.BoneWeights[i]);
            for (int k = 0; same && k < 2; k++) for (int i = 0; same && i < 16; i++) same = Bits(back.AddedBones[k].BindPose[i], d.AddedBones[k].BindPose[i]);
            t.Check(same, "DS3: read back bit for bit: offsets (-0, the smallest denormal, the largest float), frozen, weights, bones and their bind poses, the unknown section");
            t.Check(Same(ClothBlobs.WriteDrape(back), bytes), "DS3: and written again to the byte");
            t.Check(Same(ClothBlobs.WriteDrape(back.Clone()), bytes), "DS3: a Clone writes the same bytes");

            // Unknown sections kept in id order through rewrites.
            var u = Drape();
            u.Unknown.Clear();
            u.Unknown.Add(new ClothSection { Id = 300, Payload = new byte[0] });
            u.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 9 } });
            u.Unknown.Add(new ClothSection { Id = 63, Payload = new byte[] { 6, 3 } });
            var ub = ClothBlobs.WriteDrape(u);
            t.Info("DS3: present: a drape with sections 1, 2, 3, 4, 9, 63, 300");
            t.Equal("1,2,3,4,9,63,300", string.Join(",", DrapeSections(ub)), "DS3: unknown sections written by ascending id");
            var again = ub;
            for (int i = 0; i < 3; i++)
            {
                var x = ClothBlobs.ReadDrape(again);
                ClothEdits.SetFrozen(x, new[] { 10 + i }, true);
                again = ClothBlobs.WriteDrape(x);
            }
            var r3 = ClothBlobs.ReadDrape(again);
            t.Check(r3.FrozenCount == 7 && string.Join(",", r3.Unknown.Select(s => s.Id)) == "9,63,300" && r3.Unknown[1].Payload.SequenceEqual(new byte[] { 6, 3 }), "DS3: three edits later still there, in order, with their bytes");
            var onlyNine = DocTests_Cloth.Drape();
            onlyNine.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 1 } });
            t.Check(!onlyNine.OffsetsOnly && InfraFixtures.U16(ClothBlobs.WriteDrape(onlyNine), 4) == 2, "DS3: offsets and an unknown section: version 2");

            // A version 2 that holds offsets only is read, and written as version 1 (the writer's form).
            var v2plain = new List<byte>();
            v2plain.AddRange(Encoding.ASCII.GetBytes("HNCS"));
            v2plain.AddRange(BitConverter.GetBytes((ushort)2));
            v2plain.AddRange(BitConverter.GetBytes((ushort)1));
            v2plain.AddRange(BitConverter.GetBytes((uint)2));
            v2plain.AddRange(BitConverter.GetBytes((ushort)1));
            v2plain.AddRange(BitConverter.GetBytes((uint)24));
            foreach (var x in new[] { 1f, 2f, 3f, -0f, 5f, 6f }) v2plain.AddRange(BitConverter.GetBytes(x));
            var rp = ClothBlobs.ReadDrape(v2plain.ToArray());
            var wp = ClothBlobs.WriteDrape(rp);
            t.Check(rp.OffsetsOnly && InfraFixtures.U16(wp, 4) == 1 && wp.Length == 12 + 24 && Bits(BitConverter.ToSingle(wp, 24), -0f), "DS3: a version 2 of offsets only reads, and is written as version 1");

            // What does not read.
            int refused = 0;
            void Corrupt(byte[] c, string what)
            {
                var e = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDrape(c), "DS3: " + what + " does not read");
                if (e != null) { refused++; t.Check(e.Code == ClothFindings.BlobCorrupt, "DS3: " + what + ": cloth.blobCorrupt"); }
            }
            byte[] Edit(Action<byte[]> a) { var c = (byte[])bytes.Clone(); a(c); return c; }
            int s2 = 12 + 6 + 12 * n;          // the frozen section's head
            int s3 = s2 + 6 + (n + 7) / 8;     // the weights'
            int s4 = s3 + 6 + 24 * n;          // the added bones'
            Corrupt(Edit(c => c[4] = 3), "version 3");
            Corrupt(Edit(c => c[6] = 6), "a section count too high");
            Corrupt(bytes.Concat(new byte[] { 0 }).ToArray(), "a byte after the last section");
            Corrupt(bytes.Take(bytes.Length - 1).ToArray(), "a byte short");
            Corrupt(Edit(c => c[s2] = 1), "a section id repeated (1 after 1)");
            Corrupt(Edit(c => { c[s3] = 1; }), "sections out of order (1 after 2)");
            var odd = ClothBlobs.WriteDrape(Drape(13));
            odd[12 + 6 + 12 * 13 + 6 + 1] |= 0x80;
            Corrupt(odd, "a frozen bit past the last vertex (13 vertices, bit 15)");
            Corrupt(Edit(c => Array.Copy(BitConverter.GetBytes(float.NaN), 0, c, s3 + 6 + 8, 4)), "a NaN weight");
            Corrupt(Edit(c => Array.Copy(BitConverter.GetBytes(float.PositiveInfinity), 0, c, 18 + 4, 4)), "an infinite offset");
            Corrupt(Edit(c => Array.Copy(BitConverter.GetBytes((uint)4097), 0, c, s4 + 6, 4)), "4,097 added bones");
            Corrupt(Edit(c => c[s4 + 6 + 4 + 4] = 0xff), "a bone path that is not UTF-8");
            Corrupt(Edit(c => Array.Copy(BitConverter.GetBytes(float.NaN), 0, c, s4 + 6 + 4 + 4 + Encoding.UTF8.GetByteCount(d.AddedBones[0].Path), 4)), "a NaN in a bind pose");
            var noOffsets = new List<byte>(v2plain.Take(8));
            noOffsets.AddRange(BitConverter.GetBytes((uint)2));
            noOffsets.AddRange(BitConverter.GetBytes((ushort)9));
            noOffsets.AddRange(BitConverter.GetBytes((uint)0));
            Corrupt(noOffsets.ToArray(), "a version 2 without offsets");
            var shortOffsets = (byte[])v2plain.ToArray().Clone();
            shortOffsets[8] = 3;
            Corrupt(shortOffsets, "offsets of another vertex count");
            var shortWeights = Drape(3);
            shortWeights.Frozen = null;
            shortWeights.AddedBones.Clear();
            shortWeights.Unknown.Clear();
            var sw = ClothBlobs.WriteDrape(shortWeights);
            Array.Copy(BitConverter.GetBytes((uint)(24 * 3 - 1)), 0, sw, 12 + 6 + 36 + 2, 4);
            Corrupt(sw.Take(sw.Length - 1).ToArray(), "weights of another length");
            t.Info("DS3: present: " + refused + " corrupt drapes refused");
            t.Check(refused == 15, "DS3: every corrupt drape refused (" + refused + ")");

            // What the writer refuses.
            var w1 = Drape(); w1.Unknown.Add(new ClothSection { Id = 3, Payload = new byte[0] });
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w1), "DS3: an unknown section of a known id is not written");
            var w2 = Drape(); w2.BoneWeights = new float[5];
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w2), "DS3: weights of another length are not written");
            var w3 = Drape(); w3.BoneWeights[2] = float.NaN;
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w3), "DS3: nor a NaN weight");
            var w4 = Drape(); w4.AddedBones[0].BindPose = new float[15];
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w4), "DS3: nor a bind pose of 15 floats");
            var w5 = Drape(); w5.Frozen = new bool[3]; w5.Frozen[0] = true;
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w5), "DS3: nor frozen flags of another count");
            var w6 = Drape(); w6.AddedBones[0].Path = null;
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w6), "DS3: nor a bone without a path");

            // Frozen and thawed by the edits; the drape keeps its name when nothing changes.
            var fz = DocTests_Cloth.Drape();
            t.Check(ClothEdits.SetFrozen(fz, new[] { 0, 1, 1, 99, -1 }, true) == 2 && fz.FrozenCount == 2, "DS3: SetFrozen counts the changed vertices, leaves outside ones alone");
            t.Check(ClothEdits.SetFrozen(fz, new[] { 1 }, true) == 0 && ClothEdits.ThawAll(fz) == 2 && fz.Frozen == null && fz.OffsetsOnly, "DS3: ThawAll clears every flag");
        }

        // ---------------- DS4: section 5 ----------------

        static void DS4(TestRunner t)
        {
            var key = new ClothGarmentKey("clothes:top", "o_top_s5", "test.mod#5", 240, 4);
            var d = new ClothDefinition(key);
            var removed = new bool[11];
            removed[0] = removed[9] = removed[10] = true;
            t.Check(ClothEdits.SetRemoved(d, removed) == 3 && !d.IsDefault, "DS4: three of eleven triangles removed");
            removed[1] = true;
            t.Check(!d.IsRemoved(1), "DS4: the definition holds a copy of the flags");
            var bytes = ClothBlobs.WriteDefinition(d);
            int p = 12 + (int)InfraFixtures.U32(bytes, 8);
            t.Check(InfraFixtures.U16(bytes, 6) == 1 && InfraFixtures.U16(bytes, p) == 5 && InfraFixtures.U32(bytes, p + 2) == 6, "DS4: one section, id 5, 4 + ceil(11 / 8) = 6 bytes");
            t.Check(InfraFixtures.U32(bytes, p + 6) == 11 && bytes[p + 10] == 0x01 && bytes[p + 11] == 0x06 && p + 12 == bytes.Length,
                "DS4: T = 11, then 0x01 (triangle 0) and 0x06 (triangles 9, 10): least significant bit first");
            var back = ClothBlobs.ReadDefinition(bytes);
            t.Check(back.RemovedCount == 3 && back.IsRemoved(0) && back.IsRemoved(9) && back.IsRemoved(10) && !back.IsRemoved(1) && !back.IsRemoved(11) && back.Removed.Length == 11, "DS4: read back flag for flag");
            t.Check(Same(ClothBlobs.WriteDefinition(back), bytes), "DS4: written again to the byte");
            var eight = new ClothDefinition(key);
            ClothEdits.SetRemoved(eight, new[] { false, false, false, false, false, false, false, true });
            var eb = ClothBlobs.WriteDefinition(eight);
            t.Check(eb.Length == 12 + (int)InfraFixtures.U32(eb, 8) + 6 + 5 && eb[eb.Length - 1] == 0x80 && ClothBlobs.ReadDefinition(eb).IsRemoved(7), "DS4: T = 8: one byte, the last triangle the high bit");

            // The load's check: a count that differs ignores the section with cloth.defMismatch; the rest acts.
            var withPins = new ClothDefinition(key) { Multipliers = new byte[] { 0, 100, 100, 100 } };
            ClothEdits.SetRemoved(withPins, removed);
            var f = new FindingList();
            t.Check(withPins.RemovedFor(12, f, "def") == null && f.CountOf(ClothFindings.DefMismatch) == 1 && withPins.MultiplierOf(0) == 0f, "DS4: 12 triangles: the section is not used (cloth.defMismatch), the pins act (" + f + ")");
            var f2 = new FindingList();
            var flags = withPins.RemovedFor(11, f2);
            t.Check(flags != null && flags[1] && flags[9] && f2.Count == 0, "DS4: 11 triangles: used, no finding");
            t.Check(new ClothDefinition(key).RemovedFor(5, f2) == null && f2.Count == 0, "DS4: none removed: none, no finding");

            // At its default: none removed is not written.
            var none = new ClothDefinition(key);
            ClothEdits.SetRemoved(none, new bool[11]);
            t.Check(none.Removed == null && none.IsDefault && InfraFixtures.U16(ClothBlobs.WriteDefinition(none), 6) == 0, "DS4: no triangle removed: no section, a definition at its defaults");
            none.Removed = new bool[11];
            t.Check(none.IsDefault && InfraFixtures.U16(ClothBlobs.WriteDefinition(none), 6) == 0, "DS4: flags all clear held: still no section");
            t.Check(ClothEdits.SetRemoved(back, null) == 0 && back.Removed == null && back.IsDefault, "DS4: restore clears section 5");

            // What does not read, and what the writer refuses.
            int refused = 0;
            void Corrupt(byte[] c, string what)
            {
                var e = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDefinition(c), "DS4: " + what + " does not read");
                if (e != null) refused++;
            }
            var pad = (byte[])bytes.Clone();
            pad[p + 11] = 0x0e;
            Corrupt(pad, "a bit past the last triangle");
            var len = (byte[])bytes.Clone();
            len[p + 6] = 17;
            Corrupt(len, "a count that is not the section's length");
            Corrupt(bytes.Take(bytes.Length - 1).ToArray(), "a section one byte short");
            t.Info("DS4: present: " + refused + " corrupt sections refused");
            t.Check(refused == 3, "DS4: every corrupt section refused (" + refused + ")");
            var raw5 = new ClothDefinition(key);
            raw5.Unknown.Add(new ClothSection { Id = 5, Payload = new byte[] { 1, 0, 0, 0, 1 } });
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDefinition(raw5), "DS4: a raw section 5 among the unknown ones is not written (the writer's guard)");
            var clone = Definition().Clone();
            t.Check(clone.RemovedCount == 4 && Same(ClothBlobs.WriteDefinition(clone), ClothBlobs.WriteDefinition(Definition())), "DS4: a Clone keeps section 5");
        }

        // ---------------- DS5: limits and states ----------------

        static void DS5(TestRunner t)
        {
            // Masks: three names, three states; anything else refused with cloth.range and nothing changes.
            var b = new CharaCloth();
            t.Check(ClothEdits.SetMasks(b, ClothMaskSet.Coverage, null, null, out bool ch) == null && ch && b.Masks.Upper == ClothMaskSet.Coverage && b.Masks.Lower == ClothMaskSet.Game, "DS5: upper coverage set, null leaves the others");
            t.Check(ClothEdits.SetMasks(b, ClothMaskSet.Coverage, null, null, out ch) == null && !ch, "DS5: the same state again: no change");
            string why = ClothEdits.SetMasks(b, ClothMaskSet.Off, "on", null, out ch);
            t.Check(why != null && why.StartsWith(ClothFindings.Range + ": lower", StringComparison.Ordinal) && !ch && b.Masks.Upper == ClothMaskSet.Coverage, "DS5: lower \"on\" refused with cloth.range, all or nothing (" + why + ")");
            why = ClothEdits.SetMasks(b, JObject.Parse("{\"top\": \"off\"}"), out ch);
            t.Check(why != null && why.StartsWith(ClothFindings.Range, StringComparison.Ordinal) && !ch, "DS5: a mask named top refused with cloth.range (" + why + ")");
            why = ClothEdits.SetMasks(b, JObject.Parse("{\"bra\": 1}"), out ch);
            t.Check(why != null && why.StartsWith(ClothFindings.Range, StringComparison.Ordinal) && !ch, "DS5: a state that is a number refused with cloth.range");
            t.Check(ClothEdits.SetMasks(b, JObject.Parse("{\"upper\": null, \"bra\": \"off\"}"), out ch) == null && ch && b.Masks.Upper == ClothMaskSet.Coverage && b.Masks.Bra == ClothMaskSet.Off, "DS5: the object form: null leaves, bra off");
            t.Check(ClothEdits.SetMasks(b, ClothMaskSet.Game, ClothMaskSet.Game, ClothMaskSet.Game, out ch) == null && ch && b.IsEmpty, "DS5: all back to game: the block is empty");
            t.Equal("upper,lower,bra|game,off,coverage", string.Join(",", ClothMaskSet.Names) + "|" + string.Join(",", ClothMaskSet.States), "DS5: the three names and the three states");

            // A file's other state is kept, reported (cloth.range) and acts as game; another type or null fails the read; unknown members kept.
            var f = new FindingList();
            var odd = CharaCloth.Parse("{\"masks\": {\"upper\": \"half\", \"lower\": \"coverage\", \"later\": [1]}}", f);
            t.Check(odd.Masks.Upper == "half" && odd.Masks.AppliedUpper == ClothMaskSet.Game && odd.Masks.AppliedLower == ClothMaskSet.Coverage && f.CountOf(ClothFindings.Range) == 1 && f.Count == 1,
                "DS5: an unknown state is kept and acts as game, reported once as cloth.range (" + f + ")");
            t.Check(odd.ToJson().Contains("\"half\"") && odd.Masks.Unknown?.Get("later") != null && CharaCloth.Parse(odd.ToJson()).ToJson() == odd.ToJson(), "DS5: and written back, with the unknown member");
            int caught = 0;
            foreach (var json in new[] { "{\"masks\": {\"upper\": 1}}", "{\"masks\": {\"bra\": null}}", "{\"masks\": []}", "{\"masks\": \"off\"}" })
            {
                try { CharaCloth.Parse(json); t.Check(false, "DS5: " + json + " fails the read"); }
                catch (SaveFormatException) { caught++; }
            }
            int wcaught = 0;
            foreach (var json in new[] { "{\"resettleAuto\": 1}", "{\"resettleAuto\": null}", "{\"resettleAuto\": \"true\"}" })
            {
                try { SceneClothWorld.Parse(json); t.Check(false, "DS5: " + json + " fails the read"); }
                catch (SaveFormatException) { wcaught++; }
            }
            t.Info("DS5: present: " + caught + " bad mask blocks and " + wcaught + " bad resettleAuto members fail the read");
            t.Check(caught == 4 && wcaught == 3, "DS5: every bad member fails the read (" + caught + ", " + wcaught + ")");
            var empty = CharaCloth.Parse("{\"masks\": {}}");
            t.Check(empty.IsEmpty && empty.ToJson() == "{}", "DS5: an empty masks object reads silently and is not written");

            // resettleAuto: a boolean scene value; another form refused.
            var w = new SceneClothWorld();
            t.Check(ClothValues.Set(w, ClothValues.ResettleAuto, 1, out _) != null && !w.ResettleAuto, "DS5: resettleAuto 1 refused");
            t.Check(ClothValues.Set(w, ClothValues.ResettleAuto, true, out ch) == null && ch && w.ResettleAuto && ClothValues.Set(w, ClothValues.ResettleAuto, JValue.CreateNull(), out ch) == null && ch && !w.ResettleAuto,
                "DS5: true, then null back to false");
            t.Check(ClothValues.Set(new ClothValueSet(), ClothValues.ResettleAuto, true, "clothes:top", ClothValueScope.Part, out _) != null, "DS5: resettleAuto is no part value");
            t.Check(ClothValues.SetMany(w, JObject.Parse("{\"doubleSided\": true}"), out _) != null, "DS5: doubleSided is no scene value");

            // Added bones: 4,096 at most (the writer); the reader's is DS3's.
            var d = DocTests_Cloth.Drape(2);
            for (int i = 0; i < ClothLimits.MaxAddedBones; i++) d.AddedBones.Add(new ClothAddedBone { Path = "b" + i });
            byte[] full = null;
            try { full = ClothBlobs.WriteDrape(d); } catch (ArgumentException e) { t.Check(false, "DS5: 4,096 added bones are written (" + e.Message + ")"); }
            t.Check(full != null && ClothBlobs.ReadDrape(full).AddedBones.Count == ClothLimits.MaxAddedBones, "DS5: 4,096 added bones written and read");
            d.AddedBones.Add(new ClothAddedBone { Path = "over" });
            var ex = t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(d), "DS5: 4,097 added bones are not written");
            t.Check(ex != null && ex.Message.Contains(ClothFindings.Limit), "DS5: the writer's text names cloth.limit");

            // A weight's bone index below the renderer's bones and the added ones (the runtime's check at load).
            var wd = Drape();
            t.Check(wd.WeightsProblem(10) == null, "DS5: indices up to 11 under 10 bones + 2 added: fine");
            string wp = wd.WeightsProblem(9);
            t.Check(wp != null && wp.Contains("bone 11 of 11"), "DS5: under 9 + 2 an index of 11 is named (" + wp + ")");
            t.Check(DocTests_Cloth.Drape().WeightsProblem(0) == null, "DS5: a drape without weights has none to check");
            t.Equal(4096, ClothLimits.MaxAddedBones, "DS5: the added bones' limit");
        }

        // ---------------- DS6: the obstacles an import carries ----------------

        static void DS6(TestRunner t)
        {
            string a = Id(0xa1), b = Id(0xa2), c = Id(0xa3), na = Id(0xb1), nb = Id(0xb2), x = Id(0xc1);
            var from = new SceneClothWorld { Voxel = 0.035f, SkinOffset = 0.02f, ResettleAuto = true };
            from.Obstacles.Add(new ClothObstacle { Node = a, Shape = ClothObstacle.ShapeMesh });
            from.Obstacles.Add(SceneClothWorld.Parse("{\"obstacles\": [{\"node\": \"" + b + "\", \"shape\": \"box\", \"later\": 1}]}").Obstacles[0]);
            from.Obstacles.Add(new ClothObstacle { Node = c });
            var before = new SceneClothWorld { JumpDistance = 1f };
            before.Obstacles.Add(new ClothObstacle { Node = x });
            string beforeJson = before.ToJson();
            var map = new Dictionary<string, string> { [a] = na, [b] = nb };
            var r = SceneClothWorld.Carried(before, from, map, out int left);
            t.Info("DS6: present: obstacles in the file " + from.Obstacles.Count + ", two of their nodes imported");
            t.Check(r != null && left == 0 && r.JumpDistance == 1f && r.Voxel == SceneClothWorld.DefaultVoxel && r.SkinOffset == SceneClothWorld.DefaultSkinOffset && !r.ResettleAuto,
                "DS6: the scene's own values stay, the file's are not taken");
            t.Equal(x + "," + na + "," + nb, string.Join(",", r.Obstacles.Select(o => o.Node)), "DS6: the scene's obstacle, then the file's whose node came along, under the new ids");
            t.Check(r.FindObstacle(na).Shape == ClothObstacle.ShapeMesh && r.FindObstacle(nb).Shape == ClothObstacle.ShapeBox && r.FindObstacle(nb).Unknown?.Get("later") != null, "DS6: each with its shape and unknown members");
            t.Check(before.ToJson() == beforeJson && !ReferenceEquals(r, before), "DS6: a new object; the scene's block unchanged");
            var again = SceneClothWorld.Carried(r, from, map, out left);
            t.Check(again.Obstacles.Count == 3 && left == 0, "DS6: an obstacle whose new node is held already is not added again, nor counted");
            t.Check(SceneClothWorld.Carried(null, from, new Dictionary<string, string>(), out left) == null && left == 0, "DS6: nothing came along and the scene has none: none");
            t.Check(SceneClothWorld.Carried(null, from, map, out _)?.ToJson() == "{\n  \"obstacles\": [\n    {\n      \"node\": \"" + na + "\",\n      \"shape\": \"mesh\"\n    },\n    {\n      \"node\": \"" + nb +
                "\",\n      \"shape\": \"box\",\n      \"later\": 1\n    }\n  ]\n}", "DS6: into a scene without a block: the obstacles alone");
            t.Check(SceneClothWorld.Carried(before, null, map, out left)?.ToJson() == beforeJson && left == 0, "DS6: a file without a block: the scene's block as it was");

            // The limit: what has no room stays out and is counted.
            var fullScene = new SceneClothWorld();
            for (int i = 0; i < ClothLimits.MaxObstacles - 1; i++) fullScene.Obstacles.Add(new ClothObstacle { Node = Id(0x1000 + i) });
            var three = new SceneClothWorld();
            var map3 = new Dictionary<string, string>();
            for (int i = 0; i < 3; i++) { three.Obstacles.Add(new ClothObstacle { Node = Id(0x2000 + i) }); map3[Id(0x2000 + i)] = Id(0x3000 + i); }
            var rf = SceneClothWorld.Carried(fullScene, three, map3, out left);
            t.Check(rf.Obstacles.Count == ClothLimits.MaxObstacles && left == 2 && rf.Problem(fullScene) == null, "DS6: 31 + 3: one carried, two left out and counted, the block within its limit");
        }

        // ---------------- DS7: the grab remap ----------------

        static CharaCloth Grabbed(string self, string item, string other)
        {
            var b = new CharaCloth();
            var top = ClothEdits.Use(b, DocTests_Cloth.TopKey, null, null, out _);
            var skirt = ClothEdits.Use(b, DocTests_Cloth.SkirtKey, null, null, out _);
            ClothEdits.Grab(top, 1, 0.05f, ClothPoint.World(new Vec3(1, 2, 3)), 1e-6f, out _);
            ClothEdits.Grab(top, 2, 0.05f, ClothPoint.Of(self, "cf_J_Hand_R", new Vec3(0, 0.1f, 0)), 1e-6f, out _);
            ClothEdits.Grab(top, 3, 0.05f, ClothPoint.Of(item, "", Vec3.Zero), 1e-6f, out _);
            ClothEdits.Grab(top, 4, 0.05f, ClothPoint.Of(other, "cf_J_Hand_L", Vec3.Zero), 1e-6f, out _);
            ClothEdits.Grab(skirt, 5, 0.05f, ClothPoint.Of(self, "cf_J_Hips", Vec3.Zero), 1e-6f, out _);
            return b;
        }

        static void DS7(TestRunner t)
        {
            string self = Id(0xd1), item = Id(0xd2), other = Id(0xd3), nself = Id(0xd4), nitem = Id(0xd5);
            var map = new Dictionary<string, string> { [self] = nself, [item] = nitem };
            var imp = Grabbed(self, item, other);
            t.Info("DS7: present: grabs of each kind: a world point, the character itself (2), an imported item, a node that did not come along");
            int moved = ClothEdits.RemapGrabs(imp, map, true, out int dropped);
            var top = imp.Find(DocTests_Cloth.TopKey);
            var skirt = imp.Find(DocTests_Cloth.SkirtKey);
            t.Check(moved == 3 && dropped == 1, "DS7 import: three take their new ids, one is dropped (" + moved + ", " + dropped + ")");
            t.Equal("g1,g2,g3", string.Join(",", top.Grabs.Select(g => g.Id)), "DS7 import: the dropped grab leaves, the others keep their ids and order");
            t.Check(top.Grabs[0].To.IsWorld && top.Grabs[1].To.Key == nself && top.Grabs[1].To.Bone == "cf_J_Hand_R" && top.Grabs[2].To.Key == nitem && skirt.Grabs[0].To.Key == nself,
                "DS7 import: the character itself and the imported item under their new ids, the world point as it was, every entry's grabs");
            t.Check(imp.IdProblem() == null && imp.Problem() == null, "DS7 import: the block stays valid");

            var dup = Grabbed(self, item, other);
            moved = ClothEdits.RemapGrabs(dup, map);
            top = dup.Find(DocTests_Cloth.TopKey);
            t.Check(moved == 3 && top.Grabs.Count == 4 && top.Grabs[1].To.Key == nself && top.Grabs[2].To.Key == nitem && top.Grabs[3].To.Key == other && dup.Find(DocTests_Cloth.SkirtKey).Grabs[0].To.Key == nself,
                "DS7 duplicate: the copied nodes (itself included) take the copies' ids, the other node stays");
            var none = Grabbed(self, item, other);
            string nj = none.ToJson();
            t.Check(ClothEdits.RemapGrabs(none, new Dictionary<string, string>()) == 0 && none.ToJson() == nj, "DS7 duplicate: an empty map changes nothing");
            t.Check(ClothEdits.RemapGrabs(null, map) == 0, "DS7: no block, nothing");
        }

        // ---------------- DS8: a store row on a garment ----------------

        static void DS8(TestRunner t)
        {
            string user = Path.Combine(TempOf(t), "drape72_store");
            if (Directory.Exists(user)) Directory.Delete(user, true);
            var store = GarmentStore.ForUserData(user);
            var clock = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);
            var rowTop = store.Save(Definition(), "Top with flaps removed", clock);
            var rowSkirt = store.Save(new ClothDefinition(DocTests_Cloth.SkirtKey) { Layer = 0 }, "Skirt", clock);
            var rowPlain = store.Save(new ClothDefinition(DocTests_Cloth.TopKey), "Top at its defaults", clock.AddSeconds(1));
            t.Info("DS8: present: rows " + store.Rows().Count);
            t.Check(store.Rows().Count == 3, "DS8: three rows in the store");
            t.Equal(rowPlain.No + "," + rowTop.No, string.Join(",", store.RowsOf(DocTests_Cloth.TopKey).Select(r => r.No)), "DS8: the top's rows, newest first");

            var res = new ResStore();
            var e = new ClothPartEntry { Part = "clothes:top", Renderer = DocTests_Cloth.TopKey.Renderer, Ref = DocTests_Cloth.TopRef, Category = 240, Vertices = DocTests_Cloth.TopVertices };
            var d = ClothEdits.ApplyStoreRow(e, store, rowTop.No, res, out string why);
            var storeBytes = store.ReadBlob(rowTop.Def);
            t.Check(d != null && why == null && e.Def == "res/" + rowTop.Def + ".bin" && Same(res.Get(e.Def), storeBytes) && d.RemovedCount == 4, "DS8: a matching key applies: the store's bytes copied into the scene and named (" + why + ")");
            string defBefore = e.Def;
            t.Check(ClothEdits.ApplyStoreRow(e, store, rowSkirt.No, res, out why) == null && why != null && why.StartsWith(ClothFindings.DefMismatch, StringComparison.Ordinal) && e.Def == defBefore,
                "DS8: another garment's row answers cloth.defMismatch and changes nothing (" + why + ")");
            t.Check(ClothEdits.ApplyStoreRow(e, store, rowPlain.No, res, out why) != null && why == null && e.Def == null, "DS8: a row at its defaults names no definition");
            t.Check(ClothEdits.ApplyStoreRow(e, store, 1, res, out why) == null && why.StartsWith("no store row", StringComparison.Ordinal) && e.Def == null, "DS8: no such row (" + why + ")");
            var res2 = new ResStore();
            var oldDef = new ClothDefinition(DocTests_Cloth.TopKey);
            ClothEdits.AddSeam(oldDef, 0, 1, 1.5f, ClothSeam.KindSeam, out _);
            ClothEdits.AddSeam(oldDef, 2, 3, 1.5f, ClothSeam.KindSeam, out _);
            ClothEdits.AddSeam(oldDef, 4, 5, 1.5f, ClothSeam.KindButton, out _);
            var e2 = new ClothPartEntry { Part = "clothes:top", Renderer = DocTests_Cloth.TopKey.Renderer, Ref = DocTests_Cloth.TopRef, Category = 240, Vertices = DocTests_Cloth.TopVertices };
            ClothEdits.StoreDefinition(e2, oldDef, res2);
            e2.Broken = new List<int> { 1, 2 };
            var newDef = new ClothDefinition(DocTests_Cloth.TopKey);
            ClothEdits.AddSeam(newDef, 5, 4, 1.5f, ClothSeam.KindButton, out _);
            ClothEdits.AddSeam(newDef, 0, 1, 1.5f, ClothSeam.KindSeam, out _);
            var rowRe = store.Save(newDef, "Top re-seamed", clock.AddSeconds(2));
            t.Check(ClothEdits.ApplyStoreRow(e2, store, rowRe.No, res2, out why) != null && string.Join(",", e2.Broken) == "0",
                "DS8: the broken seams follow by vertex pair: (4,5) broken at its new index 0, (2,3) gone, (0,1) not broken (" + string.Join(",", e2.Broken) + ")");
            var rowSame = store.Save(oldDef, "Top seamed", clock.AddSeconds(3));
            var e3 = new ClothPartEntry { Part = "clothes:top", Renderer = DocTests_Cloth.TopKey.Renderer, Ref = DocTests_Cloth.TopRef, Category = 240, Vertices = DocTests_Cloth.TopVertices };
            ClothEdits.StoreDefinition(e3, oldDef, res2);
            e3.Broken = new List<int> { 1, 2 };
            t.Check(ClothEdits.ApplyStoreRow(e3, store, rowSame.No, res2, out why) != null && string.Join(",", e3.Broken) == "1,2",
                "DS8: a row with the same seams keeps the broken list (" + string.Join(",", e3.Broken) + ")");
            File.Delete(Path.Combine(store.BlobsPath, rowSkirt.Def + ".bin"));
            var skirtEntry = new ClothPartEntry { Part = "clothes:bottom", Renderer = DocTests_Cloth.SkirtKey.Renderer, Ref = DocTests_Cloth.SkirtRef, Category = 241, Vertices = DocTests_Cloth.SkirtVertices };
            t.Check(ClothEdits.ApplyStoreRow(skirtEntry, store, rowSkirt.No, res, out why) == null && why.StartsWith(ClothFindings.BlobMissing, StringComparison.Ordinal) && skirtEntry.Def == null,
                "DS8: a row whose blob is gone: cloth.blobMissing (" + why + ")");
            File.WriteAllBytes(Path.Combine(store.BlobsPath, rowTop.Def + ".bin"), new byte[] { 1, 2, 3 });
            var f = new FindingList();
            t.Check(ClothEdits.ApplyStoreRow(e, store, rowTop.No, res, out why, f) == null && why.StartsWith(ClothFindings.StoreCorrupt, StringComparison.Ordinal) && f.CountOf(ClothFindings.StoreCorrupt) == 1,
                "DS8: a blob that is not what its name says: cloth.storeCorrupt (" + why + ")");
        }
    }
}
