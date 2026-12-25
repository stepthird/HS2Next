// The cloth blocks of a scene (scene.json members `chara.cloth` and `cloth`, format revision 6), the garment definition and drape blobs (HNCG, HNCS) and the values' table. EM1 the
// defaults, limits and scopes of the values, out-of-limit values refused with cloth.limit, unknown members kept, what acts; ES1 every committed fixture and
// every scene written without a block keeps its bytes and its revision; ES2 a scene with both blocks writes, reads and writes again byte for byte as revision 6, the canonical text, the
// order of members; ES3 the drape blob gives the drape back bit for bit; ES4 the definition blob keeps unknown sections in order, a definition at its defaults is not written, the key is
// checked against a garment; ES5's round trip as far as it runs here (a revision-5 registry over this reader, the members moved to the unknown members as 1.4 holds them; the run on
// 1.4's own save layer is recorded); ES6 inactive entries are written back unchanged and revive; ES8 character and coordinate files never carry cloth;
// ES9 the limits. The fixture Tests/SaveFormat/fixtures/cloth/scene_r6_cloth.hs2nscene is what this writer writes for FixtureScene(). Synthetic ids and values only.
// (7.4) IS1 files without the new members keep their bytes; IS2 a chain entry's values, paint and neighbours, the scene's wind and HNCG
// section 7 write, read and write again byte for byte, and the fixture scene_r6_chains.hs2nscene is what this writer writes for ChainsFixtureScene(); IS3 bad members
// fail the read; IS5 the ref check; IS6 a 7.1 entry; IS7-IS9 the paint, neighbours and wind edits.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save.Tests
{
    public static class DocTests_Cloth
    {
        public static string Id(int n) => n.ToString("x32");

        public static readonly string CharaA = Id(0xf1), CharaB = Id(0xf2), CharaC = Id(0xf3), ItemA = Id(0xf4), ItemB = Id(0xf5);
        public const string TopRef = "test.mod#205", SkirtRef = "test.mod#301", HairRef = "test.mod#77";
        public const int TopVertices = 24, SkirtVertices = 18;

        static string Text(byte[] b) => new UTF8Encoding(false).GetString(b);
        static string Names(JToken o) => string.Join(",", ((JObject)o).Properties().Select(p => p.Name));

        // ---------------- blocks and blobs with every member ----------------

        /// <summary>The top's garment key.</summary>
        public static ClothGarmentKey TopKey => new ClothGarmentKey("clothes:top", "o_top_test", TopRef, 240, TopVertices);
        /// <summary>The skirt's garment key.</summary>
        public static ClothGarmentKey SkirtKey => new ClothGarmentKey("clothes:bottom", "o_bot_test", SkirtRef, 241, SkirtVertices);

        /// <summary>A definition of the top with every section: pins and a stretched multiplier, a seam and a button, a layer, two values.</summary>
        public static ClothDefinition Definition()
        {
            var d = new ClothDefinition(TopKey);
            var m = d.MultipliersOrDefault();
            m[0] = 0;
            m[1] = 0;
            m[5] = 150;
            m[23] = 255;
            d.Multipliers = m;
            d.Seams.Add(new ClothSeam { A = 2, B = 3, Break = 1.5f, Kind = ClothSeam.KindSeam });
            d.Seams.Add(new ClothSeam { A = 10, B = 11, Break = 1.25f, Kind = ClothSeam.KindButton });
            d.Seams.Add(new ClothSeam { A = 12, B = 20, Break = 2f, Kind = ClothSeam.KindSeam });
            d.Layer = 1;
            ClothValues.SetMany(d.Values, JObject.Parse("{\"thickness\": 0.02, \"maxDistance\": 0.75}"), TopKey.Part, ClothValueScope.Part, out _);
            return d;
        }

        /// <summary>A drape of <paramref name="vertices"/> vertices holding floats at their ends: -0, the smallest denormal, the largest float, values a float does not hold exactly.</summary>
        public static ClothDrape Drape(int vertices = TopVertices, int seed = 1)
        {
            var d = new ClothDrape(vertices);
            var g = new Random(seed);
            for (int i = 0; i < d.Offsets.Length; i++) d.Offsets[i] = (float)(g.NextDouble() * 0.2 - 0.1);
            if (d.Offsets.Length >= 6)
            {
                d.Offsets[0] = -0f;
                d.Offsets[1] = float.Epsilon;
                d.Offsets[2] = float.MaxValue;
                d.Offsets[3] = -float.MaxValue;
                d.Offsets[4] = 1e-38f;
                d.Offsets[5] = 0.1f;
            }
            return d;
        }

        /// <summary>The block of a character with every member: the top (definition, drape, values, a grab at a point and one at a bone, broken seams), the skirt live, a chain part.
        /// The two blobs are put into <paramref name="res"/> when it is given.</summary>
        public static CharaCloth Block(ResStore res = null)
        {
            var defBytes = ClothBlobs.WriteDefinition(Definition());
            var drapeBytes = ClothBlobs.WriteDrape(Drape());
            if (res != null)
            {
                ClothBlobs.AddTo(res, defBytes);
                ClothBlobs.AddTo(res, drapeBytes);
            }
            var b = new CharaCloth();
            var top = new ClothPartEntry { Part = "clothes:top", Renderer = "o_top_test", Ref = TopRef, Category = 240, Vertices = TopVertices, Def = ClothBlobs.ResName(defBytes), Drape = ClothBlobs.ResName(drapeBytes) };
            ClothValues.SetMany(top.Values, JObject.Parse("{\"maxDistance\": 0.6, \"friction\": [0.8, 0.5], \"settleSteps\": 600}"), top.Part, ClothValueScope.Part, out _);
            top.Grabs.Add(new ClothGrab { Id = "g1", Vertex = 7, Radius = 0.05f, To = ClothPoint.World(new Vec3(1.5f, 12.25f, -0.5f)), Compliance = 1e-6f });
            top.Grabs.Add(new ClothGrab { Id = "g2", Vertex = 9, Radius = 0.1f, To = ClothPoint.Of(CharaB, "cf_J_Hand_R", new Vec3(0f, 0.25f, 0f)), Compliance = 1e-4f });
            top.Broken.Add(2);
            top.Broken.Add(0);
            var skirt = new ClothPartEntry { Part = "clothes:bottom", Renderer = "o_bot_test", Ref = SkirtRef, Category = 241, Vertices = SkirtVertices, Mode = ClothPartEntry.ModeLive };
            ClothValues.SetMany(skirt.Values, JObject.Parse("{\"selfCollision\": \"on\", \"layer\": 2}"), skirt.Part, ClothValueScope.Part, out _);
            b.Parts.Add(skirt);
            b.Parts.Add(top);
            var chain = new ClothChainEntry { Part = "hair:back", Ref = HairRef };
            // 7.1's chainReach, as 7.1 wrote it: an unknown member since 7.4 (the fixture of 7.1 holds it; IS6)
            chain.Values.SetMembers(new[] { new KeyValuePair<string, JToken>("chainReach", JToken.Parse("0.25")) });
            b.Chains.Add(chain);
            return b;
        }

        /// <summary>One part and nothing else.</summary>
        public static CharaCloth Small()
        {
            var b = new CharaCloth();
            b.Parts.Add(new ClothPartEntry { Part = "clothes:top", Renderer = "o_top_test", Ref = TopRef, Category = 240, Vertices = TopVertices });
            return b;
        }

        /// <summary>Every member of the scene's block away from its default; the obstacles out of order.</summary>
        public static SceneClothWorld World()
        {
            var w = new SceneClothWorld { Voxel = 0.035f, SkinOffset = 0.02f, Substeps = 12, MaxSubsteps = 24, Floor = SceneClothWorld.FloorFeet, Others = false, JumpDistance = 1.5f };
            w.Obstacles.Add(new ClothObstacle { Node = ItemB, Shape = ClothObstacle.ShapeMesh });
            w.Obstacles.Add(new ClothObstacle { Node = ItemA });
            return w;
        }

        // ---------------- the fixture ----------------

        public const string FixtureFile = "scene_r6_cloth.hs2nscene";
        public const string FixtureTitle = "Cloth fixture scene";
        public static readonly DateTime FixtureClock = new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>The fixture's path under a save-format fixtures root.</summary>
        public static string FixturePath(string fixturesRoot) => Path.Combine(fixturesRoot ?? "", "fixtures", "cloth", FixtureFile);

        /// <summary>The options the fixture was written with: fixed clock, placeholder thumbnail, no ext handlers, app 1.4.0.</summary>
        public static SaveOptions FixtureOptions() => new SaveOptions
        {
            Clock = () => FixtureClock,
            Thumbnail = ThumbnailMode.Placeholder,
            Registry = new ExtRegistry(),
            AppVersion = "1.4.0",
        };

        /// <summary>Three synthetic characters (no card data): the first with a wet block, a ragdoll block and <see cref="Block"/>, the second with <see cref="Small"/>, the third with
        /// no block; two items and <see cref="World"/>.</summary>
        public static SceneContainer FixtureScene()
        {
            var s = new SceneContainer { Title = FixtureTitle };
            s.Scene.Nodes.Add(new SceneNode(CharaA, new CharaNodeState { Wet = DocTests_Wet.Small(), Ragdoll = DocTests_Ragdoll.Small(), Cloth = Block(s.Res) }) { Order = 0 });
            s.PlaceCharacter(CharaA, InfraFixtures.SmallChara(1));
            s.Scene.Nodes.Add(new SceneNode(CharaB, new CharaNodeState { Cloth = Small() }) { Order = 1 });
            s.PlaceCharacter(CharaB, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(CharaC, new CharaNodeState()) { Order = 2 });
            s.PlaceCharacter(CharaC, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(ItemA, new ItemNodeState { Ref = "test.mod#1" }) { Order = 3 });
            s.Scene.Nodes.Add(new SceneNode(ItemB, new ItemNodeState { Ref = "test.mod#2" }) { Order = 4 });
            s.Scene.Cloth = World();
            return s;
        }

        /// <summary>Writes the fixture once (refuses an existing file); returns its size.</summary>
        public static long WriteFixture(string fixturesRoot)
        {
            string path = FixturePath(fixturesRoot);
            if (File.Exists(path)) throw new InvalidOperationException("the fixture is never regenerated: " + path + " exists");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var r = FixtureScene().Save(path, FixtureOptions());
            if (!r.Ok) throw new InvalidOperationException(r.Error.Message);
            return new FileInfo(path).Length;
        }

        static int FormatOf(byte[] file) => (int)Entry(file, "manifest.json")["formatVersion"];
        static JObject Entry(byte[] file, string name) => JObject.Parse(Text(ContainerReader.Read(file).Get(name).Data));
        static byte[] EntryBytes(byte[] file, string name) => ContainerReader.Read(file).Get(name)?.Data;
        static bool Same(byte[] a, byte[] b) => a != null && b != null && a.SequenceEqual(b);
        static SaveOptions Opts() => InfraFixtures.Opts();
        static string TempOf(TestRunner t) => t.TempDir ?? Path.GetTempPath();
        static string Scene(byte[] file) => Text(EntryBytes(file, "scene.json"));

        static LoadOptions LOpts(CoreMigrationRegistry reg = null)
        {
            var o = InfraFixtures.LOpts();
            if (reg != null) o.Migrations = reg;
            return o;
        }

        static CharaNodeState CharaOf(SceneContainer c, string id) => (CharaNodeState)c.Scene.Find(id).State;

        /// <summary>A registry of revision 5, as 1.4 has.</summary>
        static CoreMigrationRegistry Registry5() =>
            new CoreMigrationRegistry(5, CoreMigrationRegistry.Empty(1), CoreMigrationRegistry.Empty(2), CoreMigrationRegistry.Empty(3), CoreMigrationRegistry.Empty(4));

        public static void Run(TestRunner t)
        {
            DocTests_T1Golden.FixturesDir = t.FixturesDir;
            EM1(t);
            ES1(t);
            ES2(t);
            ES3(t);
            ES4(t);
            ES5(t);
            ES6(t);
            ES8(t);
            ES9(t);
            IS1(t);
            IS2(t);
            IS3(t);
            IS5(t);
            IS6(t);
            IS7(t);
            IS8(t);
            IS9(t);
        }

        // ---------------- EM1: the values ----------------

        static readonly (string name, ClothValueScope scope, ClothValueType type, float min, float max, string def)[] Table =
        {
            ("maxDistance", ClothValueScope.Part, ClothValueType.Float, 0f, 5f, "0.5"),
            ("stretchLimit", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.1"),
            ("seamWeld", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "true"),
            ("innerFaces", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "true"),
            ("islandAttach", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "true"),
            ("stretchCompliance", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.0"),
            ("bendCompliance", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.001"),
            ("grabCompliance", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "1E-07"),
            ("seamCompliance", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.0"),
            ("damping", ClothValueScope.Part, ClothValueType.Float, 0f, 20f, "2.0"),
            ("friction", ClothValueScope.Part, ClothValueType.Pair, 0f, 2f, "[0.7, 0.6]"),
            ("thickness", ClothValueScope.Part, ClothValueType.Float, 0.002f, 0.05f, "0.01"),
            ("selfCollision", ClothValueScope.Part, ClothValueType.Choice, 0f, 0f, "\"off\""),
            ("layer", ClothValueScope.Part, ClothValueType.Int, 0f, 3f, null),
            ("layerGap", ClothValueScope.Part, ClothValueType.Float, 0f, 0.05f, "0.01"),
            ("gravityScale", ClothValueScope.Part, ClothValueType.Float, 0f, 2f, "1.0"),
            ("settleSteps", ClothValueScope.Part, ClothValueType.Int, 1f, 4800f, "1200"),
            ("doubleSided", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "false"),
            ("avoidOthers", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "false"),
            ("shrink", ClothValueScope.Part, ClothValueType.Float, 0f, 0.3f, "0.0"),
            ("shrinkMovedOnly", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "true"),
            ("shrinkMoved", ClothValueScope.Part, ClothValueType.Float, 0.005f, 0.5f, "0.02"),
            ("compression", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.9"),
            ("weightReach", ClothValueScope.Part, ClothValueType.Float, 0.01f, 2f, "0.3"),
            ("tearable", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "false"),
            ("tearLimit", ClothValueScope.Part, ClothValueType.Float, 1.05f, 40f, "3.0"),
            ("tearOpen", ClothValueScope.Part, ClothValueType.Float, 0f, 0.5f, "0.1"),
            ("tearRuns", ClothValueScope.Part, ClothValueType.Bool, 0f, 0f, "false"),
            ("damage", ClothValueScope.Part, ClothValueType.Float, 0f, 1f, "0.5"),
            ("look", ClothValueScope.Look, ClothValueType.Bool, 0f, 0f, "true"),
            ("frayWidth", ClothValueScope.Look, ClothValueType.Float, 0f, 0.3f, "0.1"),
            ("threads", ClothValueScope.Look, ClothValueType.Float, 0f, 1f, "0.55"),
            ("threadPitch", ClothValueScope.Look, ClothValueType.Float, 0.002f, 0.05f, "0.02"),
            ("threadLength", ClothValueScope.Look, ClothValueType.Float, 0f, 1f, "0.7"),
            ("ragged", ClothValueScope.Look, ClothValueType.Float, 0f, 0.15f, "0.1"),
            ("raggedSize", ClothValueScope.Look, ClothValueType.Float, 0.01f, 1f, "0.25"),
            ("edgeTint", ClothValueScope.Look, ClothValueType.Float, -1f, 1f, "0.25"),
            ("edgeBand", ClothValueScope.Look, ClothValueType.Float, 0f, 0.05f, "0.0"),   // 0 since the trial fix F3 (was 0.015)
            ("frayHems", ClothValueScope.Look, ClothValueType.Bool, 0f, 0f, "false"),
            ("seed", ClothValueScope.Look, ClothValueType.Int, 1f, 16777215f, null),
            // (7.4) the chain values 11.3; 7.1's chainBend, chainReach and chainRadius left the table
            ("shape", ClothValueScope.Chain, ClothValueType.Float, 0f, 4f, "1.0"),
            ("angle", ClothValueScope.Chain, ClothValueType.Float, 0f, 2f, "1.0"),
            ("damping", ClothValueScope.Chain, ClothValueType.Float, 0f, 4f, "1.0"),
            ("inertia", ClothValueScope.Chain, ClothValueType.Float, 0f, 2f, "1.0"),
            ("gravity", ClothValueScope.Chain, ClothValueType.Float, 0f, 3f, "1.0"),
            ("sag", ClothValueScope.Chain, ClothValueType.Float, 0f, 1f, "0.0"),
            ("radius", ClothValueScope.Chain, ClothValueType.Float, 0f, 4f, "1.0"),
            ("lateral", ClothValueScope.Chain, ClothValueType.Float, 0f, 1f, "0.5"),
            ("lateralBand", ClothValueScope.Chain, ClothValueType.Float, 0f, 0.5f, "0.25"),
            ("lateralReach", ClothValueScope.Chain, ClothValueType.Float, 1f, 4f, "2.0"),
            ("windResponse", ClothValueScope.Chain, ClothValueType.Float, 0f, 100f, "15.0"),
            ("maxSpeed", ClothValueScope.Chain, ClothValueType.Float, 0f, 200f, "0.0"),
            ("collideBody", ClothValueScope.Chain, ClothValueType.Bool, 0f, 0f, "true"),
            ("collideClothes", ClothValueScope.Chain, ClothValueType.Bool, 0f, 0f, "true"),
            ("voxel", ClothValueScope.Scene, ClothValueType.Float, 0.035f, 0.05f, "0.05"),
            ("skinOffset", ClothValueScope.Scene, ClothValueType.Float, 0.015f, 0.05f, "0.025"),
            ("substeps", ClothValueScope.Scene, ClothValueType.Int, 4f, 16f, "8"),
            ("maxSubsteps", ClothValueScope.Scene, ClothValueType.Int, 4f, 64f, null),
            ("floor", ClothValueScope.Scene, ClothValueType.Choice, 0f, 0f, "\"map\""),
            ("others", ClothValueScope.Scene, ClothValueType.Bool, 0f, 0f, "true"),
            ("jumpDistance", ClothValueScope.Scene, ClothValueType.Float, 0.05f, 5f, "0.5"),
            ("resettleAuto", ClothValueScope.Scene, ClothValueType.Bool, 0f, 0f, "false"),
            // (7.4) the scene's wind (9)
            ("speed", ClothValueScope.Wind, ClothValueType.Float, 0f, 200f, "0.0"),
            ("yaw", ClothValueScope.Wind, ClothValueType.Float, -360f, 360f, "90.0"),
            ("pitch", ClothValueScope.Wind, ClothValueType.Float, -90f, 90f, "0.0"),
            ("gust", ClothValueScope.Wind, ClothValueType.Float, 0f, 1f, "0.3"),
            ("gustPeriod", ClothValueScope.Wind, ClothValueType.Float, 0.5f, 20f, "4.0"),
            ("turbulence", ClothValueScope.Wind, ClothValueType.Float, 0f, 1f, "0.3"),
            ("scale", ClothValueScope.Wind, ClothValueType.Float, 1f, 50f, "5.0"),
            ("seed", ClothValueScope.Wind, ClothValueType.Int, 0f, 65535f, "1"),
            ("map", ClothValueScope.Wind, ClothValueType.Bool, 0f, 0f, "false"),
        };

        static string Tok(JToken t) => t == null ? "null" : CanonicalJsonWriter.ToText(t);

        static void EM1(TestRunner t)
        {
            // The table of 12.4.
            t.Equal(Table.Length, ClothValues.Rows.Count, "EM1: the values of the table: " + Table.Length);
            foreach (var (name, scope, type, min, max, def) in Table)
            {
                var r = ClothValues.Row(name, scope);
                if (r == null) { t.Check(false, "EM1: " + name + " is a value"); continue; }
                t.Check(r.Scope == scope && r.Type == type, "EM1: " + name + " is a " + scope + " " + type + " (" + r.Scope + " " + r.Type + ")");
                if (type == ClothValueType.Float || type == ClothValueType.Int || type == ClothValueType.Pair)
                    t.Check(r.Min == min && r.Max == max, "EM1: " + name + " from " + min + " to " + max + " (" + r.Min + " to " + r.Max + ")");
                t.Equal(def, def == null ? (r.Default == null ? null : Tok(r.Default)) : Tok(r.Default), "EM1: " + name + "'s default");
            }
            t.Equal("auto,on,off", string.Join(",", ClothValues.Row("selfCollision").Choices), "EM1: selfCollision's choices");
            t.Equal("map,feet,none", string.Join(",", ClothValues.Row("floor").Choices), "EM1: floor's choices");
            t.Equal("1200|4800|25|5|200", string.Join("|", ClothValues.DefaultSettleSteps, ClothValues.MaxSettleSteps, ClothValues.SettleFrameMsDefault, ClothValues.SettleFrameMsMin, ClothValues.SettleFrameMsMax),
                "EM1: settle steps 1,200 (at most 4,800); the app setting cloth.settleFrameMs 25 (5-200)");
            t.Equal("cloth.settleFrameMs", ClothValues.SettleFrameMsKey, "EM1: the setting's key");
            t.Check(ClothValues.SettleFrameMs(null) == 25 && ClothValues.SettleFrameMs(1) == 5 && ClothValues.SettleFrameMs(500) == 200 && ClothValues.SettleFrameMs(40) == 40 && ClothValues.SettleFrameMs(double.NaN) == 25,
                "EM1: the setting as it acts");

            // The layer by kind (both spellings of a part), maxSubsteps by substeps.
            var layers = new[] { ("clothes:innerTop", 0), ("clothes:innerBottom", 0), ("clothes:pantyhose", 0), ("clothes:socks", 0), ("clothes:top", 1), ("clothes:bottom", 1),
                ("clothes:gloves", 1), ("clothes:shoes", 1), ("clothes:2", 0), ("clothes:0", 1), ("clothes:7", 1), ("acc:" + Id(100), 2), ("hair:back", 2), ("hair:3", 2) };
            foreach (var (part, layer) in layers)
            {
                t.Equal(layer, ClothValues.DefaultLayer(part), "EM1: the layer of " + part);
                t.Equal(layer.ToString(), Tok(ClothValues.DefaultOf("layer", part)), "EM1: DefaultOf(layer) of " + part);
            }
            t.Check(Tok(ClothValues.DefaultOf("maxSubsteps")) == "32" && Tok(ClothValues.DefaultOf("maxSubsteps", null, 12)) == "48", "EM1: maxSubsteps' default is 4 x substeps: 32 at 8");
            t.Check(ClothValues.DefaultOf("nope") == null && ClothValues.Row("nope") == null && ClothValues.ScopeOf("nope") == null, "EM1: no value nope");
            t.Equal(29, ClothValues.Names(ClothValueScope.Part).Count, "EM1: 29 part values");
            t.Equal(11, ClothValues.Names(ClothValueScope.Look).Count, "EM1: 11 look values");
            t.Equal(14, ClothValues.Names(ClothValueScope.Chain).Count, "EM1: 14 chain values (7.4)");
            t.Equal(8, ClothValues.Names(ClothValueScope.Scene).Count, "EM1: 8 scene values");
            t.Equal(9, ClothValues.Names(ClothValueScope.Wind).Count, "EM1: 9 wind values (7.4)");
            t.Check(SceneClothWorld.DefaultVoxel == 0.05f && SceneClothWorld.DefaultSkinOffset == 0.025f && SceneClothWorld.DefaultSubsteps == 8 && SceneClothWorld.DefaultMaxSubsteps == 32 &&
                    SceneClothWorld.DefaultJumpDistance == 0.5f && SceneClothWorld.DefaultOthers && new SceneClothWorld().Floor == "map", "EM1: the scene block's defaults");
            t.Check(ClothGrab.DefaultRadius == 0.05f && ClothGrab.DefaultCompliance == 1e-7f && ClothSeam.DefaultBreak == 1.5f, "EM1: a grab's radius 0.05 and compliance 1e-7, a seam's break 1.5");

            // Limits: each end accepted; past it refused with cloth.limit; another form refused without it.
            int refused = 0, accepted = 0;
            foreach (var (name, scope, type, min, max, _) in Table)
            {
                if (scope == ClothValueScope.Scene || scope == ClothValueScope.Wind) continue;
                string part = scope == ClothValueScope.Chain ? "hair:back" : "clothes:top";
                var set = new ClothValueSet();
                void Ok(JToken v, string what)
                {
                    string why = ClothValues.Set(set, name, v, part, scope, out _);
                    t.Check(why == null, "EM1: " + name + " " + what + " accepted (" + why + ")");
                    accepted++;
                }
                void Limit(JToken v, string what)
                {
                    var before = set.ToJObject();
                    string why = ClothValues.Set(set, name, v, part, scope, out bool ch);
                    t.Check(why != null && why.StartsWith(ClothFindings.Limit + ": ", StringComparison.Ordinal) && !ch && JToken.DeepEquals(before, set.ToJObject()),
                        "EM1: " + name + " " + what + " refused with cloth.limit, nothing changed (" + why + ")");
                    refused++;
                }
                void Form(JToken v, string what)
                {
                    string why = ClothValues.Set(set, name, v, part, scope, out _);
                    t.Check(why != null && !why.Contains(ClothFindings.Limit), "EM1: " + name + " " + what + " refused as another form (" + why + ")");
                }
                switch (type)
                {
                    case ClothValueType.Float:
                        Ok(min, "at its lower end");
                        Ok(max, "at its upper end");
                        Limit(min - (min == 0f ? 1e-6f : Math.Abs(min) * 1e-3f), "below it");
                        Limit(max * 1.001f, "above it");
                        Form("x", "as text");
                        Form(true, "as a boolean");
                        break;
                    case ClothValueType.Int:
                        Ok((int)min, "at its lower end");
                        Ok((int)max, "at its upper end");
                        Limit((int)min - 1, "below it");
                        Limit((int)max + 1, "above it");
                        Form(1.5, "as a fraction");
                        break;
                    case ClothValueType.Bool:
                        Ok(false, "false");
                        Ok(true, "true");
                        Form(1, "as a number");
                        break;
                    case ClothValueType.Choice:
                        foreach (var c in ClothValues.Row(name, scope).Choices) Ok(c, "\"" + c + "\"");
                        Form("never", "an unknown choice");
                        break;
                    case ClothValueType.Pair:
                        Ok(new JArray(2.0, 2.0), "[2, 2]");
                        Ok(new JArray(0.0, 0.0), "[0, 0]");
                        Limit(new JArray(2.5, 0.5), "a static friction above 2");
                        Limit(new JArray(0.5, -0.1), "a kinetic friction below 0");
                        Limit(new JArray(0.5, 0.6), "a kinetic friction above the static one");
                        Form(new JArray(0.5), "one number");
                        Form(0.5, "a number");
                        break;
                }
            }
            t.Info("EM1: present: " + accepted + " values at the ends of their limits accepted, " + refused + " past them refused with cloth.limit");
            t.Check(refused >= 30, "EM1: present: refusals checked (" + refused + ")");
            var any = new ClothValueSet();
            t.Check(ClothValues.Set(any, "nope", 1, "clothes:top", ClothValueScope.Part, out _) == "no value nope", "EM1: an unknown name is refused");
            t.Check(ClothValues.Set(any, "shape", 0.5, "clothes:top", ClothValueScope.Part, out _) != null && ClothValues.Set(any, "voxel", 0.035, "clothes:top", ClothValueScope.Part, out _) != null, "EM1: a chain's or the scene's value is refused on a part");
            t.Check(ClothValues.SetMany(any, JObject.Parse("{\"maxDistance\": 1, \"thickness\": 9}"), "clothes:top", ClothValueScope.Part, out bool chm) != null && !chm && any.IsEmpty,
                "EM1: SetMany is all or nothing");

            // Only what differs: a default leaves, JSON null leaves, the order is the table's, unknown members are kept after the known ones.
            var v1 = ClothValueSet.From(JObject.Parse("{\"future\": {\"a\": 1}, \"maxDistance\": 0.75}"));
            t.Check(ClothValues.Set(v1, "thickness", 0.02, "clothes:top", ClothValueScope.Part, out bool ch1) == null && ch1, "EM1: thickness set");
            t.Equal("maxDistance,thickness,future", string.Join(",", v1.Members.Select(m => m.Key)), "EM1: the table's order, then the unknown member");
            t.Check(ClothValues.Set(v1, "maxDistance", 0.5, "clothes:top", ClothValueScope.Part, out bool ch2) == null && ch2 && !v1.Has("maxDistance"), "EM1: a value set back to its default leaves");
            t.Check(ClothValues.Set(v1, "thickness", JValue.CreateNull(), "clothes:top", ClothValueScope.Part, out bool ch3) == null && ch3 && !v1.Has("thickness"), "EM1: JSON null takes a value out");
            t.Check(ClothValues.Set(v1, "layer", 1, "clothes:top", ClothValueScope.Part, out bool ch4) == null && !ch4 && !v1.Has("layer"), "EM1: the top's layer 1 is its default");
            t.Check(ClothValues.Set(v1, "layer", 1, "clothes:innerTop", ClothValueScope.Part, out bool ch5) == null && ch5 && v1.Has("layer"), "EM1: the inner top's is 0, so 1 is written");
            t.Equal("{\"layer\":1,\"future\":{\"a\":1}}", v1.ToJObject().ToString(Newtonsoft.Json.Formatting.None), "EM1: the unknown member kept as it was");
            var v3 = ClothValueSet.From(JObject.Parse("{\"shape\": 0.5, \"maxDistance\": 1}"));
            t.Check(ClothValues.Set(v3, "thickness", 0.02, "clothes:top", ClothValueScope.Part, out _) == null, "EM1: thickness set beside a chain's value a file put in a part");
            t.Equal("maxDistance,thickness,shape", string.Join(",", v3.Members.Select(m => m.Key)), "EM1: a value of another scope is kept after the part's, as an unknown member");
            var v2 = new ClothValueSet();
            ClothValues.Set(v2, "maxDistance", 0.1f, "clothes:top", ClothValueScope.Part, out _);
            ClothValues.Set(v2, "friction", new JArray(0.8f, 0.5f), "clothes:top", ClothValueScope.Part, out _);
            t.Equal("{\"maxDistance\": 0.1, \"friction\": [0.8, 0.5]}", Tok(v2.ToJObject()).Replace("\n", "").Replace("  ", " ").Replace("{ ", "{").Replace(" }", "}"), "EM1: a float is written as its float32 text");
            t.Check(ClothValues.Set(v2, "settleSteps", 600.0, "clothes:top", ClothValueScope.Part, out _) == null && v2.Get("settleSteps").Type == JTokenType.Integer, "EM1: a whole number given as 600.0 is held as an integer");

            // The scene's values: the rules between two values.
            var w = new SceneClothWorld();
            t.Check(ClothValues.Set(w, "voxel", 0.04, out _)?.StartsWith(ClothFindings.Limit) == true, "EM1: voxel 0.04 refused: 0.035 or 0.05");
            t.Check(ClothValues.Set(w, "skinOffset", 0.016, out _)?.StartsWith(ClothFindings.Limit) == true, "EM1: skinOffset 0.016 at voxel 0.05 refused: twice 0.0101 is 0.0202");
            t.Check(ClothValues.Set(w, "skinOffset", 0.0203, out _) == null, "EM1: 0.0203 accepted there");
            t.Check(ClothValues.SetMany(w, JObject.Parse("{\"voxel\": 0.035, \"skinOffset\": 0.015}"), out bool chw) == null && chw && w.Voxel == 0.035f && w.SkinOffset == 0.015f,
                "EM1: at voxel 0.035 the skin offset may go to 0.015 (set together)");
            t.Check(ClothValues.Set(w, "voxel", 0.05, out _)?.StartsWith(ClothFindings.Limit) == true && w.Voxel == 0.035f, "EM1: back to 0.05 is refused while the skin offset is 0.015");
            t.Check(ClothValues.Set(w, "maxSubsteps", 33, out _)?.StartsWith(ClothFindings.Limit) == true, "EM1: maxSubsteps 33 at substeps 8 refused (8 to 32)");
            t.Check(ClothValues.Set(w, "maxSubsteps", 7, out _)?.StartsWith(ClothFindings.Limit) == true, "EM1: maxSubsteps 7 refused");
            t.Check(ClothValues.Set(w, "maxSubsteps", 32, out bool ch6) == null && !ch6 && !w.MaxSubsteps.HasValue, "EM1: maxSubsteps 32 at substeps 8 is the default: not held");
            var r32 = SceneClothWorld.Parse("{\"maxSubsteps\": 32}");
            t.Check(!r32.MaxSubsteps.HasValue && r32.IsEmpty, "EM1: a file's maxSubsteps 32 at substeps 8 is read as unset; the block is empty");
            var r48 = SceneClothWorld.Parse("{\"substeps\": 12, \"maxSubsteps\": 48}");
            t.Check(!r48.MaxSubsteps.HasValue && !r48.ToJson().Contains("maxSubsteps"), "EM1: a file's maxSubsteps 48 at substeps 12 is read as unset and not written back");
            t.Check(SceneClothWorld.Parse("{\"substeps\": 12, \"maxSubsteps\": 32}").MaxSubsteps == 32, "EM1: a file's maxSubsteps 32 at substeps 12 is held");
            t.Check(ClothValues.Set(w, "maxSubsteps", 20, out _) == null && w.MaxSubsteps == 20, "EM1: maxSubsteps 20 held");
            t.Check(ClothValues.Set(w, "substeps", 4, out _)?.StartsWith(ClothFindings.Limit) == true && w.Substeps == 8, "EM1: substeps 4 refused while maxSubsteps is 20 (4 to 16)");
            t.Check(ClothValues.Set(w, "substeps", 16, out _) == null && w.Substeps == 16, "EM1: substeps 16 accepted (16 to 64 holds 20)");
            t.Check(ClothValues.Set(w, "jumpDistance", 0.04, out _)?.StartsWith(ClothFindings.Limit) == true && ClothValues.Set(w, "floor", "none", out _) == null && w.Floor == "none", "EM1: jumpDistance 0.04 refused, floor none taken");
            t.Check(ClothValues.Set(w, "maxDistance", 1, out _) != null, "EM1: a part's value is refused on the scene");
            t.Check(ClothValues.Get(w, "maxSubsteps").Value<int>() == 20 && ClothValues.Get(new SceneClothWorld(), "maxSubsteps").Value<int>() == 32, "EM1: Get gives maxSubsteps, 4 x substeps while absent");

            // What acts: clamped, another form not used, each reported (cloth.range); the entry over the definition over its layer over the kind.
            var f = new FindingList();
            var entry = ClothValueSet.From(JObject.Parse("{\"maxDistance\": 9, \"thickness\": \"thick\", \"friction\": [0.5, 0.9], \"selfCollision\": \"off\"}"));
            var defv = ClothValueSet.From(JObject.Parse("{\"maxDistance\": 1, \"thickness\": 0.03, \"layer\": 3, \"damping\": 4}"));
            var pv = ClothValues.Part(entry, defv, 0, "clothes:top", f, "parts[0].values");
            t.Check(pv.MaxDistance == 5f && pv.Thickness == 0.03f && pv.Damping == 4f && pv.Layer == 3 && pv.SelfCollision == "off", "EM1: the entry's 9 clamped to 5, its thickness of another form gives way to the definition's, the definition's damping and layer");
            t.Check(pv.StaticFriction == 0.5f && pv.KineticFriction == 0.5f, "EM1: kinetic not above static when applied");
            t.Check(!pv.SelfCollides(true) && !pv.SelfCollides(false), "EM1: off is off");
            t.Equal(3, f.CountOf(ClothFindings.Range), "EM1: three cloth.range findings (9, a text, kinetic over static) (" + f + ")");
            t.Equal(0, ClothValues.Part(new ClothValueSet(), new ClothValueSet(), 0, "clothes:top").Layer, "EM1: the definition's section 3 over the kind");
            t.Equal(2, ClothValues.Part(null, null, null, "acc:" + Id(1)).Layer, "EM1: the kind's layer");
            var d0 = ClothValues.Part(null, null, null, "clothes:top");
            t.Check(d0.MaxDistance == 0.5f && d0.StretchLimit == 0.1f && d0.SeamWeld && d0.InnerFaces && d0.IslandAttach && d0.StretchCompliance == 0f && d0.BendCompliance == 1e-3f &&
                    d0.GrabCompliance == 1e-7f && d0.SeamCompliance == 0f && d0.Damping == 2f && d0.StaticFriction == 0.7f && d0.KineticFriction == 0.6f && d0.Thickness == 0.01f &&
                    d0.SelfCollision == "off" && !d0.SelfCollides(true) && !d0.SelfCollides(false) && d0.Layer == 1 && d0.LayerGap == 0.01f && d0.GravityScale == 1f && d0.SettleSteps == 1200,
                "EM1: every default as it acts");
            var cv = ClothValues.Chain(null);
            t.Check(cv.Shape == 1f && cv.Angle == 1f && cv.Damping == 1f && cv.Inertia == 1f && cv.Gravity == 1f && cv.Sag == 0f && cv.Radius == 1f && cv.Lateral == 0.5f &&
                    cv.LateralBand == 0.25f && cv.LateralReach == 2f && cv.WindResponse == 15f && cv.MaxSpeed == 0f && cv.CollideBody && cv.CollideClothes,
                "EM1: a chain's defaults as they act (7.4)");
            var fs = new FindingList();
            var sv = ClothValues.Scene(new SceneClothWorld { Voxel = 0.04f, SkinOffset = 0.001f, Substeps = 40, MaxSubsteps = 2, JumpDistance = 9f }, fs, "cloth");
            t.Check(sv.Voxel == 0.035f && sv.SkinOffset == 0.015f && sv.Substeps == 16 && sv.MaxSubsteps == 16 && sv.JumpDistance == 5f, "EM1: a file's scene values as they act: 0.035, 0.015, 16, 16, 5");
            t.Equal(5, fs.CountOf(ClothFindings.Range), "EM1: five cloth.range findings (" + fs + ")");
            var s0 = ClothValues.Scene(null);
            t.Check(s0.Voxel == 0.05f && s0.SkinOffset == 0.025f && s0.Substeps == 8 && s0.MaxSubsteps == 32 && s0.Floor == "map" && s0.Others && s0.JumpDistance == 0.5f, "EM1: the scene's defaults as they act");
            t.Check(ClothValues.Scene(new SceneClothWorld { Substeps = 4 }).MaxSubsteps == 16, "EM1: maxSubsteps absent acts as 4 x substeps");
            t.Check(ClothValues.Scene(new SceneClothWorld { Floor = "lava" }).Floor == "map", "EM1: an unknown floor acts as map");
        }

        // ---------------- ES1: files without a block ----------------

        /// <summary>The committed files of every revision without a cloth block, with the options each was written with (null: only its entries are compared).</summary>
        static IEnumerable<(string what, string path, SaveOptions options, int revision)> FreeFiles(string root)
        {
            yield return ("the Timeline fixture", DocTests_Timeline.R4Path(root), DocTests_Timeline.R4Options(), 4);
            yield return ("the advanced-pose fixture", DocTests_AdvancedPose.PosePath(root), DocTests_AdvancedPose.PoseOptions(), 4);
            yield return ("the material-edit fixture", DocTests_MaterialEdit.MaterialsPath(root), DocTests_MaterialEdit.MaterialsOptions(), 4);
            yield return ("the constraints fixture", DocTests_Constraints.FixturePath(root), DocTests_Constraints.FixtureOptions(), 4);
            yield return ("the wet fixture", DocTests_Wet.FixturePath(root), DocTests_Wet.FixtureOptions(), 5);
            yield return ("the ragdoll fixture", DocTests_Ragdoll.FixturePath(root), DocTests_Ragdoll.FixtureOptions(), 5);
            yield return ("the bake fixture", DocTests_Bake.FixturePath(root), DocTests_Bake.FixtureOptions(), 5);
            yield return ("the script fixture", DocTests_Script.FixturePath(root), DocTests_Script.FixtureOptions(), 5);
            yield return ("the v0.2 scene", Path.Combine(FixtureWriter.V02Dir(root), "scene.hs2nscene"), null, 1);
            yield return ("the v0.2 character", Path.Combine(FixtureWriter.V02Dir(root), "chara.hs2nchara"), null, 1);
            yield return ("the v0.2 coordinate", Path.Combine(FixtureWriter.V02Dir(root), "coord.hs2ncoord"), null, 1);
            yield return ("the v0.2 pose", Path.Combine(FixtureWriter.V02Dir(root), "pose.hs2npose"), null, 1);
            yield return ("the plugin sample's scene", Path.Combine(root ?? "", "..", "Plugins", "fixtures", "sequence_scene.hs2nscene"), null, 1);
        }

        static LoadResult<ContainerBase> LoadAny(string path, byte[] file)
        {
            LoadResult<ContainerBase> Wrap<T>(LoadResult<T> r) where T : ContainerBase =>
                new LoadResult<ContainerBase> { Value = r.Value, Error = r.Error, Findings = r.Findings, NewerFormat = r.NewerFormat, MissingRequiredExt = r.MissingRequiredExt };
            switch (Path.GetExtension(path))
            {
                case ".hs2nchara": return Wrap(CharaContainer.Load(file, LOpts()));
                case ".hs2ncoord": return Wrap(CoordContainer.Load(file, LOpts()));
                case ".hs2npose": return Wrap(PoseContainer.Load(file, LOpts()));
                default: return Wrap(SceneContainer.Load(file, LOpts()));
            }
        }

        static void ES1(TestRunner t)
        {
            int files = 0, entries = 0, whole = 0;
            foreach (var (what, path, options, revision) in FreeFiles(t.FixturesDir))
            {
                if (!File.Exists(path)) { t.Check(false, "ES1: " + what + " present at " + path); continue; }
                var file = File.ReadAllBytes(path);
                var l = LoadAny(path, file);
                t.Check(l.Ok && !l.NewerFormat && !l.Findings.Any(x => x.Code.StartsWith("cloth.", StringComparison.Ordinal)), "ES1: " + what + " loads, not newer, no cloth finding (" + l + ")");
                if (!l.Ok) continue;
                files++;
                if (l.Value is SceneContainer sc)
                {
                    t.Check(sc.Scene.Cloth == null, "ES1: " + what + ": no scene block");
                    t.Check(sc.Scene.Nodes.Select(n => n.State).OfType<CharaNodeState>().All(c => c.Cloth != null && c.Cloth.IsEmpty), "ES1: " + what + ": its characters read with an empty block, never null");
                }
                foreach (var e in ContainerReader.Read(file).Entries)
                    if (e.Name.EndsWith(".json", StringComparison.Ordinal)) t.Check(!Text(e.Data).Contains("\"cloth\""), "ES1: " + what + ": " + e.Name + " holds no member");
                var re = l.Value.ToBytes(options ?? new SaveOptions { Clock = () => InfraFixtures.FixedTime, Thumbnail = ThumbnailMode.Keep, Registry = new ExtRegistry(), AppVersion = (string)Entry(file, "manifest.json")["app"]["version"] });
                t.Equal(revision, FormatOf(re), "ES1: " + what + " stays revision " + revision);
                var names = ContainerReader.Read(file).Entries.Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
                t.Equal(string.Join(",", names), string.Join(",", ContainerReader.Read(re).Entries.Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal)), "ES1: " + what + ": the same entries");
                foreach (var name in names)
                {
                    if (name == "manifest.json") continue;
                    entries++;
                    t.Check(Same(EntryBytes(file, name), EntryBytes(re, name)), "ES1: " + what + ": " + name + " byte-equal\n    " + DocIo.FirstDiff(EntryBytes(file, name) ?? new byte[0], EntryBytes(re, name) ?? new byte[0]));
                }
                if (options != null)
                {
                    whole++;
                    t.Check(Same(file, re), "ES1: " + what + ": the whole file byte-equal");
                }
            }
            t.Info("ES1: present: committed files compared here: " + files + " (" + whole + " as whole files, " + entries + " entries besides the manifests); the corpus of real files runs on both save layers");
            t.Check(files >= 13 && whole >= 8, "ES1: every committed file was compared (" + files + ", " + whole + " whole)");

            var golden = DocTests_T1Golden.Golden("scene.json");
            var doc = DocIo.Scene(golden);
            t.Check(doc.Nodes.Select(n => n.State).OfType<CharaNodeState>().Any() && doc.Cloth == null && DocIo.Same(golden, DocIo.Bytes(doc)), "ES1: the golden scene is written byte for byte");

            // Written by this writer: a character never given a block, an explicit empty one, an empty scene block, a block emptied again.
            var s = InfraFixtures.SmallScene(2, 1);
            var b0 = s.ToBytes(Opts());
            t.Check(FormatOf(b0) == 1 && !Scene(b0).Contains("\"cloth\""), "ES1: a scene without a block has no member, format 1");
            var c0 = (CharaNodeState)s.Scene.Nodes[0].State;
            c0.Cloth = new CharaCloth();
            s.Scene.Cloth = new SceneClothWorld();
            t.Check(Same(b0, s.ToBytes(Opts())), "ES1: an explicit empty block and an empty scene block change no byte");
            c0.Cloth = Small();
            s.Scene.Cloth = World();
            var with = s.ToBytes(Opts());
            t.Check(FormatOf(with) == 6 && !Same(b0, with), "ES1: with both blocks the scene is revision 6");
            c0.Cloth = new CharaCloth();
            s.Scene.Cloth = null;
            t.Check(Same(b0, s.ToBytes(Opts())), "ES1: emptied again, the bytes before");

            // A hand-made empty member reads silently and is not written.
            var hand = InfraFixtures.Repack(b0, m => InfraFixtures.EditJson(m, "scene.json", j =>
            {
                ((JObject)j["nodes"][0]["chara"]).Add("cloth", new JObject());
                j.Add("cloth", new JObject());
            }), "scene.json");
            var lh = SceneContainer.Load(hand, LOpts());
            t.Check(lh.Ok && lh.Findings.Count == 0 && lh.Value.Scene.Cloth == null && Same(EntryBytes(b0, "scene.json"), EntryBytes(lh.Value.ToBytes(Opts()), "scene.json")), "ES1: empty members from a file read silently and are not written");

            // Revision 6 opens only with a block: each of the earlier members keeps its own.
            t.Check(SaveFormats.ClothVersion == 6 && SaveFormats.SupportedVersion == 6 && CoreMigrationRegistry.Default.Supported == 6 && SaveFormats.MinReaderVersion == 1, "ES1: the blocks' revision 6, S = 6, minReaderVersion 1");
            c0.Ragdoll = DocTests_Ragdoll.Small();
            t.Equal(5, FormatOf(s.ToBytes(Opts())), "ES1: a ragdoll block alone: still revision 5");
            c0.Cloth = Small();
            t.Equal(6, FormatOf(s.ToBytes(Opts())), "ES1: with a cloth block: 6");
            c0.Cloth = new CharaCloth();
            s.Scene.Cloth = World();
            t.Equal(6, FormatOf(s.ToBytes(Opts())), "ES1: the scene block alone: 6");
            var u = SceneClothWorld.Parse("{\"future\": 1}");
            t.Check(!u.IsEmpty, "ES1: a scene block holding only an unknown member is not empty");
            s.Scene.Cloth = u;
            t.Equal(6, FormatOf(s.ToBytes(Opts())), "ES1: an unknown member alone: 6");
        }

        // ---------------- ES2: round trip, text, order ----------------

        static void ES2(TestRunner t)
        {
            var b = Block();
            var f = new FindingList();
            var b1 = b.ToBytes();
            var back = CharaCloth.Parse(b.ToJson(), f);
            t.Check(b1.SequenceEqual(back.ToBytes()), "ES2: a block: write -> read -> write byte-stable\n    " + DocIo.FirstDiff(b1, back.ToBytes()));
            t.Check(f.Count == 0, "ES2: it reads back with no finding (" + f + ")");
            t.Check(back.Clone().ToBytes().SequenceEqual(b1), "ES2: Clone gives the same bytes");
            var cl = back.Clone();
            cl.Parts[0].Grabs.Clear();
            cl.Parts[0].Values.SetMembers(null);
            t.Check(back.ToBytes().SequenceEqual(b1), "ES2: a Clone shares nothing");
            var w1 = World().ToBytes();
            var fw = new FindingList();
            var wb = SceneClothWorld.Parse(World().ToJson(), fw);
            t.Check(w1.SequenceEqual(wb.ToBytes()) && fw.Count == 0, "ES2: the scene block: byte-stable with no finding (" + fw + ")");

            // Each member present in the written block.
            var j = b.ToJObject();
            var top = (JObject)j["parts"][1];
            var members = new[] { "part", "renderer", "ref", "category", "vertices", "def", "drape", "values", "grabs", "broken" };
            int present = members.Count(m => top[m] != null) + (j["parts"][0]["mode"] != null ? 1 : 0) + (j["chains"] != null ? 1 : 0) + (top["grabs"][0]["to"] is JArray ? 1 : 0) + (top["grabs"][1]["to"] is JObject ? 1 : 0);
            var wj = World().ToJObject();
            present += new[] { "voxel", "skinOffset", "substeps", "maxSubsteps", "floor", "others", "jumpDistance", "obstacles" }.Count(m => wj[m] != null);
            t.Info("ES2: present: " + present + " members written (10 of the top's, the skirt's mode, the chains, both point forms, 8 of the scene block's)");
            t.Equal(22, present, "ES2: each member present");

            // The order: parts by part key then renderer, broken ascending, chains by part, obstacles by node; members in schema order.
            t.Equal("parts,chains", Names(j), "ES2: the block's members");
            t.Equal("clothes:bottom|clothes:top", j["parts"][0]["part"] + "|" + j["parts"][1]["part"], "ES2: the parts in part-key order");
            t.Equal("part,renderer,ref,category,vertices,def,drape,values,grabs,broken", Names(top), "ES2: an entry's members in order");
            t.Equal("part,renderer,ref,category,vertices,mode,values", Names(j["parts"][0]), "ES2: mode written when live, def and drape when set");
            t.Equal("[0,2]", top["broken"].ToString(Newtonsoft.Json.Formatting.None), "ES2: broken ascending");
            t.Equal("maxDistance,friction,settleSteps", Names(top["values"]), "ES2: values in the table's order");
            t.Equal("grab,vertex,radius,to,compliance", Names(top["grabs"][0]), "ES2: a grab's members");
            t.Equal("key,bone,offset", Names(top["grabs"][1]["to"]), "ES2: a point of a node: key, bone, offset");
            t.Equal("voxel,skinOffset,substeps,maxSubsteps,floor,others,jumpDistance,obstacles", Names(wj), "ES2: the scene block's members in order");
            t.Equal(ItemA + "|" + ItemB, wj["obstacles"][0]["node"] + "|" + wj["obstacles"][1]["node"], "ES2: obstacles by node id");
            t.Equal("node,shape", Names(wj["obstacles"][0]), "ES2: an obstacle writes its shape, also box");

            // The exact canonical text.
            var small = new CharaCloth();
            var e = new ClothPartEntry { Part = "clothes:top", Renderer = "o_top_test", Ref = TopRef, Category = 240, Vertices = 24, Mode = ClothPartEntry.ModeLive };
            ClothValues.Set(e.Values, "maxDistance", 0.75, e.Part, ClothValueScope.Part, out _);
            e.Grabs.Add(new ClothGrab { Id = "g1", Vertex = 3, To = ClothPoint.World(new Vec3(1.5f, 2f, -0.25f)) });
            e.Broken.Add(2);
            e.Broken.Add(0);
            small.Parts.Add(e);
            small.Chains.Add(new ClothChainEntry { Part = "hair:back", Ref = HairRef });
            const string smallText =
                "{\n  \"parts\": [\n    {\n      \"part\": \"clothes:top\",\n      \"renderer\": \"o_top_test\",\n      \"ref\": \"test.mod#205\",\n      \"category\": 240,\n" +
                "      \"vertices\": 24,\n      \"mode\": \"live\",\n      \"values\": {\n        \"maxDistance\": 0.75\n      },\n" +
                "      \"grabs\": [\n        {\n          \"grab\": \"g1\",\n          \"vertex\": 3,\n          \"radius\": 0.05,\n          \"to\": [1.5, 2.0, -0.25],\n          \"compliance\": 1E-07\n        }\n      ],\n" +
                "      \"broken\": [0, 2]\n    }\n  ],\n  \"chains\": [\n    {\n      \"part\": \"hair:back\",\n      \"ref\": \"test.mod#77\"\n    }\n  ]\n}";
            t.Equal(smallText, small.ToJson(), "ES2: the exact canonical text of a block");
            var sw = new SceneClothWorld { Voxel = 0.035f, MaxSubsteps = 16 };
            sw.Obstacles.Add(new ClothObstacle { Node = ItemA });
            string worldText = "{\n  \"voxel\": 0.035,\n  \"maxSubsteps\": 16,\n  \"obstacles\": [\n    {\n      \"node\": \"" + ItemA + "\",\n      \"shape\": \"box\"\n    }\n  ]\n}";
            t.Equal(worldText, sw.ToJson(), "ES2: the exact canonical text of the scene block");

            // A scene with both blocks: save -> load -> save byte-identical, revision 6, the section and the top level in order.
            var s = FixtureScene();
            var f1 = s.ToBytes(FixtureOptions());
            t.Equal(6, FormatOf(f1), "ES2: written as revision 6");
            var l = SceneContainer.Load(f1, LOpts());
            t.Check(l.Ok && !l.NewerFormat && l.Findings.Count == 0, "ES2: it loads with no finding (" + l + ")");
            if (!l.Ok) return;
            var f2 = l.Value.ToBytes(FixtureOptions());
            t.Check(Same(f1, f2), "ES2: save -> load -> save byte-identical\n    " + DocIo.FirstDiff(f1, f2));
            var sj = Entry(f1, "scene.json");
            t.Equal("anime,hands,face,look,fk,ik,correction,state,voice,wet,ragdoll,cloth", Names(sj["nodes"][0]["chara"]), "ES2: the section: ..., wet, ragdoll, cloth");
            t.Equal("nodes,scene,cloth", Names(sj), "ES2: the top level: nodes, scene, cloth");
            t.Equal(Block().ToJson(), CharaOf(l.Value, CharaA).Cloth.ToJson(), "ES2: the block read back");
            t.Equal(World().ToJson(), l.Value.Scene.Cloth?.ToJson(), "ES2: the scene block read back");
            var res = ContainerReader.Read(f1).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal)).ToList();
            t.Check(res.Count == 2 && res.All(x => ClothBlobs.IsClothBlob(x.Data)) && res.Select(x => x.Name).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(Block().ResNames().OrderBy(n => n, StringComparer.Ordinal)),
                "ES2: the two blobs are the file's res entries, named by the block");
            var withExt = FixtureScene();
            withExt.Scene.Ext.Set("test.plugin", JObject.Parse("{\"a\": 1}"));
            t.Equal("nodes,scene,cloth,ext", Names(Entry(withExt.ToBytes(FixtureOptions()), "scene.json")), "ES2: the scene block before ext");

            // The blobs are reached by the scan: a scene whose block names no blob any more drops them on save.
            var gone = FixtureScene();
            CharaOf(gone, CharaA).Cloth = Small();
            t.Check(ContainerReader.Read(gone.ToBytes(FixtureOptions())).Entries.All(x => !x.Name.StartsWith("res/", StringComparison.Ordinal)), "ES2: blobs no block names are not written");

            // The reader: required members, types, nulls.
            int caught = 0;
            void Bad(string json, string what)
            {
                try { CharaCloth.Parse(json); t.Check(false, "ES2: " + what + " fails the read"); }
                catch (SaveFormatException) { caught++; }
            }
            const string P = "\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 1, \"vertices\": 3";
            Bad("{\"parts\": [{" + P.Replace("\"part\": \"clothes:top\", ", "") + "}]}", "a part without part");
            Bad("{\"parts\": [{" + P.Replace(", \"vertices\": 3", "") + "}]}", "a part without vertices");
            Bad("{\"parts\": [{" + P.Replace("\"a.b#1\"", "\"nope\"") + "}]}", "a ref that is no ref");
            Bad("{\"parts\": [{" + P + ", \"def\": \"res/xyz.bin\"}]}", "a def that is no res name");
            Bad("{\"parts\": [{" + P + ", \"drape\": null}]}", "a null drape");
            Bad("{\"parts\": [{" + P + ", \"mode\": 1}]}", "a mode that is a number");
            Bad("{\"parts\": [{" + P + ", \"values\": []}]}", "values that are an array");
            Bad("{\"parts\": [{" + P + ", \"broken\": [1.5]}]}", "a broken index that is a fraction");
            Bad("{\"parts\": [{" + P + ", \"grabs\": [{\"grab\": \"g1\", \"to\": [0, 0, 0]}]}]}", "a grab without vertex");
            Bad("{\"parts\": [{" + P + ", \"grabs\": [{\"grab\": \"g1\", \"vertex\": 1}]}]}", "a grab without to");
            Bad("{\"parts\": [{" + P + ", \"grabs\": [{\"grab\": \"g1\", \"vertex\": 1, \"to\": [0, 0]}]}]}", "a point of two numbers");
            Bad("{\"parts\": [{" + P + ", \"grabs\": [{\"grab\": \"g1\", \"vertex\": 1, \"to\": \"x\"}]}]}", "a point that is text");
            Bad("{\"parts\": [{" + P + ", \"grabs\": [{\"grab\": \"g1\", \"vertex\": 1, \"to\": {\"bone\": \"b\"}}]}]}", "a point of a node without key");
            Bad("{\"chains\": [{\"part\": \"hair:back\"}]}", "a chain without ref");
            Bad("{\"parts\": {}}", "parts that are an object");
            Bad("[]", "a block that is an array");
            int wcaught = 0;
            foreach (var json in new[] { "{\"voxel\": \"x\"}", "{\"substeps\": 8.5}", "{\"maxSubsteps\": null}", "{\"others\": 1}", "{\"obstacles\": [{\"shape\": \"box\"}]}", "{\"obstacles\": [{\"node\": \"x\"}]}", "{\"floor\": null}" })
            {
                try { SceneClothWorld.Parse(json); t.Check(false, "ES2: " + json + " fails the read"); }
                catch (SaveFormatException) { wcaught++; }
            }
            t.Info("ES2: present: " + caught + " bad blocks and " + wcaught + " bad scene blocks fail the read");
            t.Check(caught == 16 && wcaught == 7, "ES2: every bad member fails the read (" + caught + ", " + wcaught + ")");

            // Kept and reported: an unknown mode, floor, shape (json.unknownEnum, acting as the default), unknown members at each level, strands.
            var fk = new FindingList();
            var odd = CharaCloth.Parse("{\"parts\": [{" + P + ", \"mode\": \"puppet\", \"future\": 1, \"grabs\": [{\"grab\": \"g1\", \"vertex\": 1, \"to\": {\"key\": \"" + CharaB + "\", \"later\": true}, \"x\": 2}], \"values\": {\"wind\": 3}}]," +
                " \"chains\": [{\"part\": \"hair:back\", \"ref\": \"a.b#2\", \"y\": [1]}], \"strands\": {\"guides\": 12}, \"z\": null}", fk);
            t.Check(odd.Parts[0].Mode == "puppet" && odd.Parts[0].AppliedMode == "still" && fk.CountOf("json.unknownEnum") == 1, "ES2: an unknown mode is kept and acts as still (" + fk + ")");
            t.Check(odd.Strands != null && odd.Unknown?.Get("z") != null && odd.Parts[0].Unknown?.Get("future") != null && odd.Parts[0].Grabs[0].Unknown?.Get("x") != null &&
                    odd.Parts[0].Grabs[0].To.Unknown?.Get("later") != null && odd.Chains[0].Unknown?.Get("y") != null && odd.Parts[0].Values.Has("wind"), "ES2: unknown members kept at each level, strands too");
            var oddBack = CharaCloth.Parse(odd.ToJson());
            t.Check(oddBack.ToJson() == odd.ToJson() && odd.ToJson().Contains("\"strands\""), "ES2: and written back");
            t.Equal("parts,chains,strands,z", Names(odd.ToJObject()), "ES2: strands after chains, unknown members last");
            var fo = new FindingList();
            var ow = SceneClothWorld.Parse("{\"floor\": \"lava\", \"obstacles\": [{\"node\": \"" + ItemA + "\", \"shape\": \"sphere\"}]}", fo);
            t.Check(ow.AppliedFloor == "map" && ow.Obstacles[0].AppliedShape == "box" && fo.CountOf("json.unknownEnum") == 2 && ow.ToJson().Contains("lava") && ow.ToJson().Contains("sphere"),
                "ES2: an unknown floor and shape are kept and act as map and box (" + fo + ")");
        }

        // ---------------- ES3: the drape blob ----------------

        static void ES3(TestRunner t)
        {
            var d = Drape(TopVertices);
            var bytes = ClothBlobs.WriteDrape(d);
            t.Equal(12 + 12 * TopVertices, bytes.Length, "ES3: a drape of 24 vertices is 12 + 12 x 24 bytes");
            t.Check(bytes[0] == 'H' && bytes[1] == 'N' && bytes[2] == 'C' && bytes[3] == 'S' && InfraFixtures.U16(bytes, 4) == 1 && InfraFixtures.U16(bytes, 6) == 0 && InfraFixtures.U32(bytes, 8) == TopVertices,
                "ES3: the header: HNCS, version 1, flags 0, the vertex count");
            t.Check(BitConverter.ToSingle(bytes, 12) == 0f && BitConverter.ToInt32(bytes, 12) == unchecked((int)0x80000000), "ES3: -0 stored as its bits, little-endian");
            var back = ClothBlobs.ReadDrape(bytes);
            bool bits = back.Vertices == d.Vertices && back.Offsets.Length == d.Offsets.Length;
            for (int i = 0; bits && i < d.Offsets.Length; i++) bits = BitConverter.ToInt32(BitConverter.GetBytes(back.Offsets[i]), 0) == BitConverter.ToInt32(BitConverter.GetBytes(d.Offsets[i]), 0);
            t.Check(bits, "ES3: read back bit for bit (-0, the smallest denormal, the largest float)");
            t.Check(ClothBlobs.WriteDrape(back).SequenceEqual(bytes), "ES3: and written again to the byte");
            t.Check(back.Matches(TopVertices) && !back.Matches(TopVertices + 1), "ES3: the vertex count is checked (cloth.drapeMismatch is the runtime's)");
            var big = ClothBlobs.WriteDrape(Drape(4212, 7));
            t.Info("ES3: present: a drape of 4,212 vertices is " + big.Length + " bytes");
            t.Check(big.Length == 50556 && ClothBlobs.ReadDrape(big).Offsets.Length == 3 * 4212, "ES3: 4,212 vertices");
            t.Check(ClothBlobs.WriteDrape(new ClothDrape(0)).Length == 12 && ClothBlobs.ReadDrape(ClothBlobs.WriteDrape(new ClothDrape(0))).Vertices == 0, "ES3: an empty drape");
            t.Equal("res/" + ClothBlobs.Sha256(bytes) + ".bin", ClothBlobs.ResName(bytes), "ES3: its scene name");
            t.Equal(ClothBlobs.Sha256(bytes), ClothBlobs.ShaOf(ClothBlobs.ResName(bytes)), "ES3: and back to the hash");

            int refused = 0;
            void Corrupt(Func<byte[], byte[]> edit, string what)
            {
                var b = edit((byte[])bytes.Clone());
                var e = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDrape(b), "ES3: " + what + " does not read");
                if (e != null) { refused++; t.Check(e.Code == ClothFindings.BlobCorrupt, "ES3: " + what + ": cloth.blobCorrupt"); }
            }
            Corrupt(b => { b[3] = (byte)'G'; return b; }, "another magic");
            Corrupt(b => { b[4] = 2; return b; }, "version 2");
            Corrupt(b => { b[4] = 0; return b; }, "version 0");
            Corrupt(b => { b[6] = 1; return b; }, "a flag");
            Corrupt(b => b.Take(b.Length - 1).ToArray(), "a byte short");
            Corrupt(b => b.Concat(new byte[] { 0 }).ToArray(), "a byte over");
            Corrupt(b => { b[8]++; return b; }, "a count one higher");
            Corrupt(b => b.Take(10).ToArray(), "a cut header");
            Corrupt(b => { Array.Copy(BitConverter.GetBytes(float.NaN), 0, b, 16, 4); return b; }, "a NaN");
            Corrupt(b => { Array.Copy(BitConverter.GetBytes(float.PositiveInfinity), 0, b, 20, 4); return b; }, "an infinity");
            t.Check(!ClothBlobs.TryReadDrape(new byte[] { 1, 2, 3 }, out _, out string why3) && why3 != null, "ES3: TryReadDrape gives what stops it");
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(new ClothDrape { Vertices = 2, Offsets = new float[5] }), "ES3: a drape whose floats are not 3 x its vertices is not written");
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(new ClothDrape { Vertices = 1, Offsets = new[] { 0f, float.NaN, 0f } }), "ES3: nor one holding a NaN");
            t.Info("ES3: present: " + refused + " corrupt drapes refused");
            t.Check(refused == 10, "ES3: every corrupt drape refused (" + refused + ")");
        }

        // ---------------- ES4: the definition blob ----------------

        static void ES4(TestRunner t)
        {
            var d = Definition();
            var bytes = ClothBlobs.WriteDefinition(d);
            t.Check(bytes[0] == 'H' && bytes[1] == 'N' && bytes[2] == 'C' && bytes[3] == 'G' && InfraFixtures.U16(bytes, 4) == 1 && InfraFixtures.U16(bytes, 6) == 4, "ES4: HNCG, version 1, four sections");
            uint keyLen = InfraFixtures.U32(bytes, 8);
            var key = JObject.Parse(Encoding.UTF8.GetString(bytes, 12, (int)keyLen));
            t.Equal("category,ref,renderer,vertices", Names(key), "ES4: the key {category, ref, renderer, vertices}");
            var back = ClothBlobs.ReadDefinition(bytes);
            t.Check(back.Key.SameAs(d.Key) && back.Multipliers.SequenceEqual(d.Multipliers) && back.Seams.Count == 3 && back.Seams[1].Kind == ClothSeam.KindButton && back.Seams[1].Break == 1.25f &&
                    back.Layer == 1 && back.Values.ToJObject().ToString() == d.Values.ToJObject().ToString() && back.Unknown.Count == 0, "ES4: read back: key, multipliers, seams, layer, values");
            t.Check(ClothBlobs.WriteDefinition(back).SequenceEqual(bytes), "ES4: written again to the byte");
            t.Check(back.MultiplierOf(0) == 0f && back.MultiplierOf(1) == 0f, "ES4: multiplier 0: pinned");
            t.Check(back.MultiplierOf(5) == 1.5f, "ES4: 150 = 1.5 (" + back.MultiplierOf(5) + ")");
            t.Check(back.MultiplierOf(23) == 2.55f && ClothBlobs.Multiplier(255) == 2.55f && ClothBlobs.Multiplier(1) == 0.01f, "ES4: 255 = 2.55 (" + back.MultiplierOf(23) + ")");
            t.Check(back.MultiplierOf(2) == 1f && back.MultiplierOf(99) == 1f && back.MultiplierOf(-1) == 1f, "ES4: 100 and outside the garment: 1 (" + back.MultiplierOf(2) + ")");

            // Unknown sections kept in order, through rewrites.
            var withNine = Definition();
            withNine.Unknown.Add(new ClothSection { Id = 63, Payload = new byte[] { 9, 8 } });
            withNine.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 1, 2, 3 } });
            withNine.Unknown.Add(new ClothSection { Id = 300, Payload = new byte[0] });
            var nine = ClothBlobs.WriteDefinition(withNine);
            var r9 = ClothBlobs.ReadDefinition(nine);
            t.Info("ES4: present: a definition with sections 1, 2, 3, 4, 9, 63, 300");
            t.Equal("9,63,300", string.Join(",", r9.Unknown.Select(u => u.Id)), "ES4: unknown sections kept in id order");
            t.Check(r9.Unknown[0].Payload.SequenceEqual(new byte[] { 1, 2, 3 }) && r9.Unknown[2].Payload.Length == 0, "ES4: with their bytes");
            var again = nine;
            for (int i = 0; i < 3; i++)
            {
                var x = ClothBlobs.ReadDefinition(again);
                x.Seams.Add(new ClothSeam { A = 1, B = 4 + i });
                again = ClothBlobs.WriteDefinition(x);
            }
            var r3 = ClothBlobs.ReadDefinition(again);
            t.Check(r3.Seams.Count == 6 && string.Join(",", r3.Unknown.Select(u => u.Id)) == "9,63,300", "ES4: three edits later the unknown sections are still there, in order");
            var ids = new List<int>();
            int p = 12 + (int)InfraFixtures.U32(nine, 8);
            for (int i = 0; i < InfraFixtures.U16(nine, 6); i++)
            {
                ids.Add(InfraFixtures.U16(nine, p));
                p += 6 + (int)InfraFixtures.U32(nine, p + 2);
            }
            t.Equal("1,2,3,4,9,63,300", string.Join(",", ids), "ES4: sections written by ascending id");
            t.Check(p == nine.Length, "ES4: and nothing after the last");

            // At its defaults: not written; a default section is left out.
            var plain = new ClothDefinition(TopKey);
            t.Check(plain.IsDefault && InfraFixtures.U16(ClothBlobs.WriteDefinition(plain), 6) == 0, "ES4: a definition at its defaults holds no section");
            plain.Multipliers = plain.MultipliersOrDefault();
            t.Check(plain.IsDefault && InfraFixtures.U16(ClothBlobs.WriteDefinition(plain), 6) == 0, "ES4: multipliers all 100 are the default and not written");
            var entry = new ClothPartEntry { Part = TopKey.Part, Renderer = TopKey.Renderer, Ref = TopKey.Ref, Category = TopKey.Category, Vertices = TopKey.Vertices, Def = "res/" + new string('a', 64) + ".bin" };
            var resStore = new ResStore();
            ClothEdits.StoreDefinition(entry, plain, resStore);
            t.Check(entry.Def == null && resStore.Count == 0, "ES4: storing a definition at its defaults names none and writes nothing (def absent)");
            ClothEdits.StoreDefinition(entry, Definition(), resStore);
            t.Check(entry.Def == ClothBlobs.ResName(bytes) && resStore.Count == 1 && resStore.Get(entry.Def).SequenceEqual(bytes), "ES4: a definition that holds something is stored and named");
            var gotten = ClothEdits.DefinitionOf(entry, resStore, out string why);
            t.Check(why == null && ClothBlobs.WriteDefinition(gotten).SequenceEqual(bytes), "ES4: and read back from the scene's resources");
            entry.Def = null;
            t.Check(ClothEdits.DefinitionOf(entry, resStore, out _).IsDefault, "ES4: an entry without one has the defaults of its key");
            entry.Def = "res/" + new string('b', 64) + ".bin";
            t.Check(ClothEdits.DefinitionOf(entry, resStore, out string why2) == null && why2.StartsWith(ClothFindings.BlobMissing, StringComparison.Ordinal), "ES4: a blob the scene does not hold: cloth.blobMissing");

            // The key is checked against the garment.
            t.Check(back.KeyMatches(TopKey), "ES4: the key matches its garment");
            t.Check(!back.KeyMatches(new ClothGarmentKey("clothes:top", "o_top_test", TopRef, 240, TopVertices + 1)) && !back.KeyMatches(new ClothGarmentKey("clothes:top", "o_top_other", TopRef, 240, TopVertices)) &&
                    !back.KeyMatches(new ClothGarmentKey("clothes:top", "o_top_test", "test.mod#206", 240, TopVertices)) && !back.KeyMatches(new ClothGarmentKey("clothes:top", "o_top_test", TopRef, 241, TopVertices)),
                "ES4: and not another vertex count, renderer, ref or category (cloth.defMismatch is the runtime's)");
            t.Check(back.KeyMatches(new ClothGarmentKey("clothes:0", "o_top_test", TopRef, 240, TopVertices)), "ES4: the part is not in a definition's key");

            // What does not read.
            int refused = 0;
            void Corrupt(byte[] b, string what)
            {
                var e = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDefinition(b), "ES4: " + what + " does not read");
                if (e != null) refused++;
            }
            byte[] Edit(Action<byte[]> a) { var b = (byte[])bytes.Clone(); a(b); return b; }
            Corrupt(Edit(b => b[3] = (byte)'S'), "another magic");
            Corrupt(Edit(b => b[4] = 2), "version 2");
            Corrupt(Edit(b => b[6] = 5), "a section count too high");
            Corrupt(bytes.Concat(new byte[] { 1 }).ToArray(), "a byte after the last section");
            Corrupt(bytes.Take(bytes.Length - 1).ToArray(), "a byte short");
            Corrupt(Edit(b => b[8] = 200), "a key length that is not the key's");
            Corrupt(Edit(b => b[12] = (byte)'['), "a key that is no object");
            var noKeyRef = ClothBlobs.WriteDefinition(new ClothDefinition { Key = new ClothDefKey { Ref = "a.b#1", Renderer = "r", Vertices = 2 } });
            Corrupt(ReplaceBytes(noKeyRef, Encoding.ASCII.GetBytes("a.b#1"), Encoding.ASCII.GetBytes("a.b-1")), "a key whose ref is no ref");
            var twice = Definition();
            twice.Unknown.Add(new ClothSection { Id = 8, Payload = new byte[0] });   // (7.4) 7 is known (chain neighbours): the placeholder is 8
            var tw = ClothBlobs.WriteDefinition(twice);
            int pos = 12 + (int)InfraFixtures.U32(tw, 8);
            for (int i = 0; i < 4; i++) pos += 6 + (int)InfraFixtures.U32(tw, pos + 2);
            var dup = (byte[])tw.Clone();
            dup[pos] = 4;
            Corrupt(dup, "a section id repeated (4 after 4)");
            Corrupt(Splice(ClothBlobs.WriteDefinition(Definition()), 25), "multipliers of another length than the key's vertices");
            var seams = Definition();
            seams.Seams[0].Break = float.NaN;
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDefinition(seams), "ES4: a seam whose break is not finite is not written");
            var badSeam = (byte[])bytes.Clone();
            int sp = 12 + (int)keyLen;
            sp += 6 + (int)InfraFixtures.U32(badSeam, sp + 2);
            Array.Copy(BitConverter.GetBytes(float.PositiveInfinity), 0, badSeam, sp + 6 + 4 + 8, 4);
            Corrupt(badSeam, "a seam's break that is not finite");
            var badCount = (byte[])bytes.Clone();
            badCount[sp + 6] = 4;
            Corrupt(badCount, "a seam count that is not the section's length");
            var layer2 = (byte[])bytes.Clone();
            int lp = sp + 6 + (int)InfraFixtures.U32(bytes, sp + 2);
            layer2[lp + 2] = 2;
            Corrupt(layer2, "a layer section of two bytes");
            var vals = Definition();
            vals.Values.SetMembers(null);
            vals.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[0] });
            var vb = ClothBlobs.WriteDefinition(vals);
            int vp = 12 + (int)InfraFixtures.U32(vb, 8);
            for (int i = 0; i < 3; i++) vp += 6 + (int)InfraFixtures.U32(vb, vp + 2);
            vb[vp] = 4;
            Corrupt(vb, "values that are no JSON object");
            t.Info("ES4: present: " + refused + " corrupt definitions refused");
            t.Check(refused == 14, "ES4: every corrupt definition refused (" + refused + ")");
            t.Check(!ClothBlobs.TryReadDefinition(Encoding.ASCII.GetBytes("HNCS"), out _, out string why4) && why4 != null, "ES4: TryReadDefinition gives what stops it");
            t.Check(ClothBlobs.IsDefinition(bytes) && !ClothBlobs.IsDrape(bytes) && ClothBlobs.IsClothBlob(bytes) && ResStore.IsClothBlob(bytes) && !ResStore.IsBakeBlob(bytes), "ES4: the magics");

            // The resources take cloth blobs as bin, with no finding; other content is refused as before.
            var rs = new ResStore();
            string n1 = rs.AddBlob(bytes), n2 = rs.AddBlob(ClothBlobs.WriteDrape(Drape()));
            t.Check(n1.EndsWith(".bin", StringComparison.Ordinal) && n2.EndsWith(".bin", StringComparison.Ordinal) && rs.Count == 2 && n1 == ClothBlobs.ResName(bytes), "ES4: AddBlob takes HNCG and HNCS as bin");
            t.Throws<ArgumentException>(() => rs.AddBlob(new byte[] { (byte)'H', (byte)'N', (byte)'C', (byte)'X' }), "ES4: AddBlob refuses another HNC magic");
            t.Throws<ArgumentException>(() => ClothBlobs.AddTo(rs, InfraFixtures.FakePng(1)), "ES4: AddTo refuses a PNG");
            t.Check(rs.AddBlob(new byte[] { (byte)'H', (byte)'N', (byte)'B', (byte)'K', 0 }).EndsWith(".bin", StringComparison.Ordinal), "ES4: a bake blob still goes in");
        }

        static byte[] ReplaceBytes(byte[] b, byte[] from, byte[] to)
        {
            for (int i = 0; i + from.Length <= b.Length; i++)
                if (b.Skip(i).Take(from.Length).SequenceEqual(from))
                {
                    var o = (byte[])b.Clone();
                    Array.Copy(to, 0, o, i, to.Length);
                    return o;
                }
            throw new InvalidOperationException("not found");
        }

        // The definition of Definition() with its multipliers section claiming another length: the section's payload grows by one byte (and the key's vertex count stays).
        static byte[] Splice(byte[] b, int newLength)
        {
            int p = 12 + (int)InfraFixtures.U32(b, 8);
            int len = (int)InfraFixtures.U32(b, p + 2);
            var o = new List<byte>(b.Take(p + 2));
            o.AddRange(BitConverter.GetBytes((uint)newLength));
            o.AddRange(b.Skip(p + 6).Take(len));
            for (int i = len; i < newLength; i++) o.Add(100);
            o.AddRange(b.Skip(p + 6 + len));
            return o.ToArray();
        }

        // ---------------- ES5: as far as this reader can show it ----------------

        static void ES5(TestRunner t)
        {
            string path = FixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "ES5: fixture " + path + " present"); return; }
            var fixture = File.ReadAllBytes(path);
            var now = FixtureScene().ToBytes(FixtureOptions());
            foreach (var e in ContainerReader.Read(fixture).Entries)
                t.Check(Same(e.Data, EntryBytes(now, e.Name)), "ES5: the fixture's " + e.Name + " is what this writer writes for it");
            t.Equal(string.Join(",", ContainerReader.Read(fixture).Entries.Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal)), string.Join(",", ContainerReader.Read(now).Entries.Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal)), "ES5: this writer writes the fixture's entries and no others");
            t.Check(FormatOf(fixture) == 6 && (int)Entry(fixture, "manifest.json")["minReaderVersion"] == 1, "ES5: the fixture is revision 6, minReaderVersion 1");
            var sj = Entry(fixture, "scene.json");
            t.Equal("anime,hands,face,look,fk,ik,correction,state,voice,wet,ragdoll,cloth", Names(sj["nodes"][0]["chara"]), "ES5: the first character holds the three blocks");
            t.Equal("anime,hands,face,look,fk,ik,correction,state,voice,cloth", Names(sj["nodes"][1]["chara"]), "ES5: the second the cloth block alone");
            t.Equal("anime,hands,face,look,fk,ik,correction,state,voice", Names(sj["nodes"][2]["chara"]), "ES5: the third none");
            t.Equal("nodes,scene,cloth", Names(sj), "ES5: and the top level the scene block");
            int blobs = ContainerReader.Read(fixture).Entries.Count(e => e.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsClothBlob(e.Data));
            t.Info("ES5: present: blocks 2 + 1, blobs " + blobs);
            t.Equal(2, blobs, "ES5: the two blobs in the file");

            var l6 = SceneContainer.Load(fixture, LOpts());
            t.Check(l6.Ok && !l6.NewerFormat && l6.Findings.Count == 0, "ES5: this reader reads the fixture with no finding (" + l6 + ")");
            if (!l6.Ok) return;
            string blockJson = Block().ToJson(), smallJson = Small().ToJson(), worldJson = World().ToJson();
            t.Equal(blockJson, CharaOf(l6.Value, CharaA).Cloth.ToJson(), "ES5: and the block's values");
            t.Equal(smallJson, CharaOf(l6.Value, CharaB).Cloth.ToJson(), "ES5: and the second block's");
            t.Check(CharaOf(l6.Value, CharaC).Cloth.IsEmpty, "ES5: the third character has none");
            t.Equal(worldJson, l6.Value.Scene.Cloth?.ToJson(), "ES5: and the scene block's values");

            // An S = 5 reader: NewerFormat and the one finding.
            var l5 = SceneContainer.Load(fixture, LOpts(Registry5()));
            t.Check(l5.Ok && l5.NewerFormat && l5.Findings.Count == 1 && l5.Findings[0].Code == "manifest.newerFormat" && l5.Findings[0].Message == "format 6 is newer than 5; unknown parts are kept",
                "ES5: an S = 5 registry reads it with NewerFormat and the single finding manifest.newerFormat (" + l5 + ")");
            if (!l5.Ok) return;

            // What that reader holds: the blocks as unknown members, written back in place; the blobs stay, their names being in the text.
            var c = l5.Value;
            var raw = DocReader.Parse(EntryBytes(fixture, "scene.json"), "scene.json");
            for (int i = 0; i < 2; i++)
            {
                var held = (CharaNodeState)c.Scene.Nodes[i].State;
                held.Cloth = new CharaCloth();
                held.Unknown = new JsonLeftovers();
                held.Unknown.Add("cloth", raw["nodes"][i]["chara"]["cloth"].DeepClone());
            }
            c.Scene.Cloth = null;
            c.Scene.Unknown = new JsonLeftovers();
            c.Scene.Unknown.Add("cloth", raw["cloth"].DeepClone());
            string saved = Path.Combine(TempOf(t), "es5_downgraded.hs2nscene");
            var sr = c.Save(saved, FixtureOptions());
            t.Check(sr.Ok && sr.Downgraded && sr.Findings.Count == 0, "ES5: saving it reports Downgraded and nothing else (" + sr.Findings + ")");
            var back = File.ReadAllBytes(saved);
            t.Equal(5, FormatOf(back), "ES5: written as its own lowest covering revision: 5, for the wet and ragdoll blocks");
            t.Check(Same(EntryBytes(fixture, "scene.json"), EntryBytes(back, "scene.json")), "ES5: scene.json byte-equal\n    " + DocIo.FirstDiff(EntryBytes(fixture, "scene.json") ?? new byte[0], EntryBytes(back, "scene.json") ?? new byte[0]));
            foreach (var e in ContainerReader.Read(fixture).Entries)
            {
                if (e.Name == "manifest.json" || e.Name == "scene.json") continue;
                t.Check(Same(e.Data, EntryBytes(back, e.Name)), "ES5: " + e.Name + " byte-equal");
            }

            var lb = SceneContainer.Load(back, LOpts());
            t.Check(lb.Ok && !lb.NewerFormat && lb.Findings.Count == 0, "ES5: this reader then reads it silently (" + lb + ")");
            if (!lb.Ok) return;
            t.Equal(blockJson, CharaOf(lb.Value, CharaA).Cloth.ToJson(), "ES5: with the same values");
            t.Equal(worldJson, lb.Value.Scene.Cloth?.ToJson(), "ES5: the scene block too");
            t.Check(CharaOf(lb.Value, CharaA).Unknown == null && lb.Value.Scene.Unknown == null, "ES5: the members are known again");
            t.Check(FormatOf(lb.Value.ToBytes(FixtureOptions())) == 6, "ES5: and writes revision 6 again");
        }

        // ---------------- ES6: inactive entries ----------------

        static void ES6(TestRunner t)
        {
            var b = Block();
            var other = new ClothPartEntry { Part = "clothes:top", Renderer = "o_top_test", Ref = "test.mod#206", Category = 240, Vertices = 30 };
            ClothValues.Set(other.Values, "maxDistance", 1.5, other.Part, ClothValueScope.Part, out _);
            b.Parts.Add(other);
            string text = b.ToJson();
            var wornA = new HashSet<ClothGarmentKey> { TopKey, SkirtKey };
            var active = b.ActiveParts(wornA);
            var inactive = b.InactiveParts(wornA);
            t.Info("ES6: present: 3 entries, 2 worn");
            t.Check(active.Count == 2 && inactive.Count == 1 && inactive[0].Ref == "test.mod#206", "ES6: the garment no longer worn is inactive, the others act");
            var s = InfraFixtures.SmallScene(1, 0);
            ((CharaNodeState)s.Scene.Nodes[0].State).Cloth = b;
            var f1 = s.ToBytes(Opts());
            var l = SceneContainer.Load(f1, LOpts());
            t.Check(l.Ok && l.Findings.Count == 0 && ((CharaNodeState)l.Value.Scene.Nodes[0].State).Cloth.ToJson() == text && Same(f1, l.Value.ToBytes(Opts())), "ES6: written back unchanged, with no finding");
            var wornB = new HashSet<ClothGarmentKey> { new ClothGarmentKey("clothes:0", "o_top_test", "test.mod#206", 240, 30), SkirtKey };
            var revived = b.ActiveParts(wornB);
            t.Check(revived.Count == 2 && revived.Any(e => e.Ref == "test.mod#206") && b.InactiveParts(wornB).Single().Ref == TopRef, "ES6: when its garment is worn again it revives (the part's other spelling too)");
            t.Check(b.Find(TopKey) != null && b.FindAll("clothes:top", "o_top_test").Count == 2 && b.PartsOf("clothes:0").Count == 2, "ES6: both entries of one renderer name are kept side by side");
            t.Check(b.ActiveParts(null).Count == 0 && b.InactiveParts(null).Count == 3, "ES6: nothing worn: every entry inactive");
            t.Equal(2, ClothEdits.Unuse(b, "clothes:top"), "ES6: cloth.use {on: false} drops the part's entries, the inactive one too");
            t.Check(b.Parts.Count == 1 && b.Parts[0].Part == "clothes:bottom", "ES6: the other part stays");
        }

        // ---------------- ES8: character and coordinate files ----------------

        static void ES8(TestRunner t)
        {
            var with = FixtureScene();
            var without = FixtureScene();
            foreach (var n in without.Scene.Nodes) if (n.State is CharaNodeState c) c.Cloth = new CharaCloth();
            without.Scene.Cloth = null;
            t.Info("ES8: present: the scene's first character has " + CharaOf(with, CharaA).Cloth.Parts.Count + " cloth entries");
            t.Check(!CharaOf(with, CharaA).Cloth.IsEmpty, "ES8: an instance's block exists");
            int files = 0;
            foreach (var id in new[] { CharaA, CharaB, CharaC })
            {
                var a = with.ExtractCharacter(id).ToBytes(Opts());
                var b = without.ExtractCharacter(id).ToBytes(Opts());
                t.Check(Same(a, b), "ES8: character " + id.Substring(28) + ": the character file is byte-equal with and without cloth in the scene");
                foreach (var e in ContainerReader.Read(a).Entries) if (e.Name.EndsWith(".json", StringComparison.Ordinal)) t.Check(!Text(e.Data).Contains("\"cloth\""), "ES8: " + e.Name + " holds no cloth");
                var coordA = new CoordContainer { Coord = with.ExtractCharacter(id).Coord }.ToBytes(Opts());
                var coordB = new CoordContainer { Coord = without.ExtractCharacter(id).Coord }.ToBytes(Opts());
                t.Check(Same(coordA, coordB) && ContainerReader.Read(coordA).Entries.All(e => !e.Name.EndsWith(".json", StringComparison.Ordinal) || !Text(e.Data).Contains("\"cloth\"")), "ES8: the coordinate file too");
                files += 2;
            }
            t.Info("ES8: present: three characters, two files each (" + files + " files)");
        }

        // ---------------- ES9: limits ----------------

        static ClothPartEntry Entry(int i) => new ClothPartEntry { Part = "acc:" + Id(0x500 + i), Renderer = "r" + i, Ref = "test.mod#" + (i + 1), Category = 350, Vertices = 10 };

        static void ES9(TestRunner t)
        {
            t.Check(ClothLimits.MaxParts == 64 && ClothLimits.MaxGrabs == 16 && ClothLimits.MaxSeams == 4096 && ClothLimits.MaxObstacles == 32 && ClothLimits.MaxChains == 64, "ES9: 64 parts, 16 grabs, 4,096 seams, 32 obstacles (64 chains)");

            // A block: parts.
            var b = new CharaCloth();
            for (int i = 0; i < ClothLimits.MaxParts; i++) b.Parts.Add(Entry(i));
            t.Check(b.Problem() == null, "ES9: 64 parts");
            var e65 = ClothEdits.Use(b, new ClothGarmentKey("acc:" + Id(0x600), "r", "test.mod#1", 350, 10), null, null, out string why);
            t.Check(e65 == null && why.StartsWith(ClothFindings.Limit), "ES9: a 65th refused by cloth.use (" + why + ")");
            var before = b.Clone();
            b.Parts.Add(Entry(100));
            string p = b.Problem(before);
            t.Check(p != null && p.StartsWith(ClothFindings.Limit) && p.Contains("64"), "ES9: a block of 65: cloth.limit (" + p + ")");
            var fr = new FindingList();
            var read = CharaCloth.Parse(b.ToJson(), fr);
            t.Check(read.Parts.Count == 65 && read.AppliedParts().Count() == 64 && fr.CountOf(ClothFindings.Limit) == 1, "ES9: a file's 65 kept, 64 applied, reported (" + fr + ")");
            t.Check(read.Problem(read) == null, "ES9: a file's excess may stay");
            var fewer = read.Clone();
            fewer.Parts.RemoveAt(0);
            t.Check(fewer.Problem(read) == null, "ES9: or shrink");

            // A second entry for one garment.
            var two = Small();
            two.Parts.Add(Small().Parts[0]);
            t.Check(two.Problem()?.StartsWith(ClothFindings.Limit) == true, "ES9: a second entry for one garment refused");
            var f2 = new FindingList();
            var two2 = CharaCloth.Parse(two.ToJson(), f2);
            t.Check(two2.AppliedParts().Count() == 1 && f2.CountOf(ClothFindings.Limit) == 1, "ES9: from a file: kept, the first acts (" + f2 + ")");
            var spelt = Small().ToJObject();
            var other = (JObject)spelt["parts"][0].DeepClone();
            other["part"] = "clothes:0";
            ((JArray)spelt["parts"]).Add(other);   // the file's order: clothes:top, clothes:0 (one garment); the writer's: clothes:0 first
            var sa = CharaCloth.Parse(spelt.ToString());
            var sb = CharaCloth.Parse(sa.ToJson());
            t.Check(sa.AppliedParts().Single().Part == "clothes:0" && sb.AppliedParts().Single().Part == "clothes:0",
                "ES9: of two spellings of one garment the writer's first acts, before and after a save");

            // Grabs.
            var g = Small();
            var ge = g.Parts[0];
            for (int i = 0; i < ClothLimits.MaxGrabs; i++) t.Check(ClothEdits.Grab(ge, i % ge.Vertices, 0.05f, ClothPoint.World(Vec3.Zero), 1e-6f, out _) != null, "ES9: grab " + (i + 1));
            t.Equal("g16", ge.Grabs[15].Id, "ES9: ids g1 to g16");
            t.Check(ClothEdits.Grab(ge, 0, 0.05f, ClothPoint.World(Vec3.Zero), 1e-6f, out string gw) == null && gw.StartsWith(ClothFindings.Limit), "ES9: a 17th refused (" + gw + ")");
            var gb = g.Clone();
            ge.Grabs.Add(new ClothGrab { Id = "x", Vertex = 1 });
            t.Check(g.Problem(gb)?.StartsWith(ClothFindings.Limit) == true, "ES9: a block of 17 grabs on a part refused");
            var fg = new FindingList();
            var gr = CharaCloth.Parse(g.ToJson(), fg);
            t.Check(gr.Parts[0].AppliedGrabs().Count() == 16 && fg.CountOf(ClothFindings.Limit) == 1, "ES9: a file's 17 kept, 16 applied (" + fg + ")");
            t.Check(ClothEdits.Grab(Small().Parts[0], 99, 0.05f, ClothPoint.World(Vec3.Zero), 0f, out string gv) == null && gv.Contains("vertex"), "ES9: a vertex not of the garment refused");
            t.Check(ClothEdits.Grab(Small().Parts[0], 1, 2f, ClothPoint.World(Vec3.Zero), 0f, out string gr2) == null && gr2.StartsWith(ClothFindings.Limit), "ES9: a radius past 1 refused");

            // Grab ids: the reader derives one, an edit must bring one.
            var fi = new FindingList();
            var ids = CharaCloth.Parse("{\"parts\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 1, \"vertices\": 3, \"grabs\": [" +
                "{\"grab\": \"g1\", \"vertex\": 0, \"to\": [0, 0, 0]}, {\"grab\": \"g1\", \"vertex\": 1, \"to\": [0, 0, 0]}, {\"vertex\": 2, \"to\": [0, 0, 0]}, {\"grab\": \"G-1\", \"vertex\": 2, \"to\": [0, 0, 0]}]}]}", fi);
            var gids = ids.Parts[0].Grabs.Select(x => x.Id).ToList();
            t.Check(gids[0] == "g1" && gids.Distinct().Count() == 4 && gids.All(ClothGrab.IsId) && fi.CountOf(ClothFindings.Id) == 3, "ES9: a repeated, a missing and a bad grab id get derived ids (" + string.Join(",", gids) + "; " + fi + ")");
            t.Check(ids.IdProblem() == null && CharaCloth.Parse(ids.ToJson()).ToJson() == ids.ToJson(), "ES9: and keep them");
            var bad = Small();
            bad.Parts[0].Grabs.Add(new ClothGrab { Id = "g1" });
            bad.Parts[0].Grabs.Add(new ClothGrab { Id = "g1" });
            t.Check(bad.IdProblem() != null, "ES9: an id used twice is an edit's problem");
            bad.Parts[0].Grabs[1].Id = "Upper";
            t.Check(bad.IdProblem() != null, "ES9: so is an id off its form");
            t.Check(ClothGrab.IsId("g1") && ClothGrab.IsId("0123456789abcdef") && !ClothGrab.IsId("0123456789abcdefg") && !ClothGrab.IsId("") && !ClothGrab.IsId("a_b"), "ES9: [a-z0-9]{1,16}");

            // Seams.
            var d = new ClothDefinition(new ClothGarmentKey("clothes:top", "r", "a.b#1", 1, 10000));
            for (int i = 0; i < ClothLimits.MaxSeams; i++) d.Seams.Add(new ClothSeam { A = i, B = i + 1 });
            t.Equal(ClothLimits.MaxSeams, d.Seams.Count, "ES9: 4,096 seams");
            t.Check(ClothEdits.AddSeam(d, 0, 2, 1.5f, 0, out string sw) == -1 && sw.StartsWith(ClothFindings.Limit), "ES9: a 4,097th refused (" + sw + ")");
            d.Seams.Add(new ClothSeam { A = 1, B = 3 });
            var d4097 = ClothBlobs.ReadDefinition(ClothBlobs.WriteDefinition(d));
            t.Check(d4097.Seams.Count == 4097 && d4097.AppliedSeams().Count() == 4096, "ES9: a blob's 4,097 read, 4,096 applied");

            // Obstacles.
            var w = new SceneClothWorld();
            for (int i = 0; i < ClothLimits.MaxObstacles; i++) t.Check(ClothEdits.SetObstacle(w, Id(0x700 + i), true, null, out _) == null, "ES9: obstacle " + (i + 1));
            t.Check(ClothEdits.SetObstacle(w, Id(0x800), true, null, out _)?.StartsWith(ClothFindings.Limit) == true, "ES9: a 33rd refused");
            t.Check(ClothEdits.SetObstacle(w, Id(0x700), true, "mesh", out bool chs) == null && chs && w.Obstacles[0].Shape == "mesh", "ES9: an obstacle there takes its new shape");
            var wb = w.Clone();
            w.Obstacles.Add(new ClothObstacle { Node = Id(0x900) });
            t.Check(w.Problem(wb)?.StartsWith(ClothFindings.Limit) == true, "ES9: a block of 33: cloth.limit");
            var fw = new FindingList();
            var wr = SceneClothWorld.Parse(w.ToJson(), fw);
            t.Check(wr.AppliedObstacles().Count() == 32 && fw.CountOf(ClothFindings.Limit) == 1, "ES9: a file's 33 kept, 32 applied (" + fw + ")");
            var desc = new JArray();
            for (int i = ClothLimits.MaxObstacles; i >= 0; i--) desc.Add(new JObject { ["node"] = Id(0xa00 + i) });   // 33, the file's order descending
            var da = SceneClothWorld.Parse(new JObject { ["obstacles"] = desc }.ToString());
            var db = SceneClothWorld.Parse(da.ToJson());
            var dan = da.AppliedObstacles().Select(o => o.Node).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var dbn = db.AppliedObstacles().Select(o => o.Node).OrderBy(x => x, StringComparer.Ordinal).ToList();
            t.Check(dan.SequenceEqual(dbn) && dan.Count == ClothLimits.MaxObstacles && !dan.Contains(Id(0xa00 + ClothLimits.MaxObstacles)),
                "ES9: of a file's 33 obstacles out of order the writer's first 32 act, before and after a save (the largest id left out)");
            var dupW = new SceneClothWorld();
            dupW.Obstacles.Add(new ClothObstacle { Node = ItemA });
            dupW.Obstacles.Add(new ClothObstacle { Node = ItemA, Shape = "mesh" });
            t.Check(dupW.Problem()?.StartsWith(ClothFindings.Limit) == true && dupW.AppliedObstacles().Count() == 1, "ES9: a second entry of one node refused, the first acts");
            t.Check(ClothEdits.SetObstacle(w, Id(0x700), false, null, out bool off) == null && off && w.FindObstacle(Id(0x700)) == null, "ES9: an obstacle taken out");

            // Chains.
            var ch = new CharaCloth();
            for (int i = 0; i < ClothLimits.MaxChains; i++) t.Check(ClothEdits.UseChain(ch, "acc:" + Id(0x300 + i), "a.b#1", out _) != null, "ES9: chain part " + (i + 1));
            t.Check(ClothEdits.UseChain(ch, "acc:" + Id(0x400), "a.b#1", out string cw) == null && cw.StartsWith(ClothFindings.Limit), "ES9: a 65th chain part refused");
            t.Check(ClothEdits.UseChain(ch, "hair:9", "a.b#1", out string cp) == null && cp.Contains("no part"), "ES9: a chain on no part refused");

            // Bad parts: kept, inactive, reported.
            var fb = new FindingList();
            var bp = CharaCloth.Parse("{\"parts\": [{\"part\": \"clothes:cape\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 1, \"vertices\": 3}], \"chains\": [{\"part\": \"tail\", \"ref\": \"a.b#1\"}]}", fb);
            t.Check(bp.Parts.Count == 1 && bp.AppliedParts().Count() == 0 && bp.AppliedChains().Count() == 0 && fb.CountOf(ClothFindings.BadPart) == 2 && bp.ToJson().Contains("clothes:cape"),
                "ES9: a part key that names no part is kept, inactive, reported (" + fb + ")");
            t.Check(ClothPartKeys.Canonical("clothes:0") == "clothes:top" && ClothPartKeys.Canonical("hair:3") == "hair:option" && ClothPartKeys.Canonical("acc:" + Id(1)) == "acc:" + Id(1) &&
                    ClothPartKeys.Canonical("acc:XYZ") == null && ClothPartKeys.Canonical("clothes:8") == null && ClothPartKeys.Canonical("character") == null && ClothPartKeys.Same("clothes:4", "clothes:gloves"),
                "ES9: the part keys of the material commands");
            t.Check(ClothEdits.Use(new CharaCloth(), new ClothGarmentKey("character", "r", "a.b#1", 1, 3), null, null, out string uw) == null && uw.Contains("no part"), "ES9: cloth.use on no part refused");
        }

        // ---------------- (7.4) chains and wind ----------------
        // IS1 files without the new members keep their bytes; IS2 values, paint, neighbours and wind (and HNCG section 7) write, read and write again byte for byte, and the
        // fixture scene_r6_chains.hs2nscene is what this writer writes; IS3 bad members fail the read; IS5 the ref check (inactive entries kept, written back, revived);
        // IS6 a 7.1 entry (chainBend / chainReach / chainRadius) reads as the new chain's entry with its members kept and not applied; IS7 the paint edits, IS8 the
        // neighbours edits, IS9 the wind's values (set, limits, as they act).

        public const string FrontRef = "test.mod#78", OldHairRef = "test.mod#76", SideRef = "test.mod#79", RibbonRef = "test.mod#90";
        public static readonly string RibbonAcc = "acc:" + Id(0x42);
        public const string ChainsFixtureFile = "scene_r6_chains.hs2nscene";
        public const string ChainsFixtureTitle = "Chains fixture scene";

        /// <summary>The chains fixture's path under a save-format fixtures root.</summary>
        public static string ChainsFixturePath(string fixturesRoot) => Path.Combine(fixturesRoot ?? "", "fixtures", "cloth", ChainsFixtureFile);

        static JsonLeftovers Leftover(string name, string json)
        {
            var l = new JsonLeftovers();
            l.Add(name, JToken.Parse(json));
            return l;
        }

        /// <summary>The back hair's chain entry with every member: every chain value away from its default and 7.1's chainReach after them (an unknown member), paint on
        /// three roots (both arrays; shape alone of another length; angle alone beside an unknown member) and a fourth root all unpainted (not written), neighbours with a
        /// pair, a ring and an unknown member, and an unknown member of the entry.</summary>
        public static ClothChainEntry FullChain()
        {
            var c = new ClothChainEntry { Part = "hair:back", Ref = HairRef };
            ClothValues.SetMany(c.Values, JObject.Parse("{\"shape\": 1.5, \"angle\": 0.75, \"damping\": 2, \"inertia\": 0.5, \"gravity\": 2.5, \"sag\": 0.25, \"radius\": 1.25, " +
                "\"lateral\": 0.8, \"lateralBand\": 0.1, \"lateralReach\": 3, \"windResponse\": 20, \"maxSpeed\": 40, \"collideBody\": false, \"collideClothes\": false}"), c.Part, ClothValueScope.Chain, out _);
            var held = c.Values.Members.ToList();
            held.Add(new KeyValuePair<string, JToken>("chainReach", JToken.Parse("0.25")));
            c.Values.SetMembers(held);
            c.Paint["c_J_hair_BCa_01"] = new ClothPaintedChain { Shape = new[] { 100, 100, 150, 150 }, Angle = new[] { -1, -1, 30, 30 } };
            c.Paint["c_J_hair_BLa_01"] = new ClothPaintedChain { Shape = new[] { 400, 0, 100 } };
            c.Paint["c_J_hair_BRa_01"] = new ClothPaintedChain { Angle = new[] { 180, 0, -1, -1, 45 }, Unknown = Leftover("later", "{\"a\": 1}") };
            c.Paint["c_J_hair_BZa_01"] = new ClothPaintedChain { Shape = new[] { 100, 100 }, Angle = new[] { -1, -1 } };
            c.Neighbours = new ClothChainNeighbours { Unknown = Leftover("source", "\"edited\"") };
            c.Neighbours.Pairs.Add(new[] { "c_J_hair_BCa_01/c_J_hair_BCa_03", "c_J_hair_BLa_01/c_J_hair_BLa_03" });
            c.Neighbours.Rings.Add(new[] { "c_J_hair_BCa_01/c_J_hair_BCa_03", "c_J_hair_BLa_01/c_J_hair_BLa_03", "c_J_hair_BRa_01/c_J_hair_BRa_04#tip" });
            c.Unknown = Leftover("later", "[1]");
            return c;
        }

        /// <summary>The scene's wind with every member away from its default and an unknown member.</summary>
        public static SceneClothWind FullWind() => new SceneClothWind
        {
            Speed = 30f, Yaw = 180f, Pitch = -15f, Gust = 0.5f, GustPeriod = 2.5f, Turbulence = 0.6f, Scale = 12f, Seed = 4242, Map = true, Unknown = Leftover("later", "true"),
        };

        /// <summary>The chains fixture's first block: <see cref="FullChain"/>; an inactive back-hair entry of an older ref; a 7.1-shaped front-hair entry (chainBend and
        /// chainReach only); an accessory's entry with paint and no values.</summary>
        public static CharaCloth ChainsBlock()
        {
            var b = new CharaCloth();
            b.Chains.Add(FullChain());
            var old = new ClothChainEntry { Part = "hair:back", Ref = OldHairRef };
            ClothValues.SetMany(old.Values, JObject.Parse("{\"shape\": 2}"), old.Part, ClothValueScope.Chain, out _);
            b.Chains.Add(old);
            var front = new ClothChainEntry { Part = "hair:front", Ref = FrontRef };
            front.Values.SetMembers(new[] { new KeyValuePair<string, JToken>("chainBend", JToken.Parse("0.01")), new KeyValuePair<string, JToken>("chainReach", JToken.Parse("0.3")) });
            b.Chains.Add(front);
            var acc = new ClothChainEntry { Part = RibbonAcc, Ref = RibbonRef };
            acc.Paint["ribbon_01"] = new ClothPaintedChain { Shape = new[] { 100, 250, 300 } };
            b.Chains.Add(acc);
            return b;
        }

        /// <summary>The chains fixture's scene block: a jump distance, <see cref="FullWind"/> and an obstacle (the wind is written between them).</summary>
        public static SceneClothWorld ChainsWorld()
        {
            var w = new SceneClothWorld { JumpDistance = 1f, Wind = FullWind() };
            w.Obstacles.Add(new ClothObstacle { Node = ItemA });
            return w;
        }

        /// <summary>Three synthetic characters (no card data): the first with <see cref="ChainsBlock"/>, the second with one plain chain entry, the third with none; an item
        /// and <see cref="ChainsWorld"/>.</summary>
        public static SceneContainer ChainsFixtureScene()
        {
            var s = new SceneContainer { Title = ChainsFixtureTitle };
            s.Scene.Nodes.Add(new SceneNode(CharaA, new CharaNodeState { Cloth = ChainsBlock() }) { Order = 0 });
            s.PlaceCharacter(CharaA, InfraFixtures.SmallChara(1));
            var side = new CharaCloth();
            side.Chains.Add(new ClothChainEntry { Part = "hair:side", Ref = SideRef });
            s.Scene.Nodes.Add(new SceneNode(CharaB, new CharaNodeState { Cloth = side }) { Order = 1 });
            s.PlaceCharacter(CharaB, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(CharaC, new CharaNodeState()) { Order = 2 });
            s.PlaceCharacter(CharaC, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(ItemA, new ItemNodeState { Ref = "test.mod#1" }) { Order = 3 });
            s.Scene.Cloth = ChainsWorld();
            return s;
        }

        /// <summary>Writes the chains fixture once (refuses an existing file); returns its size.</summary>
        public static long WriteChainsFixture(string fixturesRoot)
        {
            string path = ChainsFixturePath(fixturesRoot);
            if (File.Exists(path)) throw new InvalidOperationException("the fixture is never regenerated: " + path + " exists");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var r = ChainsFixtureScene().Save(path, FixtureOptions());
            if (!r.Ok) throw new InvalidOperationException(r.Error.Message);
            return new FileInfo(path).Length;
        }

        static IEnumerable<(string what, string path)> ClothFixtures(string root)
        {
            yield return ("7.1's fixture", FixturePath(root));
            yield return ("7.2's fixture", DocTests_Drape72.FixturePath(root));
            yield return ("7.3's fixture", DocTests_Tear73.FixturePath(root));
        }

        // ---------------- IS1: files without the new members ----------------

        static void IS1(TestRunner t)
        {
            int files = 0;
            foreach (var (what, path) in ClothFixtures(t.FixturesDir))
            {
                if (!File.Exists(path)) { t.Check(false, "IS1: " + what + " present at " + path); continue; }
                var file = File.ReadAllBytes(path);
                var l = SceneContainer.Load(file, LOpts());
                t.Check(l.Ok && !l.NewerFormat && l.Findings.Count == 0, "IS1: " + what + " loads with no finding (" + l + ")");
                if (!l.Ok) continue;
                files++;
                var again = l.Value.ToBytes(FixtureOptions());
                t.Check(Same(file, again), "IS1: " + what + " is written again byte for byte as a whole file\n    " + DocIo.FirstDiff(file, again));
                var sj = Scene(again);
                t.Check(!sj.Contains("\"wind\"") && !sj.Contains("\"paint\"") && !sj.Contains("\"neighbours\""), "IS1: " + what + ": no new member written");
                foreach (var n in l.Value.Scene.Nodes)
                    if (n.State is CharaNodeState c)
                        foreach (var e in c.Cloth.Chains) t.Check(e.Paint.Count == 0 && e.Neighbours == null, "IS1: " + what + ": the chain entry of " + e.Part + " holds no paint and no neighbours");
                t.Check(l.Value.Scene.Cloth == null || (l.Value.Scene.Cloth.Wind.IsEmpty && l.Value.Scene.Cloth.Wind.ValuesAreDefault), "IS1: " + what + ": the scene's wind at its defaults");
            }
            t.Info("IS1: present: " + files + " committed cloth fixtures written again whole; ES1 the files without a block; the corpus of real files runs on both save layers");
            t.Check(files == 3, "IS1: the three cloth fixtures compared (" + files + ")");

            // Positive control: the wind, a paint and neighbours each change the bytes; back at their defaults, the bytes before.
            var s = FixtureScene();
            var b0 = s.ToBytes(FixtureOptions());
            s.Scene.Cloth.Wind.Speed = 30f;
            var bw = s.ToBytes(FixtureOptions());
            t.Check(!Same(b0, bw) && Scene(bw).Contains("\"wind\""), "IS1: control: a file with a wind differs");
            s.Scene.Cloth.Wind.Speed = 0f;
            t.Check(Same(b0, s.ToBytes(FixtureOptions())), "IS1: the wind back off: the bytes before");
            var chain = CharaOf(s, CharaA).Cloth.Chains[0];
            chain.Paint["root"] = new ClothPaintedChain { Shape = new[] { 100, 120 } };
            t.Check(!Same(b0, s.ToBytes(FixtureOptions())), "IS1: control: a chain with paint differs");
            chain.Paint["root"].Shape[1] = 100;
            t.Check(Same(b0, s.ToBytes(FixtureOptions())), "IS1: a chain whose arrays are all unpainted is not written: the bytes before");
            chain.Paint.Clear();
            chain.Neighbours = new ClothChainNeighbours { None = true };
            t.Check(!Same(b0, s.ToBytes(FixtureOptions())), "IS1: control: a chain with neighbours differs");
            chain.Neighbours = null;
            t.Check(Same(b0, s.ToBytes(FixtureOptions())), "IS1: neighbours back to the rule's: the bytes before");
            var w0 = new SceneClothWorld();
            t.Check(w0.IsEmpty && w0.Wind != null && w0.Wind.IsEmpty && SceneClothWorld.Parse("{}").Wind.IsEmpty && SceneClothWorld.Parse("{\"wind\": {}}").IsEmpty,
                "IS1: an absent or empty wind leaves the scene block empty");
            var sc = InfraFixtures.SmallScene(1, 0);
            var f0 = sc.ToBytes(Opts());
            sc.Scene.Cloth = new SceneClothWorld { Wind = new SceneClothWind { Speed = 30f } };
            var fw = sc.ToBytes(Opts());
            t.Check(FormatOf(f0) == 1 && FormatOf(fw) == 6, "IS1: a scene whose cloth block holds only a wind is revision 6 (" + FormatOf(f0) + " -> " + FormatOf(fw) + ")");
        }

        // ---------------- IS2: round trip of values, paint, neighbours, wind ----------------

        static void IS2(TestRunner t)
        {
            // A chain entry with every member.
            var block = new CharaCloth();
            block.Chains.Add(FullChain());
            var f = new FindingList();
            var b1 = block.ToBytes();
            var back = CharaCloth.Parse(block.ToJson(), f);
            t.Check(f.Count == 0, "IS2: a block with every chain member reads with no finding (" + f + ")");
            t.Check(b1.SequenceEqual(back.ToBytes()), "IS2: write -> read -> write byte-stable\n    " + DocIo.FirstDiff(b1, back.ToBytes()));
            t.Check(JToken.DeepEquals(block.ToJObject(), back.ToJObject()), "IS2: JSON-equal");
            t.Check(back.Clone().ToBytes().SequenceEqual(b1), "IS2: Clone gives the same bytes");
            var j = (JObject)block.ToJObject()["chains"][0];
            t.Equal("part,ref,values,paint,neighbours,later", Names(j), "IS2: a chain entry's members in order, the unknown one last");
            t.Equal("shape,angle,damping,inertia,gravity,sag,radius,lateral,lateralBand,lateralReach,windResponse,maxSpeed,collideBody,collideClothes,chainReach", Names(j["values"]),
                "IS2: values in the table's order, 7.1's chainReach after them");
            t.Equal("c_J_hair_BCa_01,c_J_hair_BLa_01,c_J_hair_BRa_01", Names(j["paint"]), "IS2: paint by root name (ordinal); the all-unpainted root left out");
            t.Equal("shape,angle", Names(j["paint"]["c_J_hair_BCa_01"]), "IS2: a root's arrays: shape, angle");
            t.Equal("angle,later", Names(j["paint"]["c_J_hair_BRa_01"]), "IS2: a root's unknown member kept after its array");
            t.Equal("[400,0,100]", j["paint"]["c_J_hair_BLa_01"]["shape"].ToString(Newtonsoft.Json.Formatting.None), "IS2: an array as held (the runtime decides its length's use)");
            t.Equal("pairs,rings,none,source", Names(j["neighbours"]), "IS2: neighbours written whole, the unknown member last");
            var rb = back.Chains[0];
            t.Check(rb.Paint.Count == 3 && rb.PaintOf("c_J_hair_BZa_01") == null && rb.PaintOf("c_J_hair_BCa_01").Angle.SequenceEqual(new[] { -1, -1, 30, 30 }) &&
                    rb.PaintOf("c_J_hair_BRa_01").Shape == null && rb.PaintOf("c_J_hair_BRa_01").Unknown?.Get("later") != null, "IS2: the paint read back");
            t.Check(rb.Neighbours.Pairs.Count == 1 && rb.Neighbours.Rings.Count == 1 && rb.Neighbours.Rings[0].Length == 3 && !rb.Neighbours.None && rb.Neighbours.Unknown?.Get("source") != null &&
                    rb.Neighbours.HasPair("c_J_hair_BLa_01/c_J_hair_BLa_03", "c_J_hair_BCa_01/c_J_hair_BCa_03"), "IS2: the neighbours read back");
            var cv = ClothValues.Chain(rb.Values, f, "chains[0].values");
            t.Check(cv.Shape == 1.5f && cv.Angle == 0.75f && cv.Damping == 2f && cv.Inertia == 0.5f && cv.Gravity == 2.5f && cv.Sag == 0.25f && cv.Radius == 1.25f && cv.Lateral == 0.8f &&
                    cv.LateralBand == 0.1f && cv.LateralReach == 3f && cv.WindResponse == 20f && cv.MaxSpeed == 40f && !cv.CollideBody && !cv.CollideClothes && f.Count == 0,
                "IS2: every value acts as written, no finding (" + f + ")");
            var cl = back.Clone();
            cl.Chains[0].Paint.Clear();
            cl.Chains[0].Neighbours = null;
            t.Check(back.ToBytes().SequenceEqual(b1), "IS2: a Clone shares nothing");

            // The exact canonical text of a small chain entry and of a scene block with a wind.
            var small = new CharaCloth();
            var e = new ClothChainEntry { Part = "hair:back", Ref = HairRef };
            ClothValues.Set(e.Values, "shape", 1.5, e.Part, ClothValueScope.Chain, out _);
            e.Paint["r1"] = new ClothPaintedChain { Shape = new[] { 100, 150 } };
            e.Neighbours = new ClothChainNeighbours();
            e.Neighbours.Pairs.Add(new[] { "a/b", "c/d" });
            small.Chains.Add(e);
            const string smallText =
                "{\n  \"chains\": [\n    {\n      \"part\": \"hair:back\",\n      \"ref\": \"test.mod#77\",\n      \"values\": {\n        \"shape\": 1.5\n      },\n" +
                "      \"paint\": {\n        \"r1\": {\n          \"shape\": [100, 150]\n        }\n      },\n" +
                "      \"neighbours\": {\n        \"pairs\": [\n          [\n            \"a/b\",\n            \"c/d\"\n          ]\n        ],\n        \"rings\": [],\n        \"none\": false\n      }\n    }\n  ]\n}";
            t.Equal(smallText, small.ToJson(), "IS2: the exact canonical text of a chain entry");
            var sw = new SceneClothWorld { JumpDistance = 1f };
            sw.Wind.Speed = 30f;
            sw.Wind.Yaw = 180f;
            sw.Obstacles.Add(new ClothObstacle { Node = ItemA });
            string worldText = "{\n  \"jumpDistance\": 1.0,\n  \"wind\": {\n    \"speed\": 30.0,\n    \"yaw\": 180.0\n  },\n  \"obstacles\": [\n    {\n      \"node\": \"" + ItemA +
                "\",\n      \"shape\": \"box\"\n    }\n  ]\n}";
            t.Equal(worldText, sw.ToJson(), "IS2: the exact canonical text of a scene block with a wind (after jumpDistance, before obstacles)");

            // The wind: every member, its order, read back.
            var fw = new FindingList();
            var w = ChainsWorld();
            var wb = SceneClothWorld.Parse(w.ToJson(), fw);
            t.Check(w.ToBytes().SequenceEqual(wb.ToBytes()) && fw.Count == 0, "IS2: the scene block with a wind: byte-stable with no finding (" + fw + ")");
            t.Equal("speed,yaw,pitch,gust,gustPeriod,turbulence,scale,seed,map,later", Names(w.ToJObject()["wind"]), "IS2: the wind's members in order, the unknown one last");
            t.Equal("jumpDistance,wind,obstacles", Names(w.ToJObject()), "IS2: the scene block: ..., resettleAuto, wind, obstacles");
            t.Check(wb.Wind.Speed == 30f && wb.Wind.Yaw == 180f && wb.Wind.Pitch == -15f && wb.Wind.Gust == 0.5f && wb.Wind.GustPeriod == 2.5f && wb.Wind.Turbulence == 0.6f &&
                    wb.Wind.Scale == 12f && wb.Wind.Seed == 4242 && wb.Wind.Map && wb.Wind.Unknown?.Get("later") != null, "IS2: the wind read back");
            var wc = wb.Clone();
            wc.Wind.Speed = 1f;
            t.Check(wb.Wind.Speed == 30f, "IS2: the scene block's Clone shares no wind");

            // HNCG section 7: a part-level definition of the neighbours.
            var nb = FullChain().Neighbours;
            var def = ClothDefinition.PartLevel(140, HairRef, nb);
            var db = ClothBlobs.WriteDefinition(def);
            var dr = ClothBlobs.ReadDefinition(db);
            t.Check(InfraFixtures.U16(db, 6) == 1 && dr.Key.IsPartLevel && dr.Key.Renderer == "" && dr.Key.Vertices == 0 && dr.Key.Ref == HairRef && dr.Key.Category == 140,
                "IS2: a part-level definition: one section, key {category, ref, renderer \"\", vertices 0}");
            int p0 = 12 + (int)InfraFixtures.U32(db, 8);
            t.Equal(ClothDefinition.IdChainNeighbours, (ushort)InfraFixtures.U16(db, p0), "IS2: its section is 7");
            t.Check(dr.Neighbours != null && dr.Neighbours.SameAs(nb) && dr.Neighbours.Unknown?.Get("source") != null && !dr.IsDefault, "IS2: section 7 read back, its unknown member kept");
            t.Check(ClothBlobs.WriteDefinition(dr).SequenceEqual(db) && ClothBlobs.WriteDefinition(dr.Clone()).SequenceEqual(db), "IS2: and written again to the byte (also from a Clone)");
            t.Equal(Encoding.UTF8.GetString(nb.ToBytes()), Encoding.UTF8.GetString(db, p0 + 6, (int)InfraFixtures.U32(db, p0 + 2)), "IS2: section 7 is the neighbours' canonical JSON");
            t.Check(ClothDefinition.PartLevel(140, HairRef, null).IsDefault && InfraFixtures.U16(ClothBlobs.WriteDefinition(ClothDefinition.PartLevel(140, HairRef, null)), 6) == 0,
                "IS2: a part-level definition without neighbours is at its defaults (no section)");
            var key = ClothDefKey.PartLevelKey("hair:back", HairRef, 140);
            t.Check(dr.KeyMatches(key) && key.Renderer == "" && key.Vertices == 0 && !dr.KeyMatches(new ClothGarmentKey("hair:back", "", OldHairRef, 140, 0)), "IS2: the garment key that finds it");
            var withAll = Definition();
            withAll.Neighbours = nb;
            withAll.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 1 } });
            var wa = ClothBlobs.ReadDefinition(ClothBlobs.WriteDefinition(withAll));
            var ids = new List<int>();
            var wab = ClothBlobs.WriteDefinition(wa);
            int p = 12 + (int)InfraFixtures.U32(wab, 8);
            for (int i = 0; i < InfraFixtures.U16(wab, 6); i++) { ids.Add(InfraFixtures.U16(wab, p)); p += 6 + (int)InfraFixtures.U32(wab, p + 2); }
            t.Equal("1,2,3,4,7,9", string.Join(",", ids), "IS2: sections by ascending id with 7 among them, 9 kept unknown");
            t.Check(ClothBlobs.WriteDefinition(Definition()).SequenceEqual(ClothBlobs.WriteDefinition(ClothBlobs.ReadDefinition(ClothBlobs.WriteDefinition(Definition())))) &&
                    ClothBlobs.ReadDefinition(ClothBlobs.WriteDefinition(Definition())).Neighbours == null, "IS2: a definition without neighbours: no section 7, its bytes as before");
            int refused = 0;
            void Corrupt7(string json, string what)
            {
                var d7 = ClothDefinition.PartLevel(140, HairRef, new ClothChainNeighbours());
                var bytes = ClothBlobs.WriteDefinition(d7);
                int q = 12 + (int)InfraFixtures.U32(bytes, 8);
                var head = bytes.Take(q + 2).ToList();
                var payload = Encoding.UTF8.GetBytes(json);
                head.AddRange(BitConverter.GetBytes((uint)payload.Length));
                head.AddRange(payload);
                var e7 = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDefinition(head.ToArray()), "IS2: section 7 holding " + what + " does not read");
                if (e7 != null) { refused++; t.Check(e7.Code == ClothFindings.BlobCorrupt, "IS2: " + what + ": cloth.blobCorrupt"); }
            }
            Corrupt7("[1]", "an array");
            Corrupt7("{\"pairs\": [[\"a/b\"]]}", "a pair of one strand");
            Corrupt7("{\"none\": 1}", "none that is a number");
            Corrupt7("{\"pairs\": [", "text that is no JSON");
            t.Check(refused == 4, "IS2: every corrupt section 7 refused (" + refused + ")");
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDefinition(ClothDefinition.PartLevel(140, HairRef, new ClothChainNeighbours { Pairs = { new[] { "a/b", "a/b" } } })),
                "IS2: a definition with a pair of one strand is not written");

            // The fixture: what this writer writes for ChainsFixtureScene(), save -> load -> save byte-identical.
            string path = ChainsFixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "IS2: fixture " + path + " present"); return; }
            var fixture = File.ReadAllBytes(path);
            var now = ChainsFixtureScene().ToBytes(FixtureOptions());
            t.Check(Same(fixture, now), "IS2: the fixture is what this writer writes for it, as a whole file\n    " + DocIo.FirstDiff(fixture, now));
            t.Check(FormatOf(fixture) == 6 && (int)Entry(fixture, "manifest.json")["minReaderVersion"] == 1, "IS2: the fixture is revision 6, minReaderVersion 1");
            var l = SceneContainer.Load(fixture, LOpts());
            t.Check(l.Ok && !l.NewerFormat && l.Findings.Count == 0, "IS2: the fixture loads with no finding (" + l + ")");
            if (!l.Ok) return;
            var again = l.Value.ToBytes(FixtureOptions());
            t.Check(Same(fixture, again), "IS2: save -> load -> save byte-identical\n    " + DocIo.FirstDiff(fixture, again));
            t.Equal(ChainsBlock().ToJson(), CharaOf(l.Value, CharaA).Cloth.ToJson(), "IS2: the fixture's chains read back");
            t.Equal(ChainsWorld().ToJson(), l.Value.Scene.Cloth?.ToJson(), "IS2: the fixture's scene block read back");
            var sj = Entry(fixture, "scene.json");
            t.Equal("anime,hands,face,look,fk,ik,correction,state,voice,cloth", Names(sj["nodes"][0]["chara"]), "IS2: the fixture's first character holds the block");
            t.Equal("nodes,scene,cloth", Names(sj), "IS2: and the top level the scene block");
            t.Info("IS2: present: the fixture holds " + CharaOf(l.Value, CharaA).Cloth.Chains.Count + " + 1 chain entries, " + CharaOf(l.Value, CharaA).Cloth.Chains.Sum(c => c.Paint.Count) +
                " painted roots, a wind of " + l.Value.Scene.Cloth.Wind.Speed + " units/s; " + fixture.Length + " bytes");

            // An S = 5 reader (as 1.4 holds them): the blocks as unknown members, written back in place.
            var l5 = SceneContainer.Load(fixture, LOpts(Registry5()));
            t.Check(l5.Ok && l5.NewerFormat && l5.Findings.Count == 1 && l5.Findings[0].Code == "manifest.newerFormat", "IS2: an S = 5 registry reads it with the single finding (" + l5 + ")");
        }

        // ---------------- IS3: bad members fail the read ----------------

        static void IS3(TestRunner t)
        {
            const string E = "\"part\": \"hair:back\", \"ref\": \"a.b#1\"";
            int caught = 0, read = 0;
            void Bad(string members, string what)
            {
                try { CharaCloth.Parse("{\"chains\": [{" + E + ", " + members + "}]}"); t.Check(false, "IS3: " + what + " fails the read"); }
                catch (SaveFormatException) { caught++; }
            }
            void Good(string members, string what)
            {
                var f = new FindingList();
                try { CharaCloth.Parse("{\"chains\": [{" + E + ", " + members + "}]}", f); read++; t.Check(f.Count == 0, "IS3: control: " + what + " reads (" + f + ")"); }
                catch (SaveFormatException x) { t.Check(false, "IS3: control: " + what + " reads (" + x.Message + ")"); }
            }
            Good("\"paint\": {\"r\": {\"shape\": [0, 400, 100], \"angle\": [-1, 0, 180]}}", "paint at the ends of its ranges");
            Bad("\"paint\": {\"r\": {\"shape\": [401]}}", "a shape of 401");
            Bad("\"paint\": {\"r\": {\"shape\": [-1]}}", "a shape of -1");
            Bad("\"paint\": {\"r\": {\"angle\": [181]}}", "an angle of 181");
            Bad("\"paint\": {\"r\": {\"angle\": [-2]}}", "an angle of -2");
            Bad("\"paint\": {\"r\": {\"shape\": [1.5]}}", "a shape that is a fraction");
            Bad("\"paint\": {\"r\": {\"shape\": [\"x\"]}}", "a shape that is text");
            Bad("\"paint\": {\"r\": {\"shape\": 100}}", "a shape that is no array");
            Bad("\"paint\": {\"r\": {\"angle\": null}}", "a null angle");
            Bad("\"paint\": {\"r\": [100]}", "a root that is no object");
            Bad("\"paint\": [1]", "paint that is an array");
            Bad("\"paint\": null", "a null paint");
            Good("\"neighbours\": {\"pairs\": [[\"a/b\", \"c/d\"]], \"rings\": [[\"a/b\", \"c/d\", \"e/f#tip\"]], \"none\": true}", "neighbours of a pair and a ring");
            Bad("\"neighbours\": {\"pairs\": [[\"a/b\"]]}", "a neighbours pair of one strand");
            Bad("\"neighbours\": {\"pairs\": [[\"a/b\", \"a/b\"]]}", "a neighbours pair naming one strand twice");
            Bad("\"neighbours\": {\"pairs\": [[\"a/b\", \"c/d\", \"e/f\"]]}", "a pair of three strands");
            Bad("\"neighbours\": {\"pairs\": [[\"a/b\", \"\"]]}", "an empty strand");
            Bad("\"neighbours\": {\"pairs\": [[\"a/b\", 1]]}", "a strand that is a number");
            Bad("\"neighbours\": {\"rings\": [[\"a/b\"]]}", "a ring of one strand");
            Bad("\"neighbours\": {\"rings\": [[\"a/b\", \"c/d\", \"a/b\"]]}", "a ring naming a strand twice");
            Bad("\"neighbours\": {\"pairs\": {}}", "pairs that are an object");
            Bad("\"neighbours\": {\"none\": \"yes\"}", "none that is text");
            Bad("\"neighbours\": null", "null neighbours");
            Bad("\"neighbours\": []", "neighbours that are an array");
            int wcaught = 0;
            foreach (var json in new[] { "{\"wind\": {\"speed\": \"x\"}}", "{\"wind\": {\"speed\": null}}", "{\"wind\": {\"seed\": 1.5}}", "{\"wind\": {\"map\": 1}}", "{\"wind\": {\"yaw\": true}}",
                         "{\"wind\": null}", "{\"wind\": []}", "{\"wind\": 3}" })
            {
                try { SceneClothWorld.Parse(json); t.Check(false, "IS3: " + json + " fails the read"); }
                catch (SaveFormatException) { wcaught++; }
            }
            var fw = new FindingList();
            var far = SceneClothWorld.Parse("{\"wind\": {\"speed\": 500, \"pitch\": -120, \"seed\": 70000, \"gust\": 2}}", fw);
            t.Check(fw.Count == 0 && far.Wind.Speed == 500f && far.ToJson().Contains("500"), "IS3: control: a wind outside its limits reads, is kept and written back (" + fw + ")");
            t.Info("IS3: present: " + caught + " bad chain members and " + wcaught + " bad winds fail the read; " + read + " good ones read");
            t.Check(caught == 22 && wcaught == 8 && read == 2, "IS3: every bad member fails the read (" + caught + ", " + wcaught + ", " + read + ")");
        }

        // ---------------- IS5: the ref check ----------------

        static void IS5(TestRunner t)
        {
            var b = ChainsBlock();
            string text = b.ToJson();
            var wornNow = new Dictionary<string, string>(StringComparer.Ordinal) { ["hair:back"] = HairRef, ["hair:front"] = FrontRef, [RibbonAcc] = RibbonRef };
            var active = b.ActiveChains(wornNow);
            var inactive = b.InactiveChains(wornNow);
            t.Info("IS5: present: " + b.Chains.Count + " chain entries, two of the back hair (" + HairRef + " worn, " + OldHairRef + " not)");
            t.Check(active.Count == 3 && inactive.Count == 1 && inactive[0].Ref == OldHairRef && active.Single(c => c.Part == "hair:back").Ref == HairRef,
                "IS5: the entry of the older ref is inactive, the worn ones act");
            t.Check(b.FindChain("hair:back", HairRef).Ref == HairRef && b.FindChain("hair:0", OldHairRef).Ref == OldHairRef && b.FindChain("hair:back", "test.mod#5") == null &&
                    b.ChainsOf("hair:0").Count == 2, "IS5: FindChain by part (either spelling) and ref; both entries of the part kept side by side");
            t.Check(b.FindChain("hair:back").Ref == HairRef, "IS5: FindChain(part) gives the first of the part in the writer's order");
            var s = InfraFixtures.SmallScene(1, 0);
            ((CharaNodeState)s.Scene.Nodes[0].State).Cloth = b;
            var f1 = s.ToBytes(Opts());
            var l = SceneContainer.Load(f1, LOpts());
            t.Check(l.Ok && l.Findings.Count == 0 && ((CharaNodeState)l.Value.Scene.Nodes[0].State).Cloth.ToJson() == text && Same(f1, l.Value.ToBytes(Opts())),
                "IS5: the inactive entry is written back unchanged, with no finding (two refs of one part are no repeat)");
            var swapped = new Dictionary<string, string>(wornNow) { ["hair:back"] = OldHairRef };
            t.Check(b.ActiveChains(swapped).Single(c => c.Part == "hair:back").Ref == OldHairRef && b.InactiveChains(swapped).Single().Ref == HairRef,
                "IS5: when the older part is worn again its entry revives, the other waits");
            t.Check(b.ActiveChains(null).Count == 0 && b.InactiveChains(null).Count == 4 && b.ActiveChains(new Dictionary<string, string>()).Count == 0, "IS5: nothing worn: every entry inactive");

            // hair.use on a part worn with another ref adds its own entry; on: false drops every entry of the part.
            var u = new CharaCloth();
            var e1 = ClothEdits.UseChain(u, "hair:back", OldHairRef, out string why1);
            ClothEdits.SetChainValues(e1, JObject.Parse("{\"shape\": 2}"), out _);
            var e2 = ClothEdits.UseChain(u, "hair:0", HairRef, out string why2);
            t.Check(e1 != null && e2 != null && why1 == null && why2 == null && e1 != e2 && u.Chains.Count == 2 && e1.Ref == OldHairRef && e1.Values.Has("shape") && e2.Values.IsEmpty,
                "IS5: hair.use on the swapped part adds its entry; the older one stays with its values");
            t.Check(ClothEdits.UseChain(u, "hair:back", HairRef, out _) == e2 && u.Chains.Count == 2, "IS5: hair.use again finds the entry of that ref");
            t.Check(u.Problem() == null, "IS5: two refs of one part are no limit problem");
            var twice = u.Clone();
            twice.Chains.Add(new ClothChainEntry { Part = "hair:0", Ref = HairRef });
            t.Check(twice.Problem(u)?.StartsWith(ClothFindings.Limit) == true, "IS5: a second entry of one part and ref is refused (" + twice.Problem(u) + ")");
            var fr = new FindingList();
            var tr = CharaCloth.Parse(twice.ToJson(), fr);
            t.Check(tr.AppliedChains().Count() == 2 && fr.CountOf(ClothFindings.Limit) == 1, "IS5: from a file: kept, the first of the part and ref acts (" + fr + ")");
            t.Equal(2, ClothEdits.UnuseChain(u, "hair:back"), "IS5: hair.use {on: false} drops every entry of the part, the inactive one too");
            t.Check(u.Chains.Count == 0 && u.IsEmpty, "IS5: the block is empty again");
            t.Check(ClothEdits.UseChain(u, "hair:back", "not a ref", out string w3) == null && w3 != null, "IS5: hair.use without a ref is refused");
            t.Equal(ChainFindings.Missing, "hair.missing", "IS5: the runtime's code hair.missing");
        }

        // ---------------- IS6: a 7.1 entry ----------------

        static void IS6(TestRunner t)
        {
            string path = FixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "IS6: fixture " + path + " present"); return; }
            var file = File.ReadAllBytes(path);
            var l = SceneContainer.Load(file, LOpts());
            t.Check(l.Ok && l.Findings.Count == 0, "IS6: 7.1's fixture loads with no finding (" + l + ")");
            if (!l.Ok) return;
            var c = CharaOf(l.Value, CharaA).Cloth.Chains.Single();
            t.Info("IS6: present: 7.1's chain entry " + c.Part + " with " + c.Values.ToJObject().ToString(Newtonsoft.Json.Formatting.None));
            t.Check(c.Values.Has("chainReach") && Tok(c.Values.Get("chainReach")) == "0.25" && c.Paint.Count == 0 && c.Neighbours == null, "IS6: its chainReach is held as read");
            var f = new FindingList();
            var cv = ClothValues.Chain(c.Values, f, "chains[0].values");
            var d = ClothValues.Chain(null);
            t.Check(f.Count == 0 && cv.Shape == d.Shape && cv.Angle == d.Angle && cv.Damping == d.Damping && cv.Radius == d.Radius && cv.Lateral == d.Lateral && cv.WindResponse == d.WindResponse,
                "IS6: it acts as the new chain at its defaults, with no finding (" + f + ")");
            t.Check(ClothValues.Row("chainReach") == null && ClothValues.Row("chainBend") == null && ClothValues.Row("chainRadius") == null, "IS6: 7.1's three are no values");
            t.Equal("no value chainReach", ClothEdits.SetChainValues(c, JObject.Parse("{\"chainReach\": 0.4}"), out bool ch0), "IS6: hair.set refuses chainReach");
            t.Check(!ch0 && Tok(c.Values.Get("chainReach")) == "0.25", "IS6: and changes nothing");
            t.Check(ClothEdits.SetChainValues(c, JObject.Parse("{\"shape\": 1.5, \"damping\": 3}"), out bool ch1) == null && ch1, "IS6: hair.set of new values on it");
            t.Equal("shape,damping,chainReach", string.Join(",", c.Values.Members.Select(m => m.Key)), "IS6: the new values in the table's order, chainReach kept after them");
            ClothEdits.ResetChainValues(c, out bool ch2);
            t.Check(ch2 && string.Join(",", c.Values.Members.Select(m => m.Key)) == "chainReach", "IS6: «Reset values» takes the new values out and keeps chainReach");
            ClothEdits.ResetChainValues(c, out bool ch3);
            t.Check(!ch3, "IS6: a second reset changes nothing");
            t.Check(Same(file, l.Value.ToBytes(FixtureOptions())), "IS6: written back, the file is 7.1's byte for byte");
            var front = ChainsBlock().Chains.Single(x => x.Part == "hair:front");
            t.Equal("chainBend,chainReach", string.Join(",", CharaCloth.Parse(new CharaCloth { Chains = { front } }.ToJson()).Chains[0].Values.Members.Select(m => m.Key)),
                "IS6: chainBend and chainReach of another entry kept in their order");
            var dmp = new ClothValueSet();
            t.Check(ClothValues.Set(dmp, "damping", 3, "hair:back", ClothValueScope.Chain, out _) == null && ClothValues.Set(dmp, "damping", 5, "hair:back", ClothValueScope.Chain, out _).StartsWith(ClothFindings.Limit) &&
                    ClothValues.Set(new ClothValueSet(), "damping", 5, "clothes:top", ClothValueScope.Part, out _) == null, "IS6: a chain's damping (0-4) and a part's (0-20) are two values of one name");
            t.Check(ClothValues.Row("damping").Scope == ClothValueScope.Part && ClothValues.Row("seed").Scope == ClothValueScope.Look && ClothValues.Row("damping", ClothValueScope.Chain).Max == 4f &&
                    ClothValues.Row("seed", ClothValueScope.Wind).Max == 65535f && Tok(ClothValues.DefaultIn(ClothValueScope.Chain, "damping")) == "1.0" && Tok(ClothValues.DefaultOf("damping")) == "2.0",
                "IS6: by name alone the first row (the part's damping, the look's seed); by scope each its own");
            t.Check(ClothValues.Check("damping", 10) == null && ClothValues.Check("damping", ClothValueScope.Chain, 10).StartsWith(ClothFindings.Limit), "IS6: Check by name and by scope");
        }

        // ---------------- IS7: paint edits ----------------

        static void IS7(TestRunner t)
        {
            var c = new ClothChainEntry { Part = "hair:back", Ref = HairRef };
            const string R = "c_J_hair_BCa_01", S = ClothPaintedChain.ShapeName, A = ClothPaintedChain.AngleName;
            KeyValuePair<int, int> P(int i, int v) => new KeyValuePair<int, int>(i, v);
            t.Check(ClothEdits.SetPaint(c, R, 4, S, new[] { P(2, 150), P(3, 200) }, out int n1, out bool ch1) == null && n1 == 2 && ch1, "IS7: two particles painted");
            t.Equal("[100,100,150,200]", JArray.FromObject(c.PaintOf(R).Shape).ToString(Newtonsoft.Json.Formatting.None), "IS7: the others unpainted (100)");
            t.Check(c.PaintOf(R).Angle == null, "IS7: no angle array until one is painted");
            t.Check(ClothEdits.SetPaint(c, R, 4, S, new[] { P(2, 150) }, out int n2, out bool ch2) == null && n2 == 0 && !ch2, "IS7: the same value again changes nothing");
            t.Check(ClothEdits.SetPaint(c, R, 4, A, new[] { P(0, 30) }, out int n3, out bool ch3) == null && n3 == 1 && ch3 && c.PaintOf(R).Angle.SequenceEqual(new[] { 30, -1, -1, -1 }),
                "IS7: an angle painted beside (-1 unpainted)");
            var before = c.PaintOf(R).Clone();
            string bt = new CharaCloth { Chains = { c } }.ToJson();
            t.Check(ClothEdits.SetPaint(c, R, 4, S, new[] { P(0, 120), P(1, 401) }, out _, out bool ch4).StartsWith(ClothFindings.Limit) && !ch4 &&
                    new CharaCloth { Chains = { c } }.ToJson() == bt, "IS7: a shape of 401 refused with cloth.limit, nothing changed (all or nothing)");
            t.Check(ClothEdits.SetPaint(c, R, 4, A, new[] { P(0, 181) }, out _, out _).StartsWith(ClothFindings.Limit), "IS7: an angle of 181 refused");
            t.Check(ClothEdits.SetPaint(c, R, 4, S, new[] { P(4, 120) }, out _, out _) != null && ClothEdits.SetPaint(c, R, 4, S, new[] { P(-1, 120) }, out _, out _) != null,
                "IS7: a particle outside the chain refused");
            t.Check(ClothEdits.SetPaint(c, R, 4, "stiffness", new[] { P(0, 120) }, out _, out _) != null && ClothEdits.SetPaint(c, "", 4, S, new[] { P(0, 120) }, out _, out _) != null &&
                    ClothEdits.SetPaint(c, R, 0, S, new[] { P(0, 120) }, out _, out _) != null, "IS7: an unknown channel, no root, no particle refused");
            t.Check(c.PaintOf(R).Shape.SequenceEqual(before.Shape) && c.PaintOf(R).Angle.SequenceEqual(before.Angle), "IS7: after the refusals, the paint as before");
            t.Check(ClothEdits.SetPaint(c, R, 4, S, new[] { P(2, 100), P(3, 100) }, out int n5, out bool ch5) == null && n5 == 2 && ch5 && c.PaintOf(R).Shape == null && c.PaintOf(R).Angle != null,
                "IS7: erasing every painted shape drops the shape array, the angle stays");
            t.Check(ClothEdits.SetPaint(c, R, 4, A, new[] { P(0, -1) }, out _, out bool ch6) == null && ch6 && c.PaintOf(R) == null && c.Paint.Count == 0, "IS7: erasing the last drops the root");
            c.Paint["old"] = new ClothPaintedChain { Shape = new[] { 150, 150 } };
            t.Check(ClothEdits.SetPaint(c, "old", 3, S, new[] { P(2, 300) }, out int n7, out _) == null && n7 == 1 && c.PaintOf("old").Shape.SequenceEqual(new[] { 100, 100, 300 }),
                "IS7: an array of another count (2 for a chain of 3) is replaced by a fresh one");
            c.Paint["keep"] = new ClothPaintedChain { Angle = new[] { 10 }, Unknown = Leftover("later", "1") };
            t.Equal(2, ClothEdits.ClearPaint(c), "IS7: ClearPaint takes every array (old's shape, keep's angle)");
            t.Check(c.PaintOf("old") == null && c.PaintOf("keep") != null && c.PaintOf("keep").Angle == null && c.PaintOf("keep").Unknown != null && c.HasPaint,
                "IS7: a root with an unknown member stays (and is written for it), the others go");
            t.Info("IS7: present: paint edits on a chain of 4 particles, two channels");
        }

        // ---------------- IS8: neighbours edits ----------------

        static void IS8(TestRunner t)
        {
            var c = new ClothChainEntry { Part = "hair:back", Ref = HairRef };
            var n = new ClothChainNeighbours();
            n.Pairs.Add(new[] { "a/b", "c/d" });
            t.Check(ClothEdits.SetNeighbours(c, n, out bool ch1) == null && ch1 && c.Neighbours != null && !ReferenceEquals(c.Neighbours, n), "IS8: neighbours set (a copy held)");
            n.Pairs.Add(new[] { "e/f", "g/h" });
            t.Check(c.Neighbours.Pairs.Count == 1, "IS8: the caller's set changes nothing held");
            t.Check(ClothEdits.SetNeighbours(c, c.Neighbours.Clone(), out bool ch2) == null && !ch2, "IS8: the same set changes nothing");
            var bad = new ClothChainNeighbours();
            bad.Pairs.Add(new[] { "a/b", "a/b" });
            t.Check(ClothEdits.SetNeighbours(c, bad, out bool ch3) != null && !ch3 && c.Neighbours.Pairs.Count == 1, "IS8: a pair of one strand refused, nothing changed");
            var badRing = new ClothChainNeighbours();
            badRing.Rings.Add(new[] { "a/b" });
            t.Check(ClothEdits.SetNeighbours(c, badRing, out _) != null, "IS8: a ring of one strand refused");
            t.Check(ClothEdits.SetNeighbours(c, new ClothChainNeighbours { None = true }, out bool ch4) == null && ch4 && c.Neighbours.None && c.Neighbours.Pairs.Count == 0, "IS8: none");
            t.Check(ClothEdits.SetNeighbours(c, null, out bool ch5) == null && ch5 && c.Neighbours == null, "IS8: reset to the rule's: null");
            t.Check(ClothChainNeighbours.PairProblem(new[] { "a/b", "c/d" }) == null && ClothChainNeighbours.PairProblem(new[] { "a/b" }) != null &&
                    ClothChainNeighbours.RingProblem(new[] { "a/b", "c/d" }) == null && ClothChainNeighbours.RingProblem(new[] { "a/b", "" }) != null, "IS8: the pair and ring rules");
            t.Info("IS8: present: a pair, a ring, none, reset");
        }

        // ---------------- IS9: the wind's values ----------------

        static void IS9(TestRunner t)
        {
            var w = new SceneClothWorld();
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"speed\": 30, \"yaw\": 90}"), out bool ch1) == null && ch1 && w.Wind.Speed == 30f && w.Wind.Yaw == 90f && !w.IsEmpty, "IS9: the wind set");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"speed\": 30}"), out bool ch2) == null && !ch2, "IS9: the same value changes nothing");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"speed\": 40, \"pitch\": 91}"), out bool ch3).StartsWith(ClothFindings.Limit) && !ch3 && w.Wind.Speed == 30f, "IS9: all or nothing (pitch 91 refused)");
            int refused = 0, accepted = 0;
            foreach (var (name, scope, type, min, max, _) in Table)
            {
                if (scope != ClothValueScope.Wind) continue;
                var x = new SceneClothWorld();
                void Ok(JToken v, string what) { string why = ClothValues.SetWind(x, new JObject { [name] = v }, out _); t.Check(why == null, "IS9: " + name + " " + what + " accepted (" + why + ")"); accepted++; }
                void Limit(JToken v, string what)
                {
                    string before = x.ToJson();
                    string why = ClothValues.SetWind(x, new JObject { [name] = v }, out bool ch);
                    t.Check(why != null && why.StartsWith(ClothFindings.Limit + ": ", StringComparison.Ordinal) && !ch && x.ToJson() == before, "IS9: " + name + " " + what + " refused with cloth.limit (" + why + ")");
                    refused++;
                }
                void Form(JToken v, string what) { string why = ClothValues.SetWind(x, new JObject { [name] = v }, out _); t.Check(why != null && !why.Contains(ClothFindings.Limit), "IS9: " + name + " " + what + " refused as another form (" + why + ")"); }
                switch (type)
                {
                    case ClothValueType.Float:
                        Ok(min, "at its lower end");
                        Ok(max, "at its upper end");
                        Limit(min - (min == 0f ? 1e-6f : Math.Abs(min) * 1e-3f), "below it");
                        Limit(max * 1.001f, "above it");
                        Form("x", "as text");
                        break;
                    case ClothValueType.Int:
                        Ok((int)min, "at its lower end");
                        Ok((int)max, "at its upper end");
                        Limit((int)min - 1, "below it");
                        Limit((int)max + 1, "above it");
                        Form(1.5, "as a fraction");
                        break;
                    case ClothValueType.Bool:
                        Ok(true, "true");
                        Ok(false, "false");
                        Form(1, "as a number");
                        break;
                }
            }
            t.Info("IS9: present: " + accepted + " wind values at the ends of their limits accepted, " + refused + " past them refused");
            t.Check(accepted == 18 && refused == 16, "IS9: every wind value probed (" + accepted + ", " + refused + ")");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"seed\": 7, \"map\": true, \"gust\": 0.5}"), out _) == null && ClothValues.SetWind(w, JObject.Parse("{\"speed\": null, \"yaw\": null}"), out bool ch4) == null &&
                    ch4 && w.Wind.Speed == 0f && w.Wind.Yaw == 90f && w.Wind.Seed == 7, "IS9: JSON null takes a value back to its default");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"damping\": 1}"), out _) == "damping is a value of a cloth part" && ClothValues.SetWind(w, JObject.Parse("{\"nope\": 1}"), out _) == "no value nope",
                "IS9: another scope's name and no name refused");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"speed\": -0.0}"), out _) == null && BitConverter.GetBytes(w.Wind.Speed).SequenceEqual(BitConverter.GetBytes(0f)), "IS9: -0 is held as 0");
            t.Check(ClothValues.SetWind(w, JObject.Parse("{\"speed\": 0.1}"), out _) == null && w.Wind.Speed == 0.1f, "IS9: a float held as its float32");
            ClothValues.SetWind(w, JObject.Parse("{\"speed\": null, \"seed\": null, \"map\": null, \"gust\": null}"), out _);
            t.Check(w.IsEmpty && w.Wind.IsEmpty, "IS9: every value back at its default: the block is empty again");
            t.Equal("speed,yaw,pitch,gust,gustPeriod,turbulence,scale,seed,map", string.Join(",", ClothValues.WindObject(null).Properties().Select(x => x.Name)), "IS9: WindObject's members");
            t.Equal("{\"speed\":0.0,\"yaw\":90.0,\"pitch\":0.0,\"gust\":0.3,\"gustPeriod\":4.0,\"turbulence\":0.3,\"scale\":5.0,\"seed\":1,\"map\":false}",
                ClothValues.WindObject(new SceneClothWorld()).ToString(Newtonsoft.Json.Formatting.None), "IS9: the defaults as JSON");
            t.Check(Tok(ClothValues.GetWind(ChainsWorld(), "seed")) == "4242" && ClothValues.GetWind(null, "nope") == null, "IS9: GetWind");

            // As it acts: clamped, reported.
            var f = new FindingList();
            var a = ClothValues.Wind(SceneClothWorld.Parse("{\"wind\": {\"speed\": 500, \"pitch\": -120, \"seed\": 70000, \"gust\": 2, \"scale\": 0.5}}"), f, "cloth");
            t.Check(a.Speed == 200f && a.Pitch == -90f && a.Seed == 65535 && a.Gust == 1f && a.Scale == 1f && a.On, "IS9: a file's wind as it acts: 200, -90, 65535, 1, 1");
            t.Equal(5, f.CountOf(ClothFindings.Range), "IS9: five cloth.range findings (" + f + ")");
            var d = ClothValues.Wind(null);
            t.Check(!d.On && d.Speed == 0f && d.Gust == 0.3f && d.GustPeriod == 4f && d.Turbulence == 0.3f && d.Scale == 5f && d.Seed == 1 && !d.Map, "IS9: no block: the defaults, off");
            t.Check(ClothValues.WindSwitchSpeed == 30f, "IS9: the switch's speed 30 units/s (3 m/s)");
        }
    }
}
