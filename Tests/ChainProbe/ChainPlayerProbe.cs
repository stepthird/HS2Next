// The test plugin of the rows ChainCheck.player and ChainRehearsal.player (Phase 7.4, 19.4, 19.5; CC0-1.0). It reads only what no
// command reports, by a Stopwatch on the player's main thread and by the app's own classes; it never switches the product's behaviour beyond what a check needs
// (the capture rate of IR5, the frame cap), and it saves nothing. One assembly name loads once per process: this one is Stp3.Test.ChainPlayerProbe (guid
// stp3.test.chainplayerprobe, prefix chainplayer.), so it loads beside Tests/ClothProbe (IT1a's clothplayer.idle). Built by Tools/chain_player_check.py against
// the Managed folder of the player under test.
//   chainplayer.frames      the frame cap: vsync count and target frame rate
//   chainplayer.now         the Stopwatch now, its frequency, the frame, the scene clock's time
//   chainplayer.burst       whether the kernel's jobs run as compiled code (ClothBurst.ProbeManaged and its control, as Tests/ClothProbe reads them)
//   chainplayer.chara       a character's chain instances (part, chains, particles, bytes, the bones' names), its skinned body (field / fitted / off, a bake
//                           running, bakes started, each field's bytes) and the garments the chains meet (IT6's state, IT8)
//   chainplayer.bonebits    each instance's bones as written: local position and rotation as float bits, a SHA-256 per part (IR2 / IR4 beside bones.dump)
//   chainplayer.surface     IT5: a private ChainSurfaces of the character (the product's class, its own GarmentSurface; the product's is not touched): open
//                           (Sync of the worn garments), step (the frame's Schedule + Complete timed, with the chains' state of this frame), close
//   chainplayer.query       IT7: the character's skinned fields queried at the chains' particles (SkinnedField.Query, Burst; cold from no node, then warm)
//   chainplayer.capture     IR5: Time.captureDeltaTime (0 = off)
//   chainplayer.sample.*    a recorder at Application.onBeforeRender (after the frame's motion, before rendering): arm / take. With parts: the particles
//                           (ChainInstance.ReadPositions: what the port reads) at the scene times t0 + every x j (j = 1..count), or every frame (every 0);
//                           each row also the tips' deviation from their animated positions |XOut - A| (mean, largest). With watch: the skinned body's
//                           state (field / fitted, baking, bakes) at every frame it changes, with the Stopwatch time (IT6 by real time)
//   chainplayer.walk.*      IV1p: setup / moment / end - the walks' moments in memory (v / c / m read as 7.3's OV1p and 7.3a's QV1p; copied from
//                           Tests/TearLookProbe, the report-only locate left out); images are never written, pixels are counted in memory
//   chainplayer.split       stage 810's split by part (K12's ChainStageTimes: on / off, reset, read; the product leaves it off)
//   chainplayer.allocframes the main thread's allocations per real frame, counted by the profiler's recorder (Tests/ProbeKit, a development player):
//                           start (with a control of n 16-byte arrays a frame) and read (Phase 7.4a)
//   chainplayer.ui.reveal   an element scrolled into its scroll views (no foldout is opened: the script clicks those): found, visible, its bounds
// Times are of the calls themselves; nothing here is part of a scene and nothing is saved.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using HS2Next.Api.Bridge;
using HS2Next.Api.Plugins;
using HS2Next.App;
using HS2Next.ClothKernel;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Stp3.Test.ChainPlayerProbe
{
    public sealed class ChainPlayerProbePlugin : IPlugin
    {
        static SceneRuntime Rt => AppCore.Current.Runtime;
        static ClothPart Part => Rt.GetPart<ClothPart>() ?? throw new InvalidOperationException("no cloth part in this runtime");

        static double Round(double v) => Math.Round(v, 5);
        static double Ms(Stopwatch sw) => sw.Elapsed.TotalMilliseconds;
        static double[] A(Vector3 v) => new double[] { v.x, v.y, v.z };

        public void Load(IPluginContext context)
        {
            var c = context.Commands;
            c.Register(new CommandSpec("chainplayer.allocframes", "Allocations of the main thread per real frame: op start (capacity, control arrays a frame) or read.")
                    .Arg("op", ArgTypes.String, "start or read", required: true).Arg("capacity", ArgTypes.Int, "frames kept").Arg("control", ArgTypes.Int, "16-byte arrays a frame"),
                a => Stp3.Test.ProbeKit.ProbeAllocMeter.Frames(a.Args.Require<string>("op"), a.Args.Get("capacity", 600), a.Args.Get("control", 0)));
            c.Register(new CommandSpec("chainplayer.frames", "The frame cap: vsync count and target frame rate.")
                .Arg("vsync", ArgTypes.Int, "QualitySettings.vSyncCount").Arg("fps", ArgTypes.Int, "Application.targetFrameRate"), a =>
            {
                if (a.Args.Has("vsync")) QualitySettings.vSyncCount = a.Args.Get("vsync", 0);
                if (a.Args.Has("fps")) Application.targetFrameRate = a.Args.Get("fps", -1);
                return new Dictionary<string, object>
                {
                    ["vsync"] = QualitySettings.vSyncCount, ["fps"] = Application.targetFrameRate, ["screen"] = Screen.width + "x" + Screen.height,
                    ["device"] = SystemInfo.graphicsDeviceType.ToString(),
                };
            });
            c.Register(new CommandSpec("chainplayer.now", "The Stopwatch now, its frequency, the frame and the scene clock's time.").WithFlags(CommandFlags.ReadOnly),
                _ => new Dictionary<string, object> { ["t"] = Stopwatch.GetTimestamp(), ["frequency"] = Stopwatch.Frequency, ["frame"] = Time.frameCount, ["clock"] = Rt.Clock.Time });
            c.Register(new CommandSpec("chainplayer.split", "Stage 810's split by part (ChainStageTimes): on / off, reset; the reading before the switch.")
                .Arg("on", ArgTypes.Bool, "take the split from now (false: stop)").Arg("reset", ArgTypes.Bool, "start a new count after the reading"),
                a => Split(a.Args.Has("on") ? a.Args.Get("on", false) : (bool?)null, a.Args.Get("reset", false)));
            c.Register(new CommandSpec("chainplayer.burst", "Whether the kernel's jobs run as compiled code.").WithFlags(CommandFlags.ReadOnly), _ => Burst());
            c.Register(new CommandSpec("chainplayer.chara", "A character's chain instances, skinned body and garments as the chains meet them.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("bones", ArgTypes.Bool, "list the instances' bone names").WithFlags(CommandFlags.ReadOnly),
                a => Chara(a.Args.Require<string>("key"), a.Args.Get("bones", false)));
            c.Register(new CommandSpec("chainplayer.bonebits", "Each chain instance's bones as written now: local position and rotation as float bits, a SHA-256 per part.")
                .Arg("key", ArgTypes.String, "a character", required: true).WithFlags(CommandFlags.ReadOnly), a => BoneBits(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("chainplayer.surface", "IT5: a private ChainSurfaces of the character: open, step (the frame's garments timed), close.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("op", ArgTypes.String, "open, step or close", required: true),
                a => Surface(a.Args.Require<string>("key"), a.Args.Require<string>("op")));
            c.Register(new CommandSpec("chainplayer.query", "IT7: the character's skinned fields queried at the chains' particles, cold and warm.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("n", ArgTypes.Int, "warm repetitions").Arg("copies", ArgTypes.Int, "the points repeated this many times")
                .WithFlags(CommandFlags.ReadOnly), a => Query(a.Args.Require<string>("key"), a.Args.Get("n", 200), a.Args.Get("copies", 4)));
            c.Register(new CommandSpec("chainplayer.capture", "IR5: Time.captureDeltaTime (0 = off); answers the value before.").Arg("dt", ArgTypes.Float, "seconds a frame, 0 off", required: true),
                a => { float before = Time.captureDeltaTime; Time.captureDeltaTime = Math.Max(0f, a.Args.Require<float>("dt")); return new Dictionary<string, object> { ["before"] = before, ["dt"] = Time.captureDeltaTime }; });
            c.Register(new CommandSpec("chainplayer.sample.arm", "A recorder at Application.onBeforeRender: the parts' particles at scene times (or every frame), and/or the skinned body's state changes.")
                .Arg("key", ArgTypes.String, "a character", required: true).Arg("parts", ArgTypes.ArrayOf(ArgTypes.String), "the parts whose particles are recorded")
                .Arg("every", ArgTypes.Float, "scene seconds between records (0: every frame)").Arg("count", ArgTypes.Int, "records at most")
                .Arg("tipsOnly", ArgTypes.Bool, "only each chain's last particle").Arg("watch", ArgTypes.Bool, "the skinned body's state changes"),
                a => SampleArm(a.Args.Require<string>("key"), a.Args.Get("parts", new List<string>()), a.Args.Get("every", 0f), a.Args.Get("count", 0), a.Args.Get("tipsOnly", true),
                               a.Args.Get("watch", false)));
            c.Register(new CommandSpec("chainplayer.sample.take", "The recorder's rows since the last take (then cleared); stop: disarm.").Arg("stop", ArgTypes.Bool, "disarm"),
                a => SampleTake(a.Args.Get("stop", false)));
            c.Register(new CommandSpec("chainplayer.walk.setup", "IV1p: the character's accessories hidden, the marker checker on the mosaic members' textures, the probe's cameras and light.")
                .Arg("key", ArgTypes.String, "a character", required: true), a => WalkSetup(a.Args.Require<string>("key")));
            c.Register(new CommandSpec("chainplayer.walk.moment", "IV1p: one moment (v, c or m as 7.3's OV1p reads them; images in memory).").Arg("label", ArgTypes.String, "the moment's name"),
                a => Moment(a.Args.Get("label", "")));
            c.Register(new CommandSpec("chainplayer.walk.end", "IV1p: the members' textures back, the probe's cameras, light and textures destroyed."), _ => WalkEnd());
            c.Register(new CommandSpec("chainplayer.ui.reveal", "An element by name scrolled into view in its scroll views (foldouts are left as they are): found, visible, bounds.")
                .Arg("name", ArgTypes.String, "the element's name", required: true), a => Reveal(a.Args.Require<string>("name")));
            c.Register(new CommandSpec("chainplayer.ui.screen", "World points in panel px (the view's projection) and whether the view's element holds them.")
                .Arg("points", ArgTypes.ArrayOf(ArgTypes.Float), "x, y, z, x, y, z, ...", required: true).WithFlags(CommandFlags.ReadOnly),
                a => UiScreen(a.Args.Require<List<float>>("points")));
            c.Register(new CommandSpec("chainplayer.ui.tool", "The «Hair physics» panel's character and part and its paint tool's counters (ChainTool's test reads).").WithFlags(CommandFlags.ReadOnly),
                _ => UiTool());
            Application.onBeforeRender += OnBeforeRender;
        }

        public void Unload()
        {
            Application.onBeforeRender -= OnBeforeRender;
            if (surfaceOpen != null) { surfaceOpen.Dispose(); surfaceOpen = null; }
            if (Time.captureDeltaTime > 0f) Time.captureDeltaTime = 0f;
            WalkEnd();
        }

        // ------------------------------------------------------------ Burst (as Tests/ClothProbe)

        static object Split(bool? on, bool reset)
        {
            var s = ChainStageTimes.Read(reset);
            if (on.HasValue) ChainStageTimes.On = on.Value;
            return new Dictionary<string, object>
            {
                ["on"] = ChainStageTimes.On, ["frame"] = Time.frameCount, ["chainFrames"] = s.ChainFrames, ["stageFrames"] = s.StageFrames, ["gather"] = Round(s.Gather), ["settings"] = Round(s.Settings),
                ["body"] = Round(s.Body), ["garments"] = Round(s.Garments), ["collide"] = Round(s.Collide), ["waitGarments"] = Round(s.WaitGarments),
                ["waitChains"] = Round(s.WaitChains), ["port"] = Round(s.Port), ["orient"] = Round(s.Orient), ["parts"] = Round(s.Parts), ["stage"] = Round(s.Stage),
            };
        }

        static object Burst() => new Dictionary<string, object>
        {
            ["burstCompiler"] = Unity.Burst.BurstCompiler.IsEnabled, ["probeManaged"] = ClothBurst.ProbeManaged(), ["controlManaged"] = ClothBurst.ProbeManagedControl(),
            ["kernelEnabled"] = ClothBurst.Enabled, ["partBurst"] = ClothPart.BurstEnabled,
        };

        // ------------------------------------------------------------ a character's chains (IT6's state, IT8)

        static ClothChara ChainChara(string key) => Part.CharaState(key) ?? throw new InvalidOperationException("no cloth state on " + key + " (no part under hair physics?)");

        static object Chara(string key, bool bones)
        {
            var ch = Part.CharaState(key);
            var r = new Dictionary<string, object> { ["key"] = key, ["state"] = ch != null };
            // her root's forward in world space (IV2's wind from her front, the lead's ruling of 2026-11-17 19:2x)
            var root = Rt.FindChara(key)?.Root;
            if (root) { var f = root.transform.forward; r["forward"] = new List<double> { Round(f.x), Round(f.y), Round(f.z) }; }
            if (ch == null) return r;
            var rows = new List<object>();
            foreach (var i in ch.Chains)
            {
                var row = new Dictionary<string, object>
                {
                    ["part"] = i.Part, ["chains"] = i.Chains.Count, ["particles"] = i.Particles, ["active"] = i.Active, ["bytes"] = i.Bytes,
                    ["bytesPerParticle"] = i.Particles > 0 ? Round(i.Bytes / (double)i.Particles) : 0.0, ["simBytes"] = i.Sim?.Bytes ?? 0, ["stateBytes"] = i.State?.Bytes ?? 0,
                    ["boneCount"] = i.BoneCount, ["showGame"] = i.ShowGame, ["asleep"] = i.Asleep,
                };
                if (bones) row["bones"] = Enumerable.Range(0, i.BoneCount).Select(k => i.Bone(k) ? i.Bone(k).name : null).ToList();
                rows.Add(row);
            }
            var fields = new List<object>();
            foreach (var f in ch.ChainBodyFields)
                fields.Add(new Dictionary<string, object>
                {
                    ["bytes"] = f.Bytes, ["sparseBytes"] = f.Field?.SparseBytes ?? 0, ["weightBytes"] = f.Field?.WeightBytes ?? 0, ["denseBytes"] = f.Field?.Bytes ?? 0, ["bones"] = f.Bones,
                });
            r["instances"] = rows;
            r["body"] = ch.ChainBody;
            r["baking"] = ch.ChainFieldBaking;
            r["bakes"] = ch.SkinnedBakes;
            r["fields"] = fields;
            r["garments"] = ch.Surfaces?.Count ?? 0;
            r["garmentTriangles"] = ch.Surfaces?.Surface.Triangles ?? 0;
            r["garmentActiveTriangles"] = ch.Surfaces?.Surface.ActiveTriangles ?? 0;
            r["garmentBytes"] = ch.Surfaces?.Surface.Bytes ?? 0;
            r["frame"] = Time.frameCount;
            return r;
        }

        static object BoneBits(string key)
        {
            var ch = ChainChara(key);
            var parts = new List<object>();
            foreach (var i in ch.Chains)
            {
                var bytes = new List<byte>();
                var names = new List<string>();
                for (int k = 0; k < i.BoneCount; k++)
                {
                    var b = i.Bone(k);
                    names.Add(b ? b.name : null);
                    if (!b) continue;
                    var p = b.localPosition;
                    var q = b.localRotation;
                    foreach (var f in new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w }) bytes.AddRange(BitConverter.GetBytes(f));
                }
                string sha;
                using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
                parts.Add(new Dictionary<string, object> { ["part"] = i.Part, ["bones"] = names, ["sha"] = sha });
            }
            return new Dictionary<string, object> { ["parts"] = parts, ["frame"] = Time.frameCount };
        }

        // ------------------------------------------------------------ IT5: the garments' frame on a private ChainSurfaces

        static ChainSurfaces surfaceOpen;
        static string surfaceKey;

        /// <summary>The garments' frame as ClothChara.StepGarments builds it (the points form at R-B c07a8148: reach = the instances' largest radius + the gap, the
        /// point reach = ChainSolver.GarmentReach's largest over the instances at the scene's substeps), on the probe's own ChainSurfaces: the product's surfaces,
        /// their previous positions and its chains are only read.</summary>
        static object Surface(string key, string op)
        {
            switch (op)
            {
                case "open":
                {
                    if (surfaceOpen != null) { surfaceOpen.Dispose(); surfaceOpen = null; }
                    var ch = ChainChara(key);
                    var worn = Part.Worn(key) ?? throw new InvalidOperationException(key + " is not built");
                    surfaceOpen = new ChainSurfaces(ch);
                    surfaceKey = key;
                    var sw = Stopwatch.StartNew();
                    surfaceOpen.Sync(new List<ClothWornPart>(worn));
                    return new Dictionary<string, object>
                    {
                        ["garments"] = surfaceOpen.Count, ["syncMs"] = Round(Ms(sw)), ["triangles"] = surfaceOpen.Surface.Triangles, ["vertices"] = surfaceOpen.Surface.Vertices,
                        ["skipped"] = surfaceOpen.Skipped.ToList(), ["renderers"] = surfaceOpen.Slots().Select(s => s.smr ? s.smr.name : null).ToList(),
                    };
                }
                case "step":
                {
                    if (surfaceOpen == null || surfaceKey != key) throw new InvalidOperationException("chainplayer.surface open first");
                    var ch = ChainChara(key);
                    var run = ch.Chains.Where(i => i.Active && i.State != null).ToList();
                    if (run.Count == 0) throw new InvalidOperationException("no active chain instance on " + key);
                    var sv = ClothValues.Scene(Rt.Model?.Cloth);
                    int k = Math.Max(1, sv.Substeps);
                    var sw = Stopwatch.StartNew();
                    surfaceOpen.Sync(new List<ClothWornPart>(Part.Worn(key)));
                    double syncMs = Ms(sw);
                    sw.Restart();
                    float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                    float reach = 0f, pointReach = 0f;
                    foreach (var i in run)
                    {
                        var a = i.State.A; var x = i.State.X;
                        for (int p = 0; p < i.State.Count; p++) { lo = math.min(lo, math.min(a[p], x[p])); hi = math.max(hi, math.max(a[p], x[p])); }
                        reach = math.max(reach, i.MaxRadius());
                        pointReach = math.max(pointReach, ChainSolver.GarmentReach(i.State, i.Settings(sv), k));
                    }
                    reach += ChainSettings.Defaults.GarmentGap;
                    // the product's form since R-C (K4's sphere per simulated particle, ClothChara.StepGarments): the instances' settings of this scene, k substeps
                    var set = run.Select(i => i.Settings(sv)).ToArray();
                    surfaceOpen.Schedule(reach, lo - 0.5f, hi + 0.5f, run, set, k).Complete();
                    double ms = Ms(sw);
                    return new Dictionary<string, object>
                    {
                        ["ms"] = Round(ms), ["syncMs"] = Round(syncMs), ["garments"] = surfaceOpen.Count, ["activeTriangles"] = surfaceOpen.Surface.ActiveTriangles,
                        ["triangles"] = surfaceOpen.Surface.Triangles, ["reach"] = Round(reach), ["pointReach"] = Round(pointReach), ["instances"] = run.Count,
                        ["particles"] = run.Sum(i => i.Particles), ["frame"] = Time.frameCount, ["productGarments"] = ch.Surfaces?.Count ?? 0,
                    };
                }
                case "close":
                {
                    int n = surfaceOpen?.Count ?? 0;
                    surfaceOpen?.Dispose();
                    surfaceOpen = null;
                    return new Dictionary<string, object> { ["closed"] = n };
                }
                default: throw new ArgumentException("op: open, step or close");
            }
        }

        // ------------------------------------------------------------ IT7: skinned-field queries

        static object Query(string key, int n, int copies)
        {
            var ch = ChainChara(key);
            var fields = ch.ChainBodyFields.ToList();
            if (fields.Count == 0) throw new InvalidOperationException("no skinned field in use on " + key + " (body " + ch.ChainBody + ")");
            var pts = new List<float3>();
            foreach (var i in ch.Chains) if (i.State != null) for (int p = 0; p < i.State.Count; p++) pts.Add(i.State.X[p]);
            int m = pts.Count * Math.Max(1, copies);
            var rows = new List<object>();
            var points = new NativeArray<float3>(m, Allocator.Persistent);
            var nodes = new NativeArray<int>(m, Allocator.Persistent);
            var d = new NativeArray<float>(m, Allocator.Persistent);
            var nrm = new NativeArray<float3>(m, Allocator.Persistent);
            var mesh = new NativeArray<float3>(m, Allocator.Persistent);
            var ok = new NativeArray<byte>(m, Allocator.Persistent);
            try
            {
                for (int j = 0; j < m; j++) points[j] = pts[j % pts.Count];
                foreach (var f in fields)
                {
                    var r = new Dictionary<string, object> { ["points"] = m, ["bytes"] = f.Bytes };
                    foreach (bool one in new[] { true, false })
                    {
                        for (int j = 0; j < m; j++) nodes[j] = -1;
                        var sw = Stopwatch.StartNew();
                        f.Query(points, nodes, d, nrm, mesh, ok, one);
                        double cold = Ms(sw);
                        var warm = new List<double>(n);
                        for (int t = 0; t < n; t++) { sw.Restart(); f.Query(points, nodes, d, nrm, mesh, ok, one); warm.Add(Ms(sw)); }
                        warm.Sort();
                        string tag = one ? "oneThread" : "parallel";
                        r[tag + "ColdUs"] = Round(cold * 1000.0 / m);
                        r[tag + "WarmUs"] = Round((warm.Count > 0 ? warm[warm.Count / 2] : 0) * 1000.0 / m);
                        int found = 0, inside = 0;
                        for (int j = 0; j < m; j++) { if (ok[j] != 0) { found++; if (d[j] < 0) inside++; } }
                        r[tag + "Found"] = found; r[tag + "Inside"] = inside;
                    }
                    rows.Add(r);
                }
            }
            finally { points.Dispose(); nodes.Dispose(); d.Dispose(); nrm.Dispose(); mesh.Dispose(); ok.Dispose(); }
            return new Dictionary<string, object> { ["fields"] = rows, ["particles"] = pts.Count, ["n"] = n, ["burst"] = ClothBurst.Enabled };
        }

        // ------------------------------------------------------------ the recorder at onBeforeRender (IR5, IT6, the rehearsal's swing)

        static string sKey;
        static List<string> sParts = new List<string>();
        static float sEvery;
        static int sCount, sTaken;
        static bool sTips = true, sWatch, sArmed;
        static double sT0;
        static int sNext;
        static readonly List<Dictionary<string, object>> sRows = new List<Dictionary<string, object>>();
        static string wLast;
        static Vector3[] sBuf = new Vector3[0];

        static object SampleArm(string key, List<string> parts, float every, int count, bool tipsOnly, bool watch)
        {
            lock (sRows) sRows.Clear();
            sKey = key; sParts = parts ?? new List<string>(); sEvery = every; sCount = count; sTaken = 0; sTips = tipsOnly; sWatch = watch; sT0 = Rt.Clock.Time; sNext = 1;
            wLast = null; sArmed = true;
            return new Dictionary<string, object> { ["armed"] = true, ["t0"] = sT0, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp(), ["frequency"] = Stopwatch.Frequency };
        }

        static object SampleTake(bool stop)
        {
            List<Dictionary<string, object>> l;
            lock (sRows) { l = new List<Dictionary<string, object>>(sRows); sRows.Clear(); }
            if (stop) sArmed = false;
            return new Dictionary<string, object> { ["rows"] = l, ["armed"] = sArmed, ["frame"] = Time.frameCount, ["frequency"] = Stopwatch.Frequency };
        }

        static void OnBeforeRender()
        {
            if (!sArmed || sKey == null) return;
            try
            {
                var ch = Part.CharaState(sKey);
                if (sWatch)
                {
                    string now = ch == null ? "none" : ch.ChainBody + "|" + ch.ChainFieldBaking + "|" + ch.SkinnedBakes;
                    if (now != wLast)
                    {
                        wLast = now;
                        lock (sRows) sRows.Add(new Dictionary<string, object>
                        {
                            ["kind"] = "body", ["t"] = Stopwatch.GetTimestamp(), ["frame"] = Time.frameCount, ["body"] = ch?.ChainBody, ["baking"] = ch?.ChainFieldBaking ?? false,
                            ["bakes"] = ch?.SkinnedBakes ?? 0,
                        });
                    }
                }
                if (ch == null || sParts.Count == 0 || (sCount > 0 && sTaken >= sCount)) return;
                double rel = Rt.Clock.Time - sT0;
                if (sEvery > 0f)
                {
                    double target = sNext * (double)sEvery;
                    double half = Math.Max(Time.deltaTime, 1e-4f) * 0.5;
                    if (rel < target - half) return;
                    var row = Record(ch, rel);
                    row["target"] = target;
                    sNext++;
                    while (sNext * (double)sEvery < rel - half) sNext++;   // a frame that skipped a target (no capture rate): the next one
                }
                else Record(ch, rel);
            }
            catch (Exception e)
            {
                lock (sRows) sRows.Add(new Dictionary<string, object> { ["kind"] = "error", ["error"] = e.GetType().Name + ": " + e.Message, ["frame"] = Time.frameCount });
                sArmed = false;
            }
        }

        static Dictionary<string, object> Record(ClothChara ch, double rel)
        {
            var row = new Dictionary<string, object> { ["kind"] = "sample", ["t"] = Stopwatch.GetTimestamp(), ["frame"] = Time.frameCount, ["time"] = rel, ["dt"] = Time.deltaTime };
            var parts = new Dictionary<string, object>();
            foreach (var p in sParts)
            {
                var i = ch.Chains.FirstOrDefault(x => string.Equals(x.Part, p, StringComparison.Ordinal));
                if (i == null || i.State == null) { parts[p] = null; continue; }
                if (sBuf.Length < i.Particles) sBuf = new Vector3[i.Particles];
                int n = i.ReadPositions(sBuf);
                var s = i.State;
                var idx = new List<int>();
                if (sTips)
                    for (int c = 0; c < s.ChainCount; c++) idx.Add((c + 1 < s.ChainCount ? s.ChainStart[c + 1] : s.Count) - 1);
                else for (int q = 0; q < n; q++) idx.Add(q);
                double dev = 0, devMax = 0;
                var pos = new List<double[]>(idx.Count);
                foreach (int q in idx)
                {
                    if (q < 0 || q >= n) continue;
                    pos.Add(A(sBuf[q]));
                    double e = Vector3.Distance(sBuf[q], (Vector3)s.A[q]);
                    dev += e; devMax = Math.Max(devMax, e);
                }
                parts[p] = new Dictionary<string, object>
                {
                    ["positions"] = pos, ["dev"] = pos.Count > 0 ? Round(dev / pos.Count) : 0.0, ["devMax"] = Round(devMax), ["active"] = i.Active, ["asleep"] = i.Asleep,
                };
            }
            row["parts"] = parts;
            lock (sRows) sRows.Add(row);
            sTaken++;
            return row;
        }

        // ------------------------------------------------------------ the UI: an element scrolled into view (no foldout opened)

        static object Reveal(string name)
        {
            var root = UiHost.Current?.Root ?? throw new InvalidOperationException("no UI in this player (started with -noUi?)");
            var e = UnityEngine.UIElements.UQueryExtensions.Q(root, name);
            var r = new Dictionary<string, object> { ["name"] = name, ["found"] = e != null };
            if (e == null) return r;
            for (var x = e.hierarchy.parent; x != null; x = x.hierarchy.parent)
                if (x is UnityEngine.UIElements.ScrollView sv) sv.ScrollTo(e);
            var wb = e.worldBound;
            var rb = root.worldBound;
            bool shown = true;
            for (var x = e; x != null; x = x.hierarchy.parent)
                if (x.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None || x.resolvedStyle.visibility == UnityEngine.UIElements.Visibility.Hidden) { shown = false; break; }
            r["visible"] = shown && wb.width > 0 && wb.height > 0 && wb.yMin >= rb.yMin && wb.yMax <= rb.yMax && wb.xMin >= rb.xMin && wb.xMax <= rb.xMax;
            r["bounds"] = new double[] { wb.x, wb.y, wb.width, wb.height };
            r["enabled"] = e.enabledInHierarchy;
            return r;
        }

        static object UiScreen(List<float> pts)
        {
            var vp = (UiHost.Current?.Context ?? throw new InvalidOperationException("no UI in this player (started with -noUi?)")).Viewport;
            var wb = vp.Element.worldBound;
            var l = new List<object>();
            for (int i = 0; i + 2 < pts.Count; i += 3)
            {
                var p = (Vector2)vp.Gizmo.ToPanel(new Vector3(pts[i], pts[i + 1], pts[i + 2]));
                l.Add(new Dictionary<string, object> { ["x"] = p.x, ["y"] = p.y, ["inView"] = wb.Contains(p) });
            }
            return new Dictionary<string, object> { ["points"] = l };
        }

        static object UiTool()
        {
            var p = HS2Next.UI.Panels.ChainsPanel.Current;
            var r = new Dictionary<string, object> { ["panel"] = p != null, ["frame"] = Time.frameCount, ["t"] = Stopwatch.GetTimestamp() };
            if (p == null) return r;
            r["node"] = p.Node; r["part"] = p.Part;
            var t = p.Tool;
            r["running"] = t != null;
            if (t == null) return r;
            r["mode"] = t.Mode; r["brush"] = t.Brush; r["pressing"] = t.Pressing; r["strokes"] = t.Strokes; r["lastPainted"] = t.LastPainted;
            r["claimed"] = t.Claimed; r["refused"] = t.Refused; r["dots"] = t.DrawnDots; r["lines"] = t.DrawnLines; r["colourDigest"] = t.ColourDigest;
            return r;
        }

        // ------------------------------------------------------------ IV1p: the walks in the player's real frames, images in memory only
        // Copied from Tests/TearLookProbe (7.3a's QV1p, itself 7.3's OV1p with 73f's seeds): the member o_mnpb seen from the best of nine directions at 16 units,
        // 960 x 540, its footprint; (c) covered: footprint 0 in all nine views and 0 marker pixels in the whole frame; (m) marker only: a footprint above 0 and under
        // 150 px and 0 marker pixels in the whole frame; (v) visible: footprint >= 150 px, the marker pixels in the footprint with the mosaic drawn and the positive
        // control (the members on a plain unlit material), and (b) the wide pass off against on with the judge's own seeds (the px the pass left unchanged listed
        // with their blocks for the script's second clause). A moment that is none of these is not judged. The report-only locate of 7.3a is left out.

        const int MW = 960, MH = 540, MLeast = 150;
        const float MView = 16f, MFov = 23f;
        static readonly int UnlitId = Shader.PropertyToID("_HS2MosaicUnlit");
        static readonly List<UnityEngine.Object> mTrash = new List<UnityEngine.Object>();
        static readonly List<(Material m, Texture t)> mSaved = new List<(Material, Texture)>();
        static Camera camA, camB;
        static Light mLight;
        static Texture2D mMarker, mYellow;
        static string mKey;
        static bool mWide = true;
        static Vector3 mLocalView;
        static int mMoments;

        static T MKeep<T>(T o) where T : UnityEngine.Object { mTrash.Add(o); return o; }

        static HS2Next.Chara.CharaContext Ctx(string key) => Rt.FindChara(key)?.Context ?? throw new InvalidOperationException("no built character " + key);

        static HS2Next.Chara.Mosaic.MosaicMember Focus(HS2Next.Chara.CharaContext ctx) =>
            HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx)?.Members.FirstOrDefault(m => m.Renderer && m.Renderer.name == "o_mnpb");

        static Camera MCam(bool post)
        {
            var go = MKeep(new GameObject("chainprobe_mosaic_cam"));
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = MFov; cam.nearClipPlane = 0.3f; cam.farClipPlane = 2000f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.25f, 0.3f, 1f);
            cam.allowHDR = true; cam.allowMSAA = false;
            var urp = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urp.renderPostProcessing = post;
            urp.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            urp.renderShadows = false;
            return cam;
        }

        static Texture2D MFlat(Color32 c)
        {
            var t = MKeep(new Texture2D(4, 4, TextureFormat.RGBA32, false));
            t.SetPixels32(Enumerable.Repeat(c, 16).ToArray());
            t.Apply();
            return t;
        }

        static Texture2D MChecker(int size, int shift)
        {
            var skin = new Color32(222, 170, 150, 255);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = ((x >> shift) & 1) == 0 && ((y >> shift) & 1) == 0 ? new Color32(0, 255, 0, 255) : skin;
            var t = MKeep(new Texture2D(size, size, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear });
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Renders the camera into a linear half-float target and reads it back in memory.</summary>
        static Color[] MRender(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            cam.targetTexture = null;
            var req = UnityEngine.Rendering.AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAHalf);
            req.WaitForCompletion();
            try
            {
                if (req.hasError) throw new InvalidOperationException("the read-back failed");
                var px = new Color[w * h];
                var d = req.GetData<ushort>();
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(Mathf.HalfToFloat(d[4 * i]), Mathf.HalfToFloat(d[4 * i + 1]), Mathf.HalfToFloat(d[4 * i + 2]), Mathf.HalfToFloat(d[4 * i + 3]));
                return px;
            }
            finally
            {
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        static void MAim(Camera cam, Vector3 target, Vector3 dir)
        {
            cam.transform.position = target + dir.normalized * MView;
            cam.transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
            if (mLight) mLight.transform.rotation = cam.transform.rotation * Quaternion.Euler(10f, 0f, 0f);
        }

        /// <summary>The members drawn flat with <paramref name="tex"/> (texture mode, the unlit test view; post-processing and the wide pass off).</summary>
        static Color[] MFlatRender(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, Texture tex) =>
            MKindRender(cam, w, h, HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.ToList(), _ => tex);

        static Texture2D sYellow, sCyan, sBlack, sWhite;

        /// <summary>The 73f rule's constants as the player has them (MosaicLayerPass.Theta, MosaicWidePass.SeedK; read by name; -1 when the player has none).</summary>
        static float MConst(string type, string field)
        {
            var t = typeof(HS2Next.MosaicWideFeature).Assembly.GetType("HS2Next." + type);
            var f = t?.GetField(field, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return f != null ? Convert.ToSingle(f.GetValue(null)) : -1f;
        }

        /// <summary>The members drawn flat, each with the texture <paramref name="of"/> gives it (the unlit test view; post-processing and the wide pass off).</summary>
        static Color[] MKindRender(Camera cam, int w, int h, List<HS2Next.Chara.Mosaic.MosaicMember> members, Func<HS2Next.Chara.Mosaic.MosaicMember, Texture> of)
        {
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post = urp.renderPostProcessing, wide = HS2Next.MosaicWide.Enabled;
            urp.renderPostProcessing = false; HS2Next.MosaicWide.Enabled = false;
            var keep = new List<(Material m, Texture t, Vector2 sc, Vector2 of, float mode, Color c)>();
            foreach (var mm in members)
            {
                if (mm == null || !mm.Renderer) continue;
                var tex = of(mm);
                foreach (var mat in mm.Renderer.sharedMaterials)
                {
                    if (!mat || keep.Exists(x => x.m == mat)) continue;
                    keep.Add((mat, mat.GetTexture("_MainTex"), mat.GetTextureScale("_MainTex"), mat.GetTextureOffset("_MainTex"), mat.GetFloat("_MosaicMode"), mat.GetColor("_Color")));
                    mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero);
                    mat.SetFloat("_MosaicMode", 1f); mat.SetColor("_Color", Color.white);
                }
            }
            Shader.SetGlobalFloat(UnlitId, 1f);
            try { return MRender(cam, w, h); }
            finally
            {
                foreach (var x in keep)
                {
                    x.m.SetTexture("_MainTex", x.t); x.m.SetTextureScale("_MainTex", x.sc); x.m.SetTextureOffset("_MainTex", x.of);
                    x.m.SetFloat("_MosaicMode", x.mode); x.m.SetColor("_Color", x.c);
                }
                Shader.SetGlobalFloat(UnlitId, 0f); urp.renderPostProcessing = post; HS2Next.MosaicWide.Enabled = wide;
            }
        }

        static void MOff(List<Renderer> rs, Action a)
        {
            var saved = rs.Select(r => r.forceRenderingOff).ToList();
            foreach (var r in rs) r.forceRenderingOff = true;
            try { a(); }
            finally { for (int i = 0; i < rs.Count; i++) rs[i].forceRenderingOff = saved[i]; }
        }

        /// <summary>(73f) The judge's classification as MosaicTest.SurfaceBySpec has it: o_mnpa or o_mnpb as a skinned member of the character's body
        /// object (not the body renderer itself) is on the body's surface; every other member is 3D.</summary>
        static bool MSurfaceBySpec(HS2Next.Chara.Mosaic.MosaicMember m, HS2Next.Chara.CharaContext owner)
        {
            if (owner == null || !owner.Body || m == null || !(m.Renderer is SkinnedMeshRenderer s) || s == owner.BodyRenderer) return false;
            if (!s.transform.IsChildOf(owner.Body.transform)) return false;
            string n = s.name.Replace("(Clone)", "").Replace("(Instance)", "").Trim();
            return n == "o_mnpa" || n == "o_mnpb";
        }

        /// <summary>(73f) The seeds of the wide mosaic by the judge's own count (MosaicTest_Seeds.SeededPixels) on the grid (block, anchor) of the pass's first
        /// group: a block seeds when it holds a visible 3D member pixel, or when its visible surface-member pixels are at least SeedK of the surface members' own
        /// pixels in it; a pixel under the character's blended layers at least Theta opaque is not visible.</summary>
        static Dictionary<string, object> MSeeds(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, float block, Vector2 anchor, out bool[] seededPx)
        {
            seededPx = null;
            float theta = MConst("MosaicLayerPass", "Theta"), k = MConst("MosaicWidePass", "SeedK");
            var res = new Dictionary<string, object> { ["theta"] = theta, ["k"] = k };
            if (theta < 0 || k < 0) { res["error"] = "the player has no 73f constants (MosaicLayerPass.Theta / MosaicWidePass.SeedK)"; return res; }
            if (!sYellow) { sYellow = MFlat(new Color32(255, 255, 0, 255)); sCyan = MFlat(new Color32(0, 255, 255, 255)); sBlack = MFlat(new Color32(0, 0, 0, 255)); sWhite = MFlat(new Color32(255, 255, 255, 255)); }
            var members = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Where(m => m != null && m.Renderer).ToList();
            var blended = ctx.Root.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m) && r.sharedMaterials.Where(m => m).All(m => m.renderQueue > 2500)).ToList();
            Color[] kinds = null, alone = null;
            MOff(blended, () => kinds = MKindRender(cam, w, h, members, m => MSurfaceBySpec(m, ctx) ? sYellow : sCyan));
            var black = MKindRender(cam, w, h, members, m => sBlack);
            var white = MKindRender(cam, w, h, members, m => sWhite);
            var memberRs = new HashSet<Renderer>(members.Select(m => m.Renderer));
            var others = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => !memberRs.Contains(r)).ToList();
            others.AddRange(members.Where(m => !MSurfaceBySpec(m, ctx)).Select(m => m.Renderer));
            MOff(others, () => alone = MKindRender(cam, w, h, members, m => sYellow));
            bool Yellow(Color c) => c.r > 0.9f && c.g > 0.9f && c.b < 0.1f;
            bool Cyan(Color c) => c.r < 0.1f && c.g > 0.9f && c.b > 0.9f;
            float B = Mathf.Max(1f, block);
            var vis = new Dictionary<long, int>(); var all = new Dictionary<long, int>(); var v3 = new Dictionary<long, int>();
            var keyOf = new long[w * h];
            var visibleAt = new bool[w * h];
            int hidden = 0, visible = 0, visible3 = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    long key = ((long)Mathf.FloorToInt((x + 0.5f - anchor.x) / B) << 32) ^ (uint)Mathf.FloorToInt((y + 0.5f - anchor.y) / B);
                    keyOf[i] = key;
                    bool s = Yellow(kinds[i]), t = Cyan(kinds[i]);
                    if (Yellow(alone[i])) all[key] = all.TryGetValue(key, out var a0) ? a0 + 1 : 1;
                    if (!s && !t) continue;
                    float opacity = 1f - Mathf.Max(white[i].r - black[i].r, Mathf.Max(white[i].g - black[i].g, white[i].b - black[i].b));
                    if (opacity >= theta) { hidden++; continue; }
                    visibleAt[i] = true;
                    if (t) { visible3++; v3[key] = v3.TryGetValue(key, out var a1) ? a1 + 1 : 1; }
                    else { visible++; vis[key] = vis.TryGetValue(key, out var a2) ? a2 + 1 : 1; }
                }
            int blocks = 0, seeds = 0, seeds3 = 0, below = 0;
            var seededKeys = new HashSet<long>();
            foreach (var key in vis.Keys.Concat(v3.Keys).Distinct())
            {
                blocks++;
                if (v3.ContainsKey(key)) { seeds++; seeds3++; seededKeys.Add(key); continue; }
                int f = all.TryGetValue(key, out var ff) ? ff : 0;
                if (vis[key] >= k * f) { seeds++; seededKeys.Add(key); } else below++;
            }
            seededPx = new bool[w * h];
            for (int i = 0; i < seededPx.Length; i++) seededPx[i] = visibleAt[i] && seededKeys.Contains(keyOf[i]);
            res["memberBlocks"] = blocks; res["seeds"] = seeds; res["seeds3D"] = seeds3; res["belowK"] = below;
            res["visible"] = visible; res["visible3D"] = visible3; res["hidden"] = hidden; res["layers"] = blended.Count;
            return res;
        }

        static bool[] MErode(bool[] m, int w, int h, int r)
        {
            var o = new bool[m.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool all = true;
                    for (int dy = -r; dy <= r && all; dy++)
                        for (int dx = -r; dx <= r && all; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            all = xx >= 0 && yy >= 0 && xx < w && yy < h && m[yy * w + xx];
                        }
                    o[y * w + x] = all;
                }
            return o;
        }

        static bool[] MFootprint(Camera cam, int w, int h, HS2Next.Chara.CharaContext ctx, int erode)
        {
            var fp = MFlatRender(cam, w, h, ctx, mYellow).Select(c => c.r > 0.9f && c.g > 0.9f && c.b < 0.1f).ToArray();
            return erode > 0 ? MErode(fp, w, h, erode) : fp;
        }

        static bool IsMarker(Color c) => c.g > 0.08f && c.g > 1.5f * Mathf.Max(c.r, c.b);
        static int Markers(Color[] px, bool[] mask) { int n = 0; for (int i = 0; i < px.Length; i++) if ((mask == null || mask[i]) && IsMarker(px[i])) n++; return n; }

        static void HideAccessories(HS2Next.Chara.CharaContext ctx)
        {
            if (ctx?.Accessories == null) return;
            foreach (var a in ctx.Accessories) if (a?.Object && a.Object.activeSelf) a.Object.SetActive(false);
        }

        static object WalkSetup(string key)
        {
            WalkEnd();
            var ctx = Ctx(key);
            HideAccessories(ctx);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var focus = Focus(ctx) ?? throw new InvalidOperationException("no mosaic member o_mnpb");
            mKey = key;
            mMoments = 0;
            mWide = HS2Next.MosaicWide.Enabled;
            var hips = ctx.BodyBones["cf_J_Hips"];
            mLocalView = Quaternion.Inverse(hips.rotation) * new Vector3(0f, -.8f, .6f).normalized;
            mYellow = MFlat(new Color32(255, 255, 0, 255));
            mMarker = MChecker(2048, 5);
            MarkerOn(ctx);
            var lg = MKeep(new GameObject("chainprobe_mosaic_light"));
            mLight = lg.AddComponent<Light>();
            mLight.type = LightType.Directional; mLight.intensity = 1f; mLight.color = Color.white; mLight.shadows = LightShadows.None;
            HS2Next.RenderingLayers.ApplyToLight(mLight);
            lg.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            camA = MCam(false);
            camB = MCam(true);
            return new Dictionary<string, object> { ["members"] = HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members.Count, ["focus"] = focus.Renderer.name, ["materials"] = mSaved.Count };
        }

        /// <summary>The marker checker on the members' own textures (again at each moment: a rebuild between moments brings its own materials).</summary>
        static void MarkerOn(HS2Next.Chara.CharaContext ctx)
        {
            foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != mMarker)
                    {
                        if (!mSaved.Exists(x => x.m == mat)) mSaved.Add((mat, mat.GetTexture("_MainTex")));
                        mat.SetTexture("_MainTex", mMarker);
                    }
        }

        static object WalkEnd()
        {
            foreach (var (m, t) in mSaved) if (m) m.SetTexture("_MainTex", t);
            mSaved.Clear();
            if (mKey != null) HS2Next.MosaicWide.Enabled = mWide;
            Shader.SetGlobalFloat(UnlitId, 0f);
            foreach (var o in mTrash) if (o) UnityEngine.Object.Destroy(o);
            mTrash.Clear();
            camA = camB = null; mLight = null; mMarker = mYellow = null; mKey = null;
            sYellow = sCyan = sBlack = sWhite = null;
            return new Dictionary<string, object> { ["ended"] = true };
        }

        /// <summary>A capture's colour as its half-float bits (the capture is RGBAHalf, so the values are exact halves).</summary>
        static int[] HalfBits(Color c) => new[] { (int)Mathf.FloatToHalf(c.r), (int)Mathf.FloatToHalf(c.g), (int)Mathf.FloatToHalf(c.b), (int)Mathf.FloatToHalf(c.a) };

        /// <summary>Exact equality of two captured colours (Unity's Color == is approximate).</summary>
        static bool Same(Color a, Color b) => a.Equals(b);

        static Dictionary<string, object> Moment(string label)
        {
            if (mKey == null || !camA) throw new InvalidOperationException("chainplayer.walk.setup first");
            var ctx = Ctx(mKey);
            HideAccessories(ctx);
            MarkerOn(ctx);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var row = new Dictionary<string, object> { ["frame"] = Time.frameCount, ["label"] = label, ["i"] = mMoments++ };
            var focus = Focus(ctx);
            if (focus == null) { row["kind"] = "n"; row["why"] = "no member o_mnpb"; return row; }
            var hips = ctx.BodyBones["cf_J_Hips"];
            bool wide0 = HS2Next.MosaicWide.Enabled;
            try
            {
                var c = HS2Next.Chara.Mosaic.MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid);
                var n = (hips.rotation * mLocalView).normalized;
                var ax = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
                var ay = Vector3.Cross(n, ax);
                float c4 = Mathf.Cos(40f * Mathf.Deg2Rad), s4 = Mathf.Sin(40f * Mathf.Deg2Rad), c7 = Mathf.Cos(70f * Mathf.Deg2Rad), s7 = Mathf.Sin(70f * Mathf.Deg2Rad);
                var views = new[] { n, (c4 * n + s4 * ax).normalized, (c4 * n - s4 * ax).normalized, (c4 * n + s4 * ay).normalized, (c4 * n - s4 * ay).normalized,
                                    (c7 * n + s7 * ax).normalized, (c7 * n - s7 * ax).normalized, (c7 * n + s7 * ay).normalized, (c7 * n - s7 * ay).normalized };
                int best = 0, most = -1;
                for (int v = 0; v < views.Length; v++)
                {
                    MAim(camA, c, views[v]);
                    int half = MFootprint(camA, MW / 2, MH / 2, ctx, 0).Count(b => b);
                    if (half > most) { most = half; best = v; }
                }
                MAim(camA, c, views[best]);
                MAim(camB, c, views[best]);
                HS2Next.MosaicWide.Enabled = false;
                MRender(camA, MW, MH);
                var fp = MFootprint(camA, MW, MH, ctx, 1);
                int fpn = fp.Count(b => b);
                row["view"] = best; row["footprint"] = fpn; row["most"] = most;
                if (fpn == 0 && most == 0)
                {
                    int mk0 = Markers(MRender(camA, MW, MH), null);
                    row["kind"] = "c"; row["markers"] = mk0;
                    return row;
                }
                if (fpn < MLeast)
                {
                    int mk1 = Markers(MRender(camA, MW, MH), null);
                    row["kind"] = mk1 == 0 ? "m" : "n"; row["markers"] = mk1;
                    if (mk1 != 0) row["why"] = "a footprint under 150 px with marker pixels in the frame";
                    return row;
                }
                row["kind"] = "v";
                int mk = Markers(MRender(camA, MW, MH), fp);
                var plainShader = Shader.Find("HS2Next/Unlit/Texture") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("no unlit shader for the control");
                var plain = MKeep(new Material(plainShader));
                plain.SetTexture("_MainTex", mMarker);
                if (plain.HasProperty("_BaseMap")) { plain.SetTexture("_BaseMap", mMarker); plain.SetColor("_BaseColor", Color.white); }
                var keep = new List<(Renderer r, Material[] m)>();
                foreach (var mm in HS2Next.Chara.Mosaic.MosaicSet.StateOf(ctx).Members)
                {
                    keep.Add((mm.Renderer, mm.Renderer.sharedMaterials));
                    mm.Renderer.sharedMaterials = Enumerable.Repeat(plain, mm.Renderer.sharedMaterials.Length).ToArray();
                }
                int ctrl;
                HS2Next.MosaicWide.Enabled = false;
                try { ctrl = Markers(MRender(camA, MW, MH), fp); }
                finally { foreach (var (r, m) in keep) r.sharedMaterials = m; }
                row["markers"] = mk; row["control"] = ctrl;
                var fpb = MFootprint(camB, MW, MH, ctx, 0);
                row["visible"] = fpb.Count(v => v);
                HS2Next.MosaicWide.Enabled = false;
                var offPx = MRender(camB, MW, MH);
                HS2Next.MosaicWide.Enabled = true;
                int e0 = HS2Next.MosaicWideFeature.EnqueuedCount;
                var onPx = MRender(camB, MW, MH);
                bool ran = HS2Next.MosaicWideFeature.EnqueuedCount > e0 && HS2Next.MosaicWideFeature.LastGroups.Count > 0;
                row["ran"] = ran;
                row["groups"] = HS2Next.MosaicWideFeature.LastGroups.Count;
                if (!ran) { row["blocks"] = 0; row["mixed"] = 0; row["changed"] = 0; return row; }
                var g = HS2Next.MosaicWideFeature.LastGroups[0];
                float B = g.Block;
                var sets = new Dictionary<long, HashSet<Color>>();
                var blockChanged = new Dictionary<long, int>();
                var changedAt = new bool[offPx.Length];
                int changed = 0;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        int i = y * MW + x;
                        if (Same(offPx[i], onPx[i])) continue;
                        changed++;
                        changedAt[i] = true;
                        long kx = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), ky = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        long kk = kx * 1000000 + ky;
                        if (!sets.TryGetValue(kk, out var set)) sets[kk] = set = new HashSet<Color>();
                        blockChanged[kk] = blockChanged.TryGetValue(kk, out int bc) ? bc + 1 : 1;
                        set.Add(onPx[i]);
                    }
                int ir = Mathf.CeilToInt(1.5f * B), dil = 0, dilChanged = 0;
                float r2 = 1.5f * B * 1.5f * B;
                var seen = new bool[offPx.Length];
                int fpCovered = 0;
                for (int i = 0; i < fpb.Length; i++) if (fpb[i] && changedAt[i]) fpCovered++;
                row["fpCovered"] = fpCovered;
                for (int y = 0; y < MH; y++)
                    for (int x = 0; x < MW; x++)
                    {
                        if (!fpb[y * MW + x]) continue;
                        for (int dy = -ir; dy <= ir; dy++)
                            for (int dx = -ir; dx <= ir; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                int j = yy * MW + xx;
                                if (seen[j]) continue;
                                seen[j] = true;
                                dil++;
                                if (changedAt[j]) dilChanged++;
                            }
                    }
                row["block"] = Math.Round(B, 3); row["blocks"] = sets.Count; row["mixed"] = sets.Values.Count(s => s.Count > 1); row["changed"] = changed;
                row["dilated"] = dil; row["dilatedChanged"] = dilChanged;
                var sd = MSeeds(camB, MW, MH, ctx, B, g.Anchor, out var seededPx);
                if (seededPx != null)
                {
                    int sPx = 0, sCov = 0, sDil = 0, sDilCov = 0;
                    var sSeen = new bool[seededPx.Length];
                    var unSeeded = new List<object>(); var unDil = new List<object>(); var usedBlocks = new HashSet<(long, long)>();
                    Dictionary<string, object> Un(int x, int y, int i)
                    {
                        long ux = (long)Mathf.Floor((x + 0.5f - g.Anchor.x) / B), uy = (long)Mathf.Floor((y + 0.5f - g.Anchor.y) / B);
                        usedBlocks.Add((ux, uy));
                        return new Dictionary<string, object> { ["x"] = x, ["y"] = y, ["on"] = HalfBits(onPx[i]), ["block"] = new[] { ux, uy } };
                    }
                    for (int y = 0; y < MH; y++)
                        for (int x = 0; x < MW; x++)
                        {
                            if (!seededPx[y * MW + x]) continue;
                            sPx++;
                            if (changedAt[y * MW + x]) sCov++;
                            else if (unSeeded.Count < 400) unSeeded.Add(Un(x, y, y * MW + x));
                            for (int dy = -ir; dy <= ir; dy++)
                                for (int dx = -ir; dx <= ir; dx++)
                                {
                                    int xx = x + dx, yy = y + dy;
                                    if (xx < 0 || yy < 0 || xx >= MW || yy >= MH || dx * dx + dy * dy > r2) continue;
                                    int j = yy * MW + xx;
                                    if (sSeen[j]) continue;
                                    sSeen[j] = true; sDil++;
                                    if (changedAt[j]) sDilCov++;
                                    else if (unDil.Count < 400) unDil.Add(Un(xx, yy, j));
                                }
                        }
                    sd["seededPx"] = sPx; sd["seededCovered"] = sCov; sd["seededDilated"] = sDil; sd["seededDilatedCovered"] = sDilCov;
                    sd["seededUnchanged"] = unSeeded; sd["dilatedUnchanged"] = unDil;
                    var blocksOut = new Dictionary<string, object>();
                    foreach (var (bx, by) in usedBlocks)
                    {
                        long bk = bx * 1000000 + by;
                        int x0 = Mathf.Max(0, Mathf.CeilToInt(g.Anchor.x + bx * B - 0.5f)), x1 = Mathf.Min(MW - 1, Mathf.CeilToInt(g.Anchor.x + (bx + 1) * B - 0.5f) - 1);
                        int y0 = Mathf.Max(0, Mathf.CeilToInt(g.Anchor.y + by * B - 0.5f)), y1 = Mathf.Min(MH - 1, Mathf.CeilToInt(g.Anchor.y + (by + 1) * B - 0.5f) - 1);
                        int bpx = Mathf.Max(0, x1 - x0 + 1) * Mathf.Max(0, y1 - y0 + 1);
                        sets.TryGetValue(bk, out var bset);
                        blocksOut[bx + "," + by] = new Dictionary<string, object> { ["px"] = bpx, ["changed"] = blockChanged.TryGetValue(bk, out int bn) ? bn : 0,
                            ["colours"] = (bset ?? new HashSet<Color>()).Take(3).Select(HalfBits).ToList() };
                    }
                    sd["blocks"] = blocksOut;
                }
                row["seeds"] = sd;
                return row;
            }
            catch (Exception e) { row["kind"] = "n"; row["why"] = e.GetType().Name + ": " + e.Message; return row; }
            finally { HS2Next.MosaicWide.Enabled = wide0; }
        }
    }
}
